# V5 secondary launches and campaign benchmark

**In the two nominal diagnostic passes V5 recorded 34 transfers against Unity's 35.** The previous V5 had 29 against 39. Average maximum chain depth per punch that directly launched a body moved from 1.52 to 1.65, close to the fresh Unity control's 1.66. For launches with a recorded collision impulse, median speed moved from 47.01 to 57.85 m/s against 56.53 m/s in Unity. Timed fallback stayed near 10% and the updated V5 mode averaged 3.3% higher paired throughput than Unity on this machine.

**The match is incomplete.** V5 still concentrates transfers into fewer punches and can reach greater depths. Including the special launches with no recorded collision impulse, median secondary speed was higher than Unity's and farther from it than in the previous V5 sample. Timing, transfer locations and repeatability varied. These are scripted campaign openings, with different fights in each sample.

## Primary comparison

The two nominal diagnostic visits per encounter use the same input script. Earlier results are from [the expanded-coverage benchmark](PlanarCampaignCoverage.md). The fresh control and new V5 used the same updated executable. The two Unity samples show how much results can vary even with the native solver.

| Measure | Earlier Unity | Earlier V5 | Fresh Unity | New V5 |
| --- | ---: | ---: | ---: | ---: |
| Accepted punches | 308 | 307 | 319 | 298 |
| Body hits including block-only | 54 | 65 | 62 | 61 |
| Direct launches | 37 | 50 | 50 | 48 |
| Punches producing transfers | 22 | 20 | 26 | 20 |
| Transfers | 39 | 29 | 35 | 34 |
| Transfers per direct launch | 1.05 | 0.58 | 0.70 | 0.71 |
| Transfers over equal fixed-tick windows | 35 | 26 | 32 | 33 |
| Mean deepest chain per direct-launch punch | 1.86 | 1.52 | 1.66 | 1.65 |
| Deepest transfer | 4 | 3 | 3 | 5 |
| Deepest chain including explosions | 4 | 3 | 4 | 6 |
| Median ticks to first transfer | 13 | 14 | 25 | 13.5 |
| Explosion launches | 12 | 8 | 12 | 8 |
| Confirmed banks across all launches | 68 | 114 | 85 | 81 |
| Scored defeats | 82 | 77 | 95 | 84 |
| Player deaths | 5 | 3 | 3 | 5 |

A direct launch has depth one. The two fresh samples contained 47 Unity punches and 46 V5 punches with direct launches. The mean per punch includes punches with direct launches and no transfer, and counts the deepest observed descendant, including explosions. A single punch can launch multiple enemies. The distribution of per-punch depth still differs, despite the close averages. The first-transfer delay uses only punches that produced a transfer. In this sample V5's median was 225 ms against 417 ms with Unity. That gap increased from the earlier comparison. Equal-window counts truncate each pair at the shorter fixed-step duration, giving 15,488 ticks per mode in the new comparison and 15,195 previously. These equal windows also recorded 81 banks for each mode and still allow different enemy and player paths.

### Secondary speed and chain depth

The existing benchmark counts every player-owned EnemyCollision transition as a transfer. The ordinary contact resolver assigns LastPropagationImpulse. Linked Pair and Dasher rules can create the same transition without that field. The positive-impulse rows isolate recorded physical transfers. All speeds are horizontal at the observation tick.

| Metric | Earlier Unity | Earlier V5 | Fresh Unity | New V5 |
| --- | ---: | ---: | ---: | ---: |
| All / Secondary launches | 39 | 29 | 35 | 34 |
| All / Mean speed (m/s) | 43.88 | 51.48 | 49.47 | 54.83 |
| All / Median speed (m/s) | 35.95 | 42.92 | 40.65 | 47.59 |
| All / 90th percentile (m/s) | 78.75 | 97.46 | 88.36 | 98.57 |
| All / Fastest (m/s) | 112.22 | 161.12 | 121.11 | 161.26 |
| All / Transfers at depth 3 or higher | 11 | 6 | 6 | 10 |
| All / Deepest transfer | 4 | 3 | 3 | 5 |
| Positive impulse / Secondary launches | 26 | 24 | 25 | 28 |
| Positive impulse / Mean speed (m/s) | 57.25 | 57.45 | 59.92 | 62.62 |
| Positive impulse / Median speed (m/s) | 58.97 | 47.01 | 56.53 | 57.85 |
| Positive impulse / 90th percentile (m/s) | 78.80 | 97.46 | 101.45 | 101.02 |
| Positive impulse / Fastest (m/s) | 112.22 | 161.12 | 121.11 | 161.26 |
| Positive impulse / Transfers at depth 3 or higher | 5 | 4 | 3 | 8 |
| Positive impulse / Deepest transfer | 4 | 3 | 3 | 5 |

