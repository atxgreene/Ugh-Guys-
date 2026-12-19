#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$UnityEditor,
    [string]$OutputDirectory,
    [ValidateSet('Performance','Balanced','Cinematic')][string]$Quality = 'Cinematic',
    [ValidateRange(1024,7680)][int]$Width = 1920,
    [ValidateRange(720,4320)][int]$Height = 1080,
    [switch]$IncludeBenchmarks,
    [string]$Ffmpeg
)
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'Run this workflow on Windows with an activated Unity Editor.' }
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $repo 'native/unity'
$versionText = Get-Content (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Raw
$version = [regex]::Match($versionText, 'm_EditorVersion: (\S+)').Groups[1].Value
if (-not $UnityEditor) { $UnityEditor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe" }
if (-not (Test-Path -LiteralPath $UnityEditor -PathType Leaf)) { throw "Install Unity $version with Windows Build Support (Mono), or pass -UnityEditor with its full path." }
$UnityEditor = (Resolve-Path -LiteralPath $UnityEditor).Path
if (Test-Path (Join-Path $project 'Temp/UnityLockfile')) { throw 'Close this Unity project before starting the automated build.' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $project ('Builds/QA/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')) }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if ((Test-Path $OutputDirectory) -and @(Get-ChildItem -LiteralPath $OutputDirectory -Force).Count -gt 0) { throw 'OutputDirectory must be empty. Each verification uses fresh files.' }
$logs = Join-Path $OutputDirectory 'Logs'
$captures = Join-Path $OutputDirectory 'Captures'
$delivery = Join-Path $OutputDirectory 'Deliverables'
New-Item -ItemType Directory -Force -Path $logs,$captures,$delivery | Out-Null
$qualityIndex = @('Performance','Balanced','Cinematic').IndexOf($Quality)
$source = 'archive (Git metadata unavailable)'
$dirty = $null
if ((Test-Path (Join-Path $repo '.git')) -and (Get-Command git -ErrorAction SilentlyContinue)) {
    $head = & git -C $repo rev-parse HEAD 2>$null
    if ($LASTEXITCODE -eq 0) {
        $source = "$head".Trim()
        $dirty = -not [string]::IsNullOrWhiteSpace((& git -C $repo status --porcelain | Out-String))
    }
}
$status = [ordered]@{
    sourceCommit = $source; sourceDirty = $dirty; unityVersion = $version
    quality = $Quality; requestedWidth = $Width; requestedHeight = $Height
    startedUtc = [DateTime]::UtcNow.ToString('o'); completedUtc = $null
    editorTestsPassed = $false; playerBuilt = $false; capturePassed = $false
    videoEncoded = $false; benchmarkUnits = @(); passed = $false; failure = $null
}

function Invoke-UnityProcess([string]$Executable, [string[]]$Arguments, [int]$TimeoutSeconds = 1200) {
    $quoted = $Arguments | ForEach-Object { '"' + $_.Replace('"','\"') + '"' }
    $process = Start-Process -FilePath $Executable -ArgumentList $quoted -PassThru
    $null = $process.Handle # retain the handle for Windows PowerShell 5.1 ExitCode
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        # Only terminate the process started by this workflow. Never shut down
        # a user's unrelated Editor, Hub, or licensing service.
        $process.Kill()
        throw "Unity process timed out after $TimeoutSeconds seconds. Logs and partial captures are retained."
    }
    $process.Refresh()
    if ($process.ExitCode -ne 0) { throw "Unity process exited $($process.ExitCode). Inspect Logs in $OutputDirectory." }
}

function Invoke-Editor([string[]]$Arguments, [string]$LogName) {
    Invoke-UnityProcess $UnityEditor (@('-batchmode','-force-d3d11','-projectPath',$project,'-logFile',(Join-Path $logs $LogName)) + $Arguments)
}

