# Follow-up guidance and repeatable punch spacing

**V5 produced 0.731 secondary launches per direct launch and mean chain depth 1.65.** The [pre-arcade V5 target](PlanarCampaignPerformance.md) was 0.740 and 1.68. The [first arcade revision](ArcadeLaunchPhysics.md) recorded 0.580 and 1.49. The final player repeated known recipient sets on 18 of 20 comparable inputs, up from 13 of 20. The measurements cover scripted campaign openings on a single PC.

## Changes in the game

- **COMBAT-002/003/012/018 and PLAYER-004.** A fast ordinary wall rebound or transferred launch looks ahead once. Its reach is the close correction radius plus the horizontal distance it can travel during the existing steering window while above useful speed. The campaign caps the total at **14 metres**. Deceleration shortens the search at lower speeds. Zero close radius still disables acquisition. Set **Launch Guidance Range** to zero in [GameRuntimeSettings](../../Assets/CrowdPunch/Data/Settings/GameRuntimeSettings.asset) to restore the close-only search.
- The close correction remains 6 metres. Only receivers with enemy collision radii qualify for the added distance. The lead point must fit inside the estimated lateral reach of the existing turn. A natural interception has priority over a near miss. A distant target can only receive the gradual turn starting on the next step. The 20-degree cone, 45 degrees per second, 0.25-second duration, 0.2-second lead limit and 2-metre lead cap remain unchanged. Live contacts and forecast use the same selection logic.
- The first leg still follows the clicked center aim. A clean bank starts on the mirror vector. Speeds, 25% retention, 90% transfer, 90% bank speed, walking influence, deceleration, damage, ownership, real contact checks, same-step traversal, specialized mechanics and the solver selection rules are unchanged.
- **PLAYER-002/012.** The animated fist determines how far the player must step toward contact. Different numbers of loading and reveal frames changed the locomotion phase, moving the hand even on the first identical input. PlayerMovementAnimation now holds the locomotion layer at its starting phase through the pre-play reveal and releases it on the first playable update. The actual fist still determines spacing. This can make the player look still during the short reveal. Ordinary pauses leave the stride intact.

## Campaign interactions

Two nominal visits to each of 12 encounters per solver. Each run contributes until its own endpoint. One punch can launch several enemies. Directly launched enemies are depth one. Mean depth uses the maximum observed per punch with a direct launch. Transfers count launches caused by enemy contact separately from explosions.

| Metric | Pre-arcade V5 | First arcade V5 | Fresh Unity Physics | Final V5 |
| --- | ---: | ---: | ---: | ---: |
| Accepted requests | 305 | 306 | 301 | 309 |
| Body hits | 62 | 62 | 65 | 66 |
| Punches with direct launches | 44 | 45 | 49 | 48 |
| Punches that propagated | 21 | 18 | 20 | 21 |
| Share of direct-launch punches that propagated | 47.7% | 40.0% | 40.8% | 43.8% |
| Direct launches | 50 | 50 | 54 | 52 |
| Secondary launches | 37 | 29 | 36 | 38 |
| Secondary per direct launch | 0.740 | 0.580 | 0.667 | 0.731 |
| Transfers at depth 3 or higher | 13 | 8 | 9 | 14 |
| Mean maximum depth | 1.68 | 1.49 | 1.51 | 1.65 |
| Deepest transfer | 4 | 4 | 3 | 5 |
| Banks | 73 | 99 | 52 | 94 |
| Enemy defeats | 90 | 92 | 94 | 98 |
| Player deaths | 5 | 4 | 6 | 4 |

The previous peak of four was an observed value. Both depth-five V5 transfers occurred in Firebreak. Final V5 produced one more transfer than the original across two more direct launches. The fraction of punches that propagated still trails the original by four percentage points. First Line lost four transfers while Changing Sides gained three. Both revised branches use the same rules, but their contact positions and subsequent fights can diverge.

**Crowd Reaction** held at four direct launches and two secondary launches on each of six visits per solver. The totals were 24 and 12, mean depth 1.50 and peak 2, matching both archived V5 samples. Across six visits each to First Fuse, Committed Charge, Crowd Reaction, Firebreak and Shifting Front, V5 made 72 transfers from 72 direct launches at mean depth 1.68. Unity made 71 from 73 at 1.67. The original V5 sample had 67 from 75 at 1.67. This subset includes two of the primary visits and should not be added to them.

## Repeatability

| Difference across nominal repeats | Pre-arcade V5 | First arcade V5 | Fresh Unity Physics | Final V5 |
| --- | ---: | ---: | ---: | ---: |
| Hit or miss | 6/135 | 7/140 | 4/142 | 5/142 |
| Known direct recipients | 1/15 | 7/20 | 1/19 | 2/20 |
| Known recipients at any depth | 1/15 | 7/20 | 1/19 | 2/20 |
| Secondary count | 3/135 | 4/140 | 5/142 | 3/142 |
| Chain depth | 4/135 | 7/140 | 5/142 | 5/142 |
| Matched enemy positions within 10 cm | 76.1% | 71.7% | 92.4% | 93.3% |

