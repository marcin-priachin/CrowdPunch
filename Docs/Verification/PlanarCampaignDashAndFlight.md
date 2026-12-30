# V5 campaign benchmark with active Dashers and airborne enemies

**Timed fallback fell from 10.286% to 0.084%.** The updated V5 handled 15,465 of 15,478 fixed steps in the two uncapped passes. No active dash or unresolved ground rejection occurred. The remaining 13 steps included ten vertical responses and three planted resistance contacts. The comparable [previous launch transfer run](PlanarCampaignTransfers.md) recorded 1,730 fallbacks in 16,819 steps. That is a 99.2% relative reduction in fallback rate across separate samples.

**The full-game gain was modest.** Equal weighting of the 12 encounter means gave +1.61% throughput versus a fresh Unity Physics control. The 95% resampling interval was -1.10% to +4.33%. Matched frames containing a fixed step were 6.2% shorter on average. This run supports a smaller average improvement than the earlier +3.31%, with uncertainty about the size and direction of the full-game effect.

**Chains still reached depth four in both solvers.** The primary replays produced fewer, faster secondary launches in V5 than Unity. Across six nominal pairs on the five affected encounters V5 recorded 59 transfers versus 60 for Unity, with more direct launches on V5. The controlled three-transfer case checks the actual physics result and chain credit with and without a concurrent dash and falling spawn.

## Solver selection

The standard sequence covered 120 scripted opening fights, 79,378 fixed steps and both solver modes in the same Windows release build. The fresh Unity control ran 40,284 steps. V5 ran 39,094 steps and selected its planar branch on 39,058 (99.91%). Every recorded step agreed with the simulation selected in Unity. The 40 extra diagnostic fights are reported separately.

| Window | Previous V5 fallback | Current V5 fallback |
| --- | ---: | ---: |
| Both uncapped passes | 1,730 / 16,819 | 13 / 15,478 |
| First uncapped pass | — | 7 / 7,806 |
| Second uncapped pass | — | 6 / 7,672 |
| 12 steps following a registered body hit, including blocks | 30 / 677 | 1 / 610 |
| Same window excluding armor blocks | 30 / 533 | 1 / 408 |
| At least 24 enemies reported | 337 / 2,193 | 1 / 1,439 |
| Both nominal diagnostic passes | 1,494 / 15,534 | 15 / 15,704 |

The 12-step figures use the same shot windows as the previous report. The population count comes from the enemy query and can include pooled entities. The peak reported count was 32. The previous timed sample attributed 1,003 steps to dashes, 724 to ground state and three to resistance. The first rejection labels the whole step. Window lengths vary with deaths, hitstop and player state.

| Encounters that previously triggered dash or ground fallback | Previous | Current |
| --- | ---: | ---: |
| 11 First Fuse | 124 / 1,204 | 2 / 1,204 |
| 14 Committed Charge | 324 / 1,204 | 0 / 1,204 |
| 18 Crowd Reaction | 300 / 1,204 | 4 / 1,204 |
| 48 Firebreak | 627 / 2,163 | 4 / 955 |
| 68 Shifting Front | 353 / 1,694 | 0 / 1,283 |

The largest difference in recording length was Firebreak. The equal-duration cases in First Fuse, Committed Charge and Crowd Reaction alone dropped from 748 to six fallbacks. The three timed resistance steps were one on Changing Sides and two on Crowd Channels.

### Did V5 really handle the new cases?

In all three V5 diagnostic passes, post-physics snapshots recorded at least one active Dasher on **1,223 steps**. V5 handled all 1,223, including 967 with intentional dashes and 256 with player-owned dashes. Counting simultaneous Dashers separately gave 1,238 body observations. All 793 nominal dash steps used V5.

At least one live body was still airborne on **985 diagnostic steps**. V5 handled 968 (98.27%). Multiple bodies can share a step. Of 2,031 individual airborne samples, 1,995 occurred on V5. All 33 first observed landing locks occurred on V5. These counters sample after physics and can omit the final airborne state on the landing tick.

