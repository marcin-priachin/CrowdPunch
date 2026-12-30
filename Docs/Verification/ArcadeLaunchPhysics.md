# Arcade launch physics in the main game

The campaign now uses arcade flight for ordinary enemies. Center aim, lead and guided follow-ups remain enabled. The first actual impact determines how the shot continues. **Crowd Reaction held steady. Across the 12 openings, V5 made fewer secondary launches and more wall banks than the [previous V5 sample](PlanarCampaignPerformance.md).** The results below distinguish the behavior of individual contacts from whole-fight repeatability.

## What changed

- **PLAYER-003/004 and INFO-005.** The dotted line commits the first leg. A real earlier collision takes priority. If a target moves away, the enemy continues along the incoming line without a phantom turn or hit. An empty path with no contact still ends at its forecast limit. A re-punch starts a new shot.
- **COMBAT-002/003.** For a clean hit on one ordinary stationary receiver, the source keeps its tangential speed and 25% of its speed along the line of centers. The receiver gets 90% of that normal component. A head-on hit at 80 m/s leaves 20 m/s on the source and sends the receiver ahead at 72 m/s before slowing or steering. A cut leaves more motion on the source. Strong hits give the receiver's walking motion 25% weight. Glancing hits preserve more of it. These are arcade speed fractions. Dense or simultaneous contacts keep the coupled solve, and enemies retain their individual collision radii.
- **COMBAT-012/018.** Clean banks off ordinary fixed walls reflect the incoming velocity at 90% speed. Steering can resume on the next step. Within the existing aim limits, the first eligible enemy intersecting the path takes priority. A near miss can still receive correction. Ordinary flight loses 25 m/s of horizontal speed each second. Removing contact friction during that flight prevents a second floor slowdown and spin-induced deflection.
- Existing eligibility, damage, ownership, recovery checks and encounter-specific responses remain in their respective systems. Both V5 and native fallback use the common arcade response for eligible contacts. Their collision timing and simultaneous contacts can still differ.

The provisional values are editable in [GameRuntimeSettings.asset](../../Assets/CrowdPunch/Data/Settings/GameRuntimeSettings.asset) under **Arcade launch physics**. Disable **Arcade Flight** to select the previous launch behavior independently of **Use Planar Crowd Physics**. The design amendments and implementation flow are recorded in the [GDD](../Design/GDD.md) and [architecture](../Architecture/CurrentArchitecture.md).

## Campaign interactions

Two nominal openings per encounter and solver. Counts cover each run until its own endpoint. One punch can launch multiple enemies. Direct launches are depth 1. Mean depth averages the deepest reach of each punch with at least one direct launch.

| Metric | Prior V5 | Unity with arcade flight | V5 with arcade flight |
| --- | ---: | ---: | ---: |
| Accepted punch requests | 305 | 308 | 306 |
| Body hits | 62 | 66 | 62 |
| Blocks | 17 | 18 | 17 |
| Punches with a direct launch | 44 | 46 | 45 |
| Direct launches | 50 | 53 | 50 |
| Punches producing a secondary launch | 21 | 18 | 18 |
| Secondary launches | 37 | 29 | 29 |
| Transfers per direct launch | 0.74 | 0.55 | 0.58 |
| Secondary launches at depth 3 or more | 13 | 7 | 8 |
| Median ticks to first transfer on propagating punches | 37 | 14 | 14 |
| Mean maximum depth | 1.68 | 1.46 | 1.49 |
| Peak depth | 4 | 4 | 4 |
| Recorded wall banks | 73 | 62 | 99 |
| Enemy defeats | 90 | 88 | 92 |
| Player deaths | 5 | 6 | 4 |

The two revised solvers produced the same total number of transfers. They reached them through different fights. Firebreak alone accounted for 17 of V5's 29. First Line dropped from four transfers in the earlier V5 sample to zero with either revised solver. The first nominal shot that connected there illustrates how paths can separate. On the first bank at tick 131, both solvers recorded the same outgoing velocity of about (16, −75.6) m/s. The recorded Z coordinates were 12.69 m on Unity and 14.46 m on V5. The later banks diverged. This example does not explain the entire difference in bank counts.

