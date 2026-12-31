# Put a Cork in It!

## Full cartoon · Approved and final

[Lossless master with sound](Put-a-Cork-in-It-Final.mov) · [Final playback copy](Put-a-Cork-in-It-Final.mp4)

The 13-second master contains 780 frames at 1080 × 1920 and 60 fps, with lossless RGB H.264 and 48 kHz stereo 32-bit float PCM. Decoded video and audio SHA-256 hashes matched the shaded PNG sequence and source mix. The playback copy is the approved MP4.

## 11 · Still here · v01 · Approved and final

[Full cartoon with sound](Put-a-Cork-in-It-v01.mp4) · [Shot 11](Shot-11-v01.mp4) · [Shot 10 into 11](Shot-10-11-v01.mp4) · [Frame 779](Shot-11-v01.png)

Shot 11 covers frames 744–779 inclusive, 12.40–13.00 seconds. The user approved Shot 11 and the full film.

The camera and pose come from frame 719 of the revised Shot 09. The existing foundry angle, crossed arms, four hand contacts and toothy expressions take priority over the tighter storyboard sketch. The Mushroom shadow is gone. The local copies have soot, lighter ash on the hands and one thin wisp each. Pip closes his eyes at 761 and Moss at 770. Both are open again at 778. Two short pitch variations of the local rubber pop accent the blinks.

- Reopened the isolated scene. Verified 133 Timeline outputs including two particle controls, no missing bindings, materials or scripts. Camera position, rotation and field of view match throughout. The 94 bone matrices matched to within 0.00000024 per element. Open-eye vertices matched within 0.00000006 world units. Inspected both blinks, the smoke, hands, shadows and cut. No pixel below the chins moved in the 36 rendered frames.
- Twelve out-of-order frame renders matched the sequential PNGs exactly. Checked restart and two loop boundaries on both replay commands. No new Unity Console errors. The eight pre-existing errors remain. CelRendering is active.
- Full, incoming and shot MP4s decode to 780, 60 and 36 frames respectively at 1080 × 1920, H.264, 60 fps, 48 kHz stereo AAC. All 744 prior decoded frames and stereo samples matched Through-10-v01. The ending and join match the full cartoon. Decoded sound matches the cue mix at zero lag. Checked exported audio, not live Editor speaker output.
- Unity compilation succeeded. Runtime dotnet build passed with 577 warnings. No cartoon references in 82 full or 11 demo scenes, dependencies, profiles or Addressables groups. No player builds run. Changes confined to the cartoon, editor tools and reviews.

Open [the scene](../../Assets/CrowdPunch/Marketing/Cartoons/Put%20a%20Cork%20in%20It!/Put%20a%20Cork%20in%20It!.unity) alone in Agent A in Edit Mode. The director uses [this Timeline](../../Assets/CrowdPunch/Marketing/Cartoons/Put%20a%20Cork%20in%20It!/Put%20a%20Cork%20in%20It!.playable). Set Game view to 9:16 and unlock Timeline. Choose **Crowd Punch → Cartoons → Put a Cork in It! → Replay 11** or **Replay through 11**. Repeat to restart. Pause Timeline to scrub. Game view shows the working preview. The linked MP4s include the finished shading and audio mix. **Render 11** writes finished frames to `Library/Cork/11/`.

## 10 · Overload · v01 · Approved

[Shot 10 with sound](Shot-10-v01.mp4) · [Frame 724](Shot-10-v01.png) · [Revised 09 into 10](Shot-09-10-v01.mp4) · [Full sequence through 10](Through-10-v01.mp4)

[Isolated Unity game effect](Reference-10-v01.mp4) · [Game effect at 724](Reference-10-v01.png) · [Quarter-speed comparison, game left and cartoon right](Match-10-v01.mp4)

Frames 720–743 inclusive, 12.00–12.40 seconds. One boom and expanding burst, ending in smoke. Approved before starting 11.

The fictional overload uses the actual game explosion in place of the storyboard fireball. The reference isolates the game assets on the foundry floor in Unity under a wider camera. It is an effect capture, not a gameplay session. The cartoon camera pushes in and the particles run at 86% speed after a 52 ms pre-roll to keep smoke visible at the cut. The ring runs at game speed.

