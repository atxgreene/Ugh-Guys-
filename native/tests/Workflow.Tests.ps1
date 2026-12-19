#requires -Version 5.1
# A process-level failure check; this is not a Unity or Windows playtest.
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
foreach ($file in Get-ChildItem (Join-Path $repo 'native/tools/*.ps1')) {
    $tokens = $null; $errors = $null
    [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$tokens, [ref]$errors) | Out-Null
    if ($errors.Count) { throw ($errors | Out-String) }
    Write-Output "PASS syntax: $($file.Name)"
}
$script = Get-Content (Join-Path $repo 'native/tools/verify-windows.ps1') -Raw
# Remove only the OS preflight in this in-memory test copy, so a real failed
# process exercises the verifier's catch/finally path on the Linux CI host.
$script = $script -replace '(?m)^if \(\[Environment\]::OSVersion.Platform.*\r?\n', ''
$toolsPath = (Join-Path $repo 'native/tools').Replace("'", "''")
$script = $script.Replace('$PSScriptRoot', "'$toolsPath'")
if ([Environment]::OSVersion.Platform -eq 'Win32NT') {
    # PowerShell rejects Unity's -batchmode argument, producing a real failure.
    $failingProcess = (Get-Process -Id $PID).Path
} else { $failingProcess = '/bin/false' }
$output = Join-Path ([IO.Path]::GetTempPath()) ('watchers-verifier-test-' + [Guid]::NewGuid().ToString('N'))
try {
    $caught = $false
    try { & ([scriptblock]::Create($script)) -UnityEditor $failingProcess -OutputDirectory $output } catch { $caught = $true }
    if (-not $caught) { throw 'Verifier accepted a failed process.' }
    $delivery = Join-Path $output 'Deliverables'
    $report = Get-Content (Join-Path $delivery 'verification.json') -Raw | ConvertFrom-Json
    if ($report.passed -or $report.playerBuilt -or $report.capturePassed -or -not $report.failure) { throw 'Failed run was misreported.' }
    if (-not (Test-Path (Join-Path $delivery 'SHA256.txt'))) { throw 'Failure checksums were not retained.' }
    if (Test-Path (Join-Path $delivery 'ShadowOfTheWatchers-Windows-x64.zip')) { throw 'Unexpected player archive.' }
    Write-Output 'PASS: failed process retains an explicit failed report and does not fabricate a player.'
} finally {
    if (Test-Path $output) { Remove-Item -LiteralPath $output -Recurse -Force }
}