The median for positive-impulse launches moved closer to native, as did their 90th percentile. The all-transfer median moved away. Special zero-impulse launches were 10 of 35 in the new control and 6 of 34 in V5. The full nominal distributions differed by 5.64 m/s, similar to the previous V5's 5.69 against this same control. Among positive impulses the difference narrowed from 8.63 to 4.94 m/s. These values use the area between the empirical cumulative distributions, equivalent to the mean absolute distance between corresponding quantiles. The comparisons are descriptive and based on small samples.

### What the solver handled

In nominal V5 mode the planar solver handled **21 of 34** transfers, including **20 of 28** with a recorded impulse. It handled 3,666 of 4,258 player-owned flight ticks and 73 of 81 banks. The other 13 transfers occurred during fallback, eight on ticks without a ground lock and five during active dashes.

| Nominal transfer outcomes | Unity control | V5 mode, planar ticks | V5 mode, fallback ticks |
| --- | ---: | ---: | ---: |
| Transfer events | 35 | 21 | 13 |
| Transfers at depth 3 or higher | 6 | 4 | 6 |
| Peak transfer speed | 121.11 m/s | 107.73 m/s | 161.26 m/s |
| Deepest transfer | 3 | 4 | 5 |
| Deepest chain including explosions | 4 | 4 | 6 |

In Firebreak, repeat 0, tick 474, an active Dasher caused fallback for the 161.26 m/s event. In repeat 1, ticks 402 and 410, a missing ground lock caused fallback on depth-five transfers. The depth-six explosion on tick 444 occurred during an active dash. The deepest planar transfer was depth four in Changing Sides, repeat 1, tick 998. A chain can cross branches. These labels identify the solver on the event tick only. Earlier motion affects later contacts, so the complete V5-mode results remain the comparison that matters.

### Why there were two revisions

The first revision corrected motor timing. It produced 44 nominal transfers and 113 banks against 35 and 74 in its control. Free bodies still rebounded using a constant coefficient. The final revision also combines actual surface materials. Secondary flight exposure went from 31.2 flying body-seconds in the preceding V5 build to 49.35 in the motor-only trial and 27.47 in the final build. Fresh Unity measured 26.53. For secondary bodies alone, the final sample recorded 23 banks against Unity's 36. The separate fights prevent attributing the entire difference to one change. The material tests below isolate the response at contact. Only the final release build is included in the timing comparison.

### Sensitivity to aim

With +0.5 degree yaw alone, V5 produced 13 transfers against 19, and reached transfer depth three against four. Across all three diagnostic passes the earlier V5 produced 45 transfers, the new V5 produced 47 and the fresh Unity control produced 54. The new V5 had 12 transfers at depth three or higher against Unity's 13, up from nine previously. In that pooled sample the 90th-percentile secondary speed fell from 133.22 to 98.57 m/s against Unity's 78.96 m/s. The combined speed distribution difference against fresh Unity decreased from 10.83 to 6.61 m/s. The yaw variation is a sensitivity check, separate from the primary nominal comparison.

## Fallback, performance and predictability

During the timed visits V5 handled **15,089 of 16,819 steps**. Fallback was **1,730 / 16,819 (10.29%)** against 1,641 / 16,109 (10.19%) in the preceding revision and 65.18% before coverage was expanded. The first blockers were 1,003 active dashes, 724 unlocked ground constraints and three planted-resistance contacts. No motor, defeated collider, special listener, invalid motion or sweep-budget rejection occurred in the timed sample. Within fights the branch switched 45 times, previously 38.

- In the next 12 ticks after a non-blocked enemy hit V5 handled 503 / 533 steps (94.4%), previously 519 / 543 (95.6%).
- At 24 or more enemies fallback was 337 / 2,193 (15.4%), previously 211 / 1,553 (13.6%).
- In all five V5 passes including the yaw variation, fallback was 4,143 / 40,671 (10.19%). In nominal diagnostics the planar solver handled 2,118 / 2,317 motor ticks, 4,126 / 4,710 suspended-collider ticks and 1,758 / 2,487 ticks with linked endpoints. Those groups can overlap.

| Matched full-game timing | Unity | V5 including fallback |
| --- | ---: | ---: |
| Matched samples | 189,825 | 193,105 |
| Mean frame interval | 1.334 ms | 1.305 ms |
| Median | 1.202 ms | 1.183 ms |
| 95th percentile | 2.274 ms | 2.186 ms |
| 99th percentile | 3.191 ms | 3.236 ms |
| Over 16.67 ms | 10 | 7 |
| Offscreen throughput | 750 frames/s | 767 frames/s |