- Used the MonsterExplosion prefab bound by CombatFeedbackSettings.ExplosionParticles with its original active particle systems, materials and textures. The game scale is 1.85. The inactive particle ring stays disabled. The mesh from ExplosionFeedback.BuildRing(true) uses CombatVfxLibrary.Shockwave (BlastShockwave.mat). The 5-unit radius, 0.35-second duration, 0.065 ground height, echo, warm colour, cubic expansion and opacity curves follow the game settings and code.
- The game’s ExploderDetonation clip is `784205__modusmogulus__cartoon-explosion-designed-on-cassette-tape-lol.wav`. Used the radius-5 pitch of 0.88 and gain of 0.68, with a shortened tail to fit the 24-frame cut.
- The default editor renderer copies depth after transparents, which can hide the soft particles. The MP4 uses the original game materials and a temporary renderer with depth available after opaques. Live Timeline uses local material copies with soft intersections disabled. No game asset, shared renderer or source prefab was changed.
- Reopened the scene, verified 126 bindings including the particle control, checked particle counts and the single audio cue, and crossed two loop boundaries on each replay command. No new Console errors. Thirteen of fourteen random seeks matched exactly. Frame 743 differed by up to three colour levels in the fading smoke. Used the sequential render. CelRendering restored.
- Verified the normal-speed and quarter-speed renders. Shot, join and cumulative cut decode to 24, 84 and 744 frames at 1080 × 1920, H.264, 60 fps with 48 kHz stereo AAC. Decoded sound matches the cue mixes at zero lag. Live Editor speakers were not checked. Frames 0–659 match the previous cut exactly.
- Unity compiled. Runtime dotnet build passed with 577 warnings. No references in 82 full or 11 demo scenes, dependencies or Addressables groups. No player builds run. Consulted Unity Pipeline Script commands and Safety & mutations, and the installed Timeline ParticleControlPlayable source.

Open [the isolated scene](../../Assets/CrowdPunch/Marketing/Cartoons/Put%20a%20Cork%20in%20It!/Put%20a%20Cork%20in%20It!.unity) alone in Agent A in Edit Mode. The director uses [the adjacent Timeline](../../Assets/CrowdPunch/Marketing/Cartoons/Put%20a%20Cork%20in%20It!/Put%20a%20Cork%20in%20It!.playable). Set Game view to 9:16, unlock Timeline and select **Crowd Punch → Cartoons → Put a Cork in It! → Replay 10** or **Replay through 10**. Repeat to restart. Pause Timeline to scrub. **Render 10** writes finished frames to `Library/Cork/10/`.

## 09 · Look out · v02 · Arm correction

[Revised Shot 09](Shot-09-v02.mp4) · [Corrected hold at 719](Shot-09-v02.png)

The user flagged pinching in the crossed arms. Rebuilt the upper arms, elbows and forearms on the local Take cover mesh with cross sections that retain their width through the stretch. Retained the original pose, timing and cuffs. All four hands still contact the intended ears from frame 702 through the hold. Use the revised mesh for the later match.

## 09 · Look out · v01 · Before the arm correction

[Shot 09 with sound](Shot-09-v01.mp4) · [Held pose at 719](Shot-09-v01.png) · [08 into 09](Shot-08-09-v01.mp4) · [Full sequence through 09](Through-09-v01.mp4)

Frames 660–719 inclusive, 11.00–12.00 seconds. The user requested the arm correction and continuation to 10.

The shadow climbs the paving and crosses both faces as Pip turns and Moss follows. They meet eyes at 680–685. Each covers the other’s inner ear and their own outer ear. Pip reaches slightly earlier and passes in front of Moss. Both have all hands in place by 702. Frames 712–719 hold the exact same picture in silence. The game models have wider ears than the board, so the locked view leaves room for both tips. Their unmarked red eyes use head turns to convey the glance.

Open [the isolated scene](../../Assets/CrowdPunch/Marketing/Cartoons/Put%20a%20Cork%20in%20It!/Put%20a%20Cork%20in%20It!.unity) alone in Agent A in Edit Mode. The director uses [the adjacent Timeline](../../Assets/CrowdPunch/Marketing/Cartoons/Put%20a%20Cork%20in%20It!/Put%20a%20Cork%20in%20It!.playable). Set Game view to 9:16, unlock Timeline and choose **Crowd Punch → Cartoons → Put a Cork in It! → Replay 09** or **Replay through 09**. Repeat to restart. Pause Timeline to scrub. **Render 09** writes finished frames to `Library/Cork/09/`. The MP4s have final shading and sound.

For the later match, retain the exact frame 719 transforms, lens, mesh deformation and hand contacts from **Hold your breath**, **Pip shields** and **Moss shields** on the 09 group. The growing shadow has its own track. No later animation has been authored.

- Reopened the scene and checked all 122 track bindings, one listener, no invalid materials or missing scripts. Both replay commands restarted and crossed two loop boundaries. Camera drift was zero. Foot drift was under 0.000002 world units. Checked the four hand-to-ear contacts against the deformed meshes. All eight Shot 09 seek samples matched sequential PNGs exactly. CelRendering restored.
- The standalone shot, join and full edit decode to 60, 150 and 720 frames at 1080 × 1920, H.264, 60 fps, 48 kHz stereo AAC. Verified all six cue starts in Timeline. The exported sound matched the mix at zero lag. The last eight decoded frames were silent. Live Editor speakers were not checked.
- Unity compiled with no new Console errors. The runtime build passed with 577 warnings. No references in the 82 full or 11 demo scenes, dependencies or Addressables groups. No player builds run. Unity Pipeline references included Script commands and Safety & mutations.

