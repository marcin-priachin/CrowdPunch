# Final encounter verification

## Opening roster and stage counts (2026-12-07)

FINALE-006 uses 40, 50 and 66 physical-body caps. The saved scene reserves all
15 non-boss types in stage 1. Ranged, Alien Spike and Sporella have separate
opening sequences with 7-, 9- and 11-second initial delays. The focused Unity
Edit Mode run passed 27 tests, including the slot counts and each anchor bank's
Baseline and Exploder supply. Unity compilation and the .NET build passed.

The baked Level Play preview instantiated all 15 types at full boss health
with 40 physical bodies. The controlled probe passed the retry, later stage
slot counts, victory neutralization and projectile cleanup checks. At the end
of a 692-frame stage-three Editor sample, 62 bodies were present. Mean frame
time was 17.35 ms and p95 was 22.11 ms. Difficulty and duration remain for a
manual balance playthrough.

## Chapter 9 roster revision (2026-11-17)

The saved stage groups add Mushroom Shooter, Alien Spike and Sporella in
stages 1, 2 and 3, respectively. The Unity scene check passed for the exact
specialist groups, 37/50/66 physical-body caps and per-anchor Baseline and
Exploder supply. Unity compilation and the .NET build passed. All 153 focused
tests passed, including the victory cleanup check with all three in-flight
shooter effects.

The isolated Editor preview observed all three new enemies in their stages.
It instantiated 37 opening bodies, verified the anchor-triggered fall, and
recorded an injected launched-body hit from 400 to 388 boss health. After
checking the authored landing and stun, the probe extended the live downed
window to observe both grounded attacks. It verified the fourth-anchor reset,
player-death retry and final campaign completion with no surviving enemies
or shooter effects. The late-stage sample observed 64 physical bodies and
616 Editor frames, with a 32.72ms mean and a 52.88ms 95th percentile. Clear
times and target-device performance still need playtesting.

## Committed attack facing (2026-11-05)

FINALE-003/007: visual facing is captured from the warning direction once per attack
sequence and retained through authored follow-through. It takes precedence over
viewer-facing flight in the late presentation update. Ordinary flight, takeoff and
stun retain viewer-facing behavior. Unity compilation, C# build and all three Wraith
presentation tests pass; the warning/release regression now explicitly verifies
facing through preparation and follow-through for all four attacks.

## Reference lightning and footprint flashes (2026-11-05)

FINALE-003/007, VISION-005/006: attack lightning now follows the supplied blue-white
reference with jagged branching filaments, layered blue/cyan halos, fine white cores
and flared blue/cream impact crowns. The grounded circular spell distributes strikes
across its full radius; bolt height, width, placement and splash size scale with the
copied attack footprint. Circle and lane flashes fill the exact resolved footprint
and fade once. ReduceFlashes lowers their opacity and uses saturated lightning cores.
Warning geometry, combat timing, damage and actor animation are unchanged.

- Unity compilation and the C# build pass (318 existing warnings, zero errors).
- All three Wraith presentation tests pass.
- The controlled five-attack baked-world probe passes warnings, correct one-shot
  impacts, effect expiry, cancellation and retry cleanup. Captures were inspected.
- A focused paused presentation capture shows the 12 m circular spell; this uses
  an injected presentation snapshot and a temporary camera for framing. Saved image:
  `Images/FinaleLightning/CircularSpell.png`. It is not evidence of a natural playthrough.
- A direct ReduceFlashes check at the same impact age reduces floor-flash alpha
  from 0.1712 to 0.0447 and restores the original setting afterward.
- A stage-three sample observes 64 physical bodies. Two hundred warmed updates of
  simultaneous warning/impact geometry average 2.043 ms CPU, zero managed allocation,
  and 8,343 vertices inside the fixed 16,384-vertex buffer. The existing dust pool is
  still twelve effects. Whole-Editor samples: 174 frames, 34.68 ms mean, 57.17 ms p95.
  These local tool/Editor measurements do not establish a target-platform GPU/FPS budget.

Logs and probes are under ignored `Temp/FinaleVisuals` (`lightning-build.txt`,
`probe.txt`, `lightning-profile.txt`). Human playtesting of overlapping threats remains.

## Low grounded body and circular attacks (2026-11-05)