All **33 matched spawn arcs** had the same duration through lock and identical recorded heights in the two solvers. Maximum recorded vertical speed difference was 0.000001 m/s. The V5 traces contained 5,966 locked samples of those live bodies with no height or vertical speed error exceeding 0.001. Pooled bodies parked outside the arena are excluded. The initial comparison that exposed the speculative bounce is described under implementation.

## Gameplay and chain propagation

The primary comparison uses only the two nominal 60 Hz diagnostic visits to each encounter. Body collisions include special paths such as a launched Dasher sweep or a linked launch. The positive-impulse subset requires a recorded impulse. Speed is the observed horizontal speed at the first launch snapshot. Counts refer to actual player-owned launches attributed to a punch.

| Metric | Previous V5 | Fresh Unity | Current V5 |
| --- | ---: | ---: | ---: |
| Game seconds | 258.9 | 266.8 | 261.7 |
| Punches / body hits / armor blocks | 298 / 61 / 14 | 304 / 66 / 22 | 299 / 63 / 15 |
| Direct launches | 48 | 47 | 50 |
| Secondary launches | 34 | 40 | 24 |
| Secondary launches per direct launch | 0.71 | 0.85 | 0.48 |
| Punches with propagation | 20 | 22 | 17 |
| Median first transfer delay in fixed ticks | 13.5 | 38 | 14 |
| Mean maximum depth per direct-launching punch | 1.65 | 1.66 | 1.47 |
| Secondary launches at depth 3 or above | 10 | 11 | 5 |
| Deepest transfer / deepest including explosions | 5 / 6 | 4 / 4 | 4 / 4 |
| Median secondary speed in m/s | 47.59 | 31.16 | 61.05 |
| Positive impulse count / median speed in m/s | 28 / 57.85 | 29 / 53.79 | 18 / 75.33 |
| Explosion launches / banks | 8 / 81 | 8 / 71 | 6 / 90 |
| Enemies defeated / player deaths | 84 / 5 | 83 / 4 | 79 / 4 |

All 24 new nominal transfers occurred on planar steps. V5 owned 5,000 of 5,004 nominal player-flight steps. On Changing Sides one punch produced transfers at ticks 819, 821 and 896, with speeds 127.29, 111.38 and 34.27 m/s at depths two, three and four. The earlier V5 depth-five peak occurred on native fallback. The matched-duration comparison over 15,595 ticks produced 38 Unity transfers and 24 V5 transfers. The yaw-offset runs added 11 transfers apiece. Combining both aim settings gave 51 transfers in 66 direct launches for Unity and 35 in 74 for V5. The detailed speed distributions are in speeds.csv.

### Additional checks on the five affected encounters

After seeing a shortfall in the primary runs, I repeated First Fuse, Committed Charge, Crowd Reaction, Firebreak and Shifting Front four more times per solver, at nominal aim. These are the five encounters with dash or ground fallback in the prior benchmark. Each pair used the same level order, with two pairs in each direction and balanced engine order. The extra 40 diagnostic windows are excluded from the standard sequence, timing, repeatability and headline fallback numbers.

| Five affected encounters | Unity transfers / direct | V5 transfers / direct | Mean max depth Unity / V5 |
| --- | ---: | ---: | ---: |
| Two primary nominal pairs | 23 / 24 | 14 / 22 | 1.64 / 1.62 |
| Four additional pairs | 37 / 51 | 45 / 60 | 1.63 / 1.66 |
| All six pairs | 60 / 75 | 59 / 82 | 1.63 / 1.65 |
| All six through the shorter tick count per pair | 53 / 68 | 59 / 81 | 1.61 / 1.66 |

Across six pairs, both solvers produced 34 punches that propagated and reached a maximum transfer depth of four. V5 produced 14 transfers at depth three or above versus 12 for Unity. The normalized transfer rate remained lower for V5 at 0.72 versus 0.80 per direct launch. Median transfer speed here was 36.0 versus 49.2 m/s, or 61.5 versus 71.0 m/s with a positive impulse. V5's 28 transfers on steps with a dash or a falling body compare with 27 for Unity. A simultaneous state need not have caused the transfer.

