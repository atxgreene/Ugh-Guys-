# Native development checkpoint — December 18, 2026

The current branch adds the River Foothold presentation and narrative phase to the Unity skirmish. It remains a development prototype with procedural units and buildings, one Covenant battlefield and a limited Nephilim opponent.

## Implemented this phase

- Linear-light URP rendering, authored ACES/bloom/color/vignette profile, procedural sky, warm sun and cool ambient lighting.
- Three persisted quality presets, up to four cascades / 4096 sun shadows / 4× MSAA, a working light-shadow toggle, and runtime pipeline cleanup on restart.
- Bundled CC0 scanned ground maps with normal and occlusion import, source attribution and integrity checks; metallic bronze and emissive material variants.
- Ten reactive story beats, three live objectives, urgent warnings, a paused chronicle view and narrative save/load compatibility with old v1 saves.
- A local Windows verifier and double-click launcher: Unity tests, real player build, fresh ZIP extraction, actual screenshot/frame capture, optional MP4 encoding and hardware frame-time benchmarks. Failed runs retain evidence and never return the PC's Unity license.
- 21 shared simulation/story scenarios, plus two Unity rendering-asset tests awaiting execution in the Editor.

## Validation boundary

The current .NET tests, C# syntax, terrain checksums, asset metadata and PowerShell failure-path checks pass locally and in GitHub CI. All four assemblies also compile against official Unity SDK references; the pinned package graph still needs Editor verification. See [VALIDATION.md](docs/VALIDATION.md) for exact evidence and pending checks. This chat does not expose the user's Windows filesystem, GPU, desktop or Unity session. Installing ChatGPT on the PC does not by itself change this execution environment.

Historical Windows run [50234679305](https://github.com/atxgreene/Ugh-Guys-/actions/runs/50234679305), source `93089c85354ddb9a77592d999e0cdfb78a27c019`, did import Unity, pass 14 earlier EditMode cases, build a Windows player, and render 765 frames with all four gameplay checks true. Its width gate failed at 1024 rather than requested 1280 pixels. The executable/images were not retained in that run. Subsequent source fixed the resolution gate and artifact retention. Those historical results do not validate this phase's new rendering or UI.

## Continue on the Windows machine

Run `native/Build-And-Test-Windows.cmd` from this branch with an activated Unity 6000.3.30f1 Editor and Windows Mono support. See [WINDOWS-LOCAL.md](docs/WINDOWS-LOCAL.md). Inspect the actual player and complete [ACCEPTANCE.md](docs/ACCEPTANCE.md) before calling the build playtested or releasing it. The hosted workflow remains available but needs account activation on each temporary runner.

Do not reinstall the full Editor in the restricted Linux host expecting to resolve its known licensing/display IPC restrictions. SDK reference extraction can type-check C# but cannot prove shader import or real rendering.

The [production plan](docs/PRODUCTION-PLAN.md) sets the next authored-art, animation, story, sound, performance and campaign milestones. No full-campaign, hyperrealistic-art or massive-army claim is justified by this checkpoint.
