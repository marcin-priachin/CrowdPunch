# V5 campaign benchmark for chain propagation

**V5 recorded 40 secondary launches against Unity Physics' 41 across the two standard passes.** The [previous comparison](PlanarCampaignDashAndFlight.md) recorded 24 against 40. V5 now gets slightly more transfers per direct launch than Unity. The absolute difference in that rate fell from 0.371 to 0.115, a 69% reduction in these samples. V5 also kept its deepest chain at four.

**In Crowd Reaction both solvers recorded ten transfers and eight punches that propagated.** The difference in transfers per direct launch fell from 0.237 to 0.022. The previous Unity control produced 15 transfers, five more than the fresh control. V5 added two. The change in the control explains most of the convergence in this encounter.

**The measured physics advantage persisted on average, while full-game speed was inconclusive.** Across both timing series V5 used Unity Physics on 34 of 33,491 steps (0.102%). Matched frames with a single fixed tick were 4.2% shorter. Full-game throughput averaged 1.28% lower with an interval spanning both a loss and a gain. The two timing series disagreed on direction.

## What changed in Crowd Reaction

The first divergence happened before a punch reached the crowd. V5 canceled vertical motion at the floor and lost the friction that slows a grounded enemy moving across the punch lane. During unobstructed acceleration, the resulting gain was 0.300 m/s per tick instead of about 0.247 m/s for the tested materials. Over dozens of ticks a potential receiver could move past a shot. The fix uses the actual supporting surface to compute this loss once per tick. No special case selects an encounter, enemy type, punch or desired chain length.

I matched the initial eight bodies across six nominal pairs by wave, spawn ordinal and type. All 48 initial positions matched at tick 1. At tick 120, just before the first direct launch, the results were as follows.

| Difference from Unity at tick 120 | Previous V5 | Updated V5 |
| --- | ---: | ---: |
| Median horizontal separation | 1.128 m | 0.0013 m |
| Mean separation | 1.144 m | 0.542 m |
| Largest separation | 5.216 m | 3.854 m |
| Mean velocity difference | 1.594 m/s | 0.809 m/s |

For example, the first spawned body's Z coordinate moved from 11.318 m in the previous release to 12.670 m, against 12.672 m under Unity. Other paths still differed by several meters. Once punches and other actions diverge, matching identities does not mean matching conditions. The median separation at tick 379 was 4.67 m for the 24 pairs of surviving bodies.

| Crowd Reaction, six nominal pairs | Prior Unity | Prior V5 | Fresh Unity | Updated V5 |
| --- | ---: | ---: | ---: | ---: |
| Direct launches | 22 | 18 | 21 | 22 |
| Secondary launches | 15 | 8 | 10 | 10 |
| Secondary per direct launch | 0.682 | 0.444 | 0.476 | 0.455 |
| Punches with at least one transfer | 10 | 7 | 8 | 8 |
| Mean maximum depth per direct punch | 1.64 | 1.50 | 1.48 | 1.41 |
| Transfers at depth 3 or higher | 4 | 1 | 2 | 2 |
| Deepest transfer | 4 | 3 | 3 | 3 |

The primary two visits to Crowd Reaction produced three V5 transfers against two in Unity. The four additional visits produced seven against eight. The six-pair counts stayed the same when truncated at each pair's shorter duration. V5 recorded 1, 2, 4, 1, 1 and 1 transfers across the six fights, versus 1, 1, 3, 1, 3 and 1 for Unity. The per-fight differences and lower average V5 depth remain relevant even with equal totals.

## Campaign interactions

A direct launch is one enemy launched by a player punch. A secondary launch is a player-owned launch caused by a body collision and attributed to the originating punch. One punch may launch more than one enemy directly. Explosions are counted separately. Depth begins at one. Mean maximum depth includes punches that generated a direct launch and stopped there.