| Six nominal pairs | Unity transfers | V5 transfers | Peak depth Unity / V5 |
| --- | ---: | ---: | ---: |
| First Fuse | 1 | 1 | 2 / 2 |
| Committed Charge | 4 | 9 | 2 / 2 |
| Crowd Reaction | 15 | 8 | 4 / 3 |
| Firebreak | 26 | 24 | 3 / 4 |
| Shifting Front | 14 | 17 | 3 / 3 |

The primary shortfall did not repeat consistently, and the pooled totals hide differences by encounter. Crowd Reaction is the clearest remaining gap. In the earlier V5 run these five levels had 25 transfers from 25 direct launches, including a depth-five chain under native fallback. The other seven levels had nine transfers from 23 direct launches previously and ten from 28 now. The original and current game sessions diverge and the extra pairs were selected after the first comparison. This evidence supports continued propagation and similar observed depth on the affected levels. It cannot establish identical chain frequency or speed. No transfer or damage multiplier was adjusted to fit these samples.

## Performance and repeatability

| Matched gameplay windows | Unity | V5 |
| --- | ---: | ---: |
| Frames used | 181,557 | 183,111 |
| Mean frame time | 1.331 ms | 1.315 ms |
| Median | 1.204 ms | 1.191 ms |
| 95th percentile | 2.234 ms | 2.132 ms |
| 99th percentile | 3.272 ms | 3.274 ms |
| Frames over 16 ms / over 33 ms | 7 / 3 | 8 / 2 |
| Pooled throughput | 751.1 fps | 760.3 fps |
| Mean matched single-step frame | 2.021 ms | 1.896 ms |

V5 was faster in 17 of 24 pairs. The first run averaged +0.09% and the reverse-order run +3.14%. The largest negative pair was Falling Giants at -16.99%, followed by +0.52% in reverse order. Both observations are included. Equal-level gain differs from pooling all frames. Matched single-step intervals align level, repetition and fixed tick. Of 13,772 matches, 13,678 had the same reported population. They include other frame work and do not isolate solver CPU cost. The seven matched fallback intervals averaged 5.044 ms versus 2.487 ms for their Unity counterparts. This is a tiny sample of unusual contacts and solver switches, and includes the cost of the rejected candidate.

The complete timed windows recorded 317 punches, 63 body hits, 16 armor blocks and 93 defeats for Unity versus 301, 52, 17 and 63 for V5. Both had four deaths on Firebreak and Shifting Front. V5 had 257.2 game seconds of exposure against 274.4 for Unity. Performance comparisons trim the longer visits. Raw outcome counts still reflect different paths and early deaths.

| Matched button slots | Unity | V5 |
| --- | ---: | ---: |
| Repeat hit/miss changes | 20 / 127 | 16 / 127 |
| Repeat recipient changes among active slots | 18 / 23 | 15 / 23 |
| Repeat changes in transfer count | 7 / 127 | 7 / 127 |
| Hit/miss changes at +0.5 degrees against run one | 21 / 127 | 20 / 123 |
| Hit/miss changes at +0.5 degrees against run two | 16 / 130 | 17 / 127 |

For nominal replay requests on the same tick, within 10 cm and 0.1 degrees, hit results changed on 2 of 81 Unity pairs and 4 of 68 V5 pairs. Only 11 and 14 of these pairs respectively had a hit in either visit. The whole-fight counts favor V5 on some measures, but they do not establish greater predictability for equivalent player inputs.

## Encounter detail

Transfers and peak transfer depth use nominal diagnostics. A dash in the depth column indicates no transfer. Frame times and throughput use both matched uncapped pairs per encounter. Fallback uses the whole timed V5 recording.

