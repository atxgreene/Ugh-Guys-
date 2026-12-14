# Native development checkpoint

## Implemented

The first Unity project and Covenant skirmish source now live in `native/unity`. The project pins Unity 6000.3.30f1 and URP 17.3.0. Core C# is independent of Unity, with a shared .NET/Unity test suite and browser-data export. The committed scene references the runtime bootstrap. Editor preparation creates the rendering assets and configures builds. Windows packaging includes all runtime files and a checksum.

## Verification boundary

The .NET core was compiled and gameplay scenarios executed in the development VM. Unity-facing files were parsed for C# syntax and inspected against official API sources. No activated Unity Editor was available. Unity import, API compilation, rendering, Unity JSON tests, Windows builds, and standalone playtesting are pending. There is no downloadable native executable from this checkpoint.

The VM had no Unity installation or license at the checked standard locations. Unity Personal activation requires Unity Hub sign-in. No user credentials or activation were requested, and no license bypass was attempted. The source work does not depend on that activation.

## Exact continuation

1. Fetch this branch and add `native/unity` to an activated Unity 6000.3.30f1 Editor with Windows Build Support (Mono).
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
