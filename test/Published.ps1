param([Parameter(Mandatory)][string]$Executable)
$ErrorActionPreference = 'Stop'
$testDirectory = Join-Path ([IO.Path]::GetTempPath()) ('kublog-published-' + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $testDirectory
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
        $files = @(Get-ChildItem -LiteralPath (Join-Path $testDirectory 'logs') -Filter '*.jsonl' -ErrorAction SilentlyContinue)
        foreach ($file in $files) {
            $stream = [IO.File]::Open($file.FullName, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
            $reader = [IO.StreamReader]::new($stream)
            try { $lines = $reader.ReadToEnd().Split("`n", [StringSplitOptions]::RemoveEmptyEntries) }
            finally { $reader.Dispose() }
            foreach ($line in $lines) {
                $entry = $line | ConvertFrom-Json
                if ($entry.message.Contains($marker)) { $received = $true }
            }
        }
    } while (!$received -and [DateTime]::UtcNow -lt $deadline)
    if (!$received) { throw 'No JSONL entry received on default UDP port 514.' }
    Write-Output 'PASS published application receives and logs on default UDP 514'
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