| Two nominal visits per encounter | Prior Unity | Prior V5 | Fresh Unity | Updated V5 |
| --- | ---: | ---: | ---: | ---: |
| Accepted punches | 304 | 299 | 311 | 296 |
| Body hits / blocks | 66 / 22 | 63 / 15 | 71 / 17 | 62 / 18 |
| Punches with a direct launch | 44 | 47 | 52 | 44 |
| Direct launches | 47 | 50 | 53 | 45 |
| Secondary launches | 40 | 24 | 41 | 40 |
| Secondary per direct launch | 0.851 | 0.480 | 0.774 | 0.889 |
| Punches with at least one transfer | 22 | 17 | 27 | 25 |
| Fraction of direct punches that propagated | 50.0% | 36.2% | 51.9% | 56.8% |
| Median ticks to first transfer when one occurred | 38 | 14 | 23 | 17 |
| Mean maximum depth per direct punch | 1.66 | 1.47 | 1.69 | 1.70 |
| Deepest transfer / any cause | 4 / 4 | 4 / 4 | 3 / 4 | 4 / 4 |
| Transfers at depth 3 or higher | 11 | 5 | 9 | 6 |
| Explosion launches | 8 | 6 | 7 | 9 |
| Wall banks | 71 | 90 | 76 | 75 |
| Enemy defeats / player deaths | 83 / 4 | 79 / 4 | 93 / 4 | 82 / 4 |

All 40 nominal V5 transfers and all 75 observed banks happened on planar steps. The first transfer was still 6 ticks (100 ms) earlier at the median. More punches propagated, but the share of transfers at depth 3 or higher was lower than Unity's (15% versus 22%). The new V5 recorded 0.71 banks per player-owned body-second of flight versus Unity's 0.68.

### How sensitive is the result to the sample?

- **Same duration.** The nominal recordings covered 260.30 game seconds on V5 and 272.87 on Unity. Trimming to 15,368 common fixed steps per solver gave V5 39 transfers from 43 direct launches, versus Unity's 36 from 47. The earlier trimmed result was 24 versus 38.
- **Same direct targets.** Among nominal punches matching level, repetition, button slot and initial recipient set, 13 qualified in each release. Agreement on whether the punch propagated rose from 6/13 to 13/13. In the new sample both solvers propagated seven of those punches. The transfer counts agreed in 11/13 and the secondary recipient lists in 10/13. Both extra transfers were in First Line. The 13/13 agreement also held over a shared horizon of at most 60 ticks. The selected punches differ between releases. This small, conditional sample excludes most punches.
- **Five encounters.** Six pairs each on levels 11, 14, 18, 48 and 68 gave V5 61 transfers from 74 direct launches against Unity's 57 from 74. Previously the rates were 59/82 and 60/75. Both now averaged 1.63 maximum depth per direct punch and reached depth four. On shared durations V5 recorded 53/69 (0.768) against 49/64 (0.766), with maximum depth three versus four.
- **Aim sensitivity.** Adding the +0.5 degree visit to the nominal campaign sample gave 55/66 (0.833) for V5 versus 53/74 (0.716) for Unity. The prior rates were 35/74 (0.473) and 51/66 (0.773). The deeper transfers numbered 10 against 12, with a peak of four for both solvers.

### Speed and replay checks

| Nominal transfer speed | Unity | V5 |
| --- | ---: | ---: |
| Mean | 45.94 m/s | 49.99 m/s |
| Median | 49.01 m/s | 37.42 m/s |
| 90th percentile | 78.74 m/s | 90.01 m/s |
| Positive impulse count | 33 | 28 |
| Positive impulse median | 54.34 m/s | 54.98 m/s |
| Positive impulse 90th percentile | 78.75 m/s | 137.07 m/s |

The overall speed distributions were closer. Against the fresh control, the mean distance between corresponding speed quantiles fell from 13.30 to 6.70 m/s. Special launches, such as a Dasher or linked response, can have zero recorded impulse. Including these lowers V5's median. Faster positive-impulse launches still have a long upper tail.

| Repeatability check | Unity | V5 |
| --- | ---: | ---: |
| Repeated hit or miss changed | 16/137 | 20/132 |
| Recipient set changed among active, identified pairs | 15/24 | 17/25 |
| Transfer count changed | 8/137 | 12/132 |
| Maximum depth changed | 17/137 | 20/132 |
| Hit or miss changed with +0.5 degrees | 18/130 | 19/126 |
| Recipient set changed with +0.5 degrees | 16/20 | 16/20 |

V5 was less repeatable on several whole-fight measures in this sample. Its previous hit or miss comparison changed on 16/127 attempts. All 12 opening formations matched in each repeat comparison. Matching the first contact much more closely still leaves later opportunities sensitive to movement, collisions, AI decisions and input timing.

## Physics coverage

**V5 ran 33,457 of 33,491 timed steps.** The 34 fallbacks (0.102%) were 24 vertical or 3D contacts and ten planted resistance contacts. The [previous run](PlanarCampaignDashAndFlight.md) recorded 13/15,478 (0.084%). This is a small increase of 0.018 percentage points. Before dash and flight support the rate was 10.286%. No timed step fell back because of an active dash, a hidden pillar, a missing ground height or an exhausted sweep budget.

