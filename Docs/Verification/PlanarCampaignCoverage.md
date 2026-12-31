# V5 campaign benchmark after expanding planar coverage

**Timed fallback fell from 65.18% to 10.19%** across the same 12 campaign openings. V5 handled 14,468 of 16,109 steps and all steps in six encounters. In the first 12 ticks after a non-blocked enemy hit it handled 519 of 543 steps, up from zero of 520. More of the fight now runs through V5, including propagation and rebounds.

The comparison found no clear full-game speedup or repeatability advantage. In the two nominal diagnostic runs, V5 produced more direct launches and banks, fewer secondary launches and a shallower maximum chain than the fresh Unity control. The gameplay rules and tuning stayed in place. The physical outcomes vary enough to warrant checking the feel of fast transfers and dense chains, particularly in Firebreak.

## What changed

- **Committed launches** (PLAYER-003/004, COMBAT-002/003/012). The existing motor owns the saved trajectory, live obstruction checks and release. V5 sweeps its driven disc without recoil or overlap displacement. At real contacts, both solvers use the same incoming velocity, mass and material calculation for partial segments, including the crowd remainder. Ordinary damage, armor, ownership, propagation and recovery still come from the original combat systems.
- **Defeats** (COMBAT-010/011/018). Bodies with suspended colliders keep their motion slots and stay outside the contact grid. Only after V5 accepts the step does the Unity integrator advance those slides with gravity and damping. A lethal hit during flight leaves the body solid until defeat. Existing ground and perimeter handling still applies.
- **Encounter contacts** (VISION-004, LINK-002, COVER-003, NINJA-003, SNAKE-001/004, WIZARD-005). Planar contacts feed the same boss, boss-head, Chicken, Rolling, Dino, Ninja and Wizard listeners in their existing system order. Pair filtering accounts for linked partners, launched bodies crossing a cover enclosure, Ninja dashes, Snake heads and segments. Special bodies keep their motion and material properties. Driven and unequal-mass contact batches use physical constraints because the ordinary crowd compression approximation assumes equal, freely moving bodies.
- **Safe handoff.** The solver records the first rejection reason per step. A rejected candidate exports no movement or impacts. One solver still owns the entire world for that tick. The existing switch, scene data, combat constants and progression rules are unchanged by this revision.

## Fallback in live gameplay

The previous column comes from the original integrated V5 run in [the earlier campaign report](PlanarCampaignGameplay.md). Each build has its own Unity control. Coverage uses the full timed window, including warm-up. These are counts of fixed physics steps, independent of how many frames were rendered.

| Timed V5 sample | Previous Unity fallback | Updated Unity fallback |
| --- | ---: | ---: |
| All active crowd steps | 10,244 / 15,716 (65.18%) | 1,641 / 16,109 (10.19%) |
| At least 24 enemies | 1,486 / 1,684 (88.24%) | 211 / 1,553 (13.59%) |
| Next 12 ticks after any body hit | 616 / 698 (88.25%) | 24 / 721 (3.33%) |
| Next 12 ticks excluding block-only hits | 520 / 520 (100%) | 24 / 543 (4.42%) |
| Changes of solver during a fight | 63 | 38 |

The reduction was 55.0 percentage points, or 84.4% relative. Of the 1,641 remaining fallback steps, **887** had active Dasher dashes, **753** lacked a locked ground constraint and **one** required a planted target's resistance Jacobian. These are first blocking conditions and may coexist. No timed step was rejected for a motor, a defeated collider, an unsupported listener, geometry, non-finite motion or the sweep budget. Across all five V5 passes, including the yaw variation, fallback was 4,147 / 40,250 (10.30%), previously 26,232 / 39,724 (66.04%).

The two nominal diagnostic passes captured the following overlapping groups. State was sampled after launch collision processing. A motor, suspended collider or linked endpoint can share a step with an unrelated dash that requires Unity.

