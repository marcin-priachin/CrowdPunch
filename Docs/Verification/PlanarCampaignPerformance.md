# V5 campaign performance and replay consistency

**The update improved slow frames and replay consistency. Average throughput showed no reliable gain.** Against a fresh build of the previous V5, the average encounter's 95th-percentile frame fell from 2.466 to 2.240 ms (9.2% shorter). The 99th percentile fell 6.6%. Both improved in all four sets of 12 encounters. Mean throughput changed by -0.62% with a 95% interval of -4.82% to +4.18%. Unity Physics was faster overall in this run.

**Repeated punches were more consistent.** The set of launch recipients changed on 1 of 15 comparable punches, down from 9 of 20 before the change. Depth changed on 4 of 135 matched attempts, down from 10 of 137. Some fights still diverged after contact.

**All three versions produced 37 secondary launches and reached depth four.** Updated V5 recorded 21 punches that propagated, compared with 24 for each control. V5 fell back to Unity Physics on 25 of 32,899 active timed steps (0.076%), below both the fresh previous player (0.093%) and the archived result (0.102%).

## Full-game performance

The first comparison matches all three versions on timing series, encounter, repetition and game duration. Each column covers the same 48 opening fights. Frame intervals come from the rendered game. The two percentage changes in throughput compare the updated V5 with each control using this common window.

| Metric | Previous V5 | Unity Physics | Updated V5 |
| --- | ---: | ---: | ---: |
| Measured frame intervals | 347,230 | 360,027 | 339,746 |
| Pooled mean frame time | 1.430 ms | 1.377 ms | 1.460 ms |
| Mean of encounter 95th percentiles | 2.466 ms | 2.154 ms | 2.240 ms |
| Mean of encounter 99th percentiles | 3.493 ms | 3.109 ms | 3.263 ms |
| Intervals over 8.33 ms | 61 | 54 | 56 |
| Intervals over 16.67 ms | 26 | 15 | 16 |
| Mean frame containing the same single fixed tick | 2.093 ms | 2.131 ms | 2.111 ms |
| Increment over preceding frame, equal population | 0.527 ms | 0.655 ms | 0.530 ms |
| Updated V5 throughput vs control | -0.62% | -4.61% | — |
| 95% interval for throughput change | -4.82% to +4.18% | -7.96% to -0.95% | — |
| Windows where updated V5 was faster | 28/48 | 24/48 | — |

The 95th percentile improved in 36 of 48 windows vs previous V5. The average reduction was 0.226 ms (95% interval 0.054 to 0.389 ms). The 99th percentile improved in 30 of 48, by 0.230 ms on average (0.062 to 0.400 ms). The percentiles describe frame consistency. The very few misses of a 60 Hz frame budget limit conclusions about player-visible hitching.

In the last set, throughput changes against previous V5 ranged from -36% on First Fuse to +39% on Crowd Channels. The same matchups retained much smaller differences in the extra cost of a physics tick. All runs are included. Frames in the same process can share changes in machine load. The encounter intervals cannot fully describe that variation.

### Comparison with the earlier benchmark protocol

The following two-way comparison lets Unity and updated V5 play until the earlier of their own endpoints, even if the previous V5 fight ended sooner. This is the protocol used in the [preceding report](PlanarCampaignPropagation.md). It gives 29,404 aligned frames with one simulation tick. The three-way comparison above has 28,235.