Corresponding requests were paired by scheduled input slot through 0.25 game seconds before the shorter end. Attribution uses the first 60 ticks or the shorter common tail. Five V5 slots were unpaired. Known identities use wave, spawn ordinal and enemy kind. This excludes unidentified recipients and reduces the sample. The 10 cm comparison uses planar position at the same fixed tick for unambiguous, non-pooled identities present in both runs. Repeated samples within a fight are correlated.

Final V5 stayed within 10 cm for 63,863 of 68,413 matching observations. All 7,080 matches in the first two seconds met that threshold. Ten encounters stayed inside it across the shared observations. Only Firebreak and Shifting Front exceeded it. Those encounters also account for all five repeat hit differences. A separate +0.5 degree aim change altered 13/127 hit results and 15/22 known recipient sets on final V5, versus 12/135 and 15/22 in the first arcade revision. Repeatability improved more than tolerance to aim changes. These are small, path-dependent samples.

## How the distance was selected

The short search often expired before a fast bank could see a receiver. The first pass compared four maximum ranges. At 24 m, 50 secondary launches from 52 direct and mean depth 2.00 exceeded the target. At 15 m, 38 from 51 and depth 1.73 were closer. Across that 15 m pair, the median first-punch hand offset difference was 38.9 mm, with a maximum of 127.3 mm. After aligning the entry pose the first-punch gap was zero to recorded precision at every encounter in each tested pair, including the final measurements.

| Tuning before final build | Secondary / direct | Ratio | Mean depth | Repeat hit changes |
| --- | ---: | ---: | ---: | ---: |
| Original entry, 12 m | 38 / 51 | 0.745 | 1.57 | 7/141 |
| Original entry, 15 m | 38 / 51 | 0.745 | 1.73 | 8/139 |
| Original entry, 18 m | 44 / 47 | 0.936 | 1.83 | 7/133 |
| Original entry, 24 m | 50 / 52 | 0.962 | 2.00 | 9/140 |
| Aligned entry, first 15 m run | 47 / 56 | 0.839 | 1.75 | 4/148 |
| Aligned entry, 12 m | 45 / 56 | 0.804 | 1.66 | 2/137 |
| Aligned entry, 14 m | 40 / 54 | 0.741 | 1.66 | 2/142 |
| Aligned entry, 15 m repeat | 44 / 52 | 0.846 | 1.78 | 3/146 |

The 14 m choice came closest to the target transfer rate while retaining depth and repeatability. The final gameplay measurements in the main tables are a fresh build with this value baked into the game, using the same encounters. Tuning and validation share layouts. These results do not predict every campaign encounter.

## Performance and fallback

**The cost of frames with physics stayed below Unity's. The earlier 4.67% full-game throughput lead did not repeat.** In this measurement the updated and starting arcade players were effectively tied. Each version had a small average full-game lead over the native control in the same three-way windows.

| Full-game measurement | Unity Physics | Final V5 |
| --- | ---: | ---: |
| Matched frame intervals across 48 pairs | 397,085 | 400,265 |
| Pooled frame time | 1.263 ms | 1.256 ms |
| Frame time with a matching fixed tick | 1.885 ms | 1.751 ms |
| Increment over prior frame on equal-population ticks | 0.623 ms | 0.474 ms |
| Intervals over 16.67 ms | 17 | 16 |

- **Full game.** Across both series V5 won 29 of 48 pairs. Mean throughput change was +0.48% (95% interval −0.11% to +1.16%). The first series measured +0.52% and the reverse series +0.44%. The camera rendered all 819,754 post-warmup intervals before matching game duration. Frame times pool intervals. Throughput averages ratios with equal encounter weight. Intervals use 5,000 resamples of the 12 encounter means and cannot account for all hardware or workload variation.
- **Physics frames.** Across 28,654 matching game ticks, frames with a physics step were 0.134 ms faster on V5 on average. The mean per-encounter difference was −0.130 ms (95% interval −0.146 to −0.112 ms). For 28,626 same-population pairs with no step on the preceding frame, V5 reduced the additional time by 0.149 ms. The difference was 0.131 ms for 24 or more enemies. These full-game intervals include other fixed-step work alongside solver CPU time.
- **Cost of this change.** A second release player was built from the exact pre-edit arcade sources. Across 24 three-way windows the final V5 recorded 1.262 ms per frame against 1.260 ms for the starting revision and 1.269 ms for Unity Physics. Final versus starting V5 throughput was −0.15% (95% interval −0.76% to +0.51%). Frames with a fixed step measured 1.762 ms and 1.765 ms respectively. The three-way comparison uses the shortest game duration across all three builds. It found no clear performance change from the new tuning and stride fix.
- **Fallback.** V5 handled 33,144 of 33,171 active ticks across both timed series. Only 27 used Unity Physics (0.081%). Of those, 24 involved vertical motion or 3D contact and three involved impact resistance. All 1,580 active ticks in the 12-step windows following hits ran on V5, as did all 38 nominal secondary launches. The starting revision used fallback on 13/16,522 ticks (0.079%) in the fresh three-way comparison. Its archived sample measured 0.107%.

