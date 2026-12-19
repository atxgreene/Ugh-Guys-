# Native player acceptance

These are pending checks. Record the build commit, Unity version, OS, hardware, resolution, log path, and outcome when running them. Source inspection and .NET tests do not substitute for these checks.

- [ ] Import the pinned project with no compiler errors or missing scripts; run the Unity EditMode suite using `JsonUtility`.
- [ ] Open Battlefield, enter Play mode, begin the skirmish, skip and complete the opening. Mission time and resource income remain held during the opening.
- [ ] Pan, rotate, zoom, click/box select, add to selection, bind/recall groups, use minimap, and issue attack-move without click-through from menus.
- [ ] Assign workers to all three resources; verify trips, deposits, depletion, housing, and supply. Place a building across an existing route and verify repathing.
- [ ] Build barracks, foundry, and temple. Produce troops, cancel a queued unit, change a rally point, and finish Tempered Bronze. Observe construction damage and destruction.
- [ ] Train Nimrod, earn levels through nearby allied combat, choose each path in separate games, and verify level-five effects.
- [ ] Observe AI workers, buildings, production, a raid, and home defense. Complete both a victory and a defeat.
- [ ] Save during gathering, construction, research, and training; restart the process and load. Verify state and continued progress, including fog and cooldowns.
- [ ] Pause/settings/help/chronicle/return-to-menu/restart behave correctly; reduced motion, audio, sunlight, shadow toggle and quality preset persist. Simulation remains paused in settings/help/chronicle.
- [ ] Dialogue appears once at actual milestones; urgent raid/city warnings interrupt exposition. Saving with a queued line and loading resumes it. J opens the chronicle without click-through. Check objective, dialogue, ending and settings layouts at 1024×720 and 1920×1080.
- [ ] Inspect Performance/Balanced/Cinematic, changing presets during play and after loading. Check terrain normal-map orientation, mip stability, shadow acne/peter-panning, sky, fog transparency, emissive effects and tone mapping. Restart three times and check for duplicate cameras, lights or volumes.
- [ ] Inspect lit materials, transparent fog, minimap orientation, selection rings, health bars, projectile effects, and audio in a Windows standalone build.
- [ ] Run the 50/100/200-unit rendered benchmarks at 1920×1080; record actual frame and simulation times and the worst frame, not a claimed target FPS.
- [ ] Extract the packaged ZIP into a new folder and launch successfully without Unity installed. Verify README, runtime files, and SHA-256.

Do not mark the last step complete based solely on the existence of an `.exe`.