| Series | Pairs | V5 faster | Unity ms | V5 ms | Throughput | 95% interval | Unity with tick (ms) | V5 with tick (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Standard | 24 | 9 | 1.435 | 1.485 | -2.62% | -8.55% to +3.23% | 2.236 | 2.143 |
| Reversed | 24 | 15 | 1.343 | 1.466 | -7.14% | -12.18% to -1.86% | 2.076 | 2.149 |
| Combined | 48 | 24 | 1.388 | 1.475 | -4.88% | -8.05% to -1.52% | 2.156 | 2.146 |

Time between simulation ticks averaged 1.418 ms on V5 and 1.327 ms on Unity. That difference outweighs the savings on physics ticks at these uncapped frame rates. With equal positive enemy counts, a single step and a preceding frame with no step, V5 added 0.124 ms less on average (18.5%). The advantage grew to 0.159 ms with 24 or more enemies. This is a whole-frame comparison including AI and other game systems. It does not isolate a physics function.

| Enemies | Pairs | Unity ms | V5 ms | Unity increment | V5 increment | V5 minus Unity (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1-7 | 5817 | 1.687 | 1.721 | 0.512 | 0.408 | -0.104 |
| 8-15 | 12802 | 2.074 | 2.075 | 0.639 | 0.521 | -0.118 |
| 16-23 | 6608 | 2.461 | 2.454 | 0.751 | 0.621 | -0.131 |
| 24+ | 4141 | 2.575 | 2.461 | 0.868 | 0.709 | -0.159 |
| all | 29368 | 2.155 | 2.145 | 0.672 | 0.548 | -0.124 |

All 1,083,489 timed intervals checked after warm-up across the three versions had corresponding main-camera renders. The checks include intervals beyond the matched endpoints. No GPU durations were reported, so the data cannot attribute the between-tick gap to a particular render or simulation subsystem.

## Predictability

The same recorded input schedule ran twice per version. The first enemy positions matched within 1 mm in all 12 encounters in each comparison. Matching scheduled attempts separates a changed hit from a button press rejected during cooldown. Unknown identities are excluded from recipient comparisons.

| Nominal repeats | Previous V5 | Unity Physics | Updated V5 |
| --- | ---: | ---: | ---: |
| Accepted on one visit only | 10 | 4 | 7 |
| Hit versus miss changed | 9/137 | 4/139 | 6/135 |
| Direct recipients changed | 8/20 | 1/16 | 1/15 |
| Any launch recipients changed | 9/20 | 1/16 | 1/15 |
| Secondary count changed | 6/137 | 2/139 | 3/135 |
| Maximum depth changed | 10/137 | 2/139 | 4/135 |
| Encounter outcome changed | 1/12 | 2/12 | 1/12 |
| Enemy defeat count changed | 6/12 | 4/12 | 4/12 |
| Shared body positions within 10 cm, ticks 1–120 | 6,841/7,080 | 7,080/7,080 | 7,080/7,080 |
| Shared body positions within 10 cm, entire window | 59.8% | 72.4% | 76.1% |

Across both V5 replays, 49,598 of 65,136 shared body samples stayed within 10 cm, up from 40,918 of 68,410. The previous build exceeded that distance before tick 120 on Through the Opening and Shifting Front. All six remaining V5 hit changes came from Crowd Channels (three), Firebreak (one) and Shifting Front (two). The only changed known recipient set was in Firebreak. This is improved repeatability, with no promise of deterministic outcomes.

Changing yaw by half a degree still mattered. Relative to the first nominal visit, 15/139 matched hit results changed on V5 and 19/142 on Unity. In the first nominal V5 versus Unity comparison, hit results differed on 9/145 matched attempts and recipients on 4/18. Repeated inputs and intentionally varied aim answer different questions.

## Chain propagation and depth

A punch can launch several enemies directly. A secondary launch is a player-owned launch caused by a body collision and attributed to the originating punch. Depth starts at one. Mean maximum depth includes punches that generated a direct launch and stopped there. These are the two nominal passes over the 12 encounters.

| Interaction | Previous V5 | Unity Physics | Updated V5 |
| --- | ---: | ---: | ---: |
| Game seconds | 269.64 | 274.75 | 263.95 |
| Accepted punches | 303 | 313 | 305 |
| Body hits / blocks | 69 / 19 | 70 / 20 | 62 / 17 |
| Punches producing a direct launch | 49 | 50 | 44 |
| Direct launches | 49 | 54 | 50 |
| Secondary launches | 37 | 37 | 37 |
| Secondary per direct launch | 0.755 | 0.685 | 0.740 |
| Punches that propagated | 24/49 (49.0%) | 24/50 (48.0%) | 21/44 (47.7%) |
| Median ticks from direct to first secondary when present | 31.5 | 18 | 37 |
| Mean maximum depth per direct punch | 1.65 | 1.62 | 1.68 |
| Transfers at depth 3 or higher | 11 | 10 | 13 |
| Deepest transfer | 4 | 4 | 4 |
| Explosion launches | 14 | 11 | 10 |
| Wall banks | 72 | 76 | 73 |
| Enemy defeats / player deaths | 89 / 3 | 101 / 4 | 90 / 5 |

The count and depth held up, while the median first transfer came 5.5 ticks later than previous V5 and 19 ticks later than Unity in the nominal sample. Including the angle variation gives 57 transfers each at a median of 17 ticks on V5 versus 16.5 on Unity. These small samples mix different punches. Trimming all three nominal fights to their common 15,533 fixed ticks yielded 37 secondary launches in previous V5, 35 in Unity and 36 in updated V5.

For 29 punches the updated player had the same initial recipient set and input slot under both solvers. Over the first 60 ticks or shorter common tail, the two solvers agreed on propagation, transfer count and recipients in all 29 cases, with 15 transfers each. Over the full respective tails agreement fell to 25/29, with 19 transfers each. This subset excludes divergent starts. The [archived V5](PlanarCampaignPropagation.md) had 40 secondary launches from 45 direct launches and a mean maximum depth of 1.70. Rerunning that version produced the different counts in the first column.

### Crowd Reaction and the five focused encounters

Across six nominal pairs on Crowd Reaction, Unity and V5 each launched 24 enemies directly and 12 secondarily. Both had 12 punches that propagated, mean depth 1.50 and peak depth two. The prior archived six-pair V5 sample had 10 secondary launches from 22 direct, mean depth 1.41 and peak three. The new sample had no depth-three transfer here. The first two visits in the fresh previous V5 produced two transfers versus four each in the updated player.

The initial eight enemies in each of the six pairs put V5 within **1.29 mm** of Unity at worst at tick 120, just before the first launch. Mean planar separation was 0.55 mm, compared with 542 mm in the archived benchmark. Stable steering choices reduced differences on the approach. Across all five focused encounters, the six pairs yielded 67 transfers from 75 direct launches on V5 and 72 from 75 on Unity. Mean depth was 1.67 and 1.68 respectively. Both reached four.

## Branch coverage and encounter breakdown

V5 ran 32,874 of 32,899 active timed ticks. Of those planar ticks, 32,034 (97.4%) had no impact entries and could skip the contact graph. The 25 fallbacks comprised 24 vertical motion or 3D contact cases and one resistance case. One of 1,475 active steps within 12 ticks after a recorded body hit fell back. In the nominal diagnostics all 37 V5 secondary launches happened on planar steps. The fresh previous player fell back on 30 of 32,156 timed steps. The archived run fell back on 34 of 33,491.

Counts and peak transfer depth use both nominal visits. A dash means no secondary launch. Fallback uses the four timed V5 visits. Frame times are the means of each encounter's four two-way window means. Percentage columns give the updated V5 throughput change versus Unity.

| Campaign encounter | Old V5 | Unity | New V5 | Depth (old / Unity / new) | Fallback | Unity ms | V5 ms | First | Reverse | Both |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 01 First Line | 4 | 4 | 4 | 3 / 3 / 3 | 0/1688 | 1.087 | 1.270 | -21.1% | +0.1% | -10.5% |
| 02 Choose the Angle | 0 | 4 | 4 | - / 3 / 3 | 0/1688 | 1.114 | 1.078 | +3.1% | +4.0% | +3.6% |
| 07 Through the Opening | 0 | 2 | 2 | - / 2 / 2 | 0/2407 | 1.244 | 1.326 | +8.5% | -15.1% | -3.3% |
| 08 Changing Sides | 6 | 0 | 3 | 4 / - / 2 | 0/4328 | 1.431 | 1.511 | +6.8% | -14.1% | -3.6% |
| 10 Falling Giants | 0 | 0 | 0 | - / - / - | 0/2408 | 1.305 | 1.486 | -6.8% | -13.8% | -10.3% |
| 11 First Fuse | 2 | 0 | 0 | 2 / - / - | 4/2408 | 1.134 | 1.357 | -4.5% | -20.0% | -12.3% |
| 14 Committed Charge | 2 | 2 | 2 | 2 / 2 / 2 | 0/2406 | 1.223 | 1.411 | -6.6% | -15.5% | -11.1% |
| 18 Crowd Reaction | 2 | 4 | 4 | 2 / 2 / 2 | 8/2408 | 1.419 | 1.540 | -13.1% | +2.1% | -5.5% |
| 28 Crowd Channels | 4 | 0 | 5 | 3 / - / 4 | 1/4253 | 1.502 | 1.640 | -16.4% | +3.3% | -6.5% |
| 38 The Crowd Moves | 2 | 2 | 0 | 2 / 2 / - | 0/2407 | 1.484 | 1.686 | -1.9% | -13.3% | -7.6% |
| 48 Firebreak | 13 | 15 | 12 | 4 / 4 / 4 | 12/4270 | 1.932 | 1.929 | +16.3% | -9.7% | +3.3% |
| 68 Shifting Front | 2 | 4 | 1 | 2 / 2 / 2 | 0/2228 | 1.801 | 1.707 | +4.3% | +6.4% | +5.3% |

## What changed in the game

- **Steering and contact attempts (COMBAT-016).** Scene loading could give the same enemy a different ECS entity index. Variation in navigation request timing, route choice, reserve positions and contact timings then started before the first punch. Each wave member now carries a snapshot of the spawn random state. Reading it consumes no random draws. Normal waves, the two ends of a linked pair, armor ammunition and pillar supplies use this path. The contact pursuit count starts its existing random stream from the lowest nonzero seed among the initial eligible candidates. Reordering those candidates no longer changes the stream. Eligibility, resampling, inclusive count limits, cooldown ranges, distance ranking and prescribed entity-index tie breaks remain intact. Unseeded entities keep allocation-based variation. The random choices in a particular encounter can change.
- **Contact handling (VISION-004, COMBAT-002/003/004/010/011/012/018, ENEMY-005 through ENEMY-008).** When an active planar tick has no impacts, the collision system avoids copying aim candidates, allocating a contact list and scheduling the contact jobs. An enabled committed motor can still process its own sweep that tick. Empty planar buffers also bypass listener synchronization. Dasher impact handling requires a Dasher. The native route still reads its collision stream. No change to the V5 kernel, fallback conditions, attack strength, material friction, ownership, propagation thresholds, wall response, recovery, damage or chain depth.
- **Forecasting (PLAYER-003/004/008/009).** PlayerPunch publishes the existing scaled readiness deadline through PlayerEcsBridge. The presentation system can omit hidden dotted trajectory work if a full maximum frame still cannot reach readiness. It keeps pending snapshots, live targeting and solid arrows, and resumes tracing in time for the next eligible click. Cooldowns, input acceptance and launch commitment still belong to their original systems. The Unity control in the updated build shares this change, the steering adjustments and the Dasher check.
- **Verification.** Both C# projects built with existing warnings and zero errors. Agent B recompiled and passed 1,000 results across 11 overlapping Edit Mode filters, or 944 distinct tests. Nine new cases cover enabled and disabled motor sweeps on empty planar ticks, hit and miss cooldowns, dotted and solid previews, pursuit count resampling with reversed allocation, attack intervals with and without a windup, and reserve positioning and navigation staggering. Both standalone x64 release builds succeeded. See the architecture notes for the bridge and ECS ownership changes.

## How to read the experiment

- **Versions.** Previous V5 is a fresh Windows build from the local sources before these edits. Unity Physics and updated V5 use a second Windows build. The native control disables PlanarCrowdSystem before play. Both paths retain the ordered Unity world, gameplay, queries and export. The probes only run on offline copies with a separate product identity, local saves and no Steam session. The source manifest records the worktree on audit-b at 6900eaa9 with local changes, player hashes and probe hashes. The [archived benchmark](PlanarCampaignPropagation.md) is historical context, separate from the new three-way comparison.
- **Game.** Bootstrap and GauntletSequence loaded 12 real campaign encounters with normal movement, AI, spawning, damage, death, cooldowns and scoring. A script supplied movement and yaw and attempted a punch through the normal request path every 0.72 game seconds from 0.55 s. It bypassed hardware input. It never guaranteed a hit or granted invulnerability. Recording started when enemies arrived and stopped at death, transition or the opening time limit. Limits were 7 s on 1 and 2, 18 s on 8, 28, 48 and 68, and 10 s elsewhere. This measures scripted openings. It cannot establish how the full campaign feels to a human player.
- **Diagnostics.** 96 primary windows used 1280 x 720 with a 60 Hz capture clock. Each version ran twice at nominal aim. The updated player also ran each solver at +0.5 degrees. Four extra balanced pairs over five scenes added 40 focused windows. The observer recorded changes in launch sequence after collision handling and before recovery. Transitions overwritten inside one tick can be missed. Different paths, deaths and hitstop affect exposure and accepted punch counts. Repeated actions within a fight are correlated.
- **Replays.** Compare scheduled input slots accepted and resolved on both nominal visits with at least 0.25 game seconds left in both. The launch comparison uses up to 60 ticks after the request, truncated to the shared tail. Recipients are keyed by wave, spawn ordinal and archetype. Recipient comparisons require at least one recipient in either run and exclude unknown identities. A change in the set can include hitting on just one visit. Position comparisons only use unambiguous active body identities at shared ticks. This measures repeatability of a scripted fight, including diverging poses and input timing.
- **Timing.** 144 uncapped windows ran in 12 processes on Unity 6000.6.11f1, Unity Physics 6.6.0 and Burst 2.0.0, D3D12, Core i9-14900KF with 31 workers and an RTX 4090. Each process visited all 12 encounters. In the first series Unity ran first, then previous V5, then updated V5. The second visit reversed both the version and encounter orders. The next series swapped which solver started. Each fixed step was 1/60 s. Timing discards the first game second and uses the shortest game duration in the comparison. Branch coverage keeps the entire fight. The throughput percentage averages ratios per encounter with equal weight. Mean frame time pools individual intervals. The 95% intervals resample the 12 encounter means 5,000 times and do not account for every source of machine load.
- **Rendering.** Timed runs used 1920 x 1080 at Ultra quality with VSync off. The hidden player rendered the URP main camera to a texture. Update-to-Update intervals include gameplay, presentation and rendering. The measurements do not verify monitor presentation or final overlay composition. GPU durations were unavailable. Fixed-tick frames still include the rest of the game.
- **Evidence.** The accompanying Gameplay11 archive contains the raw measurements, test reports, source hashes and scripts. See README.md for the analysis commands. Unity workflow references used were unity-cli.md, build-run-test.md, unity-pipeline.md, connectivity.md, commands/build-and-compilation.md, commands/editor-lifecycle-and-observability.md and commands/wait.md.
