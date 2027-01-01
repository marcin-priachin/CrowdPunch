# Crowd Punch: 80-level campaign proposal

Date: 2026-10-10. Revised: 2026-11-17. The roster and reinforcement revision is implemented across all nine chapters. Encounter counts and cadence are starting values for playtesting.

The opening-hint proposals below are historical. INFO-002 in the [GDD](GDD.md) defines the current HUD.

Source: `C:/Users/pc/Downloads/Crowd_Punch_80_Level_Campaign_Plan.md` plus current repository design, configuration and authoring inspection. The user explicitly selected full-table review before Chapter 1 implementation, then requested Chapters 2 through 8 in sequence. All 80 levels and their campaign infrastructure are authorized and implemented.

## Approved variety and reinforcement revision (2026-11-16, LOOP-011)

The user approved the three-shooter plan, then requested Chapters 1 through 9.
This section supersedes conflicting composition and cadence rules in the original
proposal and the 2026-10-14 revision. The Chapter 1–8 tables reflect the revised
assets.
Level 81 follows FINALE-001..007 and the authored roster in [Final Encounter](FinalEncounter.md#crowd-and-ammunition).

Preserve all 81 stable IDs, existing objectives, boss order, save/unlock behavior,
boss arena geometry, track routes and barricade room chains. Ordinary enemy stats
remain shared. Replace Baselines with meaningful combinations, reducing total counts
where specialist pressure warrants it. Baseline percentages below apply to mixed
wave-clear encounters, excluding introductions and ammunition-dependent support.

| Chapter | Enemy integration and encounter emphasis | Baseline target | Static hazard target |
|---|---|---|---|
| 1 / 1-10 | Mushroom Shooter at 5, returning at 8/9. Preserve fundamentals at 1-4 and target objectives. Dino closes the chapter. Timed practice at 2/8/9. | 65-75% | None; cover and firing lanes first. |
| 2 / 11-20 | Preserve Exploder 11 and Dasher 14; introduce Alien Spike at 15. One Spike in 17 support; alternate Spike/Exploder and Shooter/Dasher groups at 18; 19 stays gentle. | 55-65% | None; retain hazard introduction order. |
| 3 / 21-30 | Preserve Armor, Elite, defense and ground introductions. Add familiar Shooters/Spikes to 22/28; keep 25/27 focused on their hazard lessons. | 50-60% | Introduce permanent at 25, periodic at 27; about 3 patches at 28. |
| 4 / 31-40 | Preserve Wizard 31 and Trail 33. Shooter/Trail at 35; varied established normals at defense 36. Rotate Shooter/Armor, Spike/Exploder and Wizard/Trail at 38. | 45-55% | 2-3 in pressure encounters 35/36, 4 at 38; 39 stays quiet. |
| 5 / 41-50 | Preserve LinkedPair 41. Sporella introduction replaces 43's current mix; Sporella/Armor/LinkedPair practice at 45, varied defense at 47, all three shooter roles across groups at 48. Retain relief at 46/49. | 40-50% | 2-3 in pressure encounters, 4-5 at 48. |
| 6 / 51-60 | Preserve Dragon 52. Modest Shooter/Sporella support at 53/54. Dragon/Sporella then Spike/Exploder at 55; alternate combinations at 58; 59 stays light. | 40-50% | 3-4 in pressure encounters, 5-6 at 58; clear rail corners. |
| 7 / 61-70 | Preserve Snake 61. Shooter/Trail at 63; Snake/Sporella then Spike/Exploder at 65; limited Shooter/Dragon at 67. Change dominant threats between sectors at 68. | 35-45% | 3-5 in pressure encounters, 6 at 68; retain tail and rail access. |
| 8 / 71-80 | Preserve Ninja 71. Shooter support at 72; Ninja/Sporella and Armor/Spike at 73; distinct normal mixtures at defenses 75/77. All archetypes across successive groups at 78; keep 76/79 as relief. | 35-45% | 4-5 in pressure encounters, 6-8 across 78; connected safe routes. |
| 9 / 81 | Guarantee every non-boss type in the opening stage with 40/50/66 physical-body budgets. Preserve reliable Baseline/Exploder anchor and downing ammunition. | Objective-dependent | No additional blanket ground danger around anchors. |

First encounters retain one clear-to-advance checkpoint and no static hazards:

- Mushroom Shooter, 5: **6B+1M > 5B+2R+1M**. Read committed warning, cover clipping and the player-owned piercing launch beam.
- Alien Spike, 15: **7B+1AS** as a clear checkpoint. Read radial volleys before later phases introduce Spike–Exploder chains across the diagonal.
- Sporella, 43: **7B+1SP** as a clear checkpoint. Read the sweep from west cover before the mixed practice phases.

M = Mushroom Shooter, AS = Alien Spike, SP = Sporella. Existing later introductions
41/52/61/71 and their chapter recurrence remain; Sporella at 43 replaces that one
LinkedPair/Elite mixture without removing either archetype from the chapter.

### Reinforcement cadence and completion

Default to a finite reinforcement schedule followed by one cumulative survivor clear.
After Chapter 1, target 75-85% timed intermediate transitions. Retain full-clear
checkpoints for introductions and selected Elite encounters to contain replenishment.

| Encounter | Starting cadence |
|---|---|
| Early mixed combat | 4-6 enemies every 5-7s |
| Middle mixed combat | 5-7 every 4-6s; alternate directions |
| Late mixed combat | 6-8 every 4-5s; distribute specialists |
| Large arenas | 7 per batch, 8 in the final phase, except up to 6 after the midpoint of level 28. Chapters 1-2 use 5s intervals and no midpoint clear. Chapters 3-8 use 6s intervals except the second half of level 28. Clear after phase 2 in Chapters 3-4 and phase 3 in Chapters 5-8. |
| Defense | Keep level 24 clear-gated; later levels use finite timed reinforcement and final resolution of all attackers |
| Objectives/bosses | Bounded objective-owned supply, smaller initial batches and staggered replacement; victory does not require survivor cleanup |

Keep breach rules, no Elites in defense, armor/Wizard ammunition, and shared boss and
objective eligibility. Intermediate Wizard-zone waits must not accidentally turn a
timed reinforcement into a full clear; final gates retain the applicable rules.
Check Elite supply across overlapping survivors. Budget concurrent bodies including
LinkedPair endpoints and Snake tails. No new adaptive spawn director is required.

Increase distinct hazardous areas rather than expanding every patch. Use flanks,
optional shortcuts and launch opportunities, stagger periodic offsets, and preserve
safe spawning, clear objective shots and connected safe routes at every phase.
Wizard zones, Trails and flames consume the same readability budget. Keep barricade
final-sector geometry/hazards under BARRICADE-009, and do not use bosses or breathers
to apply the ordinary-pressure patch targets indiscriminately.

### Chapter 1 exact authored cadence

The original Chapter 1 revision retained all 19 wave asset GUIDs, spawn regions and
scene geometry. The level 2 and 9 pacing pilot retains those GUIDs and adds a third
wave asset to level 9 on the existing court.
Levels 1/3/5 retain clear checkpoints. Levels 2/8/9 advance on time.
Each final phase waits for **all current and previous** survivors.
The initial delay is 3s. Batches are normally 4 every 6s (level 8 uses the large-arena cadence).
Level 2 uses batches of 4 every 4.5s, with the east bank following the final west batch
immediately. Clear-gated phases retain a 3s next-wave delay. Placement rejection may delay
a batch safely. Objective/boss initial support uses 4/6s and existing per-body 4s
replacement, with unchanged bounded populations and completion ownership.

Level 5's final phase arrives in two groups of four. Scheduled batches in levels
1–80 contain at least two enemies. Levels 27 and 65 keep their final rosters and
use batches of eight and ten respectively. The 9-body barricade pools arrive in
groups of three. Affected 13-body barricade and boss pools arrive in groups of
five, five and three. The finale's independent specialist timers release one
Ranged, one Alien Spike and one Sporella at their authored times.

Level 8 (LOOP-008/011) schedules 28/35/42/56 enemies (161 total, including
112 Baselines, 34 Ranged and 15 Mushroom Shooters). The 88 x 88m court and
four spawn banks retain their layout. The 22 batches arrive five seconds apart
within phases. Each transition takes four seconds from the last successful batch.
Only phase 4 waits for all survivors. With clear spawn space the last batch
arrives around 105 seconds after the level starts.
Level 9 uses a 50 x 50m court and 22/26/32 enemies. The opening draws from two
banks in batches of six. The northeast then brings four Mushroom Shooters in
batches of eight, starting three seconds after the last opening batch. The west
begins immediately after the northeast finishes spawning, in batches of eight
across two pockets beside the rock. Batches within a phase are 4.5s apart.
Surviving enemies from any wave count toward the clear.

### Chapter 2 authored cadence

Levels 11, 14 and 15 keep a full-clear checkpoint after the introduction.
Their first batches arrive after three seconds in groups of four every five
seconds. Level 11 opens with seven Baselines and one Exploder in a 50 x 52m oval.
The 20/24/28 follow-up phases use 5/6/7-body batches every four seconds and split
the arrivals across the open court. Levels 14 and 15 use 6/7/8-body follow-up
batches every four seconds. Level 14 schedules 22/24/30 with alternating side
banks for Dasher practice, and 15 schedules 22/26/32 for Spike–Exploder practice.
The first follow-up starts two seconds after the checkpoint on 11 and 15, and
three seconds after it on 14. Timed handoffs follow the last successful batch by
three seconds on all three levels.
Initial objective and boss support uses the existing 4/5s cadence and 4s
replacement rules, including the paired
Exploders at 12. Level 16 delivers 24/30/36 enemies in 6/7/8-body batches
five seconds apart. The follow-up phases start four seconds after a phase's last batch.
Level 17 keeps its bounded Spike and Exploder support and the cover now pauses for
one second after every three seconds of rotation. Level 19 retains its 8B+2X supply.

Level 18 delivers 161 enemies on a 94 x 94m court in 28/35/42/56 allocations.
It includes 89 Baselines, 22 Exploders, 9 Alien Spikes, 12 Ranged, 18 Dashers
and 11 Mushroom Shooters. It follows level 8's 22-batch schedule with a
three-second start delay, five-second batch intervals and four-second handoffs.
Only the final phase waits for all survivors.

### Chapter 3 authored cadence

Level 21 opens with one Armored enemy and seven Baselines, and level 23 opens
with one Elite and nine Baselines. Clear the introduction, then the first
practice phase starts after three seconds. The next two phases begin four
seconds after the last successful batch. Practice batches are 6/7/8 every four
seconds. Level 21 keeps its armor ammunition safeguard through all four phases.
On 23, only the opening and final phases contain an Elite and its existing
replenishing crowd. Level 24 retains its three clear-gated defense waves, four enemies every four seconds, and
first-breach failure. Levels 25 and 27 use three phases with one patch each.
Both start with batches of six every five seconds, then batches of eight and
nine every four seconds. The two handoffs follow the last successful batch by
four seconds, and final clearance counts all survivors. Other compact levels
use initial batches of four every five seconds. Level 22's two rooms hold
7B+1X and 7B+1R+2X+1D+1A+1M+1AS, respectively. Each begins its own supply on
entry and follows the existing bounded replenishment rules.

Level 28 delivers 200 enemies including three Elites, with 108 Baselines
(54%). Phases 1 and 2 use six-second intervals and a six-second handoff.
Clear all survivors after phase 2, then wait three seconds before phase 3.
Phase 3 sends seven batches of six and one of four at seven-second intervals.
Phase 4 starts twelve seconds after the last successful phase 3 batch and
sends ten batches of six and one of three at 7.5-second intervals. The first
batch includes both Elites.
Phase 4 waits for survivors from the current and earlier
phases. Armor ammunition remains available across the first overlap and through
the final clear. One outer hot pocket and two staggered warning crossings remain
in use. The crossings sit in the southwest and north approaches with at least
6.5m between each footprint and the nearest island. Their offsets reset at each
wave boundary under GROUND-001.

### Chapter 4 authored cadence

Levels 31 and 33 open with seven Baselines and one Wizard or Trail, respectively.
Each introduction must clear before three practice phases. These use batches of
6/8/9 every four seconds, with a four-second handoff after the last batch of
each intermediate phase. The Wizard opening and finale use ammunition and
persistent-zone checks. Trails expire independently while reinforcements are
active and clear with the encounter. Level 35 uses
30/38/46 enemies across three connected bays, with two periodic warning pockets.
Level 37 uses 30/38/48 enemies around two offset wings and a permanent corner patch.
Both use 7/8/8-body batches with five seconds between batches and four seconds
between phases after the last batch. Level 36's 14/18/20 finite groups arrive in
batches of four every four seconds. The second and third groups each start six
seconds after the preceding final batch. A single active breach fails the
attempt and victory resolves all remaining attackers. The central island splits the
approach. An 11 x 6m crossing spans the east shortcut and the second 3 x 6m
strip stays on the east side. Both routes meet before the protected zone. No Elite or Wizard
ammunition enters this defense encounter.

Level 38 has 242 enemies including two Elites and 121 Baselines (50%). Phases 1 and 3 advance
six seconds after their last successful batch. Phase 2 requires a full clear
and a three-second pause before phase 3. Its armor supply covers survivors
from phase 1. Wizards appear in the final phase, with the existing
ammunition and persistent-zone gate. The last clear includes earlier
survivors. Four periodic 3 x 8m strips sit on open floor with a connected
central route and offsets of 0/2/4/6s. Levels 35/36 use offsets of 0/4s.
Periodic patches use the standard 4s inactive, 1.5s warning and 2.5s active timing.

Other encounters start with batches of four every five seconds and retain
their existing objectives and support caps. The chapter keeps the
level 39 breather and the Dino pillar-only victory.

### Chapter 5 authored cadence

Level 41 starts with one LinkedPair and six Baselines beside the west crescent.
Level 43 starts with one Sporella and seven Baselines by the west cover island.
Each opening arrives in batches of four every five seconds. Clearing it opens
mixed groups on alternating banks after a three-second pause. Four seconds
after the last spawn of each middle phase, the next group starts. The final
clear includes every surviving enemy.

Level 45 has 132 allocated enemies in a 62 x 64m court. The opening north
Armor group gives way to Sporella pressure across the side banks, then to Armor
and one Elite. Batches grow from eight to nine to ten every four seconds.
The next phase starts four seconds after the last batch. Every phase retains
the armor ammunition safeguard. The west and southeast warning strips keep
their 0s/4s offsets, with an open route down the center.

Level 47 has finite groups of 16/20/22 in batches of four every four seconds,
with each reinforcement starting six seconds after the preceding phase's last
successful batch. Any breach fails the attempt. Complete the encounter by
clearing all remaining attackers. Two 3 x 6m warning strips on the upper
approach use 0s/4s offsets. A late island splits the advance before a clear
apron leads to the protected zone.

Level 48 has 290 allocated enemies (130 Baselines, 44.8%) across five phases,
including 28 LinkedPair endpoints and two Elites. Phases 1, 2 and 4 advance six seconds after their last
successful batch. Phase 3 clears all survivors and the Elite supply, then
pauses three seconds before phase 4. The final clearance includes earlier
survivors and persistent Wizard zones. The two permanent outer pockets and
three periodic 3 x 8m strips leave routes between the side basins. The periodic
strips use offsets of 0s, 2.67s and 5.33s. All new Chapter 5 strips have at least
four metres of clearance from the nearest authored solid island.

Level 49 uses a 64 x 66m fan court with the angled stone screen. An opening Wizard
and eastern Ranged pressure give way to a west and southeast advance. The last phase
brings Mushroom Shooters across the northwest-to-southeast diagonal. LOOP-008/011
schedule 36, 48 and 60 enemies in batches of 8, 10 and 10 every four seconds.
The next phase starts three seconds after the last opening batch and two seconds
after the last middle batch. The final clear includes survivors and Wizard zones
from earlier phases. Levels 42, 44, 46 and 50 retain their bounded objective
support. The existing level 42 asset uses three hits per gate, while the
BARRICADE-009 design default specifies four.

### Chapter 6 authored cadence

Level 52 starts with one Dragon and seven Baselines by the west island in a
64 x 66m court. The opening must clear before the 32/44/60 practice phases.
The practice groups use opposite sides of the two islands and hand off four
seconds after the last batch. Levels 53 and 54 each
substitute one specialist for one Baseline, retaining 16 support enemies,
batches of four every 1.5s and bounded objective replacements. Level 54's
three 3 x 4m strips sit on the approach to turns 2, 3 and 6, lined up with
the next leg. Their near edges are four metres from the rail centreline.
Their 0/2/4s offsets vary which shot setup is under pressure, with room
beside each strip and clearance for the carrier and socket.
Levels 51, 56 and 60 retain their objective and boss support. Level 56's saved
gate asset requires three hits per gate. BARRICADE-009 specifies four as the
design default.

Level 55 sends 152 allocated enemies across a 66 x 68m court. Dragon and
Sporella pressure starts in the north. Spikes and Exploders then approach from
opposite sides, followed by mixed casters on the northwest and southeast
diagonal. Batches of eight, ten and eleven arrive every four seconds, with a
four-second handoff after the last batch. Armor ammunition, Wizard ammunition
and persistent Wizard-zone clearance apply to the final phase. The three
3 x 6m warning strips leave routes through and around the rock triangle.

Level 57 releases finite groups of 16/20/22 in batches of four every four
seconds. A single breach fails the attempt, and victory requires clearing every
remaining attacker. No Elite or replenishing support enters the defense.
Three 3 x 6m strips leave an open route to the protected zone. Levels 55 and
57 stagger their strips at 0/2.67/5.33s.

Moving Batteries (58) has 298 allocated enemies across five phases, including
131 Baselines (44.0%), 28 LinkedPair endpoints and two Elites. Clear the crowd and Elite supply after phase 3, then wait
three seconds before phase 4. The final phase clears all survivors and persistent
Wizard zones. Five staggered 3 x 8m strips use offsets of 0/1.6/3.2/4.8/6.4s and
leave connected cross-court routes. The new Chapter 6 strips have at least four
metres of clearance from solid islands and stay clear of the rail and its corners.

Level 59 keeps the pre-boss breather hazard-free. Its 68 x 68m court and
40/52/68 allocations use open launch lanes against Baselines, Exploders,
Ranged enemies and Dashers. Batches of eight, ten and eleven arrive every
five seconds, with a five-second handoff after the last batch. Timed phases
at 57 and 58 retain their six-second handoffs and zero next-phase delay.

### Chapter 7 authored cadence

Level 61 opens with one six-segment Snake and seven Baselines in a 68 x 70m
court. Clearing the first wave opens 36/50/66 practice groups from the sides.
Each Snake head counts once toward the 160-enemy budget.
Level 63 uses 32/38/44/54 groups in a 70 x 70m court. Offset islands leave
three lanes for redirecting Trails toward Mushroom Shooters. Both levels
start timed reinforcements four seconds after a practice phase's last batch.
Level 65 uses a 70 x 72m court and 32/40/48/56 groups. Snake and Sporella open
in the north, Spikes and Exploders pull the fight west, and Armor and Trails
arrive in the east before the final split adds Wizards. Level 67 uses a
72 x 72m court and 36/42/48/58 groups. The outer loop around its staggered
islands lets the player circle between Dragon flame and Armor lanes. Both
levels use batches of eight, nine, ten and eleven every four seconds, with a
four-second timed handoff after the last batch. They keep three 3 x 6m strips
at 0/2.67/5.33s offsets and room to bypass each strip.

Shifting Front (68) allocates 295 enemies for clearance across six sectors,
including two Elites and 28 LinkedPair endpoints. Three Snakes contribute
18 attached tail segments, for 313 physical bodies across the encounter.
There are 118 Baselines, or 40.0% of clearance enemies and 37.7% of physical
bodies. Phases 1, 2, 4 and 5
advance six seconds after their last successful batch. The midpoint waits
for the Elite group and earlier survivors to be cleared, followed by a
three-second pause. The final clear includes all survivors and persistent
Wizard zones. Armor ammunition applies at the Elite checkpoint and at the
finish. Six 3 x 6m warning strips stagger at one-sixth intervals of the
eight-second cycle. They sit in the approaches between banks and the central
cross, at least four metres from rock footprints. Open lanes around the
strips leave space to circle the Snake heads and reach the tails.

Levels 62, 64, 66, 69 and 70 retain their objective layouts and bounded
support. Level 62's shared gate asset requires three hits per gate.
BARRICADE-009 specifies four as the design default. Level 69 keeps the
hazard-free pre-boss track route.

### Chapter 8 authored cadence

Level 71 opens with one Ninja and seven Baselines in a 72 x 74m court.
Clearing it opens 48/60/68 practice groups from the sides. Level 72 replaces
one Baseline with one Mushroom Shooter in its 16-enemy bounded support,
maintaining batches of four every 1.5s. Level 73 uses a 74 x 76m court and
40/44/52/60 groups, moving from east Ninja and Sporella pressure to west Armor
and Spikes, then north and diagonal groups. Its two slanted islands open
different recovery shots, and Armor phases retain their ammunition safeguard.
Timed handoffs at 71 and 73 start four seconds after a phase's last batch.

Level 74 keeps the seven gates and existing room activation delays. Room 3
weights the east bank twice as heavily as the west by area. Room 5 supplies
10 Baselines, one Ranged, two Exploders and one Dasher (BARRICADE-009).

Levels 75 and 77 use different finite groups of 18/20/24 and 20/22/24,
respectively, in batches of four every four seconds. Level 75 moves from
Ranged and Exploders to Armor and Dashers, then a Trail group. Level 77
opens with Armor and Exploders and closes with Ranged, Dashers and Wizards.
At 77 the first two groups sample the west and east halves respectively at
twice the opposite half's weight. The entire 28 x 8m strip stays available
for placement. The final group uses uniform sampling (PROTECT-001).
One breach fails the attempt and the final clear resolves every attacker.
The existing armor fallback stays eligible in subsequent phases while
protected armor survives. These defenses exclude Elites, Wizard ammunition
and persistent-zone completion waits.

Claim the Ground (78) allocates 303 enemies over six phases, including 115
Baselines (38.0%), two Elites and 32 LinkedPair endpoints. Three Snakes add
18 tail segments, for 321 physical bodies across the encounter. All 15 enemy
archetypes appear across the six phases. The shared cap remains two concurrent
Ninja ambushes. The midpoint after
phase 3 clears all survivors and Elite support, then pauses three seconds.
The split north restart combines Ninja ambushes with Mushroom beams. The
side banks then bring Snakes and Trails, moving the twelve tail segments
from phase 4 to phase 5 without changing clearance counts (LOOP-011).
The final phase clears all survivors and persistent Wizard zones. Armor
ammunition applies at the midpoint and final gates.

Timed transitions at 75, 77 and 78 start six seconds after the last
successful batch of the previous phase. Level 79 uses a 76 x 80m court
with broad flanks and 44/48/54/62 allocations of Baselines, Exploders,
Ranged enemies and Dashers. Its batches and handoffs use five-second intervals.
Level 76 retains its familiar
shell objective. Levels 74 and 80 retain their layouts, hazards and objectives.
Level 74's saved gate setting is three hits, with four as the BARRICADE-009
design default.

Level 73 has four 3 x 4m strips. Levels 75 and 77 each have four 3 x 6m strips
placed off the direct route to the zone. All three levels stagger their strips
at 0/2/4/6s. Level 78 has seven 3 x 6m strips staggered evenly across eight
seconds, with one in the central crossing and six in the approaches across
all four sectors, including the outer northeast and southwest. Its central
bypass connects the combat areas and gives room to circle Snake tails. New
and repositioned strips preserve at least four metres from the rock
footprints and stay clear of spawn banks.

### Chapter 9 authored supply

Bring Down the Sky (81) guarantees all 15 non-boss enemy types in health stage 1.
Earlier slots remain active in each later stage. Including the LinkedPair and
six Snake tail segments, the stage caps are 40/50/66 physical bodies. Each
anchor bank supplies 4/1, 6/1 and 8/2 Baselines/Exploders per successive stage.
See [Final Encounter](FinalEncounter.md#crowd-and-ammunition) for the recipes
and starting delays. Victory ends supply and clears the shooter effects.

### Implementation and remaining work

Chapter 1 uses existing batching, timed activation, interleaved exact profile allocation,
cumulative defeat accounting and Mushroom beam lifecycle. The chapter recipe and
in-place revision command update saved waves and hints together. No enemy stats,
legacy assets, later chapter assets, catalog IDs, scenery or lighting are changed.
Chapter 2 uses the same timed and cumulative wave modes at 18. Alien Spike shots
remain active across timed transitions during the same run. Clear checkpoints,
completion, retry and unload expire them.
Chapter 3 uses the same clocks for 25/27/28, including a cumulative checkpoint
at 28 between the Elite encounter and the next timed group. Level 22's two
shooters follow the barricade room bounds for pursuit and attack starts.
Verification is recorded for [Chapter 1](../Verification/Chapter1.md),
[Chapter 2](../Verification/Chapter2.md), [Chapter 3](../Verification/Chapter3.md),
[Chapter 4](../Verification/Chapter4.md), [Chapter 5](../Verification/Chapter5.md)
[Chapter 6](../Verification/Chapter6.md), [Chapter 7](../Verification/Chapter7.md)
and [Chapter 8](../Verification/Chapter8.md). Level 81 verification is recorded
in [Final Encounter](../Verification/FinalEncounter.md).

Actual duration, overlap balance and OQ-001 target-hardware acceptance remain
unverified design tuning. The relevant chapter verification notes record the
controlled Editor checks.

## Reading the table

- B = Baseline, R = Ranged, X = Exploder, D = Dasher, E = Elite, A = Armored, W = Wizard, T = Trail, M = Mushroom Shooter. Numbers are exact proposed spawn counts, not weights. Elite counts are additional to normal-enemy totals.
- LP = LinkedPair (counted in pairs, two independently defeated endpoints per pair), F = Dragon (flame; D remains Dasher), S = Snake (counted in heads, not tail segments), N = Ninja. Each S starts with the shared settings asset's current six-segment tail: seven physical bodies initially, but only the head counts toward wave clearance. LP endpoints are additional to the ordinary normal-enemy count through `linkedPairCount`; F/S/N use ordinary exact profile counts. The tether record is not another enemy. See the 2026-10-14 revision below for population accounting.
- `>` separates clear-gated phases and `~>` marks timed phases that can overlap survivors. Chapters 1–8 follow their authored cadence above. Directions refer to safely inset spawn rectangles. Final wave-clear completion includes all earlier survivors.
- `Hold` means one bounded replenishing support population until the objective completes, with a proposed 4-second replacement delay. Counts describe the initial/target population, not an unlimited simultaneous crowd. Existing specialized replenishment rules take precedence; in particular Shell replaces its two Exploders only after both are gone, and stops replacing them once the shell breaks.
- `Batch n/s` means batches of n enemies every s seconds within each finite phase. Unrevised defense assets retain their 5-second cleared-wave pause; LOOP-011 changes later campaign defense when implemented.
- Dimensions are approximate playable width x length in metres, with the long wave arenas at 88 x 88m in Chapter 1, 94 x 94m in Chapter 2 and 100 x 100m in Chapters 3-8. North is the objective/far edge; the player generally enters from the south. All non-boss arenas receive distinct authored floor/boundary/obstacle arrangements using the existing nature kit. Defense arenas retain the established 32 x 96m size and 8 x 4m end zone, with distinct approach geometry.
- `G1` = one always-active circular patch, radius 2.5m. `G2` = two always-active 3 x 6m rectangles. `P1` = one periodic 3 x 8m strip. `P2` = two such strips with staggered offsets; `P3` = three. Periodic starting tune: inactive 4s, warning 1.5s, active 2.5s, with evenly staggered offsets. Damage/intervals retain the existing hazard defaults. Every layout retains safe routes and safe spawning throughout the cycle; strips never seal all routes.
- Hazard column lists added static patches. Enemy-created Wizard zones/Trail sections, Dragon flames, LinkedPair tethers and boss attacks remain present whenever those enemies/bosses appear, even when static hazards are `None`.
- Durations are playtest targets, never time limits or minimum enforced times. Counts, dimensions and timings are reviewable starting values, not measured results.

## Campaign shape

Accepted gate-width amendment (2026-10-10, BARRICADE-006, revised by the user): keep Chapter 1's introductory barricades wide; every break-and-exit barricade from level 13 onward is 2m wide, with solid terrain sealing both sides to the perimeter so the exit is accessible only through the gate. The later BARRICADE-007 amendment below extends the affected arenas into room chains.

There are exactly 80 proposed levels: eight bosses, 39 wave-clear levels and 33 specific-objective levels. Chapters 1-4 introduce the original eight archetypes, every objective, static hazard activation mode and boss. Chapters 5-8 each introduce one newly implemented enemy while remixing familiar rules and retaining earlier introductions. Each chapter has one large arena with a substantially larger enemy crowd and wave clearing as its only objective, at levels 8, 18, 28, 38, 48, 58, 68 and 78. The first two use shorter encounters. Later targets are 3.5-4.5 minutes in Chapters 3-4 and 4-5 minutes in Chapters 5-8. This replaces the earlier proposal for only three long non-boss encounters. Other non-boss levels mostly target 1-2 minutes, with shorter introductions and a breather immediately before each boss. Boss introductions target 2-3 minutes; rematches 3-5 minutes.

Accepted amendment (2026-10-10): every chapter contains one large wave-clear level. The December 1 tuning trial shortens the first two, with the original 100 x 100m footprint and duration targets applying from Chapter 3. Exact placement, compositions, wave counts and target ranges below are proposed tuning. These arenas are explicit exceptions to the compact-level default in LOOP-002. Their duration must come from sustained crowd combat, not forced survival timers, long spawn delays or walking across empty space. Spawn concentrated groups from safely inset banks around broad connected combat areas; preserve room for chains and repositioning. Finite waves clear before the next begins. Large waves spawn together unless the table says otherwise, so these are larger simultaneous crowds as well as larger total encounters. Ordinary enemy stats remain unchanged. Profile the highest concurrent population and navigation over the full footprint; OQ-001 hardware/FPS targets remain unresolved.

Protected-zone levels exclude Elites (PROTECT-001, user clarification 2026-10-10). The former Elite entries in levels 47, 57, 75 and 77 are removed without replacement; other wave counts remain unchanged.

The boss order moves from baiting Dino into falling pillars, to reading Rolling Blob's protected movement cycles, to returning Chicken's projectiles, to choosing exposed body-shot angles against the Gatekeeper. Each introduction and rematch preserves its corresponding legacy arena geometry: Gatekeeper from Gauntlet_11, Chicken from _20, Rolling Blob from _21, Dino from _22. Rematches use their existing settings, support and hazard placement. Both encounters use their destination chapter's surfaces, scenery and lighting.

Introduction order: fundamentals (1-2), Ranged (3), barricade (4), Mushroom Shooter (5), track (6), rotating cover (7), Dino/pillars (10); Exploder (11), shell (12), Dasher (14), Alien Spike (15), Rolling Blob (20); Armored (21), Elite (23), defense (24), always-active ground (25), periodic ground (27), Chicken (30); Wizard (31), Trail (33), the Gatekeeper (40); LinkedPair (41), Sporella (43), Dragon (52, after the familiar shell breather at 51), Snake (61), Ninja (71). New shooter introductions follow the exact recipes above; the original four later introductions retain Baseline-only support. Wave-clear peaks alternate with smaller precision objectives and recovery encounters.

## Four-enemy campaign revision (2026-10-14)

The user specified the introduction chapters and continued appearances in later chapters, reviewed this update before project changes and then authorized implementation. The following exact placements and counts are now authored starting tuning. This revision changes 15 existing wave-clear encounters and 48 wave assets; it adds no levels or objectives. Chapter builders, saved waves and opening hints are updated together. See [verification](../Verification/CampaignEnemyRevision.md) for actual checks and remaining playtests.

| Enemy / requirements | First campaign encounter | Chapter 5 appearances | Chapter 6 appearances | Chapter 7 appearances | Chapter 8 appearances |
|---|---|---|---|---|---|
| LinkedPair / LINK-001..007 | 41: 6B+1LP > 12B+2LP | 41, 45, 48 | 55, 58 | 63, 65, 68 | 73, 78 |
| Dragon / DRAGON-001..007 | 52: 6B+1F > 12B+2F | Not introduced | 52, 55, 58 | 63, 65, 67, 68 | 73, 78 |
| Snake / SNAKE-001..007 | 61: 6B+1S > 10B+1S | Not introduced | Not introduced | 61, 65, 67, 68 | 73, 78 |
| Ninja / NINJA-001..006 | 71: 6B+1N > 12B+2N | Not introduced | Not introduced | Not introduced | 71, 73, 78 |

Each first encounter isolates the new behavior. Level 41 teaches independent endpoint launches, tether danger and solid-cover protection. Level 52 retains two solid islands with broad flanking routes so the moving flame warning and cover blocking can be read before Dragon joins Wizard/LinkedPair mixtures at 55. Level 61 provides room to circle the protected head and approach the currently vulnerable tail tip; only one Snake appears at once in either introductory wave. Level 71 teaches preparation, safe rear arrival, committed dash and interruptible recovery with one Ninja, then two. Later level 78 can contain three Ninjas, while NINJA-004's shared maximum of two concurrent ambushes remains unchanged.

The large encounters at 48/58/68/78 consolidate respectively one/two/three/four new enemy types. Their waves vary the combinations rather than requiring every learned enemy in every wave. Other follow-ups build from familiar threats: paired endpoint bodies help create launch chains, Dragons reward cover and redirection, Snakes demand repeated exposed-tip shots, and Ninjas add interruption and repositioning decisions. Tethers and flames retain their existing restrictions against intact armor, protected Snake parts, bosses and puzzle targets; they do not acquire new damage privileges for campaign combinations.

Outside the four introduction levels, replace Baselines at two per LP, one per F/N and seven per S (one head plus the current six orbs). This keeps each revised wave's initial physical-body population equal to its previous population, including fixed Elites and attached Snake orbs. Pair records are excluded. The four large arenas retain initial peak populations of 128, 138, 138 and 148 physical bodies respectively, before defeats or ammunition supplies. Clearance totals can be lower because attached orbs do not count as independent enemies. If the shared Snake segment count changes, recheck these budgets rather than silently assuming seven bodies per head. These are population comparisons, not evidence of equal performance or duration: shared pair constraints, tail physics, flame queries and teleports have different costs.

Keep the existing level names, objective allocation, static hazard schedules, boss support, defense waves, room chains, track routes and pre-boss breathers. The only layout clarifications are paired spawn clearance at 41, solid Dragon cover/flanking at 52, Snake rear-tail space at 61 and connected Ninja arrival space at 71. Existing floors and obstacles should satisfy those requirements where possible; verify actual navigation and physical clearance before changing geometry. For this revision the four new types appear only in finite wave-clear encounters. Their player-focused behaviors can be taught and mixed there without changing objective replenishment or defense targeting. This is an encounter-placement choice, not a permanent prohibition on future objective combinations.

Proposed brief opening hints, using the existing hint system without stopping play or adding HUD:

- 41: "Linked enemies launch independently. Keep clear of the tether, even while they recover."
- 52: "Use rocks to block the flame. Launch a Dragon to sweep its fire through the crowd."
- 61: "Launch the highlighted tail tip. Strip each segment, then attack the exposed head."
- 71: "Watch the Ninja prepare and appear behind you. Move aside or interrupt, then strike during recovery."

The revision updates the chapter builders and their generated campaign-owned waves together, with exact profile guarantees and the separate LinkedPair count. Shared enemy settings and the 80 stable campaign identifiers, saves, unlock order and build registration are preserved (LOOP-002..009). Legacy Gauntlet_24..27 remain unchanged and available only through Level Play; their original legacy-only implementation instructions do not prohibit this separately requested campaign placement. GDD.md records that additional campaign scope under LOOP-009, retaining SNAKE-007, NINJA-006, DRAGON-007 and LINK-007's legacy encounter recipes and all gameplay rules.

Verification for implementation: check no early appearances and every recurrence listed above; exact pair endpoint/head clearance; atomic safe pair placement and Snake tail construction; correct prefab/settings baking; shared launch, collision propagation, cover blocking, tail-tip protection, Ninja interruption/concurrency and recovery; retry/unload with no orphan tethers, tails, flames or ambush reservations; and unchanged objective/legacy/save behavior. Preserve armor ammunition and Wizard-zone gates where already required. Dragon flame, detached Snake orbs and pair records add no new completion wait. Profile the four revised large arenas including tails and paired physics, and playtest all four introductions and mixed follow-ups. The existing duration targets remain provisional, especially where Snake clearance counts fall; tune campaign composition after playtesting rather than changing shared enemy stats or adding forced delays. OQ-001 hardware/FPS targets remain open.

## Chapter 1: First Impact

| Level | Name / one main objective | Layout and spawn directions | Composition and waves | Static hazards | Teaching purpose / pacing | Target |
|---|---|---|---|---|---|---|
| 01 | First Line / clear waves | 24 x 30 open rounded court; far-centre then two far banks | 3B > 6B > 8B | None | Low-pressure aiming and body chains; fundamentals available immediately | 45-75s |
| 02 | Choose the Angle / clear waves | 28 x 32 shallow trapezoid; one offset rock island; west and east banks | 8B ~> 12B; batch 4/4.5s, east follows final west batch immediately | None | Launch a surviving western enemy into the eastern reinforcements | 60-90s |
| 03 | Across the Court / clear waves | 30 x 36 elongated hexagon; two small side rocks; north then east bank | 6B+1R > 10B+2R | None | Introduce ranged pressure with nearby launch ammunition | 75-105s |
| 04 | Break Through / break barricade and reach exit | 24 x 38 funnel with broad rear court; north exit; lateral support rectangles | Hold 8B; 3 barricade hits | None | Low-pressure deliberate shots at a solid target; cross the exposed exit | 60-90s |
| 05 | Crossfire / clear waves | 34 x 32 offset diamond; two separated cover islands; west then east bank | 6B+1M > 5B+2R+1M (batch 4/6s) | None | Mushroom Shooter introduction rewards dodging the locked beam and aiming a piercing counterattack | 75-105s |
| 06 | Push the Block / knock into place | 32 x 38 open village court with the original straight 10m rail | Hold 8B; five net forward hits | None | Move the block to the socket by launching bodies along the rail | 75-105s |
| 07 | Through the Opening / destroy rotating-cover target | 34 x 34 octagon; open ring around enclosure; south/west support | Hold 8B; 3 hits; 100-degree opening, continuous 20 degrees/s | None | Introduce opening timing and dangerous returned bodies | 75-105s |
| 08 | Changing Sides / clear waves | 88 x 88 broad court; two offset rock islands, connected open combat areas; north, west, east, north-east banks | 19B+6R+3M ~> 25B+7R+3M ~> 29B+9R+4M ~> 39B+12R+5M; batches of 7/7/7/8 every 5s, 4s handoffs | None | Sustained mixed reinforcement rewards launching Shooters through crowds and changing firing angles | Playtest the shorter reinforcement schedule |
| 09 | One Good Shot / clear waves | 50 x 50 fan-shaped court with a west rock and room to circle it | 16B+6R ~> 17B+5R+4M ~> 21B+7R+4M; batches 6/8/8 every 4.5s | None | Turn the northeast Mushroom Shooters' beams onto the groups arriving from west | Playtest |
| 10 | Falling Giants / defeat Dino with pillars | Preserve Gauntlet_22 arena and all three pillar positions | Hold 8B general support plus 2B per unconsumed pillar | None | Bait pursuit and topple pillars with player-owned bodies; 3 successful hits | 2-3min |

Chapter 1 opening hints, shown briefly without stopping play:

1. "Line up an enemy with the crowd, then punch. The short line shows the launch direction."
2. "Move around the rocks to find a clear angle. Reinforcements arrive from the other side; dash to reposition."
3. "Use nearby enemies to reach the shooters. Keep moving between shots."
4. "Launch bodies into the barricade, then reach the exit."
5. "Step out of the Mushroom Shooter's warning line. Launch it through the crowd to turn its beam against them."
6. "Find an angle around the divider and break through."
7. "Send bodies through the rotating opening. Watch for returned shots."
8. "Mixed reinforcements keep arriving from changing sides. Launch Mushroom Shooters through the crowd, then clear the survivors."
9. "One last small group is coming. Line up the Mushroom Shooter with the crowd."
10. "Launch enemies into the pillars. Lure Dino into their fall."

Level 7 cover keeps reflection multiplier 1.0, no hit response, and existing enclosure solidity/target eligibility. Barricades retain three hits and existing launch-source eligibility. Later boss/settings proposals below are starting tunes, not changes to legacy assets.

## Chapter 2: Moving Ammunition

| Level | Name / one main objective | Layout and spawn directions | Composition and waves | Static hazards | Teaching purpose / pacing | Target |
|---|---|---|---|---|---|---|
| 11 | First Fuse / clear waves | 50 x 52 oval with open cross-court lanes | 7B+1X > 13B+7X ~> 15B+5X+4R ~> 16B+8X+4R; batches 4/5s then 5/6/7 every 4s | None | Teach a single Exploder, then aim it into groups as the arrival banks shift | Playtest |
| 12 | Crack the Shell / destroy shell and core target | 32 x 32 clipped square, open central target; west/east support | Hold 8B plus specialized pair of 2X; 3 shell explosions; ordinary core health | None | Explosion-only shell, then a fresh attack on the exposed core | 75-120s |
| 13 | Blast the Gate / break barricade and reach exit | 30 x 42 split approach merging before north exit; side support | Hold 10B+2X; 3 hits | None | Reuse explosions against a familiar objective | 75-105s |
| 14 | Committed Charge / clear waves | 52 x 52 clipped runway with a clear central run and alternating side banks | 7B+1D > 17B+5D ~> 17B+3X+4D ~> 20B+4R+6D; batches 4/5s then 6/7/8 every 4s | None | Read one Dasher's committed line, then launch Dashers into groups arriving from the sides | Playtest |
| 15 | Crossed Threats / clear waves | 52 x 54 kite with two central rocks and an open diagonal north of them | 7B+1AS > 13B+7X+2AS ~> 14B+6X+3D+3AS ~> 19B+9X+4AS; batches 4/5s then 6/7/8 every 4s | None | Clear the first Spike and Baselines, then line up Spike–Exploder chains as the arrival banks shift | Playtest |
| 16 | Fuse Lines / clear waves | 53 x 54 clipped foundry court, two offset islands with an open central diagonal | 15B+6X+3AS ~> 17B+4R+5X+4AS ~> 19B+8X+4D+5AS; batches 6/7/8 every 5s | None | Start with Spike and Exploder chains, then line up shots against reinforcements on the flanks | Playtest |
| 17 | Moving Window / destroy rotating-cover target | 36 x 32 broad ring with two outside rock shelves; north/south support | Hold 9B+2X+1AS; three hits; 90-degree opening at 25 degrees/s with 3s rotation and 1s pause | None | Land deliberate Exploder and Spike shots as the cover pauses | Playtest |
| 18 | Crowd Reaction / clear waves | 94 x 94 court with three widely separated rock clusters and long diagonal lanes; north, west, east, split north banks | 16B+9X+3AS ~> 19B+4R+8D+4M ~> 23B+13X+6AS ~> 31B+8R+10D+7M; batches of 7/7/7/8 every 5s, 4s handoffs | None | Alternate explosive reaction groups with Mushroom Shooter lanes and Dasher pressure | Playtest shortened cadence |
| 19 | Push from Behind / knock into place | 34 x 40 left-turn court; two 10m legs; clear corners and endpoints; outer side support | Hold 8B+2X; 10 net forward hits | None | Pre-boss breather: place explosions on the useful side of the block | 60-90s |
| 20 | Rolling Blob / defeat boss | Preserve Gauntlet_21 arena and open rolling lanes | Hold 6B; existing protected roll/vulnerable pause cycle | None | Read committed rolls, reclaim launched bodies and use pauses | 2-3min |

## Chapter 3: Pressure and Space

| Level | Name / one main objective | Layout and spawn directions | Composition and waves | Static hazards | Teaching purpose / pacing | Target |
|---|---|---|---|---|---|---|
| 21 | Peel the Armor / clear waves | 54 x 54 broad shooting court, one rear rock shelf; side banks after the opening | 7B+1A > 17B+5A ~> 18B+6A+4X ~> 20B+8A+6R; batches 4/5s then 6/7/8 every 4s, armor ammunition safeguard | None | Set up body hits on one shielded enemy, then change launch angles as armor arrives from the sides | Playtest |
| 22 | Heavy Traffic / break barricade and reach exit | 2 distinct ascending sectors, 30 x 80m total; final original paired islands; sealed 2m gates | Hold 7B+1X then 7B+1R+2X+1D+1A+1M+1AS on room entry; 2 gates x 3 hits | None | Open first approach builds into a mixed final crowd with both familiar shooters | Fresh pacing playtest |
| 23 | Borrowed Fist / clear waves | 54 x 56 wide court with an unobstructed diagonal; alternating side banks after the opening | 9B+1E > 19B+5R ~> 19B+5X+4D ~> 24B+5R+4X+1E; batches 5/5s then 6/7/8 every 4s | None | Read one Elite's body shot, then use the open diagonal as pressure shifts sides and a final Elite arrives | Playtest |
| 24 | Hold the Line / protect point through finite waves | 32 x 96 lane, broad open middle, zone at south end; north spawns | 12B > 16B > 20B; batch 4/4s; first breach fails | None | Defense introduction; hit approaching bodies away from the zone | 90-120s |
| 25 | Hot Ground / clear waves | 56 x 56 clipped court, off-centre hot island; north/east opening banks, then opposing banks | 19B+5R ~> 20B+7R+5D ~> 25B+9R+6D+4M; batches 6/5s then 8/9 every 4s | 12m diameter permanent hot island | Change shooting angles between timed groups, with cool routes around the hot island | Playtest |
| 26 | Safe Side / knock into place | 34 x 42 stair court; three 10m legs; quarry island inside the first bend; west and northeast banks | Hold 10B+2X; 15 net forward hits | G1 lower outer pocket | Move around the island to line up the eastbound shot after the first bend | 90-120s |
| 27 | Wait for the Warning / clear waves | 56 x 60 two-lane court around a long island; west opening, northeast reinforcements, then opposing banks | 18B+6D ~> 18B+9R+7D ~> 25B+10R+7D+4M (batches 6/5s then 8/4s) | 27 x 6m periodic crossing from the island to the east wall | Time the direct east crossing to reach the shooters or take the cool west route around the island | Playtest |
| 28 | Crowd Channels / clear waves | 100 x 100 court, two staggered long islands with broad end gaps; north, west, east, split side banks | 23B+9R+5A+5M ~> 26B+13R+4A+5M+1E > 25B+9X+8D+4AS ~> 34B+9R+7D+4A+7M+2E; batches of up to 7/7/6/6 every 6/6/7/7.5s, 12s handoff to phase 4 | G1 outer pocket and P2 southwest and north crossings at 0s/4s offsets | Break armor with bodies, stop the first Elite's replacements, then use Spike bursts on explosive groups | 3.5-4.5min |
| 29 | Window of Safety / destroy rotating-cover target | 38 x 36 ring court; south and east outcrops frame two firing lanes; southwest and northeast support | Hold 10B; 3 hits; 100-degree opening, continuous 20 degrees/s | None | Switch between the southwest and northeast lanes as the opening turns | 60-90s |
| 30 | Chicken Run / defeat boss | Preserve Gauntlet_20 open arena and solid perimeter | Hold 6B; existing single/paired shot stages | None | Return punchable shots while respecting dangerous rebounds | 2-3min |

## Chapter 4: Living Hazards

| Level | Name / one main objective | Layout and spawn directions | Composition and waves | Static hazards | Teaching purpose / pacing | Target |
|---|---|---|---|---|---|---|
| 31 | Purple Warning / clear waves | 58 x 60 open clipped court; central opening and shifting side banks | 7B+1W > 15B+5R+4X ~> 19B+6X+5D+4M ~> 21B+8R+5X+4D+4W; batches 4/5s then 6/8/9 every 4s, Wizard safeguards | None | Read one Wizard in an open bay, then switch angles when casters return in the final crossfire | Playtest |
| 32 | Quiet Delivery / knock into place | 42 x 42 left-turn stair court; four 10m legs; clear corners and endpoints; outer side support | Hold 10B; 20 net forward hits | None | Familiar precision breather before next introduction | 60-90s |
| 33 | Leave a Trail / clear waves | 60 x 60 open clipped diamond; central opening and opposite side banks | 7B+1T > 16B+5R+5T ~> 18B+4X+6D+6T ~> 22B+7R+4D+8T+3M; batches 4/5s then 6/8/9 every 4s | None | Read one Trail's path, then launch Trails across groups arriving from the sides | Playtest |
| 34 | Break the Detour / break barricade and reach exit | 3 distinct ascending sectors, 32 x 132m total; final original detour; sealed 2m gates | Hold 8 > 11 > 14; final 9B+1R+2X+1D+1A; saved gate setting is 3 hits | Final original P1 only | Build pressure before the final warning shortcut | Fresh pacing playtest |
| 35 | Moving Perimeter / clear waves | 60 x 60 clipped observatory court with two offset long islands and three connected bays | 17B+8R+5T ~> 20B+7R+6M+5D ~> 24B+8D+8T+6M; batches 7/8/8 every 5s | Two periodic pockets with cool routes around them | Change bays as Trails, Shooters and Dashers occupy different approaches | Playtest |
| 36 | Distant Defense / protect point through finite waves | 32 x 96 court with a central island dividing the north approach and a merge ahead of the defended zone | 10B+3R+1X ~> 11B+4D+3X ~> 12B+4R+3D+1W, batch 4/4s | 11 x 6m east shortcut crossing and 3 x 6m east strip; west detour stays clear | Intercept a lane early or catch both approaches at the merge | 90-120s |
| 37 | Between the Wings / clear waves | 60 x 62 side-notched court with offset stone wings, a clear center and wide outer lanes | 18B+8X+4R ~> 22B+8D+8R ~> 26B+10D+8R+4W; batches 7/8/8 every 5s | Permanent outer corner patch | Shift angles as Dashers press from one side and Wizard zones arrive from the other | Playtest |
| 38 | The Crowd Moves / clear waves | 100 x 100 court with four shallow perimeter bays and open diagonal lanes; west, east, north, split side banks | 21B+11R+5A+5M ~> 24B+11D+5A+7M+2E > 32B+16X+10D+5AS ~> 44B+16R+10X+10D+3W+5T; batches of 7 every 6s, 8 in the final phase | Four staggered 3 x 8m periodic strips | Break armor, shut down Elite supply, then redirect Spike bursts and living hazards | 3.5-4.5min |
| 39 | Last Alignment / knock into place | 42 x 52 court with five 10m legs running north, east, north, west, then north; east approach rock; outer side support | Hold 8B+1X+1R; 25 net forward hits | 6 x 7m periodic east crossing | Break the Ranged enemy's sightline at the rock, then time the direct approach for a westbound body or Exploder shot. A path around the crossing stays cool. | 60-90s |
| 40 | The Gatekeeper / defeat boss | Preserve Gauntlet_11 round court and boss route; safe interior crowd rectangle | Hold 10B; three existing boss stages | None | Body shots into exposed head, dodge committed hands; campaign warning tune in the encounter notes | 2-3min |

Gatekeeper's campaign-owned introduction in Chapter 4 retains 300 health, existing three stages and damage/ownership rules. Change slam/lunge/sweep anticipation from current 0.1s to 0.8/0.8/1.0s; retain current recovery 2.8/2.8/3.0s initially. Use 1.5s exposed opening and 4s crowd replacement delay. Confirm the encounter duration through playtesting.

## Chapter 5: Better Angles

| Level | Name / one main objective | Layout and spawn directions | Composition and waves | Static hazards | Teaching purpose / pacing | Target |
|---|---|---|---|---|---|---|
| 41 | Back to Bodies / clear waves | 60 x 62 pentagon with a west rock crescent and broad flanks | 6B+1LP > 14B+2R+4X+2LP ~> 18B+5R+2D+5X+3LP ~> 24B+8R+5D+3X+4LP; batches 4/5s, then 6/8/9 every 4s; 116 bodies | None | Meet one pair beside cover, then launch endpoints through crowds entering from different angles. | 100-140s |
| 42 | Outer Route / break barricade and reach exit | 4 distinct ascending sectors, 34 x 176m total; final original central island; sealed 2m gates | Hold 8 > 10 > 13 > 16; final 11B+1R+2X+1D+1A; 4 gates x 4 hits | One reduced periodic fore-sector patch; final original G2 | Grow into the final pressured outer route | Fresh pacing playtest |
| 43 | Turn the Shot / clear waves | 62 x 62 court with three cover islands and alternating west/east banks | 7B+1SP > 13B+9R+4SP ~> 19B+6D+7X+6SP ~> 23B+8R+6D+5M+6SP; batches 4/5s, then 6/8/9 every 4s; 120 enemies | None | Read one Sporella's sweep from cover, then turn shots through the crowd from another angle. | 100-140s |
| 44 | Blast Shelter / destroy shell and core target | 36 x 34 side-notched tomb court with a shallow alcove behind an angled stone wing | Hold 12B+2X; three shell explosions, then break the exposed core | None | Find the diagonal shot into the shell and flank to reach the core | Playtest |
| 45 | Armor in Motion / clear waves | 62 x 64 clipped court with two offset stone islands and an open center | 14B+5A+4X+3R+1LP+2SP ~> 20B+3A+5D+5R+2LP+7SP ~> 26B+7A+6R+6D+4X+1E+2LP+4SP; batches 8/9/10 every 4s, armor safeguard; 132 bodies | Two staggered 3m-wide warning strips, 8m west and 6m southeast | Alternate Armor and Sporella pressure and keep a clean central body-shot lane | Playtest |
| 46 | Measured Push / knock into place | 52 x 52 court, six 10m rail legs wrap around a low tomb before returning south toward the dock | Hold 10B+2X; 30 net forward hits | None | Set up a southbound push from the north bay, then move around the last turn to dock | 75-105s |
| 47 | Divided Approach / protect point through finite waves | 32 x 96 lane, open upper approach, late split around an island and clear apron at the protected zone | 10B+4R+2X ~> 12B+5D+3X ~> 13B+4R+3D+2X; batch 4/4s | Two staggered 3 x 6m strips upstream of the split | Intercept early or fall back to cover both late approaches | 90-120s |
| 48 | Firebreak / clear waves | 100 x 100 court with two broad side basins linked through a wide centre; north, west, east, split north, side banks | 19B+12X+5AS+2D+2LP ~> 22B+10R+7M+4D+3LP ~> 25B+7A+4SP+7X+3D+2R+2E+3LP > 28B+10D+10X+5SP+4AS+3LP ~> 36B+12R+8M+8X+4T+4SP+2W+3LP; batches of 7 every 6s, 8 in the final phase | G2 outer pockets and P3 staggered strips | Alternate Spike, Mushroom Shooter and Sporella pressure by bank, then clear the Elite checkpoint and reposition through the warning gaps | 4-5min |
| 49 | Make Room / clear waves | 64 x 66 fan with an angled stone screen and two separated banks per phase | 18B+9R+8X+1W ~> 22B+8R+10D+8X ~> 28B+10R+12D+10M; batches 8/10/10 every 4s, Wizard safeguards | None | Use the screen against opening Wizard and east pressure, then take the diagonal shot across the final Shooter banks | Playtest |
| 50 | Giants Fall Again / defeat Dino with pillars | Exact Dino arena and three pillar positions | Hold 10B+1R+1D general support plus 2B per unconsumed pillar | P2 between outer approaches; pillar setup areas remain safe | Three successful pillars; existing chase intervals 6/4.5/3.5s, 1s warning; toward-boss fall | 3-5min |

## Chapter 6: Deliberate Reactions

| Level | Name / one main objective | Layout and spawn directions | Composition and waves | Static hazards | Teaching purpose / pacing | Target |
|---|---|---|---|---|---|---|
| 51 | Fresh Fuse / destroy shell and core target | 34 x 36 oval with two staggered canyon shelves; opposing side support | Hold 8B+2R+2X; 3 shell explosions | None | Use a sheltered straight setup or change sides for a diagonal Exploder shot when Ranged enemies press the lane | Playtest |
| 52 | Crossing Paths / clear waves | 64 x 66 indented court with two offset stone islands and broad flanking routes | 7B+1F > 17B+3F+7R+5D ~> 22B+4F+7X+7R+4SP ~> 27B+5F+8D+8X+7R+5M; batches 4/5s, then 7/9/10 every 4s; 144 enemies | None | Read one Dragon from solid cover, then redirect continuous flame through groups on opposite banks | Playtest |
| 53 | Reverse the Window / destroy rotating-cover target | 40 x 40 unequal octagon, north shelf and low southwest outcrop; east/west support | Hold 13B+2X+1M; 4 hits; 90-degree opening, 34 degrees/s, reversal every 5s | None | Switch between south and west shots while using the outcrop to break the Mushroom Shooter's firing line | 90-120s |
| 54 | Push Under Pressure / knock into place | 52 x 62 court with seven 10m legs and a switchback around a low canyon shelf; outer side support | Hold 13B+2X+1SP; 35 net forward hits | Three staggered 3 x 4m strips, including an east shortcut with a cool outer bypass | Switch firing sides around the shelf, then time the direct east crossing or take the cool outside route while reading Sporella | 90-120s |
| 55 | Disrupt the Casters / clear waves | 66 x 68 clipped court with a rock triangle; north, side and diagonal banks | 16B+2F+5SP+6R+5D+1LP ~> 24B+5AS+10X+7D+6R ~> 29B+6A+4F+4M+3W+8R+6D+2LP; batches 8/10/11 every 4s; 152 enemies | Three staggered 3 x 6m warning strips | Break up the casters from a new firing angle as the banks shift around the rocks | Playtest |
| 56 | Clean Break / break barricade and reach exit | 5 distinct ascending sectors, 32 x 210m total; final original offset island; sealed 2m gates | Hold 8 > 9 > 11 > 12 > 14; final 9B+1R+2X+1D+1A; 5 gates x 3 hits in saved asset | None | Straightforward shots build into mixed final pressure | Fresh pacing playtest |
| 57 | Long Watch / protect point through finite waves | 32 x 96 three staggered approach islands, broad recovery area before zone | 10B+4R+2D ~> 12B+5D+3X ~> 12B+4R+4X+2T; batch 4/4s | Three staggered 3 x 6m side strips | Intercept timed groups and clear every attacker. First breach fails | 90-120s |
| 58 | Moving Batteries / clear waves | 100 x 100 court, three offset islands and wide cross-court shooting lanes; north, west, east, split sides, north banks | 18B+2F+5SP+8R+5D+2LP ~> 21B+7AS+12X+3D+3LP ~> 25B+7A+5M+7X+4R+2E+3LP > 28B+3F+4SP+9D+6X+7R+3LP ~> 39B+2F+4AS+8M+12X+10R+5D+2W+3LP; batches of 7 every 6s, 8 in the final phase | Five staggered 3 x 8m strips, including two outer crossings | Alternate flame and projectile pressure by bank. Clear the Elite group midway | 4-5min |
| 59 | Open Air / clear waves | 68 x 68 court with boundary alcoves, outer cover and broad launch lanes | 26B+8X+6D ~> 34B+11R+7D ~> 44B+12R+5X+7D; batches 8/10/11 every 5s; 160 enemies | None | Familiar enemies approach across open lanes before the boss | Playtest |
| 60 | Rolling Pressure / defeat boss | Exact Rolling Blob arena and open rolling lanes | Hold 8B+2X; existing three stages | P2 in outer pockets, all broad boss lanes retained | Existing physical-reflection mode; 600 health; pause 2.5/1.8/1.2s, same roll speeds | 3-4min |

## Chapter 7: Control the Ground

| Level | Name / one main objective | Layout and spawn directions | Composition and waves | Static hazards | Teaching purpose / pacing | Target |
|---|---|---|---|---|---|---|
| 61 | Stable Footing / clear waves | 68 x 70 stepped court with an open circling area and side banks | 7B+1S > 20B+1S+7R+4D+4X ~> 26B+2S+8X+6R+6D+2M ~> 31B+2S+11R+8D+8X+6SP; batches 4/5s then 8/10/11 every 4s; 160 clearance enemies | None | Launch one Snake's vulnerable tail tip at a time, then practice reaching tails as the crowd shifts to the sides | Playtest |
| 62 | Side Door / break barricade and reach exit | 6 distinct ascending sectors, 36 x 264m total; final original side approach; northeast 2m gates | Hold 8 > 9 > 11 > 12 > 14 > 16; final 11B+1R+2X+1D+1A; 6 gates x 3 hits in saved asset | Two reduced periodic fore-sector patches; final original P2 | Read broader earlier routes before the final side gate | Fresh pacing playtest |
| 63 | Draw a Line / clear waves | 70 x 70 court with three lanes around offset low rock islands | 15B+5M+6T+4R+1LP ~> 17B+4M+5T+8D+1F+1LP+1R ~> 19B+6M+7T+5R+5X+2SP ~> 23B+7M+8T+7D+5R+2F+1LP; batches 8/9/10/11 every 4s; 168 enemies | Three staggered 3 x 6m strips with bypasses | Shift between lanes to redirect Trails through Mushroom Shooters | Playtest |
| 64 | Shell Island / destroy shell and core target | 38 x 38 notched court with two offset ice islands around the central shell | Hold 11B+1R+2X+2D; 4 shell explosions | G2 in existing opposite outer pockets | Set up from either cool lane and move around the islands when Dashers commit | Playtest |
| 65 | Three Approaches / clear waves | 70 x 72 court with three connected bays and two long islands | 15B+1S+4SP+1LP+5R+5D ~> 18B+5AS+9X+6D+2R ~> 20B+5A+2F+2LP+8R+6T+3D ~> 24B+5A+2F+2LP+8R+6T+3W+4X (batches 8/9/10/10 every 4s, 176 clearance enemies) | Three staggered 3 x 6m approach strips | Rotate between north, west and east before the final diagonal and its Wizard zones | Playtest |
| 66 | Set the Pace / destroy rotating-cover target | 38 x 40 offset ring with two southern firing bays between staggered stone shelves; lateral support | Hold 12B+2X; 4 hits; 90-degree opening, 38 degrees/s, reversal every 6s, successful-hit pause 1s | None | Circle the shelves for a new angle or use the pause to follow up a successful shot | 75-105s |
| 67 | Keep It Moving / clear waves | 72 x 72 court, staggered islands and a continuous outer loop | 16B+4M+3F+6R+4D+3X ~> 18B+6A+2F+1S+8D+7X ~> 21B+3F+6M+8R+4D+6X ~> 24B+7A+3F+2S+8D+8X+6R; batches 8/9/10/11 every 4s; 184 clearance enemies | Three staggered 3 x 6m strips inside the loop | Circle flame and Armor pressure to reach Snake tails or line up throws across the court | Playtest |
| 68 | Shifting Front / clear waves | 100 x 100 four-bay court with widely separated islands and a broad central cross; north, west, east, south, split side, north banks | 14B+5M+5R+6D+1F+2LP ~> 16B+5AS+13X+4D+2LP ~> 19B+7A+5R+8X+2F+3LP+2E > 20B+2S+3SP+5T+9D+6X+2LP ~> 23B+1F+4SP+6M+4R+9D+5X+2LP ~> 26B+1S+2F+4AS+6X+5A+8R+4D+2W+3LP; batches of 7 every 6s, 8 in the final phase | Six staggered 3 x 6m approach strips with a broad central crossing | Change angles for each sector, clear the Elite checkpoint, then circle to exposed Snake tips | 4-5min |
| 69 | Straighten Up / knock into place | 62 x 62 court with eight 10m legs; a southbound return and eastbound dock approach around two low stone islands; outer side support | Hold 10B+2X; 40 net forward hits | None | Pre-boss recovery with room to circle the two islands and change sides for the eastbound dock | 60-90s |
| 70 | Chicken Crossfire / defeat boss | Exact Chicken arena geometry, no new interior blockers | Hold 8B+2X; existing single/paired patterns | P2 narrow edge sectors, broad central safe space | Movement-leading shot aim; retain readable 0.8s wind-up, 1.5s shot spacing; 2100 health | 3-4min |

## Chapter 8: Crowd Mastery

| Level | Name / one main objective | Layout and spawn directions | Composition and waves | Static hazards | Teaching purpose / pacing | Target |
|---|---|---|---|---|---|---|
| 71 | Find Your Feet / clear waves | 72 x 74 tapered court with one far island and broad side banks | 7B+1N > 27B+2N+7X+6R+6D ~> 31B+3N+9R+8D+5X+4M ~> 33B+4N+10R+10D+7X+4M; batches 4/5s then 9/11/12 every 4s; 184 enemies | None | Learn one Ninja's arrival, dash and recovery, then change angles as the side groups arrive | Playtest |
| 72 | Thread the Crowd / destroy rotating-cover target | 42 x 40 asymmetric ring with four low stone obstacles and a clear outer loop; side support | Hold 13B+1W+1T+1M; 4 hits; 100-degree opening, 42 degrees/s, reversal every 5s | None | Rotate between south, west and north firing lanes when specialist attacks cut off an approach | 90-120s |
| 73 | Committed Lines / clear waves | 74 x 76 court with two slanted islands and east, west, north and diagonal banks | 16B+3N+6SP+2LP+7R+4D ~> 18B+5A+5AS+8X+6D+2R ~> 22B+5A+1S+2F+2N+2LP+8T+8R ~> 24B+5A+1S+2F+3N+2LP+7T+8D+6R; batches 9/10/11/12 every 4s; 196 clearance enemies | Four staggered 3 x 4m strips | Use the island angles to punish Ninja recovery before pressure shifts to another lane | Playtest |
| 74 | Open the Last Gate / break barricade and reach exit | 7 distinct ascending sectors, 38 x 322m total; final original two bends; sealed 2m gates | Hold 8 > 9 > 11 > 13 > 14 > 16 > 18; final 13B+1R+2X+1D+1A; 7 gates x 3 hits in saved asset | Three reduced periodic fore-sector patches; final original G2 | Favor the east bank in room 3 and two Exploders in room 5 before the final armored rooms | Fresh pacing playtest |
| 75 | Guard the Approach / protect point through finite waves | 32 x 96 alternating island pairs, three broad north approaches | 10B+4R+4X ~> 12B+2A+6D ~> 13B+4R+4X+3T; batch 4/4s | Four staggered 3 x 6m switchback and approach strips | Break armor and keep attackers off the zone as fresh groups arrive | 90-120s |
| 76 | A Clear Purpose / destroy shell and core target | 36 x 38 court with staggered inner wings, an offset northwest island and an open central approach | Hold 11B+2X+2D+2T+1M; 3 shell explosions | None | Switch between approaches under Dasher, Trail and Mushroom Shooter pressure, then find a fresh shot on the exposed core | Playtest |
| 77 | Final Stand / protect point through finite waves | 32 x 96 broad zigzag approaches, two long islands with generous end gaps | 10B+2A+4X+4D ~> 11B+5X+5D+1R ~> 12B+6R+4D+2W; batch 4/4s | Four staggered 3 x 6m side strips | Intercept west then east pressure before the full-width Wizard finish | 90-120s |
| 78 | Claim the Ground / clear waves | 100 x 100 court, staggered rock crescents forming broad linked combat areas; north, west, east, split north, split sides, far banks | 13B+2N+5M+6R+5D+2LP ~> 16B+2F+5AS+11X+4D+2LP ~> 19B+7A+2E+8R+7X+3LP > 17B+3N+4SP+6M+1F+7D+5X+3LP ~> 23B+2S+4SP+5T+5R+7D+4X+3LP ~> 27B+1S+2F+4AS+6A+2W+8R+10X+6D+3LP; batches of 7 every 6s, 8 in the final phase | Seven staggered 3 x 6m strips across all four sectors and the central crossing | Shift launch angles with each bank and clear the Elite checkpoint before the final mixed groups | 4-5min |
| 79 | Room to Breathe / clear waves | 76 x 80 open tapered court with one far rock and broad flanks | 26B+10X+8D ~> 27B+12R+9D ~> 29B+10X+8R+7D ~> 33B+14R+9D+6X; batches 9/10/11/12 every 5s; 208 enemies | None | Set up clean cross-court launches against familiar enemies before the Gatekeeper rematch | Playtest |
| 80 | Gatekeeper Returns / defeat boss | Exact Gatekeeper arena geometry; safe interior support | Hold 12B+1R; at most one live non-Baseline; three stages | P2 in side sectors, clear central shooting apron | Harder positioning; 0.65/0.65/0.85s warnings, retain recoveries; 360 health | 3-4min |

2026-10-11 update: TRACK-006 replaces the former equal-length straight/diagonal rails with
successive 10m additions and left/right route turns. Level 16 retains its 10m introduction;
later routes are 20-80m with clear corners, adjusted floors/entries and separated spawn banks.
The implementation preserves the original 2m step, giving 5/10/15/20/25/30/35/40 net forward
hits. Earlier short-clear timing targets for these longer objectives require fresh playtesting.

2026-10-11 update: BARRICADE-007 adds one original room-length segment and gate at each
successive break-and-exit level: 13/22/34/42/56/62/74 have 1/2/3/4/5/6/7 gates. Each room
originally reused its bounded support and hazards; its crowd activates after the preceding
gate breaks and the player enters. All gates must break before the final exit completes
the level. Level 13's existing single room remains intact. Short-clear timing targets for
the extended chains require fresh human playtesting.

2026-10-12 update: BARRICADE-009 gives levels 22/34/42/56/62/74 distinct, increasingly
difficult sectors. The final layout, hazards and gate difficulty remain unchanged;
its crowd may change (user choice 1). Earlier populations rise from eight to each
original final cap, while side-pocket/island obstructions grow and periodic patches
remain smaller and less numerous than the final hazards. Baselines and Exploders
are joined by Ranged, Dashers and Armored enemies as sectors progress; the final
mix has all five types. Baselines remain bounded, renewable ammunition. BARRICADE-008
room confinement also applies to specialist movement and newly started attacks.

## Rules carried into implementation

- Preserve VISION-001..005, PLAYER-001/003/004/005/010, COMBAT ownership/damage rules, INFO-001..005 and all mechanic-specific requirements. All fundamentals remain available from level 1. No weapons, new combo system, stat progression, new enemy/boss mechanics or extra persistent HUD.
- The table repositions existing mechanics and deliberately repeats objectives. Legacy-only placement restrictions, including BARRICADE-005's original single-introduction restriction and old numbered gauntlet instructions, become historical constraints on the preserved legacy content. Gameplay damage/eligibility/lifecycle requirements remain authoritative. Record this scope explicitly in the GDD upon acceptance.
- Map barricades to BARRICADE-001..005; cover to COVER-001..005; shell to SHELL-001..006; track to TRACK-001..005; defense to PROTECT-001..004; armor to ENEMY-014/015; Wizards to WIZARD-001..007; Trails to TRAIL-001..007; ground to GROUND-001..007; bosses to BOSS, CHICKEN, ROLL and PILLAR groups.
- The four-enemy revision additionally maps LinkedPair to LINK-001..007, Dragon to DRAGON-001..007, Snake to SNAKE-001..007 and Ninja to NINJA-001..006. Preserve the current gameplay defaults, six-segment Snake tuning and two-slot Ninja ambush cap; this revision changes campaign placement/composition only.
- Shell remains a single objective with its existing two phases, not two campaign objectives. Barricade destruction plus reaching its exit remains its existing single objective. No added survivor cleanup for target or boss victories.
- Keep ordinary enemy health, damage, speed and behavior settings shared and unchanged. Campaign wave assets and objective/boss settings are independent of legacy settings. Reuse meshes/materials/prefabs where safe. No recipe may silently restore legacy scenes to the player build.
- Armored finite waves enable the existing ammunition safeguard. Ordinary Wizard waves enable Baseline ammunition and wait for persistent Wizard zones. Trail-only waves never wait on remaining Trail sections. Defense uses finite waves with existing defeat precedence and no Wizard hazard completion gate. Its armor safeguard is enabled only where required; any interaction with breaches/last surviving armor needs a focused runtime check.
- Cover/track support mixtures with non-Baseline specialists need validation against the existing replenishment implementation before their future chapter batch. Preserve bounded populations and safe ammunition. Do not silently replace an unsupported combination with a new mechanic. None of these future mixed-objective combinations are required by Chapter 1.
- Spawn regions must reject obstacles, occupied positions and warning/active ground. Launches use normal physics; no manually positioned frozen enemies. Validate broad path access using real navigation, including objective-solid movement and periodic phases.
- Boss geometry remains exactly the corresponding existing arena; do not use rematches to change floor, perimeter, static obstacles or pillar positions. Static hazard placement is permitted separately. Dino remains pillar-only, with three pillars and at most three required successes. Gatekeeper remains player-owned body damage only; rematch support stays at most one live non-Baseline.
- Later first bosses start from their existing settings except listed support counts; balance in their own chapter batch. Actual durations may require campaign-owned boss tuning. No forced pacing waits, altered damage eligibility or shared ordinary-enemy stat escalation to achieve them.

## Original Chapter 1 implementation boundary (2026-10-10, historical)

1. Add a campaign catalog with stable level identifiers and an 80-slot design mapping; create/load only the ten implemented scenes. Later levels are unavailable content, never dangling scene loads. Keep saved unlock progress distinct from installed/playable content.
2. Add local saved completion/unlocks, Continue, chapter/level selection and confirmed New Campaign. Continue selects the next unfinished playable campaign level. An unfinished future chapter must not be presented as full campaign completion.
3. Ordinary completion advances; retries reload only the current level at full health. A replay cannot reduce progression and returns to selection with Retry and Next Level where available. Completing level 10 saves the Chapter 2 unlock and shows Chapter 1 Complete with selection/replay access; until Chapter 2 exists, show its unavailable state and disable its Continue action. This is a proposed temporary batch boundary, not a change to the complete 80-level lifecycle.
4. Extend the existing Level Play Editor window with Campaign/Legacy choices. All 23 legacy encounters remain editable/playable through that window without touching campaign saves. The player build includes Bootstrap and implemented campaign scenes only; validation and legacy scenes stay development-only.
5. Author Chapter 1 scenes, ECS SubScenes, wave assets, campaign-owned objective/boss settings, entry points and distinct kit layouts. Preserve Dino's arena and pillar placements. Reuse the current additive scene lifecycle and Mono/ECS bridge ownership.
6. Update LOOP-002..006 and resolve the campaign-specific scope of OQ-009/013/018. Document architecture after actual implementation. Leave unrelated weapons, effect grammar, art/input and hardware-performance questions open.
7. Verify save/reopen, sequential unlocks, replay, New Campaign confirmation, retry/full-health, completion/transition cleanup, boss authority, Chapter 1 boundary, keyboard/controller menus, legacy save isolation and build registration. Compile through dotnet when practical and Unity after import. Inspect baking and play every Chapter 1 encounter. Check aiming, replenishment, geometry/navigation, timing and representative crowd performance separately. In level 8, verify the 88 x 88m footprint, 161 authored enemies across four waves (largest allocation 56), navigation/collision/presentation cost and actual clear time. Measure clear time in playtests. Report any unavailable runtime verification explicitly.

## Review status

The user approved the revised 80-row table and instructed implementation of Chapter 1. Subsequent requests authorize Chapters 2-8, completing the full campaign. See CurrentArchitecture.md and Docs/Verification/Chapter1.md through Chapter8.md for implemented ownership, actual checks and remaining playtest work.

2026-10-14: The user requested the four-enemy campaign integration and asked for Campaign80Proposal.md to be updated and explained before project changes. After the proposal update, the user authorized applying its introductions and later appearances. The revised rows are now authored in the existing campaign, with matching builders and opening hints; counts and pacing remain playtest tuning. Actual verification is recorded in [CampaignEnemyRevision.md](../Verification/CampaignEnemyRevision.md).