FINALE-003/007: the active grounded Wraith is lowered approximately 2.83 world metres.
Its fixed grounding offset is now 0.1892595, measured across the active grounded clips;
death retains its own -1.2274525 clearance. The old directional stab is replaced by
the authored Spin Wing Slash Attack. Both grounded attacks now resolve full circles:
12 m wing sweep (`slamRadius`) and 12 m shockwave (`shockwaveRadius`). Both radii remain
editable. Warnings, radial dust and rotating crescent sweep effects match the full
damage footprint. Airborne lanes and all attack/vulnerability timings are preserved.

Unity compilation, C# build and all **25 finale-filtered tests** pass. New geometric
tests check 32 directions per grounded attack, just inside/outside the radius and
body-radius overlap. The clip-envelope regression checks the active grounded clips
with their lower offset and death with its separate offset. A live objective-downing
probe verifies the lower model, stun, resumed radial attack, takeoff and retry.
Diagnostics are in `Temp/FinaleVisuals`; no natural combat/balance playthrough is claimed.
The five-attack live probe also passes warning/contact/effect expiry, cancellation
and retry checks with the new radial sweep and spell. Inspected captures of the
lower stun pose and circular attacks are saved in `Images/FinaleGrounded`.

## Downing presentation (2026-11-05)

FINALE-002/003/007, VISION-005/006: completed anchors now produce a cream/cyan burst
and an outlined curved pull tether with directional packets and a ribcage binding.
Landing retains the cartoon dust and impact rings. The downed body has two visible
floor leashes, capture brackets, temporary floor cracks and the existing cyan
vulnerability ring. Three stars orbit the head only during the actual initial stun.
Falling and stun use sampled authored Take Damage poses and viewer-facing orientation;
active grounded attacks retain their own authored animation and direction.

Unity compilation and the C# build pass with zero errors and the existing 318
project/package warnings. All 23 finale-filtered EditMode tests pass; the three
Wraith presentation regressions also pass after the final leash/facing refinement.
A controlled live probe completes a baked anchor and checks pull, landing/stun,
stun-end, takeoff cleanup and retry cleanup. This injects objective completion and
restores player health; it is not a natural combat/balance playthrough.

Selected inspected game-camera captures are in `Images/FinaleDowning`. Diagnostic
logs, profiling and the probe are under ignored `Temp/FinaleVisuals/Downing`.
The effects use one fixed-capacity mesh and no crowd queries; body shading, scale,
ECS movement, damage, landing warning and vulnerability timing remain unchanged.
A warmed active-grounded mesh sample (600 vertices, 200 direct updates) averages
0.111 ms CPU per update with zero managed bytes allocated. This local Editor sample
does not measure full-frame/GPU cost or establish a target-platform performance budget.

## Cartoon attack presentation (2026-11-05)

Requirements: FINALE-003/007, VISION-005/006. Level 81 now uses filled violet warning
footprints with inset plum/warm borders, countdown ticks and cream chevrons. The
Wraith faces the viewer throughout flight/takeoff and turns toward grounded attacks,
using eased authored preparation,
individual contact frames and full follow-through. Projectile bolts, lane slashes,
radial impact rings and pooled cream dust replace warning-only attack feedback.
Damage geometry, timings, health and vulnerability tuning are unchanged.

- Unity compilation and `dotnet build Assembly-CSharp.csproj --no-restore` pass.
  MSBuild reports 318 existing package/project warnings and zero errors.
- The Unity Editor `Finale` test filter passes **23/23** tests. This includes scale,
  materials, authored clips, contact/follow-through, cancellation, grounded bounds,
  objective ownership, rebound, campaign and trajectory regressions.
- A controlled baked-world probe injects all five attacks. Each warning appears,
  each confirmed resolution emits the correct effect once, warnings clear at contact,
  and impact geometry expires. Cancelling a sweep for an anchor landing emits no
  sweep impact; retry clears attack sequences and effects. Player health is restored
  during this probe; it is not a natural combat or balance playtest.
- Game-camera captures of every warning/impact were visually inspected. Selected
  images are in `Images/FinaleAttacks`. The fixed grounding offset was corrected from
  -0.6337264 to -1.2274528 after the existing envelope test exposed floor penetration
  during the stab/death clips. All eight clip envelopes now pass at authored scale.
- At stage three the live probe observed all **66 physical enemy bodies**. A warmed
  simultaneous circular warning and impact uses 2,376 vertices in one mesh and a
  fixed twelve-effect dust pool. Across 200 direct presentation updates, CPU time
  averages **0.509 ms**, with **zero managed bytes allocated**. A separate 166-frame
  Editor sample averages 36.63 ms, p95 60.95 ms. These are local Editor/tool samples,
  without a comparative baseline or standalone Player/GPU benchmark; OQ-001 remains
  unresolved.