The 99 V5 banks came from 107.37 seconds of player-owned enemy flight, summed over bodies. Unity recorded 62 in 67.18 seconds. The rates were nearly identical at 0.922 and 0.923 banks per second of flight respectively, up from 0.706 in the prior V5 sample. V5 kept enemies in flight for longer in aggregate. The two fastest V5 secondary launches (115.7 and 147.6 m/s) were Dashers on Firebreak at step 702, both on punches involving a linked body. These special contacts are outside the ordinary two-body speed split.

**Crowd Reaction** produced four direct and two secondary launches on each of six visits per solver. Each solver reached 24 direct, 12 secondary, mean depth 1.50 and peak 2, matching the prior V5 sample. Pooling six pairs across First Fuse, Committed Charge, Crowd Reaction, Firebreak and Shifting Front gave 72 transfers from 71 direct launches on V5 and 76 from 76 on Unity. The corresponding historical V5 sample had 67 from 75. This subset includes two of the primary visits and emphasizes Firebreak. It should not be added to the primary totals.

## Repeated inputs

All 12 opening formations matched within 1 mm in each repeat pair. The comparison pairs recorded requests by scripted button slot, ending 0.25 game seconds before the shorter run ends. Chain attribution uses the first 60 fixed steps or the shorter available tail. Missing requests, including those prevented by changed cooldowns, are outside the paired denominator. Known recipients are identified by wave, spawn ordinal and enemy kind.

| Changed outcome on a repeat | Prior V5 | Unity with arcade flight | V5 with arcade flight |
| --- | ---: | ---: | ---: |
| Hit or miss | 6/135 | 3/142 | 7/140 |
| Known direct recipients | 1/15 | 4/19 | 7/20 |
| Known recipients at any depth | 1/15 | 3/19 | 7/20 |
| Secondary count | 3/135 | 4/142 | 4/140 |
| Chain depth | 4/135 | 6/142 | 7/140 |

Within that common window all seven V5 depth changes occurred on punches whose direct recipients already differed. In each case only one run launched an enemy directly. Over the full tails there was also a depth difference in Firebreak on a punch with an unidentified initial recipient. For the 13 repeat pairs that launched the same identifiable first enemies, the secondary recipients and full observed depth matched on all 13. Only five of these pairs propagated in the first second. Comparing the two solvers on matching starts gave the same secondary recipients on 25 of 27 inputs. Both differences were the same scripted punch in Through the Opening. These selected samples exclude divergent starts. They do not establish deterministic gameplay or an overall improvement in predictability.

Changing yaw by 0.5 degrees changed hits on 12 of 135 paired V5 inputs and 16 of 135 on Unity. That test measures sensitivity to input changes separately from repeatability.

## Full-game timing and fallback

V5 processed **4.67% more frames per second** on average across the 12 encounters with the same arcade rules. V5 was faster in 17 of 24 pairs. The first pass averaged +0.96% and the reverse pass +8.38%. The median encounter gain was +1.66%. The 95% interval from 5,000 resamples of the 12 encounter means was +1.66% to +8.31%. It describes this sample only. Fight lengths, enemy counts, rendering and run order all influence the result. This comparison does not isolate the cost of enabling arcade flight.

| Matched gameplay windows | Unity | V5 |
| --- | ---: | ---: |
| Frame intervals | 187,565 | 196,095 |
| Pooled mean frame time | 1.360 ms | 1.302 ms |
| 95th percentile | 2.159 ms | 1.849 ms |
| 99th percentile | 3.112 ms | 2.381 ms |
| Intervals over 16.67 ms | 15 | 10 |

Each encounter has equal weight in the throughput comparison. The pooled timing rows weight every recorded frame equally. Camera checks confirmed 393,268 rendered frames in 393,268 measured intervals after warmup and before matching window lengths.

V5 handled 16,815 of 16,833 active timed ticks. **18 fell back to Unity Physics (0.107%)**, including 12 for vertical motion or a 3D contact and six for impact resistance. Three of the 795 ticks in the post-hit windows used fallback. In the prior benchmark's comparable first series, 13 of 16,362 active ticks used fallback (0.079%). The prior report's two series together recorded 25 of 32,899 (0.076%). All 29 V5 secondary launches in the current nominal diagnostics ran on planar ticks.

## Encounters

The first three numeric columns count secondary launches over both nominal runs. Depth is the deepest secondary launch in each sample. A dash means no transfer. Frame times average the two paired window means at that encounter. Fallback uses active V5 ticks in both timed visits.