## 03 · High five · v03 · Brow correction

[Corrected Shot 03](Shot-03-v03.mp4) · [Slat landing at 214](Shot-03-v03.png)

Frames 180–269. The user flagged the eyebrows sliding over the eyes. Flattened the overshooting expression curve, raised the brows and reshaped the happy eye crescents on an isolated mesh. The delighted pose now holds at 100% from 203–232. The original shared mesh used in 05 was preserved. Decoded pictures before 180 and from 270 through 659 match the preceding cut exactly. The audio through 08 is unchanged in timing.

## 08 · Up we go · v01 · Reviewed

[Shot 08 with sound](Shot-08-v01.mp4) · [Cap at frame 645](Shot-08-v01.png) · [07 into 08](Shot-07-08-v01.mp4) · [Resized sequence through 08](Through-08-v01.mp4)

Frames 570–659 inclusive, 9.50–11.00 seconds. The user requested the Shot 03 brow correction and continuation to 09.

The user requested game-relative sizes before continuing from 07. The new cumulative cut includes revised 02–07. Hero parent scale is 1.50 with a 2.35 model scale, both goblins use 1.30 and the Shooter retains 1.50. Measured neutral heights are 3.268, 1.834 and 1.882 Unity units respectively. Reframed and retargeted contact poses for the new sizes. Earlier takes remain available below. The first 90 frames are unchanged and sound through 07 is preserved.

The Shooter's body swells around stationary shoes. Two bursts of dust mark the effort. His cap lifts and settles as the hero uncurls and follows the muzzle. The goblins recoil in the foreground. The higher camera and larger goblins differ from the board to preserve the game proportions and keep the shoes visible. Eight editable sound cues use game effects including a muffled windup, heel scrapes and one goblin squeak.

Open [the scene](../../Assets/CrowdPunch/Marketing/Cartoons/Put%20a%20Cork%20in%20It!/Put%20a%20Cork%20in%20It!.unity) alone in Agent A, in Edit Mode. The director uses [the adjacent Timeline](../../Assets/CrowdPunch/Marketing/Cartoons/Put%20a%20Cork%20in%20It!/Put%20a%20Cork%20in%20It!.playable). Set Game view to 9:16, unlock Timeline and select **Crowd Punch → Cartoons → Put a Cork in It! → Replay 08** or **Replay through 08**. Repeat to restart. Pause in Timeline to scrub. **Render 08** writes finished frames to `Library/Cork/08/`. The MP4s include the final shading and sound.

- Reopened the isolated scene. All 111 tracks resolved at 60 fps with one listener, no missing scripts or invalid materials. Both replay commands restarted and crossed two loop boundaries. Eight repeated seeks in 08 matched sequential PNGs exactly. Earlier samples differed by at most one colour level. CelRendering restored.
- Ankles stayed fixed, hero foot drift below 0.000003 units, maximum wrist offset 0.00401 from 455–659. Wrist height rose from 0.878 to 2.272. Cap top rose from 2.044 to 4.744 and settled at 4.572.
- H.264 1080 × 1920, stereo 48 kHz AAC. Shot, join and cumulative decode to 90, 180 and 660 frames. Verified Timeline cue positions and zero-lag decoded audio. Live Editor speaker output was not checked.
- Unity compiled. Console retained earlier setup and unsupported status-command errors. Runtime dotnet build passed with 577 warnings. No scene dependencies in 82 full and 11 demo scenes or Addressables references. No player builds run.

## 07 · Back pressure · v01 · Before the scale revision

[Shot 07 with sound](Shot-07-v01.mp4) · [Second misfire at 533](Shot-07-v01.png) · [Revised 06 into 07](Shot-06-07-v01.mp4) · [Full sequence so far](Through-07-v01.mp4)

Frames 480–569 inclusive, 8.00–9.50 seconds. The user requested the scale revision and continuation to 08.

The wrist stays seated in the lip. The Shooter's first attempt leaves his cheeks partly full. At 503 the view cuts over the cap to Pip and Moss, who uncover their ears a few frames apart. The second attempt fills the cheeks further. At 546 the hero looks down at the seal and tilts his head. The two short violet sprays come from the wrist seam. The feet stay planted. The puff sounds combine the game's MushroomFire and SnakeBlobPop, with separate pressure cues and a muffled finish.

Open `Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity` alone in Agent A in Edit Mode. The scene director uses the adjacent `Put a Cork in It!.playable`. Set Game view to 9:16, unlock Timeline, and choose **Crowd Punch → Cartoons → Put a Cork in It! → Replay 07** or **Replay through 07**. Repeat to restart. Pause in Timeline to scrub. Game view uses the scene materials. The MP4s have the finished Standoff shading and sound. **Render 07** writes shaded frames to `Library/Cork/07/`.