- No new gameplay exceptions were logged. The Editor still logs its existing
  `Synty.SidekickCharacters.ToolDownloader` window error on play-mode transitions.

Ignored diagnostic outputs: `Temp/FinaleVisuals/probe.txt`, `profile.txt`,
`dotnet-build.txt`, all ten warning/impact PNGs, and the injected probe scripts.
Human playtesting should still assess warning overlap and readability while moving
through the encounter; no full manual playthrough or standalone build is claimed.

Viewer-facing follow-up: Unity compilation, C# build and all three Wraith presentation
tests pass. Six direct facing checks across three camera positions in flight and
takeoff confirm upright camera-facing orientation. The late presentation update runs
after CameraFollow; attack geometry and movement remain ECS-owned.

Date: 2026-10-14. Unity: 6000.3.10f1. Requirements: FINALE-001 through FINALE-007; LOOP-002/006.

## Playable content

Use the existing Level Play window to select level 81, **Bring Down the Sky**. It runs through Bootstrap in editor preview without writing normal campaign progress. Normal campaign progression reaches it after level 80; Chapter 9 contains this single level. Existing completion IDs remain unchanged, including saves that had completed all 80 earlier levels.

The saved main scene is `Assets/CrowdPunch/Scenes/Campaign/Campaign_81.unity`, with its ECS SubScene in the adjacent `Campaign_81` directory. The supplied Goleling model, four installations, navigation, obstacles, bounded supply sequences, animation controller and warning presentation are wired into these assets. Earlier campaign scenes and shared ordinary enemy profiles were not changed.

## Implemented rules and checks

| Requirements | Evidence |
| --- | --- |
| FINALE-001 / LOOP-002/006: campaign append and save compatibility | EditMode tests cover 81 entries, nine chapter boundaries, the old 80-completion save, build registration and previous chapter access. Live preview loads index 80 with all four baked anchors. |
| FINALE-002/004: anchor lifecycle and ownership | Tests cover immediate cancellation/downing, player versus boss/enemy ownership, paused shell/core punch access, rail motion and physical docking. Live probe verifies spent-anchor retention, fourth-use reset and full retry. Existing cover, shell, rail and barricade regression fixtures pass. |
| FINALE-003: boss cycle and attacks | Live baked-world probe observes both airborne warnings, falling/landing, fixed initial stun, alternating grounded slam/shockwave, harmless takeoff and resumed flight. |
| FINALE-005: damage and rebound | Tests cover vulnerability, separate impact/blast identities, duplicate rejection and safe rebound preserving the launch. An injected moving ECS body physically hits the stationary grounded boss, reducing health from 6000 to 5700. |
| FINALE-006: supply | Current authored caps are 37/50/66 physical bodies; the final maximum remains 60 roots plus six Snake segments. Phase population and per-bank ammunition assertions pass. Earlier stage-three sample contains 65. Existing normal profiles are reused. Retry restores supply; victory clears reservations and survivors. |
| FINALE-007: victory and cleanup | Live probe verifies immediate damage/supply suppression and final campaign completion without clearing anchors. A separate simultaneous lethal player/boss probe reaches CampaignComplete with player health zero and RunFailed false. Scene exit leaves zero finale bosses, anchors or supply components, camera offset zero and hostile damage suppression false. |

## Automated and Editor results

- Focused Unity EditMode run: **69 passed, 0 failed, 0 skipped**, including 11 finale cases and related campaign/objective regressions.
- Unity script compilation: no compilation failure.
- `dotnet build Assembly-CSharp.csproj --no-restore -p:BuildProjectReferences=false -m:1 -v:q`: successful with existing project/package warnings; no errors. Building referenced Unity-generated package projects is disabled for this check.
- Controlled live probe passed through the entire cycle, fourth-anchor reset, player death/retry, final victory and scene exit. The probe injects anchor hits, launches and lethal damage and restores player health outside its death test. It is behavioral verification, not evidence of natural combat balance.
- Final Game-view inspection confirms the airborne model and player are visible after tuning the camera look height and moving the entrance rock clear of the player spawn.
- `git diff --check` reports no whitespace errors.

