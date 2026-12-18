param([Parameter(Mandatory)][ValidateSet('InstallCli','InstallEditor','StartAuth','WaitAuth','Activate','Build','Capture','Package','Diagnostics','Cleanup')][string]$Phase)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $repo 'native/unity'
$work = Join-Path $env:RUNNER_TEMP 'watchers-native'
$cli = Join-Path $work 'cli/unity.exe'
$auth = Join-Path $work 'auth'
$logs = Join-Path $project 'Logs'
$builds = Join-Path $project 'Builds'
$captures = Join-Path $builds 'Captures'
$delivery = Join-Path $builds 'Deliverables'
New-Item -ItemType Directory -Force -Path $work,$logs | Out-Null
# Every CLI child inherits the documented privacy switches, including cleanup.
$env:DO_NOT_TRACK = '1'
$env:UNITY_NO_CLI_INVOKED_TELEMETRY = '1'
$env:UNITY_NO_CRASH_REPORT = '1'
$env:UNITY_NO_UPDATE_CHECK = '1'
$env:UNITY_NO_CLOUD = '1'

function Invoke-Editor([string[]]$Arguments, [string]$LogName, [int]$Minutes = 20) {
    $editor = Get-Content (Join-Path $work 'editor-path.txt') -Raw
    $editor = $editor.Trim()
    $log = Join-Path $logs $LogName
    $all = @('-batchmode','-force-d3d11','-force-driver-type-warp','-projectPath',$project,'-logFile',$log) + $Arguments
    $quoted = $all | ForEach-Object { '"' + $_.Replace('"','\"') + '"' }
    $process = Start-Process -FilePath $editor -ArgumentList $quoted -PassThru
    if (-not $process.WaitForExit($Minutes * 60000)) {
        $process.Kill($true)
        throw "Unity timed out; inspect $LogName."
    }
    if ($process.ExitCode -ne 0) {
        if (Test-Path $log) { Get-Content $log -Tail 70 }
        throw "Unity exited $($process.ExitCode); inspect $LogName."
    }
}

