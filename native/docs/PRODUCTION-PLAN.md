# Production direction: The river remembers

The target is a grounded, mythic Bronze Age RTS with a dreadful sky and human stakes. The quality bar is a tightly authored chapter that earns expansion. A large map, a bloom filter, or a high shadow setting alone cannot supply that quality.

## Playable opening

Parker brings the Covenant to a river crossing where the dead have begun returning upstream. Refugees shelter in the city. The player must secure production, raise a watch, repel the clans and break their Hearth. The first supernatural discovery is small and wrong: a stone casts its shadow toward the sun. Victory reveals a warning in the Covenant's own script: “WE WERE SEEN.”

The implemented skirmish contains ten reactive text beats and three objectives. Events follow actual construction, unit count, visibility and city health; danger interrupts exposition. The chronicle remembers the sequence across saves. Refugee characters, the anomalous shadow prop, voiced performances and a campaign transition are **planned authored content**, not implemented scenes. Keep the existing Parker/Nimrod/Conner/Greene campaign canon when expanding.

## Visual direction and current implementation

Late sun, cool ambient fill, dusty earth, heavy basalt, restrained bronze highlights and blue Covenant cloth. Shadows must communicate depth without hiding orders or enemies. UI stays legible above the grade. Current source adds linear-light rendering, ACES, bloom, a subtle vignette, a procedural sky, scanned ground maps and three quality presets. Models remain procedural placeholders. There is no ray tracing, volumetric fog, physical water, cinematic character rig or virtualized geometry in this phase.

| Preset | Internal resolution scale | MSAA | Sun shadow map | Cascades | Shadow distance | Post-processing |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| Performance | 80% | 1× | 1024 | 1 | 48 m | Off |
| Balanced | 100% | 2× | 2048 | 2 | 90 m | On |
| Cinematic | 100% | 4× | 4096 | 4 | 120 m | On |

These are requested render settings, not performance claims. The shadow toggle uses the actual light and URP shadow distance. Runtime pipeline clones are disposed and global rendering state restored on restart. Surface texture licenses and exact checksums are recorded in the repository.

## Required gates before expanding scope

1. **Prove the native player.** Run the local Windows verifier, inspect screenshots and the complete capture, then play the acceptance checklist. Compare all presets at 1080p on recorded hardware. Fix shader, input, HUD and save/restart failures before adding systems.
2. **Author one landmark.** Replace the City Center with modular Mesopotamian stonework, doors, worn stairs, cloth and functional scale references. Add deliberately composed riverbanks, a road and a distant skyline. Bake or probe lighting only after geometry is stable. No decorative geometry may disagree with navigation or visibility.
3. **Author one complete unit.** Rig a Covenant spearman with idle, walk, run, attack, hit and death; add readable anticipation, foot planting, weapon contact and consistent unit scale. Build LODs, collision and material budgets before multiplying variants.
4. **Finish one mission.** Add refugee actors, environmental discoveries, checkpoint recovery, difficulty tuning and the first campaign transition. Test losses, recovery and interrupted objectives. Voice and subtitles must communicate the same facts; never reveal enemies through fog accidentally.
5. **Add sound and combat weight.** Replace synthetic placeholder pulses with licensed material-specific impacts, layered battlefield ambience, distance attenuation and a restrained adaptive score. Preserve accessibility and audio controls.
6. **Profile and scale.** Capture frame-time distributions and CPU/GPU profiles for real battles. Investigate draw calls, shadow casters, animation, path replanning and allocation separately. Pursue instancing, LODs, culling, pooling or Jobs/Burst where measurements justify them. Define a supported unit count from results rather than marketing language.
7. **Expand the campaign and factions.** Port each remaining browser mission and roster with its own acceptance tests. Network/replay work follows an explicit deterministic simulation protocol and independent tests; it is not implied by a local build.

A release candidate needs repeatable clean builds, playable start-to-finish missions, stable saves, accessibility controls, licensed assets, performance evidence, crash-free soak tests and human review of animation, lighting, audio and pacing. This repository phase supplies infrastructure and an improved prototype, not a completed AAA production.
