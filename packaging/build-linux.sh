#!/usr/bin/env bash
set -euo pipefail
source_dir=$(realpath "${1:-.}")
output=$(realpath -m "${2:-$source_dir/dist/packages}")
version=$(sed -n 's/.*<Version>\([^<]*\)<\/Version>.*/\1/p' "$source_dir/KubLog.csproj")
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]
mkdir -p "$output"
work=$(mktemp -d -t kublog-packaging-XXXXXXXX)
trap 'rm -rf -- "$work"' EXIT
dotnet publish "$source_dir/KubLog.csproj" -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$work/publish"
stage="$work/stage"
install -Dm755 "$work/publish/KubLog" "$stage/usr/bin/kublog"
install -Dm644 "$source_dir/README.md" "$stage/usr/share/doc/kublog/README.md"
install -Dm644 "$source_dir/assets/kublog.png" "$stage/usr/share/pixmaps/kublog.png"
mkdir -p "$stage/DEBIAN"
cat > "$stage/DEBIAN/control" <<EOF
Package: kublog
Version: $version-1
Architecture: amd64
Maintainer: nkxy1 <norman@kubach.net>
Section: admin
Priority: optional
Homepage: https://github.com/nkxy1/KubLog
Installed-Size: $(du -sk "$stage/usr" | cut -f1)
Depends: libc6 (>= 2.34), libgcc-s1, libstdc++6, zlib1g, libicu70 | libicu72 | libicu74 | libicu76 | libicu77 | libicu78, libssl3 | libssl3t64
Description: Syslog recorder with terminal interface
 Self-contained .NET application listening on UDP 514 by default.
 Use kublog -d to record without the terminal interface.
EOF
dpkg-deb --root-owner-group --build "$stage" "$output/kublog_${version}-1_amd64.deb"
mkdir -p "$work/rpm"/{BUILD,BUILDROOT,RPMS,SOURCES,SPECS,SRPMS}
cat > "$work/rpm/SPECS/kublog.spec" <<EOF
Name: kublog
Version: $version
Release: 1
Summary: Syslog recorder with terminal interface
License: LicenseRef-Proprietary
URL: https://github.com/nkxy1/KubLog
BuildArch: x86_64
AutoReqProv: no
Requires: glibc >= 2.34, libgcc, libstdc++, zlib, libicu, openssl-libs
%global debug_package %{nil}
%global __os_install_post %{nil}
%description
Self-contained .NET application listening on UDP 514 by default.
Use kublog -d to record without the terminal interface.
%install
mkdir -p %{buildroot}/usr
cp -a "$stage/usr/." %{buildroot}/usr/
%files
%attr(0755,root,root) /usr/bin/kublog
%dir /usr/share/doc/kublog
%doc /usr/share/doc/kublog/README.md
/usr/share/pixmaps/kublog.png
EOF
rpmbuild --define "_topdir $work/rpm" -bb "$work/rpm/SPECS/kublog.spec"
cp "$work/rpm/RPMS/x86_64/kublog-$version-1.x86_64.rpm" "$output/"
(cd "$output" && sha256sum ./*.deb ./*.rpm > SHA256SUMS-linux-packages.txt)