| V5 sample | Recorded steps | No active crowd | Planar | Active fallback | Fallback rate |
| --- | ---: | ---: | ---: | ---: | ---: |
| Standard timing | 16,764 | 0 | 16,743 | 21 | 0.125% |
| Reversed timing | 16,727 | 0 | 16,714 | 13 | 0.078% |
| Nominal diagnostics | 15,620 | 186 | 15,423 | 11 | 0.071% |
| Diagnostics including angle change | 23,392 | 186 | 23,189 | 17 | 0.073% |

The last row includes the nominal diagnostics. The rate uses ticks with at least one enemy and one dynamic body, as in the earlier report. In First Line the entire crowd had returned to the pool on 186 fixed ticks. Counting those empty ticks as Unity selections gives 197/15,620 (1.26%) for the nominal diagnostics. Neither timed series had empty ticks. During the first 12 steps following timed hits, 1,388 of 1,395 steps ran on V5.

Across all three standard diagnostic passes, V5 handled every one of 1,350 steps with an active dash, including 162 player-owned dash steps. V5 handled 906/921 steps with a live airborne enemy. All 30 observed landing locks occurred on V5. No height or vertical velocity drift exceeded the 0.001 tolerance after landing. These conditions can overlap. A tick with a falling body may also contain an unrelated contact.

## Performance

The release player rendered the main camera on 702,160 of 702,160 checked intervals after warm-up. Matching each solver pair to the shorter game duration retained 685,656 measured intervals. Frame means pool intervals. Throughput change averages the rate change of each pair within an encounter, then gives the 12 encounters equal weight.

