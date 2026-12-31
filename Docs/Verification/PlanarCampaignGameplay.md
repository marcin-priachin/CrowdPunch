# Crowd Punch | V5 in campaign gameplay

**V5 saved time when it ran, but the full game showed no clear speedup.** In a Windows release player, the planar branch ran on 34.8% of timed fixed steps. Its coverage fell to 6.1% of diagnostic steps with a player-owned launch in flight. Hit/miss results repeated more often in this sample with V5 enabled. Chain recipients still varied substantially.

The benchmark covered 12 selected campaign openings, 48 timed and 72 diagnostic windows, 3 to 32 simultaneous enemies and 79,269 fixed gameplay steps. The solver flag and Unity simulation mode agreed on every measured step. The build succeeded with zero errors and all ten player processes completed. The timing runs verified one main camera render per interval across all 369,878 adjacent frame samples. The test used scripted play and offscreen rendering. No human playtest, GPU timings or monitor presentation measurements are included.

**Recommendation.** Keep the current safeguards while investigating the interaction between committed launch paths and the crowd solver. Trace whether enemies with suspended colliders can finish their defeat slides independently, preserving COMBAT-010/011. These two conditions accounted for 47% of timed fallback. Prioritize a repeat of the launch, transfer and bank checks before drawing conclusions about feel or removing any fallback.

## Full-game performance

The **24 matched encounter pairs** produced 359,592 measured frame intervals. The average of the paired throughput changes was **+0.78%** for V5, with a 95% level-bootstrap interval from **-0.90% to +2.67%**. The corresponding frame-time difference was -0.009 ms (-0.032 to +0.012). V5 won 13 of 24 comparisons. The two passes averaged +0.25% and +1.30%. This sample does not establish a sustained full-game gain.

| Matched windows, pooled across frames | Unity Physics | V5 enabled |
| --- | ---: | ---: |
| Measured frame intervals | 179,378 | 180,214 |
| Mean interval | 1.332 ms | 1.325 ms |
| Median | 1.196 ms | 1.194 ms |
| 95th percentile | 2.282 ms | 2.274 ms |
| 99th percentile | 3.251 ms | 3.264 ms |
| Offscreen frames per second | 750.9 | 754.5 |
| Intervals over 16.67 ms / over 33.33 ms | 18 / 2 | 10 / 4 |

Pooled throughput rose 0.47%. This weights longer fights more heavily than the paired estimate. Without truncation to the shorter run, all 369,926 measured intervals averaged 1.343 ms for Unity and 1.342 ms for V5. The high throughput reflects uncapped offscreen rendering on this PC. The earlier solver-only and controlled Editor speedups do not carry over to whole-game frames.

**Where the time went.** More than 92% of measured frame intervals contained no fixed step. Those averaged 1.283 ms for Unity and 1.285 ms with V5 enabled. Matching intervals with exactly one fixed step by encounter, repetition and tick gives the following breakdown. These times include the rest of the frame. Selecting ticks by the branch taken also selects for different gameplay states, so treat this as descriptive.

| Branch taken with V5 enabled | Matched intervals | Unity Physics | V5 enabled | Difference |
| --- | ---: | ---: | ---: | ---: |
| Planar solver | 4,725 | 1.941 ms | 1.771 ms | -0.170 ms |
| Unity fallback | 8,857 | 2.096 ms | 2.099 ms | +0.004 ms |
| Combined | 13,582 | 2.042 ms | 1.985 ms | -0.057 ms |

Of the 13,582 matched ticks, 13,517 had the same enemy count. In the four encounters where V5 never ran, average paired throughput still moved by +1.59%. The other eight averaged +0.37%. That background variation matters when interpreting individual levels.

## Where Unity took over

V5 accepted 5,472 of 15,716 timed fixed steps. Unity handled **10,244 (65.18%)**, split 65.02% and 65.35% between the two runs. Combining all five V5 passes including the offset gives 26,232/39,724 (66.0%) fallback. The offset pass alone had 71.4% fallback. All these steps had at least one enemy and a dynamic body. There were 63 changes of solver within encounters. A continuous Unity stretch lasted a median of 283.5 steps (4.73 game seconds), including full encounters. The runtime checks the entire world before committing. One unsupported body or special contact listener can select Unity for every body.