| Campaign encounter | Old transfers | Unity | New V5 | Transfer depth (old / Unity / new) | Fallback | Unity ms | V5 ms | Throughput change |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 01 First Line | 0 | 3 | 0 | - / 3 / - | 0.00% | 1.213 | 1.092 | +11.2% |
| 02 Choose the Angle | 0 | 3 | 0 | - / 3 / - | 0.00% | 1.185 | 1.097 | +7.8% |
| 07 Through the Opening | 0 | 0 | 1 | - / - / 2 | 0.00% | 1.139 | 1.169 | -2.6% |
| 08 Changing Sides | 9 | 8 | 7 | 4 / 3 / 4 | 0.05% | 1.351 | 1.288 | +4.9% |
| 10 Falling Giants | 0 | 0 | 1 | - / - / 2 | 0.00% | 1.324 | 1.453 | -8.2% |
| 11 First Fuse | 3 | 0 | 1 | 2 / - / 2 | 0.17% | 1.169 | 1.144 | +2.2% |
| 14 Committed Charge | 3 | 1 | 2 | 2 / 2 / 2 | 0.00% | 1.149 | 1.174 | -2.1% |
| 18 Crowd Reaction | 3 | 5 | 2 | 2 / 4 / 2 | 0.33% | 1.454 | 1.398 | +4.0% |
| 28 Crowd Channels | 0 | 1 | 1 | - / 2 / 2 | 0.09% | 1.465 | 1.463 | +0.2% |
| 38 The Crowd Moves | 0 | 2 | 0 | - / 2 / - | 0.00% | 1.375 | 1.377 | -0.1% |
| 48 Firebreak | 10 | 11 | 5 | 5 / 3 / 3 | 0.42% | 1.627 | 1.598 | +1.8% |
| 68 Shifting Front | 6 | 6 | 4 | 3 / 3 / 3 | 0.00% | 1.625 | 1.619 | +0.4% |

## Implementation and checks

- **Active dashes** (ENEMY-005 through ENEMY-008). The solver checks the live Dasher collision mask and keeps solid arena contacts. All ordinary contacts, including compression, use the same pair filter. Active Dashers cannot receive the committed motor's momentum repair. The final preparation tick stays solid. DasherObstacleRedirectSystem consumes the selected contact stream at its existing point in the post-physics order. It retains solved direction, head-on reflection, dash speed, hit state and distance accounting. The existing sweeps still distinguish player contact, intentional pass-through and a player-owned launch. A stale solid mask rejects the candidate.
- **Airborne motion** (COMBAT-018). A falling body with a known floor uses gravity scaled by its gravity factor, followed by travel and linear damping. Temporary height data is indexed by the original solver slot and exists only when needed. For upright capsules and spheres, the vertical center segments must overlap throughout the step for a lateral impulse. A high crossing can pass clear. Possible cap contacts and nearby solid surfaces during a fall conservatively send the whole step to Unity before export. The native solver can return a speculative rebound. Unobstructed upward and downward flight before the landing lock can then resume on V5. Ground projection still handles punch snaps, lock and horizontal momentum.
- **Why keep a floor fallback.** An initial diagnostic pass locked the level 11 spawn on tick 37. The Unity control had the same height (0.08432 m) and vertical speed (-6.0495 m/s) on tick 36 but produced a +1.8687 m/s vertical rebound on tick 37 and locked on tick 62. The final version preserves the physical surface response. The two initial diagnostic processes were set aside before any timing. The standard sequence and extra diagnostic pairs used the same final binary.
- **Scope.** No changes to damage, chain thresholds, ownership, propagation order, committed trajectory response, recovery, pooling, ground projection, enemy settings, campaign assets or the existing solver switch. The gameplay rules stay with the existing systems (VISION-004, PLAYER-003, COMBAT-002/003/010/011/012/018).
- **Regression coverage.** The new cases check intentional pass-through versus a single attributed sweep, repeated contacts, transition into recovery, stale masks, speed and direction at a stopped or glancing wall, gravity and damping against Unity, cached-plane landing, physical floor rebound and return to V5, crossing above a crowd versus an actual two-link chain, and rejection of raised ledges and cap impacts. The wall tests distinguish a body stopped at the face from a speculative approach across a gap, where Unity can still have forward velocity. The controlled three-transfer case retained depths two through four, one damage history entry per recipient, punch attribution and 60.29 m/s final speed in both creation orders with and without a simultaneous dash and overhead spawn.
- **Verification.** Agent B on Unity 6000.6.11f1 passed all 75 PlanarCrowdTests, 58 Dasher, 27 EnemyGround, 644 Launch, 41 LinkedPair and 14 Ricochet results. Filters overlap, giving 817 distinct passing tests. The 19 additional planar cases include two mixed-state cases added after timing. Both C# projects, Unity compilation and the Windows release build finished with zero errors. The Editor console retained earlier errors, including the corrected test assertion spelling and bridge timeouts. Neither affected the final test results. The 18 measured processes finished with no logged gameplay exceptions. Asset data and runtime source hashes were compared against the build copy. The instrumented script hashes and Editor test digest are separate in the kit.

