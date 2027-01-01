# Crowd Punch — Codex Game Design Document

Status: Working design baseline  
Last updated: 2026-10-30

## How To Read This Document

Each accepted rule has a stable ID and a strength:

- **Must** — required unless the design is explicitly revised.
- **Should** — intended default; deviation needs a stated design reason.
- **May** — allowed or optional.
- Unresolved decisions live in `OpenQuestions.md` and must not be invented during implementation.

Numeric tuning values in the current prototype are not design requirements unless this document says otherwise.

## Vision

### VISION-001 — Core Fantasy

Status: Must

The player is a powerful close-range fighter facing crowds of much smaller enemies. The central pleasure is not simply defeating enemies with punches; it is launching bodies through the crowd and deliberately creating useful collision chains.

### VISION-002 — Core Skill

Status: Must

The player reads crowd geometry, positions for an angle, and launches an enemy in a chosen direction so that the resulting body interacts with other enemies, effects, hazards, or objectives.

### VISION-003 — Emergent Complexity

Status: Must

Mechanical complexity should emerge primarily from enemies colliding with one another, effect propagation, and combinations of crowd states. Controls and systems outside the crowd interaction should remain clean and simple.

### VISION-004 — Physical Coherence

Status: Must

Player attacks, enemies, knockback, collisions, and propagated effects must belong to one coherent physical simulation. Crowd reactions must not read as disconnected scripted damage events.

### VISION-005 — Readable Chaos

Status: Must

Large crowds may make the screen chaotic, but the player's own action, launch direction, important threats, and major chain reactions must remain legible.

Launched-enemy trails span approximately the visible model's width, extend a couple of model
lengths behind it (default 2.5), and follow the model's animated altitude rather than its physics root.
Represent them as softly blurred cartoon speed lines without outlines, with constant stroke thickness and bundle width
along the whole trail, following the supplied Asterix visual references. Do not taper them into a ribbon tip.
Expose line opacity, thickness, blur, spacing, count, brightness and tint, including editable
opacity/thickness/blur/spacing curves and a tint gradient along the trail. Profiles default to
flat multipliers so the default strokes remain uniform; designers may deliberately vary them.
Use one configurable Player Owned Projectile Tint for player-owned shots and their impacts,
Mushroom Shooter beams, Linked Pair tethers, dragon flames, Trail enemy ground trails, and
Wizard spore zones. Other attacks keep their authored colors. Launch speed lines use their
authored color for all launches. The tint identifies ownership for the player attack damage
setting (COMBAT-019).

Accentuate new launches and re-punches with a short cream-white departure puff and curved
backward speed strokes, a temporary opacity/brightness boost to the existing speed lines,
and a visual-only compression-to-stretch body snap along the launch direction. Apply the
same launch language to direct punches and enemies launched by other bodies. Each of the
three effects has an independent setting, enabled by default. The body snap may briefly
deform animation-driven models while retaining their authored poses, colours and proportions
at rest. Ordinary non-launching contacts do not trigger these departure effects. Preserve
physics, hit timing, trail shape, and the existing hierarchy of contact/camera feedback.

### VISION-006 — Full Cel Art Direction

Status: Must

Use the approved Art Lab Full cel shading look as the default for environment surfaces,
player and enemy shading, lighting, and post-processing throughout the campaign and game
prefabs. Preserve chapter-specific colours, readable effect ownership, existing animation
and deformation, and the distinct visual cues of hazards and objectives. The default must
work in player builds without the Editor's Art Lab preview.
Apply Harvest Print at full blend to characters throughout the game, with Local Color
edges at 0.5 strength. Use full cartoon exaggeration for existing combat effects,
including the punch approach trail. Show one flash at the animated fist with 0.5x
size and 0.5 m padding, allowing the player to obscure it. In Chapter One apply
the Harvest Print sunlight and grade, painted paving and border, village
haze, pennants, wind and cloud shadows across the chapter.

Use hard cast shadows that complement the cartoony surfaces. Keep geometry at its
highest level of detail and disable automatic LOD switching to avoid detail and shadow popping.
Chapter One's fixed environment uses baked hard shadows and static geometry. Its runtime
shadow maps are disabled to remove camera-distance popping and crowd shadow-rendering cost.
Moving characters, rotating cover and destructible objects must not leave baked caster
shadows behind when their state changes.

Across the campaign, retain each chapter's pigments and give the playable floor broad
staggered paving, a warmer centre and a cooler perimeter. Keep enemy faces and costume
details readable in the cooler shaded bands. Use readable instanced contact shadows
beneath the player, enemies and bosses.

Use level 13's opaque, straight-sided stone walls for the campaign perimeter. Fit each
wall's inner face to the playable floor outline and retain the inner rim of the round
Gatekeeper courts inside the boss route. Walls rise 1.7985 metres above the floor and
are 1.5 metres deep. Break-and-exit gate tops, fronts and backs meet their flanking walls
flush. Keep the chapter surface treatment, authored gate widths and room sequence.
Ground shadows follow the feet and fade as a body rises. Defeated enemies keep a shadow
centered beneath their full pose until they disappear, with the launch shape and limited growth.
Give direct punches a brief white-gold flash, strong chain contacts a smaller spark, and explosions a bright core
followed by a glowing ring that marks the actual blast radius. The Bomb's painted stripe
and Alien spike tips retain their glow. Keep ownership colours and ground warnings legible.
Give enemy and boss projectiles emissive accents that retain their attack colours. Give
the linked pair's tether a glowing core in its ground and flight palettes (LINK-006).
Use the stronger Level 78 treatment across all chapters. Give the player a warm upper rim,
special enemies a soft cool rim tinted by their paint, and ranged shots a clearer
core and streak. Deepen the contact shadows and rock undersides, and cool distant walls
and scenery as they recede from the camera.
In Chapters Four and Five, fade distant exterior scenery into each chapter's fog
colour. In Chapter Five, let the far ridge and trees recede gradually as faint
silhouettes. Keep the playable space and combat cues clear.

## Core Loop And Run Structure

### LOOP-001 — Moment-To-Moment Loop

Status: Must

The player approaches or is pressured by a crowd, chooses position and launch direction, strikes an enemy, observes the physical chain reaction, and repositions to exploit the changed crowd state.

### LOOP-002 — Run Goal

Status: Must

The campaign contains 81 levels: the existing eight chapters of ten plus a one-level ninth chapter containing the final encounter (FINALE-001..007). Every tenth level in Chapters 1-8 is a boss. Introduce the Ironclad, the Wrecking Ball, the Archmage and the Gatekeeper in Chapters 1-4 and revisit them in that order in Chapters 5-8. Introduce the original eight enemy archetypes, objectives and static hazards by level 40; later enemies follow LOOP-009 and the three-shooter integration follows LOOP-011. Each level has one main objective. Use distinct authored enclosed layouts; retain each boss's arena footprint and gameplay geometry for introduction and rematch, with surfaces, scenery and lighting dressed for the destination chapter. Compact layouts are the default, with protected-point lanes, TRACK-006's progressive routes, BARRICADE-007's room chains and LOOP-008's large crowd arenas as exceptions. The accepted encounter table is [Campaign80Proposal.md](Campaign80Proposal.md); implementation proceeds in chapter batches.

Existing numbered gauntlet placements and single-introduction restrictions elsewhere in this document describe the preserved legacy encounters. They do not constrain campaign placement or repetition. Mechanic eligibility, damage, ownership, ammunition and lifecycle rules remain mandatory. Preserve all 27 legacy encounters outside campaign progression and player builds; retain them in the existing Level Play Editor window without modifying campaign saves. Campaign wave and objective/boss tuning must not overwrite legacy assets or shared ordinary-enemy profiles.

### LOOP-003 — Run Duration

Status: Should

Most ordinary non-boss encounters target 1-2 minutes; introductions may be shorter. Large crowd levels follow LOOP-008. Boss introductions target 2-3 minutes and harder rematches 3-5 minutes. All durations are balance targets, not timers or enforced minimums. The former 15-20 minute total-run target is superseded.

### LOOP-004 — Failure

Status: Must

Zero player health fails only the current level. Retry restores that level and full player health while preserving completed levels and chapter unlocks. Every level entry restores full health. Existing objective failure rules also fail only the current level.

On the failure screen, use the results camera framing with the player as the subject.
At zero health, keep the player visible and play the supplied Knocked Out animation once
while the arena is paused. Retry restores the normal player pose.

### LOOP-005 — Short Interruptions

Status: Should

Any pause, selection, or non-action interruption during a run should be very short.

### LOOP-006 — Gauntlet Transition

Status: Must

An ordinary campaign clear opens the Full Stack Ringside Rail results screen. Identify the chapter and level by number and stack Next Level, Retry, Level Select, and Main Menu in that order. Next Level advances when the next encounter is loadable. Chapter completion shows Continue and chapter selection. Final campaign completion offers replay access. Completing a replay shows the ordinary results screen until the player chooses an action and never lowers progress. Transitions remain short, clear previous encounter state, and place the player at the authored entry point. During chapter-by-chapter development, unlocks may refer to future content, but unavailable scenes must never be loaded or mistaken for full campaign completion.

Trigger level completion when the last required enemy or boss reaches zero health, or the
authored objective completes. Wave clears require the full enemy allocation and any explicit
objective conditions, such as persistent-zone expiry (WIZARD-007). Game Runtime Settings
exposes a separate end-screen delay in real-time seconds for gauntlets, objectives, and bosses.
Each defaults to zero for immediate results.
On a campaign clear, briefly slow the arena and ease the camera toward the last defeated enemy,
the defeated boss, or the completed objective. Place that subject in the part of the viewport
visible beside the results rail. Keep the results controls available during the shot, then
hold the paused view. Level Select opens only when the player chooses it.
Expose slowdown and camera framing controls in Game Runtime Settings.
Offer an option to orbit the finishing subject at the configured shot distance to bring the player into the exposed arena.
Keep launched motion smooth during the slowdown.

### LOOP-007 - Campaign Persistence And Menus

Status: Must

Launch into a main menu with a campaign action, chapter/level selection and Settings. The campaign action reads New Campaign with no completed levels, Continue with partial completion, and Replay Campaign after full completion. Settings offers Clear Save Data with confirmation, initially focused on Cancel. Clearing campaign data returns to the main menu, where New Campaign starts at the first level. Save completed levels and best level scores locally and synchronize them through Steam Cloud when available. Derive sequential level and chapter access from completed levels. Boss completion unlocks the next chapter. Resolution, graphics, controller bindings, audio and sensitivity stay local to each device. Continue resumes the next unfinished level. Previously unlocked levels remain replayable. Preserve keyboard/mouse and controller usability. Save format and stable identifiers are implementation choices. No economy or additional meta-progression is required.

Game Runtime Settings may enable a keyboard-accessible debug panel. Unlock All Levels and Player Invincible both start off each session and can be toggled during play. Unlock All Levels allows selection of available levels without changing saved completion or Continue's next unfinished level. Unavailable content remains unselectable.

Main Menu and Pause both open the Ringside Settings page with Controls, Audio, Accessibility and Display tabs. All tabs support mouse and controller navigation. Ringside uses the large text layout throughout. Keep settings across restarts and new campaigns. Options that change the window mode or resolution revert unless the player confirms them.

The main menu includes Credits with a separate Third-Party Licenses section. Both pages support mouse, keyboard and controller navigation.

The main menu shows the player frozen mid-punch as a Baseline enemy flies away. The camera slowly orbits the pair.

Accessibility offers a Reduced Camera Motion toggle, off by default. On holds the main menu camera still, suppresses hit kick, shake, and dash zoom and holds the gameplay view through clear and failure results (LOOP-006, PLAYER-004).

Accessibility offers a Haptics toggle, on by default and saved locally. On enables short pulses on supported devices for dash starts, confirmed punches, launched-body hits on enemies and interactive objects, nearby explosions, boss attacks, and damage taken. Confirmed punches use a heavier pulse than crowd contacts (PLAYER-004/009, COMBAT-002/008, PILLAR-002).

Dino pillars cue haptics when they land and when they hit the boss. A player-reflected orb cues haptics on Chicken contact, with a stronger pattern for confirmed boss damage (PILLAR-003/006, CHICKEN-004/005).

Display offers VSync Off or On, plus Render Scale, Anti-Aliasing and Effects Quality. VSync starts On. Standard graphics use 100% scale, SMAA and full effects. Performance uses 85% scale, FXAA and full effects. Effects Quality may independently reduce decorative particles and accents while preserving trails, blast radius, threats and the dotted aim indication (VISION-005/006, INFO-005).

### DEMO-001 - Steam demo edition

Status: Must

The Steam demo follows one ordered selection of authored campaign levels.
Start at Level 1, unlock the next level on clear and allow replay of unlocked
levels. Preserve the source encounters and scoring. Show Demo Complete on the
last entry regardless of encounter type. The initial selection is First Impact
through the Dino boss. The demo has no clock or release-date gate.

For the demo only, LOOP-007 progress and best scores last until exit. Local
settings remain available. Omit save management, Steam Cloud, RANK-001 and
ACH-001. Offer Wishlist on Steam from the main menu and final result. Open
the full game's store page only when the player chooses it.

### LOOP-008 - Large Crowd Level And Difficulty Rhythm

Status: Must

Each of Chapters 1-8 contains one large court with a larger enemy crowd and wave clearing as its only objective. The first two wave courts measure 88 x 88m and 94 x 94m. Chapters 3-8 use 100 x 100m courts. The approved placement is levels 8, 18, 28, 38, 48, 58, 68 and 78, followed by shorter breathers before the bosses. Initial targets are 3.5-4.5 minutes in Chapters 3-4 and 4-5 minutes in Chapters 5-8. Counts and cadence are playtest tuning; no survival timer or forced delay is required.

Difficulty grows through composition, positioning, geometry, spawn directions, cadence and hazards, with relief between peaks and after bosses. Ordinary enemy health, damage and speed remain consistent. Larger counts in these eight arenas complement this encounter design rather than becoming the sole difficulty mechanism.

### LOOP-009 - Later Enemy Introductions And Recurrence

Status: Must

Introduce LinkedPair in Chapter 5 at level 41, Dragon in Chapter 6 at 52, Snake in Chapter 7 at 61 and Ninja in Chapter 8 at 71. Each remains present in every subsequent chapter. The 2026-10-14 compositions and recurrence in [Campaign80Proposal.md](Campaign80Proposal.md) establish the implemented baseline: 15 finite wave-clear encounters, with Baselines as the only supporting archetype in the four introductions, followed by mixed practice and the chapter's large arena. LOOP-011 revises later mixtures and cadence without moving these four introductions. Keep all level identifiers, objectives, boss order, saves and unlocks intact.

Use the existing LINK-001..007, DRAGON-001..007, SNAKE-001..007 and NINJA-001..006 gameplay and shared settings. Count LinkedPair in pairs, with two independently defeated endpoints per pair. Count Snake in heads for clearance; its attached and detached orbs never become separate completion objectives. Account for current six-segment Snake tails when replacing Baselines and budgeting concurrent physical bodies. Keep the existing two-concurrent-ambush Ninja cap. Counts and duration targets remain playtest tuning under LOOP-003/008; no new completion waits, forced delays or shared stat escalation are introduced. LOOP-011 supersedes the former simultaneous, clear-to-advance large waves at 48/58/68/78 as their chapter revisions are implemented.

This campaign integration is additional scope to the original legacy-only enemy implementation slices. Preserve Gauntlet_24..27's recipes, assets, Level Play access and exclusion from campaign progression/player builds. Their original placement instructions do not exclude the four enemy prefabs from campaign encounters authorized here.

### LOOP-010 - Campaign Music

Status: Must

The main menu and each campaign chapter have their own background music. Assign their
tracks in a shared ScriptableObject.

### LOOP-011 - Campaign Variety And Timed Reinforcements

Status: Must

The approved 2026-11-16 revision retains the 81-level structure, objectives, stable IDs,
boss order, saves, layouts and existing introduction milestones. Introduce Mushroom
Shooter at level 5, Alien Spike at 15 and Sporella at 43, then retain each in subsequent
chapters. Preserve MUSHROOM-001..004, SPIKE-001..005 and SPORELLA-001..004 gameplay and
their separate legacy encounters. Their legacy-only placement restrictions do not
prohibit this separately authorized campaign integration.

Use recognizable enemy combinations and replace Baselines with specialists rather
than increasing every count. Starting Baseline shares for mixed wave-clear encounters
are 65-75%, 55-65%, 50-60%, 45-55%, 40-50%, 40-50%, 35-45% and 35-45% in Chapters 1-8.
Introductions and ammunition-dependent objectives/bosses are exceptions. Counts and
percentages remain playtest tuning; preserve reliable launch ammunition and shared
ordinary-enemy stats. Keep the original four later introductions isolated and preserve
the two-concurrent-Ninja-ambush limit.

Default to finite timed reinforcements followed by one cumulative survivor clear.
Retain clear checkpoints for introductions and selected Elite encounters. Target
75-85% timed intermediate transitions after Chapter 1. Early/middle/late combat starts
from 4-6 enemies every 5-7s, 5-7 every 4-6s and 6-8 every 4-5s.

Large arenas normally use seven enemies per batch and eight in the final phase.
Level 28 uses up to six per batch in both phases after the midpoint.
Preserve LOOP-008's duration targets through sustained combat.
Levels 8 and 18 use five-second batch intervals. Each intermediate phase hands
off four seconds after its last successful batch. Only the final phase requires
a cumulative clear. Levels 28 and 38 require a cumulative clear after phase 2,
and levels 48/58/68/78 after phase 3. These six levels use six-second intervals
and timed handoffs except in level 28's second half. There, phase 3 uses seven-second
intervals, phase 4 starts twelve seconds after phase 3 finishes spawning, and
phase 4 uses 7.5-second intervals.
Survivors and their attacks remain valid when a reinforcement phase begins. Final
clearance includes every phase's survivors and preserves SCORE-001.

Keep level 24's defense introduction clear-gated; later defenses use finite timed
reinforcements and resolve remaining attackers, retaining PROTECT-001..003 and excluding
Elites. This supersedes the campaign inter-wave pause default in PROTECT-004, not the
legacy recipe. Objective/boss support remains bounded and objective-owned, with smaller
initial batches and staggered replacement. No survivor cleanup is added to victory.

Preserve ground-hazard introductions at 25/27. Increase distinct patches in later
pressure encounters, stagger periodic activation, and retain connected safe routes,
safe spawning and objective shooting space. Enemy-created hazards count toward
readability pressure. Preserve BARRICADE-009's final-sector layouts/hazards and quieter
pre-boss encounters. Chapter targets and affected encounters are recorded in
[Campaign80Proposal.md](Campaign80Proposal.md). FINALE-006 defines the finale's
opening specialist roster and stage budgets. The finale preserves anchor
ammunition and keeps anchor approaches clear of blanket ground danger.

Level 5 has 6B+1M, then 5B+2R+1M after clearance. Level 8 has 22B+7R+3M,
34B+9R+5M, 44B+13R+7M and 50B+15R+7M (216 total). Level 9 has 16B+6R,
17B+5R+4M and 21B+7R+4M on a 50 x 50m court. B/R/M denote Baseline/Ranged/Mushroom Shooter.
Levels 2/8/9 use timed advancement and final cumulative clearance. Levels 1/3/5 retain
introductory clear checkpoints. Batches default to 4 every 6s, or 8 every 6s at level 8.
Level 2 keeps its 8B/12B groups in batches of 4 every 4.5s, with the east bank following
the final west batch immediately. Level 9 uses six in the split opening batches, then eight in the northeast and west
batches. Batches are 4.5s apart within a phase. The northeast follows the final
opening batch by 3s and the west follows the final northeast batch immediately.
Level 8 reinforcements wait 6s after the previous final batch.
The first phase starts after 3s. Clear-gated next phases retain their 3s pause.
Objectives 4, 6, 7 and boss 10 use a 4s replenishment delay. Level 6 introduces
the bidirectional cart with a straight 10m track, five net forward hits and
eight Baselines in batches of four every five seconds. Physical docking
completes the level immediately. Chapter 1 has no static hazards.

Chapter 2 introduces the Exploder at 11 with 7B+1X in a 50 x 52m oval. The
opening must clear before three practice phases of 20, 24 and 28 enemies. Their
alternating banks leave an open cross-court shot for detonations. The timed
handoffs let survivors carry forward into the final cumulative clear.

Chapter 2 introduces the Dasher at 14 with 7B+1D in a 52 x 52m clipped runway.
Clear the opening before three practice phases of 22, 24 and 30 enemies. The side
banks give the player space to aim a launched Dasher across a group. Timed
handoffs carry survivors forward into the final cumulative clear.