The pooled frame interval weights frames equally. Averaging the paired throughput changes by encounter gives **+3.31%**, with a 95% level-bootstrap interval of +1.12% to +5.80%. V5 was faster in 17 / 24 pairs. The two orders averaged +2.64% and +3.99%. This measures this machine and play script. It does not isolate solver CPU cost or predict on-monitor FPS. Timed fights recorded 303 / 325 punches, 67 / 57 body hits, 87 / 90 scored defeats and four player deaths each for Unity / V5.

All 12 opening position sets matched in both nominal replays. Hit/miss changed on 17 / 143 paired Unity punches (11.9%) against 18 / 131 V5 punches (13.7%). Transfer counts changed on 7 / 143 against 9 / 131 and depth changed on 16 / 143 against 19 / 131. Known recipients changed on 14 / 21 against 15 / 23. With half a degree of yaw, hit/miss changed on 20 / 139 against 20 / 126. These results show no clear repeatability advantage.

## Encounter detail

The table uses global campaign indices. Transfers and maximum transfer depth come from nominal diagnostics. A dash means no transfer. Fallback and mean frame times are from the two timed pairs. Positive throughput differences favor V5.

| Campaign encounter | Old transfers | Unity | New V5 | Transfer depth (old / Unity / new) | Fallback | Unity ms | V5 ms | Throughput change |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 01 First Line | 0 | 2 | 0 | - / 2 / - | 0.0% | 1.206 | 1.065 | +13.2% |
| 02 Choose the Angle | 0 | 4 | 0 | - / 2 / - | 0.0% | 1.100 | 1.060 | +3.7% |
| 07 Through the Opening | 1 | 2 | 0 | 2 / 2 / - | 0.0% | 1.241 | 1.162 | +7.0% |
| 08 Changing Sides | 6 | 6 | 9 | 3 / 3 / 4 | 0.1% | 1.283 | 1.314 | -2.4% |
| 10 Falling Giants | 0 | 0 | 0 | - / - / - | 0.0% | 1.326 | 1.314 | +0.9% |
| 11 First Fuse | 2 | 0 | 3 | 2 / - / 2 | 10.3% | 1.167 | 1.156 | +1.0% |
| 14 Committed Charge | 3 | 1 | 3 | 2 / 2 / 2 | 26.9% | 1.138 | 1.141 | -0.2% |
| 18 Crowd Reaction | 3 | 2 | 3 | 2 / 2 / 2 | 24.9% | 1.410 | 1.356 | +4.1% |
| 28 Crowd Channels | 3 | 1 | 0 | 3 / 2 / - | 0.0% | 1.421 | 1.443 | -1.5% |
| 38 The Crowd Moves | 0 | 2 | 0 | - / 2 / - | 0.0% | 1.418 | 1.334 | +6.3% |
| 48 Firebreak | 6 | 9 | 10 | 3 / 3 / 5 | 29.0% | 1.616 | 1.592 | +1.5% |
| 68 Shifting Front | 5 | 6 | 6 | 3 / 2 / 3 | 20.8% | 1.697 | 1.600 | +6.1% |

The close aggregate count hides uneven distribution. In First Line and Choose the Angle, Unity recorded six transfers combined and V5 recorded none. Changing Sides had nine on V5 against six on Unity. In Firebreak the count rose from six to ten against nine in fresh Unity.

## Implementation and regression checks

The changes stay inside the integrated planar solver. The existing punch, ownership, aim correction, chain attribution, recovery, armor and damage systems still decide the gameplay consequences. No gameplay constants, encounter data, solver switch or fallback checks were changed in this revision.