## Per encounter

Transfer counts use the two nominal runs. Frame times average the four paired window means for each encounter. Fallback counts include the full timed visits.

| Campaign encounter | Target V5 | First arcade | Unity | Final V5 | Fallback | Unity ms | V5 ms | Throughput change |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 01 First Line | 4 | 0 | 4 | 0 | 0/1501 | 1.034 | 1.030 | +0.4% |
| 02 Choose the Angle | 4 | 2 | 2 | 6 | 0/1687 | 1.037 | 1.039 | -0.2% |
| 07 Through the Opening | 2 | 2 | 0 | 2 | 0/2408 | 1.135 | 1.123 | +1.1% |
| 08 Changing Sides | 3 | 0 | 0 | 6 | 1/4238 | 1.233 | 1.219 | +1.2% |
| 10 Falling Giants | 0 | 0 | 0 | 0 | 0/2408 | 1.225 | 1.237 | -0.9% |
| 11 First Fuse | 0 | 0 | 0 | 0 | 4/2408 | 1.078 | 1.082 | -0.4% |
| 14 Committed Charge | 2 | 1 | 2 | 0 | 0/2408 | 1.110 | 1.073 | +3.5% |
| 18 Crowd Reaction | 4 | 4 | 4 | 4 | 8/2407 | 1.308 | 1.298 | +0.8% |
| 28 Crowd Channels | 5 | 1 | 2 | 4 | 2/4327 | 1.398 | 1.393 | +0.3% |
| 38 The Crowd Moves | 0 | 0 | 0 | 0 | 0/2408 | 1.346 | 1.346 | +0.0% |
| 48 Firebreak | 12 | 17 | 14 | 13 | 12/4326 | 1.575 | 1.587 | -0.8% |
| 68 Shifting Front | 1 | 2 | 8 | 3 | 0/2645 | 1.612 | 1.600 | +0.7% |

## Verification and sample limits

- The Agent B worktree on audit-b already contained local changes. Both .NET project builds succeeded with project and package warnings. The Unity Editor compiled successfully. All **929 distinct cases** passed in 1,023 executions across 12 overlapping filters. This includes 14 new regression cases for real three-body propagation on both solvers, turn limits, disabled guidance, slow or blocked banks, receiver order, the distance cap and hand position after different reveal durations.
- Unity CLI 1.4.0 ran project-specific console, recompile, recompile_status, run_tests and test_status checks and built the player with unity run. The older Editor pipeline logged an unsupported editor status command during reload. It reported no compilation failure. In the first import of the temporary project, EnemyWaveSettings validation logged missing profile references while assets were loading. The release build completed with zero errors and no repeat of the wave errors. The same opening identities and positions were checked in all 72 primary diagnostic windows. No main-game test probes or save changes were required.
- The comparison used one separate offline Windows release with Unity 6000.6.11f1, Unity Physics 6.6.0 and Burst 2.0.0. Both solvers ran the final rules. The native control disabled PlanarCrowdSystem. The historical gameplay columns use archived results. The starting arcade player was rebuilt for timing. Probes captured branch selection, body traces, hand offsets and baked settings. The kit includes raw runs and the analysis scripts. Tuning runs are separate from the final comparisons.
- Bootstrap and GauntletSequence loaded real encounters. The harness supplied movement and yaw and requested punches every 0.72 game seconds from 0.55 s. It bypassed hardware input. Cooldowns, spawning, damage, death, AI and scoring remained active. Gameplay stopped on death, transition or the opening time limit of 7 seconds on 1 and 2, 18 seconds on 8, 28, 48 and 68, and 10 seconds elsewhere. Body traces sampled after collision handling and before recovery may miss states overwritten within one tick.
- The 512 windows include 280 tuning windows, 72 final primary diagnostics at 1280 × 720 with a 60 Hz capture clock, 40 final focused diagnostics and 120 uncapped timed openings. Timing order was Unity, V5, V5, Unity in the first series. The second series ran final V5, starting V5, Unity and then the reverse. Each series reversed encounter order for the second visit. Matching discards the first game second and uses the shorter game duration in each pair. A hidden 1920 × 1080 Ultra D3D12 player rendered the URP main camera to a texture with VSync off on an i9-14900KF and RTX 4090. Durations span full game updates including rendering. GPU timings were unavailable. Monitor presentation and overlay composition were outside the benchmark.
- The Unity workflow references used were unity-cli.md, build-run-test.md, unity-pipeline.md, connectivity.md and the build-and-compilation.md, scripts.md, runtime.md, wait.md and editor-lifecycle-and-observability.md command pages. Automated openings do not establish human preference for the longer guided shots or the entry pose.
