param([string]$UnityEditor)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../unity')).Path
if (-not $UnityEditor) { $UnityEditor = Join-Path $env:ProgramFiles 'Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe' }
if (-not (Test-Path $UnityEditor)) { throw "Unity Editor not found. Pass -UnityEditor with the full path to Unity.exe." }
$logs = Join-Path $project 'Logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$log = Join-Path $logs 'windows-build.log'
$process = Start-Process -FilePath $UnityEditor -ArgumentList @('-batchmode','-quit','-projectPath',"`"$project`"",'-executeMethod','Watchers.Editor.ProjectSetup.BuildWindows','-logFile',"`"$log`"") -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Unity build failed with exit code $($process.ExitCode). See $log" }
$output = Join-Path $project 'Builds/Windows'
if (-not (Test-Path (Join-Path $output 'ShadowOfTheWatchers.exe'))) { throw 'Unity exited without producing the executable.' }
Copy-Item (Join-Path $PSScriptRoot '../PLAYER-README.txt') (Join-Path $output 'README.txt')
$archive = Join-Path $project 'Builds/ShadowOfTheWatchers-Windows-x64.zip'
Compress-Archive -Path (Join-Path $output '*') -DestinationPath $archive -Force
$hash = (Get-FileHash -Algorithm SHA256 $archive).Hash
Set-Content -Path "$archive.sha256" -Value "$hash  ShadowOfTheWatchers-Windows-x64.zip"
Write-Output "Built $archive"
Write-Output "SHA256 $hash"
Write-Output 'Run the executable and complete the native acceptance checklist before calling it playtested.'