| State or event observed | Handled by updated V5 | Share |
| --- | ---: | ---: |
| Committed motor enabled | 2,203 / 2,418 steps | 91.1% |
| Defeated collider suspended | 4,258 / 4,926 steps | 86.4% |
| Linked endpoint present | 1,884 / 2,852 steps | 66.1% |
| Player-owned body in flight | 4,830 / 5,677 steps | 85.1% |
| Body-to-body launches | 22 / 29 events | 75.9% |
| Confirmed banks | 106 / 114 events | 93.0% |

Previously V5 handled 256 / 4,215 player-owned flight steps (6.1%), 2 / 38 transfers and 3 / 73 banks. The release captures directly exercise rotating cover and Dino. The broader listener checks also use Editor fixtures. The 12 openings do not cover every encounter phase.

## Results by encounter

The level number is the global campaign index. Peak is the largest observed enemy count across the four timed visits. Frame columns average two matched run means. Throughput change averages the two ratios of V5 to Unity frame rates. Positive values favor V5.

| Campaign encounter | Peak enemies | Previous fallback | Updated fallback | Fallback steps / total | Unity ms | Updated V5 ms | Throughput change |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 01 First Line | 3 | 64.7% | 0.00% | 0 / 844 | 1.250 | 1.192 | +5.0% |
| 02 Choose the Angle | 12 | 19.9% | 0.00% | 0 / 844 | 1.209 | 1.212 | -0.3% |
| 07 Through the Opening | 8 | 100.0% | 0.00% | 0 / 1,203 | 1.267 | 1.226 | +3.3% |
| 08 Changing Sides | 32 | 55.3% | 0.05% | 1 / 2,164 | 1.466 | 1.688 | -11.7% |
| 10 Falling Giants | 14 | 100.0% | 0.00% | 0 / 1,204 | 1.518 | 1.352 | +12.4% |
| 11 First Fuse | 8 | 52.9% | 10.31% | 124 / 1,203 | 1.259 | 2.419 | -37.1% |
| 14 Committed Charge | 8 | 63.9% | 26.91% | 324 / 1,204 | 1.259 | 2.736 | -42.0% |
| 18 Crowd Reaction | 16 | 82.0% | 20.80% | 250 / 1,202 | 1.471 | 2.724 | -31.6% |
| 28 Crowd Channels | 32 | 23.8% | 0.00% | 0 / 1,996 | 1.676 | 1.483 | +13.0% |
| 38 The Crowd Moves | 16 | 36.7% | 0.00% | 0 / 1,203 | 1.537 | 1.362 | +13.0% |
| 48 Firebreak | 32 | 100.0% | 34.10% | 667 / 1,956 | 1.822 | 1.674 | +9.0% |
| 68 Shifting Front | 16 | 100.0% | 25.32% | 275 / 1,086 | 1.887 | 1.667 | +14.0% |

## Full-game timing

| Matched gameplay windows | Unity Physics | Updated V5 mode including fallback |
| --- | ---: | ---: |
| Rendered frame samples | 170,844 | 160,887 |
| Mean interval | 1.464 ms | 1.557 ms |
| Median | 1.283 ms | 1.323 ms |
| 95th percentile | 2.640 ms | 2.793 ms |
| 99th percentile | 3.735 ms | 4.635 ms |
| Over 16.67 ms | 11 | 159 |
| Offscreen throughput | 683 frames/s | 642 frames/s |

The pooled frame rates weight runs by their duration. With encounters weighted equally, V5 throughput changed by **-4.4%** with a 95% level-bootstrap interval from **-16.2% to +6.1%**. V5 was faster in 13 of 24 pairs. The first pair of runs averaged -0.3% and the reverse pair averaged -8.6%. The previous build's pooled means were 1.332 ms for Unity and 1.325 ms for V5. Even the Unity control changed between sessions, which limits comparisons across builds.

**Slow-frame check.** Four consecutive encounters (18, 14, 11 and 8) in the second V5 pass contained 146 of its 159 slow frames across both passes. Even intervals with no fixed step slowed down. In Committed Charge those intervals averaged 3.536 ms with V5 versus 1.194 ms with Unity. The cause is unresolved. A separate repeat of these four encounters in both orders gave the following results. All primary frames remain in the comparison above.