- Reopened the isolated scene. All 95 output tracks resolved, with one listener, no missing scripts or invalid materials and a 9.5-second Timeline. Both replay commands restarted and crossed two loop boundaries. The muzzle-to-wrist offset stayed at 0.004 world units from 455 through 569. The feet stayed fixed.
- Added a warm-up pass for cuts and seeks after finding a transient ground shadow. Repeated Shot 07 seeks matched sequential frames byte for byte. CelRendering restored. Unity compilation passed. The two new Console errors were unsupported CLI status queries. The runtime dotnet build passed with warnings. No cartoon references in 82 full scenes, 11 demo scenes, their dependencies or Addressables groups. No player builds run.
- H.264 portrait 1080 × 1920, 60 fps, stereo 48 kHz AAC. The shot, join and cumulative cut decode to 90, 150 and 570 frames. Decoded sound matches the cue mixes at zero lag. Live Editor speaker output was not checked. Frames 0–179 and 330–419 match the preceding cut exactly.

## 06 · Just a moment · v02 · Revised at the user's request

[Faster punch](Shot-06-v02.mp4) · [Contact at 452](Shot-06-v02.png)

Frames 420–479 inclusive. The user approved the eye study and requested a punch in place of the casual reach before continuing to 07. Retained the tilt, drew the fist back, turned the shoulders, accelerated into contact and added a short camera push, thump and elastic recoil. The wrist seals by 455. The rubber pop and muffled charge follow the strike. The original take is preserved below.

## Approved eye study · v02 · Applied to the isolated cartoon

[Hero comparison](Eye-study-v02/Hero.png) · [Revised 03](Shot-03-v02.mp4) · [Open goblin eyes](Shot-03-v02.png) · [Revised 04](Shot-04-v04.mp4) · [Hero close-up](Shot-04-v04.png)

The cartoon now uses recessed sockets, curved skin-coloured lids, warm shaded sclera and animated dark pupils in 04, 06 and 07. Changes are local to the film. The goblins' dark lid curves appear only during the closed high five at 205–225. Their open eyes stay clear through the landing, nudge and reaction. The approved art, timings and sound outside these revisions are preserved. Pre-revision assets and frames are backed up in `Library/Cork/Before07/`.

## 06 · Just a moment · v01 · Superseded by v02

[Shaded shot with sound](Shot-06-v01.mp4) · [Wrist seal, frame 473](Shot-06-v01.png) · [Revised 05 into 06](Shot-05-06-v01.mp4) · [Cumulative cut](Through-06-v01.mp4)

Frames 420–479 inclusive, 7.000–8.000 seconds. The Timeline ends here. Wait for explicit approval before Shot 07.

The hero tilts his head and closes his right hand before he bends. His wrist follows a continuous reach along the muzzle axis. The knuckles enter near 454, the opening contracts and the rim settles against his wrist at 467. Both characters stay planted. The wristband remains outside. The side view uses the original PlayerModel and Heavy idle pose with keyed fingers, arms, legs, head and gaze. A local blend shape stretches the regular Shooter's lip. The charge uses the previous violet effect and goes dark as the hand enters. The two-shot keeps the fallen moustache slat, hides the background goblins and other fragments, and uses two additional foundry vent instances on the rear wall.

- Rubber pop at 463 from the local conversion of 245645__unfa__cartoon-pop-clean.flac, followed by a low-pass mix of MushroomWindup and WizardProjectileLoop at 464. No strike sound. Verified decoded stereo cues against the offline mix at zero lag. Live Editor speaker output was not checked.
- The 60-frame shot, 150-frame incoming cut and 480-frame cumulative cut are 1080 × 1920, H.264, 60 fps, 48 kHz stereo AAC. The first 420 decoded frames match the revised cut and the earlier audio differs by less than 0.00002 full scale after AAC encoding.
- Checked the side cut and enlarged contact frames, shadows, both soles and wrist alignment. Fourteen separate seeks agreed with sequential renders within two channel levels. Saved and reopened in isolation. All 79 outputs resolve. CelRendering restored. No new Console errors or cartoon references in 82 full and 11 demo scenes or Addressables. No player build run. Verified restart and two loop boundaries on each new replay command. Unity compilation and dotnet build passed with warnings.

Open `Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity` alone in Agent A in Edit Mode. The adjacent `Put a Cork in It!.playable` is bound to the scene director. Set Game view to 9:16, unlock Timeline and select **Crowd Punch → Cartoons → Put a Cork in It! → Replay 06** or **Replay through 06**. Select again to restart. Pause Timeline to scrub. Game view uses the scene materials. **Render 06** writes the shaded PNGs to `Library/Cork/06/`.

## 05 · Take cover · v02 · Revised before 06 as requested

