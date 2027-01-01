# Crowd Punch â€” Current Architecture

## Steam demo edition (LOOP-006/007, SCORE-001, RANK-001, ACH-001)

The Windows Demo build resolves DemoCampaign IDs against Campaign and passes
Bootstrap followed by those scene paths to BuildPipeline. Only this invocation
adds CROWDPUNCH_DEMO. Both editions still validate all 81 source levels and the
patched Entities loader. CampaignBuildRegistration keeps the Editor on the full
catalog. See [the demo runbook](../../Steam/Demo.md).

PlatformSession selects the expected Steam identity before loading Bootstrap.
The demo keeps the Steam language, Input and overlay session without creating
account services or a score queue. GauntletSequence builds its one-group catalog
from the player scene table, preserving each source entry and its art/music
chapter. It creates session-only CampaignProgress before any save-path lookup.
MenuLaunch supplies the menu backdrop independently of playable scenes.
Completion, replay access and the final result use positions in the active
catalog. ECS, authored encounters, and local device preferences are unchanged.


## Love Heart (HEART-001, COMBAT-018, VISION-006)

Legacy 35 and campaign levels 8, 18, 28, 38, 48, 58, 68 and 78 pair one
`LoveHeartAuthoring` in the arena SubScene with a scene-local `LoveHeartView`.
Legacy 35 starts in flight. Campaign scenes use the shared LoveHeartView prefab
and bake `LoveHeartSpawn` with the encounter reference, wave, batch and Spawn
clip duration. After physics, `LoveHeartSpawnSystem` checks successful placement
counts and waits for a live launchable body belonging to the current run.
It prefers a visible entrance ahead of the player with clearance for the wings.
`LoveHeartSystem` holds flight, targeting and the expiry clock until the
entrance finishes. `GameRestartSystem` rearms the opportunity on in-place resets.

The baked heart is outside the wave roster,
punch targets and solid physics. `LoveHeartSweepSystem` records player-owned launched
bodies just before physics. `LoveHeartSystem` steers within the rectangular arena,
tests relative horizontal sweeps before recovery, and advances a single return
flight on impact. The hit does not redirect or consume the launched body.
Expiry stops once the return begins.

Player-owned Alien Spike, Sporella, returned boss orb and Mushroom beam systems
append their resolved segments to the same fixed-step sweep buffer before
`LoveHeartSystem` runs. Segments carry normalized time intervals so a ricochet
or clipped shot tests only the corresponding part of the heart's movement.
The normal shot systems retain ownership of cover, damage, expiry and bounces.

The eight campaign arenas have rectangular floors with inset `ArenaBounds`.
`LoveHeartFlight` checks the swept wing clearance against the baked
`NavigationGrid` obstacles during steering and dash corrections. The launch
preview uses the same grid and movement step. `CharacterGroundShadowSystem`
includes the emerging and flying heart in the existing instanced floor discs.

`LoveHeartBridgeSystem` supplies flight state to `LoveHeartView`. The view offsets
the forward pitch of the in-place flight clip, increases wingbeat speed and leans
the top slightly away from the player as urgency rises. Red trail hearts switch to
pink with the expiry pulses. The returning heal stays red.
On arrival it consumes the opportunity and signals `PlayerEcsBridge` once.
`PlayerHealth` restores half maximum through its normal clamped health path.
Its `Restored` event reports the actual gain after clamping. `CombatFeedback`
shows a brief green pulse unless reduced flashes are enabled. `PlayerHealthBar`
highlights the recovered interval. Resets and full-health pickups skip these cues.
The bridge announces the spawning heart once per attempt through the gameplay
SFX channel. `GameplaySfx` pans the entrance toward the heart and plays the
centered recovery cue on `Restored`, using the active effects profile and volume.
Defeat and level exit cancel delivery. Legacy retries reload both scenes.

For PLAYER-003/004 the flying heart publishes its position to `LocalTransform`.
Aim assist tests its horizontal radius alongside the facing ray and includes it
in normal scored selection, using flight heading and speed for bounded lead.
`LoveHeartPrediction` advances a copy of the heart against the source path
with the player held at the current position. It shares the live movement
and sweep calculations. A heart-shaped floor accent marks predicted contact
in either preview mode. First-contact clipping only changes the drawn line.
The motor receives the complete path and healing still requires a live sweep.

## Objective and hazard paint (VISION-006, BARRICADE-004, COVER-005, TRACK-005, SHELL-006, GROUND-007)

`ObjectivePaintBaker` selects a fixed per-renderer finish for gate sections, moving
shutters and targets, shell armour and cores, carts, sockets and falling pillars.
Both Environment and Painted Foundry read the DOTS `ObjectivePaint` property in
their forward pass. Moving parts use local coordinates. The two static gate walls
use the campaign centreline for their inward markings. Keep the builder names for
strike faces, armour plates and other specialised fittings in sync with the baker.
Damage, fragment visibility, hit tint, socket state and transforms stay with their
existing presentation systems.

The ground shader uses the patch's actual half extents and the warning pulse from
`GroundHazardPresentationSystem`. Its border, paving and lit joints are drawn
inside that footprint. Trail and Wizard materials retain their own ownership tints.

## Campaign boss order (2026-11-30, LOOP-002)

| Boss | Introduction | Rematch |
| --- | --- | --- |
| The Ironclad | 10, Sunlit Border Village | 50, Twilight Necropolis |
| The Wrecking Ball | 20, Emberworks Foundry | 60, Sunscarred Canyon Outpost |
| The Archmage | 30, Highland Quarry and Aqueduct | 70, Frostbound Vault |
| The Gatekeeper | 40, Overgrown Observatory | 80, Ashen Crown Citadel |
| The Wraith | 81, Bring Down the Sky | None |

Each fight carries its player entry, arena collision, boss settings, crowd supply and
rematch hazards to its new slot. The destination scene keeps its catalog ID and
SubScene GUID, so saved completion and unlocks still address the same slots.
Chapter art builders fit scenery and lighting to the arena footprint and reapply
chapter surfaces and hazard visuals. Earlier chapter rollout notes below describe
their original encounter placements.

## Chapter One encounter revision (2026-11-16, LOOP-011)

Chapter 1 implements the Mushroom Shooter introduction in the approved campaign revision.
`CampaignChapterOneBuilder` now introduces Mushroom Shooter at 5 and repeats it at
8/9. `GauntletProgressionBuilder.Wave` supports an exact Mushroom count using the
existing shared `MushroomShooterSpawnSettings`; its profile mapping leaves all earlier
indices intact. Existing ordinary enemy profiles and runtime combat systems are unchanged.

`CampaignChapterOneEncounterRevision` applies the recipe to all 19 existing wave
assets in place after validating the ten scenes' wiring and required prefabs. It
preserves wave GUIDs and authored safe spawn rectangles and restores the Editor scene setup. It does not rebuild scenery, lighting,
navigation, objective settings, catalog entries or later chapters.

The existing spawner interleaves guaranteed profiles across batches. Levels 2/9 use
timed handoffs and a cumulative final clear. Levels 1/3/5 retain cumulative clear
checkpoints. Objective and boss supply at 4/6/7/10 is unchanged.

LOOP-008/011 endurance levels normally use seven enemies per batch, rising to eight
in the final phase. Level 28 uses up to six per batch after the midpoint. Levels 8 and 18 use five-second intervals and four-second timed
handoffs. Only their final phase uses `AllCurrentAndPreviousEnemiesDefeated`.
The other six endurance levels keep the cumulative midpoint clear and three-second
restart. They use six-second intervals and handoffs except after level 28's midpoint.
Level 8 schedules 28/35/42/56 (161 enemies, 22 batches) with
112 Baselines, 34 Ranged and 15 Mushroom Shooters. The Mushroom beam is owned by its arena and emitter and
stays active when a wave index advances.

`ChapterOneReinforcementCheck` is an explicit Editor-only integration probe with an
isolated temporary save, injected enemy/objective defeat, and shortened waits except
the first two batches at levels 2/8. It exercises baked settings, ten-level entry and
completion, Mushroom retry, earlier-survivor overlap/final gates, and a mixed-crowd
frame sample. These checks do not establish player difficulty or clear duration.
Evidence: [Chapter 1 verification](../Verification/Chapter1.md).

## Chapter Two encounter revision (2026-11-17, LOOP-011)

`CampaignChapterTwoBuilder` adds the shared Alien Spike profile at 15, 17 and
18. Level 17's Spike is an ordinary bounded barricade crowd member. Its
projectiles follow ordinary enemy hit rules and the target still uses its
existing body and explosion eligibility. Level 18 uses timed transitions throughout
and a cumulative final clear. Levels 11, 14 and 15 retain a full-clear checkpoint.

**Crowd Punch > Campaign > Apply Chapter Two Encounter Revision** validates the
scene wiring, edits 16 existing wave assets, preserves their spawn rectangles
and GUIDs. Objective members retain their
existing replenishment systems, including level 12's paired Exploder supply.
The chapter uses the existing layouts and introduces no static ground hazards.
See [Chapter 2 verification](../Verification/Chapter2.md).

## Chapter Three encounter revision (2026-11-17, LOOP-011)

`CampaignChapterThreeBuilder` updates 17 campaign-owned wave assets. It preserves the prefab references for existing archetypes and adds the
shared Mushroom Shooter and Alien Spike profiles to levels 22 and 28. Level 22's
final room remains bounded at 14 enemies, supported by seven replenishing
Baselines. The barricade sector authoring command also applies this recipe.

Alien Spike and Mushroom Shooter consult `BarricadeRoomMovement` before starting
an attack or setting pursuit or firing-angle movement toward the player.
Neighboring players leave the previous room's movement intent in control.
Committed attacks and player-owned launch effects retain their normal lifecycle.

Levels 25 and 27 use timed follow-ups with familiar enemies. Level 28 uses
42/49/46/63 allocations including three Elites. The second phase waits for
cumulative clearance. Phase 3 uses seven-second batch intervals and hands off
after twelve seconds to phase 4, which uses 7.5-second intervals. The armor safeguard
scans the whole sequence, so phase 2 can supply bodies for phase 1 survivors.
The three existing ground patches use their authored offsets at each phase
reset under GROUND-001. Level 24 retains its finite defense introduction,
first-breach failure and no Elite attackers. See
[Chapter 3 verification](../Verification/Chapter3.md).

## Chapter Four encounter revision (2026-11-17, LOOP-011)

`CampaignChapterFourBuilder` applies the revised Chapter 4 recipes to 19 existing
wave assets using their saved spawn banks. The in-place command also adds eight
periodic patches across 35/36/38. Each patch uses
the existing ground hazard baker, sequence reset and Observatory appearance.

Level 36 uses timed finite defense with cumulative final clearance. Ranged,
Dasher and Wizard decisions use the existing protected-point attacker selection.
Replenishment and Wizard zone completion checks are disabled for defense. At 38,
the two Armor phases share the sequence-wide supply safeguard. The Elite phase
ends at a cumulative checkpoint. The final Wizard and Trail phase overlaps the
Spike group and retains Wizard supply and the persistent-zone completion gate.
See [Chapter 4 verification](../Verification/Chapter4.md).

## Alien Sporella (SPORELLA-001..004)

Sporella uses the ranged distance-band steering and attack clock. Before movement,
`SporellaPositioningSystem` can override its destination when solid cover blocks
all shot lanes. The attack system runs after launch collision and explosion
resolution and before recovery and facing. Its first shot locks the muzzle,
centerline, and distance to the sampled player position. Each pass fires straight
shots aimed at ordered lateral offsets across the locked target plane. The burst
stops steering and supplies fixed facing until the last shot or cancellation.
The authored front projectile clip provides the warning and release pose.

`SporellaImpactBurstSystem` reads Sporella's launch state after recovery updates.
It starts one player-owned sweep per initiating punch or fallback source entity,
lifetime, and launch sequence carried across body propagation. It shares the
normal burst's sweep geometry and cadence. The first shot locks the muzzle and a
10 m aim point along the impact direction. Sporella owns the emission timer, which
stops when the matching launch ends. Fire In Place On Hit holds the strongest
pending impact until the sweep starts, then records the winning chain and locks
the aim. The planted sweep uses the normal shot count. Its speed multiplier scales
the emission timer, which drives facing between shots. Each seed uses the muzzle
position at its scheduled angle and the shared projectile flight speed.
The contact Jacobian shields Sporella from the incoming
launch impulse. Solver contacts, authored launch contacts, and Dasher sweeps use
the same reflection and player avoidance as a planted Mushroom Shooter. Both
counterattacks take their centerline from incoming velocity before reflection or
propagation steering. The ranged attack state holds movement until the burst
finishes. Lethal hits wait for the planted burst before defeat. Fired
projectiles have their own lifetime. Retry clears projectiles,
and retry or respawn resets each Sporella's burst state and history. The final clear
can appear before the authored Die clip finishes. Pooling still waits for the clip.

Clearance and flight sweep a sphere along each shot's straight line.
Sporella shares Mushroom's non-launching body projectile damage gates and player hit bridge.
Impact shots terminate on their first eligible enemy hit, including intact armor that absorbs the seed.
Both kinds ignore player punch volumes and terminate at the player or solid cover, including
perimeter colliders (SPORELLA-003).
The presentation bridge publishes flight samples and a single splash at each stopping contact.

**Crowd Punch > Levels > Build Sporella Gauntlet 34** authors the prefab,
settings, two waves, and Legacy Level Play entry. Campaign registration is
independent of this encounter.

## Alien Spike (SPIKE-001..005)

`AlienSpikeVolleySystem` writes the normal volley phase and navigation intent before movement.
Before committing to a windup, it checks solid cover at grounded shot height with the shared
projectile sweep. A blocked Spike seeks a clear firing angle within its engagement spacing
and spawn-room bounds (BARRICADE-008), then submits the point to `EnemyNavigationSystem`.
The volley state keeps that destination while it remains suitable. While cover persists, the
system checks the current line each step and limits destination searches to once every 0.2 seconds.
Presentation reads that phase to sample the authored attack. The prefab stores twelve socket
positions and outward directions sampled from the skinned mesh in idle and at 40% of Projectile
Attack. The instanced ground shadow projects the animated hub onto the floor (VISION-006).
The grounded projection preserves the body's horizontal solver motion (COMBAT-018).
The Die samples align the mesh with the capsule floor from the first defeat pose. On defeat,
`EnemyAnimationGroundingSystem` keeps the interpolated pose at floor level (INFO-004).
When a lethal committed launch reaches its displayed endpoint, it starts defeat with the
remaining horizontal velocity. The pending-pool lifecycle damps the grounded slide while
the authored defeat animation plays (COMBAT-018).

`EnemyLaunchCollisionSystem` and `DasherEnemyImpactSystem` record qualifying player-owned
contacts before they propagate the launch or queue damage (SPIKE-002). Each Spike keeps its own
history, keyed by the initiating punch across propagated bodies. For a player-owned launch
without a punch sequence, the key is the source entity, lifetime and launch sequence. The
post-physics emission system runs after both contact systems and drains pending bursts even
when the impact defeats the emitter. A shot carries its emitter, wave and scoring provenance.

Spike shots sweep a sphere through Unity Physics and compare its nearest eligible contact to the
player snapshot. Both volley and burst shots ignore player punch volumes (SPIKE-004).
Ordinary spike damage uses the shared damage resolver. Exploders use the ordinary detonation request with
the spike's punch sequence. The projectile bridge publishes ownership-tinted flight visuals.
Each Spike settings asset bakes an RGB gradient into a sampled blob that travels with the shot.
Presentation caches the ramp texture and applies it from tip to base. Enemy shots use its RGB
tint with the shared enemy accent. Player-owned bursts use its brightness with the
shared player accent so an authored enemy hue cannot obscure ownership.
Alien Spike shots retain sequence, run generation and originating wave. A shot
can cross wave boundaries when each intervening transition uses timed activation.
Clear checkpoints, sequence completion, retry and unload expire shots. Retry
also clears each Spike's burst history.

## Gameplay SFX (VISION-005, COMBAT-003, ENEMY-003, OQ-019)

`GameBootstrap` binds `GameplaySfx` to the scene's player bridge. The resource catalog assigns
Elastic as the default gameplay profile. Dry remains an audition asset in
`Assets/CrowdPunch/SFX`.

The Mono audio endpoint consumes punch acknowledgements, player events and bounded combat
presentation events. `GameplaySfxBridgeSystem` observes specialised actor phase and sequence
changes and sends cue IDs and world positions through `PlayerEcsBridge`. It observes while
paused so persistent actors do not replay old cues on resume. Audio data and clip selection
stay out of combat resolution. Punch requests carry the first protected armour contact for
presentation, and the wizard boss records each teleport departure.

Player and results cues have dedicated voices. The level-clear cue follows the sequence's
accepted clear counter after player death and objective failure are resolved (LC-09, LOOP-004/006).
The completion report frame identifies finishing punch and player transfer accents that
can finish during the clear. Only matching impact voices survive the accepted handoff.
Elastic skips about 123 ms of lead-in on its confirmed punch and 41 ms on dash. Pure armor
blocks retain a quieter punch beneath the armor cue (ENEMY-014). GameplaySfxPlayback applies
profile trims by clip reference, with independent audio randomness and a two-take repeat
limit when alternatives exist. Departure and collision share a stricter no-repeat history.
The default wall cue requires the first strong player-owned return and an idle crowd slot
(VISION-005). A depth-four accent reserves its slot for 280 ms (COMBAT-003).
Accepted knockout and Protect failure use a separate results voice with distinct pitched
hurt and breach cues. This voice survives combat suspension but stops on retry or exit
(LOOP-004, PROTECT-003). Settings auditions use a single interruptible source and the same
playback path and category gains as punch and full-strength transfers. Rapid slider edits
coalesce to the latest value (LOOP-007). Each chapter cue applies the same dB trim to its
scheduled intro and loop before the existing pause, failure and milestone fades (LOOP-010).
GameBootstrap adds ListenerPeakLimiter to the scene listener. It links channels at a
0.84 sample ceiling, using only the supplied audio buffer for attack and carrying release
across callbacks. This is a safeguard for overlapping peaks, not true-peak metering.
Boss impact and defeat cues keep their own presentation triggers. World cues use eight pooled voices, range
attenuation and per-cue throttling. Crowd collisions and exceptional chains use two dedicated
voices with player-relative distance falloff and camera-relative stereo pan. They keep the
strongest audible contact per presentation frame and share a playback cadence.

Elastic assigns the Baseline, Ranged, Armored and Linked Pair clips in the Trooper section
and the orb effects in Ranger Cast and Ranger Impact (ENEMY-002/003/014, LINK-002/005).
Combat feedback routes confirmed hits by archetype and observes new launch sequences.
The shared flight calls use the five original cartoon takes. Direct Ranged, unarmored
and paired punches use their own reactions. Dasher retains Goblin Grunt and its roll loop.
Three pooled voices reserve delayed replies and favor direct punches over secondary bumps.
Suspension and restart stop pending calls. GameplaySfxBridgeSystem observes ranged wind-ups,
interruptions, armor stage changes and swings. PunchRequest distinguishes trooper blocks
from boss armor contacts. LinkedPairLifecycleSystem records a defeat-driven break in
the bounded enemy audio buffer before destroying the pair. The survivor answers only
when one endpoint remains. Enemy shocks use the new link effect while player shocks
retain the dedicated hurt voice and original recording (LINK-003/004).
Dragon flame starts with a positional whoosh and sustains a quiet loop at the sampled mouth.
The loop continues through launches that extend an active flame and fades when emission ends
(DRAGON-001/002).
The Dragon gives a short squeak when its health decreases, including during launched flame
(DRAGON-001).
The Elite plays the giant goblin wizard's deep grunt when its health decreases (ENEMY-009).
Dino shares that grunt on burst entry and successful pillar hits. Its contact system records
launched-body strikes for a positional armor clang from solver events or the committed
launch sweep, with a short cooldown across both sources (PILLAR-001/006).
The spiked turtle boss uses a positional shell rumble during the spinning animation. The
loop keeps its phase across wall rebounds and fades at the end of the roll (ROLL-001/007).
The flower's moving cast zone carries a positional spore loop through the warning and active
phases. Detached impact zones still play a single burst on creation (WIZARD-005/006).
Snake blobs pop on detachment and play a rubbery bounce at meaningful wall contacts.
Snake segments are excluded from the shared goblin hit voice (SNAKE-002).
Solver events and swept rebounds share a short audio cooldown per blob (SNAKE-002/003).
The Ninja poof shares the successful teleport event with the smoke effect. Its dash swish
plays once per ambush when post-physics travel first confirms movement (NINJA-001/003/005).
The finale's warning loop rises at the committed attack footprint and fades when the warning
ends. Resolved attacks retain their own center for positional lightning, sweep, shockwave and
landing cues. Anchor overloads, takeoff, accepted damage and defeat have separate sounds
(FINALE-002/003/005/007).
A quiet positional Wraith loop continues through airborne attacks, fades into the landing,
and returns near the end of takeoff (FINALE-003).
The ranged projectile release uses a short swish and retains its separate contact splash.
Alien Spike has a windup, a radial volley snap and a heavier player-owned impact burst
(SPIKE-001/002). Mushroom Shooter has a warning onset and a separate release cue
(MUSHROOM-001). Sporella has a bubbling windup and one pop per emitted shot, with a
lower pop for impact-triggered shots (SPORELLA-001/002). A bounded per-world buffer carries
these simulation events to `GameplaySfxBridgeSystem` each frame and clears on retry.
One event represents an entire Spike volley, including a burst whose shots hit immediately.
Projectile contacts use the existing burst presentation event. Successful Chicken orb returns
have a positional redirect cue (CHICKEN-003).
Chicken windup and release use player-relative distance and camera-relative pan with elevated
priority in the world pool (CHICKEN-001/003). Pause and retry clear active combat sounds.
GameplaySfxBridgeSystem publishes only active unexploded threats in the contact warning band.
Two keyed fuse voices follow the nearest qualifying threats and fade when omitted. ExplosionAudio
selects the strongest audible blast per presentation frame, suppresses weaker immediate repeats
and fades two dedicated blast voices independently of the eight shared world voices.

## Runtime player protection (2026-11-05)

In Editor and development builds, enabling `GameRuntimeSettings.EnableDebugPanel` before launch
selects a separate `campaign-debug.json` profile and allows F7 to open the debug panel.
The shipping asset disables this flag. Release builds ignore it. Debug campaigns never
connect to campaign cloud or start achievement attempts (LOOP-007, ACH-001).
F6 toggles a session-only flag on the bootstrap player's `PlayerHealth`. When active, health rejects
damage and hit reactions, including hazards that bypass ordinary temporary hit protection
(COMBAT-015, TRAIL-003, GROUND-003). Disabling panel access clears both debug overrides.
Objective failures remain independent. The MonoBehaviour option requires no ECS rebake; crowd simulation ownership and
ordinary per-source protection rules are unchanged when disabled.

## Static obstacle surface collision (2026-11-01, VISION-004/005/006)

`SolidObstacleBaker` builds a static Unity Physics triangle mesh from enabled, visible
child MeshFilters through `SolidObstacleGeometry`. Child translation, rotation and
nonuniform/mirrored scale are baked into obstacle-local vertices. Concave notches and
spaces between separate visible parts remain open; bounding boxes and convex hulls
are no longer substituted for their surfaces. Renderer, mesh and transform dependencies
are registered for rebaking. Missing visible geometry is an authoring error.

`SolidObstacleAuthoring` retains its axis-aligned placement footprint and greybox
height. The orange gizmo represents the authored navigation envelope, not the
physical collision shape. `NavigationArenaBaker` expands each rectangle when visible
geometry protrudes beyond it within the authored height band. Triangle edges are
clipped to that band, so overhead tree canopies do not close ground routes. Mesh,
renderer and transform dependencies trigger rebaking of those footprints. No obstacle
placement, arena bounds, objective settings, render meshes or baked lighting changed.

An active body can occupy a physically clear rock cutout inside a conservative
navigation rectangle. If the usual geometric reentry fails, `EnemyNavigationSystem`
uses `NavigationPhysicalEscape` to sweep its actual scaled/rotated collider toward
nearby class-valid grid cells. Terrain and objective solids block these sweeps;
crowd entities and triggers do not. Resting contact permits tangent/outward motion.
The bounded search reaches up to 16 cell rings, caches the escape destination in
`NavigationPathState`, retries searches at 0.25-second intervals, and rechecks the
cached sweep each update. Old searches are invalidated. Escape writes movement
intent only; physics still moves the enemy. Normal pathfinding resumes after reentry.
Elite setup uses the same physical fallback, while the hazard overlay preserves
terrain-validated escape intent only if its complete segment also avoids hazards.

Saved campaign and legacy-gauntlet perimeters use nonconvex MeshColliders referencing
their rendered MeshFilter meshes. `ObstacleColliderAlignment` also keeps level and
nature-environment builders consistent when regenerating them. Floors retain their
separate convex collision surfaces (COMBAT-018).

`PlayerObstacleCollisionSystem` anchors its horizontal sphere sweep to
`ArenaGroundPlane.SurfaceHeight`, independently of the elevated player visual root.
The resolved root Y remains player-owned. Low rocks therefore block the actual
grounded body without requiring invisible collision walls above their visible tops.

See `Docs/Verification/ObstacleGeometry.md` and `ObstacleGeometryTests`.

Campaign gate side terrain (2026-11-06, BARRICADE-003/006/007) uses visible cuboids
instead of tapered rocks in levels 13/22/34/42/56/62/74, including all 28 room gates.
`CampaignGateSideTerrain` updates the saved surfaces while preserving chapter materials,
footprints and rearward overlap with each gate. `CampaignGateTerrain` applies the same
surface when generating new campaign levels; cloned rooms inherit it. The existing
`SolidObstacleBaker` builds matching collision, leaving the 2m opening clear once
the gate breaks. `Barricade006_EveryRoomSealsGateSidesAndOpensAfterDestruction` covers
the full room width, both jambs and the destroyed opening for every gate.

## Baseline pursuit and interception (2026-10-28, COMBAT-016, ENEMY-012)

### Timed direct-contact subset (2026-10-30, COMBAT-016, ENEMY-012)

Game Runtime Settings exposes Minimum Direct Contact Pursuers (2), Maximum Direct Contact
Pursuers (4) and Direct Contact Pursuer Resample Seconds (3). GameSettingsBaker copies them
through CrowdPressure. DirectContactPursuit is an enableable tag on baked enemy roots,
initially disabled. DirectContactPursuitSystem runs after tactics and before surround/chase.
It samples an inclusive count immediately when eligible enemies exist, then once per
configured interval using deterministic Unity.Mathematics.Random state. The sampled count
may repeat. Reversed endpoints are normalized, negatives clamp to zero, and 0..0 disables
this additional subset. The actual count is capped to the eligible population.

COMBAT-016. Wave spawners copy the current RNG state into
`EnemyWaveOwnership.SteeringSeed` after initializing each body, including both
linked endpoints and replacement supplies. This takes no random draw. The same
spawn gets the same navigation delay, alternate goal samples, formation offsets
and contact cooldown sequence across scene loads. When the direct-contact system
first needs a count for a settings owner, it seeds its existing random stream
from the smallest nonzero steering seed among eligible bodies. A change of
membership does not restart this stream. Unseeded populations retain the
entity-based choices. Both physics branches use these same AI systems.

Assignments continuously use the closest active Baselines in the player's territory, by
horizontal distance and entity-index tie break. Player/enemy movement, newly eligible
bodies and vacancies update membership immediately without drawing a new count. The
selector avoids sorting while the farthest selected member still ranks ahead of the
nearest unselected member and the selected count matches its target. When membership
changes, farther members return to ordinary tactics;
ongoing contact commitments still finish. Selected enemies bypass reserve/interception
and surround destinations, targeting the player's current position between contact attempts.
This subset applies in both Regional and Whole Arena modes. It retains normal navigation,
separation, contact range/cooldown/wind-up, committed charge direction and physics. Other
enemies retain their existing tactic allocation; the sampled number is not a global limit
on ordinary contact attacks.

The selection excludes pooled/launched/recovering/defeated bodies, other archetypes, Snakes,
off-room enemies and still-bound pillar groups. Protected-point selection remains authoritative;
an unavailable player clears the subset and resets its sampling interval. Pooling disables
the tag. Empty populations defer the next draw until enemies become eligible again. No
MonoBehaviour stores enemy entities. See Docs/Verification/DirectContactPursuit.md.

### Occupancy-aware surround (2026-10-29)

`EnemyBaker` now also establishes `EnemySurroundAssignment`. `EnemySurroundSystem` runs
between `EnemyCrowdTacticsSystem` and `EnemyChaseSystem`. It owns player-relative surround
reservations for active pursuing Baselines, rather than the former entity-index angle.
Nearest bodies get priority; complete angular inner rings are filled before outer rings.
Valid reservations persist, while outer bodies may move into newly freed inner positions.
An otherwise valid position is reconsidered if its approach lane becomes blocked;
clear lanes take precedence over blocked lanes within the same ring, then nearest travel
distance breaks ties. A completely occupied inner ring still leaves outer waiting positions.
Radii respect each profile's Surround Distance. Slot/ring clearance is at least the
leading Baseline profile's Separation Distance Min and body diameter; authored Surround
Ring Spacing can widen the rings further. Small crowds use a full-circle angular layout.

Occupancy refresh defaults to 0.5 s, sooner after substantial player movement. A spatial
hash of active/recovering enemy bodies rejects occupied points and blocked contact lanes.
Navigation-grid clearance/connected-region checks reject obstacle or unreachable targets;
positions outside arena/room clearance are skipped rather than clamped onto shared edge
points. Pending geometry uses bounded ring/candidate counts. Failed allocations hold the
body's current relative position and retry; contact eligibility is independently governed
by the enemy's authored range and cadence, even when no surround position is available.

Refresh optimisation (2026-11-13, COMBAT-016): actor clearance class, current navigation
region, territory limits and ring dimensions are computed once per refresh. Candidate
offsets are reused for availability, lane checks and the final assignment. A lane query
skips the overlapping spatial-hash cells already checked by its preceding sample; body
tests still use the original full segment and endpoint rules. No values are cached across
refreshes. Reservation checks remain live as each actor claims a slot, preserving sort
order, retained reservations, inner-ring promotion, tie breaks and update cadence.

`EnemyChaseSystem` reads the separate surround assignment only during pursuit. Contact
eligibility was relaxed on 2026-10-30: pursuing Baselines advance their ordinary contact
cadence whenever in Contact Attempt Distance, irrespective of surround arrival or other
enemies in the lane. `EnemyContactCommitment` still owns cooldown, wind-up, direction lock
and duration. Surround positions and clear-lane preferences steer movement between attacks;
`EnemySurroundAssignment` contains no attack-eligibility flag. Existing wind-ups/charges
retain priority and committed directions. `EnemySurroundRouting` supplies
short arc waypoints toward a different side so a rear body does not aim through the player.
The existing navigation and movement systems still own obstacle routes and physics.
Reserve and interception orders, protected-point rules and active local pillar groups
retain their dedicated behavior. Unavailable/ineligible bodies clear their surround state;
pooling explicitly resets it. No additional Mono/ECS bridge or HUD was added.

Game Runtime Settings exposes Surround Reassignment Seconds (0.5) and Surround Movement
Refresh Distance (1.25 m). The latter replaces the misleading Surround Arrival Distance
name, preserving serialized values via FormerlySerializedAs; it triggers early occupancy
refresh after player movement and has no attack-eligibility role. Existing tuning and Whole Arena selection are preserved. Settings
are baked and require rebaking/restart as before. See `Docs/Verification/EnemySurround.md`.

`GameRuntimeSettings.CrowdPressure` bakes into `EnemyCrowdPressureSettings`. The Baseline
attacker cap is replaced by Regional/Whole Arena participation, a 60% pursuit share and
two interception groups. `EnemyBaker` establishes `EnemyCrowdAssignment` on prefab roots.
`EnemyCrowdTacticsSystem` runs after the player bridge/wave spawn and before chase. It
assigns the closest participants to pursuit and divides farther participants by their
current side of player movement into two spatially coherent interception groups.
Each group travels through a fixed lateral waypoint when needed, then toward a fixed
movement-predicted destination. Arrival or timeout changes the order to pursuit, never
territory holding. Targets use bounded prediction and remain inside the enemy's arena
or spawn room; ordinary obstacle navigation still resolves the route.

Orders persist between plans. Lost/launched/recovering members are not replaced during
that interval. The default four-second maneuver is followed by at least two seconds
of closing pressure before another plan; committed Baseline contact attacks finish
across plan boundaries. Populations too small for two four-body interception groups
pursue together. Unavailable players and protected-point mode clear tactical orders;
protected-point attacker selection remains authoritative. Room changes trigger a new
plan; other rooms retain their own concentrated reserves. Pooling clears assignments.

Regional defaults: engage within 45 m, retain engaged membership up to 55 m at replanning.
Whole Arena includes every eligible Baseline in the player's territory. Distant reserves
move to the nearest of six stable arena/room areas, with per-enemy offsets inside a 4 m
radius. Interception defaults: 1.25 s prediction capped at 16 m, 10 m lateral waypoints,
4 m group radius. `EnemyCrowdFormation` owns only this formation geometry.

`EnemyChaseSystem` consumes assignments into `NavigationIntent`/`DesiredMovement`;
`EnemyNavigationSystem` and `EnemyMovementSystem` retain route and physics ownership.
No normal tactic writes transforms or velocities. Special archetype, elite support,
protected-point and pillar overrides remain in their existing systems. Explosives retain
the old allocation with an explicitly named Maximum Approaching Explosives field; its
serialized migration preserves the previous cap (30 in the shared asset). These settings
are baked, so Inspector edits require SubScene rebaking/restart rather than live Mono reads.
Verification is recorded in `Docs/Verification/BaselineCrowdTactics.md`.

## Combat ownership tints (VISION-005, INFO-004, COMBAT-014/015)

`Player Owned Projectile Tint` in `CombatVfxLibrary.asset` supplies the color for returned
Archmage orbs, player-owned Alien Spike and Sporella shots, Mushroom Shooter beams and
their impacts. The Archmage orb receives the color in its ECS base and emission properties,
which the projectile bridge passes to the flight effects.

The same picker colors the Linked Pair tether when its flying leader is player-owned and
the dragon's flame when the dragon is in a player-owned launch. The Trail fill and rim use
the launch owner stored at section emission. A detached Wizard zone captures the triggering
owner from the Wizard's flight or the incoming body and uses it to tint the ground fill, ring,
mist and pollen. The dragon and Trail meshes carry the per-attack tint weight
in UVs for their batched draws. All non-player attacks, launched body speed lines and Dasher
streak particles use authored colors (DRAGON-003, LINK-002/003, TRAIL-002/006, WIZARD-005/006,
CHICKEN-004/007).

## Launch accents (2026-10-28, VISION-004/005/006)

`CombatFeedbackBridgeSystem` observes `EnemyLaunchState` phase/sequence independently of
the throttled impact mailbox. New flights and re-punches reset presentation age and cache
departure direction; repeated contacts do not. `EnemyImpactFeedback` stores this observation
and copied snap tuning. Age advances on unscaled time, including punch hit-stop. Pooling
clears it; suspension consumes the current launch identity so resume cannot replay an accent.
Existing launch sources share the presentation path without changing their gameplay rules.

`PlayerEcsBridge.LaunchReceived` copies position, direction and dimensions to `CombatFeedback`.
Its `LaunchDeparturePool` draws five cream-white puff lobes and three backward strokes in
one bounded mesh (24 slots by default, 48 maximum). At most MaximumImpactsPerFrame new
departures are published per presentation update. Saturation drops decoration. The puff
stays at departure rather than following the body. This replaces trail-slot acquisition dust;
trail starvation/reacquisition cannot replay a departure. Disable, reset and transition clear
the pool; re-enable recreates disposed presentation resources.

The trail bridge additionally copies launch age. `LaunchTrailStyle` applies a per-slot
opacity/brightness envelope through the existing reusable MaterialPropertyBlock and shared
profile texture. Material assets, profiles, tint, width and spatial length remain designer-owned.
`EnemyImpactVisualSystem` composes a volume-preserving directional compression/stretch onto
the current render matrix. This launch-only opt-in also affects animation-driven enemies;
their other procedural tint, flash and gait accents remain bypassed. All pieces share the
current skin-probed centre when available, otherwise the physics centre. Authored transforms,
skin matrices, collision dimensions and velocities retain their existing owners. Exact matrix
restoration prevents accumulated scale on repeated updates or live disable.

`Resources/CombatFeedbackSettings.asset` enables LaunchDeparturePuff, LaunchSpeedLineBoost
and LaunchBodySnap independently. Defaults: 180 ms departure at scale 0.8; 130 ms line boost
with 2x opacity (clamped) and 1.5x brightness; 180 ms body snap with 22% compression and 38%
stretch. Timings/strengths are Inspector tuning. Existing trail settings are preserved.
See [launch accent verification](../Verification/LaunchAccents.md).

## Enemy defeat frame skip (2026-10-27, INFO-004)

Every EnemySpawnSettings exposes Defeat Animation Frames To Skip (default 0).
EnemySpawnProfileBaking copies the value into EnemySpawnProfile; EnemySpawnInitialization
applies it to the spawned owner's EnemyLandingAnimation. EnemyAnimationSystem offsets
defeat sampling by that many baked sample frames, clamps to the final pose, and preserves
normal playback speed. Frames refer to the baked sample grid, not source clip frames.
Nonlethal landing/recovery and gameplay/lifecycle clocks remain unchanged. Pool reuse
retains the owner's profile setting; existing prefab defaults skip no frames.

## Player Dash Accents (2026-10-26, PLAYER-002/005, VISION-005/006)

`CombatFeedback` uses the existing controller dash events and bounded `ImpactParticlePool`
for a backward-facing takeoff fan, short white speed streaks with sparse dust during travel,
and a smaller stopping puff. It caches `PlayerController.DashDirection` at takeoff; presentation
does not infer direction from facing or the previous frame's locomotion velocity.
Movement accents and the deferred end accent run in `LateUpdate`, after the player's resolved
movement. A solid stop suppresses repeated travel streaks while preserving takeoff,
the dash timer and the end puff. The end event occurs before the controller's final displacement, so deferring the
puff places it at the actual endpoint. Reset, suspension and disable clear the pending accent
along with the existing pools. Effects remain finite and use the existing unscaled particle
clock; they introduce no gameplay writes or crowd queries.

`PlayerDashEffectsBuilder` updates the three existing dash prefabs in place through
**Crowd Punch > Player > Rebuild Dash Effects**. It reuses Cartoon FX's `cfxr smoke cloud x4 ab`
material/atlas and the project `CombatParticles` material. Dust expands and slows with eased
curves; streaks shrink and fade within 200 ms. Start/end dust lasts at most 340/270 ms.
`CombatFeedbackSettings.DashMovementInterval` is 45 ms; each effect is still prewarmed eight
times, with at most 16 particles per system. Prefabs remain directly editable. Audio language
and broader camera design remain dependencies of OQ-019/OQ-016.

Verification: the C# build passed with the existing package/deprecation warnings, and Unity
compiled the builder. Live Chapter One checks showed backward-facing wakes during forward,
backward and sideways dashes, then complete particle expiry. A dash-punch check preserved
the committed heading, and the stopping puff matched the resolved player endpoint.

## Comic Impact Accents (2026-10-26, VISION-004/005/006, PLAYER-004/005/009, COMBAT-001/003/012, INFO-004)

`CombatFeedback` now layers `ComicImpactPool` over its existing confirmed-punch,
accepted-player-damage and launched-body-contact events. A direct punch draws one
white-gold flash per punch sequence. The flash tracks the animated fist at the right
middle knuckle, with fallbacks to the wrist and the contact for other rigs. It
renders at the fist's depth by default so the player and scene geometry can obscure
it. Combat Feedback Settings applies 0.5x size then adds 0.5 m padding. Disabling
occlusion projects the flash onto the gameplay camera's near plane while preserving
its screen position and apparent size. Reduced Flashes uses
the same shape in saturated, low-luminance amber. Direct punch contacts still
drive pose deformation and launch accents. Cyan collision bursts and coral player-hit
bursts keep their own outlined shapes, rings and stars.

The pool holds three times `ParticlePoolSizePerEffect` slots (24 with the saved defaults,
clamped to 3-48), renders all live accents through one dynamic vertex-color mesh, and
reuses preallocated vertex/index arrays and cached outlines. Saturation drops background
accents; player damage and punches can replace a collision slot. The existing ECS bridge
still limits emitted impact messages per frame. No enemy entity references cross into
the Mono endpoint. After camera follow and ECS contact delivery, the default world's
`GamePresentationGroup` signals `PlayerEcsBridge.PresentationFinished` once per presentation.
This rebuilds comic billboards and selects the current frame's crowd sound before rendering.
Reset/transition clears the mesh. Disable destroys
its generated resources and re-enable reconstructs them. Existing particle pool children
also use unscaled time so impact particles bloom and expire during hit-stop.

Direct punches, strong body collisions and explosions now share brief HDR accents in
that same mesh. The explosion bridge event also drives the existing pooled ground ring.
Its bright outer band fades inward and still scales to the resolved blast radius.
Reduce Flashes skips the HDR billboards and dims the ring. The pooled punch particles
provide the base flash, sparks and dust. The brighter direct-hit accent starts when
it first draws and sits on the camera-facing side of the contact. At close range, the
avatar's head and hip pose move the core clear of the player's silhouette. The bridge publishes
punches first and fills the remaining frame budget with background contacts. These
effects reuse the campaign bloom pass.

For active HDR display output only, `GameplayGraphics` enables extra combat highlights
unless Reduced Flashes is on (VISION-005/006). The batched punch, collision and blast
cores, chain sparks, blast ring, main link strand and finale vulnerability ring use
this flag. Projectile cores and ribbons, beam and flame centers, spike tips and bomb
stripes read the matching shader global. These accents change RGB only. SDR retains
the original internal HDR rendering, bloom, attack timing, silhouettes and ownership tints.

`CombatCameraFeedback` uses a damped directional spring and additive, decaying trauma
with squared shake strength. The existing remove/apply offset boundary still keeps
feedback out of camera follow history and never rotates aim. Resources settings now use
a 55 ms confirmed-punch freeze, 65 ms accepted-damage freeze, 0.22 m punch kick and
0.075 m maximum trauma shake. Damage accents have a 250 ms real-time retrigger gate;
repeated hazard callbacks still apply health changes but cannot extend the freeze.
Ordinary collisions retain their existing camera distance/strength/cadence gates, and
exceptional chains retain their existing slow-motion gate. The shared time controller
continues to own pause/transition restoration and does not change the fixed timestep.

Turning Reduced Camera Motion on suppresses transient kick, shake, and dash zoom and holds the gameplay camera through clear and failure results
(LOOP-006, PLAYER-004). Gameplay follow and manual aim keep their usual behavior.

`CombatFeedbackSettings.asset` adds `ComicImpactScale` (1; zero disables the new layer),
`CameraMotionScale` (0.75; zero disables impact camera displacement), and `ReduceFlashes`
(false; disables body hit overlays/flashes and uses saturated burst centres). These are
Inspector controls, without additional HUD. Animation-driven enemies still bypass their
existing procedural body deformation and flash. OQ-019's audio language remains unresolved;
this pass adds no audio. OQ-001's target hardware/crowd performance remains unresolved.

Verification: Unity compilation and `dotnet build Assembly-CSharp.csproj --no-restore`
passed with no errors; existing package conflicts/legacy warnings remain. All 11
`CombatFeedbackTests` passed, including saturation/player-accent priority, expiry at
timeScale zero, exact reset, bounded camera restoration and unchanged aiming rotation.
In a temporary legacy Play Mode preview, one arranged seven-body punch emitted one punch
accent and four collision accents, reaching depth three; timeScale reached zero and
returned to one. An accepted damage event followed by 30 immediate callbacks produced one
accent and an unchanged freeze deadline; an eligible punch queued during that freeze.
Rendered gameplay-camera previews of all three accent types were inspected. A synthetic
200-request saturation check held 24 accents and one renderer. The final cached-outline
mesh update measured 1.53 ms mean / 1.78 ms maximum over 100 warmed Editor samples
(13,536 vertices); this excludes GPU rendering, crowd physics and standalone-build cost.
Temporary Play Mode state was discarded and preview assets were removed from Assets.

## Slime Snake Presentation (2026-10-25, SNAKE-001/004/006, INFO-004, VISION-006)

`EnemySnakePrefabBuilder` instantiates the supplied Slime Variant under the existing Snake
physics root, preserving its authored scale (2) and translating only to the capsule floor.
Dedicated Full Cel materials retain the Slime texture and are excluded from monster-atlas repair.
The append-only `EnemyAnimationProfile.Slime` selects Idle, Move Forward In Place, Take Damage,
looping Roll Forward In Place during launch, reverse Die during recovery, and Die on defeat.
Slot 7 samples Spawn using the shared ground-spawn recovery clock. Generic clip vertical root
motion is captured into fixed-root skin matrices, so emergence reaches ground Idle without
moving the physics entity or changing model scale. Non-spawn sampled poses receive only
translation where needed for floor clearance; bounds enclose the complete sampled motion.
Quaternion interpolation retains authored rotation and scale. Additional skinned render entities
are animation-driven and skip procedural deformation and transient hit-color feedback.
`SnakeBodyColor` and per-render `SnakeBodyTintAmount` preserve the authored head texture while protected, then tint only its masked green body after the final attached orb is removed. The cel shader supports per-entity `_SkinColorAmount`; eyes and markings stay textured. `EnemySnakePrefabBuilder.RebuildSegments` replaces only the SnakeOrb visual children, preserving its prefab GUID and spherical physics root. Each segment uses the head's Slime mesh, source scale, cel materials and shared sample asset through `EnemyAnimationProfile.SlimeSegment`. The model is centred on its physics body; existing segment-radius scaling remains on that body. The tail motor publishes presentation movement intent, while attached animation reads the head's emergence clock without changing segment combat state. Released models use authored roll playback and retain their masked vulnerable body color. Protected segment models keep the same source texture as the head. `SnakeSettings` retains serialized radius/spacing fields and adds `segmentHeightOffset` (default -0.4m). Spawning and the tail motor set attached orb ground planes to head Y plus that offset; the existing pre/post-physics projection enforces it without changing head scale or horizontal collision response. Detached orbs retain their release plane. `SnakeContactSystem` suppresses attached-to-attached solver contacts across all Snakes; detached projectile owner/bounce rules remain unchanged. The tail motor keeps steering during the head's ground-spawn recovery so other crowd contacts cannot leave it unsteered during emergence. All severing,
protection, contact damage, aiming, wave counts and cleanup remain owned by existing systems.


Status: Repository snapshot
Last inspected: 2026-10-15
Unity: 6000.3.10f1

This document describes what exists now. It is not a desired future architecture and does not make prototype behavior into a design requirement.

## Pillar landing and boss-contact effects (2026-11-05, PILLAR-003/005/006, VISION-005/006)

`FallingPillarBaker` supplies `PillarFeedbackState`, separate from damage/contact
history. `PillarImpactEffectSystem` observes the authoritative fall sequence,
ground angle and successful boss-contact flag in `GamePresentationGroup`. It
publishes one landing span and one boss hit per fall through
`PlayerEcsBridge.PillarImpactReceived`. The collision system captures the boss body
anchor at the moment damage is accepted. `CombatFeedback` uses that anchor for an
outlined cream-and-amber burst and uses the landing span to place outward dust
plumes along both sides of the column. The camera impulse attenuates from the
nearest point of the span and respects the Camera Motion preference. Pillar
feedback can finish during the level-clear shot. Restart, pause, transition and
disable clear the pooled effects.

## Goblin Giant Dino Presentation (2026-10-25, PILLAR-001/006, VISION-005/006)

Campaign 10 and 50 pillars use fitted KayKit `pillar.fbx` geometry authored by
`DinoPillarVisualBuilder` (2026-11-05, PILLAR-002/003/005/006, VISION-005/006).
The existing base pivot and settings-driven 3 x 18 x 3 m envelope are preserved;
only plain shaft spans stretch, retaining the bevelled caps and middle collar.
Stone, collar and brass are separate single-material renderers so every rendered
piece receives `PillarVisualOwner` and the existing ECS phase tint. Chapter-owned
pigment copies use local Painted Foundry mapping, with limestone/sage/aged brass in
40 and ash/slate/brass in 80. No collision, navigation, timing or runtime system
ownership changes. See `Docs/Verification/KayKitDinoPillars.md`.

`DinoModelBuilder` replaces Dino's visual in Campaign 10/50 and legacy Gauntlet 22 with
`Goblin Giant Armored Variant.prefab`. Every authored transform scale is preserved.
Only translation grounds the sampled geometry, including defeat. The body and five rigid
accessories use sampled ECS skinning, dedicated source-textured Full Cel materials and LOD0.
The level builder and general boss appearance migration reuse this model builder.

`DinoAnimationSystem` samples Block during chase and burst. During the 0.4-second
campaign warning the baked Block pose tips the spine and shield forward together.
Take Damage spans stagger and Die plays once on defeat. The forward leg cycle comes from
the Giant's Run Forward In Place clip. Other directions use the existing directional jogs.
Forward and diagonal samples align the swing foot as the boss turns. Small movements fade
in the leg overlay during acceleration and contact. Boss-local velocity sets stride direction
and cadence, reaching Max Leg Animation Speed at the fastest configured burst.
Quaternion interpolation preserves mirrored
equipment and bone scale. Boss tint pulses and procedural squash/stretch are removed;
`EnemyAnimationGroundingSystem` measures Dino's blended mesh after standing turns and
plants its lowest point just above the arena floor. Baked equipment links share the skin
translation and the renderer bounds follow it. `DinoPresentationSystem` publishes dash motion
to `CombatFeedback`, which uses the shared comic mesh pool for takeoff dust and travel streaks.
Collision, pursuit,
stage timings, pillar damage, supporting waves, health UI and resets remain ECS-owned.

The Elite and Dino moving leg assets use CPJ2, extending CPJ1 with sampled model-space pelvis
poses and embedded measured stride distances. `GoblinJogSampling` limits inward upper-leg
adduction for Dino and uses `EliteJogRetargeting` for the Elite. Source FBXs and player clips
are unchanged. During locomotion, `ChickenSkinPose.JogHip` uses the jog pelvis orientation
while retaining the action's horizontal position and scale. Dino keeps the action height.
The same resolved frame drives the full leg chain. This prevents moving Sweep/Block pelvis twist
from crossing or narrowing the feet. Old CPJ1 assets retain their original pelvis behavior.
The focused `Fix Elite And Dino Jog Pelvis` action updates shared samples through preview
objects without saving scenes/prefabs; embedded strides keep distance-based gait in sync.

## Elite And Dino Standing Turns (2026-10-30, INFO-004, ENEMY-009, PILLAR-006)

The Elite prefab and Campaign 40/80 Dino bodies opt into `EnemyAnimationAuthoring.StandingTurnSamples`.
`StandingTurnSampling` retargets the exact player Left/Right Turn clips to each Humanoid rig,
storing only complete leg chains relative to their source pelvis in CPT1 sample assets. Existing
CPA3 combat/locomotion and CPJ1 jog data remain unchanged. The Elite/Dino rebuilders reapply this setup.
`StandingTurnBaker` validates clip/mesh/avatar dependencies and bone order, then adds immutable
`StandingTurnAnimation` data and separate `StandingTurnPlayback` only to the opted-in body entity.

`StandingTurnAnimationSystem` runs after Enemy/Dino animation, before GPU deformation. Actual
owner yaw selects left/right while resolved planar speed is at most 0.03 m/s. Defaults match
the player: 10-degree accumulated yaw, 15 degrees/second, 0.2-second entry, 0.06-second stop
delay and 0.08-second exit. Dino leg samples follow the current authored pelvis. Elite turns
retain the source ankle paths with the Giant's idle boot orientation and use the first idle
pelvis pose as their floor reference. Upper-body, pelvis and equipment matrices are untouched.
Resampling the base leg pose prevents a second
exponential exit tail. Locomotion, Elite Sweep/hit/lifecycle states, and Dino stagger/defeat
clear the overlay. Pooled yaw cannot carry into reuse, and Dino reset clears the extra playback.
No runtime structural change, Mono-to-ECS query or gameplay/physics write is introduced.

## Goblin Trooper Armored (2026-10-24, ENEMY-014, INFO-004/006, VISION-006)

`EnemyArmoredPrefabBuilder` retains ArmoredEnemy.prefab and its original physics root,
instantiating the supplied Goblin Trooper Armored Variant at its authored scale.
Alignment uses translation only. CPA3 slots 0/1/2 retarget Giant Idle/Walk/Run onto
its Humanoid avatar; Trooper clips supply damage, reverse-Die rise, Spawn, Block,
Jump In Place and Die. `GoblinArmored` follows the Goblin lifecycle, with Block
(slot 8) overriding protected active poses and CPJ1 directional jogs replacing only
legs below the original pelvis. Gait uses resolved planar velocity and measured stride;
rotation interpolation preserves sampled scale. Spawn, launch, recovery and defeat
bypass jogs. Armor hit sequence changes restart Block or Take Damage after the final
shield loss. Spawn From Ground is enabled and uses the authored Spawn duration.

Rigid equipment becomes one-bone sampled skins. `EnemyAnimationAuthoring.ArmorStagesRequired`
bakes `EnemyArmorVisual` onto the animation source and additional submesh render entities.
`EnemyArmorVisualSystem` runs after animation playback. Helmet 05 requires two stages and
Shield 01 one. Baked `EnemyArmorDebris` on each one-bone equipment source captures the
world-space skin pose when its stage is lost, then applies cosmetic gravity, outward motion
and tumbling for 1.6 seconds. `SkinMatrix` compensates for subsequent model-root motion;
render bounds follow the detached mesh. `EnemyArmorVisual.Animation` shares that source
state with all additional submesh render entities. By default `MaterialMeshInfo` blinks at
0.13-second intervals after 0.25 seconds. With Reduced Flashes, the visibility job keeps
debris visible until the same expiry. No debris physics bodies or
runtime structural changes are added. Disabled-render queries still see broken equipment;
pooling/lifetime changes clear debris and fresh armor restores both on reuse/restart.
Dedicated GoblinArmored materials retain
the pack texture under Full Cel and are protected from monster-atlas refresh. The
animation-driven flag suppresses tint, flash and procedural deformation. The health
canvas no longer creates or publishes shield indicators; Armored remains excluded from
individual health bars. Armor gameplay and collision ownership are unchanged.

## Goblin Giant Elite (2026-10-24, ENEMY-009, INFO-004/006, VISION-006)

Elite defeat starts the Die motion at frame zero. The baked landing metadata links
to the sampled visual and records the clip duration. Instantiation remaps that link
to the spawned visual. Spawn profiles publish the optional frame offset separately.
Pooling and level results wait
for both that duration and confirmation that the animation has sampled its final
pose, including when presentation starts late. Defeat accounting runs at zero health.

`EnemyElitePrefabBuilder` retains `EliteEnemy.prefab` and its physics footprint while
instantiating the supplied Goblin Giant Elite Variant at its authored scale. Translation
aligns the visual floor with the capsule floor. The Humanoid Giant clips are sampled
into the existing 11-motion format; slots 3/4 use Sweep Attack, 5 Take Damage, 6 reverse
Die, 7 Spawn and 10 Die. `EnemyAnimationProfile.Goblin` uses the existing animation-driven
visual flag, suppressing material pulses and procedural shake/squash. Dedicated
`GoblinElite` materials preserve the source texture under `CrowdPunch/Cel/Enemy` and
are excluded from monster-atlas replacement. Spawn From Ground is enabled in the
Elite settings and reuses the warning, ground locking and respawn path.

`GoblinJogSampling` generates Elite pelvis-relative leg samples. At export,
`EliteJogRetargeting` aligns left-foot contact across the directional jogs and solves
both knees with the Giant's bone lengths and idle boot orientation. The model's sampled
floor at Y=0 sits at the capsule bottom. During movement the sampled pelvis height
translates the entire skin together so the independent upper-body clock cannot lift
the supporting foot. Rotation and scale interpolate separately. No runtime IK or
physics transform changes are required.

Elite locomotion reads resolved planar `PhysicsVelocity` after simulation, expressed
relative to current facing. It uses full directional leg poses even during slow setup
adjustments and keeps stepping through residual braking motion; an old contact-attempt
flag cannot suppress this layer. Direction changes do not vector-blend through idle.
`GoblinJogSampling` measures both feet's projected travel for each of the eight retargeted
jogs at authored scale and stores `EnemyAnimationAuthoring.JogCycleDistances` on the
prefab. The baker adds those distances to `EnemyJogSamples`; Elite gait phase advances
by actual travel divided by the blended directional stride, independent of the authored
maximum movement speed. Idle/blocked bodies stop locomotion. Baseline and Ranged retain
their existing playback path; spawn, recovery, defeat and authored upper-body poses
keep their existing ownership.

`EnemyAnimationAuthoring.MaxLegAnimationSpeed` caps jog playback relative to the original
blended clip duration (1 = original speed, 2 = double, 0 = unlimited). It is baked into
`EnemyAnimation` and clamps only gait phase advancement. The Elite prefab defaults to
2, and rebuilding it preserves the saved cap. Physical movement and upper-body clocks
are independent; reaching a low cap can permit foot sliding at higher travel speeds.

`ElitePunchSystem` enters `CommittedSweep` only after valid staging/alignment and
effect eligibility. It owns elapsed sweep time, normalized pose progress, one-shot
launch state, target reservation and committed direction. Setup revalidation and
navigation recovery no longer run during the committed animation. Crowd support holds
the selected projectile's staging position, and facing preserves the committed yaw.
The selected live projectile bypasses punch-volume and active/recovering/launched
eligibility changes at contact; other area victims retain ordinary geometry and flags.
Armor, defeat and pooling gates remain authoritative. Presentation reads sweep progress
and the release flag directly. Damage queues the authored hurt pose during wind-up.
An active hurt reaction takes over immediately after release and suppresses the rest of
that sweep's visible follow-through. The AI advances its existing cooldown clock on
schedule. Wind Up Duration retimes anticipation to the original Enemy Launch Frame.
The builder records the clip's last frame and frame rate for the Inspector slider
and baked timing.

## Chicken Proximity Cast And Teleport (2026-10-24, CHICKEN-002/006/007)

The default proximity response during Pause now plays the supplied full-body Cast Spell (1s),
then teleports to the farthest corner of the collider-inset rectangular arena relative to the
player's current position. The existing finish-pause alternative and committed shot/rush cycle
remain available. `ChickenCastTuning` owns the cast duration; the model builder samples motion 5
and serializes its clip duration in all three settings assets. AI advances Cast to a transient
Teleport phase. `ChickenTeleportSystem`, between AI and movement before physics world build,
owns the discontinuous position write, clears velocity and contact sweep history, preserves scale
and height, and resumes Pause. Ordinary movement remains velocity-owned. Cast contact uses the
existing health/protection/push bridge; no teleport path sweep is damaging. Hits and defeat cancel
the action through the existing phase transition. Cast animation bypasses directional jog masking.

## Goblin Chicken Boss Presentation (2026-10-24, CHICKEN-001/007, INFO-004, VISION-006)

Elastic plays a deep creature grunt for each accepted hit. Teleporting publishes separate
departure and arrival cues from the actual teleport sequence and positions (CHICKEN-002/005/007).
`ChickenFeedbackSystem` consumes the two committed endpoints for a violet closing blink at departure
and an opening blink at arrival. A swept returned orb carries its contact point through damage
resolution to an amber and violet comic burst. Only an accepted hit queues that burst, including
the finishing hit (CHICKEN-002/004/007).
Quiet projectile loops follow the existing projectile samples. The nearest eight shots
use pooled voices, with a small pitch rise after player redirection and a fade on removal.
The punch acknowledgement carries the first redirected shot's contact position for the
separate redirect snap, including shots that disappear before presentation (CHICKEN-003/004).
Wall bounces and crowd contacts play a short impact cue. Contact that consumes a shot on
the player or boss plays a thump with a discharge tail, including when protection rejects
damage. The discharge can finish over results after a lethal hit. Lifetime expiry uses its
existing visual burst (CHICKEN-003/004).

`ChickenModelBuilder` replaces Chicken presentation in Campaign 30/70 and Gauntlet 20 with the
supplied Giant Wizard prefab at authored scale and Giant-pack Humanoid clips. CPA3 body, shoulder,
hat and wand samples remain ECS-owned; CPJ1 directional jogs override only legs below the
original pelvis. `ChickenSkinPose` preserves authored scales through rotation interpolation.
There are no phase tints or procedural deformation. Textured dedicated Full Cel materials are
protected from monster-atlas refresh. Simulation and Sweep playback share the configured
zero-based projectile release frame; `ShotSequence` preserves upper-body follow-through during
the immediate rush. Rush facing follows the current player independently of the committed
destination; the existing physics angular velocity applies yaw and the jog layer supplies backward
or sideways steps. Pause and Cast track current player facing too. During Pause, the movement
system writes signed idle yaw rate to `ChickenTurnState`. The baker adds presentation-only
`ChickenAnimationTuning` and `ChickenTurnPlayback` to each boss. A single per-boss clock filters
small yaw before selecting leg-only Turn Left/Right (samples 6/7), and feeds identical turn
direction/weight to every body/equipment renderer. Campaign 20/60 serialize a 10-degree trigger,
15-degree/second minimum rate, 0.2-second entry, 0.06-second stop delay and 0.08-second exit.
Returning to idle does not wait for a complete turn clip or an additional exponential blend tail.
The existing jog leg mask selects the bones; turn legs are composed under the Idle pelvis.
Turn sample slots 6/7 share the player's `PlayerLeftTurn.anim` and `PlayerRightTurn.anim`
assets, retargeted through the Giant's Humanoid avatar. `ApplyPlayerStandingTurns` updates
the shared Chicken controller and body/equipment samples in a preview scene, so Campaign
20/60 and legacy Chicken inherit the clips without replacing models or saving scene state.
Jog direction and magnitude blend separately, so movement reversals retain their stride weight
instead of briefly pulling the legs toward idle. This shared path also applies to legacy Chicken.
Upper-body and equipment skin matrices share a continuous Idle clock, including on direction
changes and turn restarts. Cast/Sweep override idle turning. Export removes residual authored body yaw
relative to frame zero, preventing a second rotation on top of physics facing. Reset clears turn
state, turn weight and sampled playback. Paired releases retain minimum spacing, and hit/defeat cancel the Sweep.
Model alignment uses translation only. See `ChickenBoss.md` and `../Verification/GoblinChicken.md`.

## Goblin Minion Dasher Presentation (2026-10-23, ENEMY-005..008, INFO-004, VISION-006)

`EnemyDasherPrefabBuilder` instantiates the supplied Goblin Minion prefab inside the
existing Dasher physics root, preserving authored scale and the shared prefab GUID.
Its 11-motion samples use Idle, Walk Forward In Place, Run Forward In Place, Roll Forward In Place
twice (preparation/dash), Take Damage, reverse Die (rise), Spawn, Look Around (dash
recovery), Roll Forward In Place (launched) and Die. Preparation loops with playback increasing
from 1x to 3x through the telegraph clock; the committed dash keeps the continuous roll phase
and 3x speed, including obstruction redirects. These are presentation rates only.
The Dasher audio pool consumes roll samples from the telegraph bridge. The intentional dash
ramps to full intensity and the 3x roll rate during preparation. Player-owned launches play the
same full-intensity roll and motion immediately. Enemy- and boss-owned launches use the base-rate roll and shared defeat/rise
recovery. Four voices cover the nearest audible Dashers (ENEMY-005/007, VISION-005).

`DasherMovementSystem` applies both committed dashes after combat impulses. A new player launch
locks its direction from the launch impulse and resets the distance budget. Both modes use the
same speed, travel distance, room limits and post-solver obstruction redirect. The launch's
ownership and sequence enable the swept enemy hits, while ordinary enemy solver contacts stay
disabled. The trajectory preview forecasts that same committed dash, with Unity Physics resolving
actual obstructions. When the dash stops, `EnemyRecoverySystem` resolves deferred defeat or
uses the authored dash recovery duration. Fresh punches restart the dash and its hit eligibility.
Animation writes only skin matrices. Dasher pose interpolation uses quaternion slerp
and retains the sampled bone scales, avoiding the shrinking caused by linearly
blending rotated matrix axes. Runtime spawning preserves the game prefab's authored proportions,
including uniform artist sizing; it does not add an archetype-specific PostTransformMatrix.
`EnemyVisualOwner.AnimationDriven` suppresses
body tints, flashes, bobbing, shaking and squash. Dasher also bypasses the shared launch body snap,
keeping its prefab scale throughout flight. The obsolete grey-box
`DasherPresentationSystem` was removed; its bridge/impact ordering now follows
`EnemyReadabilitySystem`. Dedicated materials retain the pack texture with the
production `CrowdPunch/Cel/Enemy` shader and are protected from monster-atlas refreshes.
LOD0 and disabled moving-mesh shadow casting preserve the established rendering policy.
The model is aligned to the unchanged capsule floor through translation only.

## Goblin Baseline Presentation (2026-10-22, ENEMY-012, INFO-004, VISION-006)

`EnemyBaselinePrefabBuilder` retains the shared `EnemyBaseline.prefab` identity and physics
root while instantiating the user-authored Goblin Trooper variant as its visual source.
The pack's Humanoid clips are evaluated through its avatar in the Editor into the existing
11-motion, 32-frame sampled skinning format. `EnemyAnimationProfile.Goblin` selects idle,
walk/run, charging Run Forward, damage, airborne jump, Die and reverse-Die rise.
Both Goblin profiles hold motion 9 at the original Jump In Place frame 6 (6/30 seconds),
with identical matrices across all 32 samples. Playback uses the first sample without
advancing and tips the skin 90 degrees top-forward around LaunchPivot. Both prefab
builders configure the owner-centred pivot and include the tipped pose in render bounds.
Body and one-bone equipment use the same pose/pivot; owner yaw and physics keep their
existing responsibilities. Existing prefabs were updated in place, preserving authored scale.
Recovery divides the existing recovery clock between fall and rise; no gameplay clock or
physics transform is owned by animation. The mace is converted from a rigid hand attachment
to a one-bone skinned mesh so the same sampled ECS path animates its attachment.

Skinned render entities carry `EnemyVisualOwner.AnimationDriven`. Readability writes a
neutral material multiplier and impact presentation skips procedural deformation/flashes
for those entities. Other enemy profiles retain their existing feedback. Goblin-owned
materials retain the supplied textures under `CrowdPunch/Cel/Enemy` and are excluded from
the Ultimate Monsters atlas refresh. Source prefabs and imported pack materials are preserved.
The common spawn settings continue referencing the shared baseline prefab, including boss
ammunition and campaign waves. No runtime Animator or additional Mono-to-ECS bridge is added.

Both Goblin bodies optionally reference `EnemyAnimationAuthoring.JogSamples`. The Editor's
`GoblinJogSampling` retargets the existing `EnemyMovement.controller` and its eight directional
jog clips from `Animation/` onto the supplied Humanoid rig. CPJ1 blobs store only the eight
thigh/calf/foot/toe skin matrices relative to the pelvis, plus the pelvis bind inverse.
`EnemyAnimationBaker` validates the controller/mesh/avatar hash and bakes `EnemyJogSamples`.
The normal Goblin pose is evaluated first. While Active, the same animation job blends the
jog directions relative to owner facing, smooths movement weight, and composes the masked
legs below the original pelvis. Upper-body matrices and hand/head equipment stay on their
original pose, including contact attacks and ranged Cut Attack. A separate jog phase keeps
the gait continuous when upper actions change. Spawn, launch, recovery, defeat and Baseline contact charges bypass
the leg layer. Charges loop the supplied full-body Run Forward motion (slot 2); preparation
uses idle rather than Cut Attack. Ranged anticipation and projectile-release poses retain
their existing mapping. `EnemyFacingSystem` faces charging Baselines along planar physics
velocity, falling back to movement intent and committed direction at rest. It does not
modify launch/charge velocity, direction commitment or contact timing. No animation layer changes physics or owner transforms (INFO-004, ENEMY-002/012).
**Crowd Punch > Animation > Apply Goblin Jog Legs** updates existing prefabs in place without
rebuilding their original samples or model transforms; both prefab builders also configure
the leg samples for future explicit rebuilds. Render bounds include the leg-motion envelope.

## Chapter Eight Citadel Presentation (2026-10-21, VISION-004..006)

`ChapterEightCitadelBuilder` dresses saved Campaign 71-80 scenes. Chapter-owned
assets and scenery supply quiet ash paving, charcoal fortress galleries, muted red
banners, brass seals, complete gatehouses and a continuous volcanic horizon. The
seven existing level-74 sectors receive distinct roadside landmarks. Levels 75/77,
78, 79 and 80 retain their protected lanes, muster ground, terrace and round
Gatekeeper court.
Exterior padding follows the full route haze range, including level 74.
All decoration remains outside combat and has no colliders. Decorative materials
use the existing scoped camera cutaway; gameplay floors and objectives do not.

`HarvestPrint` applies Ember Crown at full strength on Campaign 71-80. The
gameplay camera uses the live perimeter for paving and the saved fortress
walls for scenery extents, keeping the long route and level 80's 19 m round
court distinct from their surroundings. Art Lab tests check the rock masks
against the baked encounter sources. The camera restores the original lighting
and rigid banners after drawing. Reduced Effects freezes the added motion.
The level 78 Art Lab window temporarily overrides these chapter defaults.

`ChapterEightCitadelObjectives` uses existing barricade, exit-cue, rotating-cover
and shell-fragment authoring. `ChapterEightReliquaryVisuals` owns level 76's royal
shell/core skin, fragments and branching damage. `ChapterEightProtectedPointVisuals`
marks the exact authored zones in levels 75/77 with flush turquoise stone and supply
inlays. No new gameplay state, ECS bridge, timer or objective rule is introduced.
Chapter 8 contains no cargo-track objective. The painted shader's opt-in
`_MultiplyEntityColor` mode lets the owned PillarStone/PillarBrass materials retain
their pigment under the existing Dino pillar phase flashes. Its default is zero,
so earlier skins keep their established replacement-tint behavior. No ECS data or
Dino phase logic changes.

`GroundHazardStyle.Citadel` appends a serialized presentation style for heated ash
masonry. The existing phase owner and bounded particle geometry retain full-area
warning, cooling wisps, active flame/ember and unload/reset behavior. Other chapter
styles retain their material flags. `CampaignShadowBake` selects chapter-owned
metric box charts and lower-density exterior/skyline charts only for this output.
Native shadowmasks, probes, receiver bindings and `BakedShadowLighting` use the
existing lifetime/restore path. Surface refresh preserves material GUIDs, source
references, shadow masks and chart transforms. Verification is recorded in
`Docs/Verification/ChapterEightCitadel.md`.

## Chapter Seven Vault Presentation (2026-10-21, VISION-004..006)

`ChapterSevenVaultBuilder` dresses the saved Campaign 61-70 scenes without rebuilding
encounters. `ChapterSevenVaultAssets` owns the painted slate, frost, ivory, brass and
crystal recipes and copied texture import settings. `ChapterSevenVaultScenery` composes
noncolliding vault galleries, complete arched entrances, frozen buttresses, imported
castle towers and two continuous glacial skyline layers outside the combat envelope.
The original collision-aligned floor remains the visible gameplay surface. Decorative
materials opt into the existing camera cutaway; floors and objectives remain excluded.

`HarvestPrint` applies Polar Light at full strength to Campaign 61-70. The gameplay
camera scopes the dawn key and character fill to its render. The shared boundary
pass supports Shell Island's 20 edges and uses the court center and half size to
align the galleries on the long Side Door route. `VaultPrisms` builds one temporary
mesh from the saved frost crowns and locates the vault doors, towers and exposed
spires when the scene changes. The ice overlay uses rock footprints checked against
the baked subscene sources by `ArtLabTests`. Fire, cargo and objective cues retain
their own rendering. Reduced Effects holds the added motion still. The Level 68
Art Lab window overrides only Shifting Front and closing it restores these defaults.

`ChapterSevenVaultSnow` authors one native ParticleSystem in each main scene, covering
the complete court/route and adjacent scenery. Its unlit faceted-flake shader uses
ice-blue bevels, antialiased edges, fog and near-camera fading. The emitter prewarms,
uses scaled time and world simulation, and varies falling speed, drift and tumble.
Area-scaled emission is capped at 100 flakes/second and 1,024 live flakes per scene.
It adds no runtime script, ECS state, particle collision, light or caster shadow.
Snow unloads with the level; adding it does not modify baked receivers or geometry.

`ChapterSevenVaultObjectives` binds segmented masonry, branching damage and exit cues
to existing authoring. `ChapterSevenReliquaryVisuals`/`ChapterSevenReliquaryMeshes` skin
the existing shell/core phases and fragment motion. `CampaignCargoTrackVisuals.ApplyVault`
supplies a complete crystal transfer carrier, attached cargo, rollers, rail hardware
and the existing docking-state colours on level 69. Cover panels retain their original
geometry, gap and pause response. No new gameplay state or bridge is introduced.

`GroundHazardStyle.Vault` is appended to the serialized presentation enum. Its heated
frost-stone paving uses the original footprint and phase; the existing bounded cartoon
particle renderer supplies cooling wisps, warning smoke and active flames/embers.
Damage, clocks, navigation and safe spawning are unchanged (GROUND-001..007).

The chapter owns its sky, post profile and explicit `CampaignShadowBake` output under
`Data/ChapterSevenVault`. The bake gives exterior earth/skyline appropriately low chart
density, excludes changing objectives by component responsibility and binds ECS floor
shadow masks. `BakedShadowLighting` and `CelLevelLighting` retain scene-lifetime pipeline,
probe and atmosphere restoration. Surface refresh preserves receiver masks, chart
transforms, source references and material GUIDs. Verification:
`Docs/Verification/ChapterSevenVault.md`.

`ChapterSevenVaultShadows` gives static box scenery physically proportioned UV2 islands
and higher local chart density through the explicit chapter bake. Each outside box face
is divided into at-most-12m patches without internal caps; transforms, outer surfaces
and gameplay colliders are preserved. The UV recipe shares meshes by physical dimensions.
Other chapters retain their existing unwrap path and density. `ChapterSevenVaultJoints`
fits return-wall spans between the real front/rear slabs, removing exposed coplanar
overlaps in existing scenes and future dressing without relocating landmarks.

## Chapter Six Canyon Presentation (VISION-004..006)

`ChapterSixCanyonBuilder` owns Campaign 51-60's Sunscarred Canyon Outpost
presentation through chapter-owned surfaces, scenery, objectives and atmosphere.
Cool grey combat stone sits within warm sandstone service yards, cisterns,
faded blue awnings, stationary windwheels and a continuous layered mesa horizon.
Each stage has its own landmark; stage 56 retains its five authored sectors.
Decorative geometry is noncolliding and uses the production painted shader's
scoped camera cutaway, continuous pigment and baked receiver contracts.
The dry daylight profile uses distance haze sized from the entire arena bounds.
`HarvestPrint` applies High Noon at full strength to Campaign 51-60. The camera
uses the playable perimeter for the limestone paving and woven trim. It draws
the mesas, sandstone and drifting dust before transparent hazard warnings.
`CanyonWindworks` fits one temporary mesh to each scene's towers and canvas.
The gameplay camera hides the static hubs and sails in 53, 56 and 60 while it
draws the replacements, then restores them and the original lighting.
Reduced Effects freezes the added motion. The Level 58 Art Lab window can
override this look for Moving Batteries alone.
`ChapterSixCanyonDust` authors four native ParticleSystems in a separate
scene root around the combat bounds. A chapter-owned procedural unlit shader
draws flattened, two-tone sand puffs. World-space tangential/outward drift and
short lifetimes keep the complete puffs off the combat floor. The effects use
scaled time, have a combined 128-particle cap, and cast no shadows or collision.
No custom runtime component or ECS ownership changes are introduced.
`ChapterSixCanyonPropClearance` separates decorative supply chests and cactus
assemblies from architecture, yard walls and each other, retaining 0.2 m of
clearance and excluding the expanded combat bounds. Straps translate with their
chest. The deterministic Editor-only pass runs during dressing and can refresh
existing scenery; it adds no runtime components or colliders.
Level 52 uses a chapter-owned ear-clipped visible floor mesh with separated cap/side
normals. The campaign floor collider supplies the resized indented outline to the
visible surface. Both meshes are triangulated from that outline, preserving the
same walkable area and floor height.
`CampaignShadowBake` writes chapter-owned UV2 meshes, masks and probes, with
reduced chart density for the exterior ground and mesa rim. Surface refreshes
preserve receiver source, mask and chart bindings without rebuilding scenery.

`ChapterSixCisternVisuals` uses the existing shell fragment/state presentation
for level 51. Barricades and reversing cover reuse branching fracture geometry;
`CampaignCargoTrackVisuals.ApplyCanyon` owns level 54's complete ore carrier,
rails and socket. Level 57's flush turquoise supply inlay derives its edge
from the actual protected zone. `GroundHazardStyle.Canyon` opts into scorched
sandstone and the existing bounded phase-driven cartoon particle system.
Footprints, clocks, damage, ECS ownership, bridge data and update order are unchanged.
See `Docs/Verification/ChapterSixCanyon.md` for verification scope.

## Chapter Five Necropolis Presentation (VISION-004..006)

`ChapterFiveNecropolisBuilder` owns the saved Campaign 41-50 presentation through
chapter-specific surface, scenery, objective and atmosphere recipes. Memorial
gardens, connected cemetery walls, mausoleums, bell towers and a closed wooded
ridge sit outside the complete authored floor envelope. The existing production
painted shader supplies continuous pigment, decorative cutaways, DOTS and baking
passes. The chapter uses purple painted light, darker decorative masonry and a
scoped purple dusk profile. It reuses Chapter Four's floor-outline scenery fog:
exterior earth and decoration fade into purple banks while combat floors and
dynamic objective cues remain outside the fog material roles.
For VISION-005/006, `CelLevelLighting` gives the player and enemy cel shaders
0.07 extra texture-colored fill in their shaded bands. It restores the prior
shader value on scene unload. The terrain, atmosphere and effect shaders keep
their own lighting.
`CelLevelLighting.sceneryHazeDepth` defaults to a 24 m fade. Chapter Five selects
48 m and uses material role 3 for exterior ground and decoration. Painted detail
fades toward a purple silhouette 12–32 m beyond the floor outline. The low bank
obscures exterior ground. An exponential distance fade leaves the ridge and trees
faintly visible at 48 m and blends them toward the horizon as distance increases.
The Necropolis bank and distance haze rise and recede together on a smooth
14-second cycle. The bank top ranges from 3.35 m to 5.65 m above the exterior
ground. The scenery builder reserves each stage's landmarks first, then spaces
the remaining prop assemblies at least 0.5 m apart in plan view.
`CampaignShadowBake` writes owned UV2 meshes and explicit ECS receiver bindings;
large exterior earth and the ridge use reduced chart density. Surface refreshes
retain material GUIDs and receiver mask/chart/source bindings without rebuilding
the environment.

Gate/core pieces use existing barricade state and branching fracture meshes.
`CampaignCargoTrackVisuals.ApplyNecropolis` skins level 46's complete cart and
rails using owned materials; earlier chapter recipes retain their behavior.
Level 47's protected endpoint uses flush stone paving and a memorial laurel inlay
whose marked outside edge matches the authored breach rectangle.
`GroundHazardStyle.Necropolis` adds staggered scorched paving to the existing
footprint shader and opts into the existing bounded phase-driven particle system.
Gameplay, phase clocks, footprint ownership, bridge data and update order are
unchanged. See `Docs/Verification/ChapterFiveNecropolis.md` for verification scope.

## Chapter Four Observatory Presentation (VISION-004..006)

`ChapterFourObservatoryBuilder` edits the saved 31-40 scenes through chapter-owned
surface, scenery, structure and objective recipes. It preserves gameplay authoring
and physical transforms and rejects accidental re-dressing; surface/atmosphere
refreshes preserve approved placement and explicit baked receiver mask/chart/source
bindings. `CampaignShadowBake` accepts the explicit chapter scene list and writes
owned UV2 meshes and receivers. Large exterior ground and the wooded horizon use
reduced chart density; moving objectives and cues remain excluded from fixed casts.
`ChapterFourObservatoryRoofs` fits a single continuous gallery cap to the actual
masonry vertices in building-local axes, including return walls and a small overhang.
The recessed limestone frieze closes the top of the gallery while leaving the arch
openings and broken foreground stonework visible. The scoped refresh also separates
armillary hoops and gives landmarks clearance from neighboring buildings and trees.
Changes to fixed scenery geometry use the existing chapter shadow bake.

`CampaignCargoTrackVisuals.ApplyObservatory` extends the existing cargo recipe to
32/39 with owned palettes, retaining its original 19/26 behavior. Gate/core fractures
reuse the existing generator with an explicit output folder. Level 37's relic skin
uses existing shell fragment and barricade presentation data; level 36's protected
point is a noncolliding flush constellation inlay.

`GroundHazardStyle.Observatory` is appended to the presentation-only style enum.
The ground presentation system passes that style to the existing footprint shader
for heated ceramic tiles. The existing bounded particle system now accepts both
Quarry and Observatory styles, with the same phase, sampling and lifecycle owners.
No gameplay system, input bridge, hazard clock or Mono/ECS ownership changes.
`CelLevelLighting` also owns Chapter Four's optional scenery-only haze for the
scene's lifetime. Serialized counterclockwise XZ outlines of each convex playable
floor define the arena union. `SceneryHazeFloorOutline` extracts them from world-space
mesh vertices during atmosphere authoring; no runtime geometry queries are needed.
The shader measures distance to these edges, so angled borders retain the same
fog offset as axis-aligned borders. Combined floor bounds remain a fallback for
older scenes without outlines. An
opt-in Painted Foundry material role submerges nearby decoration in dense low sage
fog, fading both distant scenery and exterior ground completely into the chapter's
matching painted sky. The shader applies scenery fog after the depth tint, so fully
fogged surfaces match the horizon. Serialized floor height anchors the bank across elevated stages.
Chapter Four opts into a slow, 18-second pulse. `CelLevelLighting` adjusts the soft
top of the bank by up to 1.8 m above or below its resting height and scales the fog
color from 65% to 135% of its resting brightness. The Observatory sky uses the
same color at the horizon, so the distant bank and sky move in sync. The opaque
base, arena margin and distance fade stay fixed through the cycle.
Conventional distance fog is disabled in this mode to keep gameplay clear.
The bounds/edges/count/colour/settings shader globals and prior atmosphere are restored on
unload. Earlier chapters retain their existing distance fog and default material
role zero. There are no runtime renderer scans, ECS reads or fog volumes.
See `Docs/Verification/ChapterFourObservatory.md` for evidence and acceptance limits.

## Boss Appearance Pass (COMBAT-008, BOSS-002/008, CHICKEN-007, ROLL-007, PILLAR-006, FINALE-003/007)

`BossAppearanceBuilder` applies appearance updates to the eight campaign boss introductions/rematches, four legacy boss SubScenes and the finale main scene. It replaces only model children and assigns dedicated atlas materials; encounter roots, collider geometry, settings, waves and progression remain authored. The normal boss recipes reproduce the same model treatment. Source FBXs and their importers remain unchanged.

The Gatekeeper uses the supplied Polygonal Magma Orange prefab in campaign 40/80 and legacy
Gauntlet 11 (BOSS-002/008, VISION-006). `GatekeeperMagmaBuilder` preserves encounter settings,
physics part identities and transforms, generates a default 4.4m head silhouette, and fits
both rig fists to the existing 5.2m physical diameter. Owned materials use the supplied orange
texture under `CrowdPunch/Cel/Enemy`; original pack assets are preserved. `BossAppearanceBuilder`
and the legacy encounter builder use the same path for future rebuilds.

The existing sampled ECS skinning format stores Idle, Move Forward WO Root, Explode,
Take Damage, Die, Cast Spell, Punch Attack, Swing Attack, Charge, Spawn and Idle in slots 0-10.
`GatekeeperAnimationSystem` uses accepted-hit sequences to play complete damage reactions,
with movement, transition and defeat driven by the original encounter state. It adds no squash.
`GatekeeperRigBaker` records the RigLArm1/RigRArm1 descendant masks, palm bind points,
model entity and animated hand bounds measured from the supplied mesh and skin samples.
`GatekeeperArmAnimationSystem` runs after body sampling,
selects each arm's authored attack/stagger/guard pose independently from its physical hand's
phase clock, then overrides arm-root translation through the sampled skin matrices. Attack
poses ease into anticipation, accelerate through the strike and settle into recovery. The
curve keeps the original poses at phase boundaries. Each hand's
horizontal mesh bounds center follows its physical damage area. A fixed radius measured across
the clips and the current model world scale determine its size from `BossPart.Radius`, so later
model scaling does not enlarge the fists. Interpolated mesh bounds conservatively enclose the
animated vertices; a presentation-only vertical lift keeps their bottom above the encounter
`ArenaGroundPlane.SurfaceHeight` plus `GatekeeperRigAuthoring.groundClearance` (default 0.02m), including defeat. Finger
articulation stays authored. Presentation reads the ECS hand positions and attack clocks to
sample the existing skin data.
The primitive hand renderers are removed; invisible ECS hand owners keep collisions and
committed attacks. Whole-arena skin bounds cover their travel. The Gatekeeper mesh stores
each hand's skin island in spare texture coordinate components. `GatekeeperHandTintSystem`
passes two independent stagger states to the cel shader on the baked render entities. The affected hand goes stone gray
and its glow dims for the duration of the stagger (BOSS-002/008).

`BossAttackTelegraphs` renders the Gatekeeper's committed slam, lunge and sweep footprints
as filled amber/coral meshes with dark borders and cream direction cues (BOSS-002/008,
VISION-006). Two reusable draw slots replace the thin line outlines. Ground height comes
from `ArenaGroundPlane`; target positions, footprint dimensions and anticipation clocks
remain ECS-owned. During anticipation, `BossPresentationSystem` samples the committed
hand positions with the same perimeter clamp as movement. The warning wraps the path
in the physical strike radius used by `BossPlayerImpactSystem`, including rounded ends.
As for slam, the player disc must clear that edge. The rig footprint controls the
court clamp independently of contact radius. `GatekeeperAttackParticles` uses twelve prewarmed instances of
`Resources/GatekeeperImpact.prefab`, reusing the installed Cartoon FX smoke atlas and combat
stroke material, plus comic impact mesh accents. Slams release a fractured ground ring and
outward dust at the landing height. Lunges and sweeps leave straight and curved wakes and
accent their first contact or the end of the strike. Each hand attack sends one distance-scaled
camera impulse through `CombatFeedback`. The hit mailbox distinguishes gold head damage,
cyan hand stuns, and smaller blocked contacts. A finishing head burst can play over the clear.
`GatekeeperEffectsBuilder` rebuilds the owned prefab without changing pack assets or
shared ordinary-enemy effects. Bootstrap's existing endpoint serves campaign 40/80 and
legacy Gauntlet 11; pause, restart and encounter cancellation clear presentation state.

Elastic uses stone recordings for the Gatekeeper's windup, slam landing, lunge, sweep,
relocation, hand contacts, accepted head hits and defeat (BOSS-001/002/005/007/008).
`GameplaySfxBridgeSystem` observes each hand's attack sequence and the head's accepted-hit
counter. `BossPresentationSystem` forwards hand contacts from the existing impact mailbox.
The windup and accepted head hits layer pitched-down creature vocals over the stone cues.
A bass impact layers over the slam landing. Each lunge or sweep records its first crowd
scatter or player contact on the hand's attack sequence for the same bass impact.
The combat cues use player-relative falloff with stereo panning. The defeat cue plays
alongside the level-clear cue on the results voice.

The Magma model's three native ambient emitters also have scene-owned overrides:
both palms use small cream/gold Cartoon FX smoke puffs and the head uses fading warm
star sparks, replacing the pack's solid `FX Square` particles. Each emitter is capped
at 12 particles, with upward drift and no gravity, collision, lights or cast shadows.
`GatekeeperEffectsBuilder.ApplyAmbient` updates only those emitters in campaign 10/50
and legacy 11; `GatekeeperMagmaBuilder` reapplies the same style on future model rebuilds.
Source pack materials/prefabs, model transforms and all combat geometry remain intact.

`GatekeeperRigAuthoring.leftFistScale/rightFistScale` are independent constant visual multipliers
(default 1). The rig baker records them; skinning applies them without changing collider sizes,
damage or attack clocks. `GatekeeperHandFootprintBakingSystem` records matching conservative
hand envelopes. Coordination clips committed attack positions to the configured circular
`BossTuning.HandCourtRadius` (19m in all three round courts); the motor limits each predicted
physics step using the same envelope. Authored model scale, ground clearance and the original
attack telegraphs remain unchanged. No wind-up growth or marker-coverage fitting is applied.

`RollingSpikeBuilder` replaces the Rolling boss visual in campaign 30/70 and legacy Gauntlet 21 with the supplied Spike prefab. A constant uniform authoring scale fits the sampled idle/spin silhouette to the existing collision footprint; proportions are preserved and the visual is translated to the collider floor. Runtime never changes model scale. Dedicated cel materials preserve Spike textures. Slots 0-5 contain Idle, Hide and Spin Attack In Place, reversed Hide to Idle for wind-up, Take Damage, Die and forward Hide to Idle. `RollingAnimationSystem` owns sampled playback through `RollingAnimationState`, uses accepted-hit sequences for reactions, and preserves committed combat clocks. Quaternion interpolation preserves authored bone scale. Procedural rolling, squash, floor-angle correction and material pulses are removed. ECS physics and encounter settings remain unchanged (ROLL-001/006/007).

Chicken and Dino use authored sampled poses and directional jog leg layers through
`ChickenSkinPose`, without procedural silhouette accents. Rolling Spike uses its authored spin clip without collider fitting. Legacy `BossHandPoseSystem` only affects
remaining primitive visuals, and no longer has targets in the authored Gatekeeper scenes.

The finale uses a dedicated royal-blue body UV palette while preserving its gold crown, face and wing membranes, an atlas-backed URP material, cyan vulnerability emission and the existing ring. Its Mono presentation bridge triggers strikes when ECS warnings resolve, adds landing compression, and distinguishes flight/fall/takeoff without reading entities. Per-clip sampled support heights settle its floating source model onto the ground during vulnerability and blend away through fall/takeoff.

`BossAppearanceTests` checks source hashes and grounded sampled geometry, full-roll clearance, finite transitions, unchanged physical transforms/velocities and non-accumulating hand deformation. See `Docs/Validation/BossAppearance.md` for verification evidence and remaining visual tuning limits.

## Enemy Appearance Pass (INFO-004, ENEMY-005/007, COMBAT-011/014)

The October 15 appearance pass uses the supplied Ultimate Monsters atlas on all normal/elite
monster materials. `EnemyAppearanceMaterials` applies point-filtered, uncompressed atlas sampling
and is called by each monster prefab builder, so rebuilding a prefab preserves its appearance.
The supplied atlas and guide images are unchanged. Dasher presentation now uses the
Goblin Minion path documented above. Sampled culling bounds use the same bone matrices as
the GPU vertices, avoiding double application of the imported FBX scale. The Exploder uses the smooth GreenBlob; generated mesh copies
remap only its green body UV swatch to the atlas's amber swatch, retaining its face details. Its material enables a 1.2-second amber emission pulse in the
  ECS skinning graph, accompanied by a bounded 6.5% render-only swelling pulse. This steady
  rhythm identifies its explosive role and does not represent a timed fuse. The body and separate eye
  use bounds calculated from the exported skin matrices, preventing the imported FBX scale
  from moving the eye bounds offscreen and making it disappear during movement.
Their existing physics capsules, movement tuning, attack rules and ECS ownership are unchanged.

`EnemyVisualOwner.UsesAtlas` distinguishes textured skinned renderers from primitive fallback
renderers. `EnemyReadabilitySystem` uses a neutral multiplier for atlas bodies, retains transient
telegraphs and Snake vulnerability feedback, and preserves the palette while launched. Atlas hit
flashes brighten the texture instead of flattening every surface into one role color. The existing
DOTS/compute-deformation Shader Graph retains its full-precision indexing and now has a small
palette-colored shadow fill and reduced smoothness. Unity Toon Shader is installed but is not
assigned to ECS crowds: its imported shader does not implement this project's custom deformation path.

The existing Burst animation job advances creature flight samples, restarts them on re-punch,
adds bounded velocity pitch, and blends recovering creatures upright over at most 0.24 seconds.
Idle recovery does not play the terminal death clip. Dragon attack/launch flame playback keeps its
specialized ownership. Render-only breathing, moving bounce, contact/Dasher anticipation and a
short landing spring compose in `EnemyImpactVisualSystem` with impact deformation, using the
cached authored matrix without accumulating scale. No presentation system writes physics transforms.

`EnemyEffectsBuilder` creates project-owned Cartoon FX copies for punch, body collision,
ground impact and explosion. Source scripts and lights are removed from these copies; the two used
CFXR shader importers are explicitly configured for URP. Every particle system is non-looping,
uses no destructive stop action, and has a capped particle count. Existing impact pools still own
capacity and bridge consumption. `ExplosionFeedback` prewarms up to its existing pool capacity of
particle accents and retains a faint expanding radius pulse. Pause/restart clears both. No enemy
Animator GameObjects or per-enemy particle objects are added.

Validation: 19 animation and 8 combat-feedback checks passed, including re-punch reset, recovery,
physics isolation, 300 repeated render-accent updates without scale accumulation, and pool-safe
imported prefab settings. In a live Play session, punch and explosion particles expired and
reused the same pooled objects. A controlled editor-preview late wave advanced with 133 enemy bodies,
248 animated meshes and 250 renderers. With physics paused, 20 warmups followed by 120 completed
updates measured animation 0.0392 ms, readability 0.0239 ms and impact accents 0.0145 ms per update,
with zero calling-thread managed allocations in each measured loop. These are Editor CPU system
measurements, not standalone frame-rate/GPU acceptance results; OQ-001 and final art approval remain open.

Trail authoring enables `RotateLaunchAroundOwner`; Bud Wizard uses its authored spin without a procedural launch turn. The animation baker converts the
owner origin plus the configured launch clearance into model space as `EnemyAnimation.LaunchPivot`; flight and recovery rotate skins
around that shared body center rather than their feet. Their bounds cover the centered turn.
This changes presentation only and leaves the physics transform and launch velocity untouched.

## Final Encounter (FINALE-001..007)

The campaign now has 81 stable IDs and nine chapters. `CampaignCatalog.chapterStarts` describes chapter boundaries; the last chapter contains only `cp-081`, Bring Down the Sky. `CampaignProgress` still stores completion by stable ID, so existing 80-completion saves naturally resume at the new finale. The catalog and build settings append level 81 without modifying prior scenes. This supersedes the historical index-80 end-sentinel and eight-chapter descriptions below. Level Play reads the catalog and needs no special finale path.

`FinaleBoss`/`FinaleTuning` own the flying, falling, downed, takeoff and defeated states. The boss is an ECS solid using the established Barricade geometry/aim/impact pipeline, without Enemy, dynamic mass or launch state. `FinaleCycleSystem` runs after `PlayerBridgeSystem` and before ordinary pre-physics work. It uses the current collision-resolved player snapshot to choose and resolve attacks. A lethal hit cancels any punch sampled for that step before punch detection. Only the downed phase exposes the solid collider. The boss remains stationary during vulnerability. `FinaleAreaAttack` resolves committed warning geometry against the player and crowd, respecting armor and paired launches, with boss-owned launch attribution. It never targets installations.

`FinaleBoss` retains a filtered flight goal during ordinary pursuit (FINALE-003).
`FinaleCycleSystem` eases toward that goal within the authored flight speed, while a
telegraphed sweep flies toward its committed lane using the existing approach speed.

Four `FinaleAnchor` entities reuse covered targets, shell/core resolution, physical rail docking and hit-count targets. `FinaleHitResolution` checks flight phase, spent state and applicable player launch ownership at the objective entry points. `ExplosionResolutionSystem` checks blast reach and cover before dispatching to each target resolver. `ShellHitResolution` accepts reaching blasts from any source while the shell is intact and the anchor is active (SHELL-002, FINALE-004). The exposed core accepts direct punches and applies player launch ownership to body impacts and blasts as separate events. Completion changes the boss phase immediately, so later events in the same chain cannot queue another downing. Cover clocks and rail interpolation stop while paused. The fourth used anchor resets the complete set only when takeoff finishes. `FinaleEncounterReset` restores both encounter and anchor state on retry.

Boss body impacts use swept Barricade contact detection; blasts use the existing explosion resolver. `FinaleHit` records separate impact/blast identities, pruned when their source or launch no longer exists. Grounded-body reflection keeps launch velocity magnitude, clears homing, and redirects player-facing rebounds sideways out of the contact face. `PunchAimAssist` excludes paused anchors and invulnerable boss phases.

Nineteen finale-owned wave sequences reserve up to 40, 50 and 66 physical
bodies across the three health stages. Each of four anchor banks starts with
four Baselines and one Exploder, adds two Baselines in stage 2, then adds two
Baselines and one Exploder in stage 3. All 15 non-boss types have guaranteed
stage 1 slots (FINALE-006). Ranged, Alien Spike and Sporella use independent
stage 1 sequences with seven-, nine- and eleven-second initial delays.
The shared LinkedPair also opens in stage 1. Stage 3 reserves 60 root enemies
and up to six Snake segments.

The additive sequences use `FinaleSupply.MinimumStage` to gate replenishment
slots. Retry returns to the first-stage supply. Individual slots respawn
through the existing warning, spacing and placement checks.
`FinaleSupplySystem` recycles a pair after both endpoints finish and recalls
remote, active ammunition slots when the player returns to their bank. A
Snake head waits for its old detached projectiles before respawning. Finale
wave assets in `Data/Campaign/Finale` store the compositions, replacement
delays and spawn rectangles. The scene's supply authoring stores bank, stage
and recall settings. `Apply Finale Phase Supply` writes the specialist recipes
and updates or creates the staged anchor supplies.

Boss death immediately suppresses hostile player damage through
`PlayerEcsBridge.EncounterVictory`. `FinaleVictorySystem` clears enemy roots,
pending spawn reservations, pairs and remaining hostile effects through an ECB,
including Mushroom beams, Alien Spike projectiles and Sporella projectiles.
Spawn systems reject the defeated owner. `GauntletCompletionSystem` gives finale
victory precedence over anchor and wave states, reporting completion on the first
presentation update after the lethal hit. The presentation bridge clears damage suppression on
retry or scene exit.

`FinalePresentationSystem` publishes pose, phase, warning and resolved footprints, stun progress, health and anchor status. Each accepted hit advances a damage cue containing the contact point and the impact or explosion type. The scene presentation uses that snapshot for pooled attack and damage effects and sends distance-weighted impulses through the shared camera-motion setting, without reading entities. The Wraith plays authored clips through a finale-owned Animator controller. Cyan bindings and orbiting stars mark the initial stun, while the cyan ground ring marks the full vulnerable window. `FinalePresentation` applies the configured look height and a fixed 1.15× gameplay orbit distance to keep the flying boss and more rear floor in view. It restores both camera settings on disable. The level-clear shot uses its own framing. Cyan/amber/dark rings show active/paused/spent anchors. Main-scene presentation and the ECS SubScene are saved under `Scenes/Campaign/Campaign_81`.

Chapter Nine's `ChapterNineCrownBuilder` dresses those saved scenes with Crown Above
the Clouds scenery and chapter-owned painted surfaces. Four connected gallery sides
and cloud layers remain outside the original 100 m court. `ChapterNineCrownObjectives`
uses existing barricade, shell-fragment, cover-panel and track/socket presentation;
it adds no encounter state or bridge queries. `ChapterNineCrownShadows` supplies metric
box charts to the explicit-scene `CampaignShadowBake` path. Fixed scenery uses saved
shadowmasks/probes and the existing scoped `BakedShadowLighting` lifetime; moving and
state-dependent anchors retain local pigment, probes and no permanent caster shadows.

`HarvestPrint` applies Suncrest at full strength on Campaign 81 (VISION-005/006).
The opaque camera pass paints the court and skyline, adds arches and hanging
pendants, and scopes the warm key and Wraith material to that camera. Reduced
Effects freezes the added scenery motion. The Level 81 Art Lab window temporarily
overrides the campaign settings for comparison.

The chapter-owned floor and fixed building materials can opt into
`PaintedMarble.hlsl` through the production painted shader. It adds filtered spatial
veining and optional metre-scaled paving joints to albedo only. Its default strength
is zero, so earlier chapters retain their existing surfaces. The marble refresh
separates ivory piers, cool facades and pale terraces without changing geometry,
lighting data, receiver bindings or gameplay/presentation ownership.

Initial boss settings: 6000 health, three stages at 67%/34%, 2.5s fall, 24s downed with 7s initial stun, 2.5s harmless takeoff and 3s victory; attack cadence and warning sizes remain editable. The 6-8 minute/6-8 downing targets require human combat playtesting. See `Docs/Verification/FinalEncounter.md` for actual checks and limitations.

The finale scene owns `BossHealthBar` (formerly `FinaleBossHealthBar`, retaining its script GUID), a noninteractive screen-space uGUI canvas shared with the other bosses (INFO-007, FINALE-007). `FinalePresentation` forwards health fraction through the same ECS presentation endpoint, without UI entity access. It displays a long red fill centered at the top over a full-width background that shares the player's `CelComicUi.HealthBarTrack` color. The pulsing cyan ground ring indicates vulnerability through grounded attacks and ends at takeoff. The bar keeps its latest published health through impact hit stop. Gameplay suspension, defeat and failure or completion hide it, and unloading the finale removes it.

The 2026-10-25 finale presentation amendment uses the Wraith Cute Series prefab at its authored scale. `FinaleWraithBuilder` replaces only the main-scene model, creates a dedicated cel material retaining the Wraith texture and preserves the prefab's particle auras. Its controller references eight original FBX clips. `FinaleWraithAnimation` uses in-place flight, Idle, Take Damage and Die for the encounter phases. Projectile Attack, Spin Wing Slash Attack, Wing Stab Attack and Cast Spell cover the four attack types. Damage reactions never interrupt a committed warning. A fixed sampled grounding translation clears the complete clip envelope, including death. No runtime model scaling, scripted bone shaking or material-property feedback remains. The ECS encounter, collider, anchors and damage timing retain their existing ownership and data flow (FINALE-001/003/007).

The 2026-11-05 attack presentation pass replaces the finale's thin warning lines with
`FinaleAttackVisuals`: one reusable vertex-colour mesh using the existing CombatFeedback
shader and twelve pooled cream dust effects. Constant damage footprints have translucent
violet fills, inset plum/amber-to-coral borders, cream directional chevrons and radial
countdown ticks. Strike, sweep, slam, shockwave and landing resolve into distinct brief
bolts, lane strokes or radial bursts; their visual expansion does not move damage timing.
`FinaleCycleSystem` records the last resolved attack kind and sequence only when it
actually calls the area resolver. The presentation bridge copies these event values
and retains the resolved shape during recovery. Cancellation emits no impact event.
Phase changes, retry, pause and scene lifetime clear temporary effects.

`FinaleWraithAnimation` samples each original attack clip through an eased gather,
held anticipation and fast commitment, with separate contact frames and an authored
follow-through before blending to idle/flight. During flight and takeoff the model
faces the viewer horizontally, updated after CameraFollow, outside attacks.
Airborne and grounded attacks lock visual facing to their committed direction per
attack sequence throughout preparation and follow-through; camera movement cannot
override it. The ECS solid remains stationary
during downings. Charge accents originate at the animated ribcage. This changes visual
orientation and animation pacing only: prefab scale, body materials, attack areas,
damage, warning duration and vulnerability rules remain intact (VISION-005/006,
FINALE-003/007).
The active grounded offset is 0.1892595 model units, sampled across Idle, Take Damage,
Spin Wing Slash Attack and Cast Spell. Death has its own -1.2274525 offset. Separating
these envelopes lowers the active grounded body about 2.83 world metres while keeping
the death pose above the floor. Both are fixed offsets, without runtime mesh fitting.

The 2026-11-05 grounded-attack revision replaces the directional slam with a complete
circular wing sweep using Spin Wing Slash Attack. The existing Slam enum now denotes
that radial sweep; its old length/width tuning is replaced by SlamRadius (12 m).
Both it and Shockwave use radial ECS hit detection, circular presentation footprints,
and outward warning chevrons. The wing sweep resolves into three rotating crescent
strokes and radial dust; the spell retains expanding shockwave rings. Their radii
remain separately editable. Airborne sweeping lanes, timing, ownership and vulnerability
rules are unchanged (FINALE-003/007). This supersedes earlier directional-stab descriptions.

The reference-led lightning revision keeps all attack shapes and resolution events
unchanged. `FinaleAttackVisuals` draws fixed jagged knots with three secondary forks,
layered translucent blue/cyan halos, fine white cores and flared blue/cream ground
splinters. Airborne strikes connect the body to the target; the circular grounded spell
distributes a bounded central discharge and three to eight satellite bolts across
its copied radius. Bolt height, widths, splash size and placement scale with that
radius. A single fading floor flash fills the exact resolved circle or lane; it does
not repeat or change hit timing. The existing ReduceFlashes setting lowers flash
opacity and replaces pale cores with saturated blue. All geometry stays in the same
reused attack mesh, whose preallocated buffers now hold 16,384 vertices.

The downing presentation pass (FINALE-002/003/007, VISION-005/006) adds
`FinaleDowningVisuals`, a separate bounded vertex-colour mesh using CombatFeedback.
Completing an anchor produces a cream/cyan source burst, an outlined curved tether
with packets travelling toward the anchor, and a binding loop around the animated
ribcage. The landing retains the established impact rings and pooled dust, then adds
floor cracks, cyan capture brackets and two outlined leashes connecting the body to
the floor inside the existing pulsing vulnerability ring.
Three cream stars orbit above the authored head only during the initial stun.
Takeoff, victory, retry, pause and scene lifetime clear these effects.

`FinalePresentationSystem` now also copies the actual initial-stun flag from the
downed timer and tuning. No enemy identities cross the bridge. During falling,
`FinaleWraithAnimation` samples the authored Take Damage pose with fall progress and
holds its hit pose through the initial stun, facing the viewer through both phases;
ordinary authored idle/attack animation
resumes afterward. The dedicated late presentation update follows the ribcage/head
bones after animation. Body tint, proportions, movement, damage, vulnerability and
anchor rules retain their existing ownership and tuning.

## Four-Enemy Campaign Integration (LOOP-009)

The existing 80-level campaign now introduces LinkedPair at 41, Dragon at 52, Snake at 61 and Ninja at 71. The exact 2026-10-14 recurrence and counts are in Campaign80Proposal.md. Fifteen finite wave-clear encounters use 48 revised wave assets; earlier introductions recur in every later chapter. Existing safe spawn banks, navigation/floor/obstacle assets, objectives, boss support, stable level identifiers, catalog, build registration and saved progress are retained.

The shared editor `Wave` recipe now represents Dragon, Snake, Ninja and a separate LinkedPairs count. `WaveAsset` writes F/S/N as exact ordinary profile guarantees and pairs through `linkedPairProfile`/`linkedPairCount`. The chapter-five-through-eight recipes match the saved content. **Crowd Punch > Campaign > Apply Four Enemy Revision** updates those existing assets in place after checking installed levels, wave wiring, prefab availability and unsaved scenes; it preserves wave GUIDs and authored spawn regions instead of rebuilding whole chapters. The four revised large arenas use simultaneous finite waves, replacing their prior eight-body batches.

No runtime enemy system or Mono/ECS ownership changed. The existing baker adds two endpoints per pair to clearance, while Snake spawns its six tail bodies independently and counts only the head. Baseline substitutions preserve each non-introductory wave's initial physical-body budget, with peak populations 128/138/138/148 at 48/58/68/78. Wizard/armor ammunition safeguards and Wizard-zone completion gates are retained; pair records, detached Snake orbs and Dragon flame add no completion waits. Shared settings retain six-segment tails and two concurrent Ninja ambushes. Legacy Gauntlet_24..27 remain development-only and unchanged.

See [campaign enemy revision verification](../Verification/CampaignEnemyRevision.md) for automated asset checks, compilation, baked-world validation and remaining human playtesting.

## Linked Pair And Legacy Gauntlet_27 (LINK-001..007)

`LinkedPairAuthoring`/`LinkedPairBaker` bake dedicated `LinkedPairSettings` into endpoint tuning and `LinkedPairEndpoint`. `EnemyLinkedPairPrefabBuilder` samples the Goblin Trooper Linked Variant at its authored scale (currently 1.3), using Trooper Spawn, Take Damage, Jump In Place frame 6 and Die/reverse-Die plus Giant Walk/Run upper-body motion. `GoblinJogSampling` overlays the shared eight-direction jogs on leg bones only. The existing Goblin animation profile bypasses procedural body tint and impact deformation. Textured Full Cel materials preserve the source palette. No new HUD is added. Ground spawn activates both endpoints atomically and starts their Spawn animations on the same tick.

Wave assets distinguish `linkedPairCount` from ordinary `totalEnemyCount`. Baking adds two endpoints per pair to the runtime clearance count. `LinkedPairWaveSpawning` reserves two nearby navigation/floor/hazard-valid positions atomically before creating separate enemy roots through `EnemySpawnInitialization`. Each endpoint receives normal wave ownership and independent spawn-profile health. A separate `LinkedPair` record tracks endpoint references/lifetimes, sequence generation, individual flight limits, the tether's presentation phase, previous sweep positions and shared `LinkedPairClock` victims. Pending spawn warnings wait if either endpoint is obstructed.

`LinkedPairPositioningSystem` writes paired sweep goals after crowd intent and before navigation while both endpoints are active. When only one is active, that endpoint uses ordinary crowd steering. `LinkedPairConstraintSystem` runs after movement and homing. Walking partners share capped velocity-only tension. During flight, tension, snag braking and solid sweeps correct only launched endpoints.

Punches, explosions and incoming bodies launch and damage each endpoint they hit through the ordinary combat paths (LINK-002). A qualifying solver body hit or swept Dasher hit queues its incoming direction and launch sequence on `LinkedPairEndpoint` after physics. `LinkedPairConstraintSystem` consumes that request once before the next physics step, even if lifecycle has already observed the launch. When the hit or a new player punch leaves only one endpoint flying, the constraint records the swing on the pair against that endpoint's launch sequence. It steers horizontal velocity around the moving partner for at most one revolution, using the hit direction to choose the side and the solver's remaining speed to advance. Blocked movement or tether spans, lost momentum and an independently flying partner release the swing. The swing uses ordinary collision response and clears any committed straight launch plan. `PresentationBridgeSystem` previews the punch arc from the current span without committing a straight trajectory. `LinkedPairContactSystem` disables solver contacts between partners while either flies. `EnemyLaunchCollisionSystem` gates same-pair impact resolution, and aim assist and ordinary trajectory prediction skip the partner so they agree with solver behavior.

`LinkedPairDamageSystem` runs after propagation and before explosions/recovery. A spatial hash limits enemy scans, and swept capsules with conservative gap inflation detect fast crossings. Cover rays reject blocked spans. One clock buffer gates each victim/lifetime. The tether affects other enemies while at least one endpoint is in flight, using the latest observed flight still in progress. If both endpoints start a new launch in the same tick, endpoint A supplies ownership and chain data. Armor stages/protection windows, protected Snake parts, boss and puzzle targets are gated. A launch-mode contact can detach an exposed Snake tip through the existing sever pass. Exploders queue ordinary detonation in both modes. Already-flying victims preserve velocity and ownership, including lethal deferred damage. `LinkedPairPlayerHitSystem` sends accepted damage through the narrow `PlayerEcsBridge.LinkedPairDamageReceived` event to the existing direct health-damage path, bypassing ordinary invulnerability after pair-clock gating.

`LinkedPairLifecycleSystem` advances settling, timeout and recovery independently for each endpoint after explosions and before ordinary recovery, which skips intact pairs. Zero health stays attached until that endpoint's flight ends. Actual defeat, missing/pooling partners, changed lifetimes or stale/unloaded sequence generations detach survivors to Baseline and destroy records via ECB. Restart clears records and hit buffers before recreating waves. `EnemyAnimationBaker` records the hand markers and spine bone in `LinkedPairHandAnchors` on the body animation entity. After animation, `LinkedPairPresentationSystem` transforms these anchors through the final skin matrices and animated root. It starts with the hand nearest the partner and remembers the selection per pair. A holder switches hands when the hand-to-hand span crosses its animated torso and the other hand provides clearance. Under LINK-006, `LinkedPairBaker` bakes the appearance fields from `LinkedPairSettings` into a separate `LinkedPairAppearance` on each endpoint. Presentation reads the first endpoint's appearance and draws its configured energy strands and short-lived sparks in one mesh. Sparks are reconstructed from their emission times and need no ECS entities. This follows jog, Spawn, launch and recovery poses without changing the physics/damage span. MonoBehaviours never query/store enemies.

Under LINK-005, `LinkedPairLifecycleSystem` reads `EnemyLaunchSettings.UsefulMomentumSpeed` and uses each endpoint's post-physics horizontal speed. The endpoint must stay below that speed for `LinkedPairTuning.SettlePeriod`. Reaching the cutoff resets its timer. The shared asset currently uses 25 m/s and the pair asset uses a 0.35 s settling period.

`GauntletProgressionBuilder.BuildLinkedPair` creates Swing Together with two solid cover blocks, flanking space and exact 2+6 then 4+12 finite populations. Bootstrap registers legacy entry 27 without changing campaign catalogs/saves or build scenes. Defaults: 7 m span, 0.45 m width, 8 player/10 enemy damage every 0.5 s, 15 m/s launch or 5 m/s added push, 5 s flight cap and 1.25 s recovery. Endpoint health matches the Baseline profile.

Verification on 2026-10-14: 23 linked-pair EditMode cases and 28 progression cases passed. The controlled real-world check passed exact waves, baked endpoint bodies, simultaneous launch, solver body propagation, re-punch leader switch with changing tether angle, shared recovery, retry health/clocks, final completion and unload cleanup. Additional controlled solver checks verified an incoming boss-owned body launches both partners with inherited ownership, and an out-of-bounds endpoint clears the tether and increments defeat accounting. `dotnet build Assembly-CSharp.csproj --no-restore -m:1` completed with zero errors and 344 existing package/deprecation warnings. The broad 658-case run passed 649 before updating the stale 23-level legacy assertion; the other eight failures concerned unchanged campaign barricade required-hit assertions (six) and Dino supply fixtures (two). Their implementation/assets were not changed by this feature.

The completed-update link-damage microbenchmark measured 0.6665 ms with 2 pairs + 200 ordinary enemies and 3.0877 ms with 2 pairs + 1,000 enemies, after 20 warmups over 120 samples. This measures indexing, swept membership and damage on the Editor main thread, excluding full physics/rendering; it is not an FPS claim. Evidence is in `Temp/LinkedPairValidation`. Human balance/controller playtesting remains useful for the delegated tuning.

## Flame Dragon And Legacy Gauntlet_26 (DRAGON-001..007)

`DragonAuthoring`/`DragonBaker` bake dedicated `DragonSettings` into `DragonTuning`,
`DragonFlameState`, source-owned `DragonFlameClock` records and sampled `DragonMouthFrame`
positions. Dragon is appended as archetype 9; existing enum identities remain stable.
The prefab owns these specialized components, while shared spawn-profile creation
supplies ordinary Baseline health, enemy tier, launchability, physics and wave ownership.
The Dragon profile disables ordinary contact damage/push. Health presentation omits
Dragon bars. No UnityEngine references enter runtime ECS components.

Before physics, `DragonPositioningSystem` overrides Baseline intent with a reachable
distance-band destination while retaining local separation. Existing navigation and
`EnemyMovementSystem` own final steering/velocity. `DragonFlameCycleSystem` runs after
impulse writes, advances committed warning/burst/cooldown and synchronizes the mouth
samples/animation phase; launches interrupt the normal cycle without resetting hit
clocks. Generation changes reset records; surviving recovery starts a full cooldown.
`DragonFlameAvoidanceSystem` runs before navigation after other tactical intent writers,
using active eligible cones and lateral separation; launched/committed movement is skipped.

For DRAGON-001 and DRAGON-004, `DragonFacingSystem` updates Dragon yaw once after the
first blast pass. Dragons skip the later general facing pass. They have no ordinary touch
attack, including push and invulnerability. A flying body still follows COMBAT-015.
`DragonFlameDamageSystem` then resolves current-position
XZ victim disks against the mouth sector and Unity Physics solid-cover sweeps. It builds
one 4m spatial index of enemy candidates per step; source clocks are source/victim
lifetime keyed and retained through reentry/state transitions. Cover collectors ignore
enemy bodies and triggers. Sweeps start above the authored arena floor. Ground projection is explicitly authored
(`groundY = -1` in this encounter), independent of arena-volume center or flight altitude.
Intact armor/protection, bosses and protected Snake parts are filtered through existing
rules. Damage uses `EnemyDamageResolution` with emitter attribution. Normal bursts
ignore historical launch credit retained by the body's recovery state. Lethal
player-owned flame queues the shared Exploder detonation with the Dragon's punch
and chain attribution (ENEMY-013, DRAGON-004). In the same step, `EnemyAttackDetonationSystem`
drains requests before enemy recovery and defeat counting. Small horizontal push
adds velocity directly to victims outside Launched. `DragonPlayerHitSystem`
publishes dedicated damage/push through `PlayerEcsBridge.DragonFlameReceived`, handled by
Mono-owned player health without ordinary invulnerability gates.

`DragonFlamePresentationSystem` draws an aggregate vertex-color mesh for moving
warnings/active ground footprints and sparse mouth/ember sprites. For DRAGON-001/002/006,
`DragonFlameStreamMesh` batches a connected, rolling flame volume from the sampled
mouth, using shared edges between 80 angular strips and 24 fixed distance intervals.
The ground footprint uses the shortest of three solid-cover sweeps per strip. The flame
skin uses the shorter limit from both neighbors at each shared edge to close cover cuts
(161 shared samples per source, read-only `DragonFlameCoverSamplingJob`).
The vertical sweep spans the obstacle faces above the arena floor, so sloped rocks
cast a shared flame shadow for presentation, damage and avoidance.
Cover sampling and stream vertex generation run through Burst jobs with reused native
buffers; the mesh caches its triangle topology. Full-length UVs preserve outward flow
when cover cuts a stream. Bowed crests roll within the animated mouth-to-floor space on that
fixed XZ boundary. The first stretch of fire and the mouth glow use a jaw-relative aperture
sampled with the cast animation. The throat blends back into the lower plume within 0.9 m.
The original jaw sample remains the origin for the danger footprint and solid-cover sweeps.
The dedicated Resources `DragonFlameStream` material/shader samples the installed
Vefects Stylized Fire Perlin/swirl textures for broad flowing shapes, a cream/yellow
core and orange edges. Cel shade bands pick out bright ridges and dark sidewalls.
The solid skin has smooth normals across shared edges and a closed tip. Dragon streams
keep their full height (DRAGON-002/003). The PlayerFighter material on Cel/Environment and the
Cel/Enemy forward pass mark visible character pixels in stencil bit 0x04 after opaque scenery. Two per-world materials
draw the same batched stream before ground warnings, with depth testing and no depth
writes. The second draw paints a silhouette only where fire is in front of those marked
pixels. Ground hazard tongues retain their shared opaque material and ignore the mask.
Flow textures animate the color bands. Reusable mesh buffers
clear each update, with no emitters, lingering trails or gameplay-state writes.
`EnemyAnimationSystem` samples supplied Flying_Idle/Fast_Flying/
Headbutt/Death poses using the same fixed-step phase as the head attachment. Headbutt
is a delegated warning pose; no authored breath animation is supplied. Prefab builder
calibrates and samples the supplied `RigJaw` bone. Presentation does not modify physics.
Pooling and `GameRestartSystem` clear flame state/clocks; effects have no entities or
persistent hazards to keep an encounter alive.

`BuildDragon` authors Gauntlet_26 (Flame Front), exact finite waves 6+1 / 12+2,
a 34x36m enclosed arena, two 2x4m solid covers and broad side routes. It registers
index 25 in Bootstrap's legacy sequence for Level Play. Campaign catalog/scenes,
player build scene list and prior encounters remain unchanged. Tuning is in
`Data/Settings/DragonSettings.asset`; model/prefab/controller/sampled animation assets
are generated through the established ECS skinning workflow.

Verification (2026-10-13): 38 Dragon regression cases pass for lifecycle/range commitment,
approach/retreat/hold intent, angular rates, height/radius membership, cover/body shielding, all settings modes,
independent source clocks and state transitions, armor protection, Exploder/elite/boss
rules, deferred defeat and kill attribution; eight existing facing cases also pass. The controlled baked-world check passes
ordinary punch/Dragon-body solver propagation, warning-to-burst progression, surviving
recovery/full cooldown, zero-health flight, exact finite waves, retry clocks and final
completion/unload. A direct live bridge check confirms player damage during ordinary
invulnerability. A 250-enemy/10-active-Dragon run advanced solver and animation for
three seconds without gameplay errors. Completed CPU update means over 120 iterations:
positioning 0.0068ms, cycle/head samples 0.0037ms, avoidance 0.0748ms, damage with due
ticks/spatial indexing 0.3396ms; zero calling-thread managed bytes in each loop.
Measurements freeze physics and advance synthetic tick clocks, excluding GPU/FPS,
so they do not settle OQ-001. Human balance/readability playtesting remains necessary.

Connected stream verification (2026-11-03): all 47 Dragon EditMode cases passed,
including mouth tracking, emission states, angled wall silhouettes, moving geometry
and Vefects material binding. A controlled Flame Front preview showed the stream
stopping at central cover while its exposed sides continued. With 250 baked enemies
and ten emitting Dragons, 120 warmed presentation updates averaged 2.95 ms with zero
managed bytes allocated on the calling thread. This includes cover rays, mesh upload
and draw submission, and excludes GPU rendering and total frame time.
Unity compilation and serial `dotnet build Assembly-CSharp.csproj --no-restore -m:1`
pass; existing package/deprecated-aspect warnings remain. The parallel MSBuild attempt
failed silently at project-reference evaluation; serial execution resolves it.

## Ninja Enemy And Legacy Gauntlet_25 (NINJA-001..006)

`NinjaAuthoring`/`NinjaBaker` add independent `NinjaTuning`, `NinjaState` and
`NinjaPresentation` to `Prefabs/EnemyNinja.prefab`. The normal-tier Ninja archetype
uses the existing spawn profiles, warnings, health, lifetime and wave ownership.
Its spawn profile copies Baseline health; attack/movement tuning lives in
`Data/Settings/NinjaSettings.asset`. NINJA-001/004 use a 3s delay, 6s minimum cooldown,
10 +/- 2s periodic interval, 6m proximity, 20m engagement and 48m/s dash. Retreat speed is baked from the referenced
player movement settings (currently 12m/s); approach speed defaults to 4m/s.
Archetype separation masks now use ushort to accommodate Ninja's ninth enum value;
existing override bits and random streams remain unchanged without a Ninja override.

`NinjaDecisionSystem` follows chase and precedes navigation/movement. It writes
distance-band intent, tracks initial/periodic/minimum cooldowns and proximity entry,
and serially reserves at most two ambush slots. Recovery releases the reservation.
Slot retry defaults to .15-.35s; failed destination retry is .35-.65s. Readiness is
retained across these retries. A new enemy lifetime resets all Ninja scheduling;
shared launch phases suppress attacks and reactivation receives a fresh cooldown.

`NinjaTeleportSystem` runs after the normal movement motor. Only a pending teleport
whose retry time has elapsed triggers collection of crowd/spawn reservations and
warning/active patches. It tries the direct rear point, then alternating 10-degree
offsets up to +/-60 degrees. Navigation
physical-radius anchors/region IDs and room ownership reject disconnected sections; continuous
geometry, capsule-height static sweeps and occupancy reject unsafe destinations or
blocked attack paths. No navigation topology fails closed. The single validated
teleport writes position, clears cached navigation, locks the attack direction,
and enters stationary arrival warning. The .45m-radius, 2m-tall capsule fits the
2m rear offset beside the player's 1.5m radius; configurable larger victims/bodies
increase the offset only enough to prevent overlap. When every candidate is blocked,
the Ninja stays in `TeleportPending`, holding the final windup pose and its ambush slot.
The next attempt samples the current player pose after the destination retry delay.

`NinjaMovementSystem` writes intentional dash velocity, caps the final step at the
remaining distance, and sweeps solids to stop before obstruction. In the physics
simulation, `NinjaDashContactSystem` disables ordinary unlaunched enemy body pairs
only during a committed step. Launched-body pairs remain enabled, and a launched
Ninja immediately regains all ordinary solver contacts. No collider cloning or
Dasher combat components are involved. `NinjaInterruptSystem` follows punch/damage
resolution. Post-physics `NinjaCollisionSystem` follows shared launch propagation
and cancels incoming-body interruptions before `NinjaPlayerImpactSystem` evaluates
the swept player hit; shared recovery follows these systems. Final truncated dash
steps retain their sweep until combat consumes it. Shared player health accepts
damage and knockback through the existing bridge/invulnerability path.

`EnemyNinjaPrefabBuilder` now instantiates the Fair Black Male Ninja 03 Variant at its
authored 1.2 root scale without fitting or rescaling the body. Its humanoid avatar retargets
Ninja-pack Idle/Walk/Run, the project's Goblin Cut Attack/Take Damage/Die and Flying clips.
Cut Attack is split into continuous windup (0-.38), slash (.38-.68) and follow-through
(.68-1). Preparation and recovery follow their gameplay clocks; arrival holds the slash
start and dash progress follows committed travel distance. Ordinary launches interrupt the
ambush and use Flying, reverse-Die recovery and Die defeat without procedural pitch or flips.
The hood, mask and sword are converted to single-bone sampled skins so they remain attached
under ECS rendering. Translation-only floor clearance uses the body's sample for all pieces;
scale and proportions stay authored. Generated Full Cel materials retain source textures and
are excluded from the monster-atlas rewrite. The Ninja animation profile sets
`EnemyVisualOwner.AnimationDriven`, bypassing body tint, flash, shake and squash.

`NinjaSmokeBridgeSystem`
publishes only departure/arrival positions through `PlayerEcsBridge` to a bounded
eight-effect `NinjaSmokePresentation` pool on the player. It contains no entities
or enemy queries. No directional indicators, HUD or audio were added.

`GauntletProgressionBuilder.BuildNinja` authors only the 42m-square Gauntlet_25,
two interior cover obstacles, navigation, Ninja assets and legacy registration in
Bootstrap. Two sequential finite waves contain 1 Ninja + 6 Baselines, then 3 Ninjas
+ 12 Baselines. Campaign assets and the Bootstrap-plus-80 player build list are
unchanged. Select Legacy > 25 Behind You in the Level Play Editor window.
Navigation covers the full court. Continuous positions beside its walls connect
to an inward raster cell at the actual Ninja radius, avoiding false cancellations
from the grid's coarser clearance classes without relaxing obstacle sweeps.

`NinjaEnemyTests` covers authored defaults, all scheduling modes, concurrency,
initial/cooldown/lifetime behavior, teleport topology/occupancy/hazard rejection,
committed retries, locked arrival, static swept obstruction, player hit and
invulnerability, ordinary punch launches, and legacy/build isolation.
`NinjaEncounterPlayCheck` runs controlled real-solver/lifecycle checks with injected
launches and wave defeat; it is not a balance playtest.

Verification on 2026-10-13: all 21 Ninja checks passed, along with the related enemy
regression checks after correcting an older landing-lifetime fixture to include
the movement component required by respawn. The actual baked encounter passed both
finite waves, natural preparation/arrival/dash/recovery, two-slot arbitration,
Ninja-to-Baseline solver propagation, an incoming launched Baseline interrupting a
committed dash with Boss ownership intact, completion, and additive restart at
full Baseline health (currently 5). Output is in `Temp/NinjaValidation`.
The final capsule queries also reject thin obstacles between endpoint spheres,
and a real wall-adjacent target at z=20.5 teleported safely to z=18.5.
Warmed synthetic decision updates with three Ninjas measured .0106ms with 200
ordinary enemies and .0223ms with 1,000. Actual baked-capsule physics including the
selective body-pair filter measured .4807/.6806ms per completed step at 200/1,000
Baselines, with .0230/.0746ms Ninja collision interpretation. These local checks
exclude rendering/full gameplay and do not resolve OQ-001 hardware/FPS targets.
Unity compilation is authoritative. An initial command-line build passed with
existing warnings; a later regenerated-project build stopped in
`_GetProjectReferenceTargetFrameworkProperties` without reporting a C# error.

## Snake Enemy And Legacy Gauntlet_24 (SNAKE-001..007)

`SnakeAuthoring`/`SnakeBaker` put `SnakeTuning`, `SnakeHead`, `SnakeTailLink` and
`SnakePathPoint` on a normal-tier Birb prefab. Its dedicated Baseline spawn profile
uses the existing wave pipeline. Only the head has `EnemyWaveOwnership`; each orb
stores head/generation and encounter identity in `SnakeSegment` for cleanup, without
joining defeat counts. No enemy entity queries or state enter player MonoBehaviours.

`SnakeTailSpawnSystem` creates tails through an ECB after head warning activation.
It restores tail tuning on a new lifetime and seeds the longest clear rear path.
Head health has one source: `SnakeEnemySpawnSettings.maxHealth`, applied by ordinary
spawn/reset systems. Tail construction and exposure preserve that health, including
values below one. `SnakeSettings` contains no competing head-health override.
The chase job excludes orbs and gives heads continuous navigation-owned pursuit
outside pressure allocation. `SnakeTailMovementSystem` samples bounded recent path
history by arc distance, adds a sinusoid, reduces sideways wave against swept static
clearance, and drives attached physics velocity with an intentional path motor.
Attached enemies remain physical bodies; movement never teleports their XZ positions.
Protected heads use zero inverse mass while retaining velocity-owned pursuit, so
solver contact cannot push them; exposure restores their stored dynamic mass.
After the ordinary acceleration motor, `SnakeHeadMovement.LimitStep` sweeps the
active head's actual next horizontal step against navigation clearance. Residual
turning momentum is stopped before entering blocked space; navigation can then steer
from a valid position. Physical-radius corner/bounds escape remains permitted. The
guard writes velocity only and skips launched/recovering heads.

SNAKE-002 now exposes only the last attached orb. `SnakeHitRules` uses its stable
index and head attached count/generation as the shared gate for punches, explosions,
collision propagation, aim locks and previews. Head protection is unconditional while
any tail remains; the previous AlwaysVulnerable option was removed. A complete hit batch
can launch only the tip exposed at its start. Punch and impact sever systems detach
that orb without deleting any predecessor, then decrement attached count to expose
the next tip. Missing/defeated terminal pieces are skipped to avoid a stranded weak point.
Pre-physics severing follows punches and precedes
damage/impulses; post-physics severing follows collision/explosion/Wizard/pillar
resolution and precedes recovery. Shared hit rules block protected-head damage,
launch, recoil and previews, while player punch detection still confirms cooldown.

SNAKE-006/PLAYER-004: aim-source selection and presentation explicitly reject
protected Snake heads and inner segments through `SnakeHitRules.Protected`, clearing
stale locks and previews. Facing-ray acquisition skips protected Snake parts before
choosing an eligible target; ordinary physical collisions remain unchanged. Tail-tip
and exposed-head eligibility follow the live attached count and generation.
Attached-orb damage is ignored until detachment. Both explosion mode alternatives
are baked from `Data/Settings/SnakeSettings.asset` and obey tip-only eligibility.
`EnemyReadabilitySystem` applies that asset's gold vulnerable color only to the current
tip, then to the head after tail exhaustion; other parts and detached orbs use Birb blue.
Renderer-owned material components handle both orb MeshRenderers and Birb skinning
without allocating materials or adding enemy GameObjects/HUD indicators.

The October 15 Birb replacement uses `Models/UltimateMonsters/Blob/Birb.fbx` with
resampled Idle/Walk/Death animations and its supplied atlas. A generated 32 x 32
`BirbBodyMask` keeps face/eye/beak pixels and recolors only the blue body swatch.
The Snake builder imports its saved controller before recording sample dependency
hashes and restores Idle after sampling, so baking retains playback/color hooks
and the saved head faces forward rather than inheriting the terminal Death pose.
The shared skinning graph's existing `_SkinColor` property is DOTS-instanced;
`SnakeBodyColor` lives only on Snake head render entities and is baked alongside
`EnemyVisualOwner`. `EnemyReadabilitySystem` writes the protected blue or exposed
gold skin color while retaining a neutral atlas multiplier. Primitive tail renderers
use the same linear-space settings colors directly. Rebuild Snake Prefab and Apply
Monster Atlas both restore the mask and matching tail material. No new health,
movement, collision, tail-count or damage rules are introduced.

`SnakeContactSystem` disables original-snake contacts for attached or unbounced
detached orbs, including detached siblings of the same head/generation. A bounced orb
can contact attached pieces without their reciprocal filter re-disabling it; an
unbounced detached counterpart still keeps its own exemption. The existing
`EnemyLaunchCollisionSystem` collision-event job writes `BouncedOutsideOwner` after a
meaningful external impulse with horizontal relative closing speed. Floor support,
departure distance and own-snake contacts cannot enable it. No spatial-clearance scan
remains. Aim selection, propagation correction and homing respect the same original
owner exemption until the first external bounce. Other snakes/crowds remain valid targets.
Swept `BarricadeReboundSystem` and `CoverReflectionSystem` also record external rebounds
through `SnakeProjectileCollision`, covering fast contacts without solver events.
Barricade/cover sweep selection skips owner parts while the exemption remains active.
`SnakePunchOcclusion` tests the current owner's collider at mid-height in the horizontal
punch footprint (contact-radius fallback for colliderless fixtures), transforming by
current head position/rotation/scale. Player punch resolution, live aim-source eligibility
and presentation previews share this check, including detached repunches. Moving around
the head restores eligibility without stale collision-world positions.
`PunchResolution.Contains(EntityManager, Entity, ...)` also admits Snake sphere overlap
with the punch's vertical band, using `SnakeSegment.Radius`. The authored head Y=0,
tail offset -0.7m and player origin Y=0.5m place the tip centre 1.2m away, just outside
the saved 1.15m tolerance. Aim-source selection, preview and punch resolution share
this target-aware check; horizontal width/range, head occlusion, protected inner parts
and ordinary-enemy centre membership remain unchanged (SNAKE-002/006, PLAYER-003/004).
Ordinary solver propagation, ownership, feedback and launched-player danger remain
shared. Recovery defeats detached orbs at launch end; `SnakeOrbCleanupSystem`
destroys them and stale/ownerless attached pieces. Restart destroys every orb before
resetting heads and wave generations, ensuring full-tail reconstruction.

The Editor builder creates animated Blob/Yeti assets, spherical orb physics/rendering,
a 36x38m clipped court with two navigation obstacles and a single finite 12 Baseline +
2 Snake wave. Counts remain editable in `CP24_01_Snakes_And_Ammunition.asset`.
Bootstrap's legacy array includes `24 Cut The Tail`; no campaign catalog or player
build scene list changes. Rebuilding this encounter is explicit and restores open scenes.

## Bomb Exploder Presentation (2026-10-23, INFO-004, ENEMY-010/013)

`EnemyExplosivePrefabBuilder` wraps `Assets/Bomb Cute Series/Prefabs/Bomb.prefab`
in the existing Explosive physics root and retains its prefab GUID and spawn references.
It preserves the source prefab's authored scale and proportions; floor alignment
changes only the visual position. Explosive spawn initialization adds no role-specific
`PostTransformMatrix` scale, preserving the prefab's baked transforms.
Death samples (Die and Explode) translate the complete pose upward only when a
skinned vertex would cross the capsule floor. Sampling preserves bone rotation,
scale and proportions and computes culling bounds after this correction.
The Bomb texture uses `CrowdPunch/Cel/Enemy`; monster-atlas reapplication skips this
material folder. Native pack spark particles are omitted because they do not follow
ECS skin matrices. No enemy GameObject Animator runs in gameplay.

The existing 11-slot, 32-frame sample format stores Idle, Forward In Place,
Going To Explode, Bite Attack (two reserved slots), Take Damage, Spawn (recovery),
Spawn (optional emergence), Die, Take Damage (launch), and Explode. The Explosive
profile plays authored contact pursuit, recoil, recovery and defeat poses without
procedural pitch, tint flashes, pulsing emission or squash. Render children are
marked `EnemyVisualOwner.AnimationDriven`, as for the Goblins. Launch sequence
changes restart recoil; pooling resets playback. Optional ground spawning remains
at its existing setting.

`EnemyDamageResolution` queues an attributed detonation when accepted player-owned damage from
an enemy shot, returned Chicken orb, Mushroom beam, Trail section, or Wizard impact zone reduces
the Exploder's health to zero (ENEMY-013, CHICKEN-004). `EnemyAttackDetonationSystem` drains requests
created after the initial explosion pass through the same resolver before boss damage, recovery
and defeat counting. A returned orb continues through the Exploder and retains priority over a
blast when both reach the Chicken in the same step.

After per-source merging, `ChickenDamageSystem` and `RollingDamageSystem` process the strongest
eligible damage first inside each priority class. `BossHitOrder` uses punch sequence and geometry
for equal damage. Protected contacts are still consumed. `BossCollisionSystem` ranks Gatekeeper
head hits only after hand defense and interception have resolved (CHICKEN-005, ROLL-005, BOSS-001).

After defeat, `EnemyLandingAnimation.OrdinaryDefeatDuration` allows the Bomb's Die clip to finish;
an exploded body instead uses the short Explode duration, including when contact
detonation had no prior launch. `DefeatedEnemyLifecycleSystem` records the visual
deadline once before pooling. See `Docs/Verification/BombExploder.md`.

## Animated Ground Spawning (2026-10-22, INFO-006, COMBAT-018)

`EnemySpawnSettings.SpawnFromGround` is optional and defaults off. Profile baking copies
it into `EnemySpawnProfile`; initialization stores it in the prefab's disabled enableable
`EnemySpawnAnimation`. `EnemyAnimationAuthoring.SpawnMotion` identifies a sampled motion
(-1 means unavailable). Post-baking copies that motion's duration to the owner. The Goblin
builder samples the pack's Spawn clip in slot 7, preserving below-floor motion, configures
both body and mace and enables the setting on the shared Baseline profile.

After normal warning clearance, `EnemySpawnWarningSystem` grounds opted-in supported
bodies using the authored arena floor and physics collider bottom, preserving the reserved
XZ point. It locks `EnemyGroundConstraint`, clears velocity and starts the existing
Recovering clock for the clip duration, enabling `EnemySpawnAnimation`. Existing movement
and attack rules suspend activity while normal incoming combat remains available.
`EnemyAnimationSystem` overrides recovery poses with the shared spawn progress for every
skinned part. `EnemyRecoverySystem` disables the spawn state on completion or interruption;
pooling also clears it. Restart and pooled reuse enter the same warning/activation path.
No new MonoBehaviour, timer system, UI or alternate physics integration is introduced.
Missing clip/floor/collider or an unchecked option falls back to existing drop spawning.

## Enemy Spawn Warnings (INFO-006)

`EnemySpawnInitialization` reserves the fully initialized prefab at its chosen location,
adds `EnemySpawnWarning` and disables the root plus its linked children. Wave counters
include the reservation immediately, while Disabled excludes it from AI, combat, physics
and enemy rendering. Spawn-space, Wizard-cap, ammunition-supply and pillar-slot queries
explicitly include disabled reservations. Pooled returns and legacy restart use the same
warning path; wave restart destroys pending roots as well as active enemies.

`EnemySpawnWarningSystem` runs after the player bridge and ground-hazard cycle, before
wave spawning. After one second of simulation time it enables the reserved enemy at the
advertised position. Player overlap, blocked ground or warning/active ground hazards hold
the warning until safe; invalid sequence ownership destroys the reservation. The existing
physics-world index is restored for pooled returns before activation.

`EnemySpawnWarningPresentationSystem` reads disabled reservations and passes their floor
position, radius, remaining warning time and stable entity seed to `EnemySpawnBurrowMesh`.
The indication is a heaving, cracked soil mound with tumbling clods and small cartoon dust
puffs (2026-10-27, INFO-006/VISION-006). One immutable 474-vertex mesh and the instanced
Resources/EnemySpawnSoil material draw all soil in batches of up to 1023. The shader animates
heave, sway and clod arcs from per-instance simulation age; an expanded mesh bound covers
that displacement. Dust reuses CombatVfxLibrary.SporeCloud through one CombatSpriteMesh
batch. Geometry/instance buffers are reused. There are no per-enemy GameObjects, materials,
ParticleSystems or gameplay writes. Delayed reservations keep digging; cancellation and
activation remove their presentation on the next update. Duration (1s) and minimum radius
(.75m) remain prototype tuning; activation, safety checks and authored emergence are unchanged.

## Campaign spawn spacing (2026-10-12, LOOP-002/008, INFO-006)

All campaign wave assets use Batched spawning. Ordinary waves reserve up to four
positions every 1.5 seconds; level 1 uses three per second; the eight large arenas use
up to eight every two seconds. Existing defense batches (four every three seconds,
or four every four seconds in level 24) remain unchanged. Composition, defeat-based
activation, pre-wave delays and objective/boss tuning remain authored as before.

Campaign banks expand along their existing sides within arena/room bounds, away from
hazards and at least 3.5m from track routes. `CampaignSpawnLayoutBuilder` provides the
Editor menu `Crowd Punch/Campaign/Apply Spawn Spacing`; rerun it after rebuilding campaign
content with the original chapter, track or barricade builders. It edits campaign wave
assets only and restores the open scene setup. Navigation and physical-ground checks
remain authoritative for sampled positions in irregular floors or banks containing rocks.

`EnemySpawnSpacing` captures planar positions and `EnemyMovementSettings.SeparationDistanceMin`.
Wave batches, ammunition supply, pillar supply and pooled returns reject a candidate
closer than the larger minimum of the two profiles, in addition to collider clearance.
Per-archetype randomized preferences still control movement steering; spawn spacing uses
the common profile minimum. Successful reservations enter shared occupancy immediately,
including across sequences before ECB playback. Failed candidates remain queued for retry.

While the warning timer is running, chase and ranged positioning use warning positions
as separation neighbors and the movement motor limits approach velocity using the
reserved minimum distance and braking acceleration. Committed Dasher motion and
launched bodies retain their physical behavior. When the timer elapses, both separation
and braking release so an overdue spawn cannot pin an enemy that is blocking activation.
This resolves the Campaign 23 case where the Elite stopped just inside the seven-metre
spacing radius of an overdue warning. The advertised location remains reserved.
Activation waits for safe clearance and checks current occupants and same-update
activations. Pending legacy authored warnings can activate independently.

Verification on 2026-10-12: Unity compilation and all five spawn-spacing checks passed,
including navigation/room-bank inspection across all 80 scenes. The broader campaign run
passed 37/43 checks; six stopped at the pre-existing four-versus-three barricade-hit
assertion in `CampaignBarricadeRoomTests.AssertRooms` (unchanged scenes/settings). Track
route, composition/safeguard, boss-geometry and legacy-build checks passed. In a live
Campaign 78 Editor preview, the first wave reached 76/76 spawned and zero pending warnings
by 25.18s of simulation, with no runtime errors. The unattended player died during the
smoke check; restoring health/temporary invincibility resumed the same wave without an
asset change or campaign completion. This is a spawning smoke check, not a pacing playtest.

A warmed Editor spot check with 148 active enemies and eight reservations measured
0.0356ms per motor update (schedule plus completion), 0.6972ms per occupancy capture,
and 0.0271ms per full placement scan. These are local synthetic timings without collision
simulation, not OQ-001 hardware/FPS acceptance. `dotnet build Assembly-CSharp.csproj
--no-restore` failed during project-reference resolution without reporting C# errors;
Unity compilation was used as the authoritative code check.

## Campaign Chapters 1-8 (2026-10-10)

This section supersedes the historical fixed-run/build-registration descriptions below.
Bootstrap now references `Data/Campaign/Campaign.asset`: 80 stable IDs, eight chapter names,
and eighty available scene paths. `Scenes/Campaign/Campaign_01` through `_80` are editable additive
encounters with separate ECS SubScenes. Levels 4/6 use barricades, 7 uses rotating cover and
10 uses the copied Gatekeeper arena with unchanged geometry and campaign-owned settings.
Level 8 has a 100 x 100m floor and four finite waves of 40/60/76/94 enemies (270 total).
Shared ordinary profiles, original 23 gauntlets and legacy tuning are preserved.
The 2026-10-11 TRACK-006 update supersedes the straight-rail lengths/hit counts in the
chapter descriptions below; see Progressive campaign track routes for the current routes.
BARRICADE-007 likewise supersedes their single-gate layouts; see Progressive barricade rooms.

Chapter 2 adds Exploder and Dasher combinations, a shell/core target in level 12, a barricade
in 13, bidirectional tracks in 16/19, rotating cover in 17 and the Chicken boss in 20.
Level 18 has a 94 x 94m floor and phases of 28/35/42/56 (161 total). The shell uses
the existing zero-surviving-Exploders pair replenishment; tracks use existing physical arrival
completion. No runtime objective or enemy ownership/system ordering changed.

Chapter 3 adds armor with ammunition safeguards (21/28), Elite support (23/28),
finite protected-point defense (24), permanent ground patches (25/26/28), periodic
patches (27/28), a narrow gate (22), track (26), cover target (29), and Rolling Blob (30).
Level 28 is 100 x 100m with four allocations of 42/49/46/63 including three Elites
(200 before supply/replenishment). Hazard cycles are 4s inactive,
1.5s warning and 2.5s active; level 28's periodic pair has a four-second offset.
The defense batches four Baselines every four seconds across 12/16/20-enemy waves,
with five-second inter-wave delays and first-breach failure. `CampaignChapterThreeBuilder`
authors these assets using existing ECS systems and copies the Rolling Blob arena
without geometry changes, with separate boss settings and six replenishing Baselines.
Campaign gates from level 13 onward are 2m wide; solid side terrain seals the exit
and sits behind the front of the gate so edge shots hit the gate before the rocks.

Chapter 4 introduces Wizards (31) and Trails (33), mixes defense attackers (36), and
copies the complete Dino/pillar arena (40). Levels 32/39 use tracks, 34 a four-hit narrow
gate plus periodic shortcut, 35 a four-hit rotating target with Trail and Mushroom
Shooter support, and 37 a shell
with a permanent hazard in the outer corner. Level 32 rotates rail, block, socket and
markings together by -25 degrees. Level 38 has a 100 x 100m footprint and 42/49/63/88
enemy allocations (242 including two Elites), with Wizard and armor supply safeguards.
Wizard wave-clear encounters wait for persistent Wizard zones; Trails alone do not gate
completion. Level 36 explicitly disables replenishment and hazard completion gates;
its 14/18/20-enemy groups arrive in batches of up to four every four seconds. Dino retains
three successful pillar hits and two local Baselines per unconsumed pillar in addition
to eight general support enemies. Settings belong to the campaign, and shared mechanics,
ordinary profiles, system ordering and boss arena geometry remain unchanged.

Chapter 5 covers levels 41-50, including four barricade rooms (42), stop-and-go cover
with an 85-degree opening and 3s rotation/1s pause (44), a six-leg track (46), timed
finite defense without Elites (47), and the Gatekeeper rematch (50). LOOP-011 uses
shared profiles for Sporella at 43/45/48. Level 48 spans 100 x 100m with
42/49/56/63/80 allocated enemies, including two Elites and 28 LinkedPair endpoints.
Its checkpoints use the existing cumulative defeat mode after phase 3 and at
completion. The final phase applies existing Wizard safeguards and the Elite phase
applies armor safeguards. Trail remnants do not gate completion.
Permanent 3 x 6m rectangular pairs sit in level 42's inner pockets and level 48's
outer pockets. Levels 45/47/48 also have 2/2/3 periodic strips, using the existing
ground-hazard policy and Necropolis appearance. Level 50 copies the original
boss transforms and collision meshes, adds navigation authoring and two 3 x 8m
periodic side sectors staggered by four seconds, and maintains 12 Baselines plus one
Ranged enemy with four-second replenishment. Its campaign settings use 360 health,
.65/.65/.85s warnings and unchanged 2.8/2.8/3s recoveries. The configurable baked
warning floor defaults to .8s so legacy tuning retains its previous behavior.
Protected-zone levels exclude Elites (PROTECT-001).
`EnemyWaveSpawnSystem` omits Elite replenishment tags in protected-point sequences;
`EliteWaveReplenishmentSystem` also rejects those owners. This preserves finite
16/20/22-enemy defense groups at level 47, arriving in batches up to four every
four seconds with timed overlaps. Victory requires cumulative attacker resolution.

Chapter 6 covers levels 51-60 using existing runtime mechanics. Level 51 uses the
shell and specialized Exploder pair, 53 reverses its 90-degree cover opening every
five seconds at 30 degrees/s, 54 has a seven-leg track, and 56 has five barricade
rooms. LOOP-011 adds one Mushroom Shooter to 53 and one Sporella to 54 via their
existing bounded supplies. Level 57 has finite groups of 16/20/22 without Elites,
batches of four every four seconds and timed advances. Levels 55 and 58 apply
Wizard ammunition and persistent-zone waits in their final phases. Armor
safeguards apply where armor appears. Level 58 spans 100 x 100m with allocations
of 42/49/56/63/88, including two Elites and 28 LinkedPair endpoints. It uses
existing timed advancement and cumulative clears at the midpoint and finish.
Levels 54/55/57/58 have 3/3/3/5 periodic strips, respectively, using the Canyon
appearance. Level 60 retains two side strips. All use 4/1.5/2.5s
inactive/warning/active cycles.
The Chicken rematch (60) preserves the original arena's transforms and collision meshes,
with campaign-owned 2100 health, movement-leading shots, .8s wind-up, 1.5s shot spacing,
and unchanged single/paired/paired stages. Its support is eight Baselines and two
Exploders with four-second replacements. No runtime enemy ownership or system ordering
changes are needed. `CampaignChapterSixBuilder` owns the recipes and the in-place revision.
`CampaignLifecycleCheck.StartChapterSix` verifies the Chapter 5/6 boundary and progression
using an isolated save and controlled completion injections.

Chapter 7 covers levels 61-70 using existing runtime ownership and system order.
Level 62 ends its six-room chain at the centered gate and exit. Level 64 takes
four shell explosions, 66 pauses its 90-degree cover for one second on each hit
(otherwise 25 degrees/s), and 69 uses the eight-leg track. LOOP-011 adds timed
shooter combinations and three periodic warning strips each to 63/65/67.
Level 68 spans 100 x 100m with allocations of 35/42/49/49/56/64 enemies plus
18 Snake tail segments. It uses six staggered periodic strips, timed overlaps,
and cumulative clearance at the Elite checkpoint and finish. The existing
armor and Wizard safeguards apply in their respective phases. Snake tails and
Trail remnants have no independent clearance requirement. The Rolling Blob rematch
(70) preserves the original arena geometry, uses 600 health, physical reflection and
2.5/1.8/1.2s pauses with unchanged roll speeds, and maintains eight Baselines plus two
Exploders. Two periodic outer pockets preserve its central space. All settings and
waves are campaign-owned. `CampaignChapterSevenBuilder` owns the recipes and in-place revision.
`CampaignLifecycleCheck.StartChapterSeven` probes the Chapter 6/7 boundary and progression.
The authoring floor mesh now triangulates concave outlines with ear clipping instead of
a vertex fan. Chapter 7's stepped/notched floor visuals (61/64/69) were rebuilt; existing
chapter assets were not regenerated. The continuous convex floor collider remains in
place to avoid triangle-edge deflections, with enclosing walls limiting playable space.

Chapter 8 covers levels 71-80 using the same runtime ownership and system order.
Level 72's four-hit cover retains its 100-degree opening, 30 degrees/s rotation
and six-second reversals. Its bounded support includes a Wizard, Trail and
Mushroom Shooter. Level 74 retains seven barricade rooms and its final hazard
pockets. Level 76 uses three shell explosions and the specialized Exploder pair.
Protected-point levels 75/77 have finite groups of 18/20/24 and 20/22/24,
respectively, in batches of four every four seconds with timed advances. They
exclude Elites, Wizard supply and persistent-zone completion waits. Once armor
appears, the fallback remains enabled through later phases so it can supply
launchable enemies for surviving protected armor. Replacement bodies retain
wave ownership and count toward clearance and breaches.

Level 78 spans 100 x 100m with allocations of 35/42/49/49/56/72 enemies plus
18 Snake tail segments. It uses a cumulative Elite checkpoint and final clear,
including the existing Wizard-zone safeguard in the final phase. Levels
73/75/77 have four periodic strips apiece and 78 has seven, all with the Citadel
appearance. Level 80 retains the original two outer warning strips. The Dino
rematch retains its pillar layout, requires three successful pillar hits, uses
6/4.5/3.5s chase stages and a one-second warning, and keeps two local Baselines per
pillar plus 10 Baselines, one Ranged enemy and one Dasher in general support.
`CampaignChapterEightBuilder` owns the recipes and in-place revision.
`CampaignLifecycleCheck.StartChapterEight` exercises the preceding milestone and
Chapter 8 with controlled injections and an isolated save.

The Chapter 4 multi-wave profile found hidden pooled bodies still generating contacts
at their common storage position. `EnemyRespawnSystem` now queues a shared-component
change through its local ECB when a body actually enters the pool: `PhysicsWorldIndex`
becomes `uint.MaxValue`, reserved here as an unsimulated pool index. Visible landing
responses stay in world 0. Safe respawn restores world 0 before the next physics build;
colliders, masses, ownership, corpse timing and replenishment delays are preserved.
The repository has one simulated physics world (0); adding another world must preserve
this reserved-index contract. This prevents accumulated earlier waves from generating
quadratic contacts below the arena, including costly Wizard collision-event scans.

`GauntletSequence` remains the sole scene lifecycle owner. It selects campaign paths or the
preserved legacy scene arrays, handles completion/failure/retry, places and heals the player,
and exposes menu state. `CampaignCatalog` owns authored identity/content availability;
`CampaignProgress` owns versioned local JSON completion, sequential unlocks, backup recovery
and atomic replacement. The normal save is `Application.persistentDataPath/campaign-v1.json`.
`CampaignSavePath` selects that directory for builds and for Editors without a local override
(LOOP-007). Agent Editors may use ignored `UserSettings/CampaignSaveDirectory.txt`, containing
`LocalSaves` on one line, to place normal and Editor-preview campaign files in their own
project-root `LocalSaves/` folder. Absolute directories are also supported. Both the local
configuration and `LocalSaves/` are ignored by Git. Empty or unreadable configurations fail
rather than falling back to a personal save. Player builds never read the override. Worktrees
keep the shared product name and ProjectSettings; window labels remain local Editor tooling.
Each successful playable campaign entry snapshots whether the level was already complete.
Retry, Next Level and level selection therefore use the same replay rule (LOOP-006).
Replays cannot regress saves. Unavailable future chapters can be unlocked but never loaded.
Chapter completion offers Continue into the next implemented chapter. Level 80 unlocks
the level 81 finale. CampaignComplete requires the full completion sentinel at index 81, including the finale. Existing stable-ID saves need no migration.

For LOOP-007, F5 in the runtime debug panel toggles `CampaignProgress.AllLevelsUnlocked`.
This session flag starts off and bypasses sequential unlock checks while active. The panel refreshes
open selection and results screens. Continue uses the next unfinished level. Clearing the campaign
save retains the current debug toggle, and `CanSelect` still rejects unavailable catalog entries.

`PauseMenu` routes campaign presentation to the uGUI `CampaignMenu`, retaining the pause input
and EventSystem. `CelComicUi` references the imported fonts, Kenney button texture, prompts and
menu sounds. `ArenaBrowser` shows one catalog encounter with its authored objective, replay or
lock status, and a chapter jump. The catalog and sequence still decide which encounters can load
(LOOP-007). Replay results retain Retry and Next Level. The score tally and temporary callouts
use the display font (LOOP-006, SCORE-001). The campaign keeps its thin player and boss health
bars and exposes retry through Pause (INFO-002, INFO-007).

For LOOP-007, the main rail opens `RingsideCredits` from `CampaignMenu`. The reader uses the
shared Ringside controls, UI navigation actions and device prompts.
Edit the lead credit and optional multiline Special Thanks in
`Assets/CrowdPunch/Resources/CreditsSettings.asset`. The roll reads both fields when opened
and hides blank rows. Up and Down scroll the
current text, Left and Right choose footer buttons, and Page Up and Page Down scroll by
viewport. Back returns from a notice to the previous scroll position in Credits, then restores
the Credits launcher on the main rail. The Windows build and in-game reader share
`Assets/StreamingAssets/ThirdPartyLicenses/ThirdPartyNotices.txt`. Each `## ` heading starts
one section. Keep license text and contributor names in their original form. The UI tables
supply the controls and role labels.

The main menu and its browser use a presentation-only `MenuLaunch` prefab (LOOP-007).
`CameraFollow` delegates to `MenuLaunchCamera` while the menu preview gate suppresses
input, damage and combat feedback. The camera sweeps a slow arc around frozen skins
from PlayerModel and EnemyBaseline, with the contact point behind the impact graphic.
Reduced Camera Motion holds the current angle. No encounter loads or registers an entry
until selection. Returning unloads the arena under black before enabling the menu lighting.
Browsing from a paused run keeps that run paused so Back and Resume can return to it. No runtime
MonoBehaviour queries enemy entities. Health binding occurs in Start because Bootstrap may create
PlayerHealth after the sequence's early Awake.

The existing Level Play window has Campaign and Legacy tabs. Campaign Editor previews permit
any implemented level and do not write the normal campaign save; legacy launches use Editor-only
scene loading without needing build registration or reading/writing campaign progress.
`CampaignBuildRegistration` keeps Bootstrap and available campaign scenes in build registration,
including after legacy recipes try to register their scenes. Validation/legacy scenes stay out.

`CampaignChapterOneBuilder` reuses the existing geometry/wave/environment authoring functions
with explicit campaign output folders. Its creation command refuses to overwrite an existing
catalog; subsequent tuning is performed directly on saved assets. It reloads asset references
after single-scene loads, which can unload cached Unity objects. Waves, floor meshes, objective
and boss settings belong to the campaign; ordinary profiles and nature materials remain shared.

`CampaignChapterTwoBuilder` also refuses to overwrite an existing batch. It copies the complete
shell/track objective visuals from legacy scenes and remaps cross-root socket references into
the new scenes, with separate settings. The Chicken main/subscene pair is copied with arena
transforms and collision meshes preserved. Its campaign crowd is six Baselines at a four-second
replacement delay. Build registration now contains Bootstrap plus forty encounters.

`CampaignProgress` skips disk writes for already saved completions and retries transient file
replacement locks with a bounded total delay of 70ms. Persistent I/O failures still surface in
the existing error path. Tests exercise a deliberately locked backup and replay backup stability.

A new campaign save generation commits to the local backup before replacing the primary.
On load, the newer reset generation wins, with the primary preferred within the same
generation. This keeps pre-reset completions and scores out of recovery after a corrupt
primary or an interrupted reset. A normal save rotates only a readable primary from its
own generation into the backup. A readable reset from an older build refreshes any
known stale backup (LC-07, LOOP-007).

Local and Steam saves validate the original v1 JSON tokens before completion or reset
precedence is applied. The version must be an integer and the completion array must be
explicit, with nonblank string IDs. The reset timestamp may be omitted for legacy saves.
When present it must be an integer in the supported tick range. An explicit empty array
with a valid newer reset remains supported. Malformed cloud data defers synchronization.
Before overwriting a malformed local file, the game preserves its bytes in a sibling
`.corrupt-<id>` copy that is excluded from recovery and cloud sync (PI-01, LOOP-007).

An inaccessible primary or backup leaves campaign writes and cloud publication paused.
Only a missing-file exception counts as an absent copy. Before committing, the game
re-reads both copies and merges completion IDs and best scores within the same reset
generation. The newer reset still supersedes older data. Clears earned during a read
failure remain queued in memory and the sequence retries recovery once per second
on the main menu and result screens when no scene transition is active. A successful retry updates the
campaign menu. Closing the game before recovery discards the in-memory queue
(PI-02, LOOP-007, SCORE-001).

`CampaignTests` covers progress persistence, corruption recovery, sequential unlocks, asset
references and the large-wave specification. `CampaignLifecycleCheck` is an explicit Editor-only
controlled probe using an isolated temporary save and injected defeats. It checks loaded ECS
ownership, all ten transitions, retry, chapter completion and replay. Its evidence is not a
human combat, duration or difficulty playtest. See `Docs/Verification/Chapter1.md` for results.
`CampaignChapterTwoTests` checks existing-save continuation, Chapter 3 availability, objective
references and the unchanged Chicken arena. `CampaignLifecycleCheck.StartChapterTwo()` starts
at Gatekeeper using a temporary save and checks Chapter 2 plus the chapter boundary. See
`Docs/Verification/Chapter2.md` for that batch's evidence and playtest limits.
`CampaignChapterThreeTests` covers continuation through level 30, mixed crowd counts,
defense and hazard wiring, navigation clearance, and preservation of the Rolling Blob arena.
`CampaignLifecycleCheck.StartChapterThree()` checks the Chicken-to-Chapter-3 boundary,
defense failure/retry and batching, hazard phases, track arrival, and chapter completion
using an isolated save. See `Docs/Verification/Chapter3.md` for results and the large-crowd
profiling that led to the bounded Elite staging search described below.
`CampaignChapterFourBuilder` authors levels 31-40 without overwriting existing encounters.
`CampaignChapterFourTests` covers save continuation, large-wave safeguards, navigation,
objective references, and identical Dino/pillar geometry. `StartChapterFour()` extends the
controlled lifecycle check through mixed defense, including final partial batches, and
checks the six pillar ammunition bodies. Evidence is in `Docs/Verification/Chapter4.md`.

## Architectural Shape

Crowd Punch uses a hybrid Unity architecture:

- The large player, input, camera, player health, and UI are GameObjects with MonoBehaviours.
- Enemies, crowd movement, enemy physics, combat requests, spawning, lifetime, and ECS presentation data are Entities.
- `PlayerEcsBridge` is the narrow runtime boundary between the GameObject player and ECS.
- Authoring components in the arena subscene are baked into runtime ECS data.

## Scenes

- `Assets/CrowdPunch/Scenes/Bootstrap.unity` â€” persistent GameObject scene and application bootstrap. Its `GameBootstrap` object owns the fixed `GauntletSequence`; it contains no arena SubScene.
- `Assets/CrowdPunch/Scenes/Gauntlets/Gauntlet_01.unity` â€” First Line, the first additive gauntlet, containing its player entry point, light, and arena SubScene reference.
- `Assets/CrowdPunch/Scenes/Gauntlets/Gauntlet_01` through `Gauntlet_23` each contain their matching ECS SubScene. Twenty-three gauntlets are included after Bootstrap in Build Settings and in the Bootstrap level selector. The first ten remain ordinary encounters; gauntlet 11 is The Gatekeeper boss, gauntlet 17 introduces Wizards, gauntlet 18 introduces protected-point defense, gauntlet 19 introduces Trail enemies, gauntlet 20 introduces the Chicken boss, gauntlet 21 introduces the Rolling Blob, gauntlet 22 introduces Dino Pillars, and gauntlet 23 introduces fixed ground hazards. The separate navigation validation scenes remain outside progression.
- Authored gauntlet scenes load additively around Bootstrap. Each owns a `GauntletLevel` entry point and its own ECS SubScene containing layout collision, arena bounds, spawns, and waves.

## Source Layout

The Rolling Blob encounter is described in [Rolling boss ownership and lifecycle](RollingBoss.md).
Its separate dynamic, upright body uses Unity Physics and capsule sweeps against actual static
geometry for immediate obstacle redirects. Cycle stage is committed separately from health stage;
hits never rewrite surviving action timers. Three boss types now share bounded wave ownership,
health-bar presentation, sideways body rebounds, completion and restart integration.

The Chicken encounter is described in [Chicken boss ownership and lifecycle](ChickenBoss.md).
Its separate kinematic body, manual swept bouncing projectiles and combined hit resolver do not
enter ordinary Enemy lifecycle queries. Both bosses share bounded wave ownership/replenishment,
the health-bar bridge and level completion while retaining separate attack/damage state.

The first boss is described in [Boss encounter ownership and lifecycle](BossEncounter.md).
Its separate head/hand components never enter ordinary Enemy queries. The dedicated baked boss
settings asset and one supporting EnemyWaveSettings wave own tuning; focused coordination,
physics motion, collision, replenishment, reset and presentation systems implement the encounter.

Gauntlet 11 uses `BossRoundArenaBuilder` (**Crowd Punch > Levels > Apply Round Boss Arena**), also called by the boss rebuild recipe. A grass disk and 64 overlapping rock perimeter colliders enclose a 19m court; the head follows a 20m circular route and protrudes inward. The existing player collision bridge blocks traversal behind the head. The supporting wave spawn rectangle is inscribed inside the court. Shared nature materials and the `rock_largeA` / `ground_grass` meshes reuse the earlier visual recipe. No runtime system or ownership change is needed.

The ten gauntlet SubScenes use nature-kit environment visuals authored by
`Scripts/Editor/GauntletNatureEnvironment.cs` (**Crowd Punch > Levels > Apply Nature Kit Environment**).
It fits `rock_largeA`, `path_stone`, `ground_pathTile`, and `ground_grass` from
`Models/kenney_nature-kit` to the existing perimeter, lanes, entry aprons, and backdrop.
Repeated pieces are combined into one visual mesh per original renderer under
`Data/GauntletLayouts/Nature`; shared, instanced URP materials live in `Materials/Nature`.
Custom floor polygons retain their vertices with separate grass-top and stone-side materials.
Original transforms, floor collision meshes, perimeter colliders, bounds, and encounter
authoring are unchanged (LOOP-002, VISION-004). This adds no runtime system or collider.
Reapplying preserves existing material edits. After using **Rebuild Ten Gauntlets**, reapply
the nature environment; that older recipe still creates the original blockout visuals.
The kit selection implements the requested environment replacement without closing the
broader art-direction question OQ-015.

All game code is under `Assets/CrowdPunch/Scripts`:

- `Mono` â€” GameObject player, camera, UI, and bridge registry.
- `Authoring` â€” inspector-facing baking inputs.
- `Configuration` â€” reusable ScriptableObject tuning consumed by scene-facing MonoBehaviours and bakers.
- `Bakers` â€” conversion from authoring objects to ECS components.
- `Components` â€” data-only ECS state and requests.
- `Systems` â€” initialization, bridge, AI, movement, combat, physics, lifetime, and presentation.
- `Groups` â€” explicit update phases.
- `Editor` â€” arena authoring inspector support.

There are currently no game-specific assembly definitions; scripts compile into Unity's generated assemblies.

`LevelPlayWindow` (**Window > Crowd Punch > Level Play**, also **Crowd Punch > Levels > Level Play Window**)
reads Bootstrap's authored `GauntletSequence` in an isolated preview scene and starts Editor Play Mode
from a selected gauntlet. It temporarily sets `EditorSceneManager.playModeStartScene` to Bootstrap;
an editor-only, one-shot `SessionState` selection is consumed by `GauntletSequence.Start` before
the usual first-level load. Normal additive loading, restart and onward progression remain owned
by the sequence (LOOP-002/006). The previous Play Mode start scene is restored on returning to Edit Mode.
The chosen level is remembered in local Editor preferences; no scene asset or build gameplay changes.

## Ownership Boundary

`EnemyFacingSystem` runs in `GamePostPhysicsGroup` after respawn processing and the Dasher
rotation lock. Active and Recovering enemies normally face the available player's horizontal
position (INFO-004), with yaw angular velocity cleared and position/linear velocity preserved.
A charging Baseline faces resolved planar velocity, then movement intent/committed direction
when stationary, including while the player is unavailable; this never steers its charge.
Active Dashers normally face the player, but a Dasher in its committed `Dashing` phase faces
its locked dash direction. Launched enemies
instead face current horizontal physics velocity, including after collisions and homing,
even when the player is unavailable. Defeated rotations are untouched. Enabled respawn requests and coincident horizontal
positions skip facing. The resulting root rotation feeds enemy-local animation blending.

`Enemy.prefab` nests the humanoid `Models/BaseEnemy/BaseEnemy.prefab`, fitted to its existing
physics capsule. `EnemyMovement.controller` remains an editor-side animation source: runtime
enemies do not create GameObject Animators. `EnemyAnimationSampling` evaluates its idle and
eight directional poses (including mirrored diagonals), plus the `Flying.fbx` state, at 32 normalized phases per motion.
The generated `Animation/EnemyMovement.bytes` contains durations and 88 root-relative skin
matrices per pose. Rebuild it with **Crowd Punch > Animation > Rebuild Enemy Samples** after
editing the controller, clips, avatar, or mesh. The baker rejects stale source hashes and
bone ordering; it converts the samples into a shared blob with no runtime UnityEngine references.

`EnemyAnimationAuthoring` belongs to the skinned renderer. Its baker stores the owning enemy
entity, shared pose blob, blend response, and per-instance playback state there.
`EnemyAnimationSystem` runs a Burst parallel job in `GamePresentationGroup`, which precedes
Entities Graphics' `DeformationsInPresentation` group. It reads `DesiredMovement` in enemy-local
space, normalizes by `EnemyMovementSettings.MoveSpeed`, damps the blend, and interpolates idle,
the two surrounding movement directions, and neighboring sample frames into `SkinMatrix`.
Cycles start at entity-specific phases to avoid synchronized crowds. Matrix blending is a
sampled locomotion approximation, not a general runtime Animator-controller interpreter.

`EnemyBaseline.prefab` uses the Goblin Trooper Variant through the sampled GPU-skinning
path and `EnemyAnimationProfile.Goblin`; see Goblin Baseline Presentation above for the
contact, hit and lifecycle mapping. Its textured materials live under
`Materials/Enemies/GoblinBaseline`. The controller, body/mace CPA3 samples, equipment mesh
and shared prefab can be rebuilt through **Crowd Punch > Enemies > Rebuild Baseline Prefab**
(ENEMY-012, INFO-004). The older `Baseline` profile remains available to other creature
prefabs that use its simpler idle/walk/launch/death mapping.
All enemy prefab builders enable `Collider.providesContacts`; the baked physics collider must
raise collision events for `EnemyLaunchCollisionSystem` to propagate launched state (COMBAT-002/003).

`EnemyDasher.prefab` uses the same sampled GPU-skinning path with the generic-rigged
`Models/UltimateMonsters/Flying/Dragon.fbx`. Its `EnemyAnimationProfile.Dasher` selects a
narrow state mapping: `Flying_Idle` loops while stationary, `Fast_Flying` loops while moving,
and `Death` plays once for `Defeated`. Intentional dashes and the shared `Launched` phase both
hold the first sampled frame of `Fast_Flying`, leaving dash direction and launch physics under
their existing ECS owners (ENEMY-005/007/008). The generated `EnemyDasherMovement.bytes`,
controller, prefab, and skinning material can be rebuilt with **Crowd Punch > Enemies > Rebuild
Dasher Prefab**. `EnemyDasherSpawnSettings` references that prefab directly.

`DasherTelegraphBridgeSystem` publishes each preparing or dashing Dasher's presentation ID, position,
locked aim, and normalized preparation progress through `PlayerEcsBridge`. `CombatFeedback`
owns a bounded `DasherTelegraphParticlePool` of the generated `Prefabs/Feedback/DasherTelegraph`
effect. Cream puffs and white speed accents follow the unchanged body scale, with emission
building through preparation and held at full rate during dash. World-space puffs leave a short
wake. Leaving both phases, interruption, pooling, restart, or suspended feedback clears it without
changing gameplay state or storing an ECS entity in a MonoBehaviour (ENEMY-005).

Physics transforms and velocities are read-only to animation. Launched bodies play Flying
from its first frame on launch entry or a changed launch sequence (including re-punch),
clamp at the final frame, and apply visual pitch from vertical versus horizontal velocity.
Their collider remains upright; yaw comes from `EnemyFacingSystem`. At zero velocity,
the last facing is retained. Sampled bounds include all possible flight pitches.
On launch end, Recovering and Defeated bodies play `Falling Flat Impact.fbx` once and hold
its endpoint (COMBAT-010/011). Living enemies fit the impact into their remaining recovery
window before resuming locomotion; a re-punch immediately restarts Flying. The landing
clip imports vertical root motion into the pose, so the body lowers during the fall.
Sampling raises any below-floor retargeted pose to the model ground plane using the same
four-weight skin matrices used by ECS, and includes that offset in the sampled bounds.
This moves only the visual body; physics position and collider remain unchanged. The height
regression verifies all 32 poses stay above the model floor, finish grounded and lower the
body by more than 0.8 model units.
The landing pose does not inherit flight pitch. The visual post-baking system puts `EnemyLandingAnimation.Duration`
on the owner. Defeat processing uses that duration as `RespawnRequest.PoolNotBefore` for
previously launched bodies, so a stopped body is not pooled before its impact can play.
Pooled enemies reset playback and skip pose updates. Sample format CPA3 contains eleven motions;
Flying and impact endpoints are sampled explicitly, while locomotion wraps between samples.
Impact validation: ten animation cases and a lifetime check pass, covering recovery/defeat
impact playback, endpoint hold, re-punch interruption, and pooling before/after the visibility
deadline. A live defeated enemy showed advancing impact playback at phase 0.506, eleven
baked motions, finite skin positions and `IsPooled = 0`. The C# build has zero errors.
Flying validation: eight animation regression cases and seven facing cases pass, including
re-punch restarts, endpoint hold, flight pitch, redirected velocity and unavailable player.
A live launched enemy reported ten baked motions, advancing Flying playback, finite skin
matrices and a facing/velocity dot product of 1. The C# build passes with no errors.
`EnemyAnimationVisualBakingSystem` connects the additional skinned rendering entities to
`EnemyVisualOwner` and the existing body-color feedback (INFO-004). `EnemySkinning.shadergraph`
retains the Sidekick surface shading, adds compute deformation, and multiplies the result by
the ECS `_BaseColor` override. Sampled motion bounds include a small padding for culling.
The graph uses full precision: the compute deformation buffer index must remain a float
for the package's DOTS-instancing lookup; inheriting the Sidekick graph's half precision
produces an invalid DOTS shader variant.
`EnemyStaticShapeMesh` resolves the BaseEnemy model's fixed blend-shape proportions into
`Animation/EnemySkinningMesh.asset` during the same rebuild command. The enemy prefab uses
this generated mesh with its original bone weights, bind poses, topology and surface data.
The source model remains the input on every rebuild, so shape deltas cannot accumulate.
The current source uses two blend-shape frames at weights 0 and 100; generation rejects
unsupported active frame layouts. The renderer explicitly uses four bone influences so
editor bounds sampling does not depend on the selected quality tier.
Runtime enemies need only bone deformation, avoiding the GPU blend-shape path that produced
intermittent out-of-range vertices on the current Direct3D12 setup. Proportions are fixed;
future animated facial/body morphs would require a separately validated runtime path.
With Unity 6.6, INFO-004 enemy renderers use a runtime mesh ID before Entities Graphics
deformation. The package's baked mesh lookup skips negative shared-component indices.
`EnemyAnimationVisualBakingSystem` marks the additional skinned renderers for registration.
`EnemyDeformationMeshRegistrationSystem` processes each renderer on its first visible update,
retains its baked material and submesh, and shares one registration among live users of a mesh.
On scene teardown, each renderer's cleanup component releases its share. The system unregisters
the mesh when its last renderer is destroyed (CP-LS-02, LOOP-006/007).
[Unity issue UUM-146932](https://issuetracker.unity.com/issues/23375/skinneddeformed-entities-render-incorrectly-or-become-invisible-when-viewed-in-the-game-and-scene-views)

This uses the installed Entities Graphics experimental deformation path; GPU work and mesh
cost still need profiling against the unresolved crowd/hardware targets in OQ-001.

Validation (2026-09-10): six isolated ECS regression checks cover looping/interpolation,
enemy-relative direction, partial-speed strafing, launch/recovery/defeat without physics
writes, pooling/reuse, and missing owners. Unity Play Mode confirms the baked renderer,
body-color ownership, animated poses and shadows. An isolated 500-enemy/88-bone CPU playback
measurement averaged 0.30 ms per update over 300 updates after warmup on an i9-14900KF
(RTX 4090); this includes scheduling/completion but excludes GPU rendering and gameplay.
A separate live rendering check reached 518 animated instances, with 518 valid distinct
owners and body-color renderers, independent phases, and no shader errors. This is a
rendering/ownership smoke check, not an end-to-end crowd frame-rate benchmark.

Glitch validation (2026-09-11, Direct3D12): before the static-shape mesh change, a clean
120-frame GPU bounds probe found 48 frames exceeding four local units (maximum 15.63).
After rebuilding, both the single-enemy and 64-enemy checks completed 300 frames with
zero non-finite or oversized vertices (maximum absolute coordinate 1.77 and 1.83).
The mesh regression compares CPU-skinned positions and normals with the original model
within 0.0001, and checks unchanged bone weights, bind poses and topology. It and the six
ECS playback checks pass. The C# build completes with zero errors and package warnings.

`PlayerModel.prefab` owns the supplied `Models/Player/rig.fbx` humanoid skin, its textured
`PlayerFighter` production cel material, `Animation/PlayerMovement.controller` and
`PlayerMovementAnimation`. `PlayerAppearanceBuilder` rebuilds this visual prefab while retaining
its root/component identities. The visual root scales the small source model by 2.35;
authored upper-chest, head and hand scales emphasize the broad brawler silhouette. The existing
scene-owned player transform and collision geometry remain unchanged. The single skin uses a
conservative animation bound and an Always Animate Animator. The supplied normal map is imported
as linear normal data and used at low strength; matte shading preserves the base texture detail.

The `MoveX`/`MoveZ` directional blend tree uses project-owned copies of Heavy Fighter's Idle,
WalkForward and WalkBackward clips. Forward/backward playback is 1.35x. The pack has no strafes,
diagonals, hit reaction or dash, so the existing directional jogs and Hit To Body reaction remain.
Copies under `Animation/HeavyFighter` retain humanoid retargeting, loop locomotion and strip events;
horizontal travel is extracted and discarded by disabling Animator root motion. Supplied model,
texture and animation binaries and animation importers remain unchanged.
`PlayerController.LocomotionVelocity` publishes only
voluntary movement (including the committed dash displacement). The obstacle sweep attenuates
it near a solid stop. Animation can reuse that result for the same direction before the next
sweep. Knockback and punch approach never supply locomotion speed.
The presentation component reads it relative to player facing, normalizes by authored move
speed and clamps to the jog blend radius. Direction and magnitude are damped separately;
full-speed direction changes stay on the walking ring. Reversals of at least 150 degrees
switch directly to the new heading while retaining the stride. Disable and player
reset clear the published velocity. The model discovers its parent controller at runtime,
so the Bootstrap prefab instance inherits animation support without additional scene wiring.
This preserves PLAYER-002 camera-forward facing and PLAYER-005 independent dash/punch timing.
`PlayerController.DashDirection` exposes the committed dash direction for presentation.
`PlayerMovementAnimation` switches the base layer to a four-direction dash blend tree and
blends diagonal directions. Each non-looping child has a normalized one-second duration;
the `DashSpeed` playback multiplier is the inverse of the gameplay dash duration, so each
clip plays once over the full dash rather than looping or scrubbing its motion time.
The supplied Standing Dodge FBXs in `Animation/Dash` are copied into project-owned non-looping
humanoid clips with extracted horizontal/root rotation travel; root motion stays disabled.
Dash end, interruption and presentation disable restore locomotion. The existing upper-body
punch layer and torso correction remain independent of dash direction and timing (PLAYER-002/005).
`PlayerDashAnimationBuilder` applies this setup and is also called by the appearance rebuild.
`PlayerTurnAnimation` observes signed player-facing yaw while stationary and plays the supplied
Left/Right Turn clips as non-looping steps on the base layer. A ten-degree
accumulated turn above 15 degrees/second suppresses idle jitter; sustained turns repeat steps,
reversals select the opposite clip, and starting locomotion or a dash interrupts the step.
Entry blends over 0.2 seconds. After 0.06 seconds without qualifying rotation, the
pose returns to idle over 0.08 seconds rather than waiting for the clip to finish.
Entry, exit, stop delay and activation thresholds are independently serialized on the visual prefab.
The complete source pelvis, legs and foot IK reference are evaluated together; a leg-only
override over idle would retain idle's turned/lowered pelvis and force IK to distort the knees.
The existing upper-body layers and spine correction keep torso/punch orientation independent.
Root motion remains disabled and punch/hit layers retain priority (PLAYER-002/005).
`PlayerTurnAnimationBuilder` imports humanoid turn sources, creates project-owned clips and
wires the existing player visual prefab; the appearance rebuild reapplies this setup.
Animation follows movement intent, so pressing against a blocking wall still plays locomotion.
`PlayerIdleFootPlanting` stabilizes the project-owned Idle clip's body reference and both
humanoid foot IK targets at the first idle pose, while preserving other animation curves.
The locomotion state's foot IK solves the legs onto that stance. Height is based on the
feet with vertical root travel extracted, so the sole plane is model-space zero. Walking
and strafe clips retain animated goals and blend out of the idle stance through the existing
directional blend tree. Player roots, colliders and gameplay movement are unaffected. The
appearance builder reapplies this treatment on rebuild; `Plant Player Idle Feet` applies it
to the existing saved Idle without rebuilding character geometry or resetting punch tuning.
No ECS ownership, physics ordering, or open art-direction decision (OQ-015) changes.

`PlayerPunchAnimation` drives the always-weighted `Upper Body Punch` override layer using
`PlayerUpperBody.mask` (torso, head, arms, and fingers; root and legs remain locomotion-owned).
The non-looping Heavy Fighter `Punch` clip is sampled through the state's `PunchTime` motion-time
parameter. Clip-specific ready, contact and rotation-end frames are serialized on
`PlayerPunchAnimation`; the prefab's 30 fps clip uses frames 4, 8 and 8 (scene overrides are
preserved). The ready frame is held when available. `PlayerPunch.PunchStarted` fires
only for accepted requests and immediately skips from Ready Frame to Contact Frame before
the ECS hit/miss acknowledgement, independently of `snapToContactOnHit`. While awaiting a
result or when cooldown is zero, post-contact playback uses the Inspector's
`punchSpeedMultiplier` (prefab 1.35). `PlayerPunch.CooldownStarted` immediately
switches presentation to the contact pose for either acknowledged outcome. Cooldown posing
takes precedence over strike playback: `CooldownProgress` plays forward from contact to the
clip's end, wraps to frame zero, then plays forward to the configured ready frame. Both
segments share the selected hit/miss duration at one continuous clip playback rate. A zero
duration permits normal strike/follow-through playback and then returns to ready. Another
accepted punch restarts the strike even if the previous visual has not finished. `PunchStateReset` cancels visual
playback on gameplay reset/disable. Animation never delays hits, spends cooldown, or changes
dash movement (PLAYER-005, PLAYER-009). The shared cooldown property also drives hand feedback.
`PlayerPunchCooldownFeedback` falls back from the configured legacy `hand_r` name to the
humanoid RightHand (`mixamorig:RightHand` on this model), scales it from the authored
cooldown multiplier to the ready multiplier, and creates the hand-bound particle systems at runtime.
The looping aura increases its emission and size during recovery before changing to the ready
  color; a separate burst flashes once when recovery completes.
  The `Enable Cooldown Aura` toggle in `PlayerPunchSettings` controls both continuous aura
  colours, including live changes; disabling it clears existing aura particles while preserving
  the hand scaling, ready pop and completion burst (PLAYER-008).
  The campaign fist grows from 0.90 to 1.16 times animated scale during recovery.
  The ready transition adds a 0.32-second eased scale overshoot/recoil/settle relative to the authored ready scale, tuned by
  `readyPopDuration` and `readyPopScale`. The burst uses `PunchReadyStars` (the existing Cartoon FX
  star texture with the project's URP particle shader), with randomized rotation and a soft fade.
  Accepting another punch cancels the accent immediately; reset, hide and disable clear it without
  playing a completion cue. Zero-duration cooldowns do not trigger it (PLAYER-008/009).
  `PunchRequest` carries enemy body contact alongside the existing cooldown outcome through
  `PlayerEcsBridge`. Enemy body contact holds the red tint and smoke emission at full strength
  until the punch becomes ready. The tint mask comes from the right-hand skin weights on
  `PlayerModel`, and the world-space smoke starts at the animated knuckle (PLAYER-008/009).
  All feedback remains local to the hand; gameplay timing and ECS data are unchanged.
  Verification (2026-10-27): all 12 `PlayerPunchCooldownTests` pass, covering PLAYER-008/009
  timing plus one-shot completion, scale restoration and immediate punch/reset cancellation.
  Three repeated Play mode punch/miss cycles in Campaign_01 each completed once; captures
  confirmed the gold star shape and the hand returning to its pre-pop ready scale.
  It restores the animated bone
scale before each Animator evaluation so the presentation cannot accumulate scale drift.
`PlayerPunchAnimation` also exposes `readyYaw` and `punchYaw` offsets in degrees (current prefab:
-8 and 5). Cooldown frames interpolate from punch yaw to ready yaw; the ready frame holds ready
yaw, and strike frames interpolate back to punch yaw until the rotation-end frame.
Punch yaw then holds through the rest of the strike clip.
`PlayerAppearanceBuilder` also samples 41 model-relative spine rotations across the punch
timeline with the locomotion layer held at its idle reference. After Animator evaluation,
`PlayerPunchAnimation` interpolates that reference before applying the authored yaw. This
removes inherited walking/strafe hip rotation from the upper body, keeping the torso/head
oriented as in idle at the same punch/cooldown pose while hips and legs retain locomotion.
The correction blends away with the existing hit-reaction weight and uses the same
restore-before-evaluation path as the yaw offset; it does not accumulate between frames.
After Animator evaluation, `LateUpdate` offsets the humanoid spine around the model's up
axis, carrying the torso, head, and arms without rotating the root or legs. The previous
offset is restored before the next animation evaluation and on disable to prevent drift.
This is presentation only: camera-forward facing and gameplay punch direction stay unchanged
(PLAYER-002, PLAYER-004, PLAYER-005).

The 2026-10-21 player appearance verification is recorded in `Docs/Verification/PlayerAppearance.md`.

| Concern | Current owner | Boundary/data |
|---|---|---|
| Input, player transform, and punch | GameObject | `PlayerController` owns movement and committed dash timing; `PlayerPunch` owns immediate attack input and acknowledged hit/miss cooldowns; `PlayerPunchCooldownFeedback` presents recovery on `hand_r`. Punching does not interrupt a dash. |
| Player health and invincibility | GameObject | `PlayerHealth`; `PlayerHitAnimation` plays Hit To Body on accepted damage; invulnerability remains health-owned |
| Camera | GameObject | `CameraFollow` |
| Scene bootstrap and UI | GameObject | `GameBootstrap`, UI MonoBehaviours |
| Fixed gauntlet sequence and additive scene lifecycle | GameObject | `GauntletSequence`, `GauntletLevel` |
| Player state visible to ECS | Bridge â†’ ECS singleton | `PlayerSnapshot` (including collision-resolved velocity), `PlayerHealthSnapshot` |
| Punch command visible to ECS | Bridge â†’ enableable ECS request | `PunchRequest` |
| Enemy contact reported to player | ECS â†’ bridge event | `EnemyContactHitReceived` |
| Enemy initial spawn, waves, and pooling | Authoring â†’ baked profile â†’ ECS | random `SpawnSettings`, authored spawn points, ordered wave buffers, shared initialization, and respawn systems |
| Enemy tactical intent, navigation, and movement | ECS | `NavigationIntent`, cached `NavigationPathState` / waypoint buffer, resolved `DesiredMovement`, Unity Physics velocity |
| Static solid geometry and navigation grid | Authoring / baking | `SolidObstacleAuthoring`, `NavigationArenaAuthoring`, immutable clearance/region blob; no dynamic crowd occupancy |
| Enemy archetypes and attacks/effects | ECS | `EnemyArchetype`, ranged state, and explosive settings/state |
| Ranged projectile trajectory and lifetime | ECS | `RangedProjectile`, velocity-led fixed fire-time start/target, ECS transform evaluation |
| Enemy combat state | ECS | health, damage, impulse, explicit launch lifecycle, death/respawn requests |
| Punch trajectory preview | ECS â†’ bridge â†’ GameObject | `PresentationBridgeSystem`, `PlayerEcsBridge`, `PunchTrajectoryPreview` |
| Punch cooldown feedback | GameObject | `PlayerPunchCooldownFeedback` scales `hand_r` and owns the generated cooldown-aura and ready-flash particles; tuning lives in `PlayerPunchSettings` |
| Enemy body feedback | ECS rendering | Baked `EnemyVisualOwner` connects root/child renderers to gameplay state; `EnemyReadabilitySystem` writes body color. Animation-driven profiles including Dasher retain a neutral multiplier and bypass procedural deformation. |
| Temporary normal health and elite health UI | ECS â†’ presentation registry â†’ Canvas | `EnemyHealthBarVisibility`, `EnemyHealthBarBridgeSystem`, `EnemyHealthBarCanvasRegistry`, `EnemyHealthBarCanvas`; no repeated normal launch/recovery text, and zero-health normal bars are suppressed. |

The presentation registry and pooled Canvas publish health snapshots only.
The canvas never queries enemy entities; Armored uses equipment visibility and publishes no UI.

MonoBehaviours do not retain or query enemy entities. `PlayerBridgeRegistry` exposes the one active `PlayerEcsBridge` to the few managed systems that cross the boundary.

## Update Flow

### Initialization

`GameInitializationGroup` runs in Unity's initialization phase:

1. `BootstrapSystem` establishes singleton/runtime state.
2. `EnemySpawnSystem` instantiates the initial enemy pool.
3. `GameRestartSystem` handles managed restart coordination.

### Gauntlet Level Flow

`GauntletSequence` belongs to the persistent Bootstrap scene and loads one configured gauntlet scene additively at a time. A gauntlet scene owns its presentation layout, one `GauntletLevel` marker with an authored player entry point, and an ECS SubScene for level-specific collision and encounter data.

For LOOP-005/006, a persistent overlay fades to black in 0.15 seconds before the outgoing scene unloads. `LevelEntryReadinessSystem` confirms the incoming scene's auto-loaded ECS sections and reports the baked `ArenaBounds` centre through `LevelEntryRegistry`. Under black, the player snaps to the entry position with the camera and player facing inward. At a centred entry, the authored heading supplies the direction. The player resets movement, health, and presentation to its idle and punch-ready pose before the ECS restart.

An explicit campaign retry through `RestartCurrentLevel` reuses the loaded scene and
its baked lighting when its path and level marker still match. The blackout, streamed
section readiness, player entry, ECS reset and physics warm-up still run. Level changes,
level selection and legacy gauntlets retain the additive load path.
Encounter state must reset through the restart sequence even without a scene unload.
For CP-LS-02 (LOOP-005/006/007), the sequence awaits `Resources.UnloadUnusedAssets`
on return to the menu, on chapter changes, and after three consecutive campaign scene
replacements without a cleanup. Cleanup runs under black after unloading to the menu
or after the destination scene loads and before readiness starts. The incoming scene keeps its shared
scenery referenced while unused meshes and lightmap textures can be released.
Initial load and in-place Retry leave the replacement count unchanged.

CP-LS-01 limits the Entities 6.6.0 SubScene loader's additional asset roots to
each active load operation. The loader releases those roots after the destination
world takes ownership or after deserialization finishes on cancellation. Live
Entities and graphics asset references continue to protect the current scene.
The [local package patch](../../Tools/UnityPatches/README.md) applies to the
built-in package from Unity 6000.6.11f1. Install it before building from a fresh checkout.
`EntitiesLoaderBuildCheck` blocks non-development Win64 builds if Unity resolves a different
source, version or loader hash. Keep the per-build manifest with the depot record (HW-01).

The campaign requires compute shaders and an active scriptable render pipeline for Entities
Graphics (HW-03, LOOP-006/007). Before starting a graphical campaign, `GauntletSequence` checks
`EntitiesGraphicsSystem.EntitiesGraphicsEnabled`. On failure the menu offers a localized
driver and GPU diagnostic with Exit Game. It skips the profile, menu preview and level loads.
Headless batch runs remain available for automation. No GPU model or VRAM threshold is assumed.
The Windows Editor control ran on Direct3D 12 with an RTX 4090. A minimum adapter and API
for the store still need a release-player test showing visible, animated crowds and bosses
with shipping shader variants. Check both Direct3D 11 and 12 on candidate minimum hardware.

After `GameRestartSystem` acknowledges the request, one regular Unity Physics update rebuilds the collision world with the gameplay groups and hybrid movement resolution gated. The post-physics group signals readiness and freezes scaled time again. The overlay fades in over 0.2 seconds before player input, the wave clock, and combat resume. Fade timing and the delayed loading label use unscaled time. When readiness times out, the incomplete scene unloads under black and the flow returns to the available campaign or legacy menu.

Before unloading an outgoing or failed arena, the sequence clears bridge movement and punch
requests and invalidates the previous physics build. The hybrid obstacle reader skips menu preview,
including the fallback menu without a loaded arena (LC-01, LOOP-006).

Level entry waits up to 20 real seconds for the SubScenes, then gives the encounter reset and
physics warm-up up to five seconds each after the preceding acknowledgement. The three
readiness stages share a 30-second ceiling. Slow entries and timeout logs include the stage
durations and most recent acknowledgement. A failed campaign entry returns to the
menu for a new load (LC-06, LOOP-005/006).

Additive scene load, scene unload and unused-asset cleanup each have a 20-second real-time
deadline, including the unload after a failed entry. On timeout, the cover replaces its
loading label with the failure and an Exit Game action. The transition keeps ownership of
the outstanding Unity operation. After it finishes, the sequence unloads any late arena
before restoring the menu and accepting another entry request (LC-08, LOOP-005/006).

For LOOP-010, Bootstrap's `CampaignMusicPlayer` owns two scheduled 2D music sources
and a victory sting source routed to the campaign music mixer. The settings asset
assigns the menu and chapter intro/loop pairs in catalog order and sets the base
volume. Edit `Data/Settings/CampaignMusicSettings.asset` to replace the menu,
chapter or victory clips. The Inspector labels chapters from the campaign catalog.
Assign a repeating Loop and clear Intro for standalone tracks. Trim (dB) controls
both clips. In Play Mode changing the active pair fades to the new clips, while
adjusting trim preserves playback position. Victory volume is relative to music volume.
The player schedules the loop immediately after the intro's last sample frame using the
DSP clock. Imported PCM preserves the baked handoff. A loop can also play on its
own, and empty chapter slots are silent. The Tomality production clips in
`Music/Tomality Campaign` use stereo 48 kHz streaming PCM with a preloaded
victory one-shot. The custom menu, Chapter 7 and finale pairs have their
loop boundaries baked into the WAVs. The asset stores the full gain adjustments.

For LOOP-004/005/006, the music player reads the campaign screen, destination level
and reveal phase from `GauntletSequence`, the explicit pause flag from
`FeedbackTimeController`, and the level browser state from `CampaignMenu`. Pause,
results, failure and same-chapter loads duck the
music in real time while retaining the current playhead. Chapter or menu changes
fade out during the blackout and start the new cue during the reveal. The accepted
campaign clear plays the victory sting once, including replays and chapter or
campaign completion. It starts before any result-screen delay and replaces the
generic clear sound in `GameplaySfx`. Music ducks further while the sting plays.

`GauntletCompletionSystem` runs in `GamePresentationGroup` and reports through the narrow `GauntletCompletionRegistry`. Ordinary gauntlets require every loaded wave sequence to complete; an empty loading interval cannot advance. When a boss is loaded, its defeat state is authoritative and supporting-wave completion cannot win early. The Bootstrap flow consumes one completion signal and loads the next scene (LOOP-002/006). Gauntlet 10 advances to The Gatekeeper; its defeat advances to Gauntlet_12 (Crack the Shell). Chicken defeat advances to Gauntlet_21 (Rolling Blob), and its defeat advances to Gauntlet_22 (Dino Pillars). Only the final authored gauntlet sets `GauntletSequence.RunComplete`. The existing pause menu presents Run Complete, Play Again, and twenty-two selectable levels (BOSS-007, CHICKEN-006, ROLL-006, PILLAR-006).

`GauntletLevel` owns the scene's player entry transform. `GauntletSequence` publishes a level-entry counter for campaign UI state and other consumers. The legacy `PauseMenu` presents a two-column level selection grid. The authored display names are separate from scene-loading names. The existing restart button now delegates through `GameBootstrap` to `RestartCurrentLevel` when a gauntlet is active, resetting final-completion state and reusing the additive reload path. Legacy scenes still use soft restart.

### Initial Spawn Workflows

The arena supports two independent initial-layout inputs, and a SubScene may contain either or both:

- `SpawnerAuthoring` bakes the established `SpawnSettings` random-radius batch. Its center, radius, count, deterministic random sequence, and reusable `EnemySpawnSettings` asset retain their existing meaning.
- `AuthoredEnemyGroupAuthoring` is an organizational parent. Each child `AuthoredEnemySpawnPointAuthoring` references one existing `EnemySpawnSettings` asset and bakes one `AuthoredEnemySpawnPoint` with the child's exact world-space position, including Y. Each point bakes independently, so a null settings asset or prefab suppresses only that point.

Both inputs bake the same `EnemySpawnProfile`. `EnemySpawnSystem` resolves either a random position or an authored position and delegates prefab instantiation, common movement/health/contact tuning, separation selection, respawn policy, archetype identity, material override, and Baseline/Ranged/Explosive/Dasher component setup to `EnemySpawnInitialization`. `EnemyAuthoring` is only the prefab marker that bakes the common component layout; `EnemySpawnSettings` is the single tuning source for each spawned variant. Shared approach and retreat speeds serve both ranged positioning and Dasher positioning instead of maintaining duplicate Dasher values. Runtime behavior is always selected through `EnemyArchetypeKind`, never names. The initial spawn system has no `SpawnSettings` requirement, so authored-only scenes work. It consumes processed source components through an ECB, allowing newly loaded scenes to initialize once without respawning previous inputs.

Wave spawning is a third, independently selectable workflow and does not gate either initial-spawn workflow. Each `EnemyWaveSettings` ScriptableObject contains one wave's total count, weighted references to existing `EnemySpawnSettings` profiles with optional guaranteed minimum counts, positive-area world-space XZ rectangles, pre-wave delay, per-wave activation mode and timed-activation duration, and `AllAtOnce` or `Batched` cadence. Guaranteed normal allocations are interleaved in authored profile order and distributed proportionally over the complete wave; weighted selection fills the intervening slots. Minimums whose sum exceeds the wave's normal total make the wave invalid. `EnemyWaveSequenceAuthoring` holds the ordered wave references plus the deterministic seed, minimum player distance, and bounded placement retry count. Its baker declares dependencies on the sequence, wave assets, profiles, and prefabs, then flattens immutable definitions into ECS buffers; runtime components contain no Unity object references.

`ArenaAuthoring` bakes two independent world-space volumes. `ArenaBounds` is the enemy spacing/distribution area consumed by AI, movement containment, pooling, and edge respawn. `EnemyDefeatBounds` is consumed only by `OutOfBoundsSystem`; leaving it requests pooling for respawning enemies or terminal defeat for fixed wave enemies. Each volume has its own authored center offset and size, while an unset defeat size falls back to the spacing size for existing scenes.

`EnemyWaveSpawnSystem` owns timing, deterministic weighted profile allocation, and candidate sampling. Each wave selects whether its next wave activates after all current-wave enemies are defeated, all current-and-previous wave enemies from the sequence's current run are defeated, or its authored duration has elapsed once spawning finishes; current-wave defeat gating remains the default. The sequence maintains a running undefeated-owned-enemy count so cumulative gating does not require a crowd-wide query. Rectangles are selected proportionally to area and sampled uniformly, so equal valid world area has approximately equal probability. A conservative spherical clearance is derived from each prefab's authored collider bounds. Every candidate must remain inside its rectangle, clear the GameObject player's published position/radius and configured extra separation, and produce no Unity Physics point-distance hit against enemies or blocking geometry. Candidates spawned in the same update are also checked against one another. Attempts are bounded; blocked enemies stay pending, retry on later updates without restarting the pre-wave delay, and emit only throttled diagnostics.

Every wave instance still goes through `EnemySpawnInitialization`, preserving prefab/archetype identity, health, state, presentation overrides, projectile data, separation randomization, and archetype-specific setup. It additionally receives `EnemyWaveOwnership` with sequence entity, run generation, and wave index. `EnemyWaveDefeatCountSystem` observes terminal `EnemyLaunchState.Defeated` or an enabled pooling request after bounds handling and before pooling, marks each current-run ownership record once, decrements the sequence's cumulative undefeated count, and increments the current-wave defeat count when applicable. Legacy and authored enemies therefore cannot advance a wave. Wave instances explicitly bake their per-instance `EnemyRespawnSettings.Enabled` override to false, so they pool after defeat but never perform continuous arena-edge respawning; source assets and non-wave instances keep their existing policy.

Only one wave is spawned at a time per sequence. Progress first waits for the configured successful-spawn count, then applies the current wave asset's activation mode: exact current-wave defeat count, cumulative undefeated count, or its duration. The next asset's pre-wave delay begins after that condition. Timed waves may overlap previously spawned survivors. Zero-count waves progress safely. An invalid nonempty wave enters an inspectable stopped state without affecting other spawners. Empty sequences and completed final waves enable `EnemyWaveEncounterComplete` and never loop.

Each random enemy owns `RandomEnemySpawnRegion`; each authored enemy instead owns `AuthoredEnemyInitialPosition`. A full `GameRestartSystem` reset randomizes legacy enemies inside their own regions and restores authored enemies to their exact initial positions without archetype matching. It also clears velocity, health/damage/launch state, collision histories, ranged attack and positioning state, Dasher action state and hit history, explosive state, movement intent, and enableable transient data. Normal defeat pooling is unchanged: `EnemyRespawnSettings` still controls whether an enemy returns, and enabled enemies respawn at an arena edge rather than at an authored point. Disabled enemies stay pooled until full restart.

### Pre-Physics Simulation

`EnemyGroundConstraint` owns each enemy's cached floor height, landed lock, and player-punch snap request (COMBAT-018). `ArenaAuthoring.GroundSurfaceHeight` bakes the flat, world-space floor surface into `ArenaGroundPlane`, defaulting to the existing arenas' -1 surface height. An explicit override supports other flat floor heights. `EnemyGroundConstraintSystem` runs last before physics and accounts for the baked collider's bottom offset relative to that plane. Legacy worlds without the authored singleton retain the static-floor ray lookup, excluding dynamic bodies. Initial falling remains physical until the collider bottom reaches the floor; a valid player punch requests immediate grounding before simulation. `EnemyGroundReconciliationSystem` runs first after physics and projects grounded Y position and velocity back onto that plane, preserving solver-produced XZ momentum. Once a pooling request is enabled, `EnemyRespawnSystem` applies the same projection at the cached height while the defeated body is still visible, including during Exploder detonation. Restart and edge respawn clear the cached state. Wave placement and ordinary replenishment additionally use `EnemyGroundSpawnClearance` to reject static geometry at floor level, independently of spawn height, so elevated borders cannot become landing platforms. The floor remains cached after initialization; traversable slopes and changing floor heights are not implemented.

Campaign_65 verification on 2026-10-11 captured two Active enemies with cached height 2 at (-16.88,16.38849) and
(16.12379,16.88). The actual floor surface is -1, giving ordinary bodies transform height 0 and Elites -0.5 after
collider offsets. Ground/landing/navigation/hazard regressions passed 41 cases in the Editor. A ten-second physics
observation of the 21-enemy wave, including two forced replenishments, recorded no grounded bodies on raised planes;
both captured border columns failed floor-level placement clearance. Initial airborne falling remained unlocked.
Player health was temporarily protected and restored. Evidence is in `Temp/border-height-diagnosis.txt`,
`Temp/border-height-regressions.txt` and `Temp/border-height-replay.txt`.

`GamePrePhysicsGroup` runs as a direct child of `FixedStepSimulationSystemGroup` before `PhysicsSystemGroup`:

1. `PlayerBridgeSystem` copies the latest GameObject player snapshot, health, and punch request into ECS. `GameSettingsBaker` copies the player-owned attack damage toggle from `GameRuntimeSettings` into `PlayerSnapshot` (COMBAT-019). Combat systems check ownership before testing player contact, leaving cover, enemy damage, and attack lifetime under their existing systems.
2. `EnemyCrowdTacticsSystem` assigns Baseline pursuit, interception and concentrated reserve orders before `EnemyChaseSystem` converts them into explicit navigation destinations and separate local separation. See Baseline pursuit and interception above for COMBAT-016 allocation, commitment and defaults. Explosives alone retain the configurable closest-enemy cap and individual low-discrepancy coverage slots. Slot restoration uses normal movement speed while an enemy is materially displaced and reduces, but does not disable, separation influence until it nears the assigned area; this prevents crowd repulsion from overpowering interior coverage. An active explosive inside its authored contact-attempt range bypasses the pressure cap, continuously targets the player, and retains its spawn-selected separation distance/weight including archetype overrides throughout pursuit and contact attempts (ENEMY-010, COMBAT-013). The existing active-enemy snapshot pass also selects the closest eligible unexploded explosive by horizontal player distance, breaking ties by entity index. Only that enemy may suppress separation when the blended direct-pursuit vector has no positive projection toward the player. Protected-point attacker selection restricts eligibility. This adds no extra crowd scan or persistent state. If that direct player target lies beyond the navigation spacing grid but the complete route is clear of authored static obstacles, `EnemyNavigationSystem` preserves the direct physics pursuit instead of resolving the goal back to the grid edge; this keeps COMBAT-017's distribution volume separate from physically reachable arena space. Other assigned enemies approach deterministic surround-ring slots, using normal speed outside their authored charge distance and the charge multiplier inside it. When a slot is compressed by the inset arena bounds, the system samples deterministic golden-angle alternatives and selects the candidate that preserves the most intended radius. Assigned enemies use per-enemy randomized intervals to make brief, speed-scaled contact attempts toward the player. Each enemy uses its spawn-selected default separation distance and weight unless its profile's override array contains an entry for the nearby enemy's explicit archetype, and ordinary contact attempts retain separation with an independently authored weight. Ranged, Dasher, and elite systems retain their later archetype-specific overrides.
3. `RangedEnemyPositioningSystem`, `DasherDecisionSystem`, `ElitePunchSystem`, and `EliteCrowdSupportSystem` make their existing tactical overrides. Each intent writer publishes an explicit `NavigationIntent` destination, arrival behavior, mode, and separate local-separation vector alongside legacy `DesiredMovement`. Destinations are never reconstructed from a blended direction.
4. `WizardCastSystem` advances cast state after the player bridge and wave spawning. `WizardPositioningSystem` writes its dedicated distance-band intent, and `WizardHazardAvoidanceSystem` adds local zone avoidance after the other tactical writers. `EnemyNavigationSystem` runs after these intent writers and before both movement systems. It resolves clearance-valid direct travel or a budgeted cached route, then applies terrain-safe local steering to `DesiredMovement`. `EnemyMovementSystem` remains the normal Unity Physics velocity owner and rejects non-`Active` enemies. `DasherMovementSystem` retains committed straight-dash velocity ownership. See [Static obstacles and navigation](Navigation.md) for scheduler, settings, lifecycle, and inspection details.
5. `PunchAimAssistSystem` maintains an ECS-owned target lock for each punchable enemy in the live punch volume. Initial acquisition prefers the facing ray, then scores in-cone candidates by alignment and distance. Retention uses the wider release cone; ordinary challengers must beat the current score by a margin and persist. Recent deliberate look input toward a centred challenger permits the shorter delay (see Sticky target retention below). `PunchDetectionSystem` uses that locked direction for each hit, clears existing linear and angular velocity before a normal player launch in any eligible state, starts a fresh `Launched` sequence with the current punch data, and enables impulse and damage requests (PLAYER-003, PLAYER-004, COMBAT-014).

   For PLAYER-012, `PlayerPunchAnimation` samples the right hand at the authored contact pose and passes its offset through `PlayerEcsBridge` with the request. `PunchDetectionSystem` records the smallest horizontal gap to a confirmed enemy or Chicken orb hit. After detection, `PlayerPunchApproachSystem` sweeps the player radius against the same obstacle layers used for normal movement and returns the permitted displacement through the bridge to `PlayerController`. The system updates the ECS player position in the same fixed step. During an active dash, the next dash step starts from the corrected position using the committed direction and remaining travel time (PLAYER-005).
6. `DamageApplicationSystem` applies enabled damage requests, clamps health, and resolves immediate defeat or records launch-deferred defeat.
7. `RangedEnemyAttackSystem` evaluates ranged state after punch and damage resolution, cancels invalid wind-ups, predicts a fire-time intercept from the collision-resolved player velocity and configured lead multiplier, and instantiates a projectile when a valid wind-up completes. The projectile locks that target and does not home (ENEMY-002, ENEMY-003).
8. `ApplyImpulseSystem` adds gameplay impulse to `PhysicsVelocity`.
9. Unity Physics builds and exports the world. The grounded planar solver or Unity Physics advances it once.

Ordering between systems that share only a group should be made explicit when correctness depends on it. The attribute graph, not filename order, is authoritative.

### Arcade launch response

The **Arcade Flight** switch on GameRuntimeSettings selects the ordinary launch
response for both simulation branches. GameSettingsBaker copies the tuning into
EnemyLaunchSettings.Arcade. Older fixtures without tuning keep the previous model.
This section supersedes earlier full-route and instant ricochet descriptions for
ordinary flight (PLAYER-003/004, COMBAT-002/003/012/018, INFO-005).

- PresentationBridgeSystem can stop the clipped forecast at an ordinary contact
  vertex. An extended forecast, when needed, shares the cut, bank and deceleration
  calculations. The first leg still consumes the snapshot attached to the click.
- AuthoritativeLaunchMotorSystem restores dynamic mass and incoming velocity for
  the first ordinary impact step. An empty predicted contact continues straight.
  A moving receiver entering the step late can also release the motor through
  the live contact stream. AuthoritativeLaunchFinishSystem preserves specialized
  surface handling and releases the first leg. An empty budget endpoint still stops.
- EnemyLaunchCollisionSystem uses the ordered incoming velocities and actual
  contact normals to set outgoing horizontal velocities on eligible isolated
  transfers. The native and planar paths feed the same response. Contact impulses
  remain the solver's values for eligibility and damage. An additional contact
  keeps the coupled result. Static arena banks use the reflected incoming vector.
  Special cover, gates, resistant bodies, Dashers, linked bodies and snake mechanics
  retain their dedicated response paths.
- GameSettingsBaker copies Launch Direction Inheritance Depth to EnemyLaunchSettings.
  EnemyLaunchTransition resets PunchTransferDepth on each fresh launch. For
  COMBAT-012 body transfers EnemyLaunchCollisionSystem advances it per branch,
  independently of capped feedback depth. Within the configured limit, the
  receiver keeps its solved speed and uses the parent's incoming heading or
  the preceding transfer's heading for a same-step chain. LaunchImpactPrediction
  applies the same first-transfer rule (PLAYER-003). Target selection remains
  active for later steering, with no immediate angle correction on these hits.
- LaunchAimPrediction ranks feasible disc intersections before angular near misses.
  Propagation, ricochet selection and the collision preview share the ranking.
  COMBAT-012 keeps the configured close correction (6 m in the campaign).
  After an ordinary fast bank or transfer, ArcadeLaunchResponse.GuidanceRange
  adds the travel available during the homing window, limited to time above
  useful speed and capped by Launch Guidance Range (14 m total). Only a body
  with a collision radius can qualify at extra range. A lead point beyond
  the turn's lateral reach is rejected there. Distant targets receive only
  the existing per-step homing turn. A bank always starts on the mirror vector.
  Zero close radius still disables acquisition and zero extra range restores
  the close search. The solver still requires actual contacts to propagate.
- PLAYER-002/012 links punch spacing to the animated fist. ResetLocomotion
  keeps the base layer at its entry phase through physics warm-up and the
  level reveal. PlayerMovementAnimation releases it on the first playable
  update. This prevents a different number of loading frames from altering
  the first contact offset. Punch input, contact sampling and spacing still
  use the live pose. Ordinary pauses do not restart the stride.
- Ordinary flying bodies bypass the planar support and contact friction or the
  equivalent native contact friction. EnemyRecoverySystem applies the horizontal
  speed loss before its existing dwell and recovery checks. A driven first leg
  already includes this loss in the sampled path. Walking floor traction remains.

### Crowd contact order during physics

For VISION-004 and COMBAT-002/003/012/017/018, the baked **Use Planar Crowd Physics**
switch on `GameRuntimeSettings` enables `PlanarCrowdSystem` between physics initialization
and crowd ordering. The settings entity owns the default `PhysicsStep`, a
`PlanarCrowdStep` flag and a per-step `PlanarImpact` buffer when enabled. Leave the
switch off for scenes with their own physics step authoring. Rebake after changing it.

The planar path handles grounded and falling unit-mass enemies with upright
centered capsules or spheres. It reads each scaled radius, yaw inertia, motion and collision filter.
V4 compression and contact ordering operate on temporary discs. Faster bodies sweep
relative disc paths and the actual static colliders, including compound perimeters
and mesh obstacles. The mesh query runs in collider space from the root. Floor and
ceiling normals do not cause planar banks. The separate perimeter and defeat systems
retain their authored responsibilities. Stationary kinematic ranged triggers stay in
their original slots and `RangedProjectileSystem` owns their motion.

All writes wait until the entire candidate passes validation. A successful step records
incoming velocities and original body indices, writes only motion arrays, and selects
`NoPhysics` for Unity's simulation picker. `PlanarStepRestoreSystem` restores the
configured step before export. The simulation singleton still identifies the completed
step, so native collision jobs do not replay earlier events. `EnemyLaunchCollisionSystem`
uses the same contact graph, thresholds, ownership, aim correction and damage history
for either event source. Planar strength is the solved normal impulse with no position
correction. Unity strength remains the collision event estimate.

PLAYER-003 and COMBAT-003/012. A valid committed path participates as a driven disc.
The motor's live sweep owns static obstruction, scheduled vertices and release.
A motor takes no recoil or positional correction. For a separated motor and
launchable victim, the planar solver first checks their relative disc sweep. A
hit within this tick with no earlier obstacle or competing contact on the victim's
path joins the initial constraint pass. Like Unity Physics, the solve uses the
starting normal, the gap and the world gravity magnitude for restitution, then
the common mass-based incoming-speed repair. The event retains the swept hit
point. This gives the victim its full tick of integration and subsequent sweeps.
Overlaps, protected bodies and paths with an earlier collision retain ordinary
contact-time processing. Neither a saved target alone nor a near miss applies
an impulse. A pair of driven bodies can report a touch without an impulse. A
batch loaded by a driven or unequal-mass contact uses physical constraints only,
since the V4 compression energy bound assumes a closed, equal-mass group.

VISION-004 and COMBAT-002/003/018. Ground projection cancels vertical
motion after landing. A real, flat supporting face still supplies friction.
The initial surface query combines the actual materials and the gravity
load for the body, allowing for separation from the floor. Adjacent leaves
contribute at most one support load. The initial solution spends this
friction budget once across linear sliding and yaw before travel, including
when an ensuing chain triggers more CCD batches. A support alone produces
no impact, bank or damage. Falling bodies, committed kinematic paths and
bodies without a downward load receive no such correction.

COMBAT-002/012. At a solid arena hit the solver combines the moving collider's
material with the material of the actual hit face for restitution and sliding
friction. This keeps the speed available to a subsequent transfer sensitive to
the surface, including distinct leaves in a compound collider. The committed
motor still owns its saved bends. The solver does not reflect that body again.

COMBAT-010/011. A defeated enemy whose collider has been suspended keeps its original
motion index outside the contact grid. Only on accepted steps, Unity's Integrator
advances that slot once, with gravity and damping. Existing slide clipping, pooling and
collider restoration remain unchanged. A zero-health body still flying stays solid.

LINK-002, COVER-003, SNAKE-001/004 and NINJA-003. The per-slot rules suppress flying
partners, attached or returning snake pairs as appropriate, and Ninja pass-through
pairs in sweeps, overlaps, compression and projection. A launched body ignores the
enclosure collider, leaving the actual rotating shield and reflection logic intact.
Protected snake heads use motor motion and scaled orbs use their world inverse mass.
Eligible centered upright boss shapes keep their world mass, material and motion.
Dino resists launched bodies only. The Wizard, Ninja, boss-part, Chicken, Rolling,
Dino and head-deflection listeners consume the selected contact source in their
original system order via `LaunchContact`. This preserves WIZARD-005 zone history,
boss mailbox replacement, attribution, protection and damage order.

ENEMY-005/006/007. During an active dash the baked enemy category must already be
excluded by DasherColliderModeSystem. V5 applies this live filter to the entire
contact pipeline and excludes active Dashers from committed transfer repair.
DasherObstacleRedirectSystem now consumes the selected lateral contacts through
LaunchContact after the player and enemy sweeps. It retains the solved direction
or stopped-body reflection and restores dash speed. Intentional dashes still
pass through enemies. Player-owned dash hits still use DasherEnemyImpactSystem,
its per-action history and the existing launch and damage rules. The last
preparation tick stays solid.

COMBAT-018. When an unlocked enemy has a resolved floor and has yet to
land, ArenaFall adds temporary per-slot height data for the
step. Gravity with the body's gravity factor sets the vertical travel speed.
The solver tests the scaled capsule axes at both ends of that interval. Axes
that keep overlapping allow a lateral hit. Vertically separated shapes cannot
load a chain. A possible rounded-end impact or a solid within the airborne
travel envelope defers the step to Unity. A solid floor can return an
upward speculative response before the lock. The following unobstructed
arc returns to V5. A cached plane without a physical collider still locks
through normal projection.
The accepted motion export advances height once and applies linear damping
after travel. EnemyGroundReconciliationSystem still locks the landing height,
and the existing pre-physics projection still owns a player punch snap.

Unsupported steps use the entire native path. Examples include unresolved ground,
unsupported or ambiguous 3D motion, a stale dash collision mask, joints, invalid
motor identity, Elite tiers, unsupported shapes
or motion, planted resistance contacts, non-finite solutions and exhausted sweep
budgets.

PILLAR-002/005. A consumed or waiting zero-scale pillar with a
fully disabled filter leaves the temporary surface list. Each retained surface
still maps to its Unity body index. An upright pillar returns on the next
world build and stale or solid zero-scale bodies still reject the step.

COMBAT-003/012. On an accepted V5 step the final impact buffer is available
before post-physics combat begins. When empty it requires no solver-event job,
contact graph or aim-correction snapshot. An enabled committed path still runs
its sweep handler independently, even without solver events. The native branch
always reads the current Unity stream. The Dasher sweep requires a Dasher, and
its source query still selects only eligible launched bodies.

The planar event buffer clears before each selection. `PlanarCrowdStep.Fallback`
records the first rejection for the current tick. It is None after acceptance.

On the Unity path, `CrowdSolverOrderSystem` records the incoming velocities in a
per-world `CrowdSolverSlot` buffer. Before a smaller world is built, `CrowdSolverRetireSystem`
clears the disappearing tail so the retained allocation cannot remap live entities to
stale slots after pooling. After physics initialization the ordering system sorts the dynamic
enemy slots spatially before Unity generates pairs, rebuilds the dynamic broadphase
in the configured threading mode and refreshes the body index map. Worlds with joints
or an incremental dynamic tree keep native indexing. The solver still calculates
impulses, separation and restitution. `CrowdExportOrderSystem` temporarily puts only
motion arrays back in ECS order for Unity's export. `CrowdRestoreOrderSystem` restores
solver indices before any collision event reader looks up a body.

For VISION-004, `LaunchSweepPairSystem` filters speculative pairs between enemy
capsules and spheres when at least one is flying. The relative path must miss even
the enclosing planar discs plus 5 mm to remove a pair. Initial overlaps, solid
geometry, unsupported shapes and true grazes retain their physical contacts.
A resting source needs closing motion above 0.01 m/s or evidence of transferred
momentum before a solver correction can start propagation or spend armor. Same-step
descendants can still relay the incoming impulse through stationary neighbors.

### Post-Physics Simulation

`GamePostPhysicsGroup` runs as a direct child of `FixedStepSimulationSystemGroup` after `PhysicsSystemGroup`:

- For COMBAT-017, a baked `ArenaPerimeter` represents the enclosing walls independently of spacing and defeat bounds. Campaign and legacy polygon courts reuse the authored floor outline, round boss courts use the inner rim, and the navigation validation court opts into its wall-aligned rectangle. A pre-physics job records the position of each non-pooled enemy. After physics export and moving-track displacement, a parallel job checks the fixed-step path in XZ and corrects escapes before combat, lifetime and presentation consume the pose. Only the outward velocity is removed. Ordinary wall contacts remain solver-owned. For COMBAT-010, sliding defeated enemies sweep their suspended collider against static solids, including gate side walls and intact barricades, without generating crowd contacts. After skin animation and impact scaling, presentation bounds every enemy renderer from its baked bone influence boxes. It unites the visible parts by enemy and applies a shared inward offset when the animated silhouette would cross a wall. Trail and shadow sampling retain their order ahead of the feedback bridge and impact deformation.
- `EnemyLaunchCollisionSystem` interprets solver-resolved enemy impacts, resolves launch propagation first, applies configured smallest-angle direction correction to newly propagated horizontal velocity while preserving its solver-produced speed and vertical velocity, retains the selected candidate as that launch's homing target, and independently queues eligible impulse-scaled collision damage.
- `WizardImpactZoneSystem` observes qualifying physics contacts before collision damage and also sweeps against the Mono player's snapshot. It also checks launched Dasher sweeps because their enemy solver contacts are disabled. A launched Wizard's first qualifying contact or an active/recovering Wizard hit by a launched enemy creates an immediate fixed zone; incoming source/continuous-flight history deduplicates repeated contacts. `WizardZoneSystem` resolves zone membership and player ticks for both kinds; only impact zones query and affect enemies. It runs after launched-player impacts and explosions, before recovery. `WizardPlayerHitSystem` delivers its ECS hit buffer through the player bridge before recovery; per-zone player protection remains ECS-owned.
  An impact zone stores its trigger's launch attribution for presentation and any new launch caused by strong knockback (WIZARD-004/006).
- `EnemyLaunchHomingSystem` runs before physics after gameplay impulses. A launched body with a player aim-assist or propagation target turns its horizontal velocity toward the still-living active/recovering target by the configured maximum degrees per second while preserving horizontal speed and vertical velocity (COMBAT-012, PLAYER-004).
- `EnemyLaunchCollisionSystem` requests an explosive detonation when its contact walk reaches an enemy collision with a `Launched` participant. `ExplosionResolutionSystem` then resolves explosion overlap chains to a same-frame fixed point before recovery.
  Detonation requests snapshot the triggering launch's owner, punch sequence or fallback chain, and feedback depth. Blast launches and secondary detonations inherit that attribution. A qualifying player trigger takes precedence when a detonation is already pending from another owner (COMBAT-003/012, ENEMY-013).
- `RangedProjectileSystem` evaluates each fixed trajectory, performs a swept player-radius hit check, forwards one accepted hit through `PlayerEcsBridge`, and destroys the projectile on hit, after falling below its authored world-space minimum altitude, or on expiry. It does not apply arena-bound cleanup because the unconstrained GameObject player can currently provide a valid target outside `ArenaBounds`.
- `EnemyRecoverySystem` advances living `Launched` enemies through low-momentum dwell and `Recovering` back to `Active`; a zero-health launched enemy enters `Defeated` directly when launch ends.
- `PlayerContactDamageSystem` uses full three-dimensional enemy/player proximity. One closest eligible contact supplies the damage, protection and push speed (ENEMY-012, COMBAT-013). At equal distances the push vector's X, Z, Y components break ties in descending order. For coincident centers, higher damage, then push strength, then protection duration selects one whole profile. All eligible directions within 0.1 mm of the minimum distance contribute to a normalized push. The fixed minimum prevents a sequence of near ties from expanding the band. Coincident contact uses the player's backward heading, or world -Z without a heading.
- `OutOfBoundsSystem` compares enemy positions with the separate baked three-dimensional `EnemyDefeatBounds`. Escaped enemies whose profile allows respawning enter the existing pool immediately; fixed wave enemies instead enter terminal `Defeated` state with zero health so their ownership is counted and they cannot block cumulative encounter completion from outside the authored arena.
- `DefeatedEnemyLifecycleSystem` converts the one-shot defeat marker into the existing respawn request.
- `EnemyRespawnSystem` brakes, pools, resets, and respawns defeated or otherwise invalid enemies.

### Sticky target retention (2026-11-06, PLAYER-003/004)

`CameraFollow` applies orbit yaw and lateral travel immediately so strafing and
side dashes preserve the commanded heading (PLAYER-004). Forward and vertical
travel ease separately from punch catch-up. Rate-based look uses unscaled time
during hit-stop and slowdown, capped at 50 ms per frame. Pause, menus, overlay,
results and transitions still block look input. The camera publishes only the signed orbit degrees commanded by mouse/gamepad
look input through `PlayerEcsBridge.PublishAimRotation`. The double accumulator
excludes camera follow interpolation and combat shake. No enemy identity enters Mono.
`PlayerPunch` forwards the score margin and fast-switch tuning from the shared
settings through the existing preview bridge. Both input devices use the same
angular thresholds; input-device balance remains OQ-017.

`PunchAimAssistTarget` owns the last observed input accumulator, recent signed turn
and last-turn timestamp plus starting facing per source. `PunchAimAssistSystem` reads the signal before
selection, expires idle turns, restarts on reversal and consumes the turn on a lock
change. A candidate must improve on the current normalized angle/distance score by
the configured margin. The fast delay additionally requires a narrow centre angle
and enough alignment gain attributable to look rotation from the turn's starting
facing with current geometry held fixed. This deliberate override bypasses the normal
score margin for closely spaced targets, but still requires a better score.
The bridge's aim-input reset sequence invalidates recent turns when previews clear,
including a pause with no intervening fixed step.
Passive source/target movement can only use the ordinary persistence delay and margin.
Gatekeeper priority retains its existing ordinary-delay exception. Invalid or
out-of-limits locks replace immediately; leaving the punch volume/protection clears
all source state. Assistance disabled also stops intent accumulation. Existing
preview revision and click commitment are unchanged for enemies and Chicken shots.

Saved tuning: 22m range, 24/50 degree acquire/release cones, 0.2 score margin,
0.25s ordinary delay, 6 degree fast-switch centre cone, 3 degree input-turn minimum,
0.2s input memory and 0.04s fast delay. The shared asset enables assistance and retains
the manual facing-only toggle. Margin zero removes score hysteresis; centre cone zero
disables fast switching. No extra crowd scan or physics query is added; extra scoring
uses only the current target and already-selected challenger. Source reset/pooling
uses the existing default aim-state reset. See `Docs/Verification/StickyAimRetention.md`.

### Stable launch aiming (2026-10-31)

Authoritative dotted-path amendment (2026-11-02): `EnemyBaker` now adds disabled
`AuthoritativeLaunchPath`, default `PhysicsMassOverride`, and empty displayed/active
path-point buffers. `DirectLaunchTrajectoryPrediction` optionally emits body-height
`LaunchPathPoint` data alongside the same points used for drawing: forecast time,
position, exit velocity and contact surface/normal. There are at most 2,001 points
(four contacts and an endpoint per forecast step, plus the initial point), bounded
by the existing 400-step hard cap. Presentation copies the displayed buffer and a
scalar authoritative-path flag/revision into the existing aim snapshot. No entities
are passed into Mono. Target removal no longer invalidates a saved full-path click;
the point/arrow fallback still validates target identity/generation.

`AuthoritativeLaunchPlan.Begin` copies the frozen buffer after the ordinary punch
transition and releases any previous override. The older commitment stays enabled
as a cancelled latch, suppressing live homing/rebound reacquisition while the path
owns motion. Arrow-only/no-path snapshots retain their previous behavior.
`AuthoritativeLaunchMotorSystem` runs after homing, linked-pair constraints and
rotating-cover pose updates, before ground constraint and authored impact sweeps.
It drives `PhysicsVelocity` to the next saved vertex, temporarily setting
`PhysicsMassOverride.IsKinematic` without changing the original `PhysicsMass` data.
The selected solver advances the motion and pushes dynamic crowd bodies before Unity exports transforms.
Gravity/damping already represented by the saved geometry/profile do not act again
on the motor body. Crowd collision interpretation/damage/ownership remain ECS-owned.

Propagated-contact momentum correction (2026-11-02, COMBAT-003/004/012): the
velocity needed to land on a partial contact vertex can be much smaller than the
source's incoming flight velocity. The motor now retains full incoming velocity and
the preceding crowd contact's velocity/identity through its remainder step.
AuthoritativeLaunchContactSystem runs inside PhysicsSimulationGroup, after
PhysicsCreateJacobiansGroup and before PhysicsSolveAndIntegrateGroup. Its Burst
IJacobiansJob repairs a weakened normal contact-velocity constraint for a real,
launch-eligible dynamic enemy using relative incoming speed, original gameplay
masses and combined restitution. Stronger solver constraints remain intact.
The native Jacobian and planar motor use the same required separation speed.
The active solver applies the impulse and the existing post-physics collision pipeline
continues to own propagation, ownership, damage history and recovery. No predicted
contact awards damage and no victim/source transform correction is added. Ordinary
sources, launched victims, protected armor/Snake parts, unlaunchable tiers and active
Dasher dashes keep their existing response. No minimum speed/range or recovery tuning
is added. See Docs/Verification/PropagatedLaunchMomentum.md for the level-8 profile
inspection, contact-timing reproduction, weak/glancing checks and crowd cost probes.

Elite impact damage (COMBAT-012) checks current Player ownership in the solver
collision, Dasher sweep and LinkedPair link paths. The authoritative motor recasts
Elites at their current poses with relative travel. If an Elite moves clear of
the saved rebound, the motor releases with the incoming velocity. A verified
Elite sweep uses relative incoming speed and original masses for damage, including
when the motor turns at a touching vertex without a solver event. The post-physics
collision and sweep passes share the impulse damage curve and per-launch history.
`LaunchImpactResistanceContactSystem` marks contacts between Elites or Dino and launched enemies.
`LaunchImpactResistanceJacobianSystem` zeros inverse mass and inertia factors on the resistant
side for each marked contact. The projectile still gets a solver response and can
produce damage. Ordinary crowd contacts retain the Elite's dynamic mass. The
dotted forecast uses the same immovable Elite response when predicting the rebound.

The motor collider-casts each segment against live solids. Current cover/track
poses are recast because the collision world can contain the prior pose. Boss parts,
Chicken, Rolling, Dino and Finale bodies are also recast at their current transform
with relative linear travel; moving away can invalidate a live hit without changing
the saved path. Expected
contacts at the saved vertex permit a bend, including boss surfaces. The live sweep
includes a 2mm endpoint margin so touching contacts are retained. It writes a one-step
contact mailbox (entity, point, normal, incoming flight velocity and mass-based
impulse) into the enabled path state. BarricadeImpactSystem and PillarToppleSystem
consume it before physics; BossCollisionSystem, ChickenCollisionSystem and
RollingCollisionSystem merge it with solver contacts, replacing the same source/target
pair for that tick. Kinematic/static solver contacts alone cannot provide useful
impact impulse. Boss safety checks use saved outgoing velocity rather than deriving
it from the small geometric contact-separation offset. Existing hit histories, damage curves, shell exposure, track pushes,
Finale windows, hand scatter, rolling protection and explosive requests are reused.
No contact is awarded from a forecast. Upright toppleable pillars are forecast as
pass-through, matching the real source-preserving toppling rule.

Unexpected solids clip travel to the actual contact, resolve its normal gameplay
hit, then release control after contact interpretation. Linked-pair reach constraints
also release. The motor visits each vertex rather than cutting a bend within one
physics step; short contact intervals can therefore consume an extra fixed step.

`AuthoritativeLaunchFinishSystem` runs after contact/rebound interpretation and
before recovery. It supplies the saved outgoing velocity for recovery/presentation,
advances vertices, verifies actual integration reached the scheduled position and
releases at the last point. It never writes `LocalTransform.Position`. Original
mass-override state is restored on interruption, lifecycle/launch replacement,
re-punch, reset and respawn. At every displayed endpoint, including a budget-truncated
horizon, linear/angular launch velocity and Dasher preserved velocity are zeroed.
EnemyRecoverySystem defers its low-momentum lifecycle while the motor owns the body,
then uses ordinary recovery/deferred defeat after release. This prevents either early
recovery or unindicated coasting. The dotted renderer includes the terminal point
instead of truncating at the last regular dot interval (an overlapping contact accent
can represent it). Snapshot targets can escape; hits are never synthesized.

This intentionally supersedes the earlier direction-only commitment for full
dotted snapshots. Read `Docs/Verification/AuthoritativeLaunchPath.md` for tests,
measurements and the remaining scene/playtest gap.

Committed direct-body intent amendment (2026-11-02): `EnemyBaker` adds disabled
`CommittedLaunchFlight` and empty `DisplayedLaunchRebound` / `CommittedLaunchRebound`
buffers to enemy prefabs. `PresentationBridgeSystem` saves the displayed fixed aim
point, target generation and revision on `PunchAimAssistTarget`. Dotted forecasting
records at most eight expected rebounds (surface, normal, outgoing direction,
fixed follow-up point and target generation), using body-height geometry.
Arrow mode commits only the initial point and does not create an invisible rebound
plan. No enemy identities cross the existing scalar/revision Mono bridge.

PLAYER-003/008/009. `PlayerPunch` publishes the scaled-time cooldown
deadline to `PlayerEcsBridge.PunchReadyAt`. Aim tracking continues during
cooldown. After delivering results and protecting pending clicks, presentation
can omit an invisible dotted forecast if the next frame cannot reach the
deadline. The guard allows a full maximum frame of lead time, including a
longer capture interval. Solid arrows and the actual cooldown are unchanged.
Reset clears the deadline.

`PunchDetectionSystem` marks a matching displayed snapshot in `PunchSpecification`.
After the ordinary launch transition, `CommittedLaunchPlan.Begin` copies it into
separate flight state/buffer keyed by launch sequence. A pending click preserves
the displayed snapshot. Later previews, including previews of a flying body for
re-punch, cannot mutate active flight data. `EnemyLaunchHomingSystem` uses a saved
world-space point for these launches, retaining its original speed/Y-preserving
turn rate and guidance budget. Uncommitted/propagated guidance remains live-target.

`CommittedLaunchValidationSystem` runs after impulses and before homing. It validates
lifecycle/ownership, target generation/eligibility, point route, expected surface
and forecast time budget. `EnemyLaunchCollisionSystem` records meaningful actual
contacts; authored cover/barricade rebounds also report their swept contacts.
`CommittedLaunchReboundSystem` runs after collision interpretation, Dasher swept
impacts and boss safety, before ordinary ricochet assistance/recovery. Only the next
saved surface/normal can align the solved outgoing direction. It preserves actual
horizontal speed/Y velocity, enforces outward travel and the existing propagation
angle cap, and rejects any direction that would undo current boss safety.

Normal compatibility is a named 20-degree limit; the forecast stores at most eight
rebounds and is bounded by its existing duration/step budget. Zero propagation
radius/angle disables rebound alignment. Invalid points, obstruction, expiry,
unexpected contacts or multiple distinct contact surfaces cancel the plan. The
enableable flight component stays enabled with a cancelled flag for that launch:
this latch prevents `EnemyRicochetAimSystem` from silently acquiring a new target.
Player impacts and qualifying Dasher swept impacts cancel too. Lifecycle/sequence
changes disable stale flights; re-punch replaces them. Restart/respawn explicitly
clear both buffers and disable the component through `CommittedLaunchPlan.Reset`.

This commits direct-body aiming intent rather than body positions or the full
collision chain. No path-following motor, teleport, speed restoration or second
physics world is introduced. See `Docs/Verification/CommittedLaunchGuidance.md`.

PLAYER-003/004, COMBAT-003/012/014: `PlayerPunchSettings` owns finite assist range,
acquisition/release cones, challenger persistence and fallback distance scoring.
`PunchAimAssistSystem` keeps target/challenger state in `PunchAimAssistTarget`,
checks the live punch volume and existing protection gates, and reads bounded lead
tuning from baked `EnemyLaunchSettings`. Snapshot positions limit expensive
candidate checks. Rotating cover/enclosures retain their established selection
exception; ordinary walls reject acquisition/retention. No entities cross into Mono.

BOSS-001/002: a narrow `BossEncounter` query supplies Gatekeeper head candidates
before ordinary ray/fallback selection in both campaign encounters (10/50). A
retained head keeps priority inside the release cone. The acquisition collector
ignores only hands whose `BossPart.Encounter` is the selected head; walls and
unrelated boss parts still obstruct. This exception does not change flight sweeps,
homing obstruction, boss collisions or stagger/damage rules. Challenger persistence
and committed preview/launch data flow remain shared with ordinary assistance.

`PresentationBridgeSystem` saves displayed direction, target and revision on the
source's `PunchAimAssistTarget`. `PlayerEcsBridge` passes only the revision with a
click; `PlayerBridgeSystem` copies it into `PunchRequest`. `PunchDetectionSystem`
validates and consumes the matching ECS snapshot using current eligibility and hit
volume; absent/invalid snapshots fall back to current aim. A pending click preserves
the snapshot until the fixed step consumes it. Clearing previews invalidates the
revision. A hidden direct arrow does not commit an undisplayed direction.

`LaunchAimPrediction` shares horizontal travel-time lead, maximum displacement and
angle rules. `EnemyLaunchState.HomingSecondsRemaining` budgets each launch.
Direct aim, collision propagation, the chain preview, and homing share objective
eligibility through `PunchAimAssist`. Upright pillars and intact barricades are
eligible. Finale anchors also require an unspent anchor and a flying boss, and
the finale boss body is eligible while downed (PILLAR-006, BARRICADE-004,
FINALE-002/005). Pillar visibility checks aim at the shaft at launch height.
Homing preserves speed/Y velocity and ends on timeout, invalid target, cone departure
or obstruction. `EnemyLaunchCollisionSystem` clears incoming guidance on meaningful
horizontal solver contacts before propagation, then gives the newly launched body
its own bounded forward correction and assistance budget. Existing cover/barricade/
boss deflections clear the budget too. Re-punch resets it. Returned Chicken
projectiles share bounded lead/commitment and stop assistance at first body contact
or wall bounce, retaining their pass-through/damage rules.

`GameRuntimeSettings` bakes lead, turn rate/duration/cone and propagation radius/cone.
Saved defaults: 0.2s/2m lead, 45 degrees/s, 0.25s homing, 20 degree flight cone,
6m/20 degree propagation correction. `LaunchImpactPrediction` uses expanded
broadphase bounds and relative collider sweeps for nearby enemies, moving them for
the bounded extrapolation then holding projected positions. Fixed geometry retains
the collision-world cast. Duplicate victims skip repeated direction correction.
The later secondary-arrow forecast below supersedes this one-step estimate. Verification: `Docs/Verification/StableLaunchAiming.md`.

### Secondary arrow stability and short forecast (2026-10-31)

PLAYER-003/004, COMBAT-003/004, INFO-005: `PlayerPunchSettings` owns live secondary
confirmation, angular tolerance, smoothing, fade-in/out, confidence opacity, forecast
duration/steps and competing-contact tolerances. `PlayerPunch` copies these values
through `PlayerEcsBridge.CollisionPreviewTuning`; no enemy identities enter Mono.

`LaunchImpactPrediction.TryForecast` runs at most twelve local collider-cast steps
(six by default) over at most 0.5 seconds (0.25 by default), additionally limited by
display-independent prediction distance. Steps follow existing limited homing,
ordinary target extrapolation, co-punched replacement velocities, damping and known
ground locks. The first blocking contact ends the forecast. Follow-up selection uses
extrapolated impact-time positions and current eligibility, including timed armor
protection at arrival. `LaunchAimPrediction.BetterCorrection`/`CorrectVelocity` share
angle, tie-breaking and lead math with runtime propagation; the gameplay rule is
unchanged. No recursive chain, cloned solver world or secondary gameplay commitment
is introduced.

`PresentationBridgeSystem` collects `LaunchImpactForecast` data for every source
before resolving victims. Earliest contact wins; impulse and entity identity break
exact ties. Near-time directions outside the conflict tolerance suppress the arrow.
Its persistent native map holds `CollisionPreviewState` by victim, including source,
follow-up and lifetime/launch identity. `CollisionPreviewStability` confirms against
a fixed angular anchor, smooths only small changes and fades major changes through
reconfirmation. Missing/invalid/conflicting predictions are removed that update.
Pooling, repunch, bridge/player replacement, reset, long sample gaps and missing
player singletons invalidate state. The system continues during singleton absence
only to clear copied preview output; native state is disposed with the system.

Bridge segments carry copied opacity as well as endpoints/type. `PunchTrajectoryPreview`
uses one reusable property block for per-draw `_Opacity`, multiplying the saved RGBA
colour. `CombatFeedback` defaults this shader property to one for existing effects
and primary arrows. Meshes/materials remain shared per player, without enemy objects.
Verification and exact limits: `Docs/Verification/SecondaryArrowStability.md`.

### Chicken projectile dotted preview (2026-11-03)

PLAYER-003/004, CHICKEN-003/004: `PresentationBridgeSystem` now includes punchable
Chicken shots in dotted mode, including campaign levels 30 and 70. The ECS-only
`ChickenProjectileTrajectoryPrediction` forecasts the returned shot using the boss's
own tuning and the current fixed timestep within the shared duration/step budgets.
It reuses live wall sweeps, reflection and return guidance, continues through ordinary
enemies once per launch, and stops on player/boss contact, lifetime or bounce limit.
Copied segments and contact accents use the existing bridge and pooled dotted renderer.
The displayed initial direction/target is committed at the click in either indication
mode. Projectile travel remains advisory and uses its existing swept simulation;
the enemy-only authoritative path motor is unchanged. Future target motion can change
contacts. No new MonoBehaviour enemy access or runtime component ownership is added.

CHICKEN-003, PLAYER-012: `PunchDetectionSystem` uses the reflected orb's gameplay radius to
measure the horizontal gap to the animated fist. Orb contacts and enemy collider contacts share
the knuckle reach allowance and smallest-correction rule. `PlayerPunchApproachSystem` applies
the resulting displacement through the usual solid-geometry sweep and dash gate.

### First-contact dotted rendering (2026-11-06, PLAYER-003)

`PlayerPunchSettings.TrajectoryRenderToFirstContact` defaults to false and flows
through PlayerPunch and PlayerEcsBridge. Both trajectory predictors optionally
return the first physical contact's source-centre position and segment endpoint
index, independently of impact-accent eligibility. PresentationBridgeSystem clips
only the copied dotted segments and accents. Full displayed ECS path/rebound
buffers and launch commitment retain the complete forecast. No-contact paths and
arrow mode retain their existing output. MonoBehaviours receive no entity identity.

### Optional dotted direct-launch preview (2026-11-01)

Allocation-only optimisation (2026-11-13, PLAYER-003/004, INFO-005):
`PresentationBridgeSystem` owns persistent `LaunchTrajectoryScratch` lists and sets,
reusing their capacity across synchronous direct-body forecasts and presentation frames.
Each trace clears its output and contact scratch before any early return. Before
the first cast, `LaunchMotionSnapshot` resets its inputs and gathers co-punched bodies
in input order. Nearby poses, planar velocities, lead limits and eligibility are read
on first use per trace. World casts still run for each substep. No motion is reused
by another source or frame. System destruction disposes the storage. Standalone callers retain a temporary-storage overload. Forecast
steps, contact order, complete committed paths and rendered output are unchanged.
`PunchAimAssistSystem` gathers its update-local candidate snapshot only when an eligible
source needs enabled aim assistance; normal lock clearing still runs for every source.
Enemy and Chicken sources share that snapshot for the update, with no cross-frame cache.
Facing rays skip launched enemies. The shared target check accepts ordinary enemies
only while alive and Active or Recovering, and displayed aim is invalid before
commitment if its target has entered Launched (PLAYER-004). A launched body can
still be punched and receive assisted direction as a launch source (COMBAT-014).

Forecast/runtime consistency amendment (2026-11-02), PLAYER-003/004, COMBAT-012:
`PresentationBridgeSystem` reads this world's `FixedStepSimulationSystemGroup.Timestep`
and passes it to `DirectLaunchTrajectoryPrediction`. Isolated callers default to the
Entities 1/60s timestep. A forecast uses whole fixed steps until either authored
duration or work budget is exhausted; the saved 160 steps cover about 2.667s at the
default rate, with 8 seconds still the upper duration bound. No physics timestep or
saved tuning changes were made. Rebound guidance is applied after step integration
and damping, taking effect on the next step; authored rebound overrides use captured
incoming velocity just as the runtime post-physics systems do.

`LaunchContactResponse` shares meaningful horizontal-contact thresholds, barricade
reflection, penetration correction and Finale rebound safety. Boss head deflection
and rotating-cover reflection reuse their existing runtime functions. Ordinary
contact impulses/friction remain estimates of the Unity Physics solver.
`BarricadeHitResolution` shares hit-count/deduplication decisions and
`ShellHitResolution` shares exposed-core impact damage. Per-source temporary forecast
state marks destroying hits as pass-through and excludes their virtual solids from
later casts, obstruction checks and guidance acquisition without modifying ECS.
Track docking, future motion, simultaneous sources and explosions are not simulated.

`PlayerPunch` now includes punch damage in the scalar preview bridge data;
`LaunchPreviewSource.Damage` allows prediction of an exposed shell core's destroying
impact. No enemy identities cross the Mono boundary. Optional ECS-only
`LaunchTrajectorySample` records fixed-step positions, post-step velocities, first
contact and guidance state for comparison tests; ordinary presentation does not
allocate these samples. `LaunchTrajectoryComparisonTests` freezes a pre-punch
forecast, executes the actual punch/physics/post-contact pipeline, then checks
time-matched positions, first-contact identity/timing and outgoing angle.
See `Docs/Verification/LaunchTrajectoryConsistency.md` for measured errors and limits.

Ricochet amendment (2026-11-02), PLAYER-003/004 and COMBAT-012:
`EnemyLaunchCollisionSystem`, `BarricadeReboundSystem` and `CoverReflectionSystem`
record a contacted surface/normal in the source's `EnemyLaunchState`.
`EnemyRicochetAimSystem` consumes that one-step mailbox after solver/contact and
boss safety resolution, before recovery. Only player-owned launched bodies acquire
new guidance. `RicochetAimCorrection` queries a local physics broadphase region,
rejects invalid/occluded candidates and selects by outgoing angle, distance and
entity index. Existing propagation radius/cone, lead and homing duration apply.
It preserves speed/Y velocity and flight identity and never turns into the surface.
Special boss safety rebounds remain authoritative. New launches clear pending
ricochet state. No entity identity crosses into Mono.

`DirectLaunchTrajectoryPrediction` shares that correction after estimated rebounds,
excludes co-punched/departed bodies from acquisition, renews bounded guidance and
uses authored barricade/rotating-cover reflection settings. Thus dotted bends and
contact accents include the assisted outgoing path. Arrow scope is unchanged.
The forecast retains its existing moving-crowd and special-mechanic approximations.

Under COMBAT-012, a confirmed lateral wall bank advances `EnemyLaunchState.WallBankCount`
after incoming solver and sweep damage resolve. Solid arena contacts, intact barricade
rebounds, rotating-cover reflections, and confirmed solid turns on the committed path
can advance it. The Elite's `CollisionDamageHistory` entry stores the last bank count
that damaged it for this source launch, so duplicate contacts on one leg share a record.

`PlayerPunchSettings.HitIndication` selects `Arrows` (new-asset default) or
`DottedTrajectory`. `PlayerPunch` publishes this choice and a separate 8-second /
160-step default flight budget through `PlayerEcsBridge`. Dotted mode is independent
of either arrow's displayed length and first-impact distance. Direct eligibility,
lock selection and displayed-direction commitment remain ECS-owned; protected,
non-launchable and out-of-volume enemies do not originate paths. Chicken projectile
arrows are also suppressed in this mode because the option covers enemy bodies.

`PresentationBridgeSystem` bypasses and clears secondary-arrow stability in dotted
mode. `DirectLaunchTrajectoryPrediction` traces only the collected direct sources,
sharing `LaunchImpactPrediction.CastStep` collider sweeps and existing bounded
moving-target extrapolation. It estimates time-limited homing, ground snap, gravity
for unconstrained bodies, linear damping, mass/restitution/friction contact response,
Dasher pass-through against ordinary enemies, recovery and defeat-bound exits.
At most four contacts are processed per time step. Struck crowd bodies are treated
as departing after transfer rather than repeatedly colliding at their original
snapshot positions. No victim flight, propagated chain, damage, solver world or
lifecycle changes are simulated or committed. Linked-pair swings, special boss
redirection/destructible changes, angular contact response and later recollisions
with struck bodies remain approximations. The time cap truncates bodies that would
continue flying; final target-hardware budgets remain open under OQ-001.

The bridge copies line segments with dotted/path-start flags and no entity identity.
`PunchTrajectoryPreview` draws filled circular dots in a reusable dynamic mesh and
one draw call per player, carrying world-space spacing across segment boundaries.
The shared asset exposes 0.22m core diameter, 0.65m spacing and white/50%-alpha colour.
The mesh reserves a rim around each core and carries edge coordinates for the dark
outline on dots and hollow contact stars in the trajectory variant of `CombatFeedback`.
At extreme path lengths it lowers density to bound geometry near 16,000 dots while
preserving path coverage. It allocates no per-enemy GameObjects and disposes its mesh.
Enemy/objective contacts also produce `LaunchTrajectoryImpact` samples during the
same sweep, copied through the bridge as position/direction only. Contact accents
include enemy/boss bodies, intact barricades (including shell/track objectives) and
upright falling pillars; scenery and triggers have none. PLAYER-003 eligibility
suppresses accents for Dino, protected Snake parts, Rolling during its roll or hit
protection (using the shared damage gate), and intact shells hit by a non-explosive
or already-spent Explosive. Exposed cores and vulnerable parts retain accents.
These gates only filter contact samples; collision/path/rebound processing stays intact.
Each source marks a target once, and coincident copied contacts are deduplicated. The renderer adds hollow,
eight-spike comic bursts to the same flat mesh, using the exact trajectory RGBA.
Dots leave a small gap around each burst to avoid overlapping transparent geometry.
`TrajectoryImpactDiameter` defaults to 1.1m; zero hides accents. Every new preview
clears contact samples alongside segments, including switching back to arrows.
`PresentationBridgeSystem` also copies `ArenaGroundPlane.SurfaceHeight` through
`PlayerEcsBridge.TrajectoryGroundHeight` (0m fallback for standalone scenes).
The renderer projects dots, accents and arrow segments onto that plane with 0.015m
clearance to avoid floor z-fighting. Dot spacing and accent gaps use horizontal
travel. The shared shader explicitly uses `ZTest LEqual`, so opaque characters and
objects occlude indicators normally. Only the drawing is projected: forecast
endpoints/contact samples remain at body height for collision and aim commitment.
Raised decorative floors can bake a circular `TrajectoryPreviewSurface` through
`TrajectoryPreviewSurfaceAuthoring` and its baker (PLAYER-003, COVER-004).
`PresentationBridgeSystem` copies these presentation-only regions alongside each
preview and clears them on reset. The renderer places each dot/contact accent on
the highest overlapping floor, allowing for its footprint; rigid arrows clear any
floor crossed by their footprint. Chapter One's rotating target turntable declares
its 0.13m floor offset in the saved scene and art recipe. All other raised rotating
plinths (campaign 17/29/35/44/53/66/72 and legacy gauntlets 14/30) also declare
their cylinder's local radius and top, so baking follows its authored world scale
and position. Both shared rotating-objective builders include this authoring;
the finale's cover has no raised plinth and uses the arena plane. The shared depth test
still lets cover, targets, characters and raised trim occlude indicators normally.
Body grounding, forecast samples and authoritative launch paths are unchanged.
See `Docs/Verification/DottedLaunchTrajectory.md` for checks and limitations.

`PlayerPunchSettings.UsePlayerDirectionOnly` provides the PLAYER-004 facing-only
alternative (default off). It resolves positional weight and initial assist range
to zero while retaining their serialized tuning. `PlayerPunch` publishes its own
horizontal transform facing, using the optional punch origin only for position, to
both preview and punch bridges. The existing ECS direction pipeline therefore uses
the same unassisted direction for enemies and redirected Chicken projectiles.
`PunchAimAssistSystem` clears live locks with assist disabled, rejects stale assisted
snapshots, and preserves compatible unassisted preview snapshots so their dotted
paths remain authoritative at the click. Collision, rebound and propagation rules
are unchanged.

### Presentation

`GamePresentationGroup` runs in Unity's presentation phase:

- `HealthBarPresentationSystem` updates ECS health-bar presentation data and expires one-second post-damage visibility.
- `EnemyHealthBarBridgeSystem` publishes living normal enemy health while post-damage visibility is enabled, and elite health while alive. Gatekeeper, Chicken, Rolling and Dino boss queries publish only normalized health via `EnemyHealthBarCanvasRegistry.PublishBoss`; their positions and entity identities do not cross this UI boundary. `EnemyHealthBarCanvas` lazily owns one `BossHealthBar` using the final boss's 900 x 14 reference-pixel bar, centered 60 pixels below the top on a 1920 x 1080 scaling canvas (INFO-007). Both canvases cap the centered width against the player health track with a 24-reference-pixel gap. The normalized fill remains relative to the resized track. A frame without a living boss hides this bar, including defeat, unload and ordinary encounters. Boss health bypasses the normal-enemy bar option and camera projection; pause/failure/completion visibility matches the finale.
- `EnemyReadabilitySystem` maps archetype and non-launch gameplay feedback to body color through baked renderer ownership. Entering `Launched` preserves the archetype body color; movement and animation communicate launch state. Dasher presentation remains specialized and keeps its launched shape override without a launched color override.
- `PresentationBridgeSystem` is the explicit ECS presentation bridge point.
- `PresentationBridgeSystem` selects enemies currently inside the live punch volume, reads the same ECS-owned aim-assist target lock used by punch detection, and publishes their initial launch segments through `PlayerEcsBridge` (PLAYER-003/004, INFO-005). `LaunchImpactPrediction` sweeps each source's scaled, rotated physics collider along that direction to the first blocking contact. It estimates frictionless momentum transfer, gates propagation by the configured impulse threshold and target eligibility, then applies the ordinary smallest-angle propagation correction to the estimated outgoing velocity. Walls and protected/non-launchable bodies stop the prediction; triggers, self and Snake owner exclusions do not. Simultaneously punched bodies cannot receive collision-launch arrows or become correction targets. One collision arrow per struck enemy is published; predictions never mutate physics, health, locks or lifecycle. Only the first collision is estimated, with bounded target extrapolation but without a full solver, linked-pair swing, multi-contact distribution or rebound prediction. Prediction distance defaults to 18m, independently of assist range and arrow lengths. Candidate collection and hit storage are shared across sources for the frame; broadphase collider sweeps avoid all-pairs impact searches. OQ-001's final hardware/crowd budgets remain unresolved.
- `PunchTrajectoryPreview` draws copied segments as filled world-space arrows, with one reusable mesh per style and the existing unlit transparent `CombatFeedback` shader. `PlayerPunchSettings` exposes direct and collision arrow length, shaft width and RGBA colour separately; the saved defaults are 5m/0.36m/white at 50% alpha and 3m/0.3m/amber at 50% alpha. Zero length hides that type independently. `PlayerPunch` supplies the settings to the renderer and publishes prediction distance, collision length and launch strength through the bridge. Legacy component dimensions remain fallbacks for scenes without initialization. Vertex colours update only when their style changes, including Play Mode tuning. A chunky shaft, clipped tail, broad head and non-overlapping triangles retain uniform opacity; world-space draw matrices preserve dimensions independently of player scale. The preview owns and disposes its meshes/material and creates no per-enemy GameObjects. See `Docs/Verification/LaunchImpactPreview.md` for validation and limits.

Normal-enemy health bars are transient damage feedback only. The bridge no longer publishes normal launch/recovery labels or exhausted-health normal bars. `EnemyHealthBarCanvas` retains pooled views and never queries or stores enemy entities. The legacy state-label rendering option remains available in the canvas, but receives no normal labels from this iteration's bridge.

## Transient State Pattern

Frequently toggled state is represented by enableable components to avoid archetype churn:

- `PunchRequest`
- `ExternalImpulse`
- `KnockbackRecovery`
- `DamageRequest`
- `DeathRequest`
- `RespawnRequest`
- `EnemyHealthBarVisibility`

Enemy lifecycle is represented by the non-enableable `EnemyLaunchState` component because every enemy is always in exactly one of `Active`, `Launched`, `Recovering`, or `Defeated`. Its phase, last launch cause, explicit `Player`/`Enemy` launch owner, and propagated-launch count remain visible in the Entities inspector. Any launched enemy, including one at zero health with deferred defeat, can be punched again; a recovering enemy must still be alive. Before applying a normal player-punch impulse in any eligible state, `PunchResolution` clears the body's linear and angular `PhysicsVelocity`, so old momentum cannot skew the previewed direction. This experiment extends the original launched-body replacement rule to Active and Recovering bodies. The transition then increments its launch sequence and resets its cause, owner, damage, recovery timing, propagated-launch count, and last propagation impulse to the new launch. A player punch therefore replaces enemy ownership rather than leaving stale player-threat state on the body. `Health` exposes current and maximum health, while `EnemyDamageState` records the last applied damage and whether zero-health defeat is currently deferred for development inspection.

`DamageApplicationSystem` is the explicit pre-physics health stage after punch detection. Punch detection establishes `Launched` before damage is evaluated, so a same-frame lethal launching punch deterministically defers defeat and still receives its impulse. After physics and collision propagation, `EnemyRecoverySystem` chooses either normal recovery for a living projectile or direct defeat for a zero-health projectile. `DeathRequest` is enabled only on the transition to `Defeated`, making the lifetime handoff idempotent. `DefeatedEnemyLifecycleSystem` consumes it once and enables `RespawnRequest`. Before Unity Physics builds the next world, `DefeatedEnemyColliderSystem` suspends the collider of a defeated enemy with either request, while the existing velocity and ground projection preserve its visual slide. Pooling and restart restore the original collider. Aim and launch casts reject defeated bodies from the previous collision-world snapshot (COMBAT-010/011, PLAYER-004).

Collision damage is queued post-physics into the target's existing `DamageRequest`.
After the attack detonation pass, `CollisionDefeatSystem` settles lethal Active and
Recovering requests through the shared damage resolver before ordinary contact and
recovery. Protection and in-place attack exceptions remain in that resolver. Surviving
hits and launched bodies keep the next pre-physics damage stage. `EnemyLaunchState.LaunchDamage` carries the originating punch damage through every propagated launch; `EnemyCollisionDamage` is the shared rule that converts estimated impulse into the configured multiplier of that value up to its cap. `EnemyLaunchState.LaunchSequence` identifies each continuous launch. Each target's `CollisionDamageHistory` buffer suppresses repeat damage from the same source sequence; `CollisionDamageHistoryCleanupSystem` removes entries when the source leaves that launch. Propagation and collision damage have independent impulse thresholds. Only launched-to-active/recovering impacts are damage-eligible, and propagation copies launch ownership before damage is queued so a lethal propagated target defers defeat without losing provenance.

For COMBAT-015, `GameSettingsBaker` adds a `PlayerMotionSample` buffer beside `PlayerSnapshot`.
`PlayerMotionCaptureSystem` records resolved movement on the frame clock after obstacle correction and
before the fixed group. `ImpactVelocityCaptureSystem` records pre-solve positions and launch sequences
in the baked `LaunchedBodyStep` component. The player impact test clips both paths to their shared time
intervals, sweeps relative motion and retires only fully consumed samples. A launch acquired after capture
uses its endpoint. Obstacle displacements and punch approach corrections invalidate stale frame paths.
The ordinary snapshot remains current for input, aiming and AI.

`LaunchedEnemyPlayerImpactSystem` handles the hybrid boundary after physics and before recovery/contact damage. Because the GameObject player is outside the ECS collision world, it performs a swept enemy-to-player radius test and estimates impact impulse from the body's post-physics speed and dynamic mass. Every launched body qualifies regardless of launch ownership. Damage uses the same `EnemyCollisionDamage` threshold and curve as enemy targets, then applies `EnemyLaunchSettings.PlayerOwnedLaunchDamageReduction` only for the current Player owner (COMBAT-015). The final damage is clamped to `EnemyLaunchSettings.MaximumPlayerImpactDamage` for every owner. `GameRuntimeSettings` exposes both settings, baked by `GameSettingsBaker`; the shared asset currently uses a 0.8 player-owned reduction and a 25-health-point player impact cap. A zero cap prevents launched-body damage to the player. Propagated Player chains receive the ownership reduction; elite, boss and environmental launches receive only the final cap. Reduction and capping precede strongest-impact selection and do not change enemy damage or independent explosion damage. `PlayerImpactLaunchSequence` permits at most one player impact per continuous source launch. Simultaneous qualifying bodies consume their launch impact and the strongest damage is sent through `PlayerEcsBridge`; normal player invulnerability remains MonoBehaviour-owned. Explosion and other independent player-damage rules remain separate.

`GameSettingsAuthoring` reads reusable `GameRuntimeSettings` ScriptableObject data and bakes `EnemyLaunchSettings` as scene-level singleton configuration. Its provisional sandbox tuning includes independent propagation/damage impulse thresholds, propagated-launch aim-correction radius, launched-body homing degrees per second, base/per-impulse/maximum collision-damage multipliers, useful-momentum threshold and dwell, and recovery duration. Player movement and punch settings assets own their respective tuning and Input System asset/action selection, while `EnemySpawnSettings` owns the enemy prefab, common movement, health, contact behavior, archetype tuning, initial crowd tuning, and whether enemies from that spawn profile return after pooling. Every profile retains a default separation-distance range and weight, plus an optional array of target-archetype entries containing their own range and weight. Baking randomizes the default and configured target-specific distances per enemy; movement selects the matching entry from the nearby enemy's `EnemyArchetype`, falling back to the defaults. Duplicate target entries are warned about in the custom Inspector and resolve last-entry-wins during baking. The baked per-enemy `EnemyRespawnSettings` preserves that policy when multiple spawners use different profiles; disabled respawning leaves defeated enemies pooled until a game restart. Scene MonoBehaviours retain only scene-instance wiring such as bridges, cameras, and origin transforms.

Full restart destroys all old wave-owned instances, increments each sequence run generation, clears counters and completion, restores its initial random seed, and lets the first wave start its full pre-wave delay again. Destroying the old generation prevents stale pooled entities or defeat observations from affecting the new run and avoids double-spawning. Legacy random and authored enemies continue through their existing in-place reset semantics.

## Ranged Enemy Archetype

`EnemySpawnSettings.Archetype` explicitly selects `Baseline` or `Ranged`; no prefab, scene-object, or presentation name participates in runtime identification. Every spawned enemy receives `EnemyArchetype`. A ranged selection additionally receives the baked `RangedEnemySettings`, `RangedPositioningState`, and `RangedAttackState`. The existing `EnemySpawnSettings.asset` remains baseline. `RangedEnemySpawnSettings.asset` is used by a second ordinary `SpawnerAuthoring` in the arena subscene to add five ranged enemies without changing the 500-enemy baseline batch.

`EnemyRanged.prefab` uses `Prefabs/Enemies/Goblin Trooper Wizard Variant.prefab` through
the sampled GPU-skinning path and `EnemyAnimationProfile.Goblin` (INFO-004, VISION-006).
Its supplied Idle, Walk/Run Forward In Place, Take Damage, Jump In Place and Die motions
share the Baseline Goblin mapping. Slots 3 and 4 both contain the full Cut Attack clip.
`EnemySpawnSettings.ProjectileLaunchFrame` selects its original zero-based release frame
(currently 0-25, default 10); the builder stores the clip's final frame in settings.
Profile baking normalizes that frame into `RangedEnemySettings.ProjectileLaunchProgress`.
Slot 3 retimes anticipation to that pose using the existing wind-up clock. An increment
of `RangedAttackState.ProjectilesSpawned` starts slot 4 at that same pose and plays the
rest once at authored speed. Changing the release frame requires no sample rebuild.
Cancellation and launch discard the firing pose without changing
combat state, physics or projectile timing (ENEMY-002/004). The builder preserves the source
visual scale, and ranged spawn initialization adds no procedural proportion scaling.
Hat and wand are converted to
single-bone skinned meshes so all three renderers follow the same sampled rig. Render
entities carry `AnimationDriven`, bypassing body tint pulses, flashes and deformation.
Generated instanced Full Cel materials preserve source textures under `Materials/Enemies/GoblinRanged`;
the shared atlas tool excludes these materials. The shared ranged settings enable Spawn
From Ground and every skinned part uses the supplied Spawn in slot 7 (INFO-006). Mesh-specific
CPA3 samples, accessory meshes, controller, prefab, materials and settings reference can be
rebuilt through **Crowd Punch > Enemies > Rebuild Ranged Prefab**.

ENEMY-002, VISION-006: the wand's `EnemyAnimationAuthoring.ProjectileOrigin` references
the authored `Orb` child. Its disabled sphere collider defines the charge center/radius
without adding a physics trigger. `EnemyAnimationBaker` records that bind-space point,
the animation entity and model-to-owner matrix in `RangedProjectileOrigin` on its accessory;
`EnemyAnimationVisualBakingSystem` transfers that data to the combat owner after baking.
Combat evaluates slot 4 at the configured release progress using current owner yaw/scale,
so emission does not depend on stale presentation skin matrices or static bone transforms.
`ProjectileVisualBridgeSystem` runs after `EnemyAnimationSystem` and reads the live wand
skin for a `RangedCharge` sample. The existing bounded projectile presentation pool has
a separate ranged-sized charge budget: an eased cyan core, contracting halo and inward
sparks from `ArcaneCharge.prefab`. Wind-up exit, pooling, disable and restart clear it.
Prefab rebuilds preserve the Orb's authored placement and reconnect the reference.

All ranged numerical settings are provisional and live on the ranged spawn settings asset: preferred minimum/maximum distance, engagement range, approach/retreat speed, initial delay and per-instance variation, wind-up, base cooldown and per-shot cooldown variation, damage, player invulnerability duration, projectile speed, horizontal aim-spread radius, fire-time target Y offset, arc height, minimum world-space altitude, lifetime, and radius. Independent per-enemy cadence plus initial and per-shot timing variation is the first-pass multi-attacker control; there is no global simultaneous-attack cap.

`RangedEnemyPositioningSystem` owns the ranged approach/hold/retreat decision. It reuses the baseline active-enemy separation input and writes `NavigationIntent` plus legacy `DesiredMovement`; reachable distance-band goals preserve approach/retreat/hold semantics, and `EnemyNavigationSystem` resolves final steering before movement; `EnemyMovementSystem` remains the velocity owner and its `Active` gate prevents ranged steering from overwriting launch or recovery velocity. `RangedAttackState` exposes eligibility, lifecycle phase, remaining time, emitted count, and cancelled-wind-up count for Entities inspection. Attack evaluation runs after punch and damage application, so same-frame launch or defeat cancels before emission. Pooling resets both attack and positioning state; already-fired projectiles have no shooter reference and remain independent.

`RangedProjectileSystem` uses a deterministic parametric path. At fire time, a deterministic per-enemy/per-shot point inside the authored horizontal spread radius and the authored target Y offset are added to the sampled player position; the time to that point is derived from horizontal distance divided by authored speed. Horizontal/world-space position is `lerp(start, fireTimeTarget, t)` and vertical readability adds `4 * arcHeight * t * (1 - t)`. The system does not clamp `t` at `1`, so after crossing the sampled aim point the projectile continues at the same horizontal speed and along the descending parabola until hit, minimum-altitude cleanup, or expiry. The target is never updated after firing. The prefab is a yellow grey-box sphere with a baked kinematic collider on the `RangedProjectile` layer. Its collider explicitly excludes the Default layer used by enemies and the arena, so it produces no enemy collision events or reactions; player contact is checked against the ECS player snapshot because the player remains a GameObject outside the ECS physics world.

Projectile damage calls `PlayerEcsBridge.ReceiveEnemyHit`, which converts the configured amount for the existing `PlayerHealth` event pipeline. `PlayerHealth` remains authoritative for invulnerability, health clamping, damage acceptance, and death. Projectile simulation is data-only and its baked mesh/material is presentation. There was no compatible projectile pool, so this first pass uses command-buffer instantiation and destruction; this should be revisited only if profiling at representative projectile counts shows structural-change cost is material.

Systems get the entity for mixed singleton state through a non-enableable component such as `PlayerSnapshot` or `MatchState`, then inspect or toggle enableable state explicitly.

## Explosive Enemy Archetype

`EnemySpawnSettings.Archetype` can select `Explosive`. `EnemyExplosive.prefab` uses the generic-rigged
`Models/UltimateMonsters/Blob/GreenBlob.fbx`; both skinned renderers receive generated instanced materials and
mesh-specific CPA3 sample blobs. Its `EnemyAnimationProfile.Explosive` loops `Idle` while stationary and `Walk`
while moving, holds the first `Walk` frame while launched, returns to locomotion during recovery, and plays `Death`
only after entering `Defeated`. Rebuild the controller, samples, materials, and prefab through **Crowd Punch > Enemies
> Rebuild Explosive Prefab**. `ExplosiveEnemySpawnSettings.asset` references this prefab directly.

The spawn system uses the prefab's common movement components, adds `ExplosiveEnemySettings`, `ExplosiveEnemyState`,
and an enableable `ExplosiveDetonationRequest`, then overrides the material base color to orange for gameplay
readability. `ExplosiveEnemySpawnSettings.asset` and the arena's ordinary `SpawnerAuthoring` follow the same profile
pattern as the ranged archetype.

`EnemyLaunchCollisionSystem` collects enemy-enemy events from the current Unity Physics step and walks their adjacency from bodies already in the authoritative `Launched` phase (COMBAT-002/003/004). The walk processes each reached event once. At each depth it gathers competing contacts before writing launch phases, then resolves the highest solver impulse first. Equal impulses prefer higher launch damage, then owner (Player first), newer punch, shorter chain and source geometry. Only a successful launch closes that victim to ordinary re-launch in this depth. Non-launchable targets retain their own damage and protection gates. Propagated aim correction runs after sibling launches are committed. New victims carry the chain into the next depth of the same step (COMBAT-012). Propagation and damage use the solver's estimated impulse and the existing eligibility rules. The same walk requests detonation when a reached enemy contact includes an unexploded Exploder, without an impact threshold (ENEMY-013). It captures the triggering launch before applying that contact's propagation. `ExplosionResolutionSystem` resolves those requests and also requests an active explosive whose baseline contact radius overlaps the player. `PlayerContactDamageSystem` excludes explosive archetypes so this contact produces the explosion instead of ordinary melee contact damage.

Explosion resolution marks `ExplosiveEnemyState.HasExploded` before applying any effects, making multiple contacts and overlapping blasts idempotent. Each resolution wave snapshots the pending sources before any splash can change their identity. Each blast checks a constant radius with no falloff. Independent hits on the same enemy add their damage and push vectors after armor and Snake gates. One winning trigger supplies the wave's launch and damage attribution. Player triggers take precedence, with newer punch, shorter chain, blast damage, normal push and center position resolving further ties. A previously lethal request retains its earlier credit. Secondary detonations form the next wave in the same drain (ENEMY-013). Explosion-launched enemies therefore carry explosion damage as their launch-chain damage and follow normal collision propagation, deferred defeat, recovery, and pooling rules. Newly overlapped explosives enable their own detonation request; the resolver repeats until no request remains, allowing legitimate overlap chains to complete in the same post-physics frame. The source explosive transitions directly to `Defeated` and enters the established death/respawn handoff.

The existing player bridge receives explosion damage through the normal `PlayerHealth`/invulnerability event and publishes a separate presentation-only event. Player/elite knockback is tuned independently from normal-enemy knockback; boss knockback is baked as future-compatible configuration but is not consumed because bosses do not exist. `ExplosionFeedback` renders a short-lived expanding grey-box sphere without exposing ECS entities to MonoBehaviours. Its dedicated transparent URP shader is loaded from `Resources`, keeping the shader as an explicit Windows player-build dependency instead of relying on a runtime `Shader.Find` lookup that may be stripped.

## Current Prototype Behavior Versus Design

## Pause And Level Selection

For campaign play, `CampaignMenu` opens Versus Select from the main menu, pause, failure and campaign milestones.
`ArenaBrowser` handles chapter jumps and focus within the numbered score table. It reads completion and best
points from `CampaignProgress` by stable level ID, displays older completions without a recorded score as
`CLEARED`, and uses `GauntletSequence.CanSelect` for launch eligibility. Locked chapters can be browsed.
Replay results keep Retry and Next Level on the same screen. The layout uses the existing game canvas and Input
System UI navigation, with a direct chapter shortcut and keyboard Page Up/Page Down (LOOP-006/007, SCORE-001, FINALE-001).
Ringside draws the campaign menu, pause, and result pages over the arena on the same canvas. After saving an ordinary
clear, `GauntletSequence` enters `LevelComplete` and waits for a menu action (LOOP-005/006/007). `CampaignMenu`
builds the numbered results rail with Next Level, Retry, Level Select, and Main Menu while
`FeedbackTimeController` runs a real-time clear slowdown, then holds the arena paused.
Clear presentation locks player input and damage while allowing the slowed simulation.
Launch speed lines continue following eligible airborne bodies during the clear shot and
hold with the paused arena. The other combat feedback remains suspended (VISION-005).

The controller confirming entry owns the run through loading. During campaign play,
`CampaignMenu` tracks movement and camera look above the configured dead zone, punch and dash.
Small mouse deltas do not revoke this ownership. Prompt changes have their own noise filter
(HW-02). Disconnecting the active controller opens the ordinary Pause page after the input events
for that update have settled. A connected replacement that has supplied gameplay input takes
ownership. Removed devices no longer supply menu glyphs. The Steam overlay keeps input ownership
until it closes, and reconnecting after the pause requires an explicit Resume (LC-04, LOOP-005/007).

`PauseMenu` remembers OS focus loss during play and opens the ordinary Pause page. Returning to the
window leaves the game paused until the player resumes. Loading and results keep their existing
flow. If a level becomes playable in the background, it opens paused. An open Steam overlay keeps
control until it closes, then any pending focus pause is applied (LC-05, LOOP-005/007).

`CampaignMenu` also routes Main Menu and Pause to `RingsideSettings` and returns focus to the originating Settings button. `RingsideSettingsLayout` uses the existing EventSystem, with explicit controller navigation, scroll-to-focus, and mouse controls. Wheel and scrollbar movement can leave a row focused offscreen. Navigation and Submit reveal that row before editing, and inline editing reveals it again after laying out the adjustment prompt (LOOP-007). `SettingsBindings` applies overrides to the existing Move, Look, Attack, Dash and Pause actions. `PlayerPreferences` stores local options and binding overrides in PlayerPrefs independently of `CampaignProgress`. It validates each integer against the menu choices on read. Binding restoration accepts supported paths only on the matching action and binding GUID. An invalid action falls back independently of bridge registration and other actions. Camera, flash and audio consumers apply preferences on top of authored tuning. Display timing updates immediately, while window mode and resolution use a timed trial before the new values are saved (LOOP-007, PLAYER-010/011). The campaign punch asset continues to supply the dotted, first-contact aim indication (PLAYER-003, INFO-005).

`PlatformSession` restores the local display mode through `PlayerDisplayPreferences` after
Steam hardware detection, including in the demo (LOOP-007, DEMO-001). A Steam Deck
reporting 800x800 or 800x1280 uses 1280x800 as its display bounds. At 1280x800,
startup recovers square or rotated clients and Settings includes 1280x720 even when
Unity lists no alternate modes. Windowed and borderless resolutions share the
15-second confirmation. Native and legacy borderless choices follow the desktop
when docking. A confirmed custom borderless size is restored when it still fits.

The rebind dialog displays the remaining time from the 25-second Input System operation.
Back, loss of focus and disconnection of the active capture pad cancel the pending change.
Audio nests Crowd Impacts under Sound Effects and identifies a muted parent in the status
line. Preview and gameplay still multiply the same gains (LOOP-007).

Back from Level Select or Settings resolves the originating action on the rebuilt menu by key,
falling back to the first enabled action if the launcher disappeared. Back from Level Select
opened on replay results restores the Level Select button on those results.
After campaign completion, Replay Campaign opens the browser
at the first level and Level Select opens at the finale. Neither changes progress. Menu actions
and browser choices share a leading focus arrow and edge. Gold fill follows focus while gold
text identifies an unfocused primary action or current browser selection (LOOP-006/007).
The campaign completion milestone uses the chapter unlock line for the localized clear count,
keeping the final level's score separate.

Display tracks the live client and monitor separately from a deliberate unapplied choice.
Idle refresh preserves a valid draft. The 15-second confirmation shows the observed mode
and size, and Keep waits for stable frames before saving. Timeout, cancel or disposal restores
the previous window if it fits, otherwise desktop borderless (HW-05, LOOP-007).

Reset Controls opens the same Cancel-first confirmation as Clear Save Data. Confirming resets
keyboard, mouse and controller settings and bindings together. Cancel restores the footer button.
The binding capture prompt uses the same slot filters as the Input System operation (LOOP-007).
An expired capture reports a timeout separately from canceling and returns focus to the binding row.

For LOOP-007, the Save Data tab confirms a campaign reset in Settings and restores focus to
Clear Save Data on cancellation or a failed write. A successful reset uses the existing
`CampaignProgress.Reset` local and Steam Cloud path, then returns to the main menu.
The Save Data tab is hidden in Editor Preview.

`GameplayGraphics` owns the session's URP pipeline copy. `BakedShadowLighting` registers its level-owned copies so render scale applies on entry and when changed from Pause. `GameplayGraphics` applies the selected post-process anti-aliasing mode to the gameplay camera. Reduced Effects caps decorative particle overlap and omits launch departure puffs and extra impact stars in the existing pools. Aim, launch trails and threat cues continue through their existing presentation paths (LOOP-007, VISION-005/006, INFO-005).

For LOOP-007 the Display tab previews HDR calibration only while HDR output is active.
`GameplayGraphics` reads Windows SDR white on activation, monitor change, focus return
and reset, falling back to 300 nits. Scene white (100–500 nits) and UI white (50–500
nits) start at this value and can be adjusted independently. The runtime volume above
the chapter profiles keeps the chapter tone curves. Peak brightness defaults to
automatic detection. The manual ceiling (250–5000 nits, above scene white) keeps the
display's reported black level. Reset to defaults within calibration restores all three
automatic values without changing window mode or the monitor's HDR on/off choice.

For LOOP-007, `HdrDisplayPreferences` stores the confirmed HDR switch and manual
scene, UI and peak values in local PlayerPrefs under a hash of the monitor device
path. Windows identifies the target from the game window via DisplayConfig. A
different port or driver can yield a new path. Other platforms use a unique display
name when available. An unidentified display gets no shared persistent profile.
The campaign save and Steam Cloud payload contain no HDR preferences.

The Display confirmation saves HDR on Keep. A timed-out preview and F10 never
save the switch. Startup still requests HDR on supported displays without a saved
preference. Moving to a known monitor restores its settings, while an unconfigured
monitor inherits the current output mode. The game saves slider overrides on
pointer release or accepted edits. Missing or invalid values follow automatic
detection independently. Switching monitors discards pending calibration edits.
In SDR the HDR volume is disabled and the overlay pass is skipped.

The HDR calibration panel leaves the current camera view untinted beside the sliders
without changing pause state. Windows SDR white and display peak show reported nits
independently of the chosen values, with "?" for missing readings. A warning appears
when scene white reaches 80% of the effective peak. It never changes the settings.

`HdrUiPass` runs before post-processing on the HDR game camera when UI and scene
white differ or the calibration strip is visible. It rescales only the premultiplied
overlay RGB in a floating-point target. URP still handles UI composition and output
encoding. The reference patches show scene white, UI white and peak white with a
90% cross, plus near-black steps of 0, 0.05, 0.25 and 1 nit. SDR skips the pass.
In standalone development builds F10 requests a direct HDR toggle for comparisons.
The shortcut waits for an idle switchable display and ignores input during the
Steam overlay or display confirmation. The regular menu retains its 15-second rollback.

`LevelClearFixedStepSystem` scales the ECS timestep by the clear slowdown multiplier before
the fixed group runs. This preserves its real-time update cadence during the shot and restores
its prior timestep when the shot pauses or a transition starts.
Failure uses the same framing settings with the player's position as the subject. A defeated
player remains visible while the gameplay input and ECS snapshot gates suspend their actions.
`PlayerDefeatAnimation` plays the non-looping humanoid Knocked Out clip in a full-body
Animator layer on unscaled time. Restoring health removes the layer override (LOOP-004).
The completion system tracks the finishing ECS subject and publishes only its position through
`GauntletCompletionRegistry`. Wave defeats snapshot their position before pooling and use
lethal simulation time to resolve the final subject. Bosses and objectives supply their own
focus. `LevelClearCamera` eases from the gameplay view and composes the subject inside the
exposed arena using the rail's aspect-dependent edge. The optional orbit rotates the shot
around the finishing subject to bring the player into view at the same camera distance and
subject framing. It can lower the angle to bring a distant player into view. The same runtime settings asset owns
slowdown duration/scale and camera enable, blend, distance and framing. `CampaignMenu` keeps
both `ReplayComplete` and `LevelComplete` on the results rail until the player chooses an action
(LOOP-005/006). Finishing the shot leaves the selected button unchanged. Level Select opens
Versus Select on the replayed row.
Next Level uses the existing additive scene transition. Back from Level Select returns to the results rail. Scored
clears use `LastClearScore` and `LastClearIsBest` for the result (SCORE-001). Replay statistics use the existing
results strip within Versus Select. The strip names the replayed chapter and level and labels the Next Level destination from the same encounter index used by the action. Its score columns use an 18-reference-pixel caption minimum and tighter vertical padding to keep replay statistics readable at handheld resolutions. The deck above follows the browsed row independently. The campaign HUD styles player health and score feedback. The score tally consumes point awards from the bridge and the boss
bar keeps the textless upper-center presentation (SCORE-001, INFO-002/007).

For PLAYER-010/011, `PauseMenu` resolves pause after level state and before player movement.
`FeedbackTimeController.BlocksGameplayInput` gates movement, look and punch through the frame
that closes pause. Already committed dashes retain their remaining time during suspension.
The attack action accepts a fresh edge from another bound button while held, coalescing
presses into one request with the usual pending-result and cooldown checks (PLAYER-008/009).

For PLAYER-002/005, the dash callback captures post-dead-zone movement and the press timestamp.
Only that frame's player update can accept it. A neutral press uses movement arriving later
in the same update, then falls back to camera forward. On frames longer than 1/30 second,
the first step uses press age clamped to 1/30 through 1/20 second, bounded by frame time
and scaled with gameplay time. Remaining travel stays in the dash. The ECS obstacle sweep
stops a second slide that would turn back against the original displacement.

For PLAYER-003/004, `CameraFollow` samples yaw once for movement, punch and the late camera orbit.
When an eligible punch commits a trajectory drawn last frame, the simultaneous turn carries
to the next frame. The bridge and ECS still own preview revisions and per-body eligibility.

`PauseMenu` is a scene-level MonoBehaviour UI boundary created on the persistent game canvas by `GameBootstrap`. It reads
the shared `Assets/InputSystem_Actions.inputactions` `Game/Pause` action, toggles `Time.timeScale`, and owns no ECS data.
It also owns cursor capture: active gameplay locks and hides the cursor, while pausing releases and shows it for menu
interaction. The component reapplies the current cursor state when enabled and when application focus returns (PLAYER-011).
Its runtime-built menu restores selection to Resume when opened so the Input System UI module can navigate and submit with
a gamepad. The shared UI module keeps the selected control on background clicks. Its project-authored `UI/Navigate`
action reads the D-pad, sticks and keyboard through one directional composite so a neutral stick update cannot overwrite
a D-pad press (LOOP-007). Level buttons are populated from the fixed `GauntletSequence`; selecting any entry calls the
same additive level-loading path, and selecting the active entry therefore unloads and reloads that gauntlet. The loader continues to
reactivate the GameObject player, restore full health, reset player movement and punch state, place it at the authored
entry point, and request the established ECS restart handoff. The
old always-visible restart button is disabled; restart is now represented by selecting the active level in the pause menu.

## Elite Projectile Punch

Elite spawn profiles now bake `ElitePunchSettings` and initialize an inspectable `ElitePunchState`; no ordinary enemy
receives attack state. The explicit phases are `InitialDelay`, `SelectingTarget`, `Repositioning`, optional `WindUp`, and
`Cooldown`. Each new attempt advances the elite's stored ECS random stream for its inspectable tactic state, while actual
projectile selection scans the eligible set and always chooses the closest active normal enemy with a deterministic
entity-index tie break. It re-evaluates that choice on the existing retarget interval during setup, so a newly closer enemy
replaces the reservation without requiring per-frame selection.
Retargeting continues while the projectile is staging; only setup timeout pauses during that wait (ENEMY-009).

Only active, normal-tier, health-bearing, non-defeated, non-pooled targets qualify for a coordinated shot. The legacy elite
search range and target-to-player distance fields do not filter this nearest-enemy rule. Spawn order affects only the
entity-index tie break when squared distances are exactly equal.

During setup, the desired position is behind the projectile relative to the live player, on the elite's movement plane.
`EliteApproachRoute` checks direct travel and both directions around the projectile using the combined
body radii and the Elite's navigation clearance. It can use a clear standing point within the authored
punch-position tolerance. Both cooldown and reserved approaches follow its waypoints, and crowd
support uses the same clearance rule for staging. In Campaign 23 this avoids choosing the
arena-edge side of a projectile when only the interior route has room.
`ElitePunchSystem` runs after `EnemyChaseSystem` and before `EnemyNavigationSystem` and `EnemyMovementSystem`, making its tactical intent override
explicit while leaving velocity integration in the existing movement system. It turns the elite toward the live
target-to-player launch direction at the profile's existing `TurnSpeed`; ordinary chase facing is not used as a hidden
attack prerequisite. Search eligibility uses the dedicated active, recovering, and already-launched switches, while final
punch-effect eligibility is independently rechecked immediately before execution. Setup speed uses the common movement
acceleration and braking values to calculate an arrival speed from remaining distance, allowing fast traversal while
decelerating into the authored position tolerance. Outside that tolerance, the requested speed is never allowed below the
selected target's horizontal speed plus the relative speed needed to cross the tolerance under the same braking model;
this prevents a moving target from creating a permanent follow gap. Position, facing, the exact shared punch
volume, target/player displacement, phase eligibility, reservation ownership, setup timeout, and entity existence are
revalidated through repositioning and wind-up. Zero wind-up executes on the first valid update; invalid wind-up returns to
setup instead of firing. `TelegraphActive` is presentation-only state and is never required for execution.

`PunchResolution` is the focused common resolver used by both player and elite punches. It owns capsule-like forward/radius
evaluation, position-weighted impulse direction, Dasher interruption, `ExternalImpulse`, `DamageRequest` accumulation, and
the authoritative `EnemyLaunchTransition`. Elite-launched normal enemies carry the explicit `ElitePunch` cause and retain
the existing launch sequence, collision history, collision damage, propagation, deferred-defeat, and recovery pipeline.
The elite can affect only its selected projectile or every eligible normal-tier enemy in the exact volume. Optional direct
player contact uses the same ECS-to-Mono hit bridge and remains distinct from later launched-body collision damage.

Every spawned enemy carries a small reservation record. An elite writes ownership only while setting up, and releases it
on execution or cancellation; stale owners and defeated/pooled targets are cleared independently each update. Shared
reservations are an authored policy. Restart and pooling reset attack state, random state, target references, telegraph
state, and reservations, while wave-owned destruction continues to remove the entire old generation. Elite tier gating is
unchanged, so elites remain damageable and stay outside the `Launched` phase; normal replenishment remains
owned by the existing wave counters.

`EliteCrowdSupportSystem` runs after elite target selection and before movement integration. For each active elite, its
selected projectile (or the closest active normal before selection) first tests its current location as a staging point.
The test excludes static-world ray obstruction, occupied target space, and non-defeated enemies inside the finite route
from the elite to its eventual behind-projectile position. If blocked, the projectile first checks two deterministic rings
of eight nearby candidates, preferring lateral displacement. If those local samples cannot provide full elite clearance,
it searches navigation-cell rings outward until it finds a reachable staging cell with a direct, body-clear elite approach.
The projectile may route around static terrain to reach that distant cell; the elite remains stationary until it arrives.
This lets a selected enemy beside a long obstacle move far enough away for an unobstructed aim and approach. It requests
zero speed when its current approach lane is clear or no sampled alternative is available; only a verified clear current
lane publishes `IsStaged`. With navigation enabled, staging also checks clearance-class-inflated static geometry and arena
bounds for the projectile path and elite approach, plus navigation anchors at both destinations. A centre ray alone does
not prove that an elite can reach the behind-projectile point. The target reservation publishes `IsStaged`; while it is false,
`ElitePunchSystem` requests zero elite movement and does not spend setup timeout, preventing two moving goals from chasing
one another. The expanding search checks at most 32 in-bounds cells per elite per update,
with a 256-step limit for skipping out-of-bounds cells. `EliteStagingSearch` stores the
outward cursor and a candidate in system-owned managed scratch, keyed by the versioned
elite entity. A candidate is revalidated against current bodies and terrain before reuse.
The search resets when its projectile or arena owner changes, or a participant moves
more than four metres from its search origin; an exhausted search retries after half a
second. Inactive elites and an unavailable player discard cached searches. This bounds
the long-obstacle fallback in the 100 x 100m campaign arenas without changing staging
clearance or publishing a pending search as a ready shot. Sampling and clearance reuse
the elite's existing crowd-corridor radius and position tolerance. Other active normal enemies in the finite
projectile-to-player corridor override chase intent with lateral movement toward the nearest side.
Launched, recovering, defeated, disabled, and pooled enemies are excluded. When several elites are active, each normal
supports its nearest active elite with entity index as the deterministic equal-distance tie break. The support layer only
writes explicit `NavigationIntent` and legacy `DesiredMovement`; navigation resolves terrain steering and physics velocity remains owned by `EnemyMovementSystem`.
If a projectile recovers outside navigation spacing bounds, support first requests a clear interior reentry point and keeps
it unstaged. Navigation's existing slow escape movement permits that ingress while checking the complete segment against
inflated static obstacles; it does not teleport enemies or change physical arena/defeat bounds (COMBAT-017).
Projectile staging also uses the existing body-side approach calculation around the waiting elite, using their combined
navigation-agent radii. Terrain clearance checks the waypoint and tries the opposite side when needed, preventing a
staging destination from driving the projectile directly into its stationary owner.

If an unanchored projectile's ingress segment is blocked by its waiting elite, `EliteCrowdSupportSystem` requests a
short elite yield away from that projectile (ENEMY-009, COMBAT-017). The yield requires a valid destination anchor and
full class-inflated terrain clearance; it writes movement intent only. The projectile remains unstaged and setup time
stays paused. Once ingress is clear, ordinary projectile staging and elite setup resume. This handles boundary pins
where projectile-only side detours cannot fit between the owner's collider and the arena edge.
The 2026-10-11 Campaign_43 recurrence captured elite (-15.01012,-13.75446) and projectile (-15.61143,-14.85344).
The projectile's nearest ingress point (-14.5,-13.5) crossed the elite, while the elite already had a valid anchor.
The navigation/hazard/elite cases passed 58/58 in the Editor. A 15-second physics replay using captured crowd positions
showed the original projectile returning inside and three subsequent direct elite launches after recovery. Player health
was restored during observation; evidence is in `Temp/elite-recurrence-diagnosis.txt`,
`Temp/elite-recurrence-regressions.txt` and `Temp/elite-recurrence-replay.txt`.

Elite setup also requests navigation reentry before its staging hold when physics has pushed the elite outside its
clearance-class anchor (ENEMY-009, COMBAT-017). The existing swept-body escape validation and slow navigation movement
return it to an interior cell without teleportation. Setup timeout remains paused and an interrupted wind-up returns to
repositioning. This breaks the circular wait where no projectile staging point can pass clearance for an unanchored elite.
The 2026-10-11 capture placed the elite at (14.537292, -0.3160982) in a (-15, -15)..(15, 15) grid with no static
obstacles; its projectile had a valid anchor but the elite did not. The elite/navigation regression cases passed 40/40
when invoked in the Editor. A Campaign_23 physics replay using the captured crowd positions recorded five direct elite
launches in 15 seconds after inward recovery, then paused. Player health was restored during observation; this validates
the deadlock fix rather than encounter balance. Evidence is in `Temp/elite-stuck-oct11.txt`,
`Temp/elite-oct11-regressions.txt` and `Temp/elite-oct11-replay.txt`.

After executing a punch, `ElitePunchSystem` clears the launched target and retains the authored cooldown. During that
cooldown it continuously finds the next closest eligible active normal and uses the same behind-projectile destination and
arrival-speed calculation as setup. It does not reserve or punch that enemy until cooldown ends. This prevents ordinary
player-chase intent from visually interrupting the coordinated sequence between consecutive shots.
Failed speculative cooldown routes cannot restart cooldown before target selection. Selection and retargeting publish a
hold intent to retire the previous route through `EnemyNavigationSystem`; only a failed reserved, staged approach cancels
the current attempt into cooldown. This prevents the Gauntlet_07 failure loop from suppressing all subsequent reservations.

Both cooldown approach and reserved-target setup pass their desired direction through the same collision-avoidance helper.
When the direct segment to the behind-projectile destination crosses the target's punch-radius clearance, the helper chooses
a deterministic side waypoint around the target; once the target no longer blocks that segment, movement returns directly
to the desired position. Unity Physics remains responsible for actual collision response.

Gauntlet_07 stall verification (2026-09-20): before the fix, the live elite remained at attack sequence two while failed
speculative routes repeatedly restarted cooldown. After the fixes, a 75-second Editor observation recorded eight distinct
elite launches with 23 peak active enemies, and the longer state trace reached attempt 19. The idle player's health was
restored for observation and earlier normal-only waves were cleared with injected damage; this was a behavior check, not
a balance test. Crowd-blocked staging can still pause while waiting for a clear lane or a closer eligible projectile.
ProfilerRecorder samples in that run averaged 0.143 ms for elite punch and 0.521 ms for crowd support (maxima 3.160/5.890 ms);
these are local Editor system costs, not standalone performance guarantees. Regression coverage includes failed-cooldown
retry, retargeting during staging, actual setup failure, body-clear staging, blocked fallback readiness, projectile bounds
reentry, and obstacle rejection during reentry. Build and regression artifacts are under `Temp/elite-*` and
`Temp/EliteRegressionResults.xml`.

The subsequent paused recurrence exposed an additional corner case: projectile 337 at (-6.421355, 9.660804) was
physically clear of the obstacle spanning (-6, 10) to (-3, 13), but inside its square-inflated navigation corner.
`TryEscape` now checks a swept circle of the actual body radius against rectangle faces and corners. This lets a round
body leave the conservative corner margin while still rejecting paths that cross or touch physical obstacle clearance.
Ordinary paths keep square inflation and the escape destination must still be a class-valid interior cell. Regression
coverage uses the captured coordinates, checks nonzero ECS movement intent, and rejects intersecting/tangent sweeps.
The runtime/geometry suites passed 48 tests after this correction. A fresh Gauntlet_07 replay restored the captured player,
elite, projectile and crowd positions with fresh wave health/velocity state: the projectile left the corner and four direct
elite launches were recorded within 15 seconds. The replay was paused after observation. Captures and replay evidence are
in `Temp/elite-paused-recurrence.txt`, `Temp/elite-paused-diagnosis.txt`, `Temp/elite-corner-replay.txt`, and
`Temp/EliteCornerRegressionResults.xml`; the replay is a targeted reproduction, not a restored save of the original run.

## Elite Enemy And Elite-Gated Waves

`Elite` is appended after the four original serialized `EnemyArchetype` values. Baking maps it to the explicit
`EnemyArchetypeKind.Elite` runtime identity and adds `EnemyTier { Elite }`; neither combat nor presentation infers elite
status from prefab, asset, or object names. Elite profiles reuse `EnemySpawnSettings` for their prefab, health, ordinary
melee movement/contact behavior, and all common tuning. Their `KnockbackResponse` uses the existing `PlayerElite` tier.

`EliteEnemy.prefab` uses `Models/UltimateMonsters/Big/Yeti.fbx` through the sampled GPU-skinning path.
Its `EnemyAnimationProfile.Elite` loops `Idle` while stationary and `Walk` while moving, plays `Punch`
during the authoritative elite wind-up, restarts `HitReact` when health decreases, and gives `Death`
priority on defeat. Generated instanced materials live under `Materials/Enemies/Elite`; mesh-specific
CPA3 sample blobs, the controller, prefab, materials, and `EliteEnemySpawnSettings` reference can be rebuilt
through **Crowd Punch > Enemies > Rebuild Elite Prefab** (ENEMY-009, INFO-004).

All enemy damage continues through `DamageRequest` and the shared health resolver; `DamageApplicationSystem`
handles pre-physics requests and Wizard zones resolve their ticks before post-physics recovery. Punches, launched-body collision damage,
explosions, and launched Dashers can therefore defeat an elite normally. `EnemyLaunchTransition` is gated by `EnemyTier`:
normal targets enter the shared `Launched` lifecycle. Direct punches, launched Dasher sweeps,
and LinkedPair links can damage Elites according to COMBAT-012 without imparting movement.
The existing Elite punch and Dasher impact strength tuning feeds presentation feedback.

`EnemyHealthBarPolicy` is the per-entity presentation rule. Normal enemies retain temporary damage bars and existing
state labels. Elites use `AlwaysWhileAlive`; `EnemyHealthBarBridgeSystem` explicitly bypasses the canvas's global normal
health-bar option for that policy, publishes no normal launch-state label, and withdraws the pooled view on defeat,
respawn ineligibility, or loss of presentation eligibility.

`EnemyWaveSettings` retains `totalEnemyCount` and its weighted normal list and adds an ordered fixed-count elite list.
The baker rejects Elite profiles from the weighted pool, rejects non-Elite fixed entries, declares dependencies on the
wave, profile, and prefab assets, and flattens valid elite entries into `EnemyWaveEliteProfile`. Each wave definition stores
separate normal and elite profile ranges plus total configured elite count; runtime buffers contain no Unity object
references.

`EnemyWaveSpawnSystem` consumes the ordered elite counts before making any weighted normal selection. Failed elite safe
placement remains at the head of the queue. Elites and normals share rectangles, deterministic RNG, player clearance,
physics overlap checks, bounded retries, batch capacity, batch interval, and warning throttling; a batch may finish the
elite queue and use remaining capacity for normals.

Elites and normals both count toward the wave's initial spawn budget. Once every configured elite and normal has spawned,
the wave begins its authored activation policy: `AllEnemiesDefeated` waits for every owned enemy from the wave, while
`DurationElapsed` starts its duration immediately. Normals in an elite wave use the existing pool to replenish while at
least one same-wave elite remains non-defeated. A returning normal clears its observed defeat and restores the sequence's
undefeated/current-wave counters; once the last elite is defeated, pooled normals remain pooled and the surviving crowd
can be cleared normally (ENEMY-011). Elites never replenish.

`EnemyWaveOwnership` records sequence, wave, generation, and idempotent defeat observation. Restart
increments the generation, destroys each old wave-owned root individually so its complete prefab `LinkedEntityGroup` is
removed safely, clears spawn/defeat counts and elite cursors, restores the
initial seed, and re-enters initialization so the first-wave delay is applied again. Legacy random and authored enemies
retain their existing in-place restart and pooling behavior.

## Dasher Enemy Archetype

`EnemySpawnSettings.Archetype` can select `Dasher`. The existing enemy prefab is instantiated as a variant with
`DasherSettings`, `DasherState`, and a per-action `DasherHitHistory` buffer. Its explicit phases are `Positioning`,
`Preparing`, `Dashing`, and `Recovering`; the shared `EnemyLaunchState` remains authoritative for punches, launched
collision chains, recovery, defeat, and pooling. A punch or defeat therefore interrupts every Dasher phase, and pooling
resets both state and hit history.

The decision system maintains an authored distance band and evaluates the configured corridor policy only when entering
preparation. Preparation faces the live player and either stops immediately or brakes using normal movement. The Dasher
remains in preparation through the physics step that exhausts the telegraph timer, so a qualifying launched-enemy hit can
still interrupt it (COMBAT-012, ENEMY-007). If preparation continues, the next decision step resamples and locks the dash
direction. Dash movement writes the locked horizontal velocity until maximum travel.
After a static-obstacle collision, `DasherObstacleRedirectSystem` adopts the solver's horizontal result as the new locked
direction and restores authored dash speed; a stopped head-on result reflects the incoming direction so the body leaves
the contact instead of remaining embedded. Maximum distance accumulates the redirected path length rather than measuring
straight-line displacement from the start. Player hits are limited by a per-dash flag; enemy hits use a source,
target, and action-sequence history. Both use the existing player bridge, `DamageRequest`, `ExternalImpulse`, and
`EnemyLaunchTransition` pipelines.

Enemy prefab colliders bake on the dedicated `Enemy` Unity Physics category. Each Dasher receives a unique runtime collider
with package-owned cleanup data. During active dashes (including player-owned dashes)
and non-player launches,
`DasherColliderModeSystem` removes the enemy category from that collider's mask, so enemy contacts never reach the solver
and therefore cannot deflect, displace, spin, or slow the Dasher. The solid filter is restored on leaving those phases.
Static geometry stays in the collision mask and remains solver-owned.

Dash commitment also stores a yaw-only `LockedRotation`. Player punch launch stores the punch direction immediately;
other launch sources capture facing from launch velocity on their first pre-physics update. The rotation is reapplied before
and after simulation while dashing or launched, and yaw angular velocity is cleared after simulation, preventing visible
solver-induced turning without disabling static collision response.

On each new shared `LaunchSequence`, `DasherVelocityCaptureSystem` preserves the incoming launch direction but normalizes
the horizontal launch speed to the Dasher's authored `DashSpeed`. This occurs once per launch, so subsequent static-geometry
response can still slow or stop the Dasher normally.

Because solver-free enemy pairs do not emit collision events, `DasherEnemyImpactSystem` performs a swept ECS overlap from
the Dasher's pre-step position to its post-step position using the existing enemy contact radii. Confirmed solver
launches resolve first. The sweep collects paths clipped by planted shooters before processing any victims.
Earlier entry fractions win, then higher speed, chain damage, ownership, punch, depth and geometry (ENEMY-007).
The incoming velocity survives a planted rebound for hits on the approach.
An obstructed sweep stops at the blocker. An unobstructed hit on a flying Exploder
uses the same trigger precedence as solver contacts before skipping ordinary damage
and hit history for two flying bodies (ENEMY-013). The system retains per-action,
per-target deduplication for player-launched Dasher impacts and writes `DamageRequest`, `ExternalImpulse`, and
`EnemyLaunchTransition` state. Intentional dashes are ignored by this enemy-impact path, so they pass through enemies
without damage, knockback, launch state, or other gameplay effects.
The sweep also prevents fast dashes from tunnelling through gameplay impacts. When a player-launched Dasher overlaps an
unexploded explosive enemy, this same contact path queues `ExplosiveDetonationRequest` before `ExplosionResolutionSystem`;
an intentional enemy dash does not trigger that launched-body interaction.

Launched-Dasher knockback direction blends its horizontal travel direction with the horizontal direction from the Dasher
to the struck target. The authored `LaunchedImpactPositionWeight` controls the blend: `0` produces a straight-ahead push
and `1` pushes directly toward the side on which the target was struck.

Launched-Dasher impacts have independent normal-enemy, elite, and boss damage tuning. `KnockbackResponse` provides those existing
three conceptual tiers without introducing elite or boss behavior: ordinary enemies are always momentum-transparent,
while elite and boss momentum preservation is authored independently. Static geometry remains solver-owned. Grey-box
feedback uses the existing per-entity material colour and post-transform overrides: warning pulse, bright elongated
dash/launched motion streak, distinct resting silhouette, and dark recovery. This stays entirely inside ECS rendering;
the current presentation architecture has no entity-linked GameObject trail renderer.

The current implementation proves architecture and basic interactions, but several behaviors are placeholders:

- Punch detection uses a line/capsule-like distance test and independently assigns impulse, damage, and launched state. Enemy collision damage is also independently thresholded rather than inferred from propagation.
- Player movement and dash are transform-driven (PLAYER-002). `PlayerController` submits each intended horizontal displacement through `PlayerEcsBridge`. `PlayerObstacleCollisionSystem` resolves it once per rendered frame before the fixed-step group, using the latest built physics world. The controller applies the result before the camera follows it. The resolver clears horizontal overlaps with solid geometry, then sphere-casts the configured radius and removes inward motion at each blocking face. Tangent and separating contacts leave the rest of the sweep available to find another face, including at perimeter joins. The resolver holds movement while a pending physics rebuild makes the previous world unsafe to query. The player MonoBehaviour owns the transform and receives only the corrected position through the bridge.
- Dash punches start immediately through the ordinary punch pipeline, use the same tuning as standing punches, and do not alter committed dash movement (PLAYER-005). Matching results select the separate hit/miss cooldown (PLAYER-009).
- A launched enemy, including a zero-health enemy with deferred defeat, can propagate launched state to and independently damage an active or recovering enemy when Unity Physics reports solver-estimated contact impulse above the respective authored thresholds. Unity Physics supplies the transferred velocity; gameplay may rotate newly propagated horizontal velocity toward the smallest-angle eligible target inside the configured correction radius without changing its magnitude or vertical component. One source launch damages each target at most once but may damage multiple targets. Defeated enemies and launched-versus-launched pairs are ineligible. The final effect grammar remains unresolved.
- Enemy chasing and contact damage exist as prototype behavior.
- A player health bar exists. Living damaged normals may display temporary health per INFO-001; body presentation communicates normal launch/recovery state. Elites retain persistent health bars.
- Ten compact gauntlets are authored through the additive lifecycle, replacing the original four encounters. Exact normal compositions, finite timed overlap, and cumulative clear gates bound active populations to 30. Gauntlets 7 and 10 contain one replenishing elite each. The complete boss-ended MVP run remains unfinished.

Do not preserve these details merely because they exist. Preserve the ownership boundary and system timing while evolving behavior toward accepted GDD rules.

## Packages Relevant To Runtime Architecture

- Unity Entities feature set (`com.unity.feature.ecs` 1.0.0)
- Input System 1.18.0
- Universal Render Pipeline 17.3.0
- Unity 6 built-in physics modules plus Unity Physics supplied through the ECS feature set

Package versions in `Packages/manifest.json` and `packages-lock.json` remain the source of truth.

## Player Punch Cooldown Confirmation

Player punch containment uses a horizontal rectangle defined by the authored range and radius: forward distance from
zero to range, and lateral distance up to radius. Height is checked independently against radius, so shorter enemies
do not lose horizontal reach. Detection, aim-assist membership, and trajectory preview all use `PunchResolution.Contains`
with the player-punch cause (PLAYER-003). Elite punches retain their circular cross-section.

For DS-02 and COMBAT-004, all three paths run `DirectPunchCover` on in-range direct body candidates.
It queries solid physics geometry, ignoring crowd bodies and triggers. When the center is hidden,
it samples the actual target collider for contact inside the punch footprint. A fully obstructed
body receives no impulse, damage, or contact approach. If no body or orb connects, detection can
use the existing block feedback at the cover. Objective hits and secondary impacts retain their
own resolution rules.

`PunchDetectionSystem` records resolution and whether any `PunchResolution.TryApply` call succeeded on the existing
`PunchRequest`, then disables the request. `PresentationBridgeSystem` reads that result through the non-enableable
`PlayerSnapshot` singleton and sends the request sequence and hit flag through `PlayerEcsBridge.PunchResolved`.
This result is delivered even when there are no enemies or trajectory preview is disabled. `PlayerPunch` waits for its
matching result before accepting another request and selects the configured hit or miss duration (PLAYER-009).
`PunchTrajectoryPreview` uses that same readiness gate to hide the dotted path, endpoint
and impact accents until a punch can start (INFO-005, PLAYER-008, CHICKEN-003).
For blocked armor, boss body, or barricade punches,
`PunchRequest` carries a single contact for `PresentationBridgeSystem` to relay as
`PunchBlocked` through the existing impact channel (ENEMY-014, BARRICADE-004, COMBAT-008).
Boss bodies use their capsule colliders or the Wraith's existing box overlap and share the
Armored sound and body-contact acknowledgement.
Successful launches, projectile redirects and the dedicated shell response take
priority over that accent. The comic impact pool renders it without damage feedback.
The shared settings retain the existing 1.25-second hit cooldown and add `MissCooldown` at 0.25 seconds; zero disables
the chosen outcome's cooldown. `activeCooldownDuration` normalizes progress for that particular recovery, so hand
feedback and contact-to-ready animation follow the same clock. One `CooldownStarted` event is raised per nonzero
acknowledged cooldown; duplicate results cannot restart it. A multi-target hit starts one hit cooldown. Resetting
clears the cooldown clock; resetting or disabling the punch clears its pending state, so stale
results cannot apply cooldown to a later request. Enemy detection remains ECS-owned and Burst-compatible.

## Deliberate Shot Experiment (2026-09-06)

See [design diagnosis, alternatives, tuning and playtest protocol](../Design/DeliberateShotsIteration.md).
The GDD remains the accepted baseline; this document records the implemented experiment.

- `EnemyContactDamageSettings.AttemptWindUpDuration` is authored in the existing spawn profile. Baseline
  `EnemyContactAttemptState` now also owns `IsWindingUp` and `CommittedDirection`. `EnemyContactCommitment`
  handles prepare/commit/cancel/cadence without physics or presentation writes. `EnemyChaseSystem` emits
  zero intent during preparation and direction-committed intent during the finite attempt. Committed
  attempts retain a pressure slot until they finish; otherwise the closest eligible enemies receive it.
  Launch/recovery interrupts the attempt; pooled reset uses the existing whole-state reset.
  Elite staging and corridor-clearance overrides also cancel contact commitment so body warnings match actual intent.
  Setting wind-up to zero selects the previous immediate pursuit behavior. Explosive, ranged, Dasher
  and elite overrides retain their ownership and timing.
- `EnemyVisualBaker : Baker<MeshRenderer>` discovers an `EnemyAuthoring` ancestor through dependency-aware
  baker access. It adds `EnemyVisualOwner` and a URP color override to its **own** renderer entity. A parent
  baker must not add components to a child's primary entity. Owner references remap during prefab
  instantiation, so both ordinary root meshes and the elite child mesh follow their correct gameplay entity.
- `EnemyReadabilitySystem` is a Burst-compatible parallel presentation job over those renderers, with
  read-only gameplay lookups. It writes body color only. Existing Dasher presentation still owns its
  specialized color and shape. Ranged/explosive silhouettes are set once in spawn initialization using
  `PostTransformMatrix`; physics collider geometry is unchanged. No per-enemy GameObject is added.
- The health bridge now publishes normal bars only for living recently damaged enemies. It does not
  publish normal launch/recovery labels. Elite health policy remains always-visible while alive.
- `PunchResolution` now clears linear/angular velocity before all eligible **normal player launches**,
  including Active and Recovering bodies, so incoming momentum cannot skew the previewed direction
  (PLAYER-004, COMBAT-014). This intentionally revises the prior Active first-punch momentum rule;
  Elite impact response follows COMBAT-012.
  The punch pipeline, cooldown acknowledgement, bridge data and physics phase ordering are unchanged.
  Arrowheads are local preview presentation only. Authored assist is 18 m / 12 degrees;
  propagation correction and homing are disabled by their existing zero settings. The collision system
  avoids allocating a full correction-candidate snapshot when correction is disabled.
- The shared authored impulse damage curve now caps at three times originating damage, including
  player impacts. This improves durable-target payoff without a separate scoring or reward system.
  Gauntlet 4 supplies 48 mixed normals plus one replenishing elite. Gauntlet 3's 200-enemy wave is unchanged.

## Verification Constraints

The ten-gauntlet content uses 39 inspector-editable wave assets under
`Data/Settings/Waves/Progression`, unchanged enemy profiles, and one existing wave sequence per
SubScene. No spawning schema was added. Every recovery break and final wave uses cumulative
clear; timed activation only assembles finite cohorts inside a stage. Elite cohorts drain
before the next stage. See [the progression and validation record](../Design/TenGauntletProgression.md).

`GauntletProgressionBuilder` is an explicit Editor authoring recipe, not a runtime loader.
Rebuilding replaces generated content, so ordinary tuning should edit the saved wave assets
and scenes. Floor MeshColliders use convex baking, producing one solid hull rather than
triangle-mesh collision edges that can deflect grounded enemies inside the court
(VISION-004, COMBAT-018). Floor outlines and heights are unchanged. Low perimeter rails bake into Unity Physics; rail collision
faces extend above the visible mesh to intersect the elevated hybrid player sphere cast.
Movement bounds are inset from the perimeter and defeat bounds permit limited launch travel
outside the court before terminal defeat. There are no internal navigation obstacles. A
non-colliding presentation backdrop below each floor occludes pooled bodies that would
otherwise be visible beneath compact courts from the orbit camera.

Four lifecycle corrections support the sequence without changing enemy profiles or attacks:
`GameRestartSystem` destroys independent fired `RangedProjectile` roots and linked children on
restart; `EliteWaveReplenishmentSystem` also checks the ownership record's terminal
`DefeatCounted` flag, because pooling restores an elite's launch phase to Active for generic
pool bookkeeping. A pooled defeated elite must not re-enable its normal cohort (ENEMY-011).
`EnemyWaveDefeatCountSystem` explicitly runs after `OutOfBoundsSystem` and also counts
enabled pooling requests, including normals that leave defeat bounds while replenishment is
enabled and therefore bypass terminal launch state. The normal respawn path already reverses
that ownership count on return. An out-of-bounds pooled normal now permits completion if its
elite dies before it returns, instead of leaving a permanently positive undefeated count.
The respawn system also reads current wave counts before honoring an elite-wave respawn due
on the same step as the last lethal hit (LOOP-006).

`GamePrePhysicsGroup` observes `GameRestartRegistry.Sequence` and a rebuild request from
`GameRestartSystem` after actual cleanup. Either skips one gameplay fixed-step update so the
following `PhysicsSystemGroup` rebuilds its collision world before pre-physics queries resume.
Those queries otherwise read the previous step's world, which may reference collider blobs
released by additive teardown or pooled-Dasher cleanup. This is a restart-only warmup;
ordinary system order and combat/physics tuning are unchanged. The cleanup notification is
needed because the new SubScene's `MatchState` can become available after the Mono request.

`GauntletProgressionTests` checks authored references, geometry, bounded compositions, and
isolated ECS lifecycle regressions. `GauntletSequenceSmokeCheck` is an explicit Editor-only
probe that keeps an idle player alive and injects `DamageRequest` to clear stages. Its logs
and gameplay-camera captures go to `Temp/GauntletValidation`; it does not measure player
skill, intended clear times, or balance.

- Unity compilation, baking, scene wiring, and play-mode behavior are the final verification sources.
- A generated `Assembly-CSharp.csproj` may be stale until Unity refreshes assets.
- Physics changes require checking representative crowd density and profiling, not only single-enemy correctness.
- Changes to bridge fields, component ownership, system order, scenes, or package boundaries must update this document.

## Player Hit Reaction

GameBootstrap adds PlayerHitAnimation to the player root instead of renderer blinking.
It listens to PlayerHealth.DamageAccepted and triggers the masked Hit Reaction Animator
layer above the punch layer. Hit To Body plays once in place, with a short entry/exit blend.
The component releases the layer weight to zero after playback and on disable, so locomotion
and the current punch pose resume. Punch spine yaw fades out with reaction weight and returns
afterward. Rejected invulnerable hits do not restart the clip. Damage, invincibility duration,
movement, and punch eligibility remain unchanged (PLAYER-002, PLAYER-005, PLAYER-009).
An accepted PlayerPunch.PunchStarted immediately cancels the hit reaction, clears its pending trigger, and sets its layer weight to zero so the punch pose and yaw regain priority. Cooldown-rejected punch input does not interrupt the reaction (PLAYER-005, PLAYER-009).


## Combat Feedback Pass (2026-09-12)

This presentation pass reinforces VISION-004/005, COMBAT-001/003/012 and INFO-004.
It changes no attack eligibility, damage, launch impulse, targeting, dash movement, enemy
archetype, or wave configuration. OQ-001 (target hardware/performance), OQ-015 and OQ-016
remain open; the restrained defaults are tunable presentation choices, not new gameplay rules.
No audio, HUD, decals, bloom or third-party dependencies were added.

### Event ownership and ordering

- For INFO-004 and VISION-005, `CombatFeedbackBridgeSystem` observes a launched body's transition
  into recovery and its first rendered defeat phase, including a defeat that already has a respawn
  request. Both share the incidental contact budget. The comic impact mesh draws low landing
  puffs and rising knockout stars. The score tally receives its points independently through
  `LevelScoreBridgeSystem` (SCORE-001).

- `EnemyBaker` adds `EnemyImpactFeedback`, a fixed-size strongest-pending mailbox per enemy.
  `PunchResolution` records only successful applications. `EnemyLaunchCollisionSystem`
  records eligible launched-body contacts and launched-body/world contacts using the existing
  collision stream. `DasherEnemyImpactSystem` records its existing deduplicated swept hits.
  These producers write data only; they never reference UnityEngine presentation objects.
- For PILLAR-002, TRACK-002/004, BARRICADE-004 and COVER-001/003, the verified object sweeps
  record a contact point on the source's presentation component before a collider can be
  disabled or the body can rebound. A separate pending slot preserves a same-frame punch.
  The bridge shares the frame budget with crowd impacts. Interactive hits reuse the crowd
  particles and comic mesh, and can finish drawing during level clear.
- `ImpactVelocityCaptureSystem` runs last in GamePrePhysicsGroup and records pre-solver
  velocity. Ordinary collision strength uses relative speed along the contact normal and
  solver-estimated impulse. When momentum is received and transferred within the same physics
  step, impulse times source inverse mass supplies a transferred delta-velocity estimate.
  World impacts use incoming normal speed. Dasher hits use preserved launch velocity.
- `EnemyLaunchState.FeedbackChainDepth` starts at one for player launches, increments from
  the source on ordinary and Dasher propagation, and is capped at 64. A re-punch begins a
  new depth-one chain. This is presentation metadata, independent of damage and existing
  PropagatedLaunchCount. Only player-owned depth escalates presentation.
- `CombatFeedbackBridgeSystem` runs in GamePresentationGroup after the existing punch result
  bridge, before the final visual composition. It consumes pending mailboxes, filters weak
  contacts, starts short visual envelopes, and publishes bounded `CombatFeedbackMessage`
  values through `PlayerEcsBridge`. It also sends bounded launched-trail samples. Mono receives
  opaque visual keys and launch sequences, never enemy Entities or an EntityManager.
- `EnemyImpactVisualSystem` runs after role colors, Dasher shape and enemy animation. It
  composes flash with their current color and applies direction-based deformation to renderer
  LocalToWorld only. Each renderer caches its current undeformed matrix and last output;
  every deformation is rebuilt from that baseline. LocalTransform, authored scale,
  PostTransformMatrix, physics collider geometry and sampled skin matrices remain untouched.
  Both MeshRenderer baking and additional skinned render entities receive this state.
  The old hardcoded health-bar-timer flash was removed so there is one enemy impact flash.

### Scene presentation and configuration

Bootstrap's GameBootstrap references
`Assets/CrowdPunch/Resources/CombatFeedbackSettings.asset` and automatically installs
`FeedbackTimeController` and `CombatFeedback` on the bootstrap object. The latter uses
existing PunchResolved, DamageAccepted, DashStarted/Ended and PunchStateReset events.
It prewarms `ImpactParticlePool` (eight instances per effect by default) and
`LaunchedTrailPool` (48 short TrailRenderers by default), attaches `CombatCameraFeedback`
to the main camera, and prepares `PlayerDamageFlash`. No manual scene plumbing is required.
Missing particle prefab references deliberately select built-in placeholders using the
included Resources shader. Optional custom prefabs should be finite particle bursts.

All effect tuning except punch-pose timing lives on CombatFeedbackSettings:

| Inspector group | Controls |
| --- | --- |
| Time | Punch freeze (45 ms), exceptional depth (4), enabled toggle, scale (0.22), duration (95 ms), 1.5 s retrigger interval |
| Impact significance | Speed range (2-16 m/s), impulse minimum (1.5), environment minimum normal speed (4 m/s), contact interval (120 ms), single-hit ceiling and capped chain gain |
| Camera | Punch/damage/collision/exceptional directional kick, shake, decay, maximum displacement, significance threshold, collision interval and distance falloff |
| Particles | Seven optional effect prefabs, pool capacity, per-frame impact budget (8), scale range, placeholder count, dash emission interval |
| Launched trails | Capacity, minimum speed, 140 ms length in time, width and color |
| Visual-only enemy deformation / flash | Squash amount/duration/threshold, flash duration and distinct enemy/player strength/color |
| Dash camera | FOV delta (5.5 degrees) and transition time (75 ms) |

Base speed intensity is normalized over the configured speed range. A single-impact ceiling
(default 0.7) leaves room for chains: multiply by `min(maximumChainMultiplier,
1 + max(0, depth - 1) * chainGainPerDepth)` and clamp the result to [0,1]. Strong standalone,
small-chain and exceptional events therefore remain distinguishable even at high speeds.
The impulse minimum independently rejects insignificant solver contacts. Feedback cooldowns
apply only to accepted presentation impacts; weak floor contacts do not suppress later hits.

Ordinary collisions use solver average contact positions. Punches use the struck enemy's
position because the existing volume attack has no fist contact manifold; Dasher swept
contacts use the midpoint of the overlapping bodies. Player damage estimates contact from
player radius and accepted push direction, falling back to facing when no direction exists.
These approximations do not change hit geometry or manufacture gameplay collision data.

### Restoration and readability

Punch freeze is driven once by the existing hit-confirmed PunchResolved event (PLAYER-009),
not by input or per-target particles. `PlayerPunchAnimation.ConfirmContactPose` evaluates
its existing time-parameter Animator layer at the configurable contact frame before freezing.
The existing animation component exposes strike speed, follow-through speed, contact frame
and a confirmation-pose toggle. Fist/arm bone scaling was deliberately omitted because the
humanoid rig is retargeted; the existing animation/upper-body yaw system remains authoritative.

FeedbackTimeController centrally composes hit-stop, exceptional slow motion, menu pause and
additive transition gates. Hit-stop wins while active; an unexpired slow-motion window then
continues, followed by the captured baseline. Deadlines use unscaled time. Pause and transition
cancel temporary effects and never capture a transient zero scale as their resume value.
Combat hit-stop and slow motion use the normal ECS timestep. The campaign clear shot owns
its separate cadence adjustment. Gameplay timers and movement remain on scaled time, while
feedback restoration continues on real time. Reset, disable,
death and restart cancel temporary state. PauseMenu and GauntletSequence retain separate gates.

CameraFollow removes the previous translation before its normal follow solve and composes
new feedback afterward. Rotation is never shaken, preserving camera-forward punch aiming.
For a PLAYER-012 reposition, the player bridge reports the applied displacement so the
camera can ease its look target and follow position together. Camera Follow exposes
separate sharpness settings for ordinary follow and punch repositioning, both defaulting to 12.
FOV is baseline plus one smoothed offset, with dash end/interruption and reset restoring it.
Collision camera responses are distance attenuated and rate limited. Exceptional events require
player ownership, configured depth, sufficient strength and the global retrigger interval.

Enemy flashes reuse ECS material properties. Sidekick's player shader lacks a general body
tint: PlayerDamageFlash briefly appends one shared transparent overlay to the existing renderers
and restores their preallocated original material arrays. It does not instantiate per-body
materials. Trails and fallback particles use one shared vertex-color material. Authored particle
prefabs share a separate URP unlit alpha-blended material and soft-disc texture. Trail samples are limited
to launched bodies above minimum speed; unobserved, pooled, reused or new-launch slots clear
before release/reassignment. Particle exhaustion drops cosmetic work. The bridge allocates no
per-frame enemy arrays. Restart and pooling explicitly reset mailboxes as well as launch state.

The existing ExplosionFeedback sphere presentation now prewarms a bounded reusable pool
(default 16, configurable on that component) and clears on reset/disable/transition. Its sphere
appearance and authored explosion duration/radius are unchanged. Its shader is also reused
for the player overlay. This removes the previous instantiate/destroy cycle per explosion.


### Verification of this pass

- Runtime and Editor assemblies compile with zero errors. Existing package assembly-conflict,
  obsolete ColliderAspect and unused legacy-aspect warnings remain.
- Six EditMode regressions passed in Unity: time overlap/expiry; menu and transition ownership;
  re-punch ownership/depth reset; bounded mailbox priority/contact throttling; repeated renderer
  deformation preserving physics transforms and exact authored-scale restoration; trail release
  and capacity reuse. Tests are in `Tests/Editor/CombatFeedbackTests.cs`.
- A real six-body arranged line produced one confirmed punch, 14 impact messages, depth three,
  37 peak particles and six active trails. The successful punch reached timeScale zero and
  restored to one. An empty-volume smoke request produced no freeze or effects.
- A temporary 200-body crowd in Gauntlet 3 (created only in Play mode, without changing wave
  assets) produced a real chain reaching depth 11: 154 impact messages over four seconds,
  77 peak particles and 46 active trails. Exceptional slow motion was observed and scale
  restored to one. Particle/trail object count remained 104, the prewarmed budget. The later
  pooled explosion implementation adds a separate fixed budget of 16 existing-style spheres.
- An Editor ProfilerRecorder sample at that crowd size measured CombatFeedbackBridgeSystem
  at 0.270 ms mean and 0.333 ms maximum across 180 samples. This measures the bridge in this
  local Editor run, not total rendering/physics cost, standalone-build performance or a
  supported hardware target. OQ-001 remains unresolved. A gameplay-camera capture was inspected
  at `Temp/CombatFeedback-chain.png` for crowd visibility; it is not a final-art approval.
- Real Input System dash presses, including an early disable/interruption followed by a second
  dash, produced two starts/two ends. FOV peaked at 62.837 degrees from a 60-degree baseline and
  restored to 60.00006 degrees. Player hit overlays appeared on the model and all 31 inspected
  renderer material arrays restored. Background crowd attacks continued during that test.
- Editor script-reload testing exposed managed-pool loss and camera destruction-order hazards.
  Pools now reconstruct when Unity retains scene references across reload, and teardown checks
  Unity object validity before touching the camera. These are presentation lifecycle fixes.

No manual Unity Editor setup is required for Bootstrap or the shipped gauntlets. The seven
particle slots now reference authored prefabs in `Assets/CrowdPunch/Prefabs/Feedback`.
Punch phase controls live on the existing PlayerPunchAnimation component on the player model;
they preserve PLAYER-005/009 gameplay timing and do not require rig changes.

- Final lifecycle verification after the fixes: a script reload retained exactly 56 particle
  systems and 48 trails with settings rebound and timeScale one. Repeated explosion requests
  used the same 16 spheres and all expired. Reset left zero trail vertices/emitting slots,
  timeScale one and FOV exactly 60 degrees. Play mode was stopped and the temporary stress
  crowd was discarded. The pre-existing Synty downloader/disabled Animator Editor warnings
  are unrelated to feedback gameplay.


### Authored combat particles

`CombatFeedbackSettings.asset` assigns PunchImpact, EnemyImpact, PlayerDamage,
EnvironmentImpact, DashStart, DashMovement and DashEnd. Each prefab has a directional
fleck burst and a soft-wisp child, sharing `Materials/Feedback/CombatParticles.mat` and
`ParticleSoftDisc.asset`. Warm punch flecks, pale enemy impacts, coral damage and tan dust
distinguish event types; pale cyan dash effects stay short. This supports VISION-004/005
and INFO-004 without changing damage, launch, dash or chain rules.

The existing ImpactParticlePool instantiates eight copies per effect (56 roots, 112 particle
systems). Each activation emits 5-11 particles, with a maximum authored lifetime of 0.32
seconds. No looping emission, collision modules, lights, shadows or per-instance materials
are used. World-space simulation preserves emitted particles during movement, and hierarchy
scaling retains the existing impact-intensity control. All systems use AlwaysSimulate so
offscreen effects expire and release their pool slots.

Tune burst count, lifetime, color, shape and size on each prefab's root and SoftWisps child.
Global scale, pool size and impact limits remain on CombatFeedbackSettings. No scene edits
or additional runtime components are required.

Verification: all seven authored burst counts, particle expiry, replay and recursive clear
passed in Unity. A rendered preview was inspected at `Temp/CombatParticlePrefabs.png`.
Live bridge requests activated seven pool slots, all expired within one second, then all
seven replayed with the same 112 systems. Reset left zero live systems. The existing Synty
Sidekick downloader Editor-window error remains unrelated to these assets.


### Cartoon feedback tuning (2026-09-14)

The user's requested exaggeration strengthens silhouette changes and directional bursts
while preserving VISION-004/005, INFO-004 and PLAYER-005/009. This is presentation tuning,
not a resolution of the broader art/camera questions OQ-015/016.

- Punch freeze is 45 ms; exceptional chains use 95 ms at scale 0.22, still gated at depth
  four and by the existing 1.5-second retrigger interval.
- Punch/damage/collision/exceptional kick strengths are 0.17/0.28/0.085/0.22 metres.
  Displacement is capped at 0.34 metres, with 100 ms decay and no camera rotation.
  Collision impulses remain strength/distance gated, now spaced at least 220 ms apart.
- Squash rises from 0.13 to 0.27 with 160 ms recovery; hit flashes last 65 ms and have
  maximum strength 0.9. Existing velocity/intensity multipliers still temper ordinary hits.
- Launched trails are 0.24 metres wide before velocity scaling, with alpha 0.58 and only
  140 ms history. The minimum speed rises to 4 m/s to exclude sluggish bodies.
- All seven particle prefabs have larger, more saturated flecks, slightly longer finite
  bursts and restrained low-alpha wisps. Global scale is 0.7-1.45. Particle count remains
  5-11 per event; the bridge emits at most eight effects per frame instead of twelve.
  Dash movement emits at 55 ms intervals; pool capacity and shared materials are unchanged.
- Chain gain rises to 0.18 per depth, capped at 1.8, retaining the single-impact ceiling
  of 0.7. Strong singles, short chains and exceptional chains remain distinct.
- This feedback pass set strike speed 1.85 and follow-through speed 0.85. The subsequent
  2026-10-21 player appearance pass replaces its old +50/-42 torso yaw and clip poses as
  described in the player presentation section above. Dash FOV remains baseline plus
  5.5 degrees with 75 ms smoothing.

Configuration lives in CombatFeedbackSettings.asset, the seven Feedback prefabs, and
PlayerModel's PlayerPunchAnimation. Script defaults match the new central tuning.
Build passed with zero errors and existing package/legacy warnings. All six existing
feedback regressions passed in Unity. Particle preview and a gameplay-camera saturation
capture were inspected. Sending 140 presentation requests filled the fixed 56 root slots
without increasing the 112 particle systems; all expired and reset cleared every system.
Overlapping configured hit-stop/slow motion restored timeScale to one. This saturation
check verifies presentation capacity, not a new whole-crowd performance benchmark.
Real Input System dash verification produced two starts/two ends, including an early disable/interruption. FOV peaked at 65.37495 degrees and restored exactly to the 60-degree baseline. Play mode was stopped without saving temporary scene state.

## Static Obstacles And Navigation

When an active body has no terrain anchor after physics contact, `GroundHazardNavigationSystem` now uses the same
actual-radius swept escape check as terrain navigation and checks the complete ingress segment against active hazards
(COMBAT-017, GROUND-005). It cancels stale hazard routes and requests slow movement toward the clear interior cell.
It does not send that escape through class-inflated `Safe`, which would reject the outside-margin starting point and
cancel valid terrain escape whenever any active hazard exists in the arena. Hazard-intersecting escapes still wait.
Verification on 2026-10-11 used three captured Campaign_28 positions along the obstacle spanning (-15,-11)..(-9,19).
Terrain navigation requested 1.5 m/s at each position before the old hazard overlay reduced it to zero. The updated
navigation/hazard/elite suites passed 56 cases in the Editor. In a two-second Campaign_28 physics replay, all three
remained Active, moved roughly 10-11m and regained valid anchors. Temporary enemy health protection isolated movement
from hazard defeat and was restored afterward; this was not a balance test. Evidence is in
`Temp/obstacle-stuck-diagnosis.txt`, `Temp/obstacle-fix-regressions.txt` and `Temp/obstacle-fix-replay.txt`.

The dedicated validation arena adds baked rectangular solids, class-based clearance and reachable regions, explicit tactical intent, a shared budgeted A* scheduler, and optional editor diagnostics. The original ten-level progression is unchanged. See [Navigation ownership, settings, and system order](Navigation.md) and [performed validation and profiling](../Validation/NavigationValidation.md). Projectile cover, explosion occlusion, and terrain-aware homing are not introduced: existing projectiles pass static solids, explosions remain radial, and launched-body homing may select an obstructed target while physical wall collision remains active.

Navigation participation anchors now default to the clearance-valid spacing-bounds centre (or nearest valid cell), with an optional explicit override for disconnected layouts. See [anchor selection](Navigation.md#spawning-and-lifecycle). This is baked configuration, not a per-frame search.

Campaign level 41 includes its diagonal perimeter colliders in the baked navigation grid (LOOP-002, COMBAT-017). The wall-aligned footprints participate in spawn reachability, route clearance, and navigation escape checks. See [perimeter authoring](Navigation.md#authoring-and-data-ownership).


## Mushroom Shooter and Gauntlet_33 (MUSHROOM-001..004)

The Mushroom Shooter has a distinct spawn archetype. It shares the Ranged distance band,
attack lifecycle, and common damage settings. `MushroomShooterPositioningSystem` overrides
the ordinary ranged intent while cover blocks the player, finding a reachable angle near
the preferred distance. Navigation resolves the path and enemy movement owns velocity.

`MushroomShooterAttackSystem` runs after Physics, body collisions, and explosion resolution
so that a launch on the release step still cancels the wind-up. The cooldown only advances
while the Shooter is active. The Enemy baker stores the prefab's `ShotSource` in owner
space. The system commits the muzzle origin and direction at warning onset. The
shared ranged wind-up duration drives both the single-phase warning and the
release animation. A sphere sweep updates the warning length against moving
cover. The normal beam begins at the committed origin on the authored release frame.

`PunchResolution` and `EnemyLaunchCollisionSystem` write launch origin, direction, and
punch credit and launch identity into the Shooter's `MushroomBeamImpact` buffer on accepted player launches.
`MushroomShooterAttackSystem` drains those events into player-owned beam entities, using
the muzzle offset oriented along the launch direction at impact. Each beam follows
the baked muzzle on the live transform while its launch identity matches. When the
Shooter recovers, is relaunched, or is pooled, the beam detaches and finishes from
the last tracked muzzle position. The original launch direction centers the sweep.

Fire In Place On Hit is off by default. When enabled, punch resolution and
launched-body contacts queue a fixed-origin impact beam instead of launching
the Shooter. Ordinary solver contacts use `MushroomBodyHit` to record one
reaction per incoming launch. Swept Dasher contacts use their existing hit
history. Only the strongest pending impact becomes a planted beam. Both planted
shooters compare contact impulse for launched bodies and punch impulse for direct
hits. The first registered impact wins ties. The ranged attack state holds movement
during the sweep, cancels hostile firing, and starts cooldown when the sweep finishes.
The beam resolves
its muzzle around the planted pivot and sends its direction to Enemy Facing.
Damage resolution defers a lethal hit until the planted Shooter finishes turning.
The contact Jacobian shields the planted Shooter against launch impulse. Solver
contacts, authoritative path contacts, and Dasher sweeps use the same planar
reflection and player avoidance rule.
The punch preview draws both planted shooters' centerline through the crowd to the
physical floor edge, with the baked arena bounds as the fallback. It uses the same
unassisted punch direction as the emitted beam and does not commit a body path.

`MushroomBeamSystem` clips each beam against solid cover before testing damage along
its length. Hostile beams hit only the player and end early when their emitter is
launched or removed. Player-owned beams pierce eligible enemies and use the shared
projectile hit history to deduplicate damage per enemy lifetime. When player-owned attack
damage is enabled, these beams use the hostile beam's player damage, cover and one-hit rule.
For MUSHROOM-003 each player beam rebuilds its set of already damaged entities from
current lifetime matches once per tick. The collector finds nearest cover per ray
and the damage pass sorts remaining candidates by fraction and entity index.
The player beam samples the arc and muzzle movement between physics steps, clips each sample at cover, and publishes
the current ray for presentation. Wave-clear results wait for outstanding launch beams.
Both resolve in
post-physics, expire after the configured hold, and clean up on restart or arena
unload. `ProjectileVisualBridgeSystem` copies the resolved endpoints and ownership to the
Mushroom presentation mesh. It draws the warning as one translucent violet strip.
Active beams use the player projectile tint or the normal beam's authored violet, with a bright core and a feathered glow.
Two depth-tested crossed quads per beam bound the glow to the resolved endpoint and radius.
Reduced Effects dims the glow and keeps the beam readable (MUSHROOM-001..003, VISION-005/006).
Each confirmed enemy damage contact sends a short ownership-tinted spark through
the combat feedback pool and plays the existing beam impact sound. Cover and
player contacts use the projectile burst pool.

Lethal projectiles and launched bodies record a defeat animation request in `EnemyDamageState`.
`DefeatedEnemyLifecycleSystem` reserves the baked clip even for victims with no launch history.
A victim already in flight completes the usual deferred-defeat lifecycle first.
`EnemyAnimationSystem` acknowledges the final sample before `EnemyRespawnSystem` may pool the body.
Final-wave accounting can count these victims at zero health while they are still airborne.
Results open during the clear shot while the beam and defeat playback retain their own lifecycle
(LOOP-006, MUSHROOM-003, COMBAT-010/011, INFO-004).

**Crowd Punch > Levels > Build Mushroom Shooter Gauntlet 33** rebuilds the legacy encounter
and registers it for Editor Level Play. Campaign build registration remains catalog-driven.

## Armored And Gauntlet_12 (ENEMY-014/015)

Armored appends serialized archetype value 5 and stays Normal tier. EnemySpawnSettings owns
three armor timing/recoil values; shared profile baking and spawn
initialization add EnemyArmorSettings, EnemyArmor and ArmorHitHistory only to this archetype.
Recovery leaves armor alone. Pooling and restart reset it; wave reload destroys old owned roots.
Armored never publishes an individual health bar or armor indicator. Equipment visibility
communicates stage count through the sampled presentation path described above.
GameBootstrap keeps Canvas ownership; MonoBehaviour UI does not query enemy entities.

ArmorHitResolution is shared by solver body impacts, swept launched-Dasher impacts and explosions.
For solver body hits (ENEMY-014), the absorbed hit keeps its normal recoil unless another new,
meaningful contact at the same propagation depth ties it. Equal-mass sources tie within 0.001 m/s
of the absorbed hit's incoming normal speed. When neither has closing motion above 0.01 m/s,
use solver impulses within 0.001 instead, to cover momentum transferred during the step.
Ties combine planar incoming contact normals. An old receipt, a previously protected target,
a different propagation depth or a later step cannot redirect that recoil.
For both player contact and shield recoil, ContactPushDirection normalizes the sum of unit directions
and applies the authored magnitude once. A sum of length 0.0001 or less uses a contributing direction
with the largest X, then Z, then Y. Opposite hits therefore retain full pressure without adding speeds.
Per-target history stores source entity and launch sequence, sharing identity between an explosive
body and its blast. A protected contact is consumed so sustained contact cannot become a late hit.
History cleanup follows current source launches, retaining exploded sources until pooling/reset.
It does not accumulate across source lifetimes. Two accepted shield hits write a modest planar recoil and a
stagger deadline; chase and movement both honor the deadline. The second hit removes the last shield
without launching or damaging health. Subsequent eligible hits use the existing source-specific launch
and damage pipeline. DamageApplicationSystem blocks health damage through the post-hit protection window.
Player punch detection reports connection separately from PunchResolution's gameplay result.
Preview filters protected sources; assist/homing candidate eligibility deliberately retains them.
Elite selection, stale/area punch resolution and direct boss scattering reject protected targets.

EnemyChaseSystem uses its existing local-separation neighborhood and writes direct player pursuit
for Armored without allocating pressure slots. Navigation remains the path owner. Armored uses
MoveSpeed * ChargeSpeedMultiplier; stagger never lets normal movement overwrite recoil velocity.
EnemyArmoredPrefabBuilder generates the supplied Goblin Trooper Armored visual, authored
animations and directional jog legs. The GoblinArmored profile suppresses procedural tint,
flash, shake and scaling. Helmet 05 falls and blinks after the first armor reduction;
Shield 01 after the second, before each disappears. See the Goblin Trooper Armored
presentation section above.

Wave settings optionally reference a Baseline armoredAmmunitionProfile. Its baked profile is used
only after the wave's original pending spawn queue drains. ArmoredAmmunitionSupply checks owned
current-generation bodies at most four times per second and uses the wave's existing ranges,
physics clearance, player distance and navigation checks. One supplemental root replaces the previous
counted supplemental root, keeping live allocation bounded. Each addition increments cumulative
undefeated count and a per-wave supplemental budget; ordinary defeat counting decrements/increments
the established counters. Wave completion includes that budget. Restart resets it. No MonoBehaviour
queries enemies and no alternate runtime spawning framework is introduced.

GauntletProgressionBuilder.BuildArmored authors only Gauntlet_12 and its two waves (1+6, then 3+12
Armored+Baseline), navigation and Bootstrap/build-list registration. Nature-kit rendering
uses the existing recipe. Rebuilding the original ten or boss preserves later sequence entries.
Default armor tuning: 0.30 s stagger, 3 m/s planar recoil, 0.25 s hit protection.
Authored animation, textured Full Cel materials and removable equipment communicate armor state.

Scene, physics, regression and crowd-cost evidence is recorded in [Armored validation](../Validation/Armored.md).

## Barricade And Gauntlet_13 (BARRICADE-001..005)

Gauntlet_13, "Break Through", follows the unchanged Gauntlet_12. The main scene supplies the
entry point. Its SubScene contains a 28 x 36 m court, one solid
28 x 4 x 1.2 m barricade at z=11, and a green exit at z=15. It reuses the nature environment,
existing Baseline/Explosive prefabs, wave placement and pooling. The Bootstrap selector and
build list now continue to Gauntlet_14. The authored sequence is not a decision about the
final game's total length.

`BarricadeAuthoring` and `BarricadeBaker` bake shared hit-count state, collider references,
exit geometry and tuning from `Data/Settings/BarricadeSettings.asset`. The collider is a
dedicated static Unity Physics box; changing durability never changes an enemy's archetype.
The baker owns immutable intact and zero-filter collider blobs, swapping the component's
reference on destruction instead of mutating a shared collider. No enemy health component
or health-bar presentation is attached to the barricade.

`GameSettingsBaker` copies Objective Hit Invincibility Seconds from `GameRuntimeSettings.asset`
to `ObjectiveDamageSettings` for the punch, impact and explosion systems. Gates, rotating-cover
targets, and shell/core targets share the `Barricade` damage deadline, tracked per entity and
cleared on restart. A rejected hit leaves the deadline and damage feedback sequence intact.
Shell punches blocked by armor keep their existing feedback without changing the deadline.
The resolvers continue to use separate eligibility rules for finale anchors.

Chapter One exits in Campaign 04 and 06 use static oak waygates, pennants and a
ground perimeter matching the authored completion radius. `VillageExitCueBaker`
links the ring/arrows to their gate through pure `VillageExitCue` data.
`VillageExitPresentationSystem` reads gate durability to reveal forward arrows and
pulse colour after destruction. It owns only cue transforms and colour; the existing
completion system still requires the player to reach the authored exit. The fixed
landmark participates in the chapter shadow bake; animated cues do not cast shadows.
`ChapterOneExitVisuals` refreshes the two saved exits and is used by the chapter recipe.

Chapter One gates in Campaign 04 and 06 opt into `VillageGatePiece` presentation.
`ChapterOneGateVisuals` authors segmented, jagged oak planks, reinforcing rails, bolts,
damage fractures and bounded splinter/dust meshes under the existing barricade root.
`VillageGatePieceBaker` adds only presentation data; `BarricadeVisualBaker` retains
the existing gate link and per-entity colour. `VillageGatePresentationSystem` owns
their hit recoil, staged fractures, outward chips and ballistic tumbling/fading debris.
The generic barricade visual loop excludes these pieces, while its shared impact
feedback still runs. Collision, hit counting, replenishment and exit rules are unchanged.
The pieces have no colliders, use Full Cel surfaces and remain excluded from static
lighting bakes. Restart/scene unload recreates or removes them with the SubScene.
The chapter builder reapplies the same presentation when rebuilding levels 4 and 6.

`BarricadeImpactSystem` runs last in pre-physics, after launch homing and ground constraint.
Swept AABBs cheaply reject distant bodies; remaining launches cast their actual collider
through the upcoming fixed-step displacement in the existing collision world. The closest
blocking lateral hit is authoritative, so a nearer enemy or solid is not shot through.
`BarricadeHitResolution` counts source entity + launch sequence once. Owner masks accept
Player/Enemy/Boss/unowned launches by default. Independent radial explosions also use this
resolution and the closest point on the box; an explosive impact requests the existing
explosion pipeline, sharing its identity with the blast. History expires on pooling,
destruction or a changed source launch sequence, and restart clears it.

Destroying hits swap the collider before the physics world rebuild and preserve incoming
velocity. Intact hits queue a `BarricadeRebound` buffer entry; `BarricadeReboundSystem` runs
after physics and before ordinary launch propagation and explosions. It reflects horizontal
incoming velocity at the configured multiplier, clears the homing lock, and corrects only
normal penetration if a fast discrete step tunneled through the contact plane. It does not
perform normal enemy movement. A wall broken by another body in that step cancels pending
rebounds, letting the bodies continue through. Ordinary collisions, damage, ownership and
recovery remain under their existing systems.

The existing punch detection tests overlap against the box surface and returns its existing
connection result for cooldown, with no barricade damage. The barricade is an additional
candidate for the existing persistent punch lock, propagated correction and homing. Selection
still uses target centers and the same ranges, angles, ray replacement and tie-breaking rules.
The existing initial-direction preview follows that lock; it does not predict rebound.

An optional `BarricadeCrowdSequence` link on `EnemyWaveSequenceAuthoring` requires one wave
and excludes a boss owner. Initial allocation remains `EnemyWaveSpawnSystem`; its finite
allocation never advances by kills for this objective. Spawned roots carry
`BarricadeCrowdMember`. Replenishment enables the existing `EnemyRespawnSystem` while the wall
is intact, reusing the wave's safe placement routine (currently named `BossCrowdPlacement`),
authored ranges and ownership counters. The saved wave contains 14 Baselines and 2 Explosives;
composition and the 16-root bound are editable in `CP13_01_Barricade_Crowd.asset`. Pool delay is
2 seconds after the ordinary defeat/pooling animation. Destruction stops the pending initial
queue and pending respawns; it never changes a surviving enemy's attack or health state.

`GauntletCompletionSystem` reports this objective only when durability is zero and the
available player's snapshot enters the 2 m exit radius. It ignores surviving crowd count and
uses the existing additive transition/completion registry. `GameRestartSystem` restores
durability, collider and buffers; level reload removes the wave-owned crowd as before.

`BarricadeVisualAuthoring`/baking and `BarricadePresentationSystem` own presentation-only
entities: solid plate/ribs, one then two crack rows, configurable flash and shrinking/scattering
debris. They never change the collision geometry. Impacts use the existing player presentation
bridge and particle pool, without a new HUD. Defaults are 0.85 rebound, 0.18 s flash and 0.65 s
debris. `GauntletProgressionBuilder.BuildBarricade` authors only level 13 and its assets;
rebuilding resets that level's recipe while preserving existing barricade tuning.

See [Barricade validation](../Validation/Barricade.md) for actual checks and remaining playtests.

Campaign level 13's painted foundry gate is authored by `FoundryBarrierVisuals`, also
called by the Chapter Two art recipe (BARRICADE-004/006). Its thin copper skins, blue-steel
returns, teal braces, brass rivets, irregular fracture stages and brief flecks/powder reuse
`VillageGatePieceAuthoring`/baking and `VillageGatePresentationSystem`. The 99 bounded
visual entities add no colliders or simulation responsibility. Authored landing heights
account for the existing gate collider extending below the court. The painted materials
opt into attached pigment and entity tint, with linear material color supplied by
`BarricadeVisualBaker`; other materials retain their existing color path. The baker tracks
material dependencies so palette edits rebake correctly. Gate durability, footprint,
sealed sides, exit cues and completion remain unchanged. See
[Chapter Two verification](../Verification/ChapterTwoFoundry.md).

## Rotating Cover And Gauntlet_14 (COVER-001..005)

Campaign 07 has a chapter-owned village training-machine appearance, rebuilt by
`ChapterOneRotatingTargetVisuals` and the Chapter One recipe. Three-material shutter
meshes retain the 36 existing `CoverPanelAuthoring` bindings and use `CoverGeometry`
for both their saved and runtime pose. Blue planks, brass rails/rivets, direction
accents and ivory end panels make the rotating opening visible without altering its
collider or timing. The four-faced bullseye's segmented wood, caps, paint disks and
damage splits reuse `BarricadeVisual` plus `VillageGatePiece` recoil, fracture and
debris presentation; no new simulation system is introduced. A separate static
turntable base marks the existing walking enclosure and participates in the shadow
bake. Moving shutters and damage pieces remain outside static lightmaps and do not
cast realtime shadows. Other rotating-cover encounters retain their own visuals.

Gauntlet_14, "Return to Sender", is saved after Gauntlet_13 in Bootstrap and Build Settings.
Its 34 x 34 m court surrounds a central barricade target and a 5 m radius rotating cover.
`RotatingTargetSettings.asset` supplies four required hits (covered targets clamp to at least two),
the existing ownership mask, target rebound and damage feedback. `RotatingCoverSettings.asset`
supplies a 75 degree opening, 35 degrees/second default continuous rotation, rotate/pause and
reversal modes, optional pause/acceleration on accepted hits, and a 1.0 reflection multiplier.
Settings are baked: edit assets, let Unity rebake, then reload the level. Wave composition and
placement remain in `CP14_01_Rotating_Cover_Crowd.asset` (14 Baselines, 2 Explosives).

`RotatingCoverBaker` builds one immutable compound arc collider from 36 overlapping boxes.
The ECS root rotates before the existing `BarricadeImpactSystem`. `CoverGeometry` supplies
the identical panel geometry to baking and presentation; panels explicitly request nonuniform
scale transform data. A separate stationary cylinder is query-visible to the existing player
collision bridge. Its manually owned transforms survive baking. `CoverEnclosureContactSystem`
runs between Unity Physics contact creation and Jacobian creation and disables cylinder
contacts only for `Launched` bodies. Walking/recovering bodies and the player remain blocked;
ordinary enemy-enemy contacts and the shield/target colliders are unaffected. Navigation bakes
a conservative square footprint around the enclosure through the existing grid baker, so walking
routes and safe wave placement do not enter it. The low plinth marks the walking exclusion.

Authoritative-path integration correction (2026-11-02, COVER-001/003/004):
LaunchImpactPrediction.CastStep removes the CoverEnclosure cylinder from flight
queries, and AuthoritativeLaunchMotorSystem ignores it in live obstruction checks,
matching CoverEnclosureContactSystem's solver policy. The physical shield panels and
central target remain solid and keep their normal reflection/hit rules. This fixes
open-window shots being stopped by an invisible walking barrier. At an expected
shield hit, AuthoritativeLaunchFinishSystem releases the saved path if the actual
CoverReflection return velocity differs from the stored outgoing velocity. The
player position sampled at impact therefore retains priority when the player moves;
matching returns can continue along the saved path. Launch identity/mass restoration,
core hit deduplication, outside-blast rejection and no shield detonation remain intact.
AuthoritativeLaunchTests now constructs the full 36-panel compound, central target
and walking cylinder using the baker's geometry, rather than only a flat shield.

`BarricadeImpactSystem` includes cover bounds in its existing broadphase rejection and queries
the current cover pose directly, since the collision world available before physics contains
the previous pose. Launched sweeps ignore the stationary enclosure; nearer enemies and ordinary
solids still block shots. Shield hits queue `CoverReflection` instead of target damage or explosion.
`CoverReflectionSystem` runs after physics, before launch propagation/explosions. It corrects
normal penetration for tunneled impacts, redirects incoming planar speed toward the player
snapshot sampled for that impact step, applies the multiplier and clears homing. It preserves
launch sequence, ownership, damage history and recovery timers. No launch-distance component
was added: the user explicitly selected preserving the existing damping/momentum model.

The original target hit resolver, history, crack/flash/debris presentation and explosive request
pipeline are reused. For a covered target only, blast damage requires an eligible launched
source inside the enclosure; outside blasts cannot damage it, even with a large radius. Target
impact and explosion share source plus launch sequence and count once. Aim-assist rays ignore
cover/enclosure but otherwise retain existing target selection; fallback selection, homing and
the short direction preview still accept the intact target. No preview predicts shield motion.

`Barricade.CompleteOnDestruction` selects immediate completion for this target; Gauntlet_13
still requires its exit. The existing barricade link to wave allocation/pooling supplies bounded
replenishment using the shared boss/elite-era safe placement infrastructure. Target destruction
stops pending allocation/respawns, and completion uses the existing registry/level flow.
Restart clears pending cover reflections and restores angle, rotation timers and observed-hit
state alongside target durability/history; scene reload removes the encounter and owned crowd.

`GauntletProgressionBuilder.BuildRotatingCover` authors only Gauntlet_14 and registers it without
rewriting earlier level content. Rebuilding preserves existing target/cover tuning assets but
reapplies the wave/layout recipe. The plinth is generated from geometry settings by that recipe.
No new player control, enemy archetype, health bar, progression system or launch-range model exists.
Balance, final art and run-duration tuning remain future playtesting work. See
[Rotating cover validation](../Validation/RotatingCover.md) for measured checks and limitations.

## Shell And Gauntlet_15 (SHELL-001..006)

Gauntlet_15, "Crack the Shell", follows Gauntlet_14 in Bootstrap, selection and Build Settings.
The saved 30 x 30 m court contains one central stationary target, a navigation footprint and
four surrounding spawn regions. Initial allocation is 12 Baselines and 2 Explosives, bounded
to 14 roots by the existing wave/pool infrastructure. Earlier level content is preserved.

`ShellTargetAuthoring`/`ShellTargetBaker` add independent shell/core state to a `BarricadeAuthoring`
solid. `ShellTargetSettings.asset` owns three required explosions, five core health (the current
Baseline profile's maximum at creation), and a two-second exploder replacement delay.
Core health is independently editable; later Baseline tuning does not silently overwrite it.
`ShellSolidSettings.asset` reuses rebound, Baseline pool delay, flash and debris tuning. Its
hit count is only the solid's alive/completed flag; shell hits and core damage never pass through
the ordinary barricade hit-count resolver. Wave population and regions live in
`CP15_01_Shell_Crowd.asset`. Settings changes require rebaking/reloading as elsewhere.

The existing pre-physics swept `BarricadeImpactSystem` branches to `ShellHitResolution` for
shell targets. The same nearest-blocker cast, collision geometry, rebound queue and post-physics
penetration correction are reused. Core body damage uses `EnemyCollisionDamage.Calculate`,
with incoming normal speed divided by inverse mass estimating impact impulse against the static
target. `BarricadeHitHistory` deduplicates core impacts by entity and launch sequence. Shell-only
contacts do not spend core impact eligibility. Exploder contact still requests the ordinary
post-physics explosion pipeline. That pipeline resolves every detonation once; shell targets
receive blast damage independently of body-impact history. A single blast resolves either a shell
hit or core damage, so the breaking blast cannot leak through. The accepted shell-breaking hit
protects the exposed core for the configured window. With a zero window, a later blast in the
same step can damage the core.

`PunchDetectionSystem` reuses the solid overlap/cooldown confirmation, dispatching blocked shell
punches or normal core damage. Neither phase has enemy movement, health bars, or the enemy
launch lifecycle. The static collider remains unchanged across exposure. Core death alone marks
the shared solid destroyed and lets `GauntletCompletionSystem` report immediate completion.
Existing persistent aim selection, propagated correction, homing and short initial-direction
preview accept the same solid in both phases. No bounce prediction was added. Navigation bakes
the target footprint through `NavigationArenaBaker`; Mono player collision reads the normal ECS
collision world through its established bridge.

`BarricadeCrowdReplenishmentSystem` retains Baseline replenishment until core death.
`ShellExploderReplenishmentSystem` runs after explosions and before respawn. Once initial wave
allocation finishes, it starts a delay only when no living exploder remains, then releases both
existing pooled slots. Per-member pending flags prevent an already returned slot being issued
again while its partner waits for safe placement. Defeat animation, pooling and safe placement
remain owned by `EnemyRespawnSystem`; those can extend the visible replacement delay. Exposure
cancels pending replacements without changing survivors. No additional crowd entities are allocated.

`ShellPresentationSystem` animates shell plates and core scars through the existing visual baking
data and a `ShellVisual` marker. Shell cracks progress with explosion damage; core tint/scars
progress with health loss. Shell break scatters/shrinks the armor, revealing turquoise core geometry.
Blocked punches flash blue at low impact intensity; successful hits flash gold with the existing
environment impact particles. There are no new UI bars.

Campaign level 12 now opts into `ShellFragmentAuthoring`/`ShellFragmentBaker` and
`ShellFragmentMotion` for its painted foundry casing (SHELL-006). The bounded 134 visual
entities include breakaway enamel plates, bolts, progressive fractures, short sparks/powder,
and an eight-section blue-steel core with ceramic sockets and brass flanges.
`ShellFragmentPresentationSystem` owns their cached poses, recoil, ballistic tumble and
short cleanup animation in `GamePresentationGroup`; the legacy `ShellPresentationSystem`
excludes this optional component and still handles other shells. These pieces have no physics
or collision responsibility and read existing shell/core damage only. Restart restores poses.
`FoundryShellVisuals` rebuilds only level 12's visual children and is reused by the chapter art
recipe. Its materials opt into object-space pigment and ECS tint in `PaintedFoundry.shader`;
other painted materials retain their existing projection/color behavior. Camera cutaway stays
disabled on every shell material. The physical root, collider, health and explosion rules are
unchanged. See the level-12 shell section in
[Chapter Two verification](../Verification/ChapterTwoFoundry.md).

`GameRestartSystem` resets shell/core health, replacement timers, flash state and break time alongside
the existing collider/history reset and wave-root cleanup. Scene reload restores authored state.
`GauntletProgressionBuilder.BuildShell` rebuilds only level 15, preserving existing tuning assets
and earlier sequence entries. Balance, final geometry/art/audio and whole-game performance targets
remain future work. See [Shell validation](../Validation/Shell.md) for verification and playtests.

## Knock Into Place And Gauntlet_16 (TRACK-001..005)

Gauntlet_16 follows the shell level in Bootstrap, selection and Build Settings. Its open 32 x 34m
arena contains one orange block on a 10m rail from z=-5 to z=5, side arrows and a blue socket.
Two objective-owned wave sequences reuse the existing bounded pool: 12 Baselines begin after
two seconds and two Explosives join after ten seconds. Both replenish until physical docking.
Previous level content is unchanged. `GauntletProgressionBuilder.BuildTrack` rebuilds only level 16
and its assets; it preserves existing tuning assets and reapplies geometry/wave recipes.

`TrackObjectAuthoring`/`TrackObjectBaker` add track settings, motion state and an infinite-mass
kinematic body to the existing barricade solid. `TrackObjectSettings.asset` owns five net hits,
0.35-second slide duration, launch eligibility and optional push damage. `TrackSolidSettings.asset`
owns the existing rebound, replenishment and impact-flash tuning. The solid's one-hit flag is only
an unfinished/completed marker; impacts never decrement it. The collider remains intact after docking.

`BarricadeImpactSystem` retains its launched-body broadphase and nearest-blocker casts, including
relative sweeps against the current moving track pose. Ordinary rebound and Explosive detonation
are unchanged. `TrackObjectHitResolution` processes body sweeps by entry fraction before cart
motion. Within a fraction, or within a post-physics blast wave, signed steps net before
one clamp. Only steps changing the destination spend default receipts and earn
credit, preferring newer punch sequences. The alternate consume policy records all
eligible hits. Cancellation preserves current slide timing (TRACK-003). Impact and explosion share the existing source/launch history. `ExplosionResolutionSystem`
dispatches in-range blasts using the vector from blast origin to current object position. The
common cleanup bounds history by source lifetime/relaunch. Direct punches skip the track target
without confirming cooldown by themselves. Existing aim selection, propagated aim correction,
homing and short trajectory preview accept its barricade target data until docking.

After swept impact detection, `TrackObjectMotionSystem` writes kinematic velocity toward a smoothstep
pose. A new hit restarts easing from the actual position toward the updated destination; no hit
waits for an earlier step to finish. Unity Physics integrates the body. In post-physics,
`TrackCharacterPushSystem` resolves swept overlap for non-launched characters by testing free
side positions and then both ends against solid geometry. Ordinary enemy locomotion remains
velocity-owned; these writes are obstacle penetration corrections. Launched bodies retain the
shared rebound path. The authored track has clearance on all sides; arbitrary enclosed custom
tracks are not validated. Optional damage queues existing `DamageRequest` or player health events,
deduplicated by character across a continuous slide. `TrackPushContactSystem` preserves pre-physics
swept contact eligibility so successful solver separation cannot erase optional damage. Mid-slide
retargets preserve the damage history; stationary/cancelled motion cannot deal push damage.

Player corrections pass through `PlayerEcsBridge.ReceiveObstacleDisplacement` to `PlayerController`,
which owns the GameObject transform. The system also refreshes the ECS player snapshot for later
post-physics consumers. Neither player MonoBehaviour queries or stores enemies. `TrackObjectArrivalSystem`
then removes numerical rail drift, stops velocity, locks at the physical endpoint and marks the
shared objective complete. Existing replenishment and completion systems stop supply and report the
win without survivor cleanup. `TrackSocketPresentationSystem` colors socket pieces green on locking.

`TrackNavigationSystem` owns a runtime replacement for the immutable baked navigation grid. It adds
the current block AABB and rebuilds after a quarter-cell displacement or a movement-state change.
Moving footprints include that threshold as padding. Existing navigation detects a changed blob,
cancels stale searches and revalidates paths; safe spawn checks use the same footprint. The system
disposes only its own blobs, restores the original when the object disappears, and handles scene
unload. This intentionally bounded single-object implementation avoids changing global navigation
ownership. The system is Burst compiled; its `CrowdPunch.TrackNavigation` profiler marker includes
rebuild work. A warm Editor check at the 14-root cap measured 0.234ms mean / 0.242ms maximum
over 30 forced footprint rebuilds. Managed fallback before asynchronous Burst compilation measured
about 17ms; these are isolated rebuild timings, not whole-frame or player-build guarantees.

`GameRestartSystem` resets pose, destination, timers, velocity and push history alongside shared
hit history and crowd teardown. Scene reload restores the baked state. The three unresolved
eligibility/damage edge cases are exposed as provisional options, with defaults and alternatives
documented in `OpenQuestions.md`; no wider design question is resolved by these choices.
See [Track validation](../Validation/TrackObject.md) for evidence, limitations and playtests.

## Progressive campaign track routes (2026-10-11)

TRACK-006 updates the eight campaign track levels, leaving the legacy straight gauntlet
and level 16 introduction intact. Levels 19/26/32/39/46/54/69 now have 20/30/40/50/60/70/80m
routes made from 10m legs with alternating 90-degree turns. The 2m hit step gives 10-40 net
forward hits. Floors, enclosing walls, bounds, entry aprons, navigation participation anchors,
rail/arrows/socket visuals, crowd banks and hazard positions are authored to clear the full
route. Existing support populations, replacement policies and hazard timing are retained.
`CampaignTrackRouteBuilder` applies the upgrade in place and chapter authoring invokes the
same route recipe; asset and scene identities remain stable.

`TrackObjectAuthoring.corners` is an optional ordered Transform array. `TrackObjectBaker`
validates horizontal, finite segments and stores positions plus cumulative arc distance in
an immutable `TrackPathPoint` buffer. Empty corners bake a two-point straight path.
`TrackObject.Length` is total route distance; its original Direction is the straight fallback
and first-segment direction. `TrackPathGeometry` resolves positions, local forward/reverse
hit directions and the next corner. At a vertex, forward impacts use the outgoing tangent;
reverse impacts use the incoming tangent. Eligibility and per-launch deduplication are unchanged.

The motion, arrival, relative launched-body sweep, pre-physics push-contact and post-physics
character-displacement systems all use the same route positions. Motion caps each fixed-step
distance at the next vertex before continuing, so physics and sweeps traverse one leg at a
time. Even when easing time expires with queued hits, arrival keeps moving until the target
arc distance is physically reached; an intermediate corner cannot lock or complete the level.
Block rotation remains fixed, preserving the existing box-collision and navigation-footprint
semantics. Retry resets arc distance/target to zero against the immutable baked route. Shared
navigation ownership, hybrid bridges and system ordering are unchanged. See
[progressive track verification](../Verification/ProgressiveTracks.md).

## Progressive barricade rooms (2026-10-11)

BARRICADE-007 extends campaign levels 22/34/42/56/62/74 to 2/3/4/5/6/7 room-and-gate
segments. Level 13 retains one original gate. Each repeated segment keeps its original
40/44/44/42/44/46m length and width. BARRICADE-009 now varies earlier sectors while
preserving each final sector's original rocks, hazards and gate difficulty.
A continuous convex floor and enclosing perimeter span each complete chain; side terrain
seals every 2m gate behind its exposed front. Level 62 centers all six openings at x=0.
There is one final exit and every gate must break before reaching it can complete the level.

`CampaignBarricadeRoomBuilder` upgrades saved scenes in place and is also used by chapter
recipes. Each room owns one `EnemyWaveSequenceAuthoring` pointing to its gate and a separate
wave asset with translated spawn rectangles. The campaign now has 176 wave assets; scene
IDs and all 81 build-scene entries are stable. Only the first owner retains the shared
GroundHazardPolicyAuthoring; hazard copies reference their own room sequence. Campaign-owned
navigation settings extend bounded path capacity for the longer halls. Odd spacing-grid
width aligns cells with integer-x gate centres so normal enemy regions stay connected
through the 2m openings. Shared enemy settings and navigation budgets are unchanged.

`BarricadeRoomAuthoring`/`BarricadeRoomBaker` add pure ECS `BarricadeRoom` bounds, predecessor
entity and activation byte to the crowd owner. `BarricadeRoomActivationSystem` runs after
PlayerBridgeSystem and before EnemyWaveSpawnSystem, activating on player entry only after
the preceding gate breaks. EnemyWaveSpawnSystem skips dormant owners entirely, so their
spawn clocks start on entry. Existing wave ownership, bounded slot reuse and safe room-local
respawn placement remain in their original systems. Breaking a gate disables only its
members' replenishment; survivors remain hostile inside their original spawn room.

BARRICADE-008 uses `EnemyWaveOwnership.Sequence` to read that owner's `BarricadeRoom`.
`BarricadeRoomMovement` derives an inset movement rectangle from the activation bounds.
EnemyChaseSystem uses it for reserve distribution and surround/contact targets, drops
off-room pursuit commitments, and excludes off-room enemies from pressure-slot and
closest-exploder selection. Invalid cached global wander targets are reassigned locally.
EnemyNavigationSystem and GroundHazardNavigationSystem resolve blocked destinations
inside the same rectangle. Their bounded A* requests reject detours into another room
when starting inside; displaced bodies may route back in. EnemyMovementSystem brakes
normal steering at its edge and removes outward active velocity without writing positions.
Launched/recovering physics is unchanged, as is global movement for owners without rooms.
See [spawn-room movement verification](../Verification/BarricadeRoomMovement.md) for
the behavioral tests, baked-world observations and crowd profiling.

`CampaignBarricadeSectorBuilder` edits the six saved chains in place and is called by the
room/chapter recipes. Earlier sectors use ascending small side-pocket/offset-island
footprints, rising bounded populations and reduced periodic hazards. Final geometry,
hazards, spawn banks and gate tuning are retained; final mixes add one Ranged, Dasher and
Armored to two Exploders plus replenishing Baselines within the original population cap.
Reapplying room authoring to an existing chain updates its variants instead of cloning
the easier first sector over the final template. Waves retain their asset GUIDs and
room-local ownership. The ordinary armor safeguard is disabled for these replenishing
encounters because existing bounded Baseline slots already provide renewable ammunition.
Ranged positioning preserves local coverage when the player leaves and clamps in-room
distance-band targets. Ranged attacks cancel off-room wind-up. Dasher decisions preserve
coverage/reentry outside their room and voluntary dash velocity stops before the inset
room boundary. These guards do not restrict launched-body physics or other encounter types.
See [sector verification](../Verification/BarricadeSectors.md) for exact populations,
final-layout preservation checks, live progression and profiling.

GauntletCompletionSystem aggregates all barricade conditions rather than taking whichever
wall is visited last. Intermediate gates complete their local destruction condition; only
the final one requires the final exit. BarricadePresentationSystem stores reported hit
sequence per gate in BarricadeFeedbackState, preventing repeated feedback when several gates
are present. GameRestartSystem resets these feedback states and room activation alongside
all gates, spawn queues and hit histories. MonoBehaviours gain no enemy queries. See
[room-chain verification](../Verification/BarricadeRooms.md).

## Protected Point And Gauntlet_18 (PROTECT-001..004)

Implemented: Gauntlet_18, "Hold the Line", follows the Wizard level in Bootstrap, level
selection and Build Settings. The 32 x 96m rectangular floor has a noncolliding turquoise
8 x 4m ground zone at z=-46. Spawn rectangles occupy the opposite end, z=37..45.
`ProtectedPointAuthoring` and its Baker attach the objective and selection buffer to the
existing wave-sequence entity. `ProtectedPointSettings.asset` exposes threshold (one) and
new-attack selection cap (three). Zone coordinates/size are authored in the SubScene.
The three CP18 wave assets own exact composition, batches and cadence; puzzle ammunition
supply and persistent-hazard gating are disabled. The first wave has a three-second entry delay.

`ProtectedPointPrioritySystem` runs after player bridging and wave spawning, before chase,
Wizard casting and Ranged attacks. It ranks the closest active roots that can start a
slot-gated attack this tick in the `ProtectedPointAttacker` buffer. It filters by wave owner
and run generation, ranks by XZ distance, and breaks ties by entity index. Baselines use
contact-attempt range and cadence. Ranged and Wizard use engagement range and attack readiness.
Dashers must be ready to prepare and pass their normal crowd corridor check. The selector
collects corridor neighbors only when a Dasher candidate needs them. Direct contact and
Explosive detonation require physical reach. Trail emission runs independently of the buffer.

`EnemyChaseSystem` reuses separation and writes the zone destination for unselected enemies.
Baselines keep that route as their contact cooldown advances, hold during wind-up and then
charge along their committed direction (PROTECT-002). Ranged and Wizard positioning holds
selected and committed attackers in place and otherwise preserves zone intent. Their attack
systems gate new wind-ups and casts. Dasher positioning keeps zone intent until
selected, after which existing preparation, dash and recovery own movement. Existing navigation
and physics velocity steering are reused. Positioning Dashers keep forward progress along the
zone route while separating laterally. Advancing Baselines and Dashers turn toward resolved
planar velocity at a bounded rate and hold their heading near rest. Wind-up faces the player
and committed attacks retain their usual facing rules (PROTECT-002, INFO-004). Contact
damage and Explosive player-contact detonation obey selection; launched impacts and area
effects retain ordinary resolution. Committed attacks may finish after losing selection.

Last in post-physics, after recovery, bounds and lifetime handling, `ProtectedPointBreachSystem` checks Active root centres
against the inclusive XZ rectangle. Launched and recovering bodies can be moved back out
before becoming Active. A breach decrements shared undefeated accounting and increments the
current wave's resolved count. Below the threshold, the system destroys the root, linked
visuals and any moving Wizard zone through an ECB. Detached zones keep their existing lifetime.
No death explosion or replacement is generated. After removal, the system requests the existing
one-step pre-physics rebuild guard because destroyed Dashers can own unique colliders still
referenced by the preceding collision world. At the threshold, spawn progression stops and
`ProtectedPoint.BreachingEnemy` retains the last breaching root and its linked visuals for Game Over.

`GauntletCompletionSystem` checks failure before completion and reports it once through
`GauntletFailureRegistry`, publishing the breaching enemy's position for the results camera.
`GauntletSequence.RunFailed` drives the existing results menu and its simulation pause.
Scene retry restores authored state. `GameRestartSystem` clears the breach count, attacker
selection and camera subject alongside its existing wave teardown. Level transitions consume stale failure signals.

**Crowd Punch > Levels > Build Protected Point Gauntlet 18** rebuilds only this level and
registers it, preserving the dedicated threshold/cap settings while reapplying the layout and
wave recipe. Earlier scenes and shared archetype tuning are preserved. Difficulty, final art,
full-run duration and camera suitability for this longer court remain future validation work.
See [Protected point validation](../Validation/ProtectedPoint.md) for measured checks and playtests.

## Wizard And Gauntlet_17 (WIZARD-001..007)

Wizard is an explicit sixth standard `EnemyArchetypeKind`. `WizardEnemySpawnSettings`
bakes `WizardSettings` through the shared spawn profile, and `EnemySpawnInitialization`
adds its dedicated `WizardCastState`. Normal contact damage excludes Wizards. Punches,
aim assist, preview, health, launch, recovery and pooling use the existing enemy systems.
Wizard movement tuning overrides its movement components; shared Ranged tuning is not used.

`WizardCastSystem` owns cooldown, probability checks, telegraph and active duration. It
supports `WizardSettings.CastWheneverInRange`, default false, to bypass probability and
check interval after cooldown while retaining player availability and engagement range gates. It
creates a first-class `WizardZone` entity with an ECB-remapped reference in the cast state.
`WizardPositioningSystem` owns range-band decisions and optional casting stops. It writes
intent only. `WizardHazardAvoidanceSystem` adds separation from other Wizards' reserved
radii and independent zones before navigation; stopped casters and committed Dashers
retain their intentional movement ownership. Existing navigation and physics steering
remain responsible for movement. `EnemyFacingSystem` applies Wizard turn tuning while
facing the player; launched facing still follows velocity.

A zone stores its source, baked settings, explicit Cast/Impact kind, position, expiry, follow/active flags and scene/
wave ownership. Its `WizardZoneTarget` buffer stores independent entry/tick clocks and
player protection per target. `WizardSettings.CastRadius` and `ImpactRadius` are separate
Inspector fields. `WizardZone.Radius` selects the radius by kind for damage membership,
ground visuals and avoidance. Casting probability and caster reservations use Cast Radius.
Membership is refreshed every fixed step, including between
damage ticks; leaving removes the record. Physics broadphase candidates are expanded for
body travel since broadphase construction, then filtered by exact XZ radius plus the
target's physical radius. Cast zones check the player only. Impact zones exclude the source,
armor stages, bosses and non-enemy puzzle objects from enemy effects. Impact-zone force writes post-physics velocity; strong force uses the shared launch
transition only when starting a new normal-enemy flight. A dashing Dasher receives damage
without force, and an elite receives force without launching.

`EnemyDamageResolution` is the shared health/request resolver used by pre-physics
`DamageApplicationSystem` and same-step zone ticks before recovery. It preserves deferred
defeat, armor protection and one-shot death requests. No explosive detonation request is
created by zone damage. `WizardPlayerHit` is a singleton buffer written by the Burst zone
system and drained by managed `WizardPlayerHitSystem`. `PlayerEcsBridge.WizardHitReceived`
delivers damage and impulse to `PlayerHealth`, bypassing global invulnerability while
retaining the existing accepted-damage/knockback path. MonoBehaviours never hold enemies.

`EnemyLaunchState.ContinuousFlight` advances on a genuine entry into `Launched`.
`LaunchSequence` still advances for re-punches as before. `WizardImpactZoneSystem` consumes
one special impact per launched Wizard continuous flight. It also creates the same zone
when a launched enemy strikes an active/recovering Wizard; `WizardIncomingImpactHistory`
allows one zone per incoming source flight per Wizard and resets on Wizard pool/restart.
An incoming enemy preserves its monotonic `ContinuousFlight` number across pooling, so
the next genuine launch of the same entity remains distinguishable from the earlier one.
Moving zones are cancelled by launch or defeat; fixed zones keep their own timer through
source death, pooling, recovery and recasting. Scene/run ownership and `GameRestartSystem`
remove old zones on unload/reset. Respawn and restart reset cast state.

`EnemyWizard.prefab` nests `Assets/Bud Cute Series/Prefabs/Bud.prefab` at its current
Inspector-authored scale (3x visual root) and uses the established CPA3 sampled ECS skinning path. `EnemyWizardPrefabBuilder`
exports Bud's supplied FBX clips and a textured `CrowdPunch/Cel/Enemy` material. The Wizard
profile bypasses procedural body tint/impact deformation through `EnemyVisualOwner.AnimationDriven`.
`EnemyAnimationSystem` loops Fly Projectile Upward across both cast phases, uses authored
flight/hit/death and ground-idle/takeoff recovery, and keeps physics transforms unchanged.
Spawn From Ground is enabled in WizardEnemySpawnSettings; motion 7 samples Spawn to Ground Idle.
EnemySpawnAnimation uses that clip's duration. Export bounds the emergence height by the
first fly-idle pose and blends its final quarter to that exact pose. Clearance eases in during
spawn, followed by a 0.12 s visual handoff into active flight; spawn does not trigger the
normal recovery takeoff clip. Playback uses WasRecovering=2 for this brief spawn handoff.
The sampler preserves the raw FBX motion and uses one constant vertical translation per
non-spawn cycle except death so the clip minimum is zero; flight poses are not smoothed
or grounded individually. Death samples instead translate each pose's lowest vertex
to zero, avoiding the elevated early frames caused by fitting the final fallen pose.
`WizardSettings.AnimationGroundClearance` defaults to 0.1 world metres and travels through
the existing spawn profile into the owner entity. The animation baker records a world-to-root
height conversion, preserving the Inspector scale. Playback interpolates original poses and
adds the configured lift to non-spawn skin matrices and eases it in during emergence. `EnemyAnimationBounds` links render
entities to their animation data and original AABB; the animation system expands bounds to
cover both underground emergence and the configurable lift. No physics transform changes.
Rebuild Wizard Samples preserves saved Inspector transforms while resampling raw clips.
The existing Rebuild Wizard Prefab menu regenerates the prefab, controller, material and samples.
`WizardZonePresentationSystem` retains the full-radius violet telegraph/active ground disc,
ring and additive overlaps via `Resources/WizardZone.mat` and `WizardZone.shader`.

Wave assets expose optional Wizard Baseline supply, supply delay, persistent-zone waiting
and an alive-Wizard cap (zero means unlimited). These features default off for existing
waves. Supply reuses existing safe placement, ownership and wave-count accounting and
cancels a pending replacement when the last living Wizard dies. Weighted selection
rerolls eligible non-Wizard profiles at the cap and reserves capacity for outstanding
guaranteed Wizard allocations; invalid minimum/cap combinations are rejected in baking.

**Crowd Punch > Levels > Build Wizard Gauntlet 17** builds Gauntlet_17, its matching SubScene,
two wave assets and progression references. It introduces 6 Baselines + 1 Wizard, then
12 Baselines + 2 Wizards in an open clipped court. Both waves enable delayed Baseline
supply and wait for defeated enemies plus expired zones; Wizards themselves are finite.
See [Wizard validation](../Validation/Wizard.md) for checks and remaining playtests.

## Trail Enemy And Gauntlet_19 (TRAIL-001..007)

Trail appends archetype value 7, stays Normal tier, and uses Baseline health. Its spawn profile
references `Data/Settings/Enemies/TrailEnemySettings.asset`, a dedicated `TrailEnemySettings`
ScriptableObject. Shared profile baking explicitly depends on that asset; spawning adds
`TrailSettings` and `TrailEmitter`. Per-archetype separation overrides support Trail. Contact
damage excludes it. The health-bar presentation bridge never publishes a Trail health bar.
Ordinary punch, preview, homing, collision propagation and recovery paths are reused.

`TrailCirclingSystem` runs after chase and elite support, before hazard avoidance/navigation.
It writes a short tangential travel goal plus radial correction, preserves crowd separation,
reverses periodically and respects an elite's projectile reservation. Navigation owns obstacle
handling and `EnemyMovementSystem` owns velocity steering. No normal enemy transform movement
or separate physics motor is introduced.

Post-physics `TrailExpirySystem` removes expired or unloaded encounter data. `TrailEmissionSystem`
runs after ground reconciliation/explosions and before recovery. It samples actual horizontal
travel in Active/Launched only, emits capsule sections using an ECB, and projects endpoints onto
upward-facing static surfaces below the body. Section spacing is bounded by width to keep paths
continuous. Projection falls back to the authored arena floor when it misses. Stationary,
recovering and defeated states break the emission anchor. Each section snapshots
width, damage, timing, color, immunity/avoidance, launch ownership and chain depth.

All baked enemies have `EnemyLifetime`, incremented at pooling and restart. A detached `TrailSource`
stores source entity + lifetime, scene/sequence/run/wave ownership, latest expiry and a
`TrailDamageTarget` buffer. Sections share this record across normal/launch transitions. Source
death, pooling and reuse never remove or mutate old sections. The record outlives its enemy and
expires when its last section does. `TrailWaveCleanupSystem` runs after defeat counting and removes
sections and source clocks immediately once a fully spawned finite encounter has no undefeated enemies.
It does not mistake empty spawn-batch gaps for wave clearance or interrupt objective-owned replenishing crowds.
Scene/run invalidation and `GameRestartSystem` remove both
records and sections, plus pending player hits.

`TrailDamageSystem` runs after emission and Wizard-zone damage, before recovery. It snapshots eligible
enemies' current post-physics positions, radius, lifetime and armor state into a temporary 4m spatial
grid; exact capsule overlap uses XZ and target radius. Each target enters one grid cell, so broadphase
candidate enumeration cannot duplicate a target. This avoids repeated EntityManager lookups per section
and does not depend on pre-integration physics broadphase positions.
Armor stages/protection, defeated/pooled enemies, bosses and non-enemy objects are excluded. One
source/target-lifetime timer survives exit/reentry and prevents overlapping or adjacent sections
from multiplying damage. Player uses a separate entry in that same source buffer with interval
at least the trail-specific protection duration; independent source records stack. Damage uses
the shared resolver with no velocity writes, launch transition or explosive request. Earlier
pending damage resolves separately before trail damage so it cannot acquire trail credit.

`EnemyDamageState` records last damage and lethal damage source lifetime, ownership and chain
depth. Lethal trail credit survives deferred defeat and later source reuse without altering the
target's launch ownership. SCORE-001 separately snapshots the originating punch for scored defeats.
`TrailPlayerHitSystem` drains an ECS hit buffer into `PlayerEcsBridge.TrailDamageReceived`.
`PlayerHealth` accepts damage independently from ordinary invulnerability, with zero impulse.

`TrailAvoidanceSystem` runs after other hazard decisions and before navigation. A Burst parallel
job filters damage eligibility, cheaply rejects distant section bounds, and adds the strongest
local capsule repulsion to movement/navigation separation. It ignores launched bodies, committed
Dashers and explicitly anchored/stopped behavior. The None mode leaves intent alone. It never
makes trails solid or changes launched-body collision physics.

`EnemyTrailPrefabBuilder` samples the supplied Squid Baby White prefab into the established CPA3
skinning path (TRAIL-001/006, VISION-006). The dedicated Trail profile uses Idle, Move Forward
In Place, Move Forward Fast In Place, Take Damage for hits/launch/recovery, Die for defeat,
and Spawn in slot 7. Ground spawning uses the shared baked clip-duration clock and can be
interrupted by a launch. Source prefab scales are retained at every transform; only a fixed
translation aligns Idle with the unchanged physics capsule floor. Quaternion pose blending
preserves bone scale. `EnemyAnimationAuthoring.GroundClearance` defaults to 0.1 metres and
is saved on the Trail mesh. The animation baker shares immutable mesh vertices and bone
weights through `EnemyAnimationGrounding`. After pose blending, the Burst grounding job
measures the exact lowest skinned vertex through the current model-root world matrix and
adds the world-up translation needed to place grounded poses at `ArenaGroundPlane` plus
that setting. Launched bodies retain their flight height with a minimum clearance clamp.
This includes Spawn and interpolated poses, supports the user's current scale of 3, and
requires no sample rebuild when scale or clearance changes. A following job translates
the baked renderer bounds by the same offset without accumulating drift. It never moves
the physical owner or changes authored rotations/scales, and it does not lower airborne bodies.
The Trail visual is animation-driven, bypassing procedural body colors, shake, squash, launch
pitch and recovery flips. Owned Full Cel materials retain the supplied white texture and are
excluded from the old monster-atlas replacement command. Root motion is disabled; ECS still
owns movement, trail emission, collision and lifetime. `TrailPresentationSystem` batches
all ground capsules into one reusable mesh/draw, with green normal and orange launched colors.
The shader clips each strip to its full XZ damage capsule and shades it with a wet rim,
flowing highlights and bubbles. The system owns a material instance whose ground trail
queue draws before the character shadow pass, so the shadow darkens the trail where they overlap.
Opacity fades to a visible minimum through the last 35% of
the section's lifetime. Fixed-step expiry and encounter cleanup remove the visible footprint
with the section (TRAIL-003/006).

**Crowd Punch > Levels > Build Trail Gauntlet 19** authors only Slippery Circuit: an open 32 x 34m
clipped court, 6 Baselines + 1 Trail then 12 Baselines + 2 Trails. Waves use guaranteed counts,
no ammunition supply, and no Trail expiry gate. Trail cleanup on defeat lets wave advancement and final
completion proceed without waiting; the optional Wizard-zone hazard gate remains unchanged.
Bootstrap/build/selector append 19 after Hold the Line.
Starting tuning is 1.2m/5s/4 damage normal, 2m/6s/8 damage launched, .75s ticks, .35s player
protection, 8m circling distance and 4s reversals. See [Trail validation](../Validation/Trail.md).

## Dino Pillars And Gauntlet_22 (PILLAR-001..006)

`DinoBossAuthoring` and `FallingPillarAuthoring` bake the boss and exactly three scene-owned
pillars. `DinoBossSettings.asset` is the dedicated tuning source; `DinoTuning` and
`PillarTuning` contain only ECS data and immutable collider blobs. The boss owns `DinoBoss`,
`Health` measured in required pillar hits, dynamic Unity Physics capsule/mass/velocity and
no ordinary enemy launch components. Ordinary punch/explosion/body-damage paths therefore
cannot launch or damage it. `PillarDamageResolution` alone changes boss health and stagger.
The launch-impact resistance systems suppress solver displacement on Dino's side of launched-enemy
contacts. The launched body still collides and can trigger armor feedback, and the dotted path
predicts the rebound using Dino's own velocity and zero inverse mass for the impact.

`DinoCycleSystem` advances chase/warning/burst/stagger before physics. `DinoMotionSystem`
turns toward the player, uses capsule sweeps and surface tangents around static obstacles,
and steers horizontal velocity with bounded acceleration. Burst turning is slower;
warning retains normal chase. `DinoContactSystem` locks only the ground axis after physics,
publishes cooldown-limited player contacts through the existing bridge, and gives ordinary
crowd bodies outward velocity without damage or launch-state changes.

`PillarToppleSystem` runs after launch homing and grounding, sweeping Player-owned launched
enemy colliders before the physics build. A nearer blocking contact remains authoritative.
Toppling locks direction at impact, clears per-fall histories, reserves the triggering
body's pass-through contact so launch mode cannot steal its launch, and swaps the solid box for
an immutable zero-filter box before the solver. It never changes the triggering body.
`PillarFallMotionSystem` rotates the scripted pillar around its base with an accelerating
fall. `PillarFallContactSystem` runs after physics and before recovery/replenishment. It
collects enemy contacts in a Burst job by subdividing the rotating box arc and target
motion with conservative capsule padding,
records each enemy once per fall and separate player/boss flags, and resolves shared enemy
damage/deferred defeat. The alternate launch response starts explicit `EnvironmentImpact`
launches owned by `Environment`; normal propagation inherits this ownership. These launches
remain dangerous to the player and fail the Player-only pillar trigger.

`PillarRegenerationSystem` hides fallen geometry after its brief linger. Successful pillars
stay consumed; misses wait for their delay and player/boss clearance. Ordinary occupants
receive outward velocity; collision is restored only after they actually clear the space.
This avoids teleporting physics-driven enemies into an upright obstacle.

Upright pillars join aim-assist candidates and launch homing. Falling/waiting/consumed
pillars and immune Dino are ineligible. `DinoAnimationSystem` uses the armored Goblin Giant's
Block, guarded brace, Take Damage and Die samples with directional running legs through the
established GPU skinning path. Boss phases use animation; pillars retain impact and
regeneration colors. No ground marker or
additional HUD is created. `EnemyHealthBarBridgeSystem` reuses the existing boss bar.

`BossCrowdSequence`, spawning and replenishment now recognize Dino as an owner. The
Gauntlet_22 wave asset supplies eight Baselines with a three-second respawn delay.
`DinoTuning.EnemiesPerPillar` and `PillarCrowdRadius` additionally reserve two local
Baseline bodies per unconsumed pillar, default radius 4m. `PillarCrowdSupplySystem` uses the
wave's baked Baseline profile and normal ECB spawn initialization; each fixed slot owns
one `PillarCrowdMember`, `BossCrowdMember` and `EnemyWaveOwnership`. It counts pooled or
launched occupants too, so firing bodies cannot create unlimited replacements.
`PillarCrowdPositioningSystem` runs after ordinary chase intent and before navigation,
preserves ordinary crowd goals, speeds, contact cadence and separation when they fit within
the pillar radius. Outside goals are clipped to that circle; displaced Active bodies keep
returning until they reach the inner edge. `PillarCrowdMember` retains the chosen detour
side while the route crosses the upright shaft (PILLAR-006).
Local bodies participate in the ordinary crowd's chase-pressure allocation. The shared
`EnemyMovementSystem` removes outward radial motor velocity at the local boundary, keeping
tangential and inward movement. Launched/Recovering motion is untouched; consumed pillars
release the constraint along with the local replenishment policy.
`BossCrowdPlacement` safely respawns these bodies in their pillar sector instead of the
general wave regions, with the wave's existing respawn delay. Space blocked by the player,
boss or crowd retries later. Consumed pillars release survivors to normal AI and disable
their respawn. Existing wave-owned reset and unloading remove every local body; resetting
the sequence recreates exactly the configured slot count.
`GauntletCompletionSystem` uses Dino defeat as authoritative regardless of crowd survivors.
`DinoEncounterReset` restores health, timers, velocity, all pillar colliders/transforms,
hit histories and sampled playback; additive unloading removes their SubScene entities.
The authored sequence and Build Settings append Dino Pillars after Rolling Blob.
Rebuild via **Crowd Punch > Levels > Build Dino Pillars Gauntlet 22**; existing boss/wave
settings are preserved. See [Dino pillar validation](../Validation/DinoPillars.md).

## Fixed Ground Hazards And Gauntlet_23 (GROUND-001..007)

`GroundHazardAuthoring` bakes XZ circle or yaw-oriented rectangle footprints,
per-patch damage/tick tuning, periodic durations/offset and first-wave introduction.
Dimensions are explicit world metres; transform scale and height do not resize damage.
`GroundHazardPolicyAuthoring` adds scene policy to the wave sequence from the dedicated
`Data/Settings/GroundHazardSettings.asset`: Active-only avoidance and Wait Safely by default.
Warning-and-Active and Cross As Last Resort remain exposed alternatives.

Pre-physics `GroundHazardCycleSystem` runs before wave spawning, resetting patch epochs
when sequence wave index or run generation changes. Epochs begin at the wave's pre-spawn
delay. Later-wave patches are introduced then; introduced inactive patches stay visible.
Spawn capture evaluates authored offsets when initialization/reset/advancement precedes
the cycle system, preventing a one-update unsafe placement gap. Initial random, wave,
shared spawn creation, soft restart and pooled respawn paths reject warning/active
footprints independently of avoidance policy. Failed placement retains existing retries.

`GroundHazardNavigationSystem` runs after terrain navigation and before both enemy motors.
It retains the immutable terrain grid and adds a dynamic edge mask per clearance class,
rebuilt by a Burst parallel job only when hazardous membership changes. It does not
rebuild solid connectivity, create collision geometry or alter physics velocity. A Burst
`IJobEntity` writes voluntary `DesiredMovement`, using a bounded FIFO and separate
`GroundHazardRoute`/`GroundHazardWaypoint` data. Shared A* accepts optional edge masks;
terrain callers keep previous behavior. Hazard searches use the existing navigation
asset's expansion, slot, queue and path limits, with a separate budget from terrain.
Radius-inclusive sweeps validate edges, shortcuts and braking probes. Activation invalidates
cached routes/searches. Caught Active bodies sample 32 analytical footprint exits,
preserving static clearance and other patches. Armor does not exempt avoidance. Launch,
recovery, committed lunges/Dashers, stationary casters and reserved elite projectiles
preserve existing movement ownership.

Wait Safely brakes while routes are pending/unavailable. Cross As Last Resort keeps
terrain's original movement only after an exhaustive unreachable result. Expansion/path
limits and invalid anchors remain safe waits. Native scratch survives inactive cycles
and is disposed on arena unload/world teardown. Pooling/restart invalidate versions and
buffers; scene-owned roots disappear on unload.

Post-physics `GroundHazardDamageSystem` runs after Trail damage and before recovery. Each
baked enemy owns one `GroundHazardDamageClock`, shared across all patches and keyed by
`EnemyLifetime`; exit, overlap and activation never clear it. Simultaneous overlaps select
the highest-damage patch, with the longer interval breaking ties. Shared damage resolution
preserves armor, pending-damage attribution and launched deferred defeat, without impulse
or explosive requests. Current Player-owned launched victims receive Player lethal credit;
other hazard damage uses Environment ownership. Existing launch ownership stays intact.

One player clock and `GroundHazardPlayerHit` singleton buffer feed the dedicated
`GroundHazardPlayerHitSystem`/`PlayerEcsBridge.GroundHazardDamageReceived` event.
`PlayerHealth` accepts damage through the existing damage-only path, bypassing ordinary
invulnerability and retaining dash/movement. MonoBehaviours do not query enemies.
Restart clears pending hits/clocks and patch epochs. `GroundHazardPresentationSystem`
draws matching footprints with a shared procedural mesh/material: slate inactive,
full-area pulsing amber warning and bright red active. No additional HUD is created.

`GroundHazardAppearanceAuthoring` and its baker optionally add the data-only
`GroundHazardAppearance` component. The six Chapter Three patches opt into Quarry
through `ChapterThreeQuarryHazards`; the chapter objective recipe applies it on
construction too. The ground and particle presentation systems read this component. The ground
property block selects metre-scaled basalt cells, cold/amber/heated palettes and
the existing phase pulse in the shared hazard shader. The original circle/rectangle
clipping and draw transform remain authoritative. Untagged hazards use the standard ground
footprint and show flame particles while active.

`GroundHazardParticlePresentationSystem` batches rounded, depth-tested flame lobes with the
dragon's shared fire shader. Smoke and embers use separate particle batches.
`GroundHazardParticleGeometry` derives bounded emission lanes from the same
phase/wave clock. Styled inactive patches emit two faint wisps and their warnings add smoke.
Active patches immediately show tall, grounded flames with animated tips and rising embers.
No particle entities, enemy queries, gameplay
state or MonoBehaviour bridge are added. Flames clear immediately in safe states;
all particle geometry clears for unintroduced patches and unload. The owned material draws after the footprint without
casting shadows. Footprint clipping, damage, navigation and baked lighting are unchanged.

**Crowd Punch > Levels > Build Ground Hazards Gauntlet 23** authors Hot Footing after Dino
Pillars: a nature-kit 32 x 34m clipped court, two permanent patches and two periodic patches
introduced in wave two. Editable waves contain 12 and 20 finite Baselines, with no supply
or persistent-hazard completion gate. Broad side corridors and safe spawn ranges remain.
Initial tuning is 12 damage every .75s; periodic timing is 3s inactive / 1.5s warning /
2.5s active, with 0s/2s offsets. See [Ground hazard validation](../Validation/GroundHazards.md).

## Legacy Environment Examples (Gauntlet_28-31)

`EnvironmentExamplesBuilder` creates four development-only art examples after legacy 27:
Sunlit Village Gate (barricade), Emberworks Foundry (rail), Overgrown Observatory
(rotating cover), and Frostbound Vault (shell). The sources are legacy 13/16/14/15.
Each example has its own main scene, ECS SubScene, copied wave assets and project-owned
URP materials under `Data/EnvironmentExamples`. Bootstrap's legacy array contains the
new entries; campaign catalogs, save identifiers and player build registration are unchanged.

`EnvironmentExampleScenery` assembles imported KayKit, Quaternius and Kenney models.
Static non-colliding scenery, paving and two bounded ambient particle systems live in
each main scene and unload with it. Existing floor/obstacle/objective collision and
spawning stay in the SubScene. Timber facing uses the existing barricade presentation
components, and the foundry machine is an ECS child of the existing moving objective.
The imported FBX root orientations are preserved and source assets are not modified.

The create command refuses to overwrite existing examples. `Refresh Example Scenery
28-31` replaces their generated scenery roots and reapplies the example layout/facing
treatment; manual edits inside those generated roots should be made after that command.
These are OQ-015 experiments, not an accepted change to campaign art direction or to
BARRICADE-001..005, TRACK-001..005, COVER-001..005 or SHELL-001..006 behavior.

The environment finish adds a 600 m visual landscape, surrounding settlements/forest/
industry/fortress silhouettes, service paths and ground dressing to examples 28-31.
`EnvironmentExampleFinish`, `EnvironmentExampleLandscape`, `EnvironmentExampleGroundDetail`
and `EnvironmentExampleRendering` extend the editor recipe. The old flat presentation
backdrop is inactive in these four SubScenes; gameplay floor and physics are unchanged.

`ExampleEnvironmentLighting` owns presentation settings during an example's additive
scene lifetime. Bootstrap remains the active scene, so this component explicitly applies
the sky, trilight ambient fill and distance fog, enables camera HDR/post-processing/SMAA,
and temporarily selects a project-owned URP asset with cascaded shadows.
It restores the prior camera, atmosphere and quality-pipeline
settings on unload. Each example has one global Volume at priority 100 with a separate
ACES/bloom/colour/vignette profile. No depth of field or motion blur is used. All new
scenery is non-colliding, main-scene presentation; no enemy entity access is introduced.
Imported assets, the default renderer/pipeline and campaign scene assets are unchanged.

## Art Lab (Editor only)

`ArtLabWindow` compares five presets in legacy 28-31 using the existing IMGUI editor
tool pattern. `ArtLabSession` coordinates temporary main-scene/player material copies,
a priority-200 Volume, chapter-relative lighting and camera/freeze controls. It applies
after `ExampleEnvironmentLighting`, whose scene-lifetime ownership remains unchanged.
Original references/settings are restored when preview ends or the example unloads.

`ArtLabPreview` is the editor-only presentation bridge. `ArtLabMaterialSystem` runs in
GamePresentationGroup and replaces RenderMeshArray material references through an ECB,
preserving meshes, material/mesh ranges, deformation data and per-entity colour properties.
Prefab and disabled entities are included so later spawns inherit the preview. The managed
SystemBase is intentional for Unity material/array caching; no Unity object references
are added to ECS components and no MonoBehaviour queries enemies. A throttled scan catches
streamed arrays; style changes force an immediate refresh. Simulation systems are unchanged.

Generated URP shader variants preserve the installed EnemySkinning/Sidekick vertex and
surface logic, replacing only forward lighting. All preview bridge/system code is guarded
by UNITY_EDITOR; presets, window and authoring live in Editor folders. See
`Docs/Verification/ArtLab.md` for controls and limits.

### Harvest Print in gameplay and the Campaign 08 comparison (VISION-005/006)

`CameraFollow` owns the gameplay camera's `HarvestPrint` lifetime. The URP pass
loads its shader from Resources and reads opaque color and depth before
transparents. Characters use the full-strength grade and Local Color edges at
0.5. Outside Chapter One the character shader reads stencil bit 4 without
consuming it, so the dragon flame silhouette can still use it. Chapters Two and Three
fill the complementary pixels with Emberworks and Jade Falls respectively.
Later chapters and the finale also supply their own background and scenery shaders.

For VISION-005/006, `HarvestPrintPass` selects a local HDR scenery variant on the
current chapter material only when `GameplayGraphics` permits highlights and URP
reports active HDR output for that camera. Reduced Flashes, SDR and offscreen
captures use the original shading. The chapter shaders scale selected light sources
inside existing masks, before haze and occlusion. No extra pass, exposure change,
character grade or modification to the authored materials is required.

For the first chapter in `CampaignCatalog`, the pass also treats the environment,
with painted paving, border, sunlight, cloud shadows, haze and moving
pennants. On encounter changes `PresentationBridgeSystem` copies the baked
`ArenaPerimeter` edge planes into the player bridge's `HarvestCourt`. Chapter
One uses four to eight sides and a floor surface at y = -1. The shader measures
trim and shading from those edges. `HarvestBunting` caches a world-space mesh
fitted to the floor extents. Posts, curved cords and two-sided folded cloth share
one draw. Wind moves the free fabric while the top row stays pinned. Both
gameplay and the Level 8 comparison use this mesh. The camera pass draws it
against scene depth before transparents and applies the scenery cutaway.

`CombatFeedbackSettings.CartoonExaggeration` defaults to 1. `ComicImpactPool`
shapes the existing bursts and flashes at mesh generation and softens secondary
stars. `ProjectileVfxPresentation` widens ranged shot ribbons. `ImpactParticlePool`
stretches dash and punch approach streaks while preserving resolved displacement
and playback speed (PLAYER-005/012). Reduced effects or reduced flashes disables
the exaggeration.

**Crowd Punch > Art Lab > Level 8 Cartoon Preview** uses the isolated Level Play
launcher. Only in Campaign 08 the window replaces the runtime pass. F6 cycles
Original, Harvest Print and Punch Pop. F4 cycles outlines and F3 toggles VFX.
Punch Pop can request normals for directional cel bands. `HarvestImpacts` and
`HarvestEffects` adjust the runtime proportions for the preview camera, then
restore them. Freeze on pauses at the next selected cue. Punch flash size,
padding and occlusion can be overridden even while paused.

For PLAYER-005/008/009, `HarvestPose` listens to player events and samples the
posed skeleton into a temporary player mesh, immediately restoring bone transforms.
Only that camera substitutes the posed mesh. For INFO-004, the Editor-only
`EnemyAnimationSystem.PreviewJogWeight` changes the sampled leg pose in the
current world. Jog phase, upper-body attacks and simulation stay continuous.
Closing the window, unloading the level or leaving Play mode releases these overrides.

## Production Full Cel Presentation (2026-10-16)

VISION-006 resolves OQ-015. Game-owned surface materials now reference fixed
`CrowdPunch/Cel/Environment`, `CrowdPunch/Cel/Enemy`, or `CrowdPunch/Cel/Player`
shaders. Their generated passes preserve the original URP material properties,
EnemySkinning compute deformation and Sidekick vertex logic. The shared lighting
include fixes production shading to Full Cel at compile time; Art Lab globals cannot
change a production material. No material replacement system is required in builds.

`Data/Presentation/FullCelPost.asset` is the runtime VolumeProfile copied from the selected
preset: Neutral tonemapping, contrast 5, saturation 4, exposure .25, bloom .06 with
threshold 1.1 and scatter .65, and vignette .12. Campaign main scenes carry a global
Volume at priority 150; Bootstrap provides the same profile at priority 0. Chapter
white balance remains inherited. The camera enables HDR, post-processing and SMAA.
`CelRendering.asset`/`CelRenderer.asset` promote the example rendering configuration to
all quality levels, including its shadow settings.

The production pipeline disables soft shadows and uses a single 8192 directional shadow
map across 110 m, avoiding cascade resolution changes and improving near-object edge density.
Dash FOV feedback defaults to zero in both `CombatFeedbackSettings` and its Resources asset:
URP refits the directional shadow projection when FOV changes, making hard edges crawl.
Dash displacement, camera follow, impact kick and shake retain their existing behavior.
`ChapterOneVillageRoofShadows` authors a shared two-plane, shadows-only roof mesh for
the village's tiled gable roofs. The detailed visible tiles no longer cast a serrated
outline. Terracotta roof materials opt out of receiving cast shadows so the proxy cannot
self-shadow the tiles; directional cel lighting defines their
form. These proxies have no colliders or LOD switching and are retained by the village recipe.
`CelShadowDetailAuthoring` applies hard-only quality settings, authors LOD0 overrides on
MeshRenderer and SkinnedMeshRenderer components in game prefabs/scenes, and flattens any
LODGroups to their highest-detail renderers with no distance culling. Source model imports
are preserved. Unity clamps its global mesh LOD threshold to .01, so the explicit renderer
overrides provide the fixed-detail policy. All six quality tiers retain the production
pipeline and include LOD0 in builds. No runtime renderer scan or ECS ownership change is used.
The explicit repair command is `Crowd Punch > Art Direction > Apply Hard Shadows and Full Detail`;
the Full Cel migration and Chapter One authoring recipes also preserve these settings.

`CelLevelLighting` scopes each campaign/legacy main scene's saved ambient palette and sun
to its additive lifetime. It applies the selected 1.08 ambient multiplier and restores the
previous environment on unload. Existing polished examples retain `ExampleEnvironmentLighting`
as their sole atmosphere owner, with the same multiplier and production pipeline reference.
Neither component queries ECS or changes simulation ownership.

`CelPresentationAuthoring` migrates game-owned material assets in place, creates owned
copies of referenced imported/package materials, remaps renderers in game prefabs and
scenes, and wires the camera and presentation volumes. Model sources, particle shaders,
hazard shaders, gameplay tuning and collisions are preserved. The explicit migration is
repeatable; it does not silently run on imports. Art Lab remains an optional Editor tool;
its Current setting now means the authored Full Cel baseline.

## Chapter One Village Environments

Campaign 01-10 now use the sunlit border village setting (VISION-004/005/006).
`ChapterOneVillageBuilder` dresses the existing saved scenes without rebuilding encounters.
`ChapterOneVillageAssets` owns model fitting and copied cel materials;
`ChapterOneVillageLandscape` authors bounds-aware meadow meshes;
`ChapterOneVillageScenery` composes village houses, orchards, markets, a mill, gardens,
watchtowers and the Gatekeeper keep. The newly imported Kenney Castle Kit supplies
the fortified landmarks alongside the existing village, nature, dungeon and prop kits.

Scenery is non-colliding main-scene presentation. Collision meshes, original
transforms, waves, objectives, navigation and boss authoring remain in their original
SubScenes. Surface materials are chapter-owned; the old flat backdrop renderer is hidden.
Paving textures are projected onto the original authored floor, including the round boss
arena. There is no extra paving layer. The landscape stays below the playable floor
across the entire 100 m wave arena.

`ChapterOneVillageSurfaces` assigns the imported StylizedTextures maps to chapter-owned
`CrowdPunch/Cel/Village Surface` materials. World-space projection supports UV-less
authored floors and imported atlas geometry without relying on their original texture UVs. This opaque
URP shader supports DOTS instancing, shadow casting, depth and depth normals, three-band
directional lighting and fog. Meadow materials store each
arena's bounds and blend earth paths and broad colour variation per pixel; no geometry
colour bands or overlapping path slabs are used. Base material recipes have no runtime
controller; baked-only visibility is scoped by `BakedShadowLighting` as described below.
Existing player/enemy deformation is unchanged.

`ChapterOneVillageDetails` clusters grass, flowers, household props and garden details
outside combat bounds and approach lanes. `ChapterOneVillagePlanting` keeps complete
ground-plant bounds clear of the meadow shader's dirt corridors, including feathered
and noisy edges. It relocates offending plants to the nearest green verge without
intersecting buildings, fences or props, and preserves their ground-height offsets.
This final editor-only pass also applies to future village rebuilds.
`ChapterOneVillageGrounding` then samples the rendered meadow triangles under each
ground-level model's base. It seats floating roots, rock bases and ground props with
a small overlap, preserving market-table produce and raised-bed planting. The pass
works with both the original meadow mesh and its baked-shadow tiles, adds no runtime
components or colliders, and also applies after path-clearance relocations.
Wider house footings avoid coplanar wall faces.
`ChapterOneVillageHouseBody` authors shared, closed wall/gable shells for the two house
heights, fitted inside the tiled roof's curved underside. Houses no longer combine a
box wall with unrelated imported gable pieces. Cream plaster uses a subtle procedural
wash instead of projecting a decorative wall atlas. Mills place their annex beside
the tower with a recessed passage and a clear sail plane, avoiding shared wall faces.
The gatehouses in Campaign 04, 09 and 10 have closed limestone gables fitted under
the curved tiles on both sides. The roof maintains its overhang and existing shadow proxy.
`ChapterOneVillageWind` authors UV8 data on chapter-owned mesh variants. The painted
shader gently bends trees and bushes above their anchored bases across all ten stages,
and turns the two windmill rotors around their axles in Campaign 06 and 08. Motion
uses scaled shader time and retains the static batching and baked receiver UVs.
The sails are excluded as casters so the baked shadowmask cannot leave a fixed blade
silhouette on the windmill. The scenery recipe reapplies these details on rebuild.
Chapter ambient fill is reduced to retain visibly shaded faces; the shared Full Cel
post-processing profile is unchanged.

`CelLevelLighting` optionally owns a chapter skybox and distance fog in addition to
its ambient palette and sun. This opt-in defaults off for existing chapters and restores
the previous sky and fog settings on additive unload. The shared Full Cel Volume remains
at priority 150; a chapter profile at 160 overrides only white balance (temperature 4).
No new runtime ECS or material-scanning system is introduced.

The explicit `Crowd Punch > Art Direction > Dress Chapter One - Sunlit Village` command
replaces the generated scenery root and reapplies these visual settings to stages 01-10.
Hand edits inside that root should be made after running the recipe. Generated assets
live in `Assets/CrowdPunch/Data/ChapterOneVillage`; imported models are not edited.

## Chapter Three quarry presentation (2026-10-19, VISION-004..006)

For the third chapter in `CampaignCatalog`, the gameplay camera draws Jade Falls
at full strength from Resources. `HarvestCourt` supplies the floor center, half
size and individual edge planes for the limestone paving, moving shadows and
jade border. The same geometry handles Campaign 22's offset floor. The shader
leaves character stencil bit 4 to the global character draw. Ground hazards,
combat effects and UI render afterwards.

Chapter Three lighting disables the painted scenery tint based on camera distance.
Jade Falls supplies its own haze based on distance from the arena.

`QuarryBanks` reads the north aqueduct and six `Quarry grass` transforms
from the loaded campaign scene when building the scenery. These transforms
replace the former pine locations in the main scenes. The shadow masks were
rebaked without the pines. `QuarrySpillways` uses the same windblown mesh
grass at those sites and along the walls. Placement checks the full wind reach against nearby
stone and props. Water outlets align to intact arches
at their authored heights. The camera caches one depth-tested mesh, applies
the scenery cutaway and releases it on chapter exit or camera disable.
Reduced effects keeps the grass still and omits the water.

**Crowd Punch > Art Lab > Level 28 Cartoon Preview** launches Crowd Channels
with isolated progress. The editor window overrides only Campaign 28. F6
compares Original and Jade Falls. Closing restores the chapter settings
and releases any pause owned by the window.

Saved Campaign 21-30 main scenes own noncolliding quarry/aqueduct scenery through
`ChapterThreeQuarryBuilder`, `ChapterThreeQuarryAssets` and
`ChapterThreeQuarryScenery`. The builder refuses to overwrite dressed scenery;
`RefreshAppearance` updates owned materials/profile and explicit receiver copies;
`RefreshSurfaces` updates only material recipes and rock bindings, retaining each
receiver's shadow mask and chart transform. Chapter Three opts into continuous 3D
pigment, separate cliff/rock recipes and locally imported textures; other chapters
keep the shader's existing mapping. Neither refresh replaces transforms or baked
UV2 geometry. Original gameplay authoring,
physics meshes, encounters and character materials remain unchanged.
`ChapterThreeQuarryObjectives` adds segmented masonry, cargo fittings and gate-owned
exit cues through the existing ECS presentation components and systems. No runtime
ownership boundary or system ordering changes. Exit/socket bakers declare material
dependencies and convert authored colours to linear RGB only when the material opts
into painted ECS tint.

`ChapterThreeProtectedPointVisuals` skins Campaign 24's existing protected marker
with turquoise paving, limestone edging and a low cargo-stamp inlay. Its recipe uses
the authored `ProtectedPointAuthoring` centre/size directly; all added pieces remain
inside that rectangle and add no colliders, shadows or runtime state. Original zone,
priority, breach and wave ownership remain unchanged.

The production painted shader provides pigment, all receiver/DOTS passes and scoped
decorative cutaways. Chapter-owned sky, post profile, UV2 copies, masks and receiver
materials live under `Data/ChapterThreeQuarry`. The explicit campaign bake pipeline
bakes each main scene with its SubScene; existing `BakedShadowLighting` owns the
runtime zero-shadow-distance policy, probe lifetime and restoration. See
[Chapter Three verification](../Verification/ChapterThreeQuarry.md).

## Chapter Two foundry presentation (2026-10-18, VISION-004..006)

`ChapterTwoFoundryBuilder` refreshes the presentation of saved Campaign 11-20 scenes.
`ChapterTwoFoundryAssets`, `ChapterTwoFoundryScenery` and `ChapterTwoFoundryObjectives`
own materials, exterior compositions and objective bindings respectively. The generated
`Chapter Two - Emberworks Foundry` root is replaceable; keep hand-authored additions in
separate roots. It does not run encounter builders or change gameplay authoring.

For the second chapter in `CampaignCatalog` (Campaign 11-20), `HarvestPrint`
also loads the Emberworks shader from Resources. The environment and character
draws sample the same opaque source and use complementary stencil tests in one
URP pass before transparents. `HarvestCourt` supplies up to twelve baked edge
planes with tangent offsets. Their signed distances place the painted border,
panel seams and cool perimeter shadows on each convex court. The shader adds
riveted 6 x 4 m plates, warm light and furnace haze.
`EmberworksStacks` fits a cached copper vent and steam mesh to the service
lanes beyond each court. The vents use scene depth and the camera cutaway.
Reduced effects disables vents and animation. Leaving the chapter or disabling
the camera releases the material and mesh.

**Crowd Punch > Art Lab > Level 18 Cartoon Preview** launches Campaign 18
with isolated progress. The window overrides the gameplay settings only for
that level. F6 compares Original and Emberworks, retaining the global character
treatment. Closing the window restores chapter defaults and releases any pause
it owns.

The existing floor receives world-projected paving. Fixed noncolliding service yards,
workshops, tanks and chimneys live in the main scene; objective skins remain in the
gameplay SubScene. Segmented metal gates/targets reuse `VillageGatePiece` presentation;
shell fragments, cargo fittings, sockets and exit cues use their existing ECS state.
No runtime MonoBehaviour queries enemies and no new gameplay state is introduced.

`CampaignCargoTrackVisuals` owns the level-19 foundry and level-26 quarry transfer
carts and matching rail fittings. Chapter objective recipes call the same scoped
builder. Noncolliding cart children inherit the existing track entity's translation;
chapter-owned painted materials keep pigment attached to the cargo. Original rail
geometry, receiver charts, routes, collider and settings remain unchanged. Socket
enamel continues to use `TrackSocketVisual` and its existing locked-state tint.

The foundry composition uses joined structural bays and returning wings around an
open handling yard, with connected service paving and loading shelters.
`ChapterTwoFoundryInfrastructure` builds noncolliding docks, drains and constant-diameter
pipe routes with rounded knees and flange joints. Imported factory models use uniform
envelope fitting, preserving their authored aspect ratios; long utility runs are owned
geometry instead of stretched imported pipes. Neither construction adds combat colliders.

`ChapterTwoFoundryBlocks` builds the workshop bays and closes the surrounding factory
streets on all four sides, with a lower delivery frontage and a second skyline row.
This supports the existing orbiting camera, including views from arena edges. Joined
bays leave expansion joints, roofs clear their deck surfaces, door jamb footings stop
beside the opening, and service paving meets edge to edge to avoid competing depth
surfaces. The backdrop remains fixed, noncolliding scene geometry.

`CampaignShadowBake` accepts explicit main-scene paths and an owned output directory,
processes each main scene with its SubScene, and enables `BakedShadowLighting` only after
usable shadowmask output. `ChapterOneShadowBake` retains its existing 1-10 API as a
wrapper. The receiver binder accepts an output folder; Chapter Two UV2 mesh copies,
receiver materials and settings live in `Data/ChapterTwoFoundry/BakedShadows`. Static
flags are assigned to fixed renderers, not propagated onto their ancestors; moving
receivers retain probes and no realtime caster shadows. Existing scene-scoped lighting,
pipeline and probe restoration remains shared.

Chapter Two's approved painted-background treatment is authored by `ChapterTwoPaintedLook`.
The chapter builder invokes it for stages 11-20. Its `PaintedFoundry` shader and
`Data/ChapterTwoFoundry/PaintedLook` materials/profile retain the existing UV2
shadowmask receiver contract, including per-chart ECS floor materials. Painted washes,
roof seams and glazing are surface shading; no runtime renderer scans or enemy changes
are involved. Each level's priority-150 Volume uses the chapter-owned copy of FullCelPost,
and sky/fog remains scoped by `CelLevelLighting`. Haze begins beyond the arena's diagonal
extent plus 30 metres (minimum 52 metres), preserving large-yard combat readability.
Static SubScene materials resolve their original source tags when selecting the painted
palette, while retaining individual baked mask charts. Other chapters retain their
materials and the shared FullCelPost profile. Assets moved from the level-11 pilot
retain their GUIDs; the approved reference level needs no re-authoring or rebake.

`CameraFollow` supplies its final look target to the required `CameraSceneryCutaway`
component on the Bootstrap camera. This component publishes camera/focus/clearance
globals for that camera's render and clears them afterwards; other cameras see the
complete scenery. It performs no physics casts, renderer scans, material instancing
or ECS queries. The painted shader uses `SceneryCutaway.hlsl` in its forward, depth
and normal passes to open a feathered, ordered-coverage corridor between camera and
player. ShadowCaster and Meta passes retain the full fixed environment.

`ChapterTwoPaintedLook` opts main-scene decoration into this camera cutaway with
dedicated material variants. Ground, paving and every gameplay SubScene material
remain excluded, preserving visible collision boundaries, objectives and enemies.
Geometry, camera framing, colliders, baked charts and level layouts are unchanged.

## Chapter One Painted Village Refresh (2026-10-19, VISION-005/006)

`ChapterOnePaintedLook` applies the approved Chapter Two pigment language to Campaign
01-10 without rebuilding scenery. Chapter-owned `ChapterOneVillage/PaintedLook`
material variants retain the original village palette, projected meadow/path bounds,
imported UV colour atlases, culling and explicit shadowmask/UV2 bindings. The shared
`PaintedFoundry` shader supports opt-in UV colour and material culling; existing foundry
materials keep their defaults. Floors and fixed SubScene receivers use solid variants;
main-scene decoration uses the existing scoped `CameraSceneryCutaway` contract. Moving
and destructible gameplay renderers retain their original materials and ECS feedback.

The priority-150 chapter profile carries the approved restrained painted grading;
the village's priority-160 warmth, sky, haze, sun and baked-only policy are preserved.
The explicit `Apply Painted Look to Chapter One` command updates appearance in place.
Future village dressing also invokes this treatment, retaining it after a deliberate
scenery rebuild. No transforms, geometry, colliders, gameplay authoring or runtime
systems are added by the refresh. Verification: `Docs/Verification/ChapterOneVillage.md`.

## Chapter One Baked Shadows (2026-10-18)

`ChapterOneShadowBake` processes each main scene together with its gameplay SubScene using
Unity's Progressive lightmapper and native shadowmasks. Fixed mesh geometry is marked for
static batching, GI and static visibility. Meshes are copied into chapter ownership and
given UV2; imported meshes and collision mesh references are preserved. Changing geometry
is excluded by its authoring components, including barricade visuals, rotating cover and
boss parts. These exclusions preserve ECS transform/state ownership (VISION-004/006).

`ChapterOneShadowTerrain` splits the existing meadow triangles into sixteen visual tiles,
preserving positions and normals. The four inner tiles receive denser lightmap charts;
distant hills use lower density. No collision terrain or arena geometry is replaced.
`ChapterOneShadowReceivers` writes baked mask texture/UV-transform material bindings for
static village-shader receivers in the SubScenes. These survive Entities baking without
a runtime material scan. Generated lightmaps ignore texture quality mip limits to keep
Entities Graphics' texture-array copies valid on every quality tier.

The village shader has a Meta pass and samples baked visibility through UV2 while retaining
world-projected surface detail and directional cel bands. Baked visibility has a hard
threshold. The shared character/environment cel lighting reads probe/lightmap visibility
when the level selects baked-only shadows; existing deformation paths are preserved.

`BakedShadowLighting` owns a temporary URP asset clone with shadow distance zero, the
shadowmask mode and a scoped shader flag for the level's loaded lifetime. Unload restores
the prior pipeline, mode and flag. The Mixed sun supplies directional cel lighting; all
cast visibility in these levels comes from the bake. Moving/destructible objects are
not permanent casters, and no real-time character shadow pass runs. Light probes support
moving receivers. The component holds an owned copy of the saved probe data and reasserts
its reference if additive ECS SubScene streaming clears the global probe set. Unload
restores the preceding probe set. This requires only a reference comparison, with no
renderer or entity scan.

Rebake after scenery, sun or fixed-layout changes with `Crowd Punch > Art Direction >
Bake Chapter One Shadows`. The village dressing command invalidates its old baked-only
policy and restores realtime fallback until the explicit bake completes. Other chapters
keep their existing lighting policy. No ECS runtime system or enemy query was added.

### Character ground shadows (VISION-006)

`CharacterGroundShadowSystem` submits a shared unlit disc in instanced batches from
`GamePresentationGroup`. It uses the live player bridge position and the enemy render-root
positions. Each disc is centred under and oriented to the character. Navigation radius
sizes the crowd shadows, while dedicated boss bodies use their collider footprint. The
player bridge exposes the live foot and toe positions. `EnemyAnimationBaker` records foot
anchors for legged rigs, and the shadow system reads their sampled skin matrices to extend
the footprint through steps and turns, including after the Rolling Boss animation. A short
exponential blend smooths the radii, orientation and pose-relative offset while the disc
follows the live position. The ellipse treats opposite axes as equivalent, and history
resets on restarts, player replacement and pooled enemy reuse. On defeat, the disc keeps the last launch ellipse's
proportions. The navigation-radius ellipse supplies the shape if no launch was sampled.
Skinned trail probes center the ellipse beneath the full defeat pose, including attached
equipment. Both radii can grow together by up to 10% of the launch size to fit the pose.
Goblin Trooper variants and Ninjas draw launch and defeat ellipses 25% shorter along their
forward axis. The Goblin Giant Elite shares the Goblin animation profile and keeps its length.
The system places discs on `ArenaGroundPlane`, fades elevated bodies, and omits off-camera,
disabled and pooled enemies. It continues drawing during a pending `RespawnRequest` until
`IsPooled` is set. Chapter ambient
colour subtly tints the multiply blend. The material draws before
transparent combat cues. The shadows work with the baked-only lighting policy and require
no additional GameObjects, physics queries or character shadow-map passes.

The campaign floor receiver stores its world XZ centre and half-size in
`_CourtPaintBounds`. The painted surface shader uses these bounds for the perimeter
colour and world coordinates for stable six-by-four-metre slabs. Chapter surface
refreshes preserve the receiver's bounds and baked shadow chart. Each chapter's
post profile uses bloom intensity 0.12. The direct punch has its own flash material,
the Bomb material enables emission on its atlas stripe, and the Alien spike shader
brightens the leading portion of the existing ownership gradient (VISION-005/006).
Alien spike projectiles inherit the emitter's streamed scene tag so their render samples
expire with the section that owns the gradient blob.

Projectile emission uses the existing cores, tips and trails (VISION-005/006).
The cel forward pass enables orb emission independently of the lightmap flags.
The Archmage orb writes per-instance emission from the same violet or configured player
projectile colour as its base tint. The Mushroom Shooter boosts only its active beam core,
and detached Snake flight particles use a brightness override on their pooled renderer.
The linked pair's baked appearance boosts the strand core RGB and retains its authored
opacity and ownership tint in the existing tether mesh (LINK-006).

Campaign depth styling (VISION-005/006) uses the existing forward draws. The arena depth
baker assigns rock and perimeter roles to the rendered submeshes at bake time, so a shared
stone material can serve both roles. Painted Foundry applies rock contrast to the existing
shaded band and fades perimeter walls and cutaway scenery toward a cooler pigment over
13–56 metres of horizontal camera distance. The player material selects a warm rim shaded
from the mesh normal and paint colour. The normal map still supplies the cel lighting detail.
Enemy cel shading adds a paint-coloured fill to the lower bands. Special enemy bodies use
a softer, paint-tinted rim from the mesh normal, with baseline goblins and weapon materials
opting out. Character shadows keep their instanced, height-faded draw.

## Dragon Fire authored presentation (2026-10-25)

DRAGON-001/002/006, VISION-005/006: EnemyDragonPrefabBuilder nests Dragon Fire.prefab at its
exact authored scales and places its origin at the unchanged capsule floor. Fly Idle,
Fly Forward In Place, Cast Spell, Take Damage and Die feed the existing CPA3 ECS skinning
path. SpawnMotion 7 uses Cast Spell with Spawn From Ground enabled in the shared Dragon
spawn profile. DragonFlameCycleSystem advances the cast across warning/active phases and
loops it during launched flame; the same phase drives the sampled jaw attachment and body.
EnemyAnimationSystem uses authored reactions/recovery/death with scale-preserving pose
interpolation. Exported Die samples receive only upward translation where the mesh crosses
the capsule floor. AnimationDriven bypasses procedural body tint and impact deformation.
Game-owned Full Cel materials keep the supplied texture, excluded from atlas replacement.
Combat, cone cover tests, launch ownership, physics dimensions and encounter composition remain owned by their existing systems.

## Imported combat VFX pass (2026-10-26)

VISION-005/006, ENEMY-003, CHICKEN-003/004/007 and WIZARD-006: the current effects use
`Resources/CombatVfxLibrary.asset` plus the existing `CombatFeedbackSettings.asset`.
This supersedes the earlier sphere explosion and violet Wizard zone appearance described above.
The enemy named Wizard is the Bud plant: green-gold spore mist/pollen replaces its violet disk styling.
ENEMY-003, VISION-006: ranged projectile ground contact is swept against `ArenaGroundPlane`
with projectile radius clearance. The earliest player/ground contact consumes the shot;
the splash position is clamped to the contact surface, including fast downward steps.
`ArcaneImpact.prefab` supplies a cyan splat, expanding surface ring and chunky outward
droplets through the existing 12-slot impact pool and eight-bursts-per-frame limit.
Minimum-altitude fallback and lifetime cleanup are silent. Player collision-layer and
invulnerability handling remain in their existing damage path.

Ranged wizard comets are cyan. The larger wizard boss orbs are violet/gold. Comet and
boss orb trails and head halos use the ECS render tint from the visible core. Returning
orb cores, embers, redirect bursts and contacts use the player-owned projectile tint
(CHICKEN-007, VISION-005/006).

`ProjectileVisualBridgeSystem` runs in GamePresentationGroup and copies opaque identity/version
keys, sequence, kind, position, velocity, radius, launch age, return state and available core
tint through PlayerEcsBridge events. For boss orbs it runs after `ChickenPresentationSystem`
so the tint reaches the trail and glow on the same frame as the orb. The bridge reads the
optional core colour through EntityManager to synchronize with scheduled material colour writers.
`ProjectileVfxPresentation`, installed by GameBootstrap, owns GameObject particle and trail pools;
it never stores or queries entities. ECS retains all trajectory, collision, damage and ownership rules.
Ranged and boss contact systems publish finite impact events. Boss re-punch and detached Snake
accents follow presentation sequence changes, keeping managed callbacks outside Burst punch code.
Defaults reserve 32 ranged, 16 boss and 16 Snake flight slots. Most impact pools have 12 slots
and accept at most eight new bursts per frame. Exhaustion drops decoration, preserving ECS projectile cores.
Slots freed by disappearing shots are available to new shots in the same presentation frame.
Alien Spike and Sporella reserve 96 and 32 slots respectively and reuse additional slots
when a volley exceeds those counts. Each shot gets the same core, ribbon and halo treatment.
Alien Spike, Mushroom Shooter and Sporella publish contact position, normal and ownership
through the same bridge (SPIKE-003/004, MUSHROOM-002/003, SPORELLA-003).
Spike and Sporella use the layered splash prefab with separate pools and shared ownership
tints. Spike can play two twelve-shot volleys of contact splashes together. Mushroom's held beam
publishes a burst per player hit and whenever contact with a new cover body begins.
Both Sporella ownership kinds share its splash budget. Burst prefab references live in
`CombatVfxLibrary.asset`.
Ranged comets, Alien Spike shots and Sporella seeds use painted ribbons with a bright inner
stripe and a feathered, fading edge. The boss orb uses a softer plume. Its shader measures the
view ray against the live sphere and fades the plume into the rim before adding its center
highlight farther back. A soft halo uses the same tint at the junction. Ribbons taper toward
their tails through flight and redirection.
Pooled LineRenderers draw a bounded, time-limited history of the same position samples used
by the core. Each ribbon starts at the latest sample and clears its history on redirect or release.
Their depth-tested head halos share
one quad batch. The projectile shader provides a visible glow at normal exposure, with HDR
highlights for scenes that use bloom (VISION-005/006). Alien Spikes retain their gradient tip.
Sporella seeds fit within the shot diameter and use a short ribbon and a close-fitting halo.
Feel's `MMTween` eases the launch and return stretch on Spike visual meshes (SPIKE-004,
VISION-005/006). Launch age comes from existing simulation state, so a shot that enters
the pool late starts at the correct point in the accent. Reduced Effects keeps the steady
streaks, contact particles and a lighter orb halo. It omits other head halos, the transient stretch
and the decorative return burst.
Despawn, reuse, disable, restart and suspension clear flight trails and particles.

Punch/player hits use short directional flashes and splinters, with smaller crowd-hit accents.
Launched bodies keep the 48-slot trail pool with imported streak masks and eight launch-dust slots.
Ground impacts add four noncolliding mesh chips. Ninja smoke uses eight finite pooled poofs.
The Cartoon FX explosion accent is shorter and accompanied by a fading horizontal shockwave
whose outer radius matches the event radius; the former transparent sphere is removed.

### Feel combat feedback

CombatFeedback uses the authored particle prefabs for all three dash phases and adds a gold
starburst on confirmed punches. The comic mesh uses player-owned chain depth from the impact message to
grow the cyan collision accents, hold them longer, and show thicker rings on later contacts.
Enemy contacts have a wider cyan burst and ring than equally strong wall contacts
(VISION-005/006, PLAYER-004/005/009, LOOP-007).
Floor contacts keep a short amber spark. Lateral obstacle contacts use a distinct amber pop,
a ring along the surface, and outward debris from the existing comic mesh and particle pools
(VISION-005/006, TRACK-004). EnemyLaunchCollisionSystem records the surface normal and contact
position from solver contacts and from live sweeps of committed launches. Both feed the same
per-enemy mailbox and respect the existing environment threshold and cooldown. Reduced Effects
keeps the smaller core of the wall impact and drops its decorative ring and flecks.
CombatCameraFeedback advances a Feel `MMSpringFloat` on unscaled time for dash pullback,
inside CameraFollow's existing offset composition. Nearby explosions add distance-attenuated,
rate-limited camera recoil. Feel's `MMTween` drives comic expansion and launch and blast easing.
Explosions add a short scalloped core accent and an inner echo to the existing shockwave mesh.
Reduced Effects drops decorative strokes and the echo. Reduced Flashes keeps a dim single
radius ring. Reduced Camera Motion clears every camera impulse, including the dash spring.
GameplaySfx reuses its existing voices and volume controls for stronger punch and dash cues,
collision pitch variation, and a deeper detonation for larger blasts.
`CombatFeedback` queues Nice Vibrations presets on dash starts, confirmed punches, nearby blasts,
and accepted player damage. The combat contact mailboxes also cue launched-body enemy and
objective hits, including shell contacts and Dino column topples. Contacts from other launch
owners cue haptics within nine metres of the player. Boss presentation forwards committed
Dino and Rolling charges, Rolling wall hits, Chicken shot releases, Gatekeeper strikes, and
resolved Wraith attacks through `PlayerEcsBridge`. The spatial cues use the attack footprint
with a six-metre margin. `CombatHaptics` plays the highest-priority cue per frame and can hold
one short-lived impact to follow a heavier punch or damage pulse. Objective impacts can finish
during the level-clear slowdown. Pause, focus loss, and gameplay reset clear pending and active
cues. `PlayerPreferences` applies the local Haptics toggle at startup and when changed in
Ringside Settings (LOOP-007, PLAYER-004/009, COMBAT-002/008, PILLAR-002).

`PillarImpactEffectSystem` supplies the floor-landing and Dino damage cues. The landing can
wait briefly behind the boss damage pattern when both contacts occur in one presentation frame.
`ChickenProjectileSystem` records reflected orb contact, and `ChickenFeedbackSystem` emits one
cue per presentation update using the damage pattern when the hit is accepted (PILLAR-003/006,
CHICKEN-004/005).
`EnemyRespawnSystem` posts one disappearance cue at the defeated body's last location as it
moves the body into the pool. `CombatFeedbackBridgeSystem` consumes the cue through its per-frame
impact budget, and the pooled comic mesh draws a low cream dust puff for 0.25 seconds.
Reduced Effects drops the two drifting flecks. The puff can finish during the level-clear pause
(COMBAT-011, INFO-004, VISION-005/006).

WizardZonePresentationSystem keeps every authoritative ground boundary and decorates up to
32 zones with 12 cloud quads each by default. Pollen count scales with each zone's area,
from 24 quads at a 6 m radius to 96 at 12 m, with a per-zone cap of 128.
The disc stays additive except for a narrow dark inner edge. Moving highlights settle
on activation. Later overlapping zones attenuate pollen inside earlier decorated discs.
CombatSpriteMesh batches decoration and the URP CombatSprite shader clips spore billboards to the world-space circular footprint.
For WIZARD-006, cast pollen samples Bud's animated crown through a baked spore origin on
the enemy root. Larger gold motes rise from the crown and reach the outer mist before fading.
Detached impact zones keep ground-centered pollen.
Wizard decoration now checks conservative bounds against active cameras and open Scene views
after the camera's LateUpdate. Bounds include billboard corners and the animated crown spray.
Only when every originally eligible zone is outside every view are both shared decoration
batches omitted; all ground boundaries and gameplay still update. If any decoration could be
visible, the complete original batches are generated, preserving transparent sort bounds,
particle order, zone/quad budgets and time-based animation. Camera/frustum storage is reused;
stereo or uncertain views retain the original rendering path. Mixed-visibility batches are
deliberately retained to avoid changing visible effects (WIZARD-006).
The Wizard sections of `Resources/CombatVfxLibrary.asset` control pollen spread and flight,
warning and active fill and ring styling, and the ring's inward thickness as a fraction of
the zone radius. The presentation system reads these settings for each draw.
DragonFlamePresentationSystem shares 161 cover samples between its footprint and rolling
stream. Each angular cell stops at its shortest sampled reach. GroundHazardParticlePresentationSystem
draws closed flame lobes from bounded, footprint-safe sample lanes. EnemyTrail adds subtle
moving pigment without expanding its damaging footprint.
No new colliders, renderer features, realtime lights, HUD markers or animation/body deformation were added.

Game-owned materials/prefabs reference the imported Travis impact texture, Kenney particle/smoke
textures and nature-kit rock, Vefects trail masks and fire noise, NOVA soft-smoke shader, and the
existing Cartoon FX explosion. ImpactStoneMesh merges the source rock's two submeshes because
Unity particle meshes require one. External source assets are preserved. Regenerate owned assets
with `Crowd Punch > Art Direction > Apply Combat VFX`; normal tuning belongs in the two Resources
assets. See `Docs/Verification/CombatVfx.md` for performed checks and remaining limitations.

## Model-relative launched trails (2026-10-26)

VISION-005/006: launched trails now use the visible flying pose rather than the physics root
or broad animation culling envelope. EnemyAnimationBaker stores at most 96 weighted skin probes
per animated renderer in EnemyTrailVisual. EnemyTrailBoundsSystem runs after animation/grounding
and before CombatFeedbackBridgeSystem, measuring only the roots within MaximumTrails (48 by
default). Its Burst job reads the current skin matrices and model root to find world altitude,
width across horizontal flight, height and length along flight. Mesh pieces merge per owner.
Primitive/older visuals fall back to their transformed render bounds.

The bridge sends centre and dimensions as copied values; MonoBehaviours retain no entities.
LaunchedTrailPool uses TrailWidthInModels (default 1) and TrailLengthInModels (default 2.5),
converting the target spatial length to lifetime using current speed. Length is approximate
while speed changes because TrailRenderer retains timed history. LaunchStreak's shader draws
five parallel off-white strokes with a soft Gaussian opacity profile and no outlines, following
the supplied Asterix references and the subsequent request for blurrier lines.
The TrailRenderer uses a constant width curve and equal head/tail opacity: neither stroke width
nor spacing tapers along the path. Mitered joins avoid stripe distortion from rounded corner fans.
The shader's existing _Ribbon flag now selects these speed lines; other particle materials keep
their textured sprite paths. Re-punch, release and reset still clear history.
The change does not alter model transforms, animation, launch physics or the pool capacity.

`CombatFeedbackSettings` exposes line opacity, count, stroke thickness (fraction of model-width
envelope), blur, outer-line span and brightness. Separate AnimationCurves control opacity,
thickness, blur and spacing along the trail, with a colour/alpha gradient as another multiplier.
All profile axes use 0 = oldest tail and 1 = enemy; the shader reverses Unity's head-first U.
Flat profiles and a white gradient retain the default uniform soft white lines.
`LaunchTrailStyle` samples the profiles into one reusable 128x2 RGBAHalf texture per pool and
applies scalar controls through MaterialPropertyBlocks. OnValidate marks settings edits;
the pool uploads changed profiles on its next Begin, including during Play mode. Unchanged
frames perform a revision comparison. Code-driven edits call RefreshTrailStyle(). The pool
owns and disposes its texture; no shared material asset is mutated during play.

## Campaign scoring (SCORE-001)

`PlayerBridgeSystem` counts each consumed punch request once. Direct and propagated launches
carry the original punch sequence independently of launch ownership and per-body sequence.
Damage requests remember which queued hit crosses zero, and `EnemyDamageState` retains that
punch through deferred defeat. Player-caused ring-outs use the current launch when no lethal
damage has already resolved. Blast requests and persistent trail sections snapshot their
credit so subsequent launches and pooling cannot change it.

`EnemyWaveDefeatCountSystem` records eligible defeats once per life before pooling. On the
fully spawned final defeat-gated wave of a scored or protected-point encounter, it also counts
deferred defeats once all remaining owned enemies have reached zero health. This updates wave accounting
and eligible scores without writing launch, animation, or lifecycle state.
`WaveClearOutcomeSystem` latches ordinary and finite Protect wave wins at the end of
`GamePostPhysicsGroup`. It waits for the step's damage, defeat counts and breach checks.
Zero player health or a failed point on that step takes precedence. A final defeat-gated
wave can qualify before the next spawner step, while a wave with a persistent-hazard
condition waits for the spawner's completion flag. The latch snapshots wave score and
clear subject, and the player bridge protects health before any further fixed step runs.
Both are scoped to the restart sequence used on level entry and retry. Presentation
consumes the latched wave win once through `GauntletCompletionSystem`. Boss and barricade
results keep their existing presentation checks (LOOP-004/006). The registry carries the
clear condition to `GauntletSequence`. The sequence saves campaign progress on completion and
uses the corresponding Game Runtime Settings delay before showing results. Objective clears
refresh their saved totals at the end of that delay to include late same-punch KOs. The arena continues
at normal speed during a configured delay, and the clear shot starts when results open.
Finite wave and Protect the Spot kills are worth 100. Ordinary elite-wave eligibility spans
every sequence and survives pooling through `EnemyWaveOwnership.FirstLifeScoreResolved`.
For other encounters, damage resolvers emit `ObjectiveScoreHit` on the baked target only
after accepted progress. Cart steps retain their originating punch until physical crossing.
Pillars and returned orbs carry the punch across delayed impacts. Finale anchors suppress
progress awards. The attempt singleton buffers objective KOs once per life.
`ObjectiveShotScoreSystem` joins those events by original punch, retains fractional health
points across hits, and emits combined payouts before completion samples the score.
The post-physics pass snapshots each credited defeat's world position before pooling.
`LevelScoreBridgeSystem` drains those value events once per presentation frame and forwards
each position and one cumulative chain count per updated multi-defeat punch through `PlayerEcsBridge`.
Each chain count includes its originating punch sequence. On the campaign
canvas, `LevelScoreTally` projects each position and animates pooled point labels into the
upper-right total. The tally starts at zero, counts up on arrival, and banks points
without a flight when the origin is behind the camera or the presentation budget is full.
`LevelChainCallouts` shows the latest punch in the headline slot and moves the previous punch to a
smaller outgoing slot. Counts from a visible punch update in place. Distinct punches wait in arrival
order when both slots are occupied, and the outgoing slot preserves a short read before fading.
These effects use unscaled presentation time. The tally hides and pending callouts clear while a menu
is open, and a restart clears both.

`GameRestartSystem` clears attempt totals and pending awards. Completion snapshots the totals
for `GauntletSequence` before the ordinary transition. `CampaignProgress` stores the best
eligible clear by stable level ID in the existing version-1 save, comparing total points before
punches. Earlier saves acquire a best when the level is cleared again. Campaign editor preview
uses the existing save isolation.

## Steam leaderboards (RANK-001, SCORE-001, LOOP-006/007)

The [V1 checklist](../../Steam/5756220-leaderboards.csv) maps the 81 stable
catalog IDs to numeric descending Steam boards, plus Campaign Score and Biggest
Punch. Level keys sort points before fewer punches. The game displays decoded
values. Campaign Score sums points from confirmed individual records. Each
Steam account starts V1 empty and can improve records across campaign resets.
Neither loading a profile nor reconciling campaign files submits a score.

`GauntletSequence` opens a `RankedAttempt` on playable campaign entry and
cancels on transition or abandonment. `LevelScoreBridgeSystem` runs before
`GauntletCompletionSystem` and passes cumulative credited chain counts from
the default world, keyed by restart sequence. Wave completion freezes the
maximum. After any objective delay and successful local result persistence,
including retry, the sequence finalizes once. Ordinary wave losses can
contribute to Biggest Punch without a winning clear. This handoff uses no
additional enemy queries and changes neither achievement timing nor save format.

`PlatformSession` owns the Windows release `SteamLeaderboardStore` and pumps
`CampaignLeaderboards` after Steam callbacks. The editor mock is memory-only.
`LeaderboardOutbox` retains pending bests, confirmed contributions and rate
history in a per-account V1 file outside campaign saves. Background personal
reads merge other-device results by board. Lookup uses preconfigured names,
and mismatched boards stop for that session. The UI requests pages only for
the active selection. Results, Level Select and the dedicated leaderboard
panel consume cached values without blocking input or advancing progression.
See [Steam setup and validation](../../Steam/Leaderboards.md).

## Steam achievements (ACH-001, SCORE-001, LOOP-007)

The boss titles above apply to achievements and editor settings. Serialized paths, level
titles and the Dino, Rolling, Chicken, Boss and Finale code identifiers stay stable.

Combat resolvers record accepted events in the score entity's AchievementSignal buffer.
EnemyWaveDefeatCountSystem owns it and stores the destination in its AchievementInbox.
Collision jobs write through a buffer lookup. GameRestartSystem clears queued events.
LevelScoreBridgeSystem drains them with the existing cumulative per-punch KO counts.
CampaignAchievements counts explosions by punch and Sporella KOs by punch, emitter and
lifetime. GauntletSequence opens attempts for actual campaign play, closes them on
exit, failure or completion and restores milestones from saved level IDs. PlayerHealth
remembers damage and debug invincibility until reset. Debug invincibility suppresses
achievement credit. A sparse finale entry cannot backfill the campaign completion award.
The accepted local clear queues eligible challenges before the victory delay and flushes
earned bits to the account queue. An unsuccessful initial commit retains the attempt on
the results screen until retry, supersession or abandonment.

PlatformSession owns SteamAchievementStore in a real Windows player. Pending bits are
local to the Steam account, survive campaign resets and are retried until UserStatsStored
acknowledges StoreStats. On overlapping timed-out requests, only awards common to all
outstanding submissions can be acknowledged. Ambiguous awards stay queued for retry.
The mock records awards in memory. Keep the bit positions and
[API IDs](../../Steam/5756220-achievements-definitions.csv) stable. The separate
[English text](../../Steam/5756220-achievements-english.csv) pairs each ID with its display copy.

## Steam session and localization

`PlatformSession` starts before Bootstrap and persists across additive encounter loads. The Windows
Steamworks.NET session verifies App ID `5756220`, reads the local Steam account and game language,
initializes Steam Input with explicit frame updates and pumps platform callbacks from `Update`
while gameplay time is at zero.

For PLAYER-002/004/010 and LOOP-007, PauseMenu supplies the menu state and GameRuntimeSettings
input mode. SteamActionSource calls RunFrame before Unity's dynamic input update. It maps each
non-emulated native controller with active actions to one SteamActionPad. SteamActionBindings
replays ordered changes and reconciles the final state. The API supplies action changes without
a hardware timestamp, so Unity timestamps the queued events at delivery. On context changes,
held buttons and triggers must release before another press. The virtual pad leaves ordinary
Gamepad controls neutral. Dedicated bindings in InputSystem_Actions feed the same Unity actions,
stick processors, custom dead zones, camera sampling, punch edges and dash callbacks as direct
gamepads. The player bridge and ECS receive no platform data. OQ-017 remains open.

For PLAYER-010, both ordered events and the final poll accept PunchPressure and DashPressure
only from active Trigger samples with a finite horizontal value. Steam Link can deliver camera
deltas on a pressure handle when a layout and manifest disagree. Invalid samples clear only
that pressure channel. Valid samples keep the existing 0-1 clamp and Unity button thresholds.

The optional Gameplay action `GyroLook` uses Steam's `absolute_mouse` mode with no OS mouse
output. The default Remote Play Touch Controller layout (`mobile_touch.vdf`) preserves the
exported touchscreen positions and binds the gyro to GyroLook during Gameplay. Steam Link can
retain the previous touch overlay across action-set changes. Menus use an identical copy
of the Gameplay touch positions, with the left stick for navigation, RB for Confirm,
LB for Back and Start for Resume. Move left from the first level column to reach chapters.
Only native MobileTouch uses stick prompts and omits the chapter shortcut. Steam's button
icons take precedence over the bundled RB and LB defaults. The seven physical controller
layouts leave GyroLook unbound by default.
Missing gyro handles leave the other actions available.
SteamActionSource polls the horizontal delta once per dynamic update, outside the ordered
button replay. It discards deltas in menus and on focus, overlay or action-set transitions.
A dedicated Player/GyroLook axis bypasses stick processing and competition with Player/Look.
CameraFollow adds that displacement at the camera's base mouse scale with its own local
0-250% sensitivity (100% default) and controller reversal before the PLAYER-004 punch
commit. The controller settings show Gyro Sensitivity when Steam reports a binding.
This keeps the ordinary stick rate, mouse sensitivity and shared aim assistance unchanged.

Native prompts read current Steam origins. The virtual pad sends the existing vibration
envelope back to its Steam handle. Ringside opens Steam's binding panel for this device.
SteamPadRouting runs before Unity dispatches the same dynamic update. Windows can expose
the Xbox controller directly even when Steam reports no emulated XInput slot. While the
native pad owns input, routing disables its duplicate Unity device so local bindings, UI,
analog sticks and the individual button checks in PlayerPunch cannot bypass Steam remaps.
Losing focus or opening the overlay clears input without giving Windows ownership. Losing
native actions, disconnecting or shutting down restores only devices muted by this session.
Keyboard, mouse, unrelated controllers and Steam's emulated slots retain Unity bindings.
Unity exposes no Windows XInput slot ID. With more direct devices than native pads in one
family, routing preserves an established match and avoids guessing a new one by device order.
Unity cannot recover a controller the client hides without usable actions or an emulated
device. The development F9 panel shows active native devices.

GameRuntimeSettings.controllerInput defaults to Automatic, which uses the manifest available
from Steam. Force Unity skips the native adapter. Force Steam requests the bundled
`StreamingAssets/SteamInput/steam_input_manifest.vdf` for local testing in a real Steam
session. The Editor normally uses a mock session. A local manifest override can outlive
the game until Steam exits. The bundled layouts are local files only. Publishing or changing
controller opt-ins is a separate Steamworks operation.

In the Windows player, the real session supplies Steamworks.NET Remote Storage to
`CampaignProgress` (LOOP-007, SCORE-001). The first Steam account can adopt an
unclaimed local campaign and backup. A local `.owner` file identifies that account.
Other accounts use Steam ID subdirectories. A valid Steam account ID opens the same
local save when Cloud is unavailable. The save path is chosen at launch. When the
account ID is unavailable after Steam has been used, an isolated `offline-guest`
campaign supports local play. New Campaign affects only the open profile. If the
owner marker is missing but Steam usage is recorded, the original save stays
unclaimed and identified accounts use their own directories (LC-10). Marker claims use
a flushed temporary file and a non-replacing rename. A missing or unreadable marker
shows a notice. Only a verified marker match allows recovery from the same account's
alternate directory. Ambiguous generations remain separate.
Editor campaigns and Level Play previews use local files.

At campaign load and after saving a clear, improved score or confirmed campaign reset,
the game reconciles one Steam file, `campaign-v1.json`. Within a campaign it combines
completed IDs and keeps the best score by points, then fewest punches. New resets retain v1 UTC ticks
and add a unique generation ID and ancestor IDs in `resetLineage`. Legacy ticks are
accepted without this list. Each explicit reset reads available local and remote
generations first. Future timestamps beyond five minutes block automatic adoption.
When separate reset branches have no proven order, the main menu offers a choice
between local and Steam progress. The game checks both snapshots again before writing
a successor to both. A superseding reset rejects pending clears from an earlier attempt.

An exclusive profile lock covers the reread, merge, backup rotation and cloud publication.
The lock file stays on disk. A process exit releases the handle. Unsupported formats
block writes. Original files with unknown fields or invalid records are preserved
outside the rotating pair. Invalid, orphaned or overflowing scores cannot invalidate
completion. The best valid duplicate wins. Preserve stable IDs across content changes.
Any incompatible format needs a new version and a validated migration from a copy.

Uncommitted results stay in memory on a dedicated result page with Retry Save and
Leave Unsaved. The latter discards the pending result. The page distinguishes an
already saved clear from a pending score improvement. Pending data does not survive
process exit. Menu and replay messages distinguish Steam Cloud deferral from a local
failure. The main menu retries pending sync with a fresh read and a bounded retry
budget. A successful Remote Storage call does not confirm delivery to another device.
Display, controls, audio and sensitivity
remain in device preferences. For App ID `5756220`, publish Steam Cloud quotas of at
least one file and 1 MiB per user in Steamworks. The integration uses the Remote Storage
API directly and requires no Auto-Cloud directory rules.

The overlay callback owns an independent pause state. `FeedbackTimeController` applies it to gameplay
time, and the platform session suspends Unity UI input until the frame after the close callback. The
campaign keeps its open menu and restores selection on close. Additive encounter loading can complete
its required physics warm-up under blackout, then waits for the overlay to close before entering play.

Unity Localization selects among the 31 languages supported by Steam's per-game language API,
with English as the fallback. A supplied Steam game language takes precedence. Without one,
`SteamLocaleSelector` checks the OS UI culture and then Unity's system language. Neutral
Spanish, Portuguese and Chinese default to Spain, Portugal and Simplified Chinese respectively
unless Unity identifies Traditional Chinese. No language override is stored in campaign data.
The `CrowdPunch UI` table collection covers the campaign front end, settings, and
common gameplay UI labels. Shared terminology draws from the [pinned Polyglot Gamedev sheet](https://github.com/PolyglotGamedev/mastersheet/blob/bcd3b189c29cc3ffcb51bbd8d90319b86c92e5b5/PolyglotGamedev-Master.csv).
The added translations combine the sheet, locally machine-translated drafts, and direct edits
for campaign, controls, and objective terminology.

`SteamLocaleSelector` maps Steam codes to Unity locale identifiers, including regional Spanish,
Portuguese, and Chinese variants. `GameText` reads the selected table, retains source text
when a key is missing, and applies the locale's formatting conventions. The uGUI labels use
bundled Noto fonts for the additional scripts, and Arabic labels use Windows ICU for joining and
visual ordering. The CJK fonts include the characters used by the current tables and should be
checked when those tables gain new text.

Settings rows measure the active locale's labels and every choice before placing the controls.
Long content can grow the rows while the settings viewport scrolls and keeps the selected row
visible. Menus and result panels reserve vertical space for wrapped headings, descriptions and
actions. The settings and level browser footers wrap whole glyph-and-caption groups onto new
lines. Arabic labels wrap logical lines before shaping and ordering them for uGUI.

The Windows depot includes the localization bundles for all languages. In Steamworks, add the
languages under **SteamPipe > Depots > Managing Base Languages**, then publish the app settings.
Steam exposes those languages in the game's library properties.

In Editor Play Mode, the mock is selected by default. Choose a locale in **Crowd Punch > Steam Mock
> Language for Next Play** between sessions. Use **F8** to open or close the simulated overlay and **F9** for account,
language and controller diagnostics and the simulated Xbox connection toggle. A development Windows
player supports `-platform mock`, with optional `-platform-language polish`, `-platform-mock-user 2`
and `-platform-mock-init fail`. Use the real Steam client for a live test of the app, game language, Xbox
identification and Shift+Tab. The root `steam_appid.txt` is for local launch testing and is excluded from
Steam depot uploads.

Level Select and Settings render their navigation prompts from the existing Kenney textures
(INFO-002, PLAYER-010). The campaign menu remembers the last device that performed an input
action. Keyboard and mouse share a glyph set. Native controller layouts provide their family,
and Steam's XInput slots provide the emulated controller family and face-button origins. Unity
does not expose the XInput device slot, so a mixed or incomplete match uses a four-button
diamond with the corresponding physical position filled and the other three outlined.
The F9 panel can cycle through the mock Xbox, DualSense, Switch Pro and Steam Deck glyph profiles
for an active XInput device.

The keyboard footer in Level Select leads with Enter and Escape and groups Page Up, Page Down
and Y under Chapters. The Level Select footer measures localized captions at the same raster density used to
render them (LOOP-007). Back and the primary action reserve space for their translated
captions, including Replay, Locked and Unavailable. The remaining prompt space wraps
whole glyph and caption groups while the selection summary stays right-aligned.