| Four-encounter subset | Original timing sample | Separate repeat |
| --- | ---: | ---: |
| Mean paired throughput change | -30.58% | -0.08% |
| Unity frames over 16.67 ms | 3 / 65,979 | 7 / 69,022 |
| V5 frames over 16.67 ms | 148 / 47,698 | 9 / 68,601 |

The slowdown did not reproduce on the subset. Its shorter run and different loading history leave sustained performance an open question.

For 14,016 matched single-tick frame intervals the mean was 2.264 ms with Unity and 2.443 ms in V5 mode. The increase over each interval's preceding frame was 0.162 ms smaller with V5. Adjacent frames can differ in other work, so that last comparison cannot establish solver cost. The full-game timing above is the primary result.

## Gameplay interactions

Each column covers two nominal diagnostic visits per encounter. Totals include all observed play to death or the end of the opening window. Scored defeats are the game counter. A direct punch may launch more than one enemy. A body hit can include an armor block.

| Observation | Previous V5 | Fresh Unity | Updated V5 |
| --- | ---: | ---: | ---: |
| Game seconds | 264.38 | 263.24 | 267.52 |
| Accepted punches | 303 | 308 | 307 |
| Body hits including block-only | 61 | 54 | 65 |
| Block-only hits | 17 | 16 | 17 |
| Direct launches | 45 | 37 | 50 |
| Body-to-body transfers | 38 | 39 | 29 |
| Explosion launches | 10 | 12 | 8 |
| Maximum chain depth, direct = 1 | 5 | 4 | 3 |
| Confirmed banks | 73 | 68 | 114 |
| Scored defeats | 79 | 82 | 77 |
| Player deaths | 4 | 5 | 3 |

In the fresh control, 22 punches produced transfers and the median first transfer came 13 ticks after a direct launch (217 ms). For updated V5 that was 20 punches and 14 ticks (233 ms). Median direct speed was 90 m/s in both. Median secondary speed was 35.95 m/s with Unity and 42.92 m/s with V5. The separate real-time passes recorded 307 / 306 punches, 60 / 62 body hits, 92 / 90 scored defeats and 5 / 4 player deaths for Unity / V5.

**Equal-duration check.** Truncating each nominal diagnostic pair to its common fixed ticks left 15,195 steps per solver, with 156,239 and 156,358 summed enemy observations. Unity and V5 still produced 35 and 26 transfers respectively. Firebreak alone accounted for eight of the nine net missing transfers (11 versus 3). The players and crowds followed different paths, so the counts cannot isolate a single contact rule.

In these same windows, Unity recorded 66 banks across 4,655 player-owned flying body-ticks and V5 recorded 106 across 7,216. Counting each flying body separately gives **0.85 versus 0.88 banks per flying body-second**. More time in flight explains much of the raw difference. Peak observed planar speed in flight was 120.6 m/s with Unity and 161.1 m/s with V5. The V5 maximum came on a secondary launch in Changing Sides, repeat 1, tick 1,075. Driven sources can retain speed after impact under COMBAT-012. No new speed cap or rebound multiplier was introduced.

## Predictability

| Scripted replay comparison | Unity Physics | Updated V5 |
| --- | ---: | ---: |
| Matching opening positions | 12 / 12 | 12 / 12 |
| Hit/miss changed on repeat | 14 / 134 (10.4%) | 17 / 124 (13.7%) |
| Known launch recipient set changed | 13 / 19 | 13 / 21 |
| Transfer count changed | 10 / 134 | 5 / 124 |
| Maximum depth changed | 16 / 134 | 15 / 124 |
| Eligible slots accepted in only one repeat | 11 | 23 |
| Hit/miss changed with +0.5 degree yaw | 18 / 130 (13.8%) | 19 / 120 (15.8%) |

