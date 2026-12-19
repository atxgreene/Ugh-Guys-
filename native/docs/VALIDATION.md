# Verification record — River Foothold presentation phase

This record distinguishes the current source checks from historical native-player evidence. The working session is Linux; the user's Windows PC is not exposed to its tools.

| Current-phase check | Result |
| --- | --- |
| .NET SDK 8.0.428 Release compilation, warnings as errors | Passed |
| Shared gameplay/story scenarios through .NET JSON | 21 / 21 passed |
| C# 9 source parsing | 15 files, zero syntax errors |
| Browser/native catalog parity | 16 definitions verified |
| Unity metadata | 35 GUIDs verified |
| Bundled terrain asset SHA-256 and size checks | All three original maps match their source manifest |
| PowerShell parser | All three build/verification scripts passed |
| Verifier failure-retention test with a real failed process | Passed on Linux/PowerShell 7.4.13: failed report and checksums retained; no player fabricated |
| Current Unity SDK reference compilation | Passed: Core, Runtime, Editor and Tests assemblies, zero compiler diagnostics |
| Current Editor import / package resolution / shader compilation | Not executed |
| Current Unity EditMode tests | Not executed; 21 shared cases plus 2 rendering-asset checks are ready |
| Current Windows player and screenshot/video capture | Not executed |
| Current graphics quality, audio, input, save/restart in player | Not playtested |
| Current rendered frame times on user's GPU | Not measured |

GitHub [Native simulation run 50440161520](https://github.com/atxgreene/Ugh-Guys-/actions/runs/50440161520) independently passed the catalog, terrain, metadata, PowerShell failure-path and 21 scenario checks for implementation commit `598aaac93e8e79e68d96d837e44defcbf857ee78`.

The SDK compile used modular Unity 6000.3.30f1 engine/Editor references, .NET Standard 2.1 references, rendering assemblies from the Editor's bundled 3D template cache, and Unity's `com.unity.ext.nunit` 2.0.5 reference. All four project assemblies compiled separately as C# 9. The official Editor archive's size and published integrity value were checked before extracting references. The template's source lockfile names URP 17.0.1, while this project requests 17.3.0; the reference compile therefore does not prove the project's pinned package graph. Current URP 17.3 public APIs were also checked against their official documentation. Actual 17.3 package resolution, shader variants and rendering remain Editor checks.

The PowerShell failure test uses an in-memory copy with only the Windows OS preflight removed and a process that exits unsuccessfully. It exercises error reporting and evidence retention; it does not emulate Unity or establish Windows process compatibility. The Windows script itself retains the OS preflight.

## Historical native evidence

Hosted Windows run [50234679305](https://github.com/atxgreene/Ugh-Guys-/actions/runs/50234679305) built source `93089c85354ddb9a77592d999e0cdfb78a27c019` with Unity 6000.3.30f1. It imported the project, passed 14 earlier EditMode tests, produced a Windows x64 player and executed the extracted executable. The capture report recorded 765 real frames at 1024×720, all four gameplay checks true (construction, training, combat, save restoration), and no errors. The graphics device was Microsoft Basic Render Driver / Direct3D 11.

The run failed its then-1280-pixel width gate. Executable and image outputs were not retained, so it did not deliver a downloadable build or screenshots. Later source requests 1024×720 and retains artifacts on later failures. This historical run does **not** validate the new rendering, textures, narrative UI or local verifier in the current phase.

## Simulation benchmark

The presentation-phase .NET benchmark used a 20 Hz simulation, one-second warmup and 600 measured ticks. Added combat units had inflated HP to sustain load. No rendering or real-time player execution was measured.

| Added combat units | Mean ms / tick | p95 ms / tick | Maximum ms / tick |
| --- | ---: | ---: | ---: |
| 50 | 0.506 | 0.637 | 3.160 |
| 100 | 0.724 | 1.851 | 5.014 |
| 200 | 2.320 | 3.406 | 9.287 |

These figures are host-dependent simulation timings, not FPS estimates or a supported maximum army size.

## Coverage

The original 14 scenarios cover resource conservation, construction, navigation, production, supply, ownership, hero progression, abilities, saves, fog, AI, outcomes, research and invalid schemas. Seven new scenarios cover actual mission progression, queued/current dialogue save continuity, visibility-gated discovery and raid warnings, urgent interruption/resumption, one-shot dialogue, both endings, and old/malformed narrative-state migration.

Two Unity-only cases validate serialized post-processing/sky/ground resources and linear/HDR/shadow pipeline configuration. They inspect prepared assets; even passing them cannot establish the visual appearance of a rendered player.

Use [WINDOWS-LOCAL.md](WINDOWS-LOCAL.md) to produce current native evidence, then complete [ACCEPTANCE.md](ACCEPTANCE.md). Record the exact source commit and whether the working tree was dirty.

## API references used

- [Pinned Unity release](https://unity.com/releases/editor/whats-new/6000.3.30f1), revision `2fdaaa454674`, verified against Unity's release API.
- [Unity 6.3 command-line arguments](https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/command-line-arguments/editor).
- [URP 17.3 pipeline asset API](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.3/api/UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset.html).
- [Unity's URP 6000.3 source branch](https://github.com/Unity-Technologies/Graphics/tree/6000.3/staging/Packages/com.unity.render-pipelines.universal).
- [Unity Test Framework 1.6](https://docs.unity3d.com/Packages/com.unity.test-framework@1.6/manual/index.html).

Next, execute [ACCEPTANCE.md](ACCEPTANCE.md) in the actual Editor and Windows player and append real results here.
