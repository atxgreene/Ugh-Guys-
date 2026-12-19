# Windows build and gameplay capture

The **Native Windows player** GitHub Actions workflow runs on a temporary Windows 2025 machine. It installs official Unity 6000.3.30f1, activates Unity Personal through the user's browser sign-in, runs the Unity EditMode scenarios, builds a Windows x64 player, extracts the packaged ZIP into a new folder, and launches that executable with software Direct3D rendering.

This is a build-and-capture workflow, not evidence that a build has already passed. Check the actual workflow result and its artifacts. A successful simulation job alone does not produce a player.

## Start a build

After this workflow reaches the default branch, use **Actions → Native Windows player → Run workflow**. During development on `unity/native-vertical-slice`, a push that changes this workflow or `native/` and contains `[native-build]` in the head commit message also starts it. Other source pushes skip the expensive player job. No change is merged or deployed by this workflow.

1. Let the runner validate the core and install the Unity CLI. It requests sign-in before downloading the Editor.
2. Download the `unity-sign-in-<run>-<attempt>` artifact. Open the Unity browser sign-in URL in `UNITY-SIGN-IN.txt` and sign in to the intended Unity account.
3. After sign-in, the workflow installs the pinned Editor, activates Unity Personal, then continues automatically. It does not purchase a license. Use an account eligible for Personal; a different license plan needs a corresponding activation configuration.
4. If the link expires or sign-in is not completed, rerun the failed job to receive a fresh link. A temporary runner requires its own sign-in; signing into the restricted development VM does not activate the GitHub runner. A newer requested build cancels the previous build on this branch; use the newest run's sign-in link.

Credentials remain in Unity's OS credential storage on the temporary runner. No passwords, account tokens, license files, or auth logs are saved in the repository or build artifacts. CLI telemetry is disabled. Cleanup returns the temporary license and signs out; the hosted VM is discarded after the job. A failed cleanup emits a warning.

## Successful artifacts

The `ShadowOfTheWatchers-Windows-<commit>` artifact contains:

- `ShadowOfTheWatchers-Windows-x64.zip`: the complete player directory, including its README and Unity runtime files.
- `ShadowOfTheWatchers-Gameplay.mp4`: a silent 51-second export of actual Windows player frames.
- Three PNG screenshots from the running player.
- `capture-report.json`: operating system, graphics device/API, source commit, image dimensions, frame count, errors, and scenario checks.
- `editmode-results.xml`, `BUILD-NOTES.txt`, and `SHA256.txt`.

The workflow publishes this artifact only after the extracted executable completes its capture checks successfully. Sanitized compiler/player diagnostics are retained separately when available, including on failure. Sign-in links expire and are retained for one day; successful downloads are retained for 14 days, diagnostics for seven.

## What the capture verifies

The opt-in `-watchersCapture <output-directory>` argument starts a scripted sequence in the real player. It gathers resources, cooperatively constructs a barracks, trains a spearman, stages a Covenant/Nephilim clash, uses Nimrod's ability, writes a save to disk, restores it, and continues simulating. It checks for unsupported shaders, logged errors, actual construction/training, combat damage or deaths, and save preservation. Every video frame comes from `ScreenCapture.CaptureScreenshotAsTexture`, including the real HUD.

Staged troops are spawned explicitly for the demonstration; this is not a claimed natural campaign playthrough. The export uses fixed simulation steps at 15 frames per second and 1024×720, and the CI machine uses Direct3D WARP software rendering. The hosted desktop clamped the initial 1280-pixel request to 1024 pixels; normal player windows remain resizable. Video frame rate is not measured gameplay performance. Keyboard/mouse interaction, audio, and the full [manual acceptance checklist](ACCEPTANCE.md) remain separate checks.

If verification fails after a player or frames exist, the `native-review-needed` artifact retains those files for three days for diagnosis. It is not a verified release and must be reviewed alongside the capture report and logs.

Normal launches start the game menu and do not enable capture, staged troops, fixed capture timing, or automatic exit.
