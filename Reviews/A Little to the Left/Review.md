# A Little to the Left

## Review 07 v04 — Goblin grip and cuffs

**Awaiting final approval.** [Full cartoon with sound](Panels-01-07-v04.mp4) · [Half-speed hand comparison](Panels-01-07-v04-Grip-comparison.mp4) · [Mace grip](Panels-01-07-v04-Mace.png) · [Thumbs-up](Panels-01-07-v04.png) · [Quarter-speed launch](Panels-01-07-v04-Launch-slow.mp4)

The comparison shows v03 on the left and v04 on the right, cropped to Panels 2 and 5. The lead now turns his wrist with the mace. The handle narrows under the fingers and widens again outside the grip. All three goblins wear the spiked cuffs farther up their forearms. Pip and Skip raise their thumbs without folding their hands back into the cuffs. Their corrected wrist poses carry into the launch. The changes use cartoon-only meshes and keys. The gameplay assets, fighter, cameras, village, Standoff look, export shadow filtering and sound are unchanged.

Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` alone in Edit Mode. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay Standoff** for frames 0–719 with sound. Pause **A Little to the Left** in Timeline and enter 236 for the mace grip, 552 for the raised thumbs or 695 for the release. The goblin keys are on **Lead**, **Pip** and **Skip** under **Continuous - cast and village**.

Checked the skinned hand, cuff and mace triangles at every output frame. Verified the three contacts at 690, 697 and 703, the 30-frame hold, 26 track bindings, seeking and two menu loops. The 1080 × 1920 export has 720 frames at 60 fps and preserves the AAC stream from v03. Checks and backup files are under `Library/CartoonBoard/Grip04`.

## Review 07 v03 — Punch preparation and leather wristbands

**Awaiting final approval.** [Full cartoon with sound](Panels-01-07-v03.mp4) · [Side-by-side comparison](Panels-01-07-v03-Guard-comparison.mp4) · [Ready pose](Panels-01-07-v03-Guard.png) · [Wrist close-up](Panels-01-07-v03.png) · [Launch at quarter speed](Panels-01-07-v03-Launch-slow.mp4)

The comparison shows v02 on the left and v03 on the right, with Panels 1, 4 and 6 at normal speed and no sound. The hero turns his shoulders, draws back his right elbow and leads with his left hand. The pose starts from the gameplay Cross Punch cooldown pose. The forearm angles keep the fist inside the portrait frame. Panel 4 holds the wind-up and Panel 7 returns to the original punch by frame 689. Two modeled leather bands with buckles cover the painted wrists wherever they appear, including Panel 6. The shared fighter model and gameplay clips are unchanged.

Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` alone in Edit Mode. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay Standoff** for frames 0–719 with sound. Pause **A Little to the Left** in Timeline and enter frame 90 for the guard, 450 for the lineup, 654 for the wrist or 684 for the swing. The hero clips are under **Continuous - cast and village → Hero**.

Checked the reopened scene, all 26 track bindings, two complete Timeline passes, out-of-order seeks, two menu loops and the three contacts at 690, 697 and 703. No missing meshes or materials. The film retains the Standoff look, v02 export-only shadow filtering and identical AAC audio. Verified 720 frames at 1080 × 1920 and 60 fps, including the still hold at 654–683 and 36 distinct launch frames. Local checks and backups are under `Library/CartoonBoard/Guard03`.

## Review 07 v02 — Shadow edges

**Awaiting final approval.** [Full 12-second cartoon](Panels-01-07-v02.mp4) · [Opening shadow comparison](Panels-01-07-v02-Shadow-detail.mp4) · [Frame 66](Panels-01-07-v02.png)

The director flagged shimmer along the cast shadow below the hero’s left wrist. This export uses four shadow cascades and high-quality soft shadow filtering for the village. The comparison shows the first three seconds at twice the crop size, with v01 on the left and v02 on the right. The camera, cel shading, performance, cuts and sound timing are unchanged.

All seven shots were rendered from the Unity scene at 1080 × 1920 and 60 fps. The 720-frame export retains the original AAC audio stream, the 30-frame still hold and all 36 distinct launch frames. The shadow settings apply only to the export. Game view and Look Studio retain the project defaults. The render and verification scripts are in `Library/CartoonBoard/Shadow02`.