| First condition that prevented V5 | Steps | Share of fallback |
| --- | ---: | ---: |
| Special encounter listener, including cover or linked enemies | 3,812 | 37.2% |
| Authoritative launch path active | 2,479 | 24.2% |
| Dynamic enemy failed the collider radius check | 2,339 | 22.8% |
| Other unsupported dynamic body | 1,204 | 11.8% |
| Ground lock unavailable | 248 | 2.4% |
| Active dash | 162 | 1.6% |

Through the Opening, Firebreak and Shifting Front always hit the listener check. Falling Giants always hit the other dynamic body check. Of the 1,684 ticks with at least 24 enemies, only 198 (11.8%) ran V5. Crowd size and encounter type are linked here. No timed tick reported a CCD budget exhaustion, invalid solution, invalid static geometry or resistance rejection as its first blocker. Multiple reasons can coexist, so removing one check would not necessarily recover its full share.

**Combat coverage.** The 12 fixed steps after accepted requests that resolved as body hits covered 698 observed steps, truncated at encounter end. Unity handled 616 (88.3%). Of 45 hits without a block-only response, Unity handled **520/520** subsequent steps, including 375 with a committed path as the first blocker. All 82 planar steps in these windows occurred in Crowd Channels after block-only responses. There were 15 block-only hits across the sample. The sample uses the request as the time origin, so the interval can include a tick before collision resolution.

## Predictability

In every comparison the tracked opening positions matched within 1 mm in all 12 encounters. Identical scripted input did not guarantee the same fight. The table counts a change when two matched requests differed. The hit column includes repeated misses. The next column limits the same comparison to slots where at least one punch hit. Recipient sets cover identifiable player-owned launches over the next second.

| Comparison | Hit/miss changed | Changed among slots with a hit | Direct targets changed | Any recipients changed | Unpaired slots |
| --- | ---: | ---: | ---: | ---: | ---: |
| Unity repeated | 18/135 (13.3%) | 18/33 | 15/20 | 16/20 | 17 |
| V5 repeated | 13/134 (9.7%) | 13/34 | 15/23 | 15/23 | 14 |
| Unity, +0.5 degrees | 25/125 (20.0%) | 25/37 | 18/23 | 19/23 | 28 |
| V5, +0.5 degrees | 12/129 (9.3%) | 12/30 | 9/19 | 10/19 | 23 |
| Unity vs V5, first nominal run | 20/128 (15.6%) | 20/34 | 17/23 | 18/23 | 24 |

**What players could notice.** In this sample, V5 more often preserved whether a punch connected. A repeated punch could still start a different chain. In both modes the scored defeat count changed in eight of twelve encounters between nominal passes. Two seconds in, 48 of 59 tracked enemies remained within 10 cm of their replayed positions with V5 and 43 of 59 with Unity. At five seconds the counts were 37/78 and 39/78. Early consistency did not persist across the whole crowd.

Restricting nominal replays to the same fixed tick, punch origins within 10 cm and yaw within 0.1 degrees left 81 V5 and 86 Unity pairs. Hit/miss changed in one V5 and two Unity pairs. Only 11 and 13 of these pairs respectively had any body hit. Among direct targets seen in both runs, 3/8 V5 targets and 0/5 Unity targets were more than 10 cm apart 250 ms after the request. The small samples and differing initial target positions leave trajectory precision unresolved.

The offset was confirmed on all 12 first shots per engine. Across paired slots, punch origins differed by a median 0.35 m for V5 and 0.54 m for Unity compared with the first nominal pass. The offset test includes accumulated gameplay divergence. Using the second nominal run as reference also gave fewer V5 hit/miss changes, 16/137 (11.7%) vs 20/129 (15.5%). This reuses the offset runs. Only one offset pass was recorded per mode, so the sensitivity difference cannot be separated confidently from ordinary variation.

## Gameplay interactions

The following totals cover **two nominal 60 Hz diagnostic passes per mode** over all 12 encounters. There were 265.9 game seconds for Unity and 264.4 for V5. Different cooldowns, survival times and trajectories mean the sets of accepted punches differ. The game acknowledged every request in these passes.

