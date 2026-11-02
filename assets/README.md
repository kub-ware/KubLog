# Icon generation

Created with the built-in Imagegen tool using the supplied Kubscan icon as a style reference.

Prompt: Create a square Windows application icon for KubLog, a syslog recording utility, inspired by the reference visual family: rounded dark navy tile, luminous cyan/turquoise dimensional cube and bold K monogram, three log-record lines on the cube face, lime recording indicator, restrained glossy depth, clean silhouette readable at small sizes, no words or watermark, transparent outside the tile.

The source PNG is kublog.png. Run Build-Icon.ps1 on Windows to rebuild kublog.ico with 16, 24, 32, 48, 64, 128 and 256 pixel frames. KubLog.csproj embeds the ICO through ApplicationIcon.

Correction prompt (built-in Imagegen): Change only the three log bars to run parallel to the upper and lower edges of the left cube face, approximately 29 degrees down to the right. Preserve the remaining icon and transparency.
