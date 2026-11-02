param([Parameter(Mandatory)][string]$Executable, [ValidateSet('csv', 'txt')][string]$Format = 'csv')
$ErrorActionPreference = 'Stop'
$testDirectory = Join-Path ([IO.Path]::GetTempPath()) ('kublog-published-' + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $testDirectory
$configDirectory = Join-Path $testDirectory 'logs'
$exportDirectory = Join-Path $testDirectory 'exported logs'
$null = New-Item -ItemType Directory -Path $configDirectory
$yamlExport = $exportDirectory.Replace("'", "''")
[IO.File]::WriteAllText((Join-Path $configDirectory 'kublog.settings.yaml'), "maxLogMegabytes: 100`ntheme: Standard`nexportPath: '$yamlExport'`n")
$stdout = Join-Path $testDirectory 'stdout.txt'
$stderr = Join-Path $testDirectory 'stderr.txt'
$executablePath = (Resolve-Path -LiteralPath $Executable).Path
$processOptions = @{
    FilePath = $executablePath
    ArgumentList = @('--host', '127.0.0.1', '--plain')
    WorkingDirectory = $testDirectory
    RedirectStandardOutput = $stdout
    RedirectStandardError = $stderr
    PassThru = $true
}
if ($IsWindows) { $processOptions.WindowStyle = 'Hidden' }
if ($Format -eq 'txt') { $processOptions.ArgumentList += @('--format', 'txt') }
$process = $null
$udp = [Net.Sockets.UdpClient]::new()
try {
    $process = Start-Process @processOptions
    $marker = 'kublog-default-port-' + [guid]::NewGuid()
    $bytes = [Text.Encoding]::UTF8.GetBytes('<14>Nov  2 12:00:00 testhost demo: ' + $marker)
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    $received = $false
    do {
        if ($process.HasExited) { throw "Application exited: $(Get-Content -LiteralPath $stderr -Raw)" }
        $null = $udp.Send($bytes, $bytes.Length, '127.0.0.1', 514)
        Start-Sleep -Milliseconds 200
        $files = @(Get-ChildItem -LiteralPath $exportDirectory -Filter "*.$Format" -ErrorAction SilentlyContinue)
        foreach ($file in $files) {
            if (!$file.Name.StartsWith('kublog-127.0.0.1-')) { throw "Unexpected source log filename: $($file.Name)" }
            $stream = [IO.File]::Open($file.FullName, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
            $reader = [IO.StreamReader]::new($stream)
            try { $content = $reader.ReadToEnd() }
            finally { $reader.Dispose() }
            if ($Format -eq 'csv') {
                foreach ($entry in ($content | ConvertFrom-Csv)) {
                    if ($entry.message.Contains($marker) -and $entry.raw.Contains($marker)) { $received = $true }
                }
            } elseif ($content.Contains('message=') -and $content.Contains($marker)) {
                $received = $true
            }
        }
    } while (!$received -and [DateTime]::UtcNow -lt $deadline)
    if (!$received) { throw "No $Format entry received on default UDP port 514." }
    if (!(Get-Content -LiteralPath $stdout -Raw).Contains($marker)) { throw 'Redirected output is missing the entry.' }
    Write-Output "PASS published application receives and logs $Format on default UDP 514"
    if (!$IsWindows) {
        & /bin/kill -TERM $process.Id
        if (!$process.WaitForExit(5000)) { throw 'Application did not shut down after SIGTERM.' }
        if ($process.ExitCode -ne 0) { throw "SIGTERM shutdown failed: $(Get-Content -LiteralPath $stderr -Raw)" }
        Write-Output 'PASS clean SIGTERM shutdown on Linux'
    }
}
finally {
    $udp.Dispose()
    if ($null -ne $process -and !$process.HasExited) { $process.Kill(); $process.WaitForExit() }
    # Keep the temporary test output for diagnostics. The runner cleans its temp directory.
    Write-Output "Test output: $testDirectory"
}