| Observed outcome | Unity Physics | V5 enabled |
| --- | ---: | ---: |
| Accepted punches | 311 | 303 |
| Body hits, including blocks | 58 (18.6%) | 61 (20.1%) |
| Block-only responses | 17 | 17 |
| Direct player-owned launches | 44 | 45 |
| Collision transfers | 35 | 38 |
| Explosion launches | 13 | 10 |
| Punches producing a collision transfer | 20 | 22 |
| Median first transfer after direct launch | 16 steps (267 ms) | 14 steps (233 ms) |
| Max feedback chain depth | 5 | 5 |
| Recorded wall banks | 62 | 73 |
| Scored defeats | 88 | 79 |
| Player deaths out of 24 windows | 5 | 4 |

Median direct launch speed was 90 m/s in both modes. Among observed collision transfers, median initial speed was 24.9 vs 34.7 m/s, and median recorded propagation impulse was 23.6 vs 40.2 N·s. The recipient mix differed. Firebreak alone accounted for 16 of 35 Unity transfers and 14 of 38 with V5 enabled. It also produced the deepest chains while using Unity in both modes. These descriptive differences do not establish that the planar solver creates stronger impacts.

**Which solver saw those events?** In nominal diagnostic V5 runs, fallback was 10,175/15,867 (64.1%). Of 4,215 steps with a player-owned punch launch in flight, 256 (6.1%) used V5. The planar branch was active when 2 of 45 direct launches, 2 of 38 transfers, 0 of 10 explosion launches and 3 of 73 banks were first observed. The two planar transfers came from the same punch in Choose the Angle. These are tick associations. A scripted attack can set launch state independently of the solver.

**Why collider failures matter.** In the diagnostic replays, 2,484 of 2,505 radius-check failures (99.2%) followed a tick with a defeated enemy. DefeatedEnemyColliderSystem temporarily removes colliders during the defeat slide, and PlanarCrowdSystem checks ArenaSolver.TryRadius before checking the defeated phase. The trace supports that explanation but does not identify the individual rejected body. Static arena geometry is tested separately.

**Normal-speed check.** In the uncapped timing passes Unity recorded 61 hits from 298 punches, 68 scored defeats and four player deaths. V5 recorded 60 from 303, 79 defeats and four deaths. The direction of the defeat difference reversed between these passes and the controlled replays. No encounter cleared in the measured openings.

## Encounter results

Peak is the highest observed enemy count across the timing runs. The campaign numbers are global scene indices. The frame columns average both matched passes per level. Changes are computed for each pair before averaging. A positive change means more frames per second. V5 steps and fallback use the entire measured encounter, including combat in the first second.

| Encounter | Peak | V5 steps | Unity fallback | Unity ms | V5 mode ms | Throughput change |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 01 First Line | 3 | 298/844 | 64.7% | 1.169 | 1.180 | -0.9% |
| 02 Choose the Angle | 12 | 676/844 | 19.9% | 1.204 | 1.114 | +8.1% |
| 07 Through the Opening | 8 | 0/1,203 | 100.0% | 1.198 | 1.171 | +2.3% |
| 08 Changing Sides | 32 | 968/2,164 | 55.3% | 1.327 | 1.325 | +0.2% |
| 10 Falling Giants | 14 | 0/1,204 | 100.0% | 1.304 | 1.309 | -0.3% |
| 11 First Fuse | 8 | 567/1,204 | 52.9% | 1.193 | 1.242 | -4.0% |
| 14 Committed Charge | 8 | 435/1,204 | 63.9% | 1.189 | 1.192 | +0.1% |
| 18 Crowd Reaction | 16 | 217/1,204 | 82.0% | 1.375 | 1.424 | -3.4% |
| 28 Crowd Channels | 32 | 1,550/2,033 | 23.8% | 1.468 | 1.463 | +0.3% |
| 38 The Crowd Moves | 16 | 761/1,203 | 36.7% | 1.386 | 1.352 | +2.5% |
| 48 Firebreak | 32 | 0/1,730 | 100.0% | 1.646 | 1.585 | +3.9% |
| 68 Shifting Front | 16 | 0/879 | 100.0% | 1.627 | 1.619 | +0.5% |

