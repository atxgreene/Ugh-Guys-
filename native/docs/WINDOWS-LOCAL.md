# Build, play and capture on Windows

Use the existing license on the PC. This workflow never signs into an account, returns a license, uploads files, or depends on a temporary GitHub runner.

1. Install and activate **Unity 6000.3.30f1** through Unity Hub, with **Windows Build Support (Mono)**. Open `native/unity` once to finish package import, then close that project.
2. Double-click **`native/Build-And-Test-Windows.cmd`**. The launcher uses Windows PowerShell and runs tests, a Windows build, a scripted capture and three rendered benchmarks. Allow several minutes for the first import/build. Do not minimize the player while it captures.
3. Open the printed `native/unity/Builds/QA/<timestamp>/Deliverables` directory. `verification.json` records what passed. Extract the entire Windows ZIP and launch `ShadowOfTheWatchers.exe` for a manual playtest.

For a custom Editor path, resolution or faster run, use PowerShell from the repository root:

```powershell
./native/tools/verify-windows.ps1 -UnityEditor 'D:\Unity\6000.3.30f1\Editor\Unity.exe' -Quality Cinematic -Width 1920 -Height 1080 -IncludeBenchmarks
# Tests, build and capture only:
./native/tools/verify-windows.ps1 -Quality Balanced
```

If script execution is disabled, the `.cmd` launcher sets a process-only execution policy for this repository's script; it does not change the machine policy. Inspect the script before running downloaded source.

The default Editor path is read from the pinned project version under `Program Files\Unity\Hub\Editor`. This script does not silently download another Editor or install software. Existing project locks stop the build. Each verification uses an empty output directory and fresh extraction; failed runs are retained.

## Evidence produced

| Output | What it establishes |
| --- | --- |
| `ShadowOfTheWatchers-Windows-x64.zip` | Whole player folder, README and asset notice; actual Unity build required |
| `editmode-results.xml` | 21 simulation/story cases using Unity JSON plus two prepared-rendering-asset checks |
| `01-river-foothold.png`, `02-covenant-battle.png`, `03-restored-battle.png` | Actual framebuffer at three points in the scripted standalone sequence |
| `capture-report.json` | Real framebuffer dimensions, graphics device, quality, errors, construction/training/combat/save checks |
| `ShadowOfTheWatchers-Gameplay.mp4` | 51 seconds / 765 real frames, if FFmpeg is available; no audio track |
| `benchmark-50.json`, `benchmark-100.json`, `benchmark-200.json` | Optional real-time frame and simulation timings after warmup, hardware and render settings |
| `verification.json`, `SHA256.txt` | Phase results, source revision/dirty state and file integrity |

Install FFmpeg separately from its official distribution if an MP4 is desired, or pass `-Ffmpeg 'C:\Tools\ffmpeg.exe'`. Without it, screenshots and all original frames are still saved. The verifier does not call Chocolatey or install packages automatically.

The player uses Direct3D 11 and the default graphics adapter. There is no software-rendering override. Check the recorded device name before interpreting performance. A desktop may clamp window dimensions; reports record the actual output. The fixed-step capture is **not** an FPS benchmark, and the staged combat is not a manual campaign playthrough.

Logs and the extracted player remain beside `Deliverables`. If Unity import, tests, build, capture or video encoding fails, the script exits with an error and retains whatever was produced. `verification.json` never calls a failed run passed. No build, screenshot or MP4 is synthesized when Unity cannot run.

## Manual acceptance

Run [ACCEPTANCE.md](ACCEPTANCE.md), especially actual keyboard/mouse controls, 1024×720 HUD fit, every graphics preset, shadow toggling, save/restart, story interruption/resumption, victory/defeat text, lighting and audio. Automated checks do not establish that these look or feel good. Record hardware, resolution, source commit and concrete issues before calling a release playtested.