## Review 07 — Liftoff

**Awaiting final approval.** Panels 1–6 are approved through frame 683. Panel 7 covers frames 684–719 (11.4–12 seconds). The film ends in motion.

[Full 12-second cartoon](Panels-01-07-v01.mp4) · [Panels 6–7 with sound](Panel-07-Liftoff-v01.mp4) · [Silent quarter speed from frame 654](Panel-07-Liftoff-v01-Quarter-speed.mp4) · [Frame 719](Panel-07-Liftoff-v01.png)

The hero snaps his right fist through the lead at 690. A single crack and a white and gold flash mark contact. The club starts spinning free at 695. The lead catches Pip at 697 and Pip catches Skip at 703. The camera tilts up as the three tumble apart. This angle brings the hero and spectators closer along the same village lane. The flash and air strokes use keyed meshes so they replay consistently when seeking. The one impact cue layers existing Kenney punch and plank effects with a short swish. The [Standoff look](Looks/Standoff.json) is unchanged.

Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` alone in Edit Mode. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay Standoff** to play all 12 seconds with sound. Pause **A Little to the Left** in Timeline, enter 600 for the incoming cut or 684 for the punch, then press Play through 719. **07 - Liftoff** holds the cut, tilt and crack. **Continuous - cast and village** holds the poses, travel, flash on Startle and air strokes on Dust. For a silent shaded loop, choose **Crowd Punch → Cartoons → Panel 7 Look Studio**, load Standoff.json if needed, select **07 Liftoff** or **01 - 07 All** and choose **Render loop**.

The 1080 × 1920, 60 fps full export preserves all 684 previously approved picture frames exactly. Checked the normal and quarter-speed cuts, sound timing and all 36 new frames. Fresh Unity comparison renders matched at 236, 325, 453, 552 and 654. At 68 three channel values differed by one. Reimporting the original breeze introduced a slight drift in the hold, so the final constant breeze key now starts at 654. Frame 683 differs from the drifting sample by at most five levels in 51 channel values. All 1,018 transforms and the facial weights now hold still for 654–683.

Verified in a separate Unity 6000.6.11f1 copy after reopening. Checked all 26 bindings, two 720-frame passes, out-of-order seeks, two complete menu loops, all Look Studio ranges and mesh positions at each contact. No missing meshes, materials, Console errors or cartoon-related warnings. Checked campaign and demo selection, all 82 build scenes and tracked references for isolation. The runtime C# build passed. No player builds run. Backup, checks and scripts are under `Library/CartoonBoard/Liftoff01`. Unity CLI and Pipeline references include integration-advanced, connectivity, editor-lifecycle-and-observability, scenes, animation, scripts and runtime.

## Review 06 — Oh.

**Approved.** Panel 6 v01, frames 600–683 (10–11.4 seconds). The director requested the same shading and background for Panel 7 and a full review cut. The notes below describe the six-panel version.

[Watch the cut from Panel 5](Panel-06-Oh-v01.mp4) · [Watch Panels 1–6](Panels-01-06-v01.mp4) · [Frame 654](Panel-06-Oh-v01.png)

The 2.8-second review starts at frame 516 with the thumbs-up and ping. The lead turns back, looks down at the cocked fist and sinks. His ears droop and a single sweat drop slips down his temple. Panel 6 is silent. The camera, cast and village freeze together for frames 654–683. There is no contact.

The [Standoff look](Looks/Standoff.json) and village carry over. The camera looks down more steeply than the drawing to frame the fist and keep both ears clear during the turn. The hero is repositioned for this angle. The lead keeps his club, which briefly extends beyond the left edge. His original rig has fixed ears and eyes, so the Lead track animates three blend shapes on a cartoon-only copy of his mesh.

In Edit Mode, open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` alone. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay Standoff** and pause **A Little to the Left** in Timeline. Enter 516 for the cut or 600 for the reaction and press Play through 683. **06 - Oh.** holds the camera cut. **Continuous - cast and village** holds the acting, Startle and Breeze tracks. For the shaded loop, choose **Crowd Punch → Cartoons → Panel 6 Look Studio**, load Standoff.json if needed and choose **Render loop**.