## How to read the comparison

- **Build.** Unity 6000.6.11f1, Unity Physics 6.6.0 and Burst 2.0.0, Windows x64 release, D3D12, Core i9-14900KF, 31 job workers and RTX 4090. One instrumented executable from the Agent B worktree at 6900eaa9 plus the local V5 integration. The Unity control disabled PlanarCrowdSystem before play. Both modes retained the normal sorted Unity path, ECS world construction, queries, movement, export and gameplay systems. The fixed step was 1/60 s. Each measured step recorded the branch and the physics package's simulation type.
- **Campaign.** The player loaded Bootstrap and 12 real campaign scenes via GauntletSequence with offline preview access. The test included waves, AI, obstacles, attacks, damage, scoring, death and presentation. It used the game's player controller, combat requests and cooldowns. A repeatable script supplied movement and yaw and attempted a punch every 0.72 game seconds from 0.55 s. This bypasses device input and its same-frame aim deferral. No health override, forced launches or artificial crowds. The pilot showed empty wave delays, so capture began when enemies arrived. The earliest of death, transition or the time limit ended an encounter. Limits were 7 s for 1 and 2, 18 s for 8, 28, 48 and 68, and 10 s for the rest. The sample covers opening fights only. It cannot provide a completion rate or a player-weighted campaign average.
- **Timing.** Four independent processes ran Unity, V5, V5, Unity, reversing level order for the second pair. Active gameplay ran uncapped with VSync off. The comparison discards the first game second from frame statistics, matches each encounter to the shorter game duration in its pair and weights levels equally. Bootstrap bounds resample the 12 level means 5,000 times and summarize between-level variability on this machine. The secondary, untrimmed averages retain unequal fight lengths. Solver coverage includes warm-up combat. The counters and lightweight logging are present on both paths.
- **Rendering.** Windows suppressed normal camera output in the hidden player. An explicit URP main-camera request rendered to a 1920 x 1080 texture on Ultra. The timing interval runs from Update to Update and includes simulation, UI logic, presentation and rendering work. Screen presentation and final overlay composition were not verified. GPU timing returned zero and was treated as unavailable. Throughput figures should not be read as on-monitor FPS or as GPU measurements.
- **Diagnostics.** Six separate processes used a 60 Hz capture clock at 1280 x 720. Each solver had two nominal passes and a third with a requested +0.5 degree yaw offset. Diagnostic event recording and capture pacing were excluded from the performance sample. Player-owned launches were sampled after EnemyLaunchCollisionSystem and before recovery. Counts are observed changes in launch sequence per entity, so multiple transitions overwritten within one tick can be missed. Defeats are the game score counter. Body acknowledgments include block-only responses. Feedback chain depth starts at one for a direct launch.
- **Identity.** Replays match accepted, resolved punches by scheduled button slot with at least 0.25 game seconds left in both observations. Target comparisons use wave, spawn ordinal and archetype, omitting unknown identities. One or both runs must have a target. Recipient sets and depths use up to 60 common fixed steps after the request. Unmatched slots are reported separately because cooldowns, hitstop and death can change which inputs are accepted. Small differences in pose or time can change subsequent shots. The test measures practical repeatability of a scripted fight, without isolating solver determinism or subjective feel.
- **Rules observed.** VISION-004, PLAYER-009 and COMBAT-002/003/010/011/012/018. The comparison introduced no new gameplay rules. Instrumentation, input substitution, isolated product identity and save protection applied only to the disposable copy.

## Evidence

The accompanying Gameplay5 archive includes the raw frame, step, punch and launch traces, player logs, build and source hashes, instrumentation, analysis scripts and independent checks. See README.md in that archive for reproduction. The most useful tables are paired_frames.csv and paired_estimates.csv for timing, exposure.csv and reasons.csv for solver selection, predictability.csv and sensitivity.csv for replay comparisons, and interactions.csv, flight.csv and launch_context.csv for gameplay. All are in Results. The game source, progress, settings and solver behavior were left unchanged in the original worktree.