[Shaded shot with sound](Shot-05-v02.mp4) · [Open red eyes](Shot-05-v02.png) · [Incoming cut](Shot-04-05-v02.mp4) · [Cumulative cut](Through-05-v02.mp4)

Frames 330–419 inclusive. The closed-eye lines now wait for closure instead of scaling up over open red eyes. The visible change is confined to 383–390. The cumulative audio through 05 matches the earlier version.

## 04 · Double take · v03 · Revised before 06 as requested

[Shaded shot with sound](Shot-04-v03.mp4) · [Portrait](Shot-04-v03.png) · [01A comparison](Match-01A-04-v03.png) · [Incoming cut](Shot-03-04-v03.mp4) · [Cumulative cut](Through-04-v03.mp4)

Frames 270–329 inclusive. Recessed the eyes and reduced their depth to 40% while keeping their outline, raised brow and glance. Only the hero close-up changed. Earlier takes remain available.

## 05 · Take cover · v01 · Superseded by v02

[Shaded shot with sound](Shot-05-v01.mp4) · [Charge, frame 413](Shot-05-v01.png) · [Revised 04 into 05](Shot-04-05-v01.mp4) · [Cumulative cut](Through-05-v01.mp4)

Frames 330–419 inclusive, 5.500–7.000 seconds. The user requested the eye fixes and continuation through 06 only.

Both goblins point. The regular Mushroom Shooter turns in two steps, plants at 355 and 368, draws a large breath and braces. Pip and Moss grin and cover their own ears at 386 and 390. The camera looks down far enough to reveal the exchanges of support. The fallen moustache slat stays on the paving. Violet particles draw inward and the pale core stays on the lip. The radial meshes use the game’s ProjectileMushroomBeam shader and NormalMushroomBeamColor. No shot is fired.

- Verified both planted soles, step height, four hand contacts against the posed ears and glow alignment. Checked the incoming cut, depth and shadow edges. Fourteen separate seeks agreed with sequential renders within one channel level. CelRendering restored.
- The inhale uses a trimmed, reversed cartoon-local copy of 80-CC0-creature-SFX/breath.ogg at 368. MushroomWindup.wav starts at 401. Nine cues in all. Decoded sound matched to within one 48 kHz sample in the tested windows. Live Editor speaker output was not checked.
- The shot, incoming cut and cumulative file contain 90, 150 and 420 frames at 1080 × 1920, H.264, 60 fps with stereo AAC at 48 kHz. Decoded frames and audio through 04 v02 are unchanged. Resolved duplicate names for a sound source and track during setup. All 22 earlier serialized audio tracks match the backup.
- Saved and reopened alone. All 69 Timeline outputs resolve, including the Impact reference. The Console retains two duplicate-name errors from before the correction. No cartoon dependencies in the 82 full or 11 demo scenes and no matching Addressables references. No player build run. Checked restart and two loop boundaries on Replay 05 and Replay through 05. Unity compilation and dotnet build passed with warnings.

Open `Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity` alone in Agent A in Edit Mode. The adjacent `Put a Cork in It!.playable` is bound to the scene director. Set Game view to 9:16, unlock Timeline and select **Crowd Punch → Cartoons → Put a Cork in It! → Replay 05** or **Replay through 05**. Select again to restart. Pause Timeline to scrub. Game view uses the scene materials. **Render 05** writes the shaded PNGs to `Library/Cork/05/`.

## 04 · Double take · v02 · Revised before 05 as requested

[Shaded shot with sound](Shot-04-v02.mp4) · [Frame 323](Shot-04-v02.png) · [01A comparison](Match-01A-04-v02.png) · [Incoming cut](Shot-03-04-v02.mp4) · [Cumulative cut](Through-04-v02.mp4)

Frames 270–329 inclusive. Recessed the eyes, lowered and angled the lids, warmed the whites, enlarged the pupils and offset the brows. A small head tilt follows the glance to suggest slight confusion. Kept the match with 01A and retained the walk, nudge and sound. Checked the join and seven separate portrait seeks. The preceding 270 frames and decoded audio are identical to the approved 03 cut.

## 04 · Double take · v01 · Superseded by v02

[Shaded shot with sound](Shot-04-v01.mp4) · [Portrait, frame 309](Shot-04-v01.png) · [01A and 04 side by side](Match-01A-04-v01.png) · [Incoming cut](Shot-03-04-v01.mp4) · [Cumulative cut](Through-04-v01.mp4)

Frames 270–329 inclusive, 4.500–5.500 seconds. The user requested a less startled expression and continuation to 05.

Pip nudges Moss at frame 279. At 288 the camera cuts to the walking hero for 42 frames. The framing is tighter than the board to match the charcoal face in 01A. Compare 020 and 309 for head width and moustache height. PlayerModel uses Heavy@WalkForward with local pose adjustments, a broader, shorter head, lifted brow and modeled eyes for an innocent glance. The source prefab and clips are unchanged.