| Campaign encounter | Old transfers | Unity | New V5 | Transfer depth (old / Unity / new) | Fallback | Unity ms | V5 ms | Throughput change |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 01 First Line | 4 | 0 | 0 | 3 / - / - | 0.0% | 1.090 | 1.075 | +1.5% |
| 02 Choose the Angle | 4 | 2 | 2 | 3 / 2 / 2 | 0.0% | 1.086 | 1.076 | +0.9% |
| 07 Through the Opening | 2 | 0 | 2 | 2 / - / 2 | 0.0% | 1.123 | 1.120 | +0.3% |
| 08 Changing Sides | 3 | 1 | 0 | 2 / 2 / - | 0.1% | 1.296 | 1.293 | +0.2% |
| 10 Falling Giants | 0 | 0 | 0 | - / - / - | 0.0% | 1.283 | 1.262 | +1.7% |
| 11 First Fuse | 0 | 0 | 0 | - / - / - | 0.2% | 1.162 | 1.080 | +7.9% |
| 14 Committed Charge | 2 | 2 | 1 | 2 / 2 / 2 | 0.0% | 1.345 | 1.147 | +17.6% |
| 18 Crowd Reaction | 4 | 4 | 4 | 2 / 2 / 2 | 0.3% | 1.390 | 1.383 | +0.5% |
| 28 Crowd Channels | 5 | 2 | 1 | 4 / 2 / 2 | 0.2% | 1.702 | 1.452 | +17.1% |
| 38 The Crowd Moves | 0 | 0 | 0 | - / - / - | 0.0% | 1.411 | 1.369 | +3.0% |
| 48 Firebreak | 12 | 15 | 17 | 4 / 4 / 4 | 0.3% | 1.706 | 1.642 | +3.9% |
| 68 Shifting Front | 1 | 3 | 2 | 2 / 2 / 3 | 0.0% | 1.673 | 1.646 | +1.6% |

## Verification and scope

- Both .NET project builds succeeded with existing project and package warnings. The Agent B Unity Editor compiled the project and passed **871 distinct tests** in 939 executions across nine overlapping filters. All 16 new cases passed. These cover live and missing receivers, center and cut response, attribution and damage, simultaneous forks, one bank per impact, guidance timing, natural interceptions, near-miss rescue and grounded slowdown. Both solvers were exercised for center hits, banks and slowing. During reload, the CLI logged unsupported command names and a timeout against the project's older pipeline. Recompile status, completed test results and the player build were checked separately. The bank regression reproduced a second zero-impulse report on a low-bounce wall. Discarding unloaded surface contacts kept that report from suppressing the mirror response.
- A separate offline Windows release used Unity 6000.6.11f1, Unity Physics 6.6.0 and Burst 2.0.0. Both branches used the same executable. The native control disabled the planar system. The instrumented project used an isolated product identity and local saves with no Steam session. The source manifest checks the runtime files, probes, settings and package lock. The campaign settings were checked from the baked ECS singleton in every opening.
- Bootstrap and GauntletSequence loaded real campaign encounters with normal AI, spawning, movement, damage, cooldowns, scoring and death. Scripted movement and yaw bypassed hardware input. Punch requests began at 0.55 game seconds and repeated every 0.72 seconds subject to normal acceptance. No invincibility or guaranteed hits. Recording started when enemies arrived and stopped at death, transition or the time limit. Limits were 7 seconds on 1 and 2, 18 seconds on 8, 28, 48 and 68, and 10 seconds elsewhere.
- The 72 primary diagnostic openings used a 60 Hz capture clock at 1280 × 720, with two nominal visits and a half-degree offset per solver. Four additional paired visits across five encounters added 40 openings. Body traces record launch changes after collision handling and before recovery. Transitions overwritten inside one tick can be missed. The prior V5 column uses archived measurements from a separate build, without a fresh old-model control.
- The 48 timed openings ran uncapped at 1920 × 1080 Ultra with VSync off, D3D12 and an RTX 4090. Order was Unity, V5, V5, Unity, reversing encounter order on the second pair. The hidden player rendered the URP main camera to a texture. Update-to-Update times include gameplay, presentation and rendering. The first game second was discarded. Each timed pair ends at its shorter common game duration. Branch counts include the entire opening. GPU timings were unavailable. Monitor presentation and final overlay composition were outside the measurement.
- These are automated opening sequences. A human playtest is still needed to judge the margin for error on moving targets and whether additional rebounds compensate for shorter chains.