Repeats agreed more often on the number of transfers with V5, and less often on hit/miss. The earlier V5 repeat changed 13 / 134 hit outcomes. In the fresh cross-solver comparison, 23 / 128 matched punches changed hit/miss in each nominal pair. These are small, correlated samples. Replaying a fight can accumulate differences in movement, received hits, cooldowns and timing. It measures practical repeatability of this script, without establishing deterministic replay or how predictable the game feels to a person.

## Method and verification

- **Build and isolation.** Agent B, audit-b at 6900eaa9 with local V5 changes. Unity 6000.6.11f1, Unity Physics 6.6.0 and Burst 2.0.0, Windows x64 release, D3D12, Core i9-14900KF with 31 job workers and RTX 4090. Both modes used one instrumented executable. The control disabled PlanarCrowdSystem before play and kept the existing ordered Unity Physics path. Both used the same world construction, queries, movement, export and gameplay systems at 60 physics ticks per game second. The probes, scripted input, isolated product name, offline platform and separate saves lived only in a disposable copy.
- **Campaign.** Bootstrap and GauntletSequence loaded 12 real campaign encounters with offline preview access. Waves, AI, obstacles, attacks, damage, scoring, death and presentation were live. A script supplied movement and yaw and attempted a punch via the player controller and normal combat request every 0.72 game seconds from 0.55 s. It bypassed hardware input and same-frame aim deferral. Health, crowd sizes and launches were left to gameplay. Capture started at enemy arrival and stopped on death, transition or a time limit. Limits were 7 s for 1 and 2, 18 s for 8, 28, 48 and 68, and 10 s for the rest. Results cover scripted openings. No human playtest, complete campaign or player-weighted average was measured.
- **Timing.** Four processes ran Unity, V5, V5, Unity, reversing level order for the second pair. Active gameplay ran uncapped with VSync off. Frame comparisons drop the first game second and truncate each pair at its shorter duration. The bootstrap resamples 12 level means 5,000 times and describes variability across these encounters on this machine. A separate four-process check repeated the indicated subset without changing the primary sample.
- **Rendering.** The hidden Windows player suppressed normal camera output, so URP explicitly rendered the main camera to a 1920 x 1080 texture on Ultra. Update-to-Update intervals include game logic, simulation, presentation and rendering work. The camera counter advanced for all 338,949 intervals between consecutive post-warm-up timed samples before matching. GPU timings were unavailable. Monitor presentation and final overlay composition remain unverified. These rates describe offscreen throughput.
- **Diagnostics.** Six processes used a 60 Hz capture clock at 1280 x 720. Each solver had two nominal passes and a requested +0.5 degree yaw variation. Detailed recording stayed outside the timing runs. The observer sampled player-owned launches after EnemyLaunchCollisionSystem and before recovery. Sequence changes on a body identify launches. Multiple transitions overwritten within a single tick can be missed.
- **Replay.** Accepted, resolved punches were paired by scheduled button slot with at least 0.25 game seconds left in both observations. Recipients use wave, spawn ordinal and archetype. Cases with unknown identities were omitted, and at least one observation had to have a target. Recipient sets, transfers and depth use at most 60 common ticks after the request. Unmatched slots are reported separately.
- **Checks.** Both C# projects built with zero errors. Unity compiled the project and passed all 39 focused planar cases, including 22 added cases. Nine overlapping Edit Mode filters passed 1,433 cases representing 1,213 distinct Crowd Punch test names. They include launch, boss, Dino, cover, Linked Pair, Wizard, Ninja and Snake tests. The release build succeeded. The primary 120 encounter records contained 79,817 fixed steps. Recorded solver choice agreed with the simulation type on every step. An additional 16 timing records passed the follow-up checks. The accompanying Gameplay6 kit includes the probes, test reports, source hashes, previous comparison tables, raw measurements, analysis and reproduction instructions.
- **Unity workflow references.** The checks used unity-cli.md, build-run-test.md, unity-pipeline.md, connectivity.md, commands/build-and-compilation.md, commands/editor-lifecycle-and-observability.md and commands/wait.md.