switch ($Phase) {
    InstallCli {
        # Use the official pinned release manifest and checksum. No third-party
        # Unity action, credential workaround, or agent-plugin setup is needed.
        $base = 'https://public-cdn.cloud.unity3d.com/hub/prod/cli/1.4.0/'
        $manifest = Invoke-RestMethod ($base + 'latest.json')
        if ($manifest.version -ne '1.4.0') { throw 'Unity CLI manifest version mismatch.' }
        $binary = $manifest.binaries.'win32-x64'
        if (-not $binary) { $binary = $manifest.binaries.'windows-x64' }
        if (-not $binary) { throw 'Official CLI manifest has no Windows x64 binary.' }
        New-Item -ItemType Directory -Force (Split-Path $cli) | Out-Null
        Invoke-WebRequest ($base + $binary.filename) -OutFile $cli
        if ((Get-FileHash $cli -Algorithm SHA256).Hash -ne $binary.sha256) { throw 'Unity CLI checksum mismatch.' }
        & $cli --version
        if ($LASTEXITCODE -ne 0) { throw 'Unity CLI could not start.' }
        & $cli analytics opt-out
        if ($LASTEXITCODE -ne 0) { throw 'Unity CLI telemetry opt-out failed.' }
    }
    InstallEditor {
        & $cli install 6000.3.30f1 --architecture x86_64 --download-directory (Join-Path $work 'Editor') --yes --accept-eula --non-interactive
        if ($LASTEXITCODE -ne 0) { throw 'Unity Editor installation failed.' }
        $editors = @(Get-ChildItem (Join-Path $work 'Editor') -Filter Unity.exe -Recurse | Where-Object { $_.Directory.Name -eq 'Editor' })
        if ($editors.Count -ne 1) { throw 'Could not uniquely locate the installed Unity Editor.' }
        $editor = $editors[0].FullName
        Set-Content (Join-Path $work 'editor-path.txt') $editor
        & $cli editors add $editor --non-interactive
        if ($LASTEXITCODE -ne 0) { throw 'Could not register the Editor for licensing.' }
        & $editor -version
    }
    StartAuth {
        New-Item -ItemType Directory -Force $auth | Out-Null
        $stdout = Join-Path $auth 'stdout.txt'
        $stderr = Join-Path $auth 'stderr.txt'
        # CLI owns OAuth/PKCE and the OS credential store. Only the browser
        # authorization URL is shared. Tokens and account details stay private.
        $process = Start-Process $cli -ArgumentList @('auth','login','--non-interactive') -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
        Set-Content (Join-Path $auth 'pid.txt') $process.Id
        $url = $null
        for ($i = 0; $i -lt 90; $i++) {
            # The official CLI writes its browser URL to stderr. Read both
            # streams, including the initially empty redirected files.
            $output = ''
            foreach ($file in @($stdout, $stderr)) {
                if (Test-Path $file) { $output += [string](Get-Content $file -Raw) + "`n" }
            }
            $match = [regex]::Match($output, 'https://services\.api\.unity\.com/app-linking/[^\s"<>]+')
            if ($match.Success) { $url = $match.Value; break }
            if ($process.HasExited) { throw "Unity sign-in stopped (exit $($process.ExitCode)) before producing a browser URL. Private auth logs were not uploaded." }
            Start-Sleep -Seconds 1
        }
        if (-not $url) { throw 'Unity did not produce a sign-in URL within 90 seconds.' }
        $dir = Join-Path $builds 'SignIn'
        New-Item -ItemType Directory -Force $dir | Out-Null
        @(
            'Sign in to Unity to activate the temporary Windows build runner.'
            'Use your own Unity account. This workflow activates Unity Personal; it does not purchase a license.'
            'This link expires. If sign-in has timed out, rerun the failed GitHub Actions job for a fresh link.'
            ''
            $url
            ''
            "Repository commit: $env:GITHUB_SHA"
            "Workflow run: $env:GITHUB_RUN_ID / attempt $env:GITHUB_RUN_ATTEMPT"
        ) | Set-Content (Join-Path $dir 'UNITY-SIGN-IN.txt')
        'Unity browser sign-in is ready. Download the unity-sign-in artifact and open its link.' | Add-Content $env:GITHUB_STEP_SUMMARY
    }
    WaitAuth {
        $signedIn = $false
        for ($i = 0; $i -lt 168; $i++) {
            # Suppress account names/email from public workflow output.
            & $cli auth status --json --non-interactive *> (Join-Path $auth 'status.json')
            if ($LASTEXITCODE -eq 0) { $signedIn = $true; break }
            $pidValue = [int](Get-Content (Join-Path $auth 'pid.txt'))
            if (-not (Get-Process -Id $pidValue -ErrorAction SilentlyContinue)) { break }
            Start-Sleep -Seconds 5
        }
        if (-not $signedIn) { throw 'Unity account sign-in was not completed. Rerun this job for a fresh sign-in link.' }
        Write-Output 'Unity account sign-in completed. Installing the Editor next.'
    }
    Activate {
        & $cli license activate --personal --accept-eula --non-interactive *> (Join-Path $auth 'license.txt')
        if ($LASTEXITCODE -ne 0) { throw 'Unity Personal activation failed. License details remain private; no executable was produced.' }
        Set-Content (Join-Path $auth 'activated.txt') 'true'
        Write-Output 'Unity license activated for this temporary build runner.'
    }
    Build {
        Invoke-Editor @('-quit','-executeMethod','Watchers.Editor.ProjectSetup.Prepare') 'import.log'
        $results = Join-Path $logs 'editmode-results.xml'
        Invoke-Editor @('-runTests','-testPlatform','EditMode','-testResults',$results) 'tests.log' 15
        if (-not (Test-Path $results)) { throw 'Unity did not write EditMode test results.' }
        [xml]$xml = Get-Content $results
        $run = $xml.'test-run'
        if ($run.result -ne 'Passed' -or [int]$run.passed -lt 14 -or [int]$run.failed -ne 0) {
            throw 'Unity EditMode tests did not all pass.'
        }
        Invoke-Editor @('-quit','-executeMethod','Watchers.Editor.ProjectSetup.BuildWindows') 'build.log'
        $exe = Join-Path $builds 'Windows/ShadowOfTheWatchers.exe'
        if (-not (Test-Path $exe)) { throw 'Build completed without the Windows executable.' }
        Copy-Item (Join-Path $repo 'native/PLAYER-README.txt') (Join-Path $builds 'Windows/README.txt')
    }
    Capture {
        # Package, extract to a new folder, then run those extracted bytes.
        $zip = Join-Path $builds 'ShadowOfTheWatchers-Windows-x64.zip'
        Compress-Archive -Path (Join-Path $builds 'Windows/*') -DestinationPath $zip -Force
        $fresh = Join-Path $work 'ExtractedPlayer'
        Expand-Archive -Path $zip -DestinationPath $fresh -Force
        New-Item -ItemType Directory -Force $captures | Out-Null
        $playerArgs = @('-force-d3d11','-force-driver-type-warp','-screen-width','1280','-screen-height','720','-screen-fullscreen','0','-watchersCapture',$captures,'-logFile',(Join-Path $logs 'player.log'))
        $quoted = $playerArgs | ForEach-Object { '"' + $_.Replace('"','\"') + '"' }
        $process = Start-Process (Join-Path $fresh 'ShadowOfTheWatchers.exe') -ArgumentList $quoted -PassThru
        if (-not $process.WaitForExit(600000)) { $process.Kill($true); throw 'Windows gameplay capture timed out.' }
        if ($process.ExitCode -ne 0) { throw "Windows player exited $($process.ExitCode). Check player.log and capture-report.json." }
        $report = Get-Content (Join-Path $captures 'capture-report.json') -Raw | ConvertFrom-Json
        if (-not $report.passed -or $report.platform -ne 'WindowsPlayer') { throw 'Windows gameplay capture did not pass.' }
        $report | Add-Member -NotePropertyName sourceCommit -NotePropertyValue $env:GITHUB_SHA
        $report | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $captures 'capture-report.json')
        Write-Output "Windows player captured $($report.frames) actual rendered frames."
    }
    Package {
        New-Item -ItemType Directory -Force $delivery | Out-Null
        $ffmpeg = Get-Command ffmpeg -ErrorAction SilentlyContinue
        if (-not $ffmpeg) {
            choco install ffmpeg --no-progress -y
            if ($LASTEXITCODE -ne 0) { throw 'Could not install ffmpeg to encode gameplay.' }
            $ffmpeg = Get-Command ffmpeg -ErrorAction Stop
        }
        & $ffmpeg.Source -hide_banner -loglevel error -framerate 15 -i (Join-Path $captures 'frames/%05d.png') -c:v libx264 -crf 20 -pix_fmt yuv420p -movflags +faststart -y (Join-Path $delivery 'ShadowOfTheWatchers-Gameplay.mp4')
        if ($LASTEXITCODE -ne 0) { throw 'Gameplay video encoding failed.' }
        Copy-Item (Join-Path $builds 'ShadowOfTheWatchers-Windows-x64.zip') $delivery
        Copy-Item (Join-Path $captures '*.png') $delivery
        Copy-Item (Join-Path $captures 'capture-report.json') $delivery
        Copy-Item (Join-Path $logs 'editmode-results.xml') $delivery
        @(
            'Shadow of the Watchers — first native Windows prototype'
            "Source: $env:GITHUB_SHA"
            'Unity: 6000.3.30f1, Windows x64, Mono'
            'Extract the entire Windows ZIP, then run ShadowOfTheWatchers.exe.'
            'The MP4 contains actual Windows player frames from an automated, scripted scenario.'
            'It demonstrates economy, construction, training, staged combat and save restoration.'
            'Capture uses software rendering and fixed simulation steps, and has no audio track.'
            'It is not an FPS benchmark or a complete manual input/acceptance playtest.'
            'One Covenant skirmish; no full campaign, Watcher roster or multiplayer yet.'
        ) | Set-Content (Join-Path $delivery 'BUILD-NOTES.txt')
        $hashes = Get-ChildItem $delivery -File | Sort-Object Name | ForEach-Object {
            "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)"
        }
        $hashes | Set-Content (Join-Path $delivery 'SHA256.txt')
        'Windows player, real gameplay capture, screenshots, checksums, and test evidence are in the ShadowOfTheWatchers-Windows artifact.' | Add-Content $env:GITHUB_STEP_SUMMARY
    }
    Diagnostics {
        $public = Join-Path $builds 'Diagnostics'
        New-Item -ItemType Directory -Force $public | Out-Null
        foreach ($name in @('import.log','tests.log','build.log','player.log','editmode-results.xml')) {
            $file = Join-Path $logs $name
            if (-not (Test-Path $file)) { continue }
            $safe = Get-Content $file | ForEach-Object {
                if ($_ -match '(?i)licens|token|serial|password|authorization|oauth|email|username|user.?id|machine.?id|entitlement') {
                    '[Account/licensing detail omitted]'
                } else {
                    $_ -replace '[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}', '[email omitted]'
                }
            }
            $safe | Set-Content (Join-Path $public $name)
        }
    }
    Cleanup {
        $pidFile = Join-Path $auth 'pid.txt'
        if (Test-Path $pidFile) {
            $loginProcess = Get-Process -Id ([int](Get-Content $pidFile)) -ErrorAction SilentlyContinue
            if ($loginProcess -and $loginProcess.Path -eq $cli) {
                Stop-Process -Id $loginProcess.Id -ErrorAction SilentlyContinue
            }
        }
        if (Test-Path $cli) {
            if (Test-Path (Join-Path $auth 'activated.txt')) {
                & $cli license return --yes --non-interactive *> (Join-Path $auth 'return.txt')
                if ($LASTEXITCODE -ne 0) { Write-Warning 'Unity could not confirm license return; review the machine list in your Unity account.' }
            }
            & $cli auth logout --non-interactive *> (Join-Path $work 'logout.txt')
            if ($LASTEXITCODE -ne 0) { Write-Warning 'Unity logout did not confirm success. This hosted VM is discarded after the job.' }
        }
        # Only task-created private auth files; never include them in artifacts.
        if (Test-Path $auth) { Remove-Item $auth -Recurse -Force -ErrorAction SilentlyContinue }
    }
}