## Method and limits

- **Player and control.** The same Windows x64 release executable ran on Unity 6000.6.11f1, Unity Physics 6.6.0 and Burst 2.0.0, D3D12, Core i9-14900KF with 31 job workers and RTX 4090. The native control disabled PlanarCrowdSystem before play. Both modes retained the ordered Unity world, gameplay, queries and export. The probes and scripted input ran only in an offline project copy with separate product identity and saves. The source manifest records the local worktree on audit-b at 6900eaa9 and the player hashes.
- **Campaign.** Bootstrap and GauntletSequence loaded 12 real campaign scenes. Normal waves, enemy AI, damage, death, cooldowns and scoring ran. A script supplied movement and yaw and attempted a punch via the normal request path every 0.72 game seconds from 0.55 s. It bypassed hardware input and same-frame aim deferral. No forced hits or invulnerability. Recording started when enemies arrived and stopped on death, transition or the opening time limit. Limits were 7 s for 1 and 2, 18 s for 8, 28, 48 and 68, and 10 s for the rest. The sample covers scripted opening fights. It does not measure full-level clears or human perception.
- **Diagnostics.** Six processes used a 60 Hz capture clock at 1280 x 720. Each solver ran twice at nominal aim and once with a requested +0.5 degree yaw change. The primary interactions comparison uses the two nominal runs. The combined sample adds the angle variation as a sensitivity check. The observer sampled per-body launch sequence changes just after EnemyLaunchCollisionSystem and before recovery. Transitions overwritten inside one tick can be missed. Variable paths, death and hitstop change the number of accepted punches and the time exposed. Counts in a fight are correlated.
- **Replay.** Pairing uses scheduled button slots accepted and resolved in both visits with at least 0.25 game seconds left in each. Recipients use wave, spawn ordinal and archetype over a shared horizon of up to 60 ticks. Unknown identities are excluded, and at least one observation must have a target. The test measures practical repeatability of a whole scripted fight. Diverging inputs and poses prevent a conclusion about bitwise determinism.
- **Timing.** The four timed processes ran Unity, V5, V5, Unity, reversing level order for the second pair. Timings discard the first game second and trim both visits at the shorter game duration in the pair. Coverage keeps the whole fight. Timing was uncapped with VSync off and Ultra quality. The hidden player explicitly rendered its URP main camera into a 1920 x 1080 texture. Update-to-Update intervals include gameplay, presentation and rendering work. Monitor presentation and final overlay composition were unverified. GPU times were unavailable. Sampling ran separately from the detailed diagnostic traces. The uncertainty interval resamples 12 encounter means 5,000 times and describes between-encounter variation on this machine.
- **Evidence.** The accompanying Gameplay9 archive contains the raw measurements, test reports, source hashes, earlier comparison tables, airborne trace comparisons and reproduction scripts. See README.md for the analysis commands. Unity workflow references used were unity-cli.md, build-run-test.md, unity-pipeline.md, connectivity.md, commands/build-and-compilation.md, commands/editor-lifecycle-and-observability.md and commands/wait.md.
