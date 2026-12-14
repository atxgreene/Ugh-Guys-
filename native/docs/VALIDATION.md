# Verification record

This record covers the initial Unity native source prototype. It separates executed checks from checks that require Unity.

| Check | Result |
| --- | --- |
| Core C# compilation, .NET SDK 8.0.428, Release | Passed, warnings treated as errors |
| Shared gameplay scenarios through the .NET adapter | 14 / 14 passed |
| C# 9 parsing of all ten Unity source files | Passed, zero syntax errors |
| Exported roster parity with `src/data.js` | 16 definitions verified |
| Committed Unity asset metadata | 24 GUIDs verified |
| Shell build script syntax | Passed |
| Existing browser production build | Passed |
| Existing browser counter-balance audit | Passed |
| Unity package resolution and Editor API compilation | Not run |
| Unity EditMode scenarios with `JsonUtility` | Not run |
| Unity rendering, UI, input, and audio | Not run |
| Windows player build and execution | Not run |
| PowerShell packaging on Windows | Not run |
| Rendered FPS / GPU performance | Not measured |

The VM is Debian 13 x86_64 on an Intel Xeon Platinum 8573C. It had neither Unity Editor nor a license in the checked standard locations. The .NET SDK was installed to execute the engine-independent simulation. No Windows executable was produced. The C# syntax pass does not validate Unity API names, assembly references, shader variants, scenes, or runtime rendering.

The SDK is explicitly selected by the root `global.json`. This prevents a newer SDK preinstalled on a CI runner from supplying compiler assemblies that target a newer runtime than the net8.0 test executable.

## Simulation benchmark

Release .NET build, 20 Hz simulation, one-second warmup, 600 measured ticks (30 simulated seconds). Each load adds the stated number of high-HP combat units to the standard battlefield so they remain active. There is no Unity rendering in this measurement. Shared VM scheduling and garbage collection can affect the maximum.

| Added combat units | Mean ms / tick | 95th percentile ms / tick | Maximum ms / tick |
| --- | ---: | ---: | ---: |
| 50 | 0.725 | 1.094 | 2.858 |
| 100 | 0.743 | 1.144 | 2.073 |
| 200 | 3.155 | 4.065 | 32.925 |

These results are not FPS estimates and do not establish a maximum supported army size.

## Covered scenarios

Harvest conservation and delivered resources; construction payment, overlap rejection, completion, and HP; pathfinding around existing and newly placed structures; production completion and faction checks; queued supply and cancellation refunds; command ownership and visibility; hero rank gates, one-hero limit, permanent path, and mastery; damage, friendly-fire avoidance, ability/rite cooldowns, and repairs; save round trips and continued economy; persistent exploration; AI gathering, buildings, and training; both match outcomes; upgrade costs and completion; unsupported save-version rejection.

## API references used

- [Pinned Unity release](https://unity.com/releases/editor/whats-new/6000.3.30f1), revision `2fdaaa454674`, verified against Unity's release API.
- [Unity 6.3 command-line arguments](https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/command-line-arguments/editor).
- [URP 17.3 pipeline asset API](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.3/api/UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset.html).
- [Unity's URP 6000.3 source branch](https://github.com/Unity-Technologies/Graphics/tree/6000.3/staging/Packages/com.unity.render-pipelines.universal).
- [Unity Test Framework 1.6](https://docs.unity3d.com/Packages/com.unity.test-framework@1.6/manual/index.html).

Next, execute [ACCEPTANCE.md](ACCEPTANCE.md) in the actual Editor and Windows player and append real results here.
