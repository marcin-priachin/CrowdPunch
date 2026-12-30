# Crowd Punch grounded planar solver

The V5 core extends the isolated V4 solver with the full baked static arena and per-body collision radii. The game enables it for eligible fixed steps through **Game Runtime Settings → Crowd Physics → Use Planar Crowd Physics**. Turning the setting off and rebaking restores the original Unity path.

## Campaign replay

The release comparison used the previous 284 launch inputs from 144 first-wave layouts across 18 levels, with 3–48 enemies each. The same 149 captures were available, with the original five exclusions retained. There were 144 aligned shots, 107 radial shots, 18 wall shots and 15 island shots. Each launch used 90 m/s and each replay lasted 200 ms. Baseline revision `6900eaa986c556094d3c00d54d5ac751b58cd09a`. The two V4 source files and the original Unity baseline were checked against their manifests. All three V5 solver files were checked byte for byte against the game.

Unity and V5 used the captured body poses, velocities, spin, baked colliders, yaw inertia, collision filters and full static geometry. The layouts include meshes, compound shapes, convex obstacles and boxes. Enemy diameters span 0.90–1.20 m. V4 still used 1 m discs and two forward planes. An additional timed Unity control used the simplified world. V5 applies contact and distance queries to the actual shape in local space, with the bounds used only for culling. It sweeps relative disc paths selectively, distributes momentum through the existing compression model and keeps the V4 restitution of 0.75 and friction of 0.05.

| Measure | Unity Physics | V4 | V5 |
|---|---:|---:|---:|
| Shots with a center beyond the nominal floor by over 1 mm | 2 | 19 | 0 |
| Launched bodies making qualifying static contact, summed over shots | 118 | 58 | 115 |
| Shots where the original launch hit a static solid | 66 | 34 | 66 |
| Distinct recipients summed over shots | 356 | 359 | 369 |
| Mean maximum chain depth on aligned shots | 1.73 | 1.74 | 1.74 |
| Mean recipient speed change against idle on aligned shots, summed per shot, m/s | 80.72 | 84.01 | 83.52 |
| Changed target sets at 30 or 120 Hz vs 60 Hz | 81/568 | 3/568 | 3/568 |
| Changed target sets under a half-degree aim change | 20/568 | 42/568 | 48/568 |
| Exact final states on repeats, reordered inputs and other processes | 2,272/2,272 | 2,272/2,272 | 2,272/2,272 |

**Interpretation.** V5 recovered the missing banks and retained V4's timestep stability. On L28_24_0_island and L68_40_1_island the near-face bank occurred on the same tick as Unity, at 83.3 and 66.7 ms. The nominal floor check measures center excursions only. It cannot certify every boundary or every possible shot.

Small changes in aim can still alter downstream chains. Target sets differed from Unity on 53 of the 284 base shots and from V4 on 13. The median immediate reverse velocity component for the 17 direct wall contacts was 67.5 m/s with both planar versions and 34.86 m/s with Unity. The arcade rebound remains stronger against these meshes. Trial repeatability is same-machine evidence. At 30 Hz both planar versions split the tick internally for crowds of four or more.

Transfer requires 1.5 N·s and potential damage requires 2 N·s. The replay compares normal impulses against Unity's estimated impulse, keeps the strongest contact per pair per tick, then traverses launch chains. It excludes AI after launch, gameplay-specific contact rules, player input, armor, lethal damage, recovery, scoring, presentation and frame rendering. The real game retains those systems.

## Release timing

Windows 11, Core i9-14900KF, Unity 6000.6.11f1, Burst, headless Windows x64 release. Each cell shows mean / p95 in microseconds per synchronized physics step. Six player processes ran 490,752 measured steps across four paths. Each worker count contributed 61,344 timings per path. Timing includes scheduling and job completion. Input load, resets, diagnostics and I/O are outside the timer.

| Job workers | Unity with geometry | V4 | V5 | Unity mean / V5 |
|---|---:|---:|---:|---:|
| 4 | 72.36 / 92.8 | 4.93 / 8.6 | 12.81 / 22.1 | 5.65x |
| 31 | 173.98 / 262.7 | 5.20 / 9.5 | 14.31 / 24.4 | 12.16x |

There were no sweep budget exhaustions, measured managed allocations or collections in those timing loops. The standalone planar path reuses its native workspace and cached static shapes. The integrated path retains Unity world construction, queries and export. The standalone ratios describe the replay only.

## Integrated physics checks

The game uses the same solver sources for grounded, centered, upright, unit-mass enemies. Physics initialization, queries and motion export remain in Unity. The game selects one simulation path per step, preserving the original index mapping. It validates the full result before committing. Airborne and kinematic enemy motion, committed motors, joints, scripted contacts, planted resistance hits and unsupported bodies go through Unity Physics. Ranged projectile triggers with no independent motion retain their original slots and scripted arc. See the architecture notes for the selection rules.

**Controlled Editor comparison.** Each path ran three blocks of 120 timed steps after 24 warm-up steps per block at 60 Hz. The six blocks alternated in the order planar, Unity, Unity, planar, planar, Unity. A 90 m/s launch into a mixed-radius grid with one wall restarted every twelve steps. Only the physics group update and completion of tracked jobs were timed. This includes world setup, the production solver selector, solver, contact export and motion export. Downstream combat, scene rendering and input were outside this timer. Editor load and instrumentation affect the absolute times. This is a separate synthetic test from the release replays.

| Bodies | Unity mean, microseconds | Integrated planar mean, microseconds | Ratio |
|---|---:|---:|---:|
| 3 | 1,079.47 | 300.34 | 3.59x |
| 24 | 1,156.88 | 385.41 | 3.00x |
| 48 | 1,133.07 | 432.54 | 2.62x |

**Regression checks.** Unity Edit Mode passed 17 planar tests and 638 additional tests selected by Launch. These cover COMBAT-002/003/012/018, filtered pairs, both radii on a swept graze, spin, mesh branches, scaled and rotated thin walls, reordered same-step transfer and damage, planted targets, scripted projectile slots, stale contacts and repeated solver switches. Unity compilation and the generated C# project builds also passed.

**Play Mode.** In First Line the planar branch ran on three grounded enemies. A controlled injected launch toward the nearest enemy transferred punch sequence 773 to a depth-one recipient, with 78.75 N·s of impulse. This was an instrumented launch in an Editor preview. It did not exercise human input or establish subjective feel. In Changing Sides, the planar branch stayed active with 16 enemies and three scripted projectile triggers. After restarting the preview, a second injected 90 m/s launch transferred the same test sequence to a depth-one recipient at 77.23 N·s. The branch was also active with 24 enemies present. An earlier diagnostic assumed the first dynamic slot was an enemy and stopped on a projectile. The repeated probe explicitly checked component types. Editor command timeouts during loads were retried after scene initialization.

## Verification environment

Unity CLI 1.4.0 with the Agent B Editor and a separate headless lab project. The local Unity skill references used were `unity-cli.md`, `build-run-test.md`, `unity-pipeline.md`, `connectivity.md` and the command pages `commands/build-and-compilation.md`, `commands/editor-lifecycle-and-observability.md`, `commands/scripts.md`, `commands/runtime.md` and `commands/wait.md`. The current design, open questions and architecture documents guided the integration. No new gameplay or performance target was adopted.