Chapter 2 introduces Alien Spike at 15 with 7B+1AS in a 52 x 54m court. Clear that
phase before Exploders arrive. The three follow-up phases contain 22, 26 and 32
scheduled enemies, with an open diagonal for Spike–Exploder chains. The first
two follow-up phases hand off three seconds after their last successful batch.
The final clear includes survivors from earlier phases.
Level 17 holds 9B+2X+1AS for the rotating-cover target. Level 18 alternates
Spike/Exploder and Mushroom Shooter/Dasher mixtures across 32/40/48/56 allocations
with 97 Baselines out of 176 enemies. It uses 8 enemies every 6s and cumulative
final clearance. Timed phases advance 6s after their last successful batch.
Alien Spike shots from earlier phases continue through timed transitions in the
same run. Clear checkpoints and encounter boundaries expire them. Other Chapter 2
initial batches are 4 every 5s, with the clear checkpoints at 11/14/15 and existing
objective support replacement rules. Chapter 2 has no static hazards.

Chapter 3 keeps the Armor, Elite and defense introduction gates at 21/23/24.
Level 21 opens with 7B+1A in a 54 x 54m quarry and schedules 22, 28 and 34
enemies after the first clear. The rear shelf leaves room for body shots, and
the armor ammunition safeguard stays available in every phase. Level 23 opens
with 9B+1E in a 54 x 56m court and schedules 24, 28 and 34 enemies after the
first clear, with another Elite in the final phase. Its diagonal stays open
for body shots. Both levels finish after all surviving enemies are defeated.
Level 22 retains bounded populations of 8 and 14 and adds one Mushroom Shooter
and one Alien Spike to the final room. Level 25 uses a 56 x 56m court and
24/32/44 allocations around a permanent 12m hot island. Level 27 uses a 56 x 60m
court and 24/34/46 allocations with a periodic crossing from the stone island
to the east wall and a cool route around the west side. Both levels start later
phases four seconds after the previous phase's last batch and finish after all
survivors are defeated. Level 28 schedules 42/49/46/63 enemies, including three
Elites and 108 Baselines among 200 enemies before replenishment. Phase 2
requires cumulative clearance before phase 3, so its Elite's replenishing
crowd drains. Phases 3 and 4 use eight and eleven batches respectively,
with four enemies in phase 3's last batch and three in phase 4's last batch.
Phase 4 clears cumulatively. The existing three level 28 hazard patches follow GROUND-001.

Chapter 4 introduces one Wizard and seven Baselines on 31, with 24/34/42
practice enemies after the opening clear. Its 58 x 60m court leaves the central
bay open. Wizards return in the final crossfire, and both Wizard phases keep their
ammunition and persistent-zone checks. Level 33 introduces one Trail and seven
Baselines in a 60 x 60m clipped diamond, with 26/34/44 practice enemies and side
banks that let players redirect Trails across the court. Both levels time the
handoffs between practice phases and clear survivors cumulatively. The rotating-cover
target at 35 has 11B+1T+1M support and two periodic pockets. Level 36 defends
against timed finite groups of 14/18/20 in batches of four every four seconds.
It retains first-breach failure and resolves all attackers for victory. Level 38
uses 48/56/72/88 allocations with 132 Baselines out of 264 enemies. Phases 1
and 3 advance on time, phase 2 has an Elite clear checkpoint, and the final
phase uses cumulative clearance with the Wizard safeguard. Levels 36/38 have
two/four periodic patches away from rocks and spawn banks. Level 39 remains
the quieter track encounter before the Gatekeeper.

Level 41 introduces one LinkedPair and six Baselines beside the west crescent
in a 60 x 62m court. It schedules 24/36/48 enemies after the opening clear,
counting both endpoints of each pair. Level 43 introduces one Sporella and seven
Baselines at the west cover island in a 62 x 62m court. It schedules 26/38/48
enemies after the opening clear, with room to redirect a sweep from a different
angle. Both levels vary their spawn banks during practice and advance between
practice phases four seconds after the last batch. The last phase clears cumulatively.

Level 45 uses a 62 x 64m court and 30/44/58 allocations. A central launch lane
and two offset islands support alternating Armor and Sporella pressure. Keep
the two staggered side warnings and the armor ammunition safeguard. Level 52
introduces one Dragon and seven Baselines beside solid cover in a 64 x 66m
court. After the opening clear it schedules 32/44/60 practice enemies around
two islands. Both levels hand off timed phases four seconds after the final
batch and finish once all survivors are cleared.

Level 55 uses a 66 x 68m court and 36/52/64 allocations. The rock triangle
and three staggered warning strips change the safe approach to the caster banks.
Timed groups hand off after four seconds and the last clear includes lingering
Wizard zones. Level 59 uses a 68 x 68m hazard-free court and 40/52/68 allocations
of familiar enemies, with open launch lanes and five-second batch intervals and
handoffs before the boss. Both levels finish after all surviving enemies clear.

Level 61 uses a 68 x 70m stepped court with room to circle one Snake and seven
Baselines in the opening. The clear unlocks 36/50/66 practice allocations, counting
Snake heads toward victory. Level 63 uses a 70 x 70m court with three connected
lanes and 32/38/44/54 allocations. Offset rock islands and staggered warning
strips shift the available angles for Trail and Mushroom Shooter redirects.
Both levels hand off timed phases four seconds after the final batch and end
when all surviving enemies are defeated.

Level 65 uses a 70 x 72m court with three connected bays and 32/40/48/56
allocations from the north, west, east and final diagonal. Level 67 uses a
72 x 72m court with a continuous route around two staggered islands and
36/42/48/58 allocations. Both keep three staggered warning strips and advance
timed phases four seconds after the last batch. Level 65 keeps armor and
Wizard ammunition safeguards and clears lingering Wizard zones at the end.
Level 67 keeps armor ammunition in both Armor phases.

Level 71 introduces one Ninja and seven Baselines in a 72 x 74m court.
The opening clear unlocks 48/60/68 practice groups. Level 73 uses two
slanted islands and four staggered warnings in a 74 x 76m court, with
40/44/52/60 allocations and room to punish Ninja recovery. Both levels
hand off timed phases four seconds after the last batch. Level 79 uses
a 76 x 80m hazard-free court and 44/48/54/62 allocations of familiar
enemies, with five-second batches and handoffs ahead of the Gatekeeper rematch.

Campaign revisions continue in chapter batches.
Hardware and performance acceptance remains OQ-001.

### SCORE-001 - Punch Efficiency

Status: Must

Show SCORE and 0 from the start of every playable level. Finite wave clears and Protect the
Spot award 100 per player-credited KO. On ordinary elite levels, all original supporting
waves qualify on first life only. Replacement ammunition and respawns earn no extra points.

On other objectives and bosses, only punches that advance the encounter earn points.
Each KO from that same punch adds 100, including the first KO and KOs before or after
the qualifying impact. Multiple progress events pay their base values and share one set of
KO bonuses. A multi-KO punch still shows its chain even when it earns zero points.

| Scoring shot | Points |
| --- | ---: |
| Remove a gate hit, including an intermediate gate | 300 |
| Remove a hit from the target behind rotating cover | 400 |
| Remove a shell layer with a player-caused blast | 300 |
| Damage the exposed core, including a direct punch | 300 across its full health |
| Move the rail cart past a new forward step for the first time | 100 per step |
| Drop a pillar onto the Ironclad | 1,000 |
| Remove vulnerable Wrecking Ball HP, Archmage HP, or Gatekeeper head HP | 30 per 1% of maximum HP |
| Remove downed finale boss HP | 60 per 1% of maximum HP |

Use actual HP removed and retain fractional credit across hits. Finale anchors, protected
contacts, rail backtracking and unowned blasts award zero. On boss and objective levels,
show a compact cyan KO count and a single gold points popup for each payout. Keep the
gameplay HUD free of encounter descriptions. Rank clears by points then fewer executed
punches, including misses and blocked punches. Results retain defeats and punches.
On the final defeat-gated wave, include credited lethal hits as soon as all remaining
enemies reach zero health. Preserve pooling, completion and replay flow (LOOP-006/007).

### RANK-001 - Steam leaderboards

Status: Must

Offer a separate Steam leaderboard for each of the 81 campaign levels, one
Campaign Score board and one Biggest Punch board. Start online competition
with newly played eligible attempts. Keep existing campaign progress and
local bests, never backfill them into rankings, and allow a fresh replay to
set the first online result even if the older local best was higher.

Rank level clears using SCORE-001. Campaign Score adds each level's best
eligible points once. Biggest Punch measures credited KOs originating from
one punch. Include global, nearby and friends comparisons. Preserve the
LOOP-006/007 flow and minimal combat HUD.

### ACH-001 - Steam achievements

Status: Must

Use the 25 [achievement names and conditions](../../Steam/5756220-achievements-english.csv).
Reward six campaign milestones, six punch and chain feats, five enemy interactions, three
objective challenges and five boss challenges. Allow replays and both appearances of each
returning boss. Keep new campaigns independent of earned awards. Hide the two finale awards.

Use The Ironclad (PILLAR), The Wrecking Ball (ROLL), The Archmage (CHICKEN),
The Gatekeeper (BOSS) and The Wraith (FINALE) as boss titles. Earlier references to Dino,
Rolling Blob and Chicken identify the same encounters. Preserve level names and numbered
selection, existing IDs, and the minimal HUD (INFO-002/007).

## Final Encounter - Level 81

The accepted detailed handoff is [FinalEncounter.md](FinalEncounter.md), from the design conversation dated 2026-10-14. These rules deliberately append to the original 80-level campaign; numerical values remain editable tuning.

### FINALE-001 - Campaign And Arena

Status: Must

Append stable cp-081 in a one-level ninth chapter, unlocked by level 80. Preserve all previous IDs, scenes and saved progress. Final campaign completion requires level 81 victory. Use a 100 x 100 metre arena and `Assets/Wraith Cute Series/Prefabs/Wraith.prefab` at its authored scale, with animations from its FBX folder (model amendment requested 2026-10-25). Continue, chapter selection, replay and Level Play support the shorter chapter. Target 6-8 minutes and roughly 6-8 downings without enforcing either.

### FINALE-002 - Anchor Lifecycle

Status: Must

Exactly four anchors are simultaneously usable during flight: rotating cover, explosion shell/core, short bidirectional rail, and narrow launched-hit target. Any one completed anchor cancels all pending airborne attacks and tethers the boss to a nearby valid landing. Used anchors remain spent until flight resumes after the fourth use, when the full set resets. Unfinished damage and rail progress persist. All anchors pause during falling, downed and takeoff phases; no queued downing or extended window is permitted. Rail completion requires physical docking.

### FINALE-003 - Boss Cycle And Attacks

Status: Must

The immune flying boss smoothly follows above/ahead and uses telegraphed ground strikes and committed sweeping lanes. Its landing damages and pushes player/enemies, leaving anchors unaffected. Landing begins a fixed vulnerability window with an initial stun, then alternating telegraphed circular wing sweeps and radial shockwaves. Both grounded attacks cover the full area around the boss within their configured radius, with matching circular warnings and effects. The grounded model sits close to the floor; the boss remains stationary and unlaunchable. This supersedes the directional grounded slam on 2026-11-05. Takeoff is harmless and ends vulnerability. Three health-based stages increase airborne attack demands and specialist pressure without changing ordinary enemy stats.

During ordinary flight and takeoff, the boss's visual facing stays toward the viewer
while remaining upright. During attack windup and follow-through, it instead retains
the committed attack direction. Movement remains independent of visual facing.

### FINALE-004 - Anchor Ownership

Status: Must

Player-owned launched bodies, chain descendants and explosions from player-owned launched sources advance eligible anchors. An intact, active shell accepts any Exploder blast whose radius reaches it (SHELL-002), including an unlaunched proximity blast. The exposed core uses the ordinary campaign shell's Baseline health (SHELL-003). With campaign tuning, one direct punch or one damaging impact from a player-punched enemy breaks it. Launched bodies and blasts retain the player-ownership requirement. The shell-breaking blast cannot also damage the exposed core. Core body impact and explosion remain separate. Reuse applicable per-launch histories and target/rail impact-blast deduplication.

### FINALE-005 - Boss Damage And Rebound

Status: Must

Only the downed vulnerability window accepts player-owned body, chain and associated explosion damage. Direct punches never damage the boss. Each body deals impact damage once per launch; re-punch starts a new eligible launch. Exploders can deal both impact and explosion damage. Ordinary bodies rebound and retain their ordinary launch behavior; outgoing rebounds aimed directly at the player are deflected sideways. Boss health persists across cycles, without per-downing damage caps.

### FINALE-006 - Bounded Supply

Status: Must

Replenish a bounded crowd throughout the fight, with guaranteed opening-stage slots for every current non-boss enemy type. Keep reliable Baselines and Exploders near unfinished anchors and useful ammunition during downings. Account for two endpoints per LinkedPair and physical Snake tail bodies. Finale-owned population, per-type caps, stage recipes, delays and spawn banks are editable. Shared ordinary profiles remain unchanged. OQ-001 hardware/FPS targets remain unresolved.