- The step, nudge, squeak and landing start at 278, 279, 280 and 287. The two footfall layers start at 315. Verified the nudge against the posed meshes and checked foot placement. The decoded MP4 cues match the mix at zero lag. Live Editor speaker output was not checked.
- Saved and reopened alone. Checked all 54 Timeline outputs including the Impact reference on the control clip, the incoming cut, contact, occlusion, shadow stability, restart and two loop boundaries on each new replay command. Twelve seeks matched sequential renders within one channel level. CelRendering restored.
- Shot, incoming and cumulative cuts have 60, 150 and 330 frames at 1080 × 1920, H.264, 60 fps, 48 kHz stereo AAC. The first 270 decoded frames and audio samples through 4.5 seconds match the approved cut exactly.
- Unity compiled and the dotnet build passed with warnings. Console history includes Pipeline command and reload errors and an Animator removal attempt during setup. Verified the saved hero has no gameplay scripts. No cartoon dependency found across 82 full and 11 demo scenes or in Addressables. No player build run.

Open `Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity` alone in Agent A in Edit Mode. The director uses the adjacent `Put a Cork in It!.playable`. Set Game view to 9:16, unlock Timeline and select **Crowd Punch → Cartoons → Put a Cork in It! → Replay 04** or **Replay through 04**. Select again to restart. Pause Timeline to scrub. Game view uses the scene materials. **Render 04** writes the shaded PNGs to `Library/Cork/04/`.

## 03 · High five · v01 · Approved

[Shaded shot with sound](Shot-03-v01.mp4) · [High five and cap contact, frame 214](Shot-03-v01.png) · [Incoming cut](Shot-02-03-v01.mp4) · [Cumulative cut](Through-03-v01.mp4)

Frames 180–269 inclusive, 3.000–4.500 seconds. The user approved this take and requested Shot 04 only.

The cut starts from the same world positions and flying timber as the last frame of 02. The camera pushes in as the goblins spring together. The Shooter turns in the air with eyes squeezed shut. At frame 214, 34 frames into the shot, the palms meet and the painted slat lands on the cap. The slat bounces, rides the cap down, slides off to screen right and settles on the paving. The wider angle keeps the falling debris in view. Local expression meshes and adjusted cuffs leave the game assets untouched.

- The clap and cap tap start together at 214. Goblin A's laugh starts at 195. The landing accents fall at 232 and 237 and the slat hits the paving at 261. Decoded stereo sound matched the offline mix at zero lag. Live Editor speaker output was not checked.
- Saved and reopened. Verified contact and shadows in the incoming cut and close-ups, all 42 Timeline output tracks, restart and two loop boundaries on each replay command. Fourteen nonsequential frames matched the sequential shaded render exactly. CelRendering was restored.
- Shot, incoming and cumulative MP4s have 90, 180 and 270 frames respectively at 1080 × 1920, H.264, 60 fps, 48 kHz stereo AAC. The first 180 frames and decoded audio in the cumulative file match the revised opening exactly.
- Unity and dotnet compilation passed with existing warnings. The Console also recorded a Unity Pipeline request aborted during reload. No cartoon errors found. No cartoon dependencies in the 82 full or 11 demo scenes, no matching Addressables references and no player build run.

Open `Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity` alone in Agent A in Edit Mode. The director uses the adjacent `Put a Cork in It!.playable`. Set Game view to 9:16, unlock Timeline and select **Crowd Punch → Cartoons → Put a Cork in It! → Replay 03** or **Replay through 03**. Select again to restart. Pause Timeline to scrub. Game view uses the scene materials. **Render 03** writes the shaded PNGs to `Library/Cork/03/`.

## 02 · Test fire · v02 · Revised before 03 as requested

[Revised shot](Shot-02-v02.mp4) · [Frame 143](Shot-02-v02.png) · [Incoming cut](Shot-01B-02-v02.mp4) · [Opening through 02](Through-02-v02.mp4) · [Isolated effect reference](Reference-02-v02.mp4) · [Reference still](Reference-02-v02.png) · [Comparison](Match-02-v02.mp4)

Frames 90–179. The user requested a larger background and continuation through 03 only. Enlarged the Chapter 2 foundry structure by a factor of 1.96, repositioned the pipework and adjusted the paving and furnace vents for the wider view. The camera, character animation, sound and 15-frame game beam are unchanged. Rechecked the game emitter and impact. Shot 03 uses the same enlarged set. Previous scene backup in `Library/Cork/Before03/`.

## 02 · Test fire · v01 · Superseded by v02

[Shaded shot with sound](Shot-02-v01.mp4) · [Incoming cut](Shot-01B-02-v01.mp4) · [Cumulative cut](Through-02-v01.mp4) · [Frame 143](Shot-02-v01.png)