Verified in a separate Unity 6000.6.11f1 copy after saving and reopening. Checked 23 bindings, two 684-frame passes, out-of-order seeks, two menu replay loops and all Look Studio ranges. Both feet stayed planted and the actors remained separated. Comparison renders at 68, 236, 325, 453, 552 and 599 matched exactly. The full 1080 × 1920, 60 fps MP4 preserves the first 600 picture frames. Both exports have 30 identical final frames and silent Panel 6 audio.

No missing meshes or materials, Console errors or cartoon-related warnings. Checked campaign and demo scene selection, all 82 build scenes and tracked production references for isolation. The runtime C# build passed. No player builds run. Backup, checks and scripts are under `Library/CartoonBoard/Oh01`. Unity CLI and Pipeline references include integration-advanced, connectivity, editor-lifecycle-and-observability, scenes, animation, scripts and runtime.

## Review 05 — Moral support

**Approved.** Panel 5 v01, frames 516–599 (8.6–10 seconds). The director requested the same shading and background for Panel 6. The notes below describe the five-panel version.

[Watch Panels 3–5 with the revised sidesteps](Panel-05-Moral-support-v01.mp4) · [Watch Panels 1–5](Panels-01-05-v01.mp4) · [Frame 552](Panel-05-Moral-support-v01.png)

The director asked for a sound on every sidestep. The landings occur in Panel 3, before the high camera cuts in at frame 420. **03 - Two eager helpers → SFX - Sidesteps** now covers Pip at 333 and 364, Skip at 345, 373 and 401, and the lead stepping back into line off camera at 356. His cue is quieter. The lead's original Panel 2 squeak remains at 229. Panel 4 has planted feet and stays quiet. The older exports preserve the earlier mix.

The five-second review starts at frame 300. Panel 5 looks past the lead's ear as Pip and Skip lean in opposite directions, grin and raise their thumbs. A single synthesized ping at frame 550 accompanies the yellow marks. They give a small synchronized nod and hold the pose as the lead starts turning back. The camera sits a little higher than the drawing to keep both thumbs visible. The same village, breeze and [Standoff shading](Looks/Standoff.json) continue.

Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` alone in Edit Mode with the Game view at 9:16. Choose **Crowd Punch → Cartoons → Replay Standoff** for all ten seconds with sound. Pause **A Little to the Left** in Timeline, enter 300 for the revised steps or 516 for Panel 5, then press Play through 599. The **05 - Moral support** group contains the cut and ping. **Continuous - cast and village** holds the acting, breeze and Startle track for the yellow accents. For a silent shaded loop, open **Crowd Punch → Cartoons → Panel 5 Look Studio**, load Standoff.json if a different look is open and choose **Render loop**.

Verified in an isolated Unity 6000.6.11f1 copy after saving and reopening. Checked all 22 bindings, audio clip starts, two 600-frame passes, out-of-order seeks, two replay loops and each Look Studio range. Checked foot contact, the portrait framing, the incoming cut and both 1080 × 1920, 60 fps exports. The full MP4 preserves all 516 approved picture frames exactly. Separate comparison renders matched at frames 453 and 515. Frames 68, 236 and 325 showed small differences of at most two channel levels. No missing meshes, materials, Console errors or cartoon-related warnings. No tracked production references or dependencies from the 82 build scenes. Checked campaign and demo scene selection. No player builds run. The runtime C# build passed. Backup, scripts and logs are under `Library/CartoonBoard/Support01`. Unity CLI and Pipeline references include integration-advanced, connectivity, editor-lifecycle-and-observability, scenes, animation, scripts and runtime.

## Review 04 — Perfect alignment

**Approved.** Panel 4 v01, frames 420–515 (7–8.6 seconds). The director requested the same shading and background for Panel 5 and a sound on each sidestep leading into the reveal. The playback notes below describe the four-panel version.

[Watch the cut from Panel 3](Panel-04-Perfect-alignment-v01.mp4) · [Watch Panels 1–4](Panels-01-04-v01.mp4) · [Frame 453](Panel-04-Perfect-alignment-v01.png)

The preview starts at frame 300. After the two squeaks, the camera cuts high above the cocked right fist. Pip and Skip lower their hands. The lead dips at frame 480 and starts looking over his shoulder at 488. His shoulders follow his head, with the club still in hand. Panel 4 has no added sound.

The goblins keep their Panel 3 marks. This leaves more space between the lead and Pip than in the drawing. The hero is staged closer and slightly left for this angle to center his fist under the three goblins. The village, soft breeze and [Standoff shading](Looks/Standoff.json) continue unchanged.

Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` by itself in Edit Mode with the Game view set to 9:16. Choose **Crowd Punch → Cartoons → Replay Standoff** to play all four panels with audio. Pause **A Little to the Left** in Timeline, enter 420 in the frame field and press Play to review through 515. **04 - Perfect alignment** holds the camera cut. Edit the four performances and breeze on **Continuous - cast and village**.