Crowd supply increases at each boss health stage, with caps of 40, 50 and 66 physical bodies. Each anchor bank grows from 4 Baselines/1 Exploder to 6/1, then 8/2. Ranged, Alien Spike and Sporella arrive in succession during the opening stage. The later stages increase existing types. See [Final Encounter](FinalEncounter.md#crowd-and-ammunition) for the exact counts.

### FINALE-007 - Victory, Retry And Feedback

Status: Must

Boss death immediately ends hostile combat, cancels attacks and replenishment including pending allocations, neutralizes survivors/effects, and triggers the campaign victory presentation (LOOP-006). No survivor clear is required. Retry restores full player/boss health, flight, anchors, histories, cover clocks, rail state and supply. Scene exit cleans all encounter state. Provide in-world active/paused/spent/damaged feedback.

The final boss uses the shared boss health bar (INFO-007). Keep the pulsing cyan ground ring for vulnerability. Use authored Wraith animations for flight, attack preparation and follow-through, hit reactions and defeat. Preserve the prefab proportions and Full Cel body shading. Accent attack and landing resolutions with local camera impulses and distinct effects. Show orbiting stars and stronger cyan bindings during the initial stun, and warm impact bursts at contacts that damage the boss.

## Player And Controls

### PLAYER-001 — Immediate Fundamentals

Status: Must

The player should be able to use every fundamental mechanic from the beginning of a run. Weapons may be an exception because their acquisition and permanence are unresolved.

### PLAYER-002 — Player Movement

Status: Must

The player can move freely and use a directional dash for rapid repositioning. Dash movement remains committed to its initial direction, while the player continues to face camera-forward.

### PLAYER-003 — Attack Direction Preview

Status: Must

Before an attack, when an enemy the player can launch is inside the player's punch volume, show a short arrow from that enemy along its initial post-hit trajectory. Use a filled, chunky silhouette consistent with the established cartoony style. This includes living enemies in `Active`, `Launched`, or `Recovering`; the indication must not depend on the enemy being `Active`. Show one arrow per enemy that the punch would affect. Extend the indication to the first enemy each launched body is predicted to hit, showing that enemy's estimated outgoing launch direction, including ordinary propagation aim correction. Do not advertise a propagated launch through blocking geometry or from a target whose protection or lifecycle prevents it. These local estimates use the current crowd arrangement; later motion and real solver contacts can change the outcome. In arrow mode, do not recursively predict the full collision chain or environmental rebounds. Expose separate world-space length, width and colour (including alpha) for direct-launch and predicted-collision arrows. Direct arrows default to white at 50% opacity; collision arrows use a distinct configurable colour. Prediction distance is independent of displayed arrow size.

Secondary-arrow amendment (2026-10-31): Confirm a consistent predicted victim and
similar outgoing direction for a configurable interval before showing its arrow.
Smooth small angular jitter; a major direction change fades out and must confirm
again before fading in. Missing, invalid or ambiguous predictions hide immediately.
Confidence may reduce secondary opacity in addition to its authored colour alpha.
Expose confirmation time, stable-angle tolerance, smoothing, both fades and minimum
confidence opacity. Use a bounded short-step first-impact forecast incorporating
existing homing, target motion and follow-up positions at impact time. Resolve
competing sources by earliest predicted impact with deterministic ties; suppress
near-simultaneous conflicting directions. Expose time/step budgets and competition
tolerances. These are presentation estimates and must not commit a chain plan or
alter combat, movement or collision outcomes.

Dotted-trajectory option (2026-11-01): Expose a hit-indication mode in the shared
player punch settings. Keep the existing direct/collision arrows as the default;
the alternative replaces both arrow types with dotted lines for directly punched,
launchable enemies only. Estimate each source body's complete launch flight until
loss of useful momentum/recovery or defeat bounds, with an exposed maximum forecast
duration and step budget. Include initial aim, existing time-limited homing, damping,
ground constraints and approximate momentum transfer/deflection at contacts. Do not
draw paths originating from enemies only struck indirectly. Expose dot diameter,
spacing and RGBA colour. Mark predicted enemy/objective contacts on the dotted
trajectory with a flat cartoony impact accent in the same RGBA colour. Suppress the
accent when the target rejects the hit: an intact shell accepts only an unexploded
Explosive source, Rolling rejects it while rolling or temporarily protected, Dino
always rejects launched-body hits, and protected Snake parts reject it. Exposed
shell cores, vulnerable Rolling states and the exposed Snake tip/head retain accents.
Display trajectory indicators and their accents on the arena floor with normal scene-depth
occlusion so characters and objects cover them. The forecast is advisory: future crowd movement, contacts
and specialized mechanics can change the actual result.

First-contact rendering option (2026-11-06): Expose a disabled-by-default
`Trajectory Render To First Contact` toggle in the shared punch settings. In dotted
mode, it clips each rendered source path at its first predicted physical contact,
including protected targets, pass-through contacts and solid scenery. Retain only
an eligible impact accent at that contact. With no contact, show the full path.
This is a presentation limit: continue forecasting and committing the complete
source path under the authoritative-path rule below. Its captured endpoint still
ends the launch; the rendering cutoff does not end it. Apply the same rendering
choice to redirected Chicken projectiles.

Ricochet assistance amendment (2026-11-02): The dotted trajectory includes the same
bounded outgoing target correction and renewed guidance used by player-owned enemy
bodies after a ricochet (COMBAT-012). Direct launch direction and commitment continue
to use the shared player aim solution (PLAYER-004).

Forecast consistency amendment (2026-11-02): Advance the dotted forecast using the
current ECS physics fixed timestep. Duration and step count are separate upper
bounds; exhausting the step budget truncates the horizon instead of enlarging the
timestep. Apply rebound correction/guidance at the post-physics step boundary and
share applicable impact thresholds, barricade destruction/pass-through and boss
safety decisions with runtime. Retain an advisory estimate of ordinary solver
contacts and the existing moving-crowd limits. Compare frozen pre-punch forecasts
against real physics samples, contact timing and outgoing directions in regression
checks; this does not make bodies follow a predetermined path.

Committed aim/rebound amendment (2026-11-02): A player punch with a valid displayed
snapshot commits that source body's world-space aim point and, in dotted mode, a
bounded sequence of displayed expected rebound surfaces, normals and outgoing
directions. Limited homing steers toward the saved point rather than chasing later
target motion. After actual contact with the expected surface and a compatible
normal, bounded correction aligns outgoing velocity with the displayed direction,
preserving actual horizontal speed and vertical velocity. Capture the last shown
snapshot at the click; later previews cannot overwrite the active plan.
Unexpected meaningful contacts, conflicting simultaneous surfaces, invalid/reused
targets, blocked routes, expired plans or incompatible corrections cancel the
remaining commitment without reacquiring another target during that launch.
Re-punch replaces it. Never steer into the contacted solid or override boss safety.
This supersedes advisory-only launch intent for directly punched bodies; contact
positions, crowd reactions and later motion remain physical estimates. Do not
follow the complete dotted path or commit indirectly launched collision chains.

Authoritative-path amendment (2026-11-02): Supersede the preceding limited-commitment
restriction for a directly punched body with a valid displayed dotted path. Copy
the complete saved body-height polyline at the click and drive that source through
its vertices in order using a temporary ECS kinematic velocity motor. Preserve the
displayed geometry rather than chasing targets or accepting crowd-induced source
deflection. Targets may move away or disappear; damage and propagation require real
contacts and are never awarded from a prediction. Crowd bodies remain in Unity
Physics and receive physical impacts from the motor-driven source.

Unexpected solid geometry interrupts the motor without crossing the obstacle.
Expected live surface contacts permit the saved turn. Current rotating cover
and track geometry participate in obstruction checks. Confirmed live surface contacts
feed the existing objective and boss impact rules using incoming flight speed and
original gameplay mass, including when a partial contact step has a smaller motor
velocity. Expected boss contacts permit the saved turn, while boss protection,
active-hand/rolling ownership changes, safety, tether and ground rules retain priority.
Unexpected contacts resolve the hit before releasing the motor. No transform teleport
or second physics world is used. Visit bends at fixed-step boundaries, allowing
contact timing to quantize rather than cutting a corner. At the captured path's end,
stop the source's launch velocity and resume normal recovery/deferred defeat; the
visible endpoint must also end a budget-limited launch rather than allow unindicated
coasting. Re-punch,
reset, respawn and launch replacement release the old motor. Arrow mode retains
its previous initial-point guidance; indirectly launched bodies stay dynamic.

Dasher exception (ENEMY-007): the displayed initial direction starts the committed
dash. The dotted path forecasts the dash distance and bounces. Live contacts turn
the dash, and its authored travel budget determines when it ends.

Arcade flight amendment (PLAYER-003/004, COMBAT-002/003/012, INFO-005).
For ordinary enemies the displayed first leg is the commitment. This supersedes
following the complete hidden path after contact. Preserve the clicked center aim,
bounded lead and steering, then let the first meaningful contact determine the
new path. A target that moved out of the way cannot award a hit, deflect the
source or cause a turn at an empty point. A real earlier collision takes priority.
A re-punch starts a fresh commitment. An unobstructed path that ends at its
forecast budget still ends there. Preserve specialized motion, pass-through,
boss protection, tether, ground and objective rules.

### PLAYER-004 — Directional Certainty

Status: Must

When an attack is committed, the player should not be uncertain about its initial launch direction. Later deviations caused by real collisions are desirable physical outcomes, not aiming ambiguity.

Player punches use configurable range-based aim assistance limited by a configurable maximum horizontal acquisition angle from player facing. Use a wider release angle to retain a valid current lock near the acquisition boundary. A valid enemy hit by the facing ray is preferred; otherwise score eligible candidates by alignment with a configurable distance penalty. Ordinary solid obstructions reject targets, while rotating cover/enclosures retain their existing aim-selection exception. A new preferred candidate must persist for a configurable switch delay before replacing a valid lock; an invalid or out-of-range lock can be replaced immediately. Leaving the punch volume clears selection. Protected Armored enemies do not originate a launch preview, but remain valid targets for assistance from another body. An assist range of zero disables selection. Predict a target's horizontal movement for a short configurable time and maximum displacement, using launch speed to estimate travel time. Bound the resulting direction to the release cone. Preview and launch use the same solution; the punch commits the last displayed per-enemy direction/target when still eligible, rather than silently selecting a newer solution after the click. Aim assistance never expands or redirects the punch hit volume. Input-specific tuning remains unresolved under OQ-017.

Sticky selection amendment (2026-11-06, chosen approaches 1 + 3): widen the release
cone and require a configurable improvement in the normalized alignment/distance
score before an ordinary challenger can replace a valid lock, including a facing-ray
challenger. Initial acquisition keeps the existing ray preference. A clearly better
challenger uses the ordinary persistence delay; actual look-input rotation toward a
challenger inside a narrow centre cone permits a shorter configurable delay and may
bypass the ordinary score margin, while still requiring a better score. Position
changes, target motion and camera follow/shake alone cannot qualify for that shortcut.
Accumulate recent same-direction look rotation, restart it on reversal, expire it
after a short configurable input-memory interval, and consume it when the target
changes. Fast rotation without a centred challenger is insufficient. Gatekeeper
head priority and its ordinary challenger delay remain unchanged (BOSS-001/002).
Retained targets continue to update their launch solution from current positions.
Aim assistance skips launched enemies during acquisition and drops locks and
uncommitted displayed aim when the target becomes launched. Living recovering
enemies can be targeted again. Launched enemies can still be re-punched under
COMBAT-014.
Existing eligibility, obstruction, hard range/release limits, source punch-volume
clearing and displayed-direction commitment remain authoritative. There is no
outside-limits grace period or target memory shared between punchable bodies.
Initial shared tuning is 24/50 degree acquisition/release, 0.2 score improvement,
0.25s ordinary switching, and 0.04s deliberate switching within 6 degrees after at
least 3 degrees of alignment-improving look input remembered for 0.2s. These numbers
are provisional and exposed in Player Punch Settings. Both input schemes use the
same angular criteria; OQ-017 remains open. Enable assistance in the shared asset
by disabling its facing-only option; preserve that option for manual use.

Facing-only option amendment (2026-11-02): expose `Use Player Direction Only` in
`PlayerPunchSettings`, disabled by default. When enabled, directly punched bodies
and redirected Chicken projectiles use only the player's horizontal facing for
their initial direction, including during dash. Ignore positional blending and
initial target selection/lead/homing. Preview and committed dotted travel use the
same facing solution. Preserve the authored blend/assist values for switching back.
Physical collisions, specialized rebound rules, ricochet assistance and propagated
launch correction retain their existing behavior.

### PLAYER-005 — Consistent Punch During Dash

Status: Must

- Punch input during a dash follows the same eligibility, timing, strength, damage, targeting, and resolution rules as punch input outside a dash.
- An eligible punch begins immediately and does not interrupt or otherwise alter dash movement.
- While dashing, camera-forward facing determines the punch direction under the normal punch rule, independently of the committed dash movement direction.
- Merely contacting an enemy while dashing does not automatically attack it.

### PLAYER-006 — Conventional Combos

Status: Must Not

Do not add conventional multi-button or timing-string attack combos. Combination depth should come from crowd interactions.

### PLAYER-007 — Clean Supporting Mechanics

Status: Must

Movement, aiming, weapons, progression, and other non-crowd mechanics must not accumulate complexity merely to match the depth produced by crowd combinations.

### PLAYER-008 — Punch Cooldown Feedback

Status: Must

Represent punch cooldown on the player model's `hand_r` bone rather than with a world-space punch-range shape. The hand scales from its authored cooldown multiplier to its ready multiplier as cooldown recovers. A hand-bound particle aura grows in intensity through cooldown and changes to its ready color when recovery completes. A settings toggle can disable the continuous blue/orange aura independently of fist scaling and completion feedback. A second hand-bound particle effect flashes once at completion. Add a brief exaggerated cartoony fist-size pulse at completion, returning to the authored ready size; supporting particles reuse existing assets. The player holds the configured Ready Frame until an accepted punch input immediately skips to Contact Frame, before hit/miss acknowledgement. The cooldown animation then plays forward from the configured punch contact frame to the end of the clip, wraps to its beginning, and plays forward to the ready frame. Both segments fit within the selected cooldown duration. These cues are presentation only and follow the outcome-specific cooldown rule in PLAYER-009.

A confirmed hit on an enemy body keeps the punching fist visibly red and smoking throughout its recovery. The tint and smoke clear when the punch is ready.

### PLAYER-009 — Punch Cooldown

Status: Must

Punches use a configurable hit cooldown when the punch hits at least one eligible enemy or an intact barricade, and a separately configurable miss cooldown when it connects with neither. Each cooldown begins when the matching punch result is acknowledged. A punch connecting with a protected Armored enemy or intact barricade activates the hit cooldown despite applying no damage, push, stagger, or launch to it. A zero duration disables that outcome's cooldown. Hitting multiple targets with one punch starts cooldown only once. Punch input rejected by cooldown does not alter dash movement.

### PLAYER-010 — Supported Input Methods

Status: Must

The MVP must be fully playable with both keyboard/mouse and gamepad. Movement, camera rotation, punch, and dash must remain available on both input methods. Input-specific tuning, including whether punch aim assistance differs between schemes, remains unresolved under `OQ-017`.

### PLAYER-011 — Cursor Capture

Status: Must

During active gameplay, the mouse cursor must be locked and hidden. Pausing must release and show the cursor for menu interaction, and resuming must lock and hide it again.

### PLAYER-012 — Punch Contact Spacing

Status: Must

When a punch connects with an enemy or the Chicken boss's orb beyond the animated fist's reach, move the player horizontally toward contact by the missing distance. Use the smallest correction among targets hit by the punch. Stop at solid geometry and preserve dash movement (PLAYER-005). Punch eligibility and launch direction are determined from the original punch.

### HEART-001 — Love Heart

Status: Must

Love Heart flies around the arena and speeds up to stay beyond the player's fist.
Hit it with a player-launched enemy or player-owned projectile to send a red
particle to the player. Player-owned shots and redirected beams can claim the
heart along their normal paths. Enemy-owned shots do not claim it. On arrival,
restore 50% of maximum health, capped at full. The heart emits visible particles
while available and warns before it expires. Its lifetime starts at 30 seconds
and is adjustable in the Editor. Use the supplied Love Heart model and animations
with the established Full Cel treatment (VISION-006).
Keep the face readable at speed, tilting the top only slightly away from the
player. Emit red hearts during ordinary flight and softer pink hearts when the
expiry warning pattern begins. Use only heart-shaped particles.
Keep Love Heart and its wings clear of obstacles and inside the arena from
entrance through flight. Give it the same floor shadow as other characters
(VISION-006). Play distinct sounds for Love Heart's entrance and for actual
health recovery. Show recovery feedback when the player gains health.

Offer Love Heart once per attempt in the following campaign levels. Wave and
batch numbers start at 1. Trigger after the designated batch has spawned,
waiting for a living, launchable enemy if necessary. Play the supplied Spawn
animation before starting the full flight window. Collection or expiry spends
the opportunity for this attempt. Restarting the level restores it.

| Campaign level | Wave | Batch |
| --- | --- | --- |
| 8, 18 | 3 | 2 |
| 28, 38 | 3 | 4 |
| 48, 58 | 3 | 6 |
| 68, 78 | 4 | 3 |

While Love Heart is flying, the player can aim a punched enemy at it using
the normal aim assist (PLAYER-004). The launch preview indicates a predicted
hit on the moving heart (PLAYER-003). The launched body continues through it.

## Combat And Crowd Physics

### COMBAT-001 — Enemies As Projectiles

Status: Must

An enemy launched by the player becomes a physical projectile capable of affecting other enemies through collision.

### COMBAT-002 — Enemy-Enemy Collision

Status: Must

Enemies physically collide with one another. Collision outcomes must preserve believable momentum and produce gameplay consequences rather than visual overlap only.

### COMBAT-003 — Chain Reactions

Status: Must

A player-caused launch may continue through enemy-enemy collisions as a chain reaction. The system should reward deliberately choosing the first target and direction.

### COMBAT-004 — Unified Resolution

Status: Must

Direct hits, launched bodies, environmental collisions, and effect collisions should use shared state and physics rules wherever practical. Avoid parallel special-case simulations that create contradictory outcomes.

### COMBAT-005 — Positioning Risk

Status: Must

Getting into a strong launch position can expose the player to damage. The safest position should not always be the tactically optimal one.

### COMBAT-006 — Normal Enemy Simplicity

Status: Must

Individual normal enemies should be mechanically and informationally simple. Interesting behavior should emerge from crowd composition, spatial relationships, and collisions rather than long per-enemy move lists.

### COMBAT-007 — Boss Damage Model

Status: Must

The boss is not defeated by repeatedly applying ordinary direct player damage. Boss damage must be mediated through the game's crowd-launching interaction, a boss-specific physical opportunity, or both.

### COMBAT-008 — Boss Legibility

Status: Must

Bosses and elite enemies may use dedicated UI or stronger telegraphs because they are rare, decision-critical targets.

Direct punches that connect with a boss's body use the same block feedback and hit-confirmed cooldown as punches against protected Armored enemies (ENEMY-014, PLAYER-009).

### COMBAT-009 — Tuning Discipline

Status: Should

Introduce new tuning variables only when an existing rule cannot express the desired behavior. The game already depends on many physical variables; additional parameters must earn their complexity.

### COMBAT-010 — Enemy Health And Defeat

Status: Must

Ordinary enemies have current and maximum health. Valid damage reduces current health, clamped at zero. An enemy at zero health enters `Defeated`, no longer acts, attacks, receives ordinary damage, becomes launched, or participates as an active target, and is removed through the established pooling lifecycle. Numerical health and damage values are provisional tuning rather than final balance requirements.

Aim assistance ignores defeated enemies, and their bodies do not block launched enemies or create collision contacts while awaiting pooling.

### COMBAT-011 — Deferred Defeat While Launched

Status: Must

An enemy whose health reaches zero while `Launched` remains a physical launched projectile and may continue eligible launch propagation under the normal collision rules. It remains eligible for another player punch while launched; that punch starts a new launch sequence but cannot reduce health below zero. When its launch would otherwise end, it enters `Defeated` directly instead of `Recovering`; it must never return to `Active`. Launch propagation and damage are separate outcomes, so an ordinary enemy collision does not implicitly deal damage.

### COMBAT-012 — Launched-Enemy Collision Damage

Status: Must

A sufficiently forceful collision from one `Launched` enemy into an `Active` or `Recovering` enemy deals damage scaled from the player punch damage that originated the launch chain. Solver-estimated impulse determines eligibility and increases the damage multiplier up to a cap. Launch propagation and damage use independent thresholds and outcomes. During one continuous source launch, a source-target pair may deal collision damage once, while that source may damage multiple different targets. Collisions between two already-launched enemies do not deal this damage. Propagated enemies inherit the originating punch damage, and propagation is established before collision damage is evaluated so lethal damage on the target follows deferred-defeat rules. Numerical thresholds and multipliers are provisional.

Only player-owned launched-body impacts can damage Elites. This includes propagated player launches, launched Dashers, and links between launched LinkedPair endpoints. Use the current launch owner. Direct player punches, dash-punches, and launched-enemy hits of any ownership apply zero knockback to Elites. Launched bodies still collide with the Elite. Independent effects such as explosion splash follow their own rules.

A confirmed lateral bank off solid arena geometry, an intact barricade, or rotating cover lets an ordinary player-owned launched body damage the same Elite once more during that launch. The body must rebound away from the surface. The allowance takes effect on the outgoing leg and also applies to a directly punched body following a confirmed turn in its displayed path.

When an enemy becomes `Launched` through ordinary enemy-to-enemy propagation, use its solver-produced horizontal velocity as the initial direction and search within the configured propagation aim-correction radius and maximum forward angle for a living `Active` or `Recovering` enemy or an intact eligible barricade. Select the smallest planar angle, breaking ties by distance and entity index. Reject obstructed targets, the collision source and the newly launched enemy. Apply the same bounded movement lead and cap correction to the configured angle, preserving horizontal speed and vertical velocity. A radius or maximum angle of zero disables correction.

While a launched enemy has a target selected either by player aim assistance or propagated-launch aim correction, its horizontal velocity can gently home toward the bounded predicted target point at the configured maximum degrees per second, for a short configurable duration per launch. Preserve horizontal speed and vertical velocity. End assistance on its first meaningful horizontal collision, obstruction, expired duration, invalid target or target leaving the configured flight cone. Ordinary contacts remain physical and misses remain possible. A zero turn rate or duration disables homing. A re-punch starts a fresh assistance window.

After a player-owned enemy body ricochets from solid geometry, an intact barricade
or rotating cover, clear the incoming target and seek an eligible target along the
outgoing velocity using the existing propagation correction range, angle and bounded
movement lead. Preserve horizontal speed, vertical velocity, ownership and launch
identity. Do not correct back into the contacted surface or through blocking solids.
A successful correction starts a fresh short homing window; no valid target retains
the physical rebound. Preserve specialized boss safety deflections. This supersedes
the previous absence of assistance after a rebound, not the physical collision rules.

For a directly punched body with the committed displayed snapshot from PLAYER-003/004,
use its saved aim points and expected rebound directions instead of selecting new
targets during flight. The existing homing turn rate/duration/cone and propagation
correction limits still apply. Cancellation suppresses reacquisition for the rest
of that source launch. Uncommitted and indirectly propagated bodies retain the
ordinary bounded live-target correction rules. Damage, ownership, launch identity,
propagation, armor and recovery rules remain unchanged.

The authoritative dotted source from PLAYER-003 is an explicit source-motion
exception: Unity Physics treats it as kinematic while the motor follows the saved
path. Its original mass component remains available for gameplay calculations and
is restored as the solver's mass behavior when the motor releases. Live crowd
contacts still use the shared collision pipeline, ownership, damage history and
propagation rules. Their actual impulses can differ from a finite-mass source;
the source follows its saved bends/speed profile instead of losing additional
momentum to those contacts. Ordinary non-authoritative bodies retain solver-led
motion and existing assistance.

Arcade flight amendment (COMBAT-002/003/012/018, PLAYER-004). On an isolated
ordinary impact, transfer speed along the line of centers. Keep the tangent
on the source and a smaller forward component so it can follow through. A
center strike sends the receiver ahead. A thin cut carries the source past it.
Standard ordinary bodies use common mass and retain their own collision radii.
Reduce the influence of walking velocity on strong impacts. Body spin cannot
steer ordinary flight. Apply a shared constant horizontal deceleration.
Simultaneous contacts share one physical solve, including multi-target splits
and same-step chains. Two bodies already in flight stay dynamic.

Launch Direction Inheritance Depth optionally overrides the initial horizontal
angle on ordinary body transfers from a player punch (COMBAT-012, PLAYER-003).
Zero keeps the normal response. One affects the first struck enemy, two includes
the next transfer, and so on along each branch. Copy the immediate hitter's
heading at impact and keep the receiver's solved speed. Preview this heading
and allow gentle steering from the following tick. A new punch restarts the
count. Explosions and other indirect attacks do not extend it.

Preserve aim assistance. Within existing targeting constraints favor the first
eligible enemy that the outgoing path would already intersect. Use the existing
bounded correction to rescue a near miss. A clean stationary arena bank mirrors
the direction and retains a fixed share of speed. Gentle guidance can begin on
subsequent steps. These rules supersede the immediate steering correction on
plain wall rebounds and full-flight path ownership above. Keep the existing
eligibility, damage, ownership, real contact requirements, bank accounting,
recovery, defeat and special encounter rules. Settings are provisional.

### COMBAT-013 — Active Enemy Separation

Status: Must

Active enemies continuously try to maintain local separation from nearby active enemies while wandering and charging. Separation influences movement intent but must not disable enemy-enemy collisions, override launch physics, or prevent crowd compression caused by the arena, the player, or other physical forces.

### COMBAT-014 — Re-Punching Non-Active Enemies

Status: Must

A `Launched` enemy remains a valid player-punch target even at zero health while defeat is deferred. A living `Recovering` enemy also remains valid. A new punch starts a new launch sequence and replaces the prior launch's cause, damage, recovery timing, propagation inspection data, linear velocity, and angular velocity with the new punch data and impulse. Existing momentum must not add to or cancel the re-punch; the result begins from rest as if the enemy were stationary. Zero-health enemies in any phase other than `Launched` remain ineligible.

### COMBAT-015 — Launched Bodies Damage The Player

Status: Must

Directly punching a Mushroom Shooter or Sporella prevents that shooter from hurting
the player on contact during that launch or planted sweep. Ordinary contact resumes
when the shooter returns to active movement. Subsequent indirect launches use the standard rules.

A launched body can damage the player as a physical projectile regardless of whether the player or an enemy originated its current launch sequence. It uses the same originating launch damage, minimum impact-impulse threshold, impulse-scaled damage multiplier and cap, and once-per-continuous-source-launch rule used when a launched body damages an ordinary enemy. After calculating impact damage, apply a configurable damage reduction only when the current launch owner is Player, including propagated player-owned chains. Elite-owned, boss-owned and other non-player launches receive no ownership reduction. Then clamp the final player damage to a separate configurable maximum health-point amount per launched-body impact, for every launch owner. This player-only cap must not alter damage to enemies or independent explosion splash. Expose both settings in Game Runtime Settings: the reduction is a zero-to-one fraction (zero preserves full damage; one prevents player-owned body damage), and the impact cap is nonnegative (zero prevents all launched-body damage to the player). The starting 50% reduction and 25-health-point cap are provisional tuning. Ordinary player invulnerability remains in force. Launch ownership continues to propagate through qualifying enemy-enemy launch collisions. A player punch on an already-launched body begins a new player-owned launch sequence and resets its once-per-launch player-impact eligibility. Independent rules such as explosions remain independently capable of damaging the player.

### COMBAT-016 — Arena-Wide Crowd Pressure

Status: Must

Baseline crowd pressure uses a substantial direct-pursuit group and two smaller groups that maneuver toward positions ahead of the player's movement to intercept escape routes. The initial allocation is approximately 60% pursuit and 40% split between the two interception groups. Interceptors commit briefly to fixed destinations, then close in using ordinary Baseline contact attacks on arrival or at the end of the maneuver. Direction changes and physical launches can defeat an interception; opened gaps must not be immediately refilled. Small populations pursue together when splitting would leave ineffective interception groups. Normal navigation, local separation, physics and the shared launch/recovery lifecycle remain authoritative.

Game Runtime Settings exposes both Regional and Whole Arena participation. Regional uses the closest participating enemies for direct pressure and farther participants for interception, while distant reserves gather into concentrated areas across the arena instead of thin individual coverage. Whole Arena involves all eligible Baselines regardless of distance. Regional is the initial default. Participation distances, disengagement hysteresis, prediction horizon and cap, flank distance, group radius, commitment/close-in times, reserve group count and minimum interception group size are provisional tuning. Destinations remain inside each enemy's normal movement territory; room ownership and protected-point attacker rules take precedence. Ranged positioning, committed Dasher behavior, continuous Armored pursuit, local pillar bounds and elite crowd support retain their existing overrides. Explosives retain their own closest-enemy limit outside contact range and the ENEMY-010 proximity exception.

Surround amendment (2026-10-29): Baselines closing in on the player choose exclusive positions distributed evenly around the player. Fill available inner positions before using outer rings; an enemy queued behind others seeks the nearest free position around the player instead of pushing repeatedly through the same occupied approach. Preserve valid reservations to avoid constant reshuffling. Navigate around the crowd's centre to reach a different side, respecting static obstacles, movement territory and local pillar rules. Contact eligibility amendment (2026-10-30): pursuing Baselines may begin their ordinary contact wind-up anywhere within Contact Attempt Distance once their existing cooldown expires, even before reaching the surround position or when other enemies occupy the approach. Clear lanes remain a positioning preference rather than an attack prerequisite. Physical collisions, authored preparation/duration/speed, direction commitment and separation still apply. Already committed wind-ups and charges finish under their existing rules. Launched, recovering, defeated and pooled enemies release their positions. Freed surround positions may be claimed on the next occupancy update; interception groups still retain their maneuver commitments and are not rebuilt immediately. Regional reserves and active interception travel retain their previous roles. Surround update cadence and the player-movement refresh distance are exposed in Game Runtime Settings.

Direct-contact subset amendment (2026-10-30): expose a minimum/maximum Baseline count and a resampling duration in Game Runtime Settings. Draw a count uniformly from the inclusive range when enemies become eligible and again after each duration. Selected Baselines continuously pursue the player's position between ordinary contact attempts, overriding surround, reserve and interception destinations in both participation modes. Continuously select the closest eligible Baselines by horizontal distance, with deterministic entity-index tie breaking. Update membership when the player or enemies move, or closer bodies become eligible; these changes do not reroll the count. Cap the selection to available enemies. This is an additional direct-pursuit subset, not a cap on all enemies that may attempt contact. Normal contact range, cooldown, wind-up, direction commitment, separation, navigation and physics still apply. Exclude inactive/pooled bodies, other archetypes, off-room enemies and bound pillar groups; protected-point selection remains authoritative. Both endpoints zero disables the extra subset. Initial tuning is 2-4 members, with a new count every 3 seconds; these values are provisional.

### COMBAT-018 — Ground-Plane Enemy Physics


Status: Must

Enemies may fall from their initial spawn height until they reach the ground. After landing, enemy motion is constrained to the XZ plane at their grounded height; punches and collision responses must not lift them. A player punch that hits an enemy before it lands snaps that enemy to ground level and immediately applies the same constraint. Horizontal collision momentum is preserved. This vertical constraint also applies while launched; aim correction and homing do not override it.

### COMBAT-017 — Separate Arena And Defeat Bounds

Status: Must

Enemy spacing and arena-wide distribution use an authored movement volume that is independent from the authored out-of-bounds defeat volume. Leaving the spacing volume does not itself defeat an enemy; leaving the defeat volume requests pooling for respawning enemies or terminal defeat for fixed encounter enemies. The two volumes may use different centers and sizes so launched bodies can travel beyond the ordinary crowd area before being removed. An enclosing level perimeter keeps enemies inside at every speed and height, including launched and defeated bodies.

### COMBAT-019 - Player-Colored Attack Damage

Status: Must

Game Runtime Settings exposes **Player Owned Attacks Damage Player** under **Player**, disabled by default.
When disabled, player-owned shots and returned orbs pass through the player, and player-owned beams,
flames, tethers, trails and spore zones apply no player effects. When enabled, these attacks use their
normal player damage, protection and contact rules with one exception. Even when enabled,
the player can pass safely through a Mushroom Shooter beam or an entire Sporella burst
triggered by punching that shooter directly, whether it fires in place or flies.
Hits from launched bodies still follow the setting. An eligible Mushroom Shooter beam uses
the Shooter's ranged player damage and protection and can hit the player once during the sweep.
Enemy-owned attacks retain their usual player contact rules. Launched bodies and independent
explosions retain their own damage rules (COMBAT-015).

## Linked Pair Enemy

### LINK-001 - Flexible Paired Attack

Status: Must

Two normal endpoints have independent Baseline health from their spawn profile and a visible flexible tether. They straddle and sweep the player using normal obstacle navigation and crowd physics. The tether shortens freely; tension acts at its maximum length. Intact endpoints have no ordinary walking/recovery contact attack. Actual endpoint defeat breaks the tether and leaves the survivor as an ordinary independent enemy.

### LINK-002 - Independent Endpoint Launches

Status: Must

A punch (including dash-punch), qualifying incoming launched body, or explosion launches each endpoint it hits independently. When a punch or qualifying launched-body hit leaves one endpoint flying, that endpoint swings around its intact partner. The incoming hit direction chooses the swing direction, and the untouched partner keeps moving normally. The swing can make one revolution before returning to ordinary flight. Cover, loss of momentum or an independently launched partner can interrupt it. Each endpoint retains its own damage, launch ownership and recovery. A flying body passes through its own partner without a hit. Bodies keep existing collision-chain and target-specific interactions. The punch preview shows the swing arc when applicable, using the aim-assisted direction to choose the side.

### LINK-003 - Link Contact And Cover

Status: Must

The walking, launched and recovering link damages the player subject to COMBAT-019. First contact is immediate, followed by interval ticks. One per-pair, per-victim clock controls all link hits, including bypass of ordinary player hit invulnerability. Endpoint-body damage keeps its ordinary rules against other targets. Fast sweeps must not tunnel through victims. Solid obstacles block link damage. Walking endpoints reposition to clear the connection. During flight, only launched endpoints receive tension or snag braking. Constraints must never pull bodies through solids.

### LINK-004 - Launched Link Enemy Responses

Status: Must

Walking/recovering links pass through enemies without effects. While either endpoint is flying, the link uses configurable DamageAndLaunch (default) or DamageAndPush on ordinary unlaunched victims. New flights inherit ownership and chain data from the latest launch among the endpoints still in flight. Already-launched victims receive damage only, preserving velocity and ownership. Intact armor ignores all link effects and never loses armor. Preserve armor protection windows and existing protected Snake-part gates. Elites take damage only from player-owned launched links and receive zero knockback (COMBAT-012). Exploders detonate in either mode. Boss and puzzle targets receive no link effect. The link shares one clock per victim, and a launched link can hit an endpoint of a different pair independently.

### LINK-005 - Independent Flight And Recovery

Status: Must

Each launched endpoint settles after its horizontal speed stays below the shared Useful Momentum Speed for the pair's configured settling period. It leaves flight when it settles or reaches its flight limit, then recovers independently. Surviving endpoints stay connected and resume the paired attack once both are active. A zero-health endpoint remains attached while its launch defeat is deferred, then breaks the tether when its flight ends. The recovering link remains dangerous to the player.

### LINK-006 - Configurable Tuning And Presentation

Status: Must

Use dedicated pair settings for maximum length, tension, movement and straddle/sweep positioning, damaging width, player/enemy damage, tick interval, launch/push strength, and each endpoint's flight limit, settling period and recovery duration. Initial numeric values, visuals, effects and animations are delegated tuning. Use `Assets/CrowdPunch/Prefabs/Enemies/Goblin Trooper Linked Variant.prefab` at its authored scale with Full Cel shading. Use Trooper authored Spawn, hit, launch and recovery/defeat animation, and blend the shared directional jogs on legs while retaining Giant movement animation on the upper body. Enable ground spawning. Body readability uses authored animation without scripted tint, shaking or scale changes. Start the visible tether at the animated `+ L Hand` or `+ R Hand` marker facing the partner. Keep each attachment on its current hand until the tether would cross that holder's torso and switching hands would give it clearance. Endpoint health remains in the spawn profile. Only launch/push are agreed alternate behavior modes.

### LINK-007 - Legacy Gauntlet_27

Status: Must

Introduce the pair in legacy Gauntlet_27 through Level Play, outside campaign progression and player builds. Two finite waves contain exactly 1 pair + 6 Baselines, then 2 pairs + 12 Baselines. Ordinary enemy clearance advances/completes the waves, including surviving independent endpoints. No replenishment. Use a compact arena with solid cover and flanking space. Retry restores intact healthy pairs, Baselines and clean clocks/flight state. Bounds, pooling, cleanup and scene exit leave no orphan links or blocked defeat accounting.

## Barricade Objective

### BARRICADE-001 - Break And Exit

Status: Must

Add Gauntlet_13 only, after Gauntlet_12. Its objective is to destroy one solid barricade with shared durability, then reach the exposed exit. Surviving enemies need not be cleared and remain hostile. Use a broad, unobstructed approach. Existing gauntlets retain their encounters and layouts.

### BARRICADE-002 - Counted Hits

Status: Must

Launched enemy bodies and explosions reduce a fixed hit count, initially three. Each enemy counts once per continuous launch; a re-punch starts a new eligible launch. Different bodies in the same chain can each count. An exploder's body impact and associated explosion together count once. Eligible launch ownership is configurable in a settings asset, defaulting to all launched bodies, including elite-owned and boss-owned bodies and their descendants. Explosions can count independently of whether their source was launched. Direct player punches do no barricade damage but consume cooldown (PLAYER-009).

Each accepted damaging hit makes its gate temporarily invincible. Game Runtime Settings sets the
duration for gates, rotating-cover targets, shells and cores to 0.5 gameplay seconds by default.
Zero disables the window. Each object tracks its own window. Hits during the window leave
durability and the window's expiry unchanged. Physical blocking and rebound still apply.

### BARRICADE-003 - Physical Response

Status: Must

Bodies rebound from an intact barricade and remain eligible for ordinary crowd collisions and propagation. The destroying body continues through the broken barricade. The intact barricade blocks player traversal; destruction exposes the exit. Rebound strength is configurable tuning.

### BARRICADE-004 - Existing Aiming And Feedback

Status: Must

An intact barricade participates as a target in the existing enemy aim-assist mechanics, with the same ray selection, lock retention, angular and range limits, and fallback selection. Launch and short initial trajectory preview agree (PLAYER-003/004); no separate barricade alignment mechanic is introduced. Propagated aim correction and launched-body homing also accept it. Broken barricades cease to be targets. Show distinct visual damage stages and impact/destruction effects, without a health bar. Previewing the rebound path is not required.

### BARRICADE-005 - Bounded Replenishing Crowd

Status: Must

Continuously replenish a configurable bounded crowd of Baseline melee enemies with occasional Explosives while the barricade is intact. Stop pending and future replenishment immediately when it breaks; surviving enemies continue their normal behavior. Crowd composition, replenishment timing, visual effect parameters, and exit placement use configurable implementation defaults. Do not add a second harder barricade level or a finite-wave fallback ammunition system.

### BARRICADE-006 - Campaign Gate Width

Status: Must

Chapter 1's introductory campaign barricades retain their wide targets. From campaign level 13 onward, break-and-exit barricades must be 2 metres wide. Match the visible plate and damage-stage visuals to the collider. Solid terrain must seal the approach on both sides, connecting to the arena perimeter so the exit can only be reached through the gate opening after destruction. Use square-ended side obstacles with the level's existing visual treatment, fitted flush against each gate without tapered gaps (requested 2026-11-06). This campaign rule does not resize legacy gauntlets or other objective types.

### BARRICADE-007 - Progressive Campaign Room Chains

Status: Must

Every successive break-and-exit campaign level after level 13 adds one room-length segment
separated by another barricade. Levels 13/22/34/42/56/62/74 use 1/2/3/4/5/6/7 gates:
room -> barricade -> exit; room -> barricade -> room -> barricade -> exit; and so on.
Repeat each level's original room length, retain its width and encounter theme, and adjust
the enclosing layout and bounds to fit. Every gate follows BARRICADE-006's 2m width and
sealed side terrain, with an exposed front so terrain cannot shield damaging impacts.

Breaking an intermediate gate opens the next room without completing the level. Every
gate must be broken and the player must reach the sole exit beyond the final gate;
surviving enemies remain hostile and need not be cleared. Preserve the per-gate hit rules,
physical response, aiming, feedback and bounded replenishment in BARRICADE-002..005.
The legacy introduction and campaign levels 4/6/13 keep their single-gate structure.

The original repeated-layout defaults are superseded by BARRICADE-009's ascending sector
layouts and crowd mixes. A room starts its initial spawn delay only after the preceding gate is
broken and the player enters; activation persists on backtracking. Each broken gate stops
only its own room's supply. Retry resets the full level, including every gate and dormant
room. These staging/layout choices implement the requested room chain without adding a
second objective, survivor-clearing requirement or HUD counter.

### BARRICADE-008 - Spawn Room Movement

Status: Must

In progressive barricade levels, enemies' normal distribution, pursuit and navigation
stay within the segment where they spawned, including after its barricade breaks.
Enemies do not pursue the player into another room or take another room's attack slots.
Survivors remain hostile when the player returns. Replenishment retains the same room.
Physical launches and collision displacement may cross an opened gate; after recovery,
normal movement returns the body to its original segment without teleporting it.

### BARRICADE-009 - Distinct Ascending Sectors

Status: Must

The multi-sector campaign barricade levels must use different layouts with increasing
difficulty toward the final sector. Keep the final sector's current layout, terrain,
static hazards and gate difficulty; its enemy composition may change. Earlier sectors
must be easier, with broader clear routes, fewer/smaller obstacles, less hazardous ground
and lighter enemy pressure. Add enemy variety using existing profiles, retaining ample
replenishing Baselines for launching into gates and armor. The final sector has the
strongest crowd mix. Preserve campaign enemy introduction order, BARRICADE-008's spawn-room
movement, staged activation, bounded replenishment, all gate impact rules, retry and exit.

Implementation defaults use Baseline/Exploder crowds first, then Ranged, Dasher and Armored
specialists as pressure increases. Final populations retain their existing 14/14/16/14/16/18
limits in levels 22/34/42/56/62/74. Each earlier sector has a smaller increasing population;
final gates retain three hits in level 22 and four in later levels. Earlier hazard patches
are smaller periodic warnings, while the final patches remain unchanged. No extra enemy
health bars, survivor-clearing requirement or secondary objective is added.

## Rotating Cover Objective

### COVER-001 - Central Protected Target

Status: Must

Add Gauntlet_14 after Gauntlet_13, with one central target using the existing barricade hit-count,
eligible launch-source settings, direct-punch immunity and damage feedback. A solid enclosure
keeps the player and walking enemies outside. Launched bodies can reach the target through
one rotating opening. Earlier gauntlet encounters and layouts remain unchanged.

### COVER-002 - Configurable Rotation

Status: Must

Expose continuous constant-speed rotation (default), rotate/pause/repeat, and continuous rotation
with periodic reversals. Expose successful-hit responses: no change (default), briefly pause,
or increase rotation speed with accumulated damage. Opening width, rotation rates, durations,
required hits and wave composition are configurable. Exact starting values are implementation tuning.

### COVER-003 - Return Shots

Status: Must

Shield impacts redirect launched bodies toward the player's position sampled at impact, without
homing. Multiply the incoming speed by a configurable float, default 1.0. Preserve the existing
continuous launch, ownership, collision history, damping and recovery state; do not reapply a full
launch impulse or reset recovery. Bodies retain ordinary crowd collisions, chain reactions and
player damage. The implementation clarification on 2026-09-28 explicitly preserves the existing
momentum-based travel model rather than introducing an explicit remaining-distance budget.

### COVER-004 - Explosions And Aiming

Status: Must

Exploders reflect from cover without detonating there; ordinary collision behavior resumes on the
return path. Explosions outside the enclosure cannot damage the protected target. An exploder
must be launched through the opening into the enclosure; its target impact and explosion share
one counted hit. Reuse normal target aim assistance even while covered, without steering around
the shield. Keep the existing initial trajectory preview, without rotation or reflection prediction.

### COVER-005 - Persistent Progress And Completion

Status: Must

Require multiple successful hits with a configurable count and no timeout or progress reset.
Use the existing bounded replenishing-wave infrastructure while the target lives. Target destruction
immediately completes the level through normal gauntlet completion; neither reaching an exit nor
clearing survivors is required. Restart/retry restores the target, cover motion, crowd and completion.

## Shell Objective

### SHELL-001 - Crack The Shell Introduction

Status: Must

Append Gauntlet_15 after the existing levels. One stationary central target is accessible from
all sides. Use only Baseline enemies and Explosives. Destroying the exposed core completes
the level immediately regardless of surviving enemies; no exit or cleanup is required.

### SHELL-002 - Permanent Explosion-Only Shell

Status: Must

The shell takes three exploder explosions by default, configurable in settings. Any explosion
whose radius reaches the target counts, including unlaunched exploders. Direct punches and
launched-body impacts do no shell damage. Punches connect for normal cooldown and blocked-hit
feedback. Shell damage persists and breaking it permanently exposes the core. The breaking
explosion must not damage the newly exposed core. The shell's post-hit invincibility window
(BARRICADE-002) carries through to the exposed core. Blocked punches do not extend it.

### SHELL-003 - Ordinary Core Damage

Status: Must

The core defaults to the Baseline enemy's maximum health, with its own configurable health.
An already exposed core takes ordinary damage from direct punches, launched bodies and
explosions. Each body can deal impact damage once per continuous launch. A launched exploder's
impact and explosion are independently eligible, and both respect the core's post-hit
invincibility window (BARRICADE-002).

### SHELL-004 - Solid Target And Existing Aiming

Status: Must

Both phases block player and enemy movement. Launched non-exploders rebound and continue
flying; launched exploders detonate on target impact. Reuse the same aim-assist rules as enemies
in both phases, including the existing initial-direction preview. Treat the target as solid;
do not extend preview functionality to predict a bounce.

### SHELL-005 - Replenishment In Both Phases

Status: Must

Maintain a configurable bounded Baseline population in both phases. While the shell is intact,
provide two exploders and replenish the pair only when none remain, after a configurable delay.
Do not top up when one survives. Once the shell breaks, cancel guaranteed exploder replacements
while retaining existing exploders. Core destruction stops replenishment through level completion.

### SHELL-006 - In-World Durability

Status: Must

Use a chunky placeholder shell, a clearly distinct core, and visual damage progression in both
phases without health bars. Provide distinct feedback for a successful shell hit. Geometry, colors, effects, baseline population, bounce strength
and remaining timing values are implementation tuning, subject to playtesting.

## Knock Into Place Objective

### TRACK-001 - Track And Completion

Status: Must

Append Gauntlet_16, with one movable object and one destination at opposite ends of a fixed,
bidirectional track. The object locks permanently and completes the level immediately when
it physically reaches the destination, regardless of surviving enemies. Targeting the final
step alone does not secure completion; opposite hits can still change its destination mid-slide.

### TRACK-002 - Eligible Hits

Status: Must

Launched-enemy impacts and any explosion in range move the object; direct punches have no effect.
Expose launch-source eligibility, defaulting to any launched enemy including elite/boss launches,
with a player-launched-only option. Each enemy counts once per launch; relaunching permits another
hit. A launched exploder's impact and associated blast contribute at most one step together.
Every valid hit contributes the same fixed distance, independent of impact strength or blast range.

### TRACK-003 - Accumulation And Motion

Status: Must

Expose required net forward hits, default five, and short smooth slide duration with a firm stop.
Use the hit direction's component along the track: shallow angles still contribute a whole step,
exactly perpendicular hits contribute nothing, and explosions push away from their origin.
Accumulate hits during movement and immediately retarget, including stops and reversals. Clamp
the destination at either endpoint and discard excess progress rather than banking it.

### TRACK-004 - Physical Obstacle And Aiming

Status: Must

Block player and enemy traversal and account for changing position in navigation. The moving
object pushes characters aside without being stopped by them. Expose push without damage
(default) and push with damage. Launched enemies retain the existing obstacle-impact behavior.
Use the same aim-assist mechanics as enemies, including the existing short initial-direction preview.

### TRACK-005 - Introduction And Readability

Status: Must

Use an open arena with ample space at both sides and endpoints. Reuse bounded replenishing waves
while the objective is unfinished, starting with Baselines and introducing Explosives later.
Use a chunky block on a sliding base, a visible rail/groove, arrows toward the goal and a marked
end socket that changes appearance when locked. Do not add a remaining-hit counter, extra
objectives or a survivor-clearing requirement. Exact geometry, timing and composition remain tuning.

The final conversation delegates implementation details for optional damage cadence, safe displacement,
numerical tolerance and edge-case eligibility. Provisional implementation options are recorded in
`OpenQuestions.md`; their defaults do not establish additional accepted design requirements.

### TRACK-006 - Progressive Campaign Routes

Status: Must

Each successive campaign level with the knock-into-place objective adds one original
10m rail length. Levels 6/19/26/32/39/46/54/69 therefore use 10/20/30/40/50/60/70/80m
routes. The introduction remains straight; later routes contain left or right turns.
Adjust each arena layout, entry, support spawn banks and hazards to leave clear shooting
and return space around every segment and corner. Preserve TRACK-001..005's bidirectional
progress, eligible impacts, physical docking and bounded replenishment.

Implementation tuning uses 2m per eligible hit, five net forward hits per original length,
and alternating 90-degree turns along mirrored staircase routes. These are delegated
geometry/step choices for the requested length progression, subject to playtesting.
At an exact corner, the outgoing leg accepts forward shots and the incoming leg accepts
reverse shots; hits continuing into the space beyond either leg do not advance it.
The block follows each rail segment through physics without cutting across a corner.

## Effects And Combinations

### EFFECT-001 — Collision Propagation

Status: Must

Effects carried by enemies propagate through qualifying physical collisions.

### EFFECT-002 — Different-Effect Collision

Status: Must

When enemies carrying different effects collide, the interaction either transforms an effect or creates a distinct event such as an explosion or storm.

### EFFECT-003 — General Rule Before Catalogue

Status: Must

Effect content must be designed from a small, consistent collision grammar. Do not implement isolated pair-specific reactions without first identifying the reusable rule they instantiate.

### EFFECT-004 — Combination Discoverability

Status: Should

Players should be able to understand a combination through concise audiovisual cause and effect. A separate explanation UI is optional and depends on the eventual number of combinations.

### EFFECT-005 — Combination UI Threshold

Status: May

If the final combination set becomes too large to learn naturally, provide a compact reference or discovery record. Do not add it during the MVP merely in anticipation of scale.

## Protected-Point Level

### PROTECT-001 - Layout And Progression

Status: Must

Append Gauntlet_18 after Gauntlet_17. Its arena is 32 x 96 metres, with an 8 x 4 metre
marked ground zone centred against one short border. Enemies spawn near the opposite
short border. This deliberately longer defense arena is an exception to the compact
gauntlet layout default in LOOP-002. Reuse existing player controls and combat.

Clarification (2026-10-10): Elites are excluded from every level containing a protected
zone, including campaign defense encounters. Use only normal enemy archetypes in
these levels; Elite staging and replenishment rules do not apply.

### PROTECT-002 - Objective Priority And Player Attacks

Status: Must

All participating enemies prioritize reaching the protected zone. Only the closest eligible
active enemies with the player in their attack range may begin player attacks, up to an
exposed limit defaulting to three. Zero disables new player attacks. Route blocking is not
required. This replaces ordinary crowd-pressure allocation, Explosive proximity exceptions,
Armored unconditional pursuit, and Ranged/Wizard/Dasher distance-band positioning in this mode.
Ranged enemies and Wizards advance toward the zone unless selected to attack, when they stop.
Dashers dash only against the player, never as a way to reach the objective.

Later clarification (2026-10-03): already committed attacks finish when a closer enemy takes
the slot; the closest-enemy limit gates new attacks. This includes attack preparation already
begun, Ranged wind-up, Wizard casts and committed dashes. Ordinary launch/defeat interruption
still applies. Consequently, finishing attacks can temporarily exceed the selection limit.

### PROTECT-003 - Breaches And Defeat

Status: Must

Only enemies in the shared `Active` phase count as breaches. `Launched`, `Recovering` and
`Defeated` enemies do not. Breaching enemies count as resolved for wave progression.
An enemy still inside the zone when it becomes `Active` can breach then. Expose a breach
threshold in settings, default one. Breaches below the threshold remove the enemy.
The enemy that reaches the threshold stays visible and becomes the Game Over camera subject.
Failure takes precedence over simultaneous wave completion. Restart restores the objective, waves and crowd.

### PROTECT-004 - Finite Wave Schedule

Status: Must

Use the following editable starting composition:

| Enemy | Wave 1 | Wave 2 | Wave 3 |
| --- | ---: | ---: | ---: |
| Baseline | 14 | 16 | 20 |
| Explosive | 2 | 4 | 4 |
| Ranged | 0 | 2 | 3 |
| Dasher | 0 | 2 | 3 |
| Armored | 0 | 0 | 1 |
| Wizard | 0 | 0 | 1 |
| Total | 16 | 24 | 32 |

Spawn four enemies every three seconds. After all enemies from a wave are defeated or
have breached, wait five seconds before starting the next wave. Batch size, interval,
inter-wave delay and composition are tunable in wave assets. Clearing all three waves
without reaching the breach threshold wins. No timed-survival goal or replenishing supply
is required. Persistent Wizard zones retain their ordinary lifetime but do not delay clearance.

## Enemies And Information

Protected-point levels use PROTECT-002's objective priority instead of the ordinary pursuit
and positioning rules below. Other archetype combat and interruption rules still apply.

### ENEMY-001 — Ranged Enemy Positioning

Status: Must

The ranged enemy maintains a provisional preferred distance band from the player: it retreats when too close, approaches when too far away, and avoids unnecessary forward movement inside the band. It retains normal crowd separation and cannot use normal movement while launched, recovering, defeated, disabled, or pooled. Numerical distance and movement values are provisional.

### ENEMY-002 — Ranged Enemy Attack

Status: Must

While active, in range, and off cooldown, the ranged enemy winds up and fires one visible physical projectile toward a fire-time prediction of the player's position based on the player's current movement velocity and the projectile's configured speed. A configurable movement-lead multiplier adjusts or disables that prediction. Configurable horizontal spread prevents groups from focusing every shot on exactly one point, and configurable per-shot cooldown variation reduces synchronized group cadence. The shot does not home after launch. Entering `Launched`, `Recovering`, or `Defeated`, or becoming disabled or pooled, cancels a pending wind-up. Numerical wind-up, cooldown, movement lead, spread, damage, and cadence values are provisional.

### ENEMY-003 — Ranged Projectile Counterplay

Status: Must

The ranged projectile follows a readable arc over the crowd at a consistent configured horizontal speed and continues along the same trajectory after crossing its sampled aim point until impact or cleanup below a provisional minimum altitude. It passes through ordinary enemies without damaging, pushing, launching, or otherwise affecting them, and damages the player at most once through the normal player damage and invulnerability rules. The player avoids the shot by moving out of its fixed trajectory after it is fired. Projectile speed, arc height, minimum altitude, collision radius, damage, and lifetime are provisional.

Ground and player impacts consume the ranged projectile and produce a brief cartoony cyan splash at the contact surface. Expiry and minimum-altitude fallback cleanup do not create an impact splash.

### ENEMY-004 — Ranged Enemy Baseline Rules

Status: Must

Except for distance-keeping and its ranged attack, the ranged enemy follows the baseline ordinary-enemy health, mass, launchability, collision-chain participation, recovery, deferred defeat, pooling, and respawn rules.

### ENEMY-005 — Dasher Commitment

Status: Must

The Dasher maintains distance, stops for a readable configurable telegraph, samples and locks its direction when the dash begins, and travels without steering until its maximum distance. Solid obstructions redirect the committed dash using the solved horizontal direction, with a reflected direction if the solver stops horizontal motion. It keeps its dash speed and remaining travel distance. Player and ordinary-enemy contact does not end the dash. It then enters a readable recovery window. Dash-path enemy avoidance is one authored policy: none, between the Dasher and player, or between and behind the player.

### ENEMY-006 — Dasher Impacts

Status: Must

An intentional dash passes through enemies without damaging, knocking back, launching, or otherwise affecting them. It damages and knocks back the player at most once per dash. Player damage remains independently configurable from player knockback. Enemy contacts do not redirect or end the committed dash. Only a Dasher in the shared `Launched` phase affects and launches struck enemies.

### ENEMY-007 — Launched Dasher

Status: Must

A player punch takes priority over every Dasher phase and immediately starts a player-owned dash in the launch direction. Player-owned propagated launches also start this dash. The roll, sound, speed, distance budget, obstruction reaction, recovery and particle colors match the intentional dash. It retains the shared `Launched` lifecycle for ownership, chain credit, deferred defeat and COMBAT-015. Its swept contacts deal the configured launched-Dasher damage and knockback, launch eligible ordinary targets with inherited ownership, and preserve the dash through them. Elite and boss damage retain their existing eligibility. Enemy- and boss-owned launches retain the ordinary launch lifecycle and their existing Dasher impact rules.

### ENEMY-008 — Dasher Baseline Rules

Status: Must

Except for its authored dash and launched-impact modifiers, the Dasher follows ordinary-enemy health, damage, deferred defeat, recovery, pooling, and respawn rules.

### ENEMY-009 — Elite Crowd Support

Status: Must

While at least one non-defeated elite is active in the arena, active normal enemies cooperate with the nearest active elite to make its projectile punch easier to execute. Normal enemies with armor remaining are ineligible, including stale selections and area punch resolution. After armor breaks, ordinary eligibility applies. The closest eligible active normal enemy to the elite is always selected as its projectile regardless of spawn order or its distance from the player, and that choice is re-evaluated during setup at the elite's retarget interval. Before waiting, the projectile adjusts to the nearest sampled staging position whose path and resulting elite-to-behind-projectile approach lane are not blocked by static geometry or another non-defeated enemy. If the selected projectile is beside an obstacle, it must keep moving far enough away to provide clearance for the elite's full behind-projectile aiming position and approach lane before the elite approaches. It stops only once that lane is clear, anchoring a stable setup position; until then, the elite waits and does not consume its setup timeout. The elite then repositions behind it within punch tolerance and steers through a side waypoint whenever a direct approach would cross the target's collision clearance, avoiding premature target contact before alignment. After launching a projectile, the elite retains its attack cooldown but uses that interval to approach the next closest eligible active normal rather than resuming ordinary player chase. Other active normal enemies steer laterally out of the projectile-to-player shot corridor. Launched, recovering, defeated, disabled, and pooled enemies do not perform this support movement. With multiple active elites, each normal enemy supports the nearest elite, with entity index used only as a deterministic exact-distance tie break.

Once the Elite begins its authored Sweep Attack, it commits to the selected projectile
and launch direction. Subsequent movement, loss of alignment, setup timeout, navigation
failure, retargeting or a change between live launch/recovery phases cannot cancel that
launch. Launch the selected enemy once at the configurable original animation frame,
even outside the original punch volume. Other enemies in the optional area-punch mode
still require its normal volume and eligibility checks. Defeat, pooling and armor
protection retain their existing lifecycle rules. Wind Up Duration is the time to contact.
Keep the committed sweep pose through wind-up. Once the projectile is released, a nonlethal
hit immediately replaces the visible follow-through with Take Damage. A hit during wind-up
queues that reaction for release. The attack cooldown still begins on the scheduled step.

### ENEMY-010 — Explosive Proximity Pressure

Status: Must

An active unexploded explosive enemy inside its authored contact-attempt range continuously approaches the player even when it is not selected by the ordinary crowd-pressure limit. During pursuit it retains its configured active-enemy separation distance and weight, including per-archetype overrides. If separation prevents progress toward the player, only the closest eligible pursuing unexploded explosive may ignore separation to reach the player. Outside that range it follows normal arena-wide distribution, pressure allocation, and contact-attempt cadence. Protected-point attacker selection remains authoritative.

### ENEMY-011 — Elite Wave Crowd Replenishment

Status: Must

While at least one elite from an authored wave remains non-defeated, defeated or out-of-bounds normal enemies from that same wave return through the normal pooling lifecycle so the wave maintains its authored normal-enemy count. Elites do not replenish. Once the wave's last elite is defeated, its pooled normal enemies stop returning and the surviving normals can be defeated to complete the wave normally.

### ENEMY-012 — Baseline Crowd Enemy

Status: Must

The Baseline enemy is the default ordinary crowd body. It uses arena-wide pressure allocation, active-enemy separation, contact damage, and the shared health, launch, collision, recovery, defeat, pooling, and wave rules without an additional archetype-specific attack.

### ENEMY-013 — Explosive Detonation

Status: Must

An unexploded Explosive detonates when it collides with another enemy while either participant is `Launched`, or when it reaches the player while still `Active`. The explosion resolves immediately, deals configured damage throughout its radius, applies the configured knockback for the affected target tier, launches ordinary affected enemies through the shared launch lifecycle, may trigger other unexploded Explosives in range during the same resolution, damages and knocks back the player when in range, and defeats the exploding enemy. An Explosive can detonate only once.

Blast launches and secondary detonations inherit the triggering attack's launch ownership and chain identity. A blast triggered by a direct player launch, a propagated hit, or an earlier player-owned blast produces player-owned launches. Unlaunched proximity detonations are enemy-owned.

Lethal damage from player-triggered enemy shots, Mushroom beams, Trail sections, Wizard impact zones, and Flame Dragon fire detonates an unexploded Exploder. The blast inherits the triggering attack's player ownership and chain identity. Alien Spike's on-hit mode can also detonate on a nonlethal hit (SPIKE-003).

### ENEMY-014 - Armored Normal Enemy

Status: Must

Armored is a normal archetype available in EnemySpawnSettings and weighted/guaranteed EnemyWaveSettings entries. It starts with two armor stages, shown by the supplied model's Helmet 05 and Shield 01. The first reduction removes Helmet 05; the second removes Shield 01. There is no overhead armor UI. While stages remain, player punches connect for hit-confirmed cooldown but cause no damage, launch, stagger or push, and no trajectory preview originates from that enemy. It remains a valid aim-assist/homing target for other launched bodies. Elites cannot select or launch protected Armored enemies; special launch paths, including direct boss scattering, must not bypass armor.

A meaningful launched-enemy impact removes one stage regardless of player, elite or boss launch origin; propagated chains and launched Dashers qualify. Explosions also remove one stage. Ordinary crowd contact and all other ordinary damage do not. Both accepted shield hits briefly interrupt pursuit and cause modest recoil without entering Launched or losing health. The second hit removes Shield 01 and the enemy becomes launchable. A subsequent eligible hit uses its existing ordinary launch/damage rules. Shield hits never accumulate health damage. Preserve deferred defeat, recovery and pooling; a survivor stays unarmored after recovery and can be punched and re-punched normally.

Removed helmet and shield pieces fall away from the enemy while blinking briefly before disappearing. This is cosmetic debris; armor protection changes immediately when its stage is lost.

Count each source body once per continuous source launch against a target. A short configurable protection window suppresses additional shield loss and health damage, including after the last shield disappears. An explosive body's impact and its associated explosion count as one event against each Armored target in either order; repeated explosion evaluation cannot add another stage loss or damage outcome. Fresh spawning, pooled reuse and restart restore both stages and clear transient state.

Active Armored enemies continuously pursue the player with obstacle navigation and local separation, independently of baseline pressure slots, surround positions, wind-ups or lunge schedules. Start near baseline charging speed. Stagger suspends pursuit; launch, recovery, defeat, pooling and unavailable-player states suppress movement normally. Chase steering must preserve launch and recoil velocity. Ordinary contact damage and player pushback apply. Use `Assets/CrowdPunch/Prefabs/Enemies/Goblin Trooper Armored Variant.prefab` at its authored scale with textured Full Cel shading. Sample authored Trooper-pack Spawn, Block, damage, launch and death animations. Movement blends the existing directional jogs on the legs while retaining Giant-pack locomotion above the pelvis; while Shield 01 remains, Trooper Block overrides upper-body movement. Enable Spawn From Ground and play Spawn. Do not apply scripted tint, shake or scale changes for readability; no runtime Animator per crowd enemy.

### ENEMY-015 - Armored Introduction And Ammunition

Status: Must

Gauntlet_12 follows the Gauntlet_11 boss. Introduce one Armored with Baseline launch ammunition, then several Armored with a supporting Baseline crowd. Retain compact arena styling, navigation and space for repeated aligned shots.

An opted-in encounter supplies one Baseline when undefeated protected Armored enemies remain and no other usable ammunition remains. Broken-armor enemies count as ammunition when otherwise punchable. Respect existing bodies and pending spawns, safe placement, encounter ownership, defeat counters and cleanup. Repeat only as needed; stop when no protected enemies need support. Replacements must neither complete a wave early nor prevent its eventual completion, and must not survive restart or scene unloading.

### WIZARD-001 - Role And Baseline Rules

Status: Must

Wizard is a normal, baseline-health, medium-range area-denial archetype using
`Assets/Bud Cute Series/Prefabs/Bud.prefab` at its Inspector-authored scale (currently 3x). It has no contact attack. Normal punch damage,
launching, aim assistance, initial-direction preview, collisions, recovery, deferred death
and pooling remain available. Wizard state and tuning are explicit ECS data.
The full final accepted decisions and rejected alternatives are recorded in [Wizard](Wizard.md).

### WIZARD-002 - Casting And Positioning

Status: Must

Use cooldown -> periodic probability checks -> telegraph -> active -> cooldown. Defaults:
2s initial/post-cast/post-recovery cooldown, .5s checks, 12m engagement, 1s telegraph,
3s active duration and 4m cast radius. Cast Radius and Impact Radius are separate settings.
Chance is clamped base 15% plus proximity up to 35%
(linear from 12m to 4m) plus actual player approach velocity up to 35% (full at 4m/s).
Cooldown counts outside engagement; no line-of-sight check or cooldown randomization.
Optional Cast Whenever In Range (default off) starts telegraph as soon as cooldown is ready
and the available player is in engagement range, bypassing probability and check interval.
Committed casts continue out of range and face the player throughout. Damage/push alone
does not interrupt; launch, recovery, defeat or explicit control loss cancels the moving zone.

Dedicated movement defaults: preferred 6-9m, approach 3m/s, retreat 4m/s, acceleration and
braking 10m/s2, turn response 10. Casting defaults to stopping during both phases; alternatives
stop only in telegraph or keep moving throughout. Positioning continues during cooldown.
Normal separation remains. Reserve Wizard hazard radius during Telegraph/Active by default,
with an always-reserve option; avoid other Wizards' moving and stationary hazards. Launched
bodies ignore this avoidance. Avoidance cannot move a committed stationary caster.

### WIZARD-003 - Zone Membership And Damage

Status: Must

Cast zones follow their caster and affect the player only. Detached impact zones affect
the player when eligible under COMBAT-019, normal enemies, Elites and other Wizards. Use cylindrical XZ overlap including
target physical radius, ignoring cover and height. Exclude the source, BossParts and
puzzle/environment objects from impact-zone effects. Intact armor is immune. Exploder
impact-zone damage alone never requests detonation. Recovering enemies remain impact targets.

Every zone is an ECS entity, with per-target timing in its own DynamicBuffer. Refresh
membership each fixed simulation update using nearby spatial candidates and exact XZ tests.
Entry (including activation) hits immediately, then every .5s from that target's entry.
Exit or invalidation removes tracking; reentry hits immediately with fresh timers. Overlapping
zones stack independently. Defaults are 10 player damage, 8 enemy damage and .5s player
protection per zone, independent of ordinary/global invulnerability. Zone kills receive no
player kill/reward/chain credit. All values are configurable.

### WIZARD-004 - Force And Deferred Death

Status: Must

Modes are damage only, small outward push (default), and strong knockback. Default enemy
speeds are 3/12m/s and player speeds 2/8m/s for small/strong force. Apply on each accepted
entry/tick; at the center damage applies but force has no arbitrary direction. Small push
never launches. Strong force can launch normals; Elites only receive physical push. An
already-launched body keeps its existing launch bookkeeping while velocity changes.
New launches from an impact zone inherit its triggering launch's ownership and chain identity.
Committed Dashers take damage but keep their trajectory. Player dash grants no immunity.
Lethal launched targets retain deferred death and remain force targets, with no further HP loss.
Player-owned zone damage detonates Exploders on a lethal tick (ENEMY-013).

### WIZARD-005 - Launched Impact Zone

Status: Must

Each genuine entry into Launched grants one stationary zone on its first collision with a
non-defeated enemy, player, or BossPart. Armored and Elite targets qualify; walls/environment
and defeated cleanup bodies do not. Re-punch or redirection while already launched does not
renew this allowance, although ordinary re-punch bookkeeping still resets under COMBAT-014/015.
An active or recovering Wizard hit by a launched enemy also creates an immediate detached
zone. A given incoming enemy flight can trigger each Wizard once; a later genuine flight can
trigger it again. Launched Dasher hits use their swept gameplay collision path. If the Wizard
is already launched, its own flight allowance governs the contact.

The zone appears immediately at the Wizard's impact position projected to ground, without
telegraph, and uses its separate Impact Radius (default 4m). It copies cast-zone duration,
player damage/timing/force and visuals.
Unlike a cast zone, an impact zone also damages and pushes eligible enemies using the
existing enemy settings.
It remains independent through source recovery, recasting or death, while preserving source
immunity. Ordinary impact damage and any eligible zone entry hit both apply; global player protection
from the collision cannot suppress the zone hit or its creation. Scene exit/restart clears zones.

### WIZARD-006 - Readability And Animation

Status: Must

Use Bud's supplied FBX animations and textured Full Cel shading. Preserve the current Inspector scales;
body readability uses authored animation without scripted tint, shaking or squash effects.
Use the original supplied flight motion without smoothing, frozen leaves, redirected sway
or per-frame grounding. Give each non-spawn clip except death one constant vertical offset, preserving
its original bobbing and articulation. At the lowest point of the full cycle, the model
clears the ground by Animation Ground Clearance, default 0.1 world metres and adjustable
in Wizard Enemy Spawn Settings. During death, place each pose at that same clearance
level so the earlier death frames do not float above movement altitude. Preserve the
current model scale. Ground spawn retains
underground emergence while limiting the spawn rise to the fly-idle destination height.
Enable Spawn From Ground and use `Spawn to Ground Idle`, ending at the first fly-idle pose
without an additional takeoff. Spawn must never rise above its destination flight altitude.
Apply the configured clearance gradually during emergence and blend into active flight
without a height snap. Normal post-launch recovery may still use `Ground Idle to Fly Idle`.
Use `Fly Idle`, `Fly Forward In Place`, `Fly Take Damage`, `Fly Spin Attack` for launched
presentation and `Fly Die` for defeat. Loop `Fly Projectile Upward` continuously through
telegraph and active casting, interrupting for launch/recovery. Root motion stays disabled
and ECS movement remains authoritative. The area attack resembles a green-gold spore cloud
with drifting pollen, a soft warning and a denser active cloud. Player-owned impact zones use
Player Owned Projectile Tint on the mist, pollen, ground disc and ring. Preserve a readable full-radius
ground disc and clear ring; overlapping ground zones blend additively. Cloud decoration stays
inside the damage footprint and does not obscure crowd silhouettes.
No new HUD or normal-enemy health bars.

### WIZARD-007 - Waves And Gauntlet_17

Status: Must

Append a compact Wizard introduction without extra hazards: wave one is 6 Baselines + 1 Wizard;
wave two is 12 Baselines + 2 Wizards. Wait for every enemy and persistent zone before advancing.
Wizards do not replenish.

Expose reusable wave options, disabled by default: ensure a Baseline is available while a
Wizard remains; wait for persistent hazards before advancing; maximum live Wizards (unlimited
default). Live Active/Launched/Recovering Baselines count as ammunition. Delayed replacements
use ordinary safe placement and wave ownership/counting, cancel if the last Wizard dies before
spawn, and remain if already spawned. Weighted Wizard rolls at cap reroll eligible other
weighted archetypes without delaying/skipping the spawn. Gauntlet_17 enables both safeguards
and uses fixed authored Wizard counts. Later waves can use Wizard as an ordinary weighted type.

### TRAIL-001 - Circling Crowd Weapon

Status: Must

Trail is a standard enemy with Baseline health. It circles the player at medium distance and periodically reverses direction. It has no normal contact attack. Ordinary punches, dash-punches, launching, propagation, recovery, aim assistance and trajectory previews remain available.

### TRAIL-002 - Persistent Ground Sections

Status: Must

Only moving Active or Launched Trail enemies produce sections. Stationary, Recovering and Defeated enemies produce none. Launched trails project onto ground beneath the flight path. Sections activate immediately, expire independently after a fixed lifetime, and retain their original damage, immunity and ownership through source launch, recovery, death or pooling. Pooled lifetimes have distinct source identities. Restart and scene exit clear trails and damage tracking.

### TRAIL-003 - Damage And Timing

Status: Must

Trail overlap uses XZ distance and target radius, ignoring target height. Trail deals damage only, without push, slow or launch. First eligible contact damages immediately; continued contact ticks at the configured interval. Every target shares one cooldown per source lifetime across all sections, including normal and launched sections. Exit/reentry retains that cooldown; overlapping sections cannot multiply damage. Different sources stack independently. Player protection is trail-specific; ordinary invulnerability and dash do not block trail damage. Player-owned sections follow COMBAT-019.

### TRAIL-004 - Eligibility And Credit

Status: Must

Intact armor is immune; elites receive damage. Boss parts and puzzle/environment objects are unaffected. Lethal player-owned Trail damage detonates Exploders (ENEMY-013). Other eligible targets take ordinary damage with the shared launched deferred-defeat rules. Player-owned launched sections receive player kill and chain-reward credit; normal and enemy-owned launched sections receive none.

### TRAIL-005 - Configurable Alternatives

Status: Must

A dedicated settings asset exposes enemy damage from launched sections only or both section types (default both); source immunity to own sections only, all trails of this enemy type, or none (default own only); and no avoidance or avoidance of damaging trails (default avoidance). Launched enemies and committed Dashers ignore avoidance. Existing obstacle navigation remains relevant. Normal and launched width, lifetime and damage are separate settings. Damage interval, player protection, circling distance, movement speeds and reversal interval are tunable. Starting numeric values are delegated implementation/playtest tuning.

### TRAIL-006 - Readability

Status: Must

Both trail types share one visual style, show the full damaging width and fade toward expiry. Use Player Owned Projectile Tint on the fill and rim of sections emitted during a player-owned launch. Other sections use their authored normal or launch color. Use `Assets/Squid Baby Cute Series/Prefabs/Squid Baby White.prefab` at its authored scale, with animations from that pack's FBX folder and the established Full Cel shading. Use authored animations for movement, damage, launch, recovery and defeat instead of scripted body tint, shaking or scale changes. Enable Spawn From Ground and use the supplied Spawn animation (model amendment requested 2026-10-25). Keep every animated pose, including Spawn, at least a configurable 0.1 metres above the ground at the current model scale, using visual translation only (clearance amendment requested 2026-10-25). Animation choices remain delegated. Add no individual normal-enemy health bars or other HUD elements.

Keep the Trail enemy's ground shadow visible over its trail.

### TRAIL-007 - Gauntlet_19

Status: Must

Append one open compact arena as Gauntlet_19 after Hold the Line. Its editable finite waves contain six Baselines plus one Trail, then twelve Baselines plus two Trails. No Baseline replenishment occurs. Once all enemies are defeated, remove remaining trails and their damage tracking immediately. Trails do not delay wave advancement or final completion. Sections otherwise retain their independent lifetimes under TRAIL-002.

### INFO-001 — No Persistent Normal-Enemy UI

Status: Must

Do not attach persistent health bars, names, targeting markers, or other persistent UI to normal enemies. Armored communicates remaining armor through removable helmet/shield equipment and never shows a health bar or armor indicator. Other normal enemies may show a temporary health bar for one second after receiving damage; another damaging hit refreshes that interval.

### INFO-002 — Minimal HUD

Status: Must

Keep the HUD to information needed for immediate decisions. Prefer world animation, silhouette, color, motion, and effects over additional HUD elements. Teach encounters through in-world cues. Omit tutorials, opening gameplay hints, objective names and enemy names from player-facing UI. Menus retain button prompts for navigation.

### INFO-003 — Elite Exception

Status: May

Elites and bosses may display dedicated UI when the information cannot be communicated reliably in-world.

### INFO-004 — Threat Readability

Status: Must

Enemy types and dangerous states must remain distinguishable at crowd scale without requiring the player to inspect individual units.

Enemies in `Active` or `Recovering` face the player's current horizontal position, independently of movement direction. During a Baseline contact charge, face actual horizontal movement instead; when stationary, use movement intent or the committed charge direction. This facing does not steer the charge. While `Launched`, they use the Flying animation and face their current movement direction, including changes during flight. Launch ends with the Falling Flat Impact animation, including when defeat was deferred until launch ended. Facing does not steer committed dash movement or launched velocity. `Defeated` retains its existing rotation behavior.

Entering `Launched` does not change an enemy's archetype body color. Launch readability comes from movement, the Flying animation, and existing silhouette behavior. Other authored feedback, including damage flashes, attack telegraphs and recovery dimming, remains profile-specific.

The Dasher uses `Assets/Goblin Trooper Giant Evolution Modular Pack Cute Series/Goblin Minion Cute Series/Prefabs/Goblin Minion.prefab`
and authored animations from that pack's `FBX` folder. Loop Roll Forward In Place during dash
preparation, increasing playback speed through the charge, and retain that increased speed
and continuous roll phase throughout the committed dash. Animation does not change gameplay timing or distance.
Use the supplied locomotion, damage, recovery and defeat animations for readability
with stable textured Full Cel shading. Preserve the prefab's authored scale; scripts
must not resize, stretch, shake or recolor its body for phase feedback, including the shared
launch body snap. Use cream cartoon dust puffs and white speed accents during preparation
and dash, building emission through the charge. Dash commitment,
contacts, launch and recovery gameplay retain ENEMY-005..008.

The Baseline uses `Assets/CrowdPunch/Prefabs/Enemies/Goblin Trooper Variant.prefab`
and authored clips from the Goblin Trooper Modular Pack animation folder. Its walk/run,
charge running, damage, flight, landing, recovery and defeat are communicated
through sampled animation with a stable textured Full Cel appearance. Do not add runtime
body tint pulses, hit flashes, idle bobbing or procedural squash/shake to this model.
The mace is visual equipment; contact damage and launch physics retain their existing rules.
Baseline charge preparation uses idle with no wind-up or attack pose. During the charge,
loop the supplied Run Forward In Place on the whole body; bypass the directional jog-leg
layer until the charge ends. Keep the existing charge timing and contact-damage rules.
For both Goblin Baseline and Ranged, Launched holds Jump In Place at original source
frame 6 (zero-based; 0.2 seconds at 30 fps). Rotate the visual 90 degrees top-forward
around the physics owner's centre so the head points along the current launch direction.
Hold the pose for the entire launch, including repunches; body and equipment stay aligned.
Owner yaw still follows actual horizontal velocity. Keep physics, collision, launch duration
and landing/recovery rules unchanged. Die supplies landing/defeat and reverse-rise poses
because the pack has no dedicated Falling Flat Impact or get-up clip.

The Ranged enemy uses `Assets/CrowdPunch/Prefabs/Enemies/Goblin Trooper Wizard Variant.prefab`
with the same Goblin animation folder and stable textured Full Cel treatment. Use Cut Attack
for ranged anticipation and projectile release, with authored damage, flight, landing,
recovery and defeat poses instead of runtime tint changes or procedural shake/deformation.
Its equipment is visual; ranged projectile and shared physics rules remain authoritative.
Preserve the model scale authored in the supplied prefab; do not fit it to a scripted
target size or stretch its proportions at spawn. Ranged settings expose Projectile Launch
Frame in the original Cut Attack frame range (zero-based). Wind Up Duration remains time
until the shot; retime anticipation to reach the selected frame when the projectile fires,
then play the rest of the authored clip once.

For both Goblin Baseline and Ranged enemies, active movement blends the directional jog
clips in `Assets/CrowdPunch/Animation/` on the legs only. Retain the original Goblin upper
body animation, including attacks while moving. Blend movement relative to facing, so
retreat and strafing use the appropriate leg motion. Spawn, flight, landing, recovery and
defeat keep their original full-body poses. Preserve authored model scale and gameplay movement.

The Elite uses `Assets/CrowdPunch/Prefabs/Enemies/Goblin Giant Elite Variant.prefab`
and clips from `Assets/Goblin Trooper Giant Evolution Modular Pack Cute Series/Goblin Giant Modular Pack Cute Series/Animations`.
Use Sweep Attack for launching enemies and Spawn for ground emergence. Preserve every
authored transform scale and the supplied textures with Full Cel shading. Use the pack's
idle, locomotion, damage, Die and reverse-Die recovery poses instead of procedural
recoloring, flashing, bobbing, shaking or squash. Blend the existing directional jogs
on the legs while retaining the original upper-body pose. Ground spawn, recovery and
defeat retain full-body animation. On defeat, play the entire Die clip from its first
frame through its final pose before hiding the Elite or showing level results.
Expose Enemy Launch Frame in Elite spawn settings
as a zero-based original Sweep Attack frame (ENEMY-009).

During Elite setup/repositioning, directional leg motion and gait cadence follow actual
resolved horizontal movement relative to current facing, including slow adjustments and
braking. Requested movement alone must not leave a moving Elite with idle or wrongly
directed legs, or make a blocked Elite jog in place. Preserve the supplied upper-body
animation, prefab scale and gameplay movement.

While turning in place, the Elite uses the player's shared Left Turn and Right Turn clips
on its lower body. Filter small aim changes, blend into footwork gradually and return
promptly when turning stops. Keep the authored upper body and equipment independent;
committed Sweep, hit reactions, spawning, launch, recovery, pooling and defeat retain priority.

### INFO-005 — Trajectory Scope

Status: Must

Dotted mode is the only supported player-facing aim indication. Keep the
first-contact rendering cutoff. Show only directly punched enemies. Under the
arcade flight amendment the ordinary first leg can stop forecasting at the
handoff to dynamic physics. Further estimates are advisory. A no-contact path
stops at its displayed budget endpoint. Preserve specialized forecasts for
projectiles, dash movement, objectives and protected contacts.

### INFO-006 - Enemy Spawn Warning

Status: Must

Before an enemy spawns or respawns, show a visible indication at its intended world-space
spawn location. The enemy appears at the indicated location after the warning. Keep this
feedback in the arena without adding HUD elements. Warning duration and appearance are
prototype tuning.

The indication should read as something digging up from below the ground: disturbed soil
heaves and cracks, with tossed dirt clods and small dust puffs in the established cartoony
Full Cel style (presentation direction requested 2026-10-27).

An enemy profile may opt into Spawn From Ground when its model has a configured spawn
animation. After the normal warning and safe-placement checks, place the physics body on
the arena floor at the reserved XZ coordinates and play the authored emergence once.
Normal movement and contact attacks wait for that animation; ordinary punch/launch rules
can interrupt it. Repeat on respawn/restart. Profiles without the option or a supported
clip keep the existing drop from spawn height. Enable this option for the Goblin Baseline,
Ranged Wizard, Goblin Minion Dasher and Goblin Giant Elite using their supplied Spawn clips. Motion below the floor belongs to the visual pose; the
physics body stays grounded (COMBAT-018).

### INFO-007 - Boss Health Placement

Status: Must

Every boss displays one long, thin health bar in the upper center of the screen, matching the final boss's size and top margin. The bar uses a red fill over the same dark, translucent background as the player's health bar and has no text. Boss health bars do not follow bosses above their heads. Hide the bar on defeat, encounter exit, pause and failure/completion screens. Elite and normal-enemy health presentation remains unchanged. This placement supersedes earlier elite-style boss-bar references (requested 2026-10-27).

## Progression And Weapons

### PROGRESSION-001 — Mechanics Before Modifiers

Status: Must

Progression must not withhold the game's fundamental crowd-manipulation mechanics merely to create unlocks.

### PROGRESSION-002 — Preserve Core Readability

Status: Must

Upgrades may change tactical possibilities, but must not obscure the connection between player input, launched target, physical collision, and resulting effect.

### WEAPON-001 — Weapon Simplicity

Status: Must

Weapons should remain easier to understand than the crowd combinations they enable. Avoid separate elaborate combo trees per weapon.

### WEAPON-002 — Weapon Permanence

Status: Unresolved

Whether weapons are permanent possessions, temporary run pickups, replace one another, or use another acquisition model is intentionally undecided. See `OpenQuestions.md`.

## The Gatekeeper

### BOSS-001 - Crowd-Mediated Head Damage

Status: Must

The boss consists of a head weak spot and two detached hands. Only player-owned launched enemy bodies, including propagated player launch chains, can damage the head. Direct punches, ordinary contact, ranged projectiles and explosion splash cannot. Each accepted hit starts configurable, clearly visible brief invulnerability while collision remains active. Suppress duplicate and sustained-contact damage within a source launch. The boss never enters the ordinary launch lifecycle. Openings emerge from physical shielding and hand behaviour, without scheduled vulnerability windows.

In the Gatekeeper battles at campaign levels 40 and 80, player punch aim assistance prioritizes the living head within its configured acquisition range and cone. Its own hands do not obstruct head selection or retention; they still physically intercept launched bodies. Keep the normal release cone, target-switch delay, solid-wall obstruction and disabled-assistance behavior (PLAYER-004).

### BOSS-002 - Physical Hands And Committed Attacks

Status: Must

Hands physically intercept bodies, ignore player punches and cannot be permanently destroyed. Eligible launched impacts can briefly stagger them, with configurable duration and repeat protection plus clear blocked/stagger feedback. Ground slam, straight lunging punch and broad sweep each have readable anticipation, committed active movement with locked targeting, and recovery. One coordinated state owns each hand's motion; stagger and transitions cleanly cancel hitboxes. Recovery must permit deliberate shots with the current punch cooldown.

Each attack aims at the player's position sampled when its anticipation begins, including positions near the arena edge or behind the head. Moving after that commitment remains the player's way to dodge. Attack footprints and travel speed should make the hands a meaningful threat without removing readable anticipation or recovery.

### BOSS-003 - Boss Launch Ownership

Status: Must

Active hand strikes physically scatter ordinary enemies. Boss-generated launches and their descendants cannot damage the head. An active strike deliberately takes ownership of an already-launched body. Resolve incoming stagger eligibility before that ownership change; passive shielding must not erase it. A fresh player punch reclaims the body with a new player-owned launch. Preserve elite and ordinary ownership behaviour. Do not prevent self-damage by disabling hand-crowd physics or head collision.

### BOSS-004 - Three Stages

Status: Must

Use configurable thresholds initially near two-thirds and one-third health. Stage 1 alternates telegraphed attacks with a mostly exposed head. Stage 2 assigns one shielding hand and one attacker, with predictable role changes. Stage 3 coordinates hand sequences and more active shielding, retaining clear recovery and reaction time. Difficulty grows mainly through coordination, with modest configurable timing changes. Transitions occur once and cancel attacks visibly. A threshold-crossing hit clamps health at that threshold, discards overflow, and starts a protected transition; further hits cannot skip the next stage.

### BOSS-005 - Perimeter Movement And Reachability

Status: Must

Gauntlet 11 uses a round court with the same nature-kit terrain as the preceding gauntlets. A closed perimeter prevents the player from moving behind the boss, while the head remains exposed to launched enemies from inside the court. Use a configurable perimeter route or authored edge positions. Keep all parts in valid encounter bounds, move smoothly through corners, and coordinate travel with attacks so movement preserves promised recovery openings. The physical weak spot intersects existing ground-plane body trajectories. Preserve the normal camera and readable court. Moving hands are not baked navigation obstacles and do not trigger per-frame navigation-grid rebuilds.

### BOSS-006 - Bounded Supporting Crowd

Status: Must

EnemyWaveSettings owns supporting composition, population and replenishment using existing ordinary profiles. Defaults are mostly Baseline and at most one living non-Baseline ordinary enemy. Maintain a bounded supply of launchable bodies through pooling and safe placement without special duplication. Replenishment stops on boss defeat; surviving supporting enemies need not be cleared. Ordinary gauntlet wave behaviour remains unchanged.

### BOSS-007 - Eleventh Gauntlet And Lifecycle

Status: Must

The complete encounter is gauntlet 11 after the existing ten. Gauntlet 10 advances to it; head defeat completes that gauntlet once and advances to Gauntlet_12 through the existing sequence. Completing Gauntlet_12 uses normal final-level completion until further levels are authored. Supporting wave completion cannot win early. Build configuration, sequence, display names and selection include the boss. Restart, death/retry, selection, unloading and replay reset or remove parts, attacks, ownership, replenishment, feedback and completion while preserving existing player reset conventions.

### BOSS-008 - Presentation And Configuration

Status: Must

Use `Assets/Polygonal Magma/Prefabs/Polygonal Magma Orange.prefab` for the Gatekeeper, preserving the supplied asset. Use its authored animations from `Assets/Polygonal Magma/FBX` for movement, attacks, stagger, transitions and defeat. Preserve the model's proportions and reserve runtime material tint for the staggered hand. The affected hand takes on a gray stone tint for the duration of its stagger and recovers its normal color when that state ends. Override `RigLArm1` and `RigRArm1` movement to follow the existing independent physical hands; remove the primitive sphere-hand visuals. Match the previous head and hand footprints and use the established Full Cel shading with the supplied orange texture. Use one upper-center boss health bar per INFO-007, without hand bars, phase markers or additional boss HUD. Reuse proportionate combat feedback and readable world telegraphs. A dedicated baked ScriptableObject owns boss health, invulnerability, thresholds, movement, attacks, telegraphs, recovery, shielding and stagger; crowd tuning stays in wave settings.

Keep the rig hands fitted to their original damage footprints when the model scale changes, and keep animated hand geometry above the arena ground throughout movement and attack poses.

Fist size is constant and manually adjustable, with no automatic growth during attacks. Keep the complete animated hands inside the level barrier during attack travel; boundary clearance must respect the chosen visual size. Preserve existing attack markers and damage areas.

### BOSS-009 - Encounter Duration

Status: Should

Target approximately 2-3 minutes through tuning and playtesting, without a forced timer.

## MVP

### MVP-001 — Map

Status: Must

A fixed sequence of small, closed gauntlet levels including the boss and continuing afterward. The MVP does not require open levels, branching routes, or seamless traversal between gauntlets.

### MVP-002 — Boss

Status: Must

One complete boss encounter that proves crowd-mediated boss interaction.

### MVP-003 — Enemy Roster

Status: Must

Seven standard enemy types: Baseline, Explosive, Ranged, Dasher, Armored, Wizard, and Trail. Elite enemies are an additional special encounter layer and do not count toward the seven standard enemy types. Their distribution across gauntlets remains encounter-pacing and tuning work.

### MVP-004 — Weapons

Status: Must

Two weapons. Their exact identities and acquisition model remain unresolved.

### MVP-005 — Complete Run

Status: Must

The MVP must support a start-through-boss-and-later-gauntlets-to-win-or-loss run rather than only a combat sandbox.

## The Archmage (Agreed 2026-10-07)

### CHICKEN-001 - Three-Stage Shot And Rush Cycle

Status: Must

The fleeing Chicken uses a stationary wind-up that tracks the player until release. Each shot
immediately commits a reachable rush away with a strong sideways offset, followed by a brief pause.
While moving, the boss faces the player's current position independently of its committed travel
direction; directional jog legs supply backward and sideways movement. While standing, keep
facing the current player position. During idle pauses use the supplied Turn Left/Turn Right
animations on the legs only, with the pelvis, upper body and equipment continuing Idle. Return
the legs to Idle after the turn step; active casting and firing animations keep priority over idle
turning.
Stage one defaults to one shot, rush, pause; stage two to shot, rush, second shot from the new
position, rush, pause; stage three to paired shots with faster rushes and shorter pauses. Single
and paired patterns remain configurable per stage. Pair spacing must allow normal punch cooldown.
Do not add rush warnings or destination markers.

### CHICKEN-002 - Proximity, Solidity And Recovery

Status: Must

Expose finish-pause and interrupt-pause-and-cast responses, defaulting to interrupt and cast.
When the player gets close during a pause, the boss plays the full supplied Cast Spell animation
while remaining stationary. Contact during the cast damages and pushes the player away using
normal player damage protection. At animation end, teleport the boss to the point farthest from
the player's current position inside the open rectangular arena, inset by the boss collider radius
and wall clearance, then resume its attack cycle. The teleport path does not damage the player.
Proximity never cancels a committed wind-up or shot. The solid boss also damages the player during
rushes and pushes crowd bodies aside without dealing damage or initiating launches. Accepted
damage briefly staggers it, interrupts rushes or casting, cancels pending shots/teleport, starts
temporary damage invulnerability, and begins a fresh attack cycle after recovery.

### CHICKEN-003 - Punchable Bouncing Projectiles

Status: Must

Only orbs fired by the Chicken boss, encountered on Campaign 30 and 70, can be redirected by a
player punch. Orbs travel at a fixed punchable height with a committed firing direction. Expose fire-time
position aim (default) and movement-leading aim. Walls reflect velocity while preserving speed.
A configurable bounce limit and lifetime remove shots. Punches use the existing volume, dash-punch
eligibility, hit-confirmed cooldown, assisted target selection and contact spacing (PLAYER-012). A punch replaces velocity with
a configurable return speed, resets lifetime and bounce count and begins a fresh launch. Returned
shots home using existing launch homing; the first wall bounce clears the lock until another punch.
Use the selected punch indication for shots in the punch volume: the existing short
initial-direction arrow, or a dotted forecast of the returned projectile in dotted mode
(2026-11-03). The dotted forecast includes return speed, limited homing, pass-through enemy
contacts, wall reflections and lifetime/bounce limits, and ends at predicted player or
returned-boss contact. Reuse dot styling, contact accents and forecast budgets from PLAYER-003.
Projectile forecasts remain advisory; they do not use the enemy body's authoritative path motor.

### CHICKEN-004 - Projectile Contacts And Persistent Player Danger

Status: Must

Before and after redirection, shots damage and launch ordinary enemies and continue through them.
Each enemy can be hit once per projectile launch. Preserve armor and launch eligibility rules.
A returned orb that deals lethal damage to an unexploded Exploder triggers its blast. The blast
inherits player ownership and the redirecting punch's chain identity (ENEMY-013).
Projectiles follow COMBAT-019. Launched-body chains remain dangerous to the player under COMBAT-015.
Eligible player contact consumes a shot even when player protection rejects damage. A returned shot is
consumed on boss contact whether or not boss invulnerability permits damage.

After a launched enemy physically strikes the Chicken, deflect any player-bound rebound
sideways away from the boss, preserving solver speed and vertical motion. Clear its boss
homing lock so it cannot steer straight back into the boss. Already-safe rebounds stay intact;
launched bodies remain dangerous to the player through subsequent physical interactions.

### CHICKEN-005 - Boss Damage Eligibility And Combined Exploder Hits

Status: Must

Returned shots and player-owned launched-enemy impacts, including their propagated chains, can
damage the Chicken. Direct punches, untouched boss shots and boss-owned body impacts/chains cannot.
Any nearby explosion can damage it, including unlaunched and boss-owned Exploders. An Exploder body
impact and its associated blast count as one combined hit using the higher eligible damage value.
When eligible hits reach a vulnerable Chicken in the same fixed step, resolve returned shots
before body impacts and blasts.
Consume protected contacts to prevent delayed repeat hits from sustained contact.

### CHICKEN-006 - Encounter And Lifecycle

Status: Must

Append one introductory level after the current progression, selecting the next available number.
Use an open arena with a solid perimeter and no interior obstacles, plus a small replenishing
Baseline crowd. Population and composition belong in existing wave settings. Boss defeat immediately
completes the encounter, stops replenishment and clears its projectiles, without survivor cleanup.
Restart restores the boss, population, projectiles, timers and hit histories.

### CHICKEN-007 - Configuration And Presentation

Status: Must

Use `Assets/CrowdPunch/Prefabs/Enemies/Goblin Giant Wizard Variant.prefab` at its authored scale,
with animations from the Goblin Giant Modular Pack Cute Series animation folder and Full Cel shading.
Use blended directional jogs from `Assets/CrowdPunch/Animation/` on the legs while retaining the
pack animation on the upper body. Fire with Sweep Attack and expose its zero-based projectile
release frame in the dedicated settings. Standing turns use the same Left Turn and Right Turn
clips as the player, retargeted to the Chicken rig and applied only to its lower body.
Use authored animation for boss feedback rather than
scripted tint, shaking or squash. Ranged-enemy and boss projectiles share an arcane visual family
to match their wizard models: compact cyan comets for ranged enemies, larger violet/gold orbiting
orbs for this boss. A returned boss orb gains the configured player-owned projectile tint and follows COMBAT-019.
Use the upper-center health bar from INFO-007. A dedicated boss settings asset exposes health/damage, stage
thresholds/patterns, wind-up/spacing/pauses, rush/proximity, stagger/protection and projectile tuning.
Initial numbers, arena size and minor model presentation are delegated to implementation/playtesting.

### CHICKEN-008 - Duration Target

Status: Should

Target a roughly 2-3 minute fight through balance tuning, without a forced fight timer.

## The Wrecking Ball (Agreed 2026-10-07)

### ROLL-001 - Committed Vulnerability Cycle

Status: Must

Cycle through vulnerable pause, vulnerable player-tracking wind-up, and protected roll.
Lock direction at roll start; do not steer between wall/obstacle redirects. Redirect immediately
without another wind-up. Surviving damage never changes the current action or timer.
Direct punches neither damage nor launch the boss; rolling rejects body and explosion damage.
Accepted damage grants brief visible protection. A body damages once per launch; re-punch renews eligibility.

### ROLL-002 - Stages And Duration

Status: Must

Use three health stages with increasing speed and shorter pauses. Clamp damage at each stage
threshold and discard overflow. Stage changes preserve the committed action and timer; new tuning
applies next cycle. Target roughly 2-3 minutes through tuning without enforcing a fight timer.

### ROLL-003 - Configurable Modes

Status: Must

Expose physical reflection or collision-time re-aim (default re-aim); fixed-duration or bounce-count
roll ending with maximum-duration safeguard (default duration); Player-owned-only or any launched
body/chain eligibility (default Player-only); rolling-only or all-living-state player contact danger
(default rolling-only); every-living-state or vulnerable-state-only aim/homing targeting (default
every living state); and rolling-direction or outward crowd launch (default rolling direction).

### ROLL-004 - Crowd And Physical Contacts

Status: Must

Rolling contact damages and launches ordinary enemies, starting fresh Boss-owned launches even
for already-launched bodies. Player punches reclaim ownership. Passive contacts preserve ownership.
All launched bodies/chains remain dangerous to the player (COMBAT-015). Protected Armored bodies
receive pushback without shield/health loss; Elites receive damage/pushback without normal launch.
Reuse boss sideways rebound handling in every state, preserving solver speed and vertical motion
and clearing homing toward the contacted boss. Stationary contact remains solid and harmless by default.

### ROLL-005 - Explosions And Combined Hits

Status: Must

Vulnerable states accept explosions from any source, including unlaunched and Boss-owned Exploders.
An Exploder body impact and its associated blast count as one combined hit using existing maximum-damage
resolution. Protection and per-source launch/lifetime history prevent duplicate damage.

### ROLL-006 - Gauntlet_21 And Lifecycle

Status: Must

Add exactly Gauntlet_21 after Chicken Run. Use an enclosed arena with a few well-spaced solid interior
obstacles, broad lanes and a small bounded replenishing Baseline crowd. Boss defeat completes immediately
and stops replenishment; surviving support needs no cleanup. Retry, restart, selection and unloading
reset or remove boss timers/state/history, supporting crowd and completion state.

### ROLL-007 - Assets, Settings And Presentation

Status: Must

Use `Assets/Spike Cute Series/Prefabs/Spike.prefab` with a constant uniform authoring scale fitted to the existing hitbox footprint (visual revision 2026-10-24). Preserve its proportions. Use the supplied FBX animations for state readability, including Hide and Spin Attack In Place during rolling, without runtime tint, shake, squash or model resizing. A dedicated boss asset owns
health, thresholds, protection, wind-up/pause/roll timing, bounce limits, speed, contact damage,
launch/push and presentation tuning. Composition/replenishment remain wave-owned. Use one upper-center
boss health bar per INFO-007 without vulnerability countdown. Distinguish pause, wind-up, rolling and temporary
hit protection. Numbers, layout and minor presentation are delegated.

## The Ironclad (Agreed 2026-10-08)

### PILLAR-001 - Continuous Pursuit And Pillar-Only Defeat

Status: Must

Dino repeats normal chase, a brief shield-first brace while still chasing normally, and a speed burst
that continues steering with slower turning. Three health stages increase chase speed and
shorten chase intervals. Only falling pillars damage him; punches, launched bodies,
explosions and other attacks cannot damage or launch him. Each successful pillar contributes
one hit and briefly staggers him, cancelling a burst. Another pillar may hit during stagger
and refresh it. Required successful hits are configurable from 1 to 3, default 3.
Normal chase, warning and burst contact damage the player with a configurable cooldown.
Boss crowd contacts push without damage or starting launches.

### PILLAR-002 - Player-Owned Body Trigger And Solidity

Status: Must

Exactly three pillars begin upright and solid to everyone. One Player-owned launched-enemy
impact, including a propagated Player-owned chain, topples a pillar. Direct punches,
explosions alone and non-Player launches cannot topple it. The triggering body continues
through with its launch retained. Solid blocking ends when falling begins; falling and
fallen pillars never trap characters. Dino navigates around upright pillars.

### PILLAR-003 - Locked Direction And Moving Contacts

Status: Must

Expose incoming enemy travel direction and toward-boss fall modes, default toward boss.
Lock the direction at impact using the boss position at that moment. The rotating pillar
shape detects contact during its fall; each target receives at most one hit per fall.
Falling pillars damage the boss, player and ordinary enemies. Communicate direction through
the falling animation alone; do not add a ground marker.

### PILLAR-004 - Configurable Ordinary Impact Response

Status: Must

Expose damage-and-push without starting a launch (default), and damage-and-launch for
launchable ordinary enemies while pushing the player. Pillar-created launches and their
propagated chains are Environment-owned and cannot topple other pillars. Preserve established
launch resistance, armor and deferred-defeat rules. All launched bodies remain dangerous to
the player under COMBAT-015.

### PILLAR-005 - Consumption And Safe Regeneration

Status: Must

A successful boss hit permanently consumes that pillar. A missed pillar's fallen visual
disappears, then it regenerates after a configurable few-second delay. Regeneration waits
while the player or boss occupies its upright space and pushes ordinary enemies aside
without damage or initiating launches. Restore solid blocking only when the space is clear.

### PILLAR-006 - Targeting, Assets And Lifecycle

Status: Must

Upright pillars participate in existing launch aim assistance, homing and short trajectory
previews. Exclude the immune boss and unavailable pillars from targeting. Use
`Assets/CrowdPunch/Prefabs/Enemies/Goblin Giant Armored Variant.prefab` at its authored scale,
with the Giant pack's authored animations and directional jog legs from `Assets/CrowdPunch/Animation/`.
Keep Block through the pre-dash brace and burst. Forward steps use the armored Giant's
own running stride, with cadence driven by travel speed. Use animation cues instead of boss color flashes or scripted
shaking/squash/stretch. Preserve the source palette with Full Cel shading. Standing turns use
the player's shared Left Turn and Right Turn clips on the lower body, with the same small-turn
filtering and entry/exit treatment as the player and Chicken. Preserve the authored upper body,
equipment, movement, warning timing, stagger and defeat poses. Retain one existing
upper-center boss health bar per INFO-007. Show readable warning, burst, stagger, pillar
impact and regeneration feedback in-world. The dash kicks up cartoon dust and shows speed
streaks along Dino's flanks. A dedicated settings asset owns stage movement,
turning, cycle/stagger/contact timing, pillar geometry/fall/regeneration and damage/push/launch
strengths. General crowd composition and replenishment remain in existing wave settings.
The boss settings additionally expose the number of replenishing Baselines around
each unconsumed pillar, default two per pillar. These enemies use ordinary crowd movement,
separation, chase pressure and contact attacks freely within `pillarCrowdRadius`; do not
pin them to fixed standing slots. Limit normal movement to that local area. Launched bodies
retain normal physics and return after recovery; defeated local bodies respawn nearby through
safe placement. Missed pillars retain their local crowd while waiting to regenerate.
A successful pillar releases its survivors to normal crowd behavior and stops their local
replenishment. Boss defeat, retry and unloading also apply to this extra crowd.

Append exactly Gauntlet_22 after Rolling Blob: an enclosed otherwise open arena, three spaced
pillars and a small replenishing Baseline crowd. Boss defeat completes immediately and stops
replenishment; supporting survivors need not be defeated. Retry/restart restores boss,
pillars, crowd, timers, histories and completion. Unloading removes encounter-owned state
and effects. Numerical balance, layout, pillar visuals, clips, colors and collision safeguards
are delegated to implementation; no additional encounter mechanics are authorized.

## Ground Hazards (Agreed 2026-10-09)

### GROUND-001 - Fixed Shapes And Activation

Status: Must

Support fixed rectangle and circle patches, each authored as always active or periodic.
Periodic patches repeat inactive -> warning -> active. Inactive and warning phases deal
no damage. Each patch has its own durations and starting offset; every wave start and
retry resets cycles to their authored offsets. Expose damage, interval, dimensions,
inactive/warning/active durations and offset as editable tuning. Initial numbers are delegated.

### GROUND-002 - Horizontal Damage Only

Status: Must

Active patches damage the player and living Active, Launched and Recovering enemies by
horizontal overlap, ignoring height. Damage causes no slow, push, launch or trajectory
change. Launched lethal victims retain the shared deferred-defeat behavior (COMBAT-011).

### GROUND-003 - Shared Victim Cooldown And Player Protection

Status: Must

First eligible contact hits immediately, followed by the configured damage interval.
All ground patches share one cooldown per victim. Overlaps, exit/reentry, switching
patches and activation cycles cannot bypass an unexpired cooldown. Player dash and
ordinary hit invulnerability do not prevent hazard damage.

### GROUND-004 - Armor, Exploders And Kill Credit

Status: Must

Intact enemy armor prevents health damage and armor-stage loss. Armored enemies still
avoid patches. Hazard kills never trigger Exploder explosions. Lethal hazard damage
receives player chain credit only when the victim is currently in a Player-owned launch;
otherwise it receives environmental credit. Preserve established launch ownership.

### GROUND-005 - Voluntary Routing And Configurable Fallback

Status: Must

Enemies route around hazardous areas and try to leave when caught inside. Avoidance
changes voluntary movement only; launches and physical collisions can force bodies
into danger. Committed attacks, including Dasher charges and melee lunges already
underway, finish normally without avoidance. Launched bodies retain existing physics.
Expose Active-only avoidance (default) or Warning-and-Active avoidance, and Wait Safely
(default) or Cross As Last Resort when no safe route exists. Local repulsion alone does
not satisfy route finding.

### GROUND-006 - Safe Spawning And Lifecycle

Status: Must

Spawn enemies outside warning and active patches, regardless of avoidance policy.
Permanent patches leave safe routes and usable spawn space. Retry/restart and scene
unloading reset or remove encounter cycles, shared damage clocks and cached hazard routes.

### GROUND-007 - Gauntlet_23 And Presentation

Status: Must

Append exactly one compact Gauntlet_23 after Dino Pillars. Wave one introduces always-active
patches with finite Baselines; wave two adds periodic patches. Complete once every
finite-wave enemy is defeated; hazards never delay completion. Enemy counts and layout
are delegated. Introduced periodic patches remain visible while inactive, with distinct
inactive/warning/active appearances, a full-footprint pulsing warning and a brighter
active state. Colors and effects are delegated; no additional HUD is required.

## Snake Enemy (Agreed 2026-10-12, Revised 2026-10-25)

### SNAKE-001 - Pursuing Head And Physical Tail

Status: Must

A Slime head continuously pursues the player outside ordinary crowd-pressure allocation. Attached segments using the same Slime model follow its recent path with a sinusoidal sideways wave. Reduce the wave near blocking geometry and keep attached bodies in navigable space. Attached orbs collide with ordinary enemies, but attached segments never collide with other attached segments, including tails owned by other Snakes (startup collision amendment 2026-10-25). Ordinary contact causes neither damage nor launches. Both head and attached orbs damage the player on contact through existing player protection.

### SNAKE-002 - Tail-Tip Launch Progression

Status: Must

Only the last attached tail segment is vulnerable. Punches (including ordinary dash punches) and qualifying launched-body impacts from any owner can launch and detach that orb regardless of health. The head and every preceding attached orb remain protected. Preserve all predecessors; when the tip launches, the immediately preceding orb becomes vulnerable. Ordinary damage alone cannot destroy attached orbs. One simultaneous punch/explosion hit batch affects only the tip exposed at its start; it cannot peel multiple segments by processing order. Tail loss is permanent until reset/respawn. This supersedes the original middle-cut/disconnected-suffix behavior.

### SNAKE-003 - Detached Projectile Lifecycle

Status: Must

Detached orbs retain ordinary physical chains, launch ownership and launched-body player damage. Ignore their original head and all of its other parts, including detached siblings, until the orb bounces off something outside its original snake. A meaningful external solid collision enables original-snake collisions for the rest of that orb's lifetime; distance, elapsed time and routine floor support cannot enable them. Other snakes and unrelated bodies remain collidable immediately. This supersedes spatial-clearance rearming. Destroy detached orbs when launch ends; they never recover as melee enemies.

### SNAKE-004 - Head Protection Until Tail Exhaustion

Status: Must

Any attached orb protects the head from damage, launch, push and stagger; direct punches still consume cooldown. The head becomes vulnerable only after no attached orbs remain, then follows ordinary launch/damage/recovery and resumes pursuit. Tail removal does not automatically defeat it. The former AlwaysVulnerable option is superseded by the 2026-10-13 decision. Head defeat/bounds cleanup removes any remaining tail.

### SNAKE-005 - Configurable Explosions

Status: Must

Default LaunchAndSever: explosions can launch only the currently exposed tip in range. Also expose IgnoreAttachedOrbs. Protected inner orbs/head ignore the blast, so one explosion cannot remove the entire tail. Head eligibility follows SNAKE-004. Reuse existing explosion ownership and impulse conventions.

### SNAKE-006 - Assets, Aiming And Settings

Status: Must

Use `Assets/CrowdPunch/Prefabs/Enemies/Slime Variant.prefab` for the head at its authored scale, with authored clips from `Assets/Slime Cute Series/FBX` and Full Cel shading (model amendment 2026-10-25). Enable Spawn From Ground and use Slime's `Spawn` clip for ground emergence into Idle. Head movement, damage, launch, recovery and defeat use authored animation without scripted shaking, scale changes or transient damage tint. Preserve the supplied texture and proportions. Tail segments use the head's Slime mesh, texture, cel material and authored animations, with spherical physics colliders retained (segment model amendment 2026-10-25). Protected segments retain the same textured green appearance as the head; the exposed tip changes its masked body to gold. The existing segment radius scales the complete segment body/model uniformly; spacing and head-relative height remain configurable. After the final attached segment is removed, the head body changes to the configured vulnerable color while its eyes and markings retain their texture (color amendment 2026-10-25). Within an attached snake, only the currently vulnerable tip receives ordinary aim assistance, can be targeted by aim assistance and shows the initial punch-direction preview when approached. The player cannot punch a tail part through its owner's head; an occluded part must also lose its aim lock and launch arrow until approached from a clear direction. When the tail is empty, eligibility transfers to the head. Give the vulnerable tail tip a distinct color that moves with eligibility. Detached orbs retain their ordinary independent projectile/repunch rules and the same head obstruction. Tail silhouette, visible loss, color and existing combat feedback communicate the mechanic without dedicated UI. Expose both explosion modes, initial segment count, segment radius (size), centre-to-centre spacing, segment-centre Y offset in world metres relative to the head physics origin, wave amplitude/frequency (with units), pursuit speed, contact damage, head health and protected/vulnerable colors. Numeric tuning and colors remain provisional; head health uses the spawn profile's Max Health.

### SNAKE-007 - Legacy Gauntlet_24

Status: Must

Introduce the enemy in legacy Gauntlet_24 through Level Play, outside campaign progression and player builds. Use one small finite wave of snakes and Baselines with configurable counts. Complete on head/Baseline defeat; tail entities and detached projectiles never count as independent objectives. Retry restores full tails, heads, health and Baselines and clears projectiles/exclusion state. Bounds and cleanup must not leave invisible bodies blocking completion. Campaign placement is outside this slice.

Source: agreed summary in Design Yeti Tail Enemy, conversation 6accfed5-75b4-83ed-8ac1-0798c630da8e. No consequential open question remains within this scope.

## Explicit Non-Goals For The Current Baseline

- Conventional attack combo strings.
- Persistent individual UI for normal enemies.
- A large encyclopaedia before the number of effect combinations justifies it.
- Unlocking basic movement or core crowd-manipulation mechanics during a run.
- Direct ordinary attacks as the complete boss solution.
- Open-world or large open-level traversal.
- Branching route selection between gauntlets.
- Additional maps, bosses, enemy types, or weapons before the MVP loop is proven.

## Ninja Enemy

### NINJA-001 - Distance Management And Ambush Sequence

Status: Must

The Ninja is a normal-tier assassin with Baseline health and no ordinary contact attack.
Maintain a 12-18m preferred distance, retreat at the player's normal movement speed, and
approach at configurable speed. Stop for a recognizable 0.75s preparation, then teleport
approximately 2m behind the player's position/facing sampled at the end of preparation.
Hold a locked attack pose for 0.2s, dash at 48m/s for at most 5m without tracking or steering,
then stop for 1.6s recovery before resuming positioning. A player already dashing is eligible.
Engagement range is checked only when preparation begins; leaving it does not cancel commitment.
No preparation line of sight is required.

### NINJA-002 - Safe Teleportation And Retry

Status: Must

Prefer directly behind the player; search a limited configurable rear arc if blocked.
Reject obstacle/boundary intersections, occupied space, active or warning ground hazards,
blocked destination-to-player dash paths, and disconnected arena sections. Sample the
destination after preparation completes. If all destinations are blocked, hold the final
preparation pose and keep the ambush slot. Retry from the player's current position and
facing after short randomized delays, then teleport and dash as soon as a retry finds a safe
landing. The commitment remains interruptible under NINJA-005. Validation/search details
are delegated.

### NINJA-003 - Intentional Dash And Player Risk

Status: Must

Lock the dash direction at teleportation toward the player's position at that moment.
Stationary arrival warning and committed dash never update that direction. Intentional dash
contact deals 20 player damage and knockback strength 18 at most once per dash. Shared 0.5s
player invulnerability rejects both damage and knockback from subsequent hits. Player contact
does not end the dash. Pass through ordinary unlaunched enemies without affecting them.
Solid static geometry ends the dash immediately into recovery, without bounce or slide.
Outside intentional dashes, use only the existing launched-body danger to the player.

### NINJA-004 - Scheduling And Concurrent Ambushes

Status: Must

Expose Periodic, Proximity, and Both trigger modes, defaulting to Both. Initial attack delay
is 3s; the shared minimum cooldown is 6s. Periodic scheduling uses 10s with +/-2s variation.
Proximity triggers on entering 6m, and maximum engagement distance is 20m. At most two Ninjas
may simultaneously prepare, teleport, warn on arrival, or dash. Recovery releases the slot.
Extra Ninjas continue positioning and retry after short random delays without losing readiness.
Interruptions start a fresh cooldown and scheduling must respect launch, recovery, pooling,
defeat and restart. Retry ranges and initialization/cooldown staggering are delegated.

### NINJA-005 - Ordinary Launch Combat And Presentation

Status: Must

Punches and launched-body impacts interrupt preparation, a pending teleport, arrival warning,
or the dash. A launched Ninja uses Baseline projectile damage, knockback, chain propagation,
ownership, recovery and defeat rules, with no enhanced Dasher impacts.
Use `Assets/CrowdPunch/Prefabs/Enemies/Fair Black Male Ninja 03 Variant.prefab`
at its authored scale, retargeting suitable existing humanoid animations for preparation, arrival,
dash, recovery, launch and defeat (model amendment requested 2026-10-25). Use authored animation
instead of scripted body tints, flashes, shaking or scale deformation, with established Full Cel
shading. Keep a recognizable preparation, a locked arrival attack pose, and compact departure/arrival
smoke that preserves the character's short reaction window. Add no directional dash line,
screen-space warning or dedicated HUD. Play a quick poof on a successful teleport and a sharp
swish at the start of a committed dash.

### NINJA-006 - Legacy Gauntlet_25 And Tuning

Status: Must

Append only legacy Gauntlet_25. Wave 1 contains one Ninja plus Baselines; clearing it activates
wave 2 with three Ninjas plus Baselines. Clear the second finite wave to complete. No replenishment.
Keep it available through Level Play Editor and outside campaign/player builds. Preserve existing
campaign progression and legacy content. Baseline counts, spawn positions, enclosed layout and
minor timing are delegated. Expose dedicated Ninja movement, scheduling, teleport and attack
settings with the defaults above; rear search arc, approach speed and retry intervals are delegated.


## Flame Dragon Enemy (Agreed 2026-10-13)

### DRAGON-001 - Positioning, Facing And Flame Lifecycle

Status: Must

Use Baseline health and ordinary launch, collision-chain, recovery, deferred-defeat,
spawning, pooling, aim-assistance and trajectory rules (COMBAT-010..018). No contact
attack or individual health bar. Approach/retreat to an authored preferred distance
band, retaining separation and obstacle navigation throughout warning, active flame
and cooldown. Turn toward the player at an authored maximum angular rate. Flame
follows actual position/facing, including ordinary velocity-facing collision redirects.
Repeat harmless warning, active burst, cooldown. Engagement range gates starting a
warning only; leaving range never cancels a committed warning/burst. Any launch owner
immediately replaces bursts with continuous flame, including zero-health deferred
flight. Recovering, Defeated and pooled dragons emit nothing. Surviving recovery starts
a full cooldown before a fresh warning, never resuming an interrupted burst.

### DRAGON-002 - Attached Cone And Solid Cover

Status: Must

Use a widening mouth-attached cone. Membership overlaps victim disks on XZ and ignores
height. Solid obstacles/walls block damage, push, warning and active visuals; enemy
bodies provide no shielding. Harmless ground warning and mouth wind-up follow the
moving dragon; active visuals show the same cover-blocked footprint. No persistent
trail, lingering burn, independent flame aim assistance or new HUD.

### DRAGON-003 - Victim Eligibility And Independent Hit Clocks

Status: Must

Active flames can damage the player subject to COMBAT-019, bypassing dash and
ordinary hit invulnerability. Enemy modes are Player-owned launches only (default,
including propagated launches), any launched ownership, or both bursts and launches.
Immediate first-contact damage repeats on one shared-interval clock per source/victim
lifetime. Exit/reentry and normal-to-launched transitions do not reset that clock;
independent dragons have independent clocks. Normal/launched flames have separate
length, angle, player/enemy damage and player/enemy push tuning.

### DRAGON-004 - Push, Protection And Attribution

Status: Must

Apply damage plus a small outward horizontal push to the player and eligible walking
enemies, including elites; this never launches or starts propagation. Already-launched
enemy victims receive damage with unchanged velocity, launch ownership, sequence and
collision history. Preserve COMBAT-011 deferred defeat. Intact armor and its shared
protection window block damage and push without stage loss. Lethal player-owned flame
detonates an unexploded Exploder once (ENEMY-013). The blast inherits player ownership
and credit for the punch that started the chain. Other flame damage does not request
detonation. Dragon-body collision follows the ordinary rules.
Bosses and puzzle objects receive no damage/activation. Flame kill credit follows the
emitter's current launch ownership and chain depth, without changing victim ownership;
normal/other-owned flame receives no Player credit.

### DRAGON-005 - Configurable Immunity And Avoidance

Status: Must

Dragon immunity modes are own flame only (default) or all dragon flame. Enemy avoidance
modes are avoid eligible damaging active cones (default) or none. Harmless warnings
require no avoidance. Launched enemies and committed dashes retain their existing
movement. Route around solid cover with the existing navigation/physics pipeline.

### DRAGON-006 - Assets, Settings And Reset

Status: Must

Use `Assets/Dragon Fire Cute Series/Prefabs/Dragon Fire.prefab` at its authored scale and
animations from `Assets/Dragon Fire Cute Series/FBX` (model amendment requested 2026-10-25).
Enable Spawn From Ground and use Cast Spell for spawning and flame casting. Authored flying,
hit, recovery and death clips provide body readability instead of procedural tint, shake,
squash or resizing; retain textured Full Cel shading.
Expose a dedicated Dragon settings asset with every mode above, warning/active/cooldown
seconds, engagement range, preferred distance band, approach/retreat speeds, explicit
angular rate, independent normal/launched lengths/angles/player-enemy damage/push, and
shared tick interval. Push units must be explicit. Initial numerical tuning, attack
staggering, suitable clips, mouth attachment, colors/effects, cover geometry, occlusion
algorithm and performance strategy are delegated. Retry, reuse, pooling and scene exit
must clear stale effects and victim clocks through ordinary encounter lifecycle.

### DRAGON-007 - Legacy Gauntlet_26

Status: Must

Add Flame Dragon introduction outside campaign progression and player builds, accessible
through existing Level Play. Exactly two finite sequential waves: 6 Baselines + 1 Dragon,
then 12 Baselines + 2 Dragons. Use a compact arena with solid cover, clear flanking routes
and safe spawn placement. Advance/complete through ordinary enemy clearance; no lingering
flame gate or new ammunition replenishment policy. Layout and timing are delegated.
Preserve prior legacy encounters, campaign content, tuning and saves (LOOP-002/006).

## Alien Spike

### SPIKE-001 - Grounded radial volley

Status: Must

Use the Alien Spike model and the Projectile Attack telegraph and release. Shots leave the
model's individual spike tips along their horizontal outward axes at grounded target height.
The enemy stays at ordinary grounded altitude in flight and recovery (COMBAT-018).
On the transition from launched to defeated, the grounded Alien Spike carries its
remaining horizontal momentum into a short slide that slows to rest. For a lethal
committed launch, the slide starts at the displayed endpoint (PLAYER-003).
The default moving timer and optional mid-range positioning both stop for a range-gated
telegraph. If solid cover blocks the line to the player, Alien Spike seeks a clear angle before
starting the telegraph. A committed volley fires outside engagement range. Launch cancels it
and recovery starts a full cooldown.

### SPIKE-002 - Player-owned impact burst

Status: Must

A qualifying player-owned body impact emits an immediate burst from each involved Alien Spike,
including a lethal impact and a propagated launch. Each Spike can burst once for the same
launch sequence. A fresh punch can trigger it again independently of player distance.

### SPIKE-003 - Spike contacts and attribution

Status: Must

Enemy violet normal shots pass through enemies and damage the player. Player-tinted burst shots can
also damage eligible enemies and credit their initiating player punch. They follow COMBAT-019
for player contact. Swept contact
consumes each shot at its nearest eligible target or solid obstruction. The emitter ignores its
own shots. Ordinary spike damage preserves movement and flight. Intact armor
absorbs the shot without losing a stage. Boss and puzzle target eligibility remains unchanged.
Eligible Exploders consume the shot and detonate on hit by default. The ordinary-damage option
detonates only on lethal damage (ENEMY-013). Detonation uses the shot's chain and ordinary explosion rules.
Each stopping hit, including an arena wall, replaces the projectile with a splash at contact.

### SPIKE-004 - Punch eligibility

Status: Must

Both normal and burst spikes ignore player punches and continue on their original flight paths.
Punching the Spike itself can still trigger its player-owned burst (SPIKE-002).

### SPIKE-005 - Legacy Gauntlet 32

Status: Must

Introduce the enemy in two clear-to-advance waves. Start with one Alien Spike and a small
Baseline crowd in open space, then use several Alien Spikes, a denser crowd and one Armored.
Place solid cover that leaves the opening space readable. Clearing both waves completes the
encounter. Retry resets shots, cooldowns and launch history. Keep this encounter legacy-only.
## Mushroom Shooter

### MUSHROOM-001 - Warning And Release

Status: Must

Maintain a preferred range and seek another angle when solid cover blocks the shot.
Begin only from a clear angle. Plant the Shooter and commit its aim at the start
of a single tunable warning, 0.75 s by default. Show one translucent violet strip
on the floor, clipped at the first solid or maximum range. Fire once along that
line at the authored release pose even if cover moves into the way. The warning
does not deal damage. A launch before release cancels the warning and starts the
normal cooldown after recovery.

### MUSHROOM-002 - Laser Beam

Status: Must

Fire a straight, horizontal beam from the locked muzzle. Hold the beam for a
tunable duration, defaulting to 0.25 s. Solid cover clips its reach throughout
the hold. The violet beam passes through enemies and can damage only the player,
once per firing, using normal damage and invulnerability (10 damage, 0.5 s by
default). Punches target the Shooter as an ordinary enemy. Being launched ends
its hostile beam.

### MUSHROOM-003 - Damage And Readability

Status: Must

A player punch or a body launched by the player sends an amber beam from the
Shooter's muzzle when the hit launches it. Sweep once horizontally from left to
right around the launch direction over the beam duration.
On a launched-body hit, center the beam along the incoming body's horizontal
travel before contact.
The half-angle is tunable (15 degrees by default, zero for a straight beam).
The beam follows the muzzle during that launch. If the launch ends or is
interrupted, finish the sweep from the last tracked muzzle position.
The optional Fire In Place On Hit setting plants the Shooter for the impact
sweep when punched by the player or struck by a launched enemy. When several
eligible impacts land in one physics step, the strongest chooses the sweep
direction. An active sweep keeps its aim. The Shooter turns to follow the beam.
A launched enemy reflects off the planted Shooter like a wall,
and a rebound aimed directly toward the player turns aside. The impact still deals
its normal damage, and the sweep follows COMBAT-019.
If the hit is lethal, the planted Shooter finishes turning before entering defeat.
While lining up a punch on a planted Shooter, show the sweep centerline to
the arena edge. Enemies neither steer this aim nor end the indicator.
Use the same width, range, and cover rules. It pierces eligible enemies other than the emitter, dealing
player-owned damage (default 5) once per enemy. Apply player damage as specified in COMBAT-019.
Preserve movement and flight when applying its enemy damage, along
with armor, boss, and objective gates that require a launched-body hit. Lethal
beam hits detonate Exploders (ENEMY-013). Other defeated victims play their authored animation
before pooling, after any remaining flight (COMBAT-010/011). Allow the animation to play before the
level-clear transition. Use Player Owned Projectile Tint for player-owned beams and their impacts. Use the authored No Root
Mushroom Shooter clips and textures in Full Cel (VISION-005/006).

### MUSHROOM-004 - Legacy Gauntlet_33

Status: Must

Add one legacy Editor encounter accessible through Level Play, separate from
campaign builds. Use solid cover and two sequential waves: 1 Shooter and 6
Baselines, then 2 Shooters and 12 Baselines. Advance and complete on ordinary
enemy clearance (LOOP-006). Layout, spacing, cooldown, range, width, and height
are initial playtest tuning.

## Alien Sporella

### SPORELLA-001 - Left-To-Right Projectile Sweep

Status: Must

Seek a firing angle with at least one shot in range and clear of solid cover.
Warn with an authored windup while still able to move and track. On release,
plant and lock facing, muzzle position, and the aim point at the player's sampled
horizontal position. Each shot travels straight at a fixed height. Each pass
aims from just left of the aim point to just right, then the next pass starts
on the left. Fire on cue if cover moves in during the windup. There is no floor
warning. The aim point stays fixed after release. A launch cancels any unfired shots in the normal burst.
Defaults are 2 passes of 3 shots, 1.5 m to either side of the aim point, 0.18 s
between shots, a 0.65 s windup, and a shot speed of 14 m/s.

### SPORELLA-002 - Player-Owned Launch Burst

Status: Must

A player-owned launch starts Sporella's burst. The launch setting permits any
player-owned launch (default) or only a propagated launch from another enemy.
Use the same left-to-right passes, spread, muzzle, and cadence as the normal
attack. Center the sweep along the impact direction and lock its position and
aim at release. For a launched-body hit, use the incoming body's horizontal
travel before contact. Emit at most one burst per Sporella per initiating player chain,
using the punch sequence or
the source, lifetime, and launch sequence fallback. The first shot is immediate
and the rest use the normal cadence while that launch is active. Recovery or
defeat cancels pending shots. Shots already emitted continue their flight.

Fire In Place On Hit is optional. When enabled, eligible player punches and
player-launched bodies trigger the sweep while Sporella stays planted. Launched
bodies rebound from planted Sporella with the Mushroom Shooter's wall reflection
and player avoidance rule. When several eligible impacts land in one physics
step, the strongest chooses the sweep direction. An active sweep keeps its aim.
Sporella fires the normal total number of shots during one left-to-right rotation,
emitting from the turning muzzle. The
tunable half-angle defaults to 15 degrees on either side of the impact
direction. The planted sweep speed multiplier scales its turn and firing
cadence together, with 1 matching the normal firing cadence. Seed flight
speed uses the shared projectile setting. One shot fires along the centerline.
Hit damage still applies, and a lethal hit lets the
planted sweep finish before defeat.
While lining up a punch on planted Sporella, show the sweep centerline to the
arena edge. Enemies neither steer this aim nor end the indicator.

### SPORELLA-003 - Ownership, Contact, And Damage

Status: Must

Enable the player-owned impact burst by default and allow it to be disabled in settings.
Both kinds of projectile ignore player punches and continue on their original flight paths.
Enemy shots pass enemies harmlessly. Impact shots stop on the first eligible enemy they damage
or when intact armor absorbs the seed without losing a stage. Player-owned projectiles credit
the player without launching targets. Preserve armor, boss, and objective gates. Both kinds stop at solid
cover or arena walls. Apply player damage and invulnerability rules on eligible contact under COMBAT-019.
Each stopping hit replaces the projectile with a splash at contact.
Sweep the traveled path
and use the authored Sporella model, textures, and clips in Full Cel with shared
ownership cues (VISION-005/006).

When a projectile defeats Sporella, play its authored Die animation before
pooling. The final clear screen can open during the animation (LOOP-006).

### SPORELLA-004 - Legacy Gauntlet_34

Status: Must

Add a Legacy Editor Level Play encounter outside campaign builds. Use solid
cover and two clear-to-advance waves: 1 Sporella and 6 Baselines, then 2 Sporellas
and 12 Baselines (LOOP-006). Use ordinary enemy clearance.