try {
    Write-Output "Preparing Unity $version on this PC using its existing license."
    Invoke-Editor @('-quit','-executeMethod','Watchers.Editor.ProjectSetup.Prepare') 'import.log'
    $testResults = Join-Path $logs 'editmode-results.xml'
    Invoke-Editor @('-runTests','-testPlatform','EditMode','-testResults',$testResults) 'tests.log'
    if (-not (Test-Path $testResults)) { throw 'Unity did not write test results.' }
    [xml]$tests = Get-Content $testResults -Raw
    if ($tests.'test-run'.result -ne 'Passed' -or [int]$tests.'test-run'.passed -lt 23 -or [int]$tests.'test-run'.failed -ne 0) { throw 'Unity EditMode checks did not all pass.' }
    $status.editorTestsPassed = $true
    Copy-Item $testResults $delivery
    Invoke-Editor @('-quit','-executeMethod','Watchers.Editor.ProjectSetup.BuildWindows') 'build.log'
    $built = Join-Path $project 'Builds/Windows'
    if (-not (Test-Path (Join-Path $built 'ShadowOfTheWatchers.exe'))) { throw 'No Windows executable was produced.' }
    Copy-Item (Join-Path $repo 'native/PLAYER-README.txt') (Join-Path $built 'README.txt')
    $archive = Join-Path $delivery 'ShadowOfTheWatchers-Windows-x64.zip'
    Compress-Archive -Path (Join-Path $built '*') -DestinationPath $archive
    $status.playerBuilt = $true
    $fresh = Join-Path $OutputDirectory 'ExtractedPlayer'
    Expand-Archive -LiteralPath $archive -DestinationPath $fresh
    $player = Join-Path $fresh 'ShadowOfTheWatchers.exe'
    $graphics = @('-force-d3d11','-screen-width',"$Width",'-screen-height',"$Height",'-screen-fullscreen','0','-watchersQuality',"$qualityIndex",'-watchersShadows','1')
    # Hardware rendering: there is intentionally no WARP software driver flag.
    Invoke-UnityProcess $player ($graphics + @('-watchersCapture',$captures,'-logFile',(Join-Path $logs 'player.log'))) 900
    $reportPath = Join-Path $captures 'capture-report.json'
    if (-not (Test-Path $reportPath)) { throw 'The player did not write capture evidence.' }
    $report = Get-Content $reportPath -Raw | ConvertFrom-Json
    $report | Add-Member -NotePropertyName sourceCommit -NotePropertyValue $source -Force
    $report | Add-Member -NotePropertyName sourceDirty -NotePropertyValue $dirty -Force
    $report | ConvertTo-Json -Depth 6 | Set-Content $reportPath
    Copy-Item $reportPath $delivery
    if (-not $report.passed -or $report.platform -ne 'WindowsPlayer' -or $report.frames -ne 765 -or @($report.errors).Count -ne 0) { throw 'Actual player capture did not pass.' }
    $status.capturePassed = $true
    if ($report.width -ne $Width -or $report.height -ne $Height) { Write-Warning "Desktop clamped the framebuffer to $($report.width)x$($report.height). The report records the real size." }
    Copy-Item (Join-Path $captures '*.png') $delivery
    if (-not $Ffmpeg) {
        $command = Get-Command ffmpeg -ErrorAction SilentlyContinue
        if ($command) { $Ffmpeg = $command.Source }
    }
    if ($Ffmpeg) {
        & $Ffmpeg -hide_banner -loglevel error -framerate 15 -i (Join-Path $captures 'frames/%05d.png') -c:v libx264 -crf 18 -pix_fmt yuv420p -movflags +faststart -y (Join-Path $delivery 'ShadowOfTheWatchers-Gameplay.mp4')
        if ($LASTEXITCODE -ne 0) { throw 'Video encoding failed. Original PNG frames are retained.' }
        $status.videoEncoded = $true
    } else {
        Write-Warning 'FFmpeg was not found. Screenshots and all 765 gameplay frames remain available; no MP4 was created.'
    }
    if ($IncludeBenchmarks) {
        foreach ($units in @(50,100,200)) {
            Invoke-UnityProcess $player ($graphics + @('-watchersBenchmark',"$units",'-watchersOutput',$delivery,'-logFile',(Join-Path $logs "benchmark-$units.log"))) 180
            $report = Get-Content (Join-Path $delivery "benchmark-$units.json") -Raw | ConvertFrom-Json
            if ($report.samples -lt 30 -or $report.frameMeanMs -le 0 -or $report.units -ne $units) { throw "Benchmark $units did not produce valid samples." }
            $status.benchmarkUnits += $units
        }
    }
    $status.passed = $true
} catch {
    $status.failure = $_.Exception.Message
    throw
} finally {
    # Retain evidence even when a later gate fails. Never revoke a local license.
    foreach ($pattern in @('*.png','capture-report.json')) {
        Get-ChildItem -Path (Join-Path $captures $pattern) -File -ErrorAction SilentlyContinue | Copy-Item -Destination $delivery -Force
    }
    $status.completedUtc = [DateTime]::UtcNow.ToString('o')
    $status | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $delivery 'verification.json')
    @(
        'Shadow of the Watchers - River Foothold development build'
        "Source: $source; uncommitted source changes: $dirty"
        "Unity: $version; quality: $Quality; verification passed: $($status.passed)"
        'Extract the whole Windows ZIP, then launch ShadowOfTheWatchers.exe.'
        'Screenshots and video come from the actual standalone player, if capture completed.'
        'The 51-second scripted capture uses fixed simulation steps, staged combat and no audio track.'
        'Use benchmark JSON for measured frame times; capture timing is not an FPS measurement.'
        'Passing automation does not establish manual input, audio, visual quality or campaign acceptance.'
        'This is one skirmish with reactive story beats and procedural art. It is not the full campaign.'
        'Logs, original frames and the extracted player are kept beside Deliverables.'
    ) | Set-Content (Join-Path $delivery 'BUILD-NOTES.txt')
    Get-ChildItem $delivery -File | Where-Object Name -ne 'SHA256.txt' | Sort-Object Name | ForEach-Object {
        "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)"
    } | Set-Content (Join-Path $delivery 'SHA256.txt')
    Write-Output "Build and verification files: $delivery"
}