For the shaded preview, choose **Crowd Punch → Cartoons → Panel 4 Look Studio** and **Render loop**. Use **Load look** with Standoff.json if a different look is open. The Look Studio loop is silent and Game view retains standard shading.

Verified with Unity Pipeline in a separate Unity 6000.6.11f1 copy. After reimporting the composition script and recompiling, the saved look loaded. Saved and reopened the scene, checked all 20 bindings, repeated 516 frames and out-of-order seeks, and ran Replay Standoff for two loops. Tested the range selector and first cached frame of each Look Studio range. Checked foot contact, the club, the incoming cut, sound and the 60 fps exports. The minimum vertical gap between the two rear goblin meshes was 30 pixels at 1080 × 1920. The combined MP4 retains all 420 approved picture frames exactly. In separate comparison renders, frame 299 differed by one level in two color samples. Frames 68, 236, 325 and 419 matched.

No missing meshes or materials, Console errors or tracked production references. A pre-existing PhysicsManager version warning remains. No links from the 82 build scenes. Checked campaign and demo scene selection. No player builds run. The runtime C# build succeeded. The backup, check scripts and logs are under `Library/CartoonBoard/Lineup01`. Unity CLI and Pipeline references consulted include integration-advanced, connectivity, editor-lifecycle-and-observability, scenes, animation, assets-and-files, scripts, build-and-compilation and runtime.

## Review 03 — Two eager helpers

**Approved.** Panel 3 v01, frames 300–419 (5–7 seconds). The director requested the same shading and background for Panel 4. The playback notes below describe the three-panel version.

[Watch the incoming cut and Panel 3](Panel-03-Two-eager-helpers-v01.mp4) · [Watch Panels 1–3](Panels-01-03-v01.mp4) · [Frame 325](Panel-03-Two-eager-helpers-v01.png)

The review starts at frame 240, one second before the cut. The same orchard lane, gentle breeze and [Standoff shading](Looks/Standoff.json) continue. The camera tracks sideways to keep both faces and the footwork separate. The goblins have fixed eyes, so head tilts carry their gaze. Pip stops first. Skip takes one more silent hop behind him. Two shorter versions of the Panel 2 squeak land at frames 333 and 345. The lead moves back into line off camera. At frame 419 all three stand at X = 0, with Z positions 6.17, 11.58 and 14.94.

Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` alone in Edit Mode. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay Standoff** for all seven seconds with audio. Pause **A Little to the Left** in Timeline, enter frame 300 and press Play to review through 419. The **03 - Two eager helpers** group holds the camera, squeaks, paired travel and dust. **Continuous - cast and village** holds the individual performances, lead travel, sweat marks and breeze.

For the shaded, silent preview, choose **Crowd Punch → Cartoons → Panel 3 Look Studio** and **Render loop**. Use **Load look** with the saved Standoff preset if a different look is open. Game view uses standard shading.

Verified in an isolated Unity 6000.6.11f1 copy after saving and reopening. All 19 bindings resolved. Checked all 420 frames twice, out-of-order seeks, two replay loops, each Look Studio range, portrait framing, foot contacts and encoded audio. No missing meshes or materials. The seven-second export preserves all 300 approved video frames exactly. In a separate Unity rerender, frame 68 differed by one level in one color channel at one pixel. Frames 236 and 299 matched. No cartoon dependencies in the 82 build scenes or tracked production references. No player builds run. The Console had one unrelated command lookup error. Unity compilation and the runtime C# build succeeded.

## Review 02 — One careful step

**Approved.** Panel 2 v01, frames 180–299. The director requested the same shading and background for Panel 3. The playback and track notes below describe the two-panel version.

[Watch the incoming cut and Panel 2](Panel-02-One-careful-step-v01.mp4) · [Watch both panels](Panels-01-02-v01.mp4) · [Frame 236](Panel-02-One-careful-step-v01.png)

The review starts at frame 120. The camera cuts at frame 180 and follows the goblin a little as he reaches left. The club stays higher than in the drawing so the toe contact at frame 229 stays visible. The goblin has fixed eyes, so his head carries the eyeline. Two sweat marks accent the contact. His shoulders drop and his chin lifts after his trailing foot catches up. The squeak combines a short edit of the project's CC0 wood_squeak_02 with a synthesized rubber sound. It is the only new audio cue.

Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` by itself. Use **Crowd Punch → Cartoons → Replay Standoff** to play the five seconds with sound. In Timeline, pause, enter frame 180 on **A Little to the Left**, and play to frame 299 to review the step. The **02 - One careful step** group contains the camera cut, camera follow, travel and toe sound. **Continuous - cast and village** holds the lead's skeletal acting, breeze and sweat marks across both shots.