| Series | Pairs | V5 faster | Unity ms | V5 ms | Throughput | 95% interval | Unity with tick (ms) | V5 with tick (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Standard | 24 | 8 | 1.479 | 1.558 | -5.70% | -11.21% to -0.29% | 2.307 | 2.291 |
| Reversed | 24 | 16 | 1.449 | 1.425 | +3.14% | -6.45% to +12.31% | 2.258 | 2.077 |
| Combined | 48 | 24 | 1.464 | 1.491 | -1.28% | -7.76% to +4.61% | 2.283 | 2.187 |

The previous benchmark estimated +1.61% full-game throughput and 6.2% shorter matched single-step frames. **The full-game gain did not reproduce consistently.** V5's 95th / 99th percentile intervals were 2.790 / 3.855 ms against Unity's 2.752 / 3.913 ms in the standard series. The reversed series recorded 2.500 / 3.610 ms against 2.709 / 3.723 ms. Intervals without a fixed tick also moved. In the first series they averaged 1.498 ms versus 1.406 ms, and in the second 1.389 ms versus 1.378 ms. Whole-game variance and different fights prevent attributing the full change to the physics solver.

The 28,864 matched single-step frames averaged 4.2% shorter with V5. Weighting each level equally instead gives a V5 change of -0.061 ms per single-step frame, with a 95% resampling interval from -0.186 to +0.071 ms. The raw measurements favor V5 on fixed-step frames, with uncertainty across levels.

### Checks with the same enemy count

I also required the two solvers to report the same positive enemy count at the same tick, and the preceding interval to have no physics step in both. The increment is the difference between the current frame and that preceding frame, in milliseconds. This includes other fixed systems and variable render work. It cannot isolate solver CPU time.

| Enemies | Pairs | Unity ms | V5 ms | Unity increment | V5 increment | V5 minus Unity (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1-7 | 5800 | 1.824 | 1.877 | 0.513 | 0.455 | -0.058 |
| 8-15 | 12630 | 2.175 | 2.098 | 0.650 | 0.529 | -0.122 |
| 16-23 | 6817 | 2.681 | 2.396 | 0.778 | 0.630 | -0.148 |
| 24+ | 3111 | 2.519 | 2.521 | 0.805 | 0.714 | -0.090 |
| all | 28358 | 2.262 | 2.171 | 0.670 | 0.558 | -0.112 |

The average increment was 0.082 ms lower for V5 in the first series and 0.142 ms lower in the second. Both the smaller and largest enemy groups showed a lower increment even though their absolute single-step frames were slightly slower.

### Individual encounters

The first three numeric columns count secondary launches for the two standard diagnostic visits. Depth is the deepest secondary launch in those visits, with a dash for no transfer. Timing and fallback use the separate four timed visits per solver. Frame times average the four paired means. The last three columns show throughput changes for the first series, the reversed series and both.

| Campaign encounter | Old V5 | Unity | New V5 | Depth (old / Unity / new) | Fallback | Unity ms | V5 ms | First | Reverse | Both |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 01 First Line | 0 | 2 | 4 | - / 2 / 3 | 0/1688 | 1.196 | 1.506 | -13.4% | -23.5% | -18.5% |
| 02 Choose the Angle | 0 | 6 | 0 | - / 3 / - | 0/1687 | 1.193 | 1.519 | -13.9% | -25.6% | -19.7% |
| 07 Through the Opening | 1 | 0 | 2 | 2 / - / 2 | 0/2407 | 1.231 | 1.357 | -17.0% | +4.2% | -6.4% |
| 08 Changing Sides | 7 | 7 | 8 | 4 / 3 / 4 | 3/4295 | 1.429 | 1.466 | +0.6% | -5.7% | -2.5% |
| 10 Falling Giants | 1 | 2 | 1 | 2 / 3 / 2 | 0/2407 | 1.379 | 1.649 | -16.3% | -11.0% | -13.6% |
| 11 First Fuse | 1 | 0 | 1 | 2 / - / 2 | 4/2408 | 1.384 | 1.310 | +11.7% | -3.3% | +4.2% |
| 14 Committed Charge | 2 | 2 | 2 | 2 / 3 / 2 | 0/2408 | 1.287 | 1.215 | -0.2% | +13.2% | +6.5% |
| 18 Crowd Reaction | 2 | 2 | 3 | 2 / 2 / 2 | 8/2407 | 1.660 | 1.448 | +5.5% | +25.0% | +15.3% |
| 28 Crowd Channels | 1 | 2 | 2 | 2 / 2 / 2 | 7/4169 | 1.568 | 1.533 | -0.9% | +6.3% | +2.7% |
| 38 The Crowd Moves | 0 | 2 | 2 | - / 2 / 2 | 0/2405 | 1.526 | 1.507 | -5.7% | +10.1% | +2.2% |
| 48 Firebreak | 5 | 9 | 8 | 3 / 3 / 3 | 12/4187 | 2.132 | 1.905 | +0.4% | +26.7% | +13.5% |
| 68 Shifting Front | 4 | 7 | 7 | 3 / 3 / 2 | 0/3023 | 1.897 | 1.936 | -19.3% | +21.3% | +1.0% |

Choose the Angle contributed six Unity transfers and none for V5. V5 never got a direct launch in those two visits. This remains a difference in the opening fight. The aggregate improvement does not show parity in every level. Crowd Reaction's four throughput changes were -6.7%, +17.7%, +0.3% and +49.6%, so its +15.3% average is particularly sensitive to one visit.

## Implementation and verification

- **Approach speed and contact timing** (VISION-004, COMBAT-002/003/018). V5 used to discard the floor normal and all of its tangential effect. It now reuses the initial distance query on the real surface. An upward, nearly flat solid face within the contact tolerance contributes support according to gravity, the body's gravity factor, gap, timestep and combined material friction. Sliding and yaw share a Coulomb limit. Overlapping floor leaves contribute at most one load. The solver applies this after the initial contact pass and before travel, once per fixed tick regardless of later sweeps or slices. The floor alone cannot create a hit or bank. This approximates centered upright friction. Simultaneous wall and body loads can still resolve differently from Unity's iterative 3D solve.
- **Eligibility and attribution** (PLAYER-003, COMBAT-002/003/004/010/011/012/018, ENEMY-005 through ENEMY-008). The change applies to grounded dynamic bodies on real floors. A kinematic committed path, free fall and an unloaded body receive no support correction. Launch thresholds, damage, ownership, targeting, correction angles, radii, speed settings, same-step traversal and recovery stay the same. Dash filters, fall checks, compression and committed motor transfer equations are unchanged.
- **Inactive pillars** (PILLAR-002/005). In an initial diagnostic run a pillar disappeared on Falling Giants and V5 rejected 103 steps as invalid static geometry. PillarRegenerationSystem sets its scale to zero while unavailable. V5 now skips a zero-scale waiting or consumed pillar only when its collider filter permits no contacts. Active surfaces retain original Unity body indices. Restored pillars rejoin the ordinary sweep and distance queries. Stale or solid zero-scale states still reject the candidate. The three early diagnostic processes were separated before timing, and the 208 measured windows ran from a fresh start using one final executable.
- **Controlled tests.** A receiver accelerates at 18 m/s² for 30 ticks across a shot lane. With 0.05 and 0.60 friction under arithmetic mean, the supported gain is 0.24686 m/s each tick. On the frictionless surface the gain is 0.30000 m/s. Both solvers produced a single correctly attributed launch in the first case and a miss in the second. Other checks cover linear and angular friction together, partial and zero gravity, ceilings and gaps, stopping without reversal, overlapping supports, a committed driver and multiple transfers within a step. Four pillar cases cover waiting, consumed, upright, stale filters, static index retention and restoration.
- **Build and tests.** Both C# projects and the Windows release built without errors. Agent B recompiled successfully with no warnings in the changed files. All 87 PlanarCrowdTests, 58 Dasher, 27 EnemyGround, 644 Launch, 41 LinkedPair, 14 Ricochet and 33 DinoPillarTests results passed. Overlapping filters represent 853 distinct tests, including 12 added cases. The Editor had existing console errors. The CLI needed a reconnect after a domain reload and the bridge logged timeouts, but all seven final reports completed. No campaign save was shared with the test player.

## Method and limits

- **Player and control.** The same Windows x64 release executable ran on Unity 6000.6.11f1, Unity Physics 6.6.0 and Burst 2.0.0, D3D12, Core i9-14900KF with 31 job workers and an RTX 4090. The native control disabled PlanarCrowdSystem before play. Both modes retained the ordered Unity world, gameplay, queries and export. The probes and scripted input ran only in an offline project copy with separate product identity and saves. The source manifest records the local worktree on audit-b at 6900eaa9 and the player hashes.
- **Campaign.** Bootstrap and GauntletSequence loaded 12 real campaign scenes. Normal waves, enemy AI, damage, death, cooldowns and scoring ran. A script supplied movement and yaw and attempted a punch via the normal request path every 0.72 game seconds from 0.55 s. It bypassed hardware input and same-frame aim deferral. The script neither forced hits nor granted invulnerability. Recording started when enemies arrived and stopped on death, transition or the opening time limit. Limits were 7 s for 1 and 2, 18 s for 8, 28, 48 and 68, and 10 s for the rest. The sample covers scripted opening fights. It does not measure full-level clears or human perception.
- **Diagnostics.** Six processes used a 60 Hz capture clock at 1280 x 720. Each solver ran twice at nominal aim and once with a requested +0.5 degree yaw change. The primary interactions comparison uses the two nominal runs. Eight additional diagnostic processes repeated the same five selected scenes at zero offset in four balanced pairs, following the prior benchmark. Their 40 windows are kept separate from the 120 standard windows. The diagnostic sensitivity check adds the angle variation to the original two nominal passes. The observer sampled per-body launch sequence changes just after EnemyLaunchCollisionSystem and before recovery. Transitions overwritten inside one tick can be missed. Variable paths, death and hitstop change the number of accepted punches and the time exposed. Counts in a fight are correlated.
- **Replay.** Pairing uses scheduled button slots accepted and resolved in both visits with at least 0.25 game seconds left in each. Recipients use wave, spawn ordinal and archetype over a shared horizon of up to 60 ticks. Unknown identities are excluded, and at least one observation must have a target. The test measures practical repeatability of a whole scripted fight. Diverging inputs and poses prevent a conclusion about bitwise determinism.
- **Timing.** The four original timed processes ran Unity, V5, V5, Unity, reversing level order for the second pair. After seeing substantial variation between ticks, I repeated the same scenes with the same executable in V5, Unity, Unity, V5 order. The extra 48 windows are reported separately and pooled with the original 48. Timings discard the first game second and trim both visits at the shorter game duration in the pair. Coverage keeps the whole fight. Timing was uncapped with VSync off and Ultra quality. The hidden player explicitly rendered its URP main camera into a 1920 x 1080 texture. Update-to-Update intervals include gameplay, presentation and rendering work. Monitor presentation and final overlay composition were unverified. GPU times were unavailable. Sampling ran separately from the detailed diagnostic traces. The uncertainty interval resamples 12 encounter means 5,000 times and describes between-encounter variation on this machine.
- **Evidence.** The accompanying Gameplay10 archive contains the raw measurements, test reports, source hashes, earlier comparison tables, approach comparisons and reproduction scripts. See README.md for the analysis commands. Unity workflow references used were unity-cli.md, build-run-test.md, unity-pipeline.md, connectivity.md, commands/build-and-compilation.md, commands/editor-lifecycle-and-observability.md and commands/wait.md.
