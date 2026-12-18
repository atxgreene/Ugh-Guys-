# Native development checkpoint

## Implemented

The first Unity project and Covenant skirmish source now live in `native/unity`. The project pins Unity 6000.3.30f1 and URP 17.3.0. Core C# is independent of Unity, with a shared .NET/Unity test suite and browser-data export. The committed scene references the runtime bootstrap. Editor preparation creates the rendering assets and configures builds. Windows packaging includes all runtime files and a checksum.

## Verification boundary

The .NET core was compiled and gameplay scenarios executed in the development VM. On December 17, 2026, Unity 6000.3.30f1 and Windows Mono build support were installed and verified. The core, runtime, and Editor assemblies also compiled against the installed SDK using its Roslyn compiler. This caught and fixed URP setup API errors. This SDK check does not perform Unity package resolution, scene import, shader compilation, or playtesting.

The actual Editor launch exits with code 199 because the VM rejects the local Unix sockets needed by Unity's licensing service. The display server cannot open its local sockets either. Permission escalation is disabled. Unity CLI 1.4.0 was installed with telemetry disabled; its browser sign-in was cancelled once the VM restriction was confirmed. No license was activated. Signing in alone cannot fix this host restriction. See [VM-INSTALLATION.md](docs/VM-INSTALLATION.md) for the evidence and installed paths. There is still no native executable, gameplay screenshot, or gameplay video from this checkpoint.

## Exact continuation

The hosted Windows run [50234679305](https://github.com/atxgreene/Ugh-Guys-/actions/runs/50234679305), source `93089c85354ddb9a77592d999e0cdfb78a27c019`, successfully installed and activated Unity, imported the project, passed all 14 Unity EditMode scenarios, and built Windows x64. The extracted executable rendered all 765 demo frames with no logged errors and passed construction, training, combat, and save-restoration checks. Its capture report failed only because the hosted desktop clamped the requested width from 1280 to 1024 pixels. That run did not publish its executable or images. The workflow now requests and validates 1024×720, and preserves files for review if a later verification gate fails. A new runner needs a new Unity sign-in before producing the final downloadable artifacts.

The next execution route is the **Native Windows player** GitHub Actions workflow. It includes account sign-in, Editor import, EditMode tests, Windows packaging, and an actual standalone capture sequence. See [WINDOWS-CI.md](docs/WINDOWS-CI.md). The added runtime capture code passes SDK compilation; all 14 shared scenarios pass in an additional local .NET 6 harness using the installed SDK runtime, and the demonstration's construction/training timing was checked. The hosted workflow and its graphics capture still need to execute successfully before a native download can be delivered.

1. Use a Windows machine or build runner that permits Unity's normal licensing and local IPC services. Fetch this branch and add `native/unity` to an activated Unity 6000.3.30f1 Editor with Windows Build Support (Mono). Do not repeat the download in this restricted VM expecting that to resolve the launch failure.
2. Let import finish, use **Watchers → Open Battlefield**, and fix any Editor compile/import issues before treating the project as runnable.
3. Run the Unity EditMode scenarios, then the full native acceptance checklist in `docs/ACCEPTANCE.md`.
4. Run `native/tools/build.ps1`, launch the real player, and collect the rendered benchmarks. Attach the ZIP, SHA-256, and actual gameplay captures to the review.

Core checks, from the repository root:

```sh
node native/tools/export-data.mjs --check
python3 native/tools/metadata.py --check
dotnet run --project native/tests/Watchers.SimTests.csproj -c Release -- --benchmark
```

## Next milestones

1. Resolve Editor/player validation issues, improve input feel and readability, and measure real render cost.
2. Refine movement for large units and dense groups, strengthen save validation, replace prototype UI where needed, and add unit/attack animation.
3. Add the full Covenant roster and upgrades, then a complete Nephilim roster, then the Watcher Remnant with faction-specific mechanics.
4. Port campaign missions and boss behaviors one act at a time, preserving the browser story and progression.
5. Improve world art, lighting, sound, and cinematic presentation based on playtests.
6. Expand unit counts based on CPU/GPU profiles. Introduce Jobs/Burst only for measured bottlenecks.
7. Establish and test the replay/network protocol before implementing multiplayer.