For the shaded version use **Crowd Punch → Cartoons → Panel 2 Look Studio**. A fresh window loads [Standoff.json](Looks/Standoff.json) when available. Choose **Load look** if you have another experiment open. The range menu selects either panel or both for a silent **Render loop**. Timeline and Game view retain their standard shading.

Verified in Unity 6000.6.11f1 in an isolated copy. Saved, reopened, checked 14 bindings and repeated the full 300-frame range and out-of-order seeks. The Timeline menu played through two loops. The Look Studio range selector and first cached frame of each range were checked. Reviewed the encoded cut and sound, measured the feet and club in the portrait camera and checked the 60 fps exports. The longer MP4 retains all 180 approved picture frames exactly. Repeat renders showed minor differences along shadow edges. No missing meshes, materials or links from the 82 build scenes. No tracked production references to the shot GUIDs. No player build run. The Console recorded a CLI command lookup and a Unity AI connection error. Editor compilation succeeded.

## Review 01 — Standoff

**Approved.** Panel 1 v06, frames 0–179, with voice A, the orchard lane and Standoff shading.

### v06 · Orchard lane

[Watch with voice A](Panel-01-Standoff-v06-Orchard.mp4) · [Portrait still](Panel-01-Standoff-v06-Orchard.png) · [Before and after at frame 68](Panel-01-Standoff-v06-Comparison.png) · [Saved look](Looks/Standoff.json)

The windmill, orchard, striped market cart and grassy verges fill out the village while the lead has space to look left. The camera, character animation, startle and audio retain their v05 timing. Both comparison frames use the saved Standoff look. The MP4 uses the exact v05 audio stream.

- Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` by itself. In Edit Mode use **Crowd Punch → Cartoons → Replay Standoff** with the Game tab visible in 9:16. This plays the scene with sound and its normal Game view shading.
- For the rendered style, reopen **Crowd Punch → Cartoons → Panel 1 Look Studio**, choose **Load look** and open `Reviews/A Little to the Left/Looks/Standoff.json`. Use **Render loop** for a silent preview. The MP4 above pairs this style with audio at 1080 × 1920 and 60 fps.
- The **Breeze** track in **A Little to the Left → 01 - Standoff** controls the foliage and mill sails. The cartoon references the original plant meshes without the campaign's elapsed-time wind. Each bush sways by at most 0.66 degrees. Tree movement is smaller, and the sails turn 7.8 degrees in three seconds.

Verified in an isolated Unity 6000.6.11f1 copy after save and reopen. All ten track bindings resolved. Two passes of nonsequential seeks agreed and the frame 68 renders matched byte for byte. Replay Standoff crossed two loop boundaries. Inspected selected portrait frames and checked the MP4 duration, frame count and audio hash. No missing village meshes or materials. No new Console errors after the CLI status lookup error at startup. No cartoon dependencies in the 82 build scenes or references from tracked production assets. Checked the full and demo scene selection code. No player builds run. Unity Pipeline guidance included scene commands, scripts, editor lifecycle and connectivity.

### Panel 1 look experiment

[Watch the Haymaker test with voice A](Looks/Panel-01-Haymaker-v01.mp4) · [Compare at frame 68](Looks/Original-and-Haymaker.png) · [Full portrait](Looks/Panel-01-Haymaker-v01.png)

In Edit Mode choose **Crowd Punch → Cartoons → Panel 1 Look Studio**. The window opens a private copy of the saved shot at frame 68. The Studio view starts from **Village Haymaker - Cartoon**. The Original view renders the shot through its scene camera. Split lets you move the divider. Scrub frames 0–179 below the picture.

- **Lighting** controls the key and fill, self-shadows, texture detail, colour wash and supersampling. Turn off Matte cartoon for rim light and glossy highlights. Keep Crisp lighting and Portrait lighting enabled for the portrait controls.
- **Fighter** and **Goblins** adjust tint, ink, outline, shadow and smoothing on temporary posed meshes. The three goblins share a style. Fighter finish uses the original painted atlas. Eye settings are difficult to see from behind.
- **Village** controls defocus and the tint and opacity of the village. Try a white tint at full opacity for the original background colours. The centre, edge, rays and halftone show through at lower opacity.
- **Render loop** prepares a silent 30 fps preview of the Studio view. The first pass takes time to refine the meshes. It plays automatically once all 90 frames are ready. Stop and resume as needed. Changing a look clears the cache.
- **Save look** before closing the window to keep an experiment as a JSON file in this review's Looks folder. **Load look** can also open [Portrait - Clear Village](Looks/Portrait%20-%20Clear%20Village.json). **Reset to Haymaker** restores the starting settings. **Export PNG** writes the Studio view at 1080 × 1920.

This is a preview and export tool. The Timeline, Game view, source composition and shared materials retain their original settings. The poster's flat background image is replaced by the shot's rendered village with contact shadows. Its layout, text and impact graphics are excluded. The test MP4 uses all 180 frames at 60 fps with v05 audio.

Verified with Unity 6000.6.11f1 in an isolated project copy. The menu, split view, preset reload, reset, cached playback and scene cleanup were exercised. A Marketing Studio header export matched its original hash, and a saved look rendered identically after reload. The editor assembly compiled and the runtime dotnet build passed. Pipeline reported command lookup errors during status checks and a Unity AI relay error during a reload. No tool compilation failure. Guidance included the Unity CLI worktrees and integration references and Pipeline connectivity, scripts, editor lifecycle, build and compilation, and runtime pages.

### Final Panel 1 review v05

[Watch Standoff with voice A](Panel-01-Standoff-v05-Goblin-A.mp4) · [Portrait still at frame 68](Panel-01-Standoff-v01.png)

The lead uses A, Squeaky troublemaker. In `A Little to the Left.playable`, the Flinch clip on SFX - Lead now references `Audio/Flinch - Goblin A.wav` at frames 70–85. The WAV keeps the selected audition's stereo balance and level. The only Timeline change is the clip reference. The scene, animation and remaining sounds are unchanged.

Unity 6000.6.11f1 saved and reopened the scene in an isolated project copy. All nine bindings resolved, the frame 70 seek repeated exactly, and Replay Standoff played A on two consecutive loops. The Console had one CLI command lookup error before verification and no new errors. No links from the 82 build scenes or tracked production assets were found.

The preview pairs the original Unity camera render with the four imported clips at their Timeline start frames. The uncompressed audio matched the A audition sample for sample, and the final MP4 matched the selected audition byte for byte. Verified three seconds at 1080 × 1920 and 60 fps, listened to the encoded mix and inspected seven frames. The previous Timeline is backed up under Library/CartoonBoard/v05/backup. Used Unity Pipeline run_script and console_status with the connectivity, scripts, editor lifecycle and runtime guides listed below.

### Goblin auditions v04

[Compare voices and Panel 1 previews](Goblin-Voices-v04/Compare.html) · [Individual WAV files](Goblin-Voices-v04/Goblin-clips.zip) · [Frame 68](Panel-01-Standoff-v01.png)

The requested higher-pitched options are A (Squeaky troublemaker), C (Cartoon imp) and D (Tiny gremlin). Sound blocked B (Raspy little monster). Each nine-second reel plays startled, confused, nervous, amused, proud and terrified in that order. The eighteen mono WAVs are at 48 kHz. Each set came from an original Sound effects recording with reaction-specific cuts, pitch and timing edits, filtering, fades and level matching.

Only the lead's flinch at frames 70–85 changes between the three MP4s. Compared the uncompressed mix outside that interval against v03 and verified matching H.264 video hashes against the original Unity render, 180 frames at 60 fps, and three-second video and audio streams. Listened to the reels and MP4s and tested comparison playback in Chrome. These are external auditions. The Unity scene, Timeline and project assets are unchanged, so there was no new Unity session or Console check. Awaiting a voice choice and separate Panel 1 approval.

[Watch v03](Panel-01-Standoff-v03-stripped.mp4) · [Compare alternate gasp](Panel-01-Standoff-v03-gasp.mp4) · [Frame 68](Panel-01-Standoff-v01.png)

### Stripped-down sound pass v03

The opening stance, spectator lean and nervous breath are silent. Only the end of the fist raise, the flinch and the two fast head turns have sound. The four individually editable clips are in the shot's Audio folder with a v03 suffix. All original recordings and v02 cue files are preserved. The spectator track is empty.

| Frames | Cue | Source |
| --- | --- | --- |
| 61–69 | Guard up | Third jacket swish from Nox_Sound 495390, layered with swish-9 |
| 70–85 | Flinch | cute_07 alone, with no wood or contact sound |
| 108–116 | Glance left | swish-11, quieter |
| 132–139 | Check fist | swish-12 alone, with the bubble removed |

The comparison MP4 changes only the flinch to a pitch-raised excerpt from esperar 171942. Both supplied recordings are in the shared Cartoons/Audio folder. No music or downloads. Both MP4s use the identical Unity camera video stream from v01. Verified 180 frames at 60 fps, 1080 × 1920 and three seconds of stereo audio. Inspected seven frames and listened to the encoded main mix.

In an isolated Unity 6000.6.11f1 copy, saved and reopened the scene, checked all nine bindings, verified the imported clips and sought back to frame 68 with zero position difference. Replay Standoff crossed two loop boundaries, with output from the fighter and lead only. No new Console errors after an initial Pipeline timeout and command lookup error. The 82 build scenes have no cartoon dependencies. No tracked production references to new audio GUIDs. Scene and animation files are byte-identical to the previous pass.

Unity CLI guidance included worktrees.md and integration-advanced.md. Pipeline guidance included connectivity.md, editor-lifecycle-and-observability.md, scripts.md and runtime.md. Verification used run_script, console_status and ffprobe. The original Timeline with user volume edits is backed up under Library/CartoonBoard/v03/backup.

### Earlier previews

[Watch v02 with sound](Panel-01-Standoff-v02-sound.mp4) · [Compare silent v01](Panel-01-Standoff-v01.mp4) · [Frame 68](Panel-01-Standoff-v01.png)

### Sound pass v02

The picture is identical to v01. The sound test uses short edits of existing clips from `Assets/CrowdPunch/SFX`, with pitch changes, filtering, stereo placement and short room reflections. No dialogue, music or additional downloads. The final breath uses a reversed inhale and a pitched exhale. The tiny gulp uses a shortened bubble sound. There is no footfall for a sidestep or punch contact.

| Start frame | Timeline track | Cue | Source clips |
| --- | --- | --- | --- |
| 3 | SFX - Fighter | Settle | swish-6, breath, footstep_grass_002, impactSoft_heavy_002, wood_cracking_01 |
| 47 | SFX - Fighter | Guard up | swish-9, wood_cracking_03 |
| 58 | SFX - Lead | Flinch | cute_07, wood_squeak_02, impactWood_light_003 |
| 75 | SFX - Spectators | Lean in | ooh, layered at two pitches |
| 106 | SFX - Lead | Glance left | swish-11 |
| 131 | SFX - Lead | Check fist | swish-12, bubble_02 |
| 150 | SFX - Lead | Nervous breath | breath |

The seven editable cues are in the cartoon's Audio folder. Expand **01 - Standoff** to mute a track or move its clips. If the scene was already open, reload it after Unity imports the new audio and bindings. Check Game view's Mute Audio control if the preview is silent.

The separate Unity 6000.6.11f1 Editor reopened the shot and played it using Replay Standoff. All nine bindings resolved, and all three sound sources and the single listener produced audio over the loop test. No new Console errors followed the initial Pipeline command lookup error. The MP4 uses the seven imported stereo clips mixed at their Timeline start frames and the unchanged H.264 video stream from v01. Both streams are three seconds long.

### Silent take v01

[Motion v01](Panel-01-Standoff-v01.mp4) · [Frame 68](Panel-01-Standoff-v01.png)

Silent, 1080 × 1920, 60 fps, 180 frames. The camera stays locked. The hero settles, then lifts his right fist. The lead flinches and pulls his club in. The friends lean in at slightly different times. The lead glances screen left, checks the fist, shifts his weight and breathes. The cut comes before the step.

The game rig has fixed eyes and ears. Head and jaw motion and three brief keyed sweat beads carry the expression. The spectators have their clubs hidden. The hero uses the Heavy Fighter idle pose as a starting point with individually posed fingers, shoulders and arms. The village uses Chapter One scenery and the original game shaders.

## Unity replay

1. Open `Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity` by itself.
2. In Game view choose a fixed 1080 × 1920 resolution or 9:16 aspect.
3. Use **Crowd Punch → Cartoons → Replay Standoff** in Edit Mode. Keep the Game tab visible. The command selects the scene director and starts Timeline at frame 0. Use the Timeline transport to pause, or switch off Preview to leave animation mode.
4. Alternatively, Unity's main Play button starts the scene automatically and loops the three seconds. Stop Play Mode to exit. If Unity still has the earlier scene loaded after the update, reload it first. The assigned asset is **A Little to the Left.playable** and its only group is **01 - Standoff**.

## Playback fix

The first take had Play On Awake disabled. In the isolated Editor, the first refresh of a newly opened Timeline also paused playback at frame zero. The menu command binds the scene instance and checks for that pause. The scene director now uses Play On Awake, Loop and Unscaled Game Time. The six tracks, animation keys, camera, timing, and v01 render are unchanged.

Tested with Unity 6000.6.11f1 in a fresh batch copy. Both the menu command from a closed Timeline and automatic Play Mode advanced through two loop boundaries, with hand height and head angle changing in both. The Console recorded Pipeline command lookup errors and a request timeout during startup and reloads. No cartoon exceptions or compiler errors appeared. The runtime dotnet build passed with existing warnings. Additional Unity guidance covered the Play Mode verification loop and build-and-compilation.md.

## Verification

- Started from clean main at `59d000305` in `C:/Users/pc/Documents/CrowdPunch`. Used Unity 6000.6.11f1 in a temporary batch copy under Library to leave the personal Editor alone. Saved and reopened there, checked the copied files against the originals and verified shared asset contents. The open personal Editor was not used for testing.
- Rebuilt the PlayableDirector graph between passes and evaluated all frames and nonsequential seeks. All 189 animated channels and six track bindings resolved. Sampled hand and head positions matched on replay. Maximum measured goblin foot-bone displacement was 1.81 mm or less. No step, missing material or obvious clipping seen in the reviewed camera frames. Inspected selected frames of the encoded video. No human playback review yet.
- Unity Pipeline reported two command-name lookup errors before authoring, from CLI compatibility checks for editor status. No compilation failure or additional Console errors after the starting cursor. No gameplay scripts, SubScenes, physics, or save flow in the shot.
- No shot dependencies from the 82 build scenes, no project Build Profile assets found, and no tracked production references to new GUIDs. Checked CampaignBuildRegistration and WindowsReleaseBuild. The demo resolves only bootstrap and catalog scenes. No player builds run. No project settings, packages, shared assets or build lists changed.
- Used the Unity CLI guidance for worktrees, diagnostics and maintenance, integration, project opening and closing, and scene editing. Pipeline references included connectivity.md, scripts.md, runtime.md and editor-lifecycle-and-observability.md.