- **Committed impacts** (PLAYER-003/004, VISION-004, COMBAT-002/003/012). V5 checks the relative swept discs of a driven source and an eligible victim. It uses both radii, filters and motion. For a confirmed hit without a known earlier collision on the victim, V5 solves the contact before integration. The starting normal, gap, combined restitution and world gravity magnitude set the drive response. The existing mass-based calculation repairs momentum lost to a shortened motor segment. The motor retains its scheduled displacement, the event retains the swept hit point and the recipient can move and collide again within this step. Overlaps, blocked cases and protected targets keep the existing contact path. The motor still owns obstacle checks.
- **Subsequent banks** (COMBAT-002/012/018). Free bodies previously used 0.75 restitution and 0.05 friction on ordinary arena hits regardless of the face struck. V5 now combines the actual collider and hit-face materials using Unity Physics, as the direct trajectory predictor does. The change applies to free bodies hitting solid arena geometry, including secondary launches. Saved motor bends keep their existing handling. The earlier transformed-wall and mesh tests now supply the bouncy material they require and retain their original speed assertions.
- **Controlled comparisons.** With gravity disabled and a 90 m/s incoming trajectory, end-of-step motor segments of 12 and 36 m/s delivered 78.75 m/s and 1.3125 m of victim travel in both solvers. A full 90 m/s motor delivered 157.5 m/s in both. The kinematic source can supply external work under COMBAT-012, so a transfer above punch speed is possible. There is no new speed cap or minimum. An oblique contact test includes world gravity and checks horizontal velocity and travel. The four-body test checks three successive transfers, chain depth, attribution and single damage history entries in either creation order. Another test checks that an earlier crossing can move the intended victim clear.
- **Material checks.** At 60 m/s normal incidence, combining 0.75 enemy restitution with 0 or 0.95 wall restitution under arithmetic mean produced rebound speeds of 22.5 and 51 m/s respectively on both solvers. Additional tests cover zero and nonzero glancing friction.
- **Verification.** Both C# projects built with zero errors, and Agent B recompiled in Unity. All 56 planar tests passed, including 17 new cases. All 642 Launch, 41 LinkedPair and 14 Ricochet results passed. The four filters overlap, giving 739 distinct passing tests. The Editor bridge logged timeouts during verification. The final compilation, test reports and Windows build completed successfully. No live campaign save was used.

## Method and limits

- **Player and control.** The same Windows x64 release executable ran on Unity 6000.6.11f1, Unity Physics 6.6.0 and Burst 2.0.0, D3D12, Core i9-14900KF with 31 job workers and RTX 4090. The native control disabled PlanarCrowdSystem before play. Both modes retained the ordered Unity world, gameplay, queries and export. The probes and scripted input ran only in an offline project copy with separate product identity and saves. The source manifest records the local worktree on audit-b at 6900eaa9 and the player hashes.
- **Campaign.** Bootstrap and GauntletSequence loaded 12 real campaign scenes. Normal waves, enemy AI, damage, death, cooldowns and scoring ran. A script supplied movement and yaw and attempted a punch via the normal request path every 0.72 game seconds from 0.55 s. It bypassed hardware input and same-frame aim deferral. No forced hits or invulnerability. Recording started when enemies arrived and stopped on death, transition or the opening time limit. Limits were 7 s for 1 and 2, 18 s for 8, 28, 48 and 68, and 10 s for the rest. The sample covers scripted opening fights. It does not measure full-level clears or human perception.
- **Diagnostics.** Six processes used a 60 Hz capture clock at 1280 x 720. Each solver ran twice at nominal aim and once with a requested +0.5 degree yaw change. The primary interactions comparison uses the two nominal runs. The combined sample adds the angle variation as a sensitivity check. The observer sampled per-body launch sequence changes just after EnemyLaunchCollisionSystem and before recovery. Transitions overwritten inside one tick can be missed. Variable paths, death and hitstop change the number of accepted punches and the time exposed. Counts in a fight are correlated.
- **Replay.** Pairing uses scheduled button slots accepted and resolved in both visits with at least 0.25 game seconds left in each. Recipients use wave, spawn ordinal and archetype over a shared horizon of up to 60 ticks. Unknown identities are excluded, and at least one observation must have a target. The test measures practical repeatability of a whole scripted fight. Diverging inputs and poses prevent a conclusion about bitwise determinism.
- **Timing.** The four timed processes ran Unity, V5, V5, Unity, reversing level order for the second pair. Timings discard the first game second and trim both visits at the shorter game duration in the pair. Coverage keeps the whole fight. Timing was uncapped with VSync off and Ultra quality. The hidden player explicitly rendered its URP main camera into a 1920 x 1080 texture. Update-to-Update intervals include gameplay, presentation and rendering work. Monitor presentation and final overlay composition were unverified. GPU times were unavailable. Sampling ran separately from the detailed diagnostic traces. The uncertainty interval resamples 12 encounter means 5,000 times and describes between-encounter variation on this machine.
- **Evidence.** The accompanying Gameplay8 archive contains the raw measurements, test reports, source hashes, earlier comparison tables, intermediate diagnostic summaries and reproduction scripts. See README.md for the analysis commands. Unity workflow references used were unity-cli.md, build-run-test.md, unity-pipeline.md, connectivity.md, commands/build-and-compilation.md, commands/editor-lifecycle-and-observability.md and commands/wait.md.
