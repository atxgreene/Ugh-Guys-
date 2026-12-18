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
| Core, runtime, and Editor C# compiled against installed Unity SDK | Passed on December 17, 2026; fixed URP settings visibility and shadow enum ambiguity |
| Unity Editor and Windows Mono module installation | Passed; official archive sizes and MD5 values verified |
| Actual Editor startup and project import | Blocked before import; licensing IPC fails, exit 199 |
| Unity package resolution, assembly-definition graph, and shader compilation | Not run |
| Unity EditMode scenarios with `JsonUtility` | Not run |
| Unity rendering, UI, input, and audio | Not run |
| Windows player build and execution | Not run |
| PowerShell packaging on Windows | Not run |
| Rendered FPS / GPU performance | Not measured |

The initial simulation checks used Debian 13 x86_64 on an Intel Xeon Platinum 8573C, without Unity installed. On December 17, 2026, the official Unity Editor and Windows build module were installed. The current VM denies Unix socket creation, which prevents both Unity licensing IPC and display startup. The Editor exits before importing the project. No Windows executable or gameplay capture was produced. See [VM-INSTALLATION.md](VM-INSTALLATION.md).

The additional SDK check used the installed Editor's Roslyn compiler, .NET Standard 2.1 references, Unity module assemblies, and its bundled URP template assemblies. It compiled `Watchers.Core`, `Watchers.Runtime`, and `Watchers.Editor` separately as C# 9 libraries with no compiler errors. The bundled URP package is 17.3.0. This is a C# API check, not a successful Editor import: package resolution, actual assembly-definition references, scene serialization, shader variants, Unity tests, and runtime behavior still need validation.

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