[Game effect at frame 143](Reference-02-v01.png) · [Isolated Unity effect capture](Reference-02-v01.mp4) · [Game and cartoon side by side](Match-02-v01.mp4)

Frames 90–179 inclusive, 1.500–3.000 seconds. The first review requested a larger foundry background. The moustache slat is still airborne. Its launch at frame 143 uses world velocity (0.49, 6.53, −3.35) and gravity 9.81. Preserve the actual last keyed pose and the Shooter's mark (0.67, 0, −4.39) for continuity.

The elevated diagonal angle keeps the nozzle and full beam in view. Pip on the left points. Moss braces. The regular EnemyMushroomShooter visual uses Mushroom Shooter 01, MushroomShooter.mat and the No Root Projectile Attack source, retimed to discharge on source frame 11. Both troopers use the EnemyBaseline visual with the maces removed. The wider view extends the Chapter 2 foundry paving and workshops. The shot uses the supplied Standoff finish.

- Beam on frames 141–155. The editor capture ran MushroomLanePresentation and ComicImpactPool in isolation using the animated mouth and normal materials. The comparison shows the game effect on the left. The cartoon uses separate keyed mesh samples with the actual ProjectileMushroomBeam and CombatFeedback shaders. Geometry, UVs, colors and timing agreed across all 15 frames within 0.0001 world units. NormalMushroomBeamColor is (0.69838, 0, 1), radius 0.55. CombatVfxLibrary.MushroomBeamImpact resolves to SnakeSever.prefab, sampled locally with seed 123. No live match or gameplay bridge.
- Frame 95 uses GoblinTrooper/A02-Still-standing, 122 uses footstep_concrete_003, 125 uses MushroomWindup, 141 uses MushroomFire and 142 uses wood_breaking_01. Verified the decoded stereo AAC against the mix with zero sample lag at all five cues. The live Editor speakers were not checked.
- Saved and reopened. Verified bindings, the incoming cut, two loop boundaries and restart, contact throughout discharge and the restored CelRendering profile. At a direct loop boundary Unity can briefly report zero before the replay command returns to 1.5 s. Twelve nonsequential renders differed by at most 2/255 in individual channels. All three reviews are 1080 × 1920 H.264 at 60 fps with 48 kHz stereo AAC, containing 90, 141 and 180 frames. Earlier decoded frames and cumulative audio match exactly.
- The full and demo lists contain 82 and 11 scenes. No cartoon dependencies or Addressables entries found. No player builds run. Unity compilation and dotnet build passed. Console errors concerned an unavailable editor status command and an interrupted Unity Pipeline request on reload. No cartoon errors found.

Open `Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity` alone in Agent A in Edit Mode. The adjacent `Put a Cork in It!.playable` is bound to the scene director. Set Game view to 9:16, unlock Timeline and select **Crowd Punch → Cartoons → Put a Cork in It! → Replay 02** or **Replay through 02**. Select again to restart. Pause Timeline to scrub. Game view uses the scene materials. **Render 02** writes finished PNGs to `Library/Cork/02/`.

## 01B · Homemade boxer · v02 · Revised before 02 as requested

[Corrected pullback](Shot-01B-v02.mp4) · [Opening through 01B](Shot-01A-01B-v02.mp4) · [Frame 89](Shot-01B-v02.png)

Frames 39–89. The user requested the repair and continuation through 02 only. Trimmed the braces against the center post and runners, recessed the surfaces and reseated their pins. Checked moving close-ups and confirmed identical decoded audio to v01. The approved 01A remains unchanged. The pre-02 scene backup is in `Library/Cork/Before02/`.

## 01B · Homemade boxer · v01 · Superseded by v02

[Shaded 01B with sound](Shot-01B-v01.mp4) · [Incoming join and cumulative cut](Shot-01A-01B-v01.mp4) · [Frame 89](Shot-01B-v01.png)

Frames 39–89 inclusive, 0.650–1.500 seconds. The first review identified flicker where the braces met the center post.

The camera continues the approved dolly. The opening showed bare post, so the whitewashed vest slides up into the reveal. The two wooden arms flex three frames apart, overshoot, wobble and hold the final pose from frame 84. The wider view adds a second foundry bay, gantry ends and clearer paving. The two short cues are wood_hit_06 at frame 55 and impactWood_light_002 at frame 66.

Open `Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity` alone in Agent A, in Edit Mode. The director uses the adjacent `Put a Cork in It!.playable`. Set Game view to 9:16, unlock Timeline and choose **Crowd Punch → Cartoons → Put a Cork in It! → Replay 01B** or **Replay 01A + 01B**. Repeat to restart. Pause in Timeline to scrub. Game view uses the scene materials. Use the MP4s for the Standoff finish and verified sound. **Render 01B** writes to `Library/Cork/01B/`.