Local diagnostic outputs are in ignored `Temp/FinaleValidation`: `editmode-results.xml`, `editmode-summary.txt`, `playcheck.txt`, `dotnet-build.txt` and `flight-final.png`. `FinalePlayCheck.Start()` reruns the controlled play probe; `FinaleTestRunner.Run()` reruns the focused EditMode suite.

An initial broader Chapter 8 run also exposed an unrelated existing level-74 barricade assertion: its test expects four required hits while the saved asset has three. That older scene and tuning were left unchanged. The focused suite includes the Chapter 8 save/progression test affected by this implementation, rather than claiming the entire repository suite passes.

## Tuning and performance limits

`Assets/CrowdPunch/Data/Campaign/Finale/FinaleSettings.asset` owns boss tuning: 6000 health, stages at 67%/34%, 2.5-second fall, 24-second vulnerability with a 7-second initial stun, 2.5-second takeoff and a 3-second victory. The rebound safety cone is 35 degrees. These are delegated starting values, not additional design requirements. Wave assets are in the same directory; shell/core assets are `Data/Campaign/Settings/L81_Shell.asset` and `L81_Solid.asset`. Supply bank/stage/recall settings are on scene authoring.

A stage-three Editor sample recorded 719 frames at 65 bodies: mean 16.69 ms, p95 19.39 ms. Samples exclude debugger/tool stalls of 0.5 seconds or more. This is a bounded local Editor observation, not a target-platform performance guarantee or a standalone Player build benchmark; target hardware remains OQ-001.

Remaining human verification: play naturally with keyboard/mouse and controller; tune the 6-8 minute and 6-8 downing targets; assess camera framing throughout movement, warning overlap, landing escape routes, anchor readability, supply usefulness and stage difficulty. No full manual combat playthrough or standalone build is claimed.

## Boss feedback update (2026-10-14)

The boss health bar is saved on the finale scene's presentation object. Following the user's appearance correction, it is a red fill only, centered at the top, with no panel, health track or text. Its 900-by-14 reference-pixel rectangle uses the player's 1920-by-1080 Canvas scale, fill thickness and 60-pixel top margin. The cyan model tint and pulsing ground ring indicate vulnerability. The opening hint sits below the bar; its graphics do not intercept input.

The initial feedback update passed Unity compilation and live checks of health updates, vulnerable model tint/ring, and the ring turning off at takeoff. Game-view screenshots including overlay UI were inspected using ScreenCapture. The optional dotnet check could not resolve 122 Unity-generated package references under Temp/Bin after the Editor session reset; these are CS0006 missing assembly errors rather than Unity script compilation errors.

Live lifecycle checks of the initial feedback update verified that retry restores one boss HUD at full health and selecting level 1 leaves zero boss HUD components. No encounter simulation or balance changes were made for either feedback update.

The simplified red-bar revision passes Unity compilation. Its running Game-view screenshot was inspected: one red Image, zero text components, no background, centered top placement and the intended thin shape. Setting health to 50% produces a 0.5 fill fraction in the 900-by-14 reference-pixel bar.

## Phase population update (2026-10-14)

The user requested increasing crowd supply across the boss's health stages, with the current size retained as the maximum. The saved tuning uses existing minimum-stage activation and bounded replenishment; it does not change enemy stats or attack cadence.

| Health stage | Each anchor bank | Root slots | Physical-body cap including six Snake segments |
| --- | --- | --- | --- |
| 1: above 67% | 4 Baselines, 1 Exploder | 31 | 37 |
| 2: 67% to 34% | 6 Baselines, 1 Exploder | 44 | 50 |
| 3: below 34% | 8 Baselines, 2 Exploders | 60 | 66 |

The four initial banks retain their original asset GUIDs with reduced counts. Eight additional bank sequences add slots at stages two and three. Specialist recipes, the LinkedPair, spawn regions, replacement delays and the former 66-body maximum remain intact. `Crowd Punch > Campaign > Apply Finale Phase Supply` applies this authoring change without duplicating stage sequences.

Verification: 69 focused EditMode tests pass, including all phase population caps and each bank's Baseline/Exploder counts. A live baked-world population probe observes 31, 44 and 60 root entities after health-threshold changes, then 31 again after retry. Player damage was disabled for that controlled population check; the cap includes six possible Snake segments, and actual visible population can be smaller during replacement delays. Results are saved in `Temp/FinaleValidation/phase-population.txt`. An attempted full encounter probe ended early because the current saved 300 boss health was exhausted by its injected physical hit; its fixture now scales that injected hit to keep it nonlethal. This update does not claim a newly completed full combat/balance playthrough.