- Saved and reopened. Verified all nine bindings, repeated passes, random seeks, restart and two loop boundaries on each menu command. Checked base contact and fist clearance, all reveal frames, the incoming join and enlarged moving shadows. Eight nonsequential renders matched the sequential results exactly. The original rendering profile was restored.
- All 39 approved PNGs rendered identically again. The combined MP4 preserves decoded 01A frames and audio samples exactly and includes the 51 new frames. Both H.264 exports are 1080 × 1920 at 60 fps with 48 kHz stereo AAC. The new sounds peak at global frames 56 and 66. Live Editor speaker output was not verified.
- No new Console errors. Unity and dotnet compilation passed with existing warnings. No references from the 82 full or 11 demo scenes, their dependencies or 34 Addressables groups. No player builds run. The 01A backup is in `Library/Cork/Approved-01A-v01/`. Only the cartoon, editor adapter and review folders changed.

## 01A · The likeness · v01 · Approved

[Shaded take with sound](Shot-01A-v01.mp4) · [Frame 13](Shot-01A-v01.png) · [Standoff](Standoff.json)

Frames 0–38 inclusive. Approved by the user. There is no incoming cut. The approved range ends at 0.650 s. The original MP4 and PNG remain unchanged.

### Performance and sources

The face tips to 7.3° on frame 14, rocks back to 1.8° at 24 and settles as the camera starts easing out. The body stays hidden. The four chipped pine slats carry one continuous custom charcoal drawing based on project Stylized_Wood_Planks_002. The moustache slat is independent. The iron is a local variation on Chapter One’s Dark iron rivets. The foundry uses Campaign 11 workshop, flue, copper header and flanges with Chapter 2 painted surfaces, a Campaign 15 service bridge and local lit vents. The vents replace the board’s painted fire. The frame uses a softer background and more front-facing view of the drawing.

One cue from `Assets/CrowdPunch/SFX/100-CC0-wood-metal-SFX/wood_squeak_01.ogg` begins on frame 6 at gain 0.58. No speech or music. The regular Mushroom Shooter, its violet beam and the explosion belong to later reviews. Their gameplay bindings were inspected only. Compare against gameplay at 02 and 10.

### Replay

In Agent A open `Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity` alone in Edit Mode. Choose a 9:16 Game view and unlock Timeline. Use **Crowd Punch → Cartoons → Put a Cork in It! → Replay 01A**. Repeat to restart. Pause in Timeline to scrub. The director binds the adjacent `Put a Cork in It!.playable` with tracks for the portrait, camera and creak. Game view plays scene materials. The MP4 has the finished shading and verified sound.

**Render 01A** in that same submenu writes the shaded frames under `Library/Cork/01A/`. Use the shot-local editor adapter at `Assets/CrowdPunch/Scripts/Editor/Cartoons/PutACorkInIt/`. The export uses the supplied Standoff preset, camera-rendered foundry, shared depth for the dummy, four supersamples and the temporary 8192 shadow profile with four cascades and High soft filtering. The original CelRendering profile was restored.

### Checks

- Reopened in isolation. All three bindings resolved, no missing scripts or materials, one listener and no gameplay components. Repeated and out-of-order Timeline samples agreed exactly. The slats stay flush with the post. Checked the menu restart, two loop boundaries and pause at zero after correcting first-refresh recovery.
- Inspected all 39 frames and enlarged rivet edges. Random seeks to 38, 0, 20 and 13 produced byte-identical PNGs to the sequential pass. No visible shadow jumps. H.264, 1080 × 1920, 60 fps, 39 distinct decoded frames. Both streams last 0.650 s. Decoded stereo AAC at 48 kHz matches the source delay of 4,800 samples on each channel and peaks on frame 19. Live Editor speaker output was not verified.
- Full scene registration matches the catalog. Full selection covers 82 scenes and 6,557 dependencies. Demo covers 11 scenes and 1,135 dependencies. No cartoon references in either, no project Build Profiles and no new entries in 34 Addressables groups. No player builds run.
- Unity compilation passed. The runtime dotnet build passed on a single-worker retry with existing warnings. The Console retained an earlier unsupported Pipeline status command error, with no new errors. No package changes. CLI 1.4.0 flagged older Pipeline command names and suggested a skill install. Used the bundled guidance and installed commands.
- Agent A began clean at `7d3e060f7` on `audit-a`, Unity 6000.6.11f1. To return to that state set aside only this cartoon’s new asset, editor and review directories and the matching Unity metadata. Previous films, source assets, build lists and global settings are unchanged.

Unity references consulted included using-unity, unity-cli, unity-pipeline, worktrees.md, common-workflows.md, integration-advanced.md, diagnostics-maintenance.md, build-run-test.md, connectivity.md, scripts.md, runtime.md, build-and-compilation.md and editor-lifecycle-and-observability.md.
