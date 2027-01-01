# The Safest Place

## Shot 12 · Without the hat · Take v01 · Awaiting review

[Watch the end card](Shot-12-no-hat-v01.mp4) · [Watch the cartoon with this ending](The-Safest-Place-with-Shot-12-no-hat-v01.mp4) · [Portrait still](Shot-12-no-hat-v01.png)

The sunburst rotates steadily behind the supplied logo and **WISHLIST ON STEAM**. This two-second alternative omits the hat, glint, landing pulse and associated sounds. The combined preview keeps the cartoon’s sound and cuts directly from 10B to the silent end card. Verified all 948 frames at 1080 × 1920 and 60 fps.

To render another take without the hat, run these commands from the project root.

```powershell
$src = 'Reviews/The Safest Place/Shot12'
dotnet build "$src/EndCard.csproj" --artifacts-path Library/SafestPlace/12/build -c Release -p:NuGetAudit=false
dotnet Library/SafestPlace/12/build/bin/EndCard/release/EndCard.dll --no-hat
python "$src/Export.py" 2 --no-hat
```

## Shot 12 · One last landing · Take v02 · Awaiting review

[Watch Shot 12 with sound](Shot-12-v02.mp4) · [Watch the cartoon with Shot 12 attached](The-Safest-Place-with-Shot-12-v02.mp4) · [Portrait still](Shot-12-v02.png)

Removed both blue marks above the brim. The sunburst rotates clockwise throughout the two seconds, with a warm ripple timed to the hat landing. The logo, wishlist banner and halftone dots stay fixed. The hat keeps its original fall, bounce and brief gold-band glint.

Verified background motion across all 120 frames and inspected the landing at close range. Both exports retain the original audio packets. The combined preview preserves the first 828 frames of the barrel-corrected cartoon and cuts from 10B directly to 12.

## Shot 12 · One last landing · Take v01 · Superseded

[Watch Shot 12 with sound](Shot-12-v01.mp4) · [Watch the cartoon with Shot 12 attached](The-Safest-Place-with-Shot-12-v01.mp4) · [Portrait still](Shot-12-v01.png)

The supplied Crowd Punch logo stays in place over a halftone burst. The Ranged trooper’s Hat 06 drops onto the C, bounces and settles with a glint. The banner reads **WISHLIST ON STEAM** throughout. The plop lands at local frame 40 and the chime begins at 57.

The standalone card follows the board’s two-second timing. The 15.8-second review cuts directly from 10B to 12, omitting the gameplay placeholder. The original 13.8-second file, scene and Timeline remain untouched. Both new MP4s use 1080 × 1920 at 60 fps with 48 kHz stereo. All 948 decoded frames match the two source videos. The Shot 09 hold remains silent.

### Rendering a new take

The [source files](Shot12/) live outside Assets. Run these commands from the Agent A root in Edit Mode. The example uses take 03. The Unity script opens a disposable preview scene, samples the Ranged model and renders the hat with the Standoff look.

```powershell
$src = 'Reviews/The Safest Place/Shot12'
unity command --caller plugin --skill unity-pipeline --project-path "$pwd" run_script --file "$src/EndHat.cs" --entry EndHat.Run
dotnet build "$src/EndCard.csproj" --artifacts-path Library/SafestPlace/12/build -p:NuGetAudit=false
dotnet Library/SafestPlace/12/build/bin/EndCard/debug/EndCard.dll
python "$src/Foley.py"
python "$src/Export.py" 3
```

## Barrel correction · Complete cartoon v02 · Awaiting final review

[Watch the complete cartoon](The-Safest-Place-v02.mp4) · [Shot 02 v03](Shot-02-v03.mp4) · [Before and after at frame 120](Barrel-comparison-v02.png) · [Shot 02 still](Shot-02-v03.png) · [Shot 10B v02](Shot-10B-v02.mp4) · [Shot 10B still](Shot-10B-v02.png)

The left barrel intersected the village house and its corner post. I moved it beside the crate, from (−2.65, 0, 8) to (−3.32, 0, 7.07). Its bounds clear the foundation and crate. Mesh checks also found no intersection with the flowering bush. This single position is the only scene change. The Timeline, cast, cameras, audio and shared village assets are unchanged.

The picture correction follows the old and new barrel positions and their cast shadows through the moving cameras. I composited those areas of the filtered Unity renders over the previous source frames to keep unrelated character shadows stable. This covers Shots 01–04, the edge of 08 and the reverse view in 10B. The previous review files remain available.

All three revised MP4s are 1080 × 1920 at 60 fps with the previous 48 kHz stereo AAC packets copied and checked byte for byte. Shot 02 has 90 frames, Shot 10B has 48 and the full film has 828. The half-second hold remains still and silent. The full and demo scene lists still exclude the cartoon. The original rendering pipeline was restored.

Verified restart and two complete loops in Agent A. All 13 Editor sound meters registered signal. Two CLI status errors occurred while the scene reload dialog was open. After keeping the synchronized live scene, the export and playback checks completed without further errors. Replay steps and scene paths are below. Unity Pipeline references consulted for this correction were *Pipeline Documentation* and *Safety & mutations*.

## Shot 10B and complete cartoon · Take v01 · Superseded by barrel correction

[Watch The Safest Place with sound](The-Safest-Place-v01.mp4) · [Watch Shot 10B](Shot-10B-v01.mp4) · [Watch Shots 10A–10B](Shots-10A-10B-v01.mp4) · [Head scratch](Shot-10B-v01.png) · [Last frame](Shot-10B-end-v01.png)

Shot 10A v01 is approved. Only Shot 10B is new. It runs from frame 780 through 827, 13.00–13.80 seconds. The film ends on the hero searching the lane. Await explicit final approval.

### Performance and sound

The hero tracks the flight upward, scratches behind his head twice and looks left, then right. I framed him full length with a slight push in, leaving room for the wristbands and the dust on both sides. The reverse angle uses temporary copies of the village scenery for the distant end of the lane. His feet stay planted. Five editable cues cover the arm lift, scratches and glances. The last two frames are silent. No dialogue or music.

### Replay and checks

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Its director uses `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. In Edit Mode set Game view to 9:16 and choose **Crowd Punch → Cartoons → Replay The Safest Place**. Game view uses the scene shaders. Use the linked MP4s for the final look and sound. **Crowd Punch → Cartoons → The Safest Place → Render shot 10B (frames 780-827)** writes filtered frames to `Library/SafestPlace/10B`.

- Verified 1080 × 1920, 60 fps and 48 kHz stereo AAC in all three exports. The full film contains 828 frames in 13.8 seconds. The isolated shot contains 48 frames in 0.8 seconds and the ending contains 78 frames in 1.3 seconds. All 780 prior decoded frames match the approved cut. Preserved the previous PCM mix and checked that frames 720–749 decode to identical pictures and digital silence.
- Inspected all 48 frames, magnified wrist and ground shadow crops and the cut from the crash. Mesh checks found fingertip contact on the scratches and no intersections between the loose hand and torso or legs. The hero and both bands stay inside frame.
- Reopened the saved scene in isolation, preserving unsaved Editor changes. Checked 31 tracks, 7,108 animation channels, 81 sound cues, two passes and random seeks. Verified restart and two loop boundaries, then paused at frame zero. Background Editor meters read zero. Sound checks used the actual decoded MP4s, Timeline cues and PCM mixes.
- Used the Standoff look, 8192 shadow map, four cascades and High soft filtering. The original rendering pipeline was restored. A direct jump to frame 549 during a separate shadow check missed the ground shadow once. Rendering 548–549 in sequence reproduced both approved images exactly. The complete film uses the approved images.
- No new Unity Console errors. No cartoon dependencies in the 82 full or 11 demo scenes. Shared assets and the saved scene are unchanged.

## Shot 10A · Take v01 · Approved

[Watch Shot 10A with sound](Shot-10A-v01.mp4) · [Watch Shots 09–10A](Shots-09-10A-v01.mp4) · [Quarter speed with slowed sound](Shot-10A-quarter-v01.mp4) · [Watch the cumulative cut](Shots-01-10A-v01.mp4) · [Crash](Shot-10A-crash-v01.png) · [Suspended hat](Shot-10A-v01.png)

The director approved Shot 09 v01. Frames 0–749 are approved. This take adds only Shot 10A, frames 750–779, 12.50–13.00 seconds. The Timeline ends here. Wait for explicit approval of Shot 10A before starting Shot 10B.

### Performance and sound

The wide camera looks across the lane between two houses. Pip, Moss and Skip pile into the Ranged trooper. The flash briefly covers their separation. They tumble up with three spinning clubs and one wand. The caster’s hat and wand start at their held positions from Shot 09. The original Hat 06 lifts free, tilts to show its empty underside and stays suspended from frame 764 through 779. The wand flies toward screen right. I used the original prop bones with independent world paths, so there is only one of each prop.

One crash combines the first cartoon’s punch, a low impact, a wooden snap, a burst of air and a brief Goblin A flinch. The three editable cues end before frame 780. I softened the first five milliseconds so the AAC encoding leaves the preceding half-second completely silent.

### Replay and checks

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. The director uses `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. In Edit Mode set Game view to 9:16 and choose **Crowd Punch → Cartoons → Replay The Safest Place**. Game view uses the scene shaders. Use the linked MP4s for final shading and sound. **Crowd Punch → Cartoons → The Safest Place → Render shot 10A (frames 750-779)** writes filtered frames to `Library/SafestPlace/10A`.

- Reviewed the normal and quarter-speed cuts, the incoming hold, enlarged shadow edges and the decoded sound. Checked the animated meshes and camera bounds across the shot. Hand and prop contacts separate during the burst. All four troopers and all five props are in frame and separate at the end. The hat center stays fixed to four decimal places for the last 16 frames.
- All four MP4s are 1080 × 1920, 60 fps with 48 kHz stereo AAC. The shot lasts 0.50 seconds, the incoming cut 1.50 seconds, the quarter-speed review 2.00 seconds and the cumulative cut 13.00 seconds. All 750 previous decoded frames match the approved cut. Preserved the previous PCM mix and verified zero decoded audio across frames 720–749 in both joined previews.
- Reopened the saved scene in isolation, preserving unsaved Editor changes. Checked two full passes, random seeks, 28 tracks, 6,586 channels, 76 cues, restart and two loop boundaries. Playback is paused near frame zero. Background Editor meters read zero, so audio verification used the Timeline cues, source mix and decoded MP4s.
- Used the Standoff look, 8192 shadow map, four cascades and High soft filtering. The original rendering pipeline was restored. No new Console errors. No cartoon dependencies in the 82 full or 11 demo scenes. Shared assets and the saved scene are unchanged.

## Shot 09 · Take v01 · Approved

[Watch Shot 09 with sound](Shot-09-v01.mp4) · [Watch Shots 07–09](Shots-07-09-v01.mp4) · [Watch the cumulative cut](Shots-01-09-v01.mp4) · [Brim grip](Shot-09-grip-v01.png) · [Silent hold](Shot-09-v01.png)

The director approved Shot 08 v01. Frames 0–689 are approved. This take adds only Shot 09, frames 690–749, 11.50–12.50 seconds. The Timeline ends here. Wait for explicit approval of Shot 09 before starting Shot 10A.

### Performance and sound

The close-up returns to the Ranged trooper’s pose from the end of Shot 07. He lets go of Wand 01 as his ears fold down. It tips to screen left about its planted foot. He shuts his eyes, catches his own Hat 06 with both hands, then pulls it over his eyes. The camera moves in slightly and the shadow sweeps down from above. The shadow is an animated soft-edged matte on the camera. The ears use a shot-specific copy of the cartoon mesh. The cast, props and staging of the approved shots are unchanged.

The air rush from Shot 08 gives way to a short breath and two fabric accents for the grab and tug. All three cues are editable. No dialogue or music. Frames 720–749 hold in silence.

### Replay and checks

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. The director uses `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. In Edit Mode set Game view to 9:16 and choose **Crowd Punch → Cartoons → Replay The Safest Place**. Game view uses the scene shaders. Use the linked MP4s for final shading and sound. **Crowd Punch → Cartoons → The Safest Place → Render shot 09 (frames 690-749)** writes filtered frames to `Library/SafestPlace/09`.

- Reopened the saved scene in isolation to preserve unsaved Editor changes. Checked two full passes, random seeks, 27 tracks, 5,696 channels and 73 cues. All 975 scene transforms stayed fixed through the hold. Checked the animated hands against the face, hat and wand and verified that the expression resets on backward seeks.
- Inspected all moving frames, the incoming cut, magnified shadow edges and the decoded sound. Used the Standoff look with an 8192 shadow map, four cascades and High soft filtering. The previous rendering pipeline was restored after capture.
- Checked all three MP4s at 1080 × 1920, 60 fps, 48 kHz stereo AAC. Durations are 1.00, 3.00 and 12.50 seconds. All 30 hold frames were identical in both the PNG sequence and each decoded MP4. Every decoded audio sample from frame 720 to the end was zero. All 690 earlier decoded frames match the approved cut and the prior PCM mix was preserved.
- The full and demo dependency scans found no cartoon assets across 82 and 11 scenes respectively. The saved scene and shared assets are unchanged.
- Replayed from a closed Timeline, restarted from 12.40 seconds and checked two loop boundaries. Playback is paused near frame zero. Background Editor meters read zero, so audio verification used the Timeline cues, source mix and decoded MP4s. The initial preview logged a lookup error for the nested Ranged rig. Corrected the lookup and confirmed no new errors during rendering, verification or replay.

## Shot 08 · Take v01 · Approved

[Watch Shot 08 with sound](Shot-08-v01.mp4) · [Watch Shots 07–08](Shots-07-08-v01.mp4) · [Quarter-speed contacts with slowed sound](Shot-08-contacts-v01.mp4) · [Watch the cumulative cut](Shots-01-08-v01.mp4) · [Second knock](Shot-08-knock-v01.png) · [Last frame](Shot-08-v01.png)

The director approved Shot 07 v01. Frames 0–641 are approved. This take adds frames 642–689, 10.70–11.50 seconds. The Timeline ends at 11.50 seconds. Wait for explicit approval of Shot 08 before starting Shot 09.

### Performance and sound

The camera looks down the line from just in front of the Ranged trooper’s hat. Pip is already in flight. His foot catches Moss on the head at 651. Moss spins toward us and strikes Skip at 669. Skip turns into the lens, eyes wide and mouth open. I kept the clubs in their hands, staged Moss upright and Skip crouched at the cut, and widened the lens during the rush to keep both eyes visible. The impacts have separate starbursts and wooden knocks, with a deeper second hit. The whistle from Shot 07 falls away into a rush of air. No dialogue or music.

### Replay and checks

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. The director uses `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. In Edit Mode set Game view to 9:16 and choose **Crowd Punch → Cartoons → Replay The Safest Place**. Game view uses the scene shaders. Use the linked MP4s for final shading and sound. **Crowd Punch → Cartoons → The Safest Place → Render shot 08 (frames 642-689)** writes filtered frames to `Library/SafestPlace/08`.

- Reviewed the incoming cut, all 48 frames, both contacts at quarter speed, magnified shadows and decoded audio. The animated meshes registered only the two intended contacts between troopers and no club strikes. The export uses the first cartoon’s Standoff look and filtered 8192 shadow map with four cascades and High soft filtering.
- Verified 1080 × 1920, 60 fps and 48 kHz stereo AAC. The normal previews run for 0.80, 2.00 and 11.50 seconds. The quarter-speed review runs for 3.20 seconds. All 642 previous decoded frames match the approved cut. The previous PCM mix is unchanged.
- Reopened the saved scene in isolation and checked two full passes, random seeks, 26 tracks, 5,235 channels and 70 sound cues. The original rendering pipeline was restored after capture. No cartoon dependencies in the 82 full or 11 demo scenes. Shared assets and the saved scene are unchanged.
- Replayed from a closed Timeline, restarted from 11.40 seconds and checked two loop boundaries. Playback is paused near frame zero. Background Editor meters read zero, so audio verification used the Timeline cues, source mix and decoded MP4s.

## Shot 07 · Take v01 · Approved

[Watch Shot 07 with sound](Shot-07-v01.mp4) · [Watch 06A through 07](Shots-06A-07-v01.mp4) · [Watch the cumulative cut](Shots-01-07-v01.mp4) · [Brushing off](Shot-07-brush-v01.png) · [Leaning on the wand](Shot-07-lean-v01.png) · [One eye open](Shot-07-v01.png)

The director approved Shot 06C v02. Frames 0–569 are approved. This take adds only frames 570–641, 9.50–10.70 seconds. The Timeline ends here. Wait for explicit approval of Shot 07 before Shot 08.

### Performance and sound

The ordinary Ranged trooper keeps his right hand on Wand 01 and brushes the back of that hand twice with his left. The wand plants at frame 600. He leans into it, eyes narrowed to fine lines. At frame 618 the punch cracks offscreen. His ear flicks, his head snaps up and one eye opens. Both eyes widen as the whistle approaches. The camera moves slightly closer on the reaction. The stance stays planted with both feet apart to match his earlier footing.

The shot uses the existing Ranged rig, Hat 06 and wand with its orb. The new One eye and Listen blend shapes are on the cartoon's own Ranged - squint mesh. The source rig and shared assets are untouched. Five editable cues cover the two brushes, the wooden tap, the first cartoon's punch with a low impact underneath, and the rising whistle. No dialogue or music.

### Replay and checks

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. The director uses `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. In Edit Mode set Game view to 9:16 and choose **Crowd Punch → Cartoons → Replay The Safest Place**. Game view uses the scene shaders. Use the linked MP4s for final shading and sound. **Crowd Punch → Cartoons → The Safest Place → Render shot 07 (frames 570-641)** writes filtered frames to `Library/SafestPlace/07`.

- Inspected all 72 frames, the incoming cut, hand and face details, enlarged shadows and decoded audio. The Standoff export uses an 8192 shadow map, four cascades and High soft filtering. All three 1080 × 1920 previews run at 60 fps with 48 kHz stereo AAC. Durations are 1.20, 2.70 and 10.70 seconds. All 570 previous decoded frames match the approved cut. Preserved the previous PCM mix.
- Reopened the saved scene in isolation to preserve unsaved Editor changes. Checked two full passes and random seeks, 25 tracks, 4,551 channels, 67 audio cues and 20 foot and toe joints. The feet and planted wand stay fixed. Checked the hand sweeps, grip, hat, ear and wand against the animated meshes. The troopers retain their single file from Shot 05. No other trooper or club enters frame.
- The full and demo build checks found no cartoon dependencies in 82 and 11 scenes respectively. The saved scene is unchanged. The Timeline, local animation and sound assets, local squint mesh and editor-only rendering code carry the new work.
- Replay restarted at 10.605 seconds and completed two loops. The background Editor's meters stayed at zero, so live speaker output is unconfirmed. The Console recorded one unsupported Pipeline refresh command during setup. AssetDatabase.Refresh succeeded and there were no new compilation or playback errors.
- Unity guidance included using-unity, unity-cli, unity-pipeline and the Pipeline pages for scripting, animation and playback.

## Shot 06C · Take v02 · Approved

[Watch 06C with sound](Shot-06C-v02.mp4) · [Watch the continuous Shot 06](Shots-06A-06C-v02.mp4) · [Watch the full cut](Shots-01-06C-v02.mp4) · [Shrug at frame 550](Shot-06C-v02.png) · [Wind-up at frame 569](Shot-06C-wind-up-v02.png)

The director felt the outstretched hands looked like a request. In this take the elbows bend earlier, the palms turn outward beside the shoulders, and the hands settle at slightly different heights. The torso stays more upright as the head tips and one brow lifts. At frame 551 both wrists are about 0.11 Unity units farther from the camera than in v01. The leather bands follow the new wrist angles. The camera, expression track, sound cues and wind-up timing are unchanged.

Only `Hero - 06C.anim` changed in the project. This revision covers frames 534–569 at 8.90–9.50 seconds. Frames 0–533 remain approved. Wait for explicit approval of 06C before Shot 07.

- Inspected all 36 shaded frames, including the transition into the wind-up, and enlarged shadow edges. The filtered Standoff look and replay steps below still apply. The 36, 90 and 570 frame videos are 1080 × 1920 at 60 fps. All three 48 kHz stereo AAC streams match v01 byte for byte. All 534 preceding decoded video frames match the approved cut.
- Reopened the saved scene in isolation and checked repeat playback and seeks. All 20 foot and toe joints stayed planted. Both hands remain in frame and clear the wristband exteriors. The inherited left forearm overlap against the torso is hidden in frames 534–537.
- Replay restarted at 9.37 seconds and completed two loops. No new Console errors. Verified the MP4 audio directly. The background Editor's meters stayed at zero, so live speaker output remains unconfirmed. The full and demo build checks found no cartoon dependencies in 82 and 11 scenes respectively.

## Shot 06C · Take v01 · Revision requested

[Watch Shot 06C with sound](Shot-06C-v01.mp4) · [Watch the continuous Shot 06](Shots-06A-06C-v01.mp4) · [Watch the full cut through 06C](Shots-01-06C-v01.mp4) · [Shrug at frame 550](Shot-06C-v01.png) · [Wind-up at frame 569](Shot-06C-wind-up-v01.png)

The director approved both continuity corrections, the opening formation and Shot 05's single file. Frames 0–533 are approved. Only frames 534–569, 8.90–9.50 seconds, are new. The Timeline ends at 569. Wait for explicit approval of 06C before starting Shot 07.

### Performance and sound

The camera holds its 06A position. The hero starts in 06B's over-the-shoulder pose, turns back and tips his head with one brow up. The eyes follow the head and the mouth stays neutral. Both palms settle open at frames 548–556. At 557 he starts closing his hands, leading with his left fist and drawing his right elbow back. The cut comes before contact.

The brow uses a blend shape on a private copy of the hero mesh. The expression clip restores the original mesh outside the beat. I adjusted the ready pose from *A Little to the Left* to keep both fists readable in this framing and fitted the leather bands through the wrist rotation. Three editable cues accent the turn, shrug and wind-up at frames 534, 542 and 557. No impact, music or dialogue.

### Replay and checks

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. The director uses `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. In Edit Mode set Game view to 9:16 and choose **Crowd Punch → Cartoons → Replay The Safest Place**. Game view uses the scene shaders. Use the linked MP4s for final shading and sound. **Crowd Punch → Cartoons → The Safest Place → Render shot 06C (frames 534-569)** writes filtered frames to `Library/SafestPlace/06C`.

- Rendered with Standoff shading, an 8192 shadow map, four cascades and High soft filtering. Inspected all 36 exported frames, the incoming transition and enlarged shadow edges. The three previews are 1080 × 1920 at 60 fps with 48 kHz stereo AAC, lasting 0.60, 1.50 and 9.50 seconds. All 534 earlier decoded frames match the approved v03 cut. Preserved the previous PCM mix and checked the decoded audio for sync and clipping.
- Reopened the saved scene in isolation to preserve unsaved Editor changes. Checked two full passes and random seeks across 25 tracks, 4,142 animation channels and 62 cues. Verified the camera, feet, wristbands, expression and bolt visibility. The inside of the left forearm intersects the torso in the inherited lean through frame 538. This is hidden from the camera. Retained the pose to match 06B.
- The saved scene file is unchanged. The Timeline, local clips, expression mesh and editor-only rendering and expression code carry the new work. No cartoon dependencies in the 82 full or 11 demo scenes. Unity compiled successfully after correcting an editor script reference. The build scan exceeded the Pipeline request timeout but finished and wrote both results. No gameplay changes.
- Replay opened Timeline, restarted from 9.376 seconds and completed two loops before pausing at the start. The background Editor's meters stayed at zero, so live speaker output is unconfirmed. Checked the MP4 sound directly.
- Unity guidance included using-unity, unity-cli, unity-pipeline and the Pipeline pages for scripting, animation and playback.

## Shot 05 · Take v02 · Approved

[Watch Shots 04 and 05 together](Shots-04-05-v02.mp4) · [Watch Shot 05 alone](Shot-05-v02.mp4) · [Compare frames 389 and 390](Shot-04-05-cut-v02.png) · [See the bolt at frame 426](Shot-05-v02.png) · [Watch the cumulative cut through 06B](Shots-01-06B-v03.mp4)

The director requested one visible trooper head in Shot 05, keeping the single file established in Shot 04. This revision covers frames 390–479, 6.50–8.00 seconds. The director approved this correction and the Shots 01–02 revision together before Shot 06C.

### Direction and staging

I replaced the shallow arc with the exact positions and facing at frame 389. The three troopers stay at X = 0, facing 180°, with Pip at Z = 7.540, Moss at 9.305 and Skip at 11.200. The Ranged wizard stays at 13.490. The camera looks straight along the line from between Moss and Skip. Only Skip's bowed head fills the foreground. He tucks his chin as the shot flies over him. The wizard ducks until just his hat shows and peeks up over the same head. This follows the director's correction to the board, which showed three heads side by side.

The new editable clips are **Travel and dolly - 05 single file** and **Skip - 05 take cover**. The charge follows the wand, and the bolt's flight is rotated with the new view so it still leaves toward screen right. Launch remains at frame 418. The original wizard performance and sound cues are unchanged.

### Replay and checks

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16 and choose **Crowd Punch → Cartoons → Replay The Safest Place**. The director binds `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. Game view uses the scene shaders. Use the MP4s for the final look and sound. **Crowd Punch → Cartoons → The Safest Place → Render shot 05 (frames 390-479)** writes filtered frames to `Library/SafestPlace/05`.

- Rendered the 90 frames using the Standoff look, 8192 shadow map, four cascades and High soft filtering. Checked the full sequence, enlarged shadow edges, both cuts and the exported audio. All three MP4s are 1080 × 1920 at 60 fps with 48 kHz stereo AAC. Shot 05 lasts 1.50 seconds, the 04–05 pair lasts 2.50 seconds and the full 534 frames last 8.90 seconds. All 444 decoded frames outside Shot 05 and the full AAC stream match the previous cumulative export exactly.
- Compared actor transforms to frame 389 across all 90 frames. No position or facing changes. Tested the second camera angle against the animated meshes. No triangles from Pip or Moss enter the view. Checked 24 tracks, 3,616 animation channels, 20 foot and toe joints and 17 repeated transforms over two passes and seeks. The charge followed the socket within 0.000007 Unity units.
- Used a preview scene in Agent A to preserve the open scene's unsaved changes. Only the Timeline changed among the 191 previously saved files in the cartoon folder. Prior clips and exports remain available. No gameplay or project setting edits.
- Replay restarted at 7.96 seconds, completed two loops and paused at the start. No new Console errors. The background Editor's meters read zero, so live speaker output remains unconfirmed. The MP4 audio was verified.
- Unity guidance included using-unity, unity-cli, unity-pipeline and the Pipeline pages `scripts.md`, `animation.md`, `runtime.md` and `wait.md`.

## Shots 01–02 · Continuity revision v02 · Approved

[Watch the revised opening with sound](Shots-01-02-v02.mp4) · [Compare frames 89 and 90](Shot-01-02-cut-v02.png) · [Watch the cumulative cut through 06B](Shots-01-06B-v02.mp4)

[Shot 01 v04](Shot-01-v04.mp4) · [Shot 01 still](Shot-01-v04.png) · [Shot 02 v02](Shot-02-v02.mp4) · [Shot 02 still](Shot-02-v02.png)

The director approved Shot 06B and requested this revision before Shot 06C. This entry covers frames 0–179. The director approved this revision with the Shot 05 correction logged above.

### What changed

One formation now carries through the camera cut at 1.50 seconds. The Ranged wizard stays nearest the hero, Pip stands on the left, Moss is farther up the lane and Skip stands on the right. The wizard turns and marches past Skip. The second camera starts wider and slightly higher than the board's eye-level framing, then moves closer and rises during the march to clear the roadside fence. The brim briefly overlaps part of Skip's face in projection. The original hero animation, wristbands, goblin acting, step timing and sound are unchanged.

| Actor | X at 89 and 90 | Z at 89 and 90 | Yaw at 89 and 90 |
| --- | ---: | ---: | ---: |
| Ranged | −0.38 | 6.12 | 186° |
| Pip | −2.14 | 10.37 | 136° |
| Moss | −1.60 | 14.60 | 152° |
| Skip | 0.50 | 8.08 | 200° |

### Replay

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16 and choose **Crowd Punch → Cartoons → Replay The Safest Place** in Edit Mode. The scene director binds `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. The new editable **Travel and dolly - opening** clip covers frames 0–89 and 90–179. The old clip remains available. The only Timeline change is the opening clip reference and its labels.

Use the MP4s for final shading and sound. Game view plays scene materials. **Crowd Punch → Cartoons → The Safest Place → Render shot 01 (frames 0-89)** and **Render shot 02 (frames 90-179)** write shaded PNGs to `Library/SafestPlace/01` and `Library/SafestPlace/02`. Both renders use the saved Standoff look, 8192 shadow map, four cascades and High soft filtering.

### Checks

- Used a preview scene so the active Editor's unsaved scene edits stayed in place. The scene and 187 other pre-existing files match the backup under `Library/Safe12/Before`. No gameplay, shader, first cartoon, prefab or source audio edits.
- Sampled the four actors at both sides of the cut and checked their meshes against one another and nearby crates, barrels, fences and houses over all 180 frames. No intersections detected between the four actors or with the tested props.
- Reviewed the decoded frames, enlarged wristband edges, the cut into Shot 03 and the exported audio. FFprobe confirmed 1080 × 1920, 60 fps, 48 kHz stereo AAC, 90 distinct frames per shot, 180 in 3.000 seconds together and 534 in 8.900 seconds cumulatively. The approved audio stream is byte-identical in the cumulative MP4. All 354 decoded frames after the opening match the approved cut. The cumulative export uses the original approved PNGs from frame 180 onward. An isolated seek to 507 missed a shadow during a diagnostic capture. Recapturing from 506 reproduced the approved 507 and 508 exactly.
- Unity 6000.6.11f1, Agent A on audit-a. Two forward passes plus seeks through 534 frames repeated 17 transform samples exactly. Checked 24 tracks, 3,616 animation channels, 59 audio placements and 20 foot and toe joints. Maximum planted-foot movement was 0.000002 Unity units. Unity confirmed build isolation for the full selection of 82 scenes and 6,557 dependencies and the demo selection of 11 scenes and 1,135 dependencies. The dependency scan completed after a Pipeline timeout, the only new Console error. No new compiler or render errors.
- Verified restart from 2.96 seconds, two complete loops, and the bound Timeline reopened and paused at the start. The background Editor's audio meters returned zero, so live speaker output is unconfirmed. Verified the sound in the exported MP4.
- Unity guidance included using-unity, unity-cli, unity-pipeline and the installed Pipeline pages `connectivity.md`, `scripts.md`, `runtime.md`, `build-and-compilation.md`, `animation.md`, `scenes.md`, `prefabs.md` and `wait.md`.

## Shot 06B · Take v01 · Approved

[Watch Shot 06B with sound](Shot-06B-v01.mp4) · [Watch the dodge and turn together](Shots-06A-06B-v01.mp4) · [See the turn at frame 520](Shot-06B-v01.png) · [Watch Shots 01–06B](Shots-01-06B-v01.mp4)

Shot 06B v01 is approved through frame 533. It covers frames 507–533 inclusive, from 8.45 to 8.90 seconds. The director requested the Shot 01–02 placement correction before Shot 06C.

### Direction and sound

The hero holds his lean, lifts his chin and looks back over his shoulder. The rig has fixed eyes. The head leads the turn and the shoulders follow a few frames later, with both hands still relaxed. The 06A camera and framing hold throughout. The projectile follows the same trajectory, shrinking into the distance on screen right. Its trail rotates with the curve and narrows as the light fades. The two editable stereo cues **Look after it** and **Far away** use the first cartoon's Glance left and Guard up cues, a soft swish and the game's redirect effect. No dialogue or music.

### Shot 01 to 02 continuity finding

[Compare the outgoing frame 89 and incoming frame 90](Shot-01-02-cut.png). The camera changes at the same time as the formation. I moved the group along the lane and compressed the spacing when staging Shot 02. The wizard shifts from X 0.02 and Z 5.64 to X −1.42 and Z 8.63. The table gives the distance along the lane behind the wizard in Unity units.

| Trooper | Shot 01 end | Shot 02 start |
| --- | ---: | ---: |
| Pip, left | 5.01 | 0.48 |
| Moss, rear | 10.69 | 1.40 |
| Skip, right | 4.84 | 1.43 |

The rear trooper is hidden behind the wizard at the cut. For a separate continuity revision, keep one shared formation across the cut and reframe the camera for the idea and march. The current review keeps both approved shots intact.

### Replay

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay The Safest Place** in Edit Mode. The scene director binds `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. The new range is **06B - There it goes** with separate hero, camera and breeze keys. **06B - Receding light** is on **Ranged - cyan comet**. The cues are on **Hero - lift** and **Hero - crack R**.

Use the MP4s for the final look. Game view plays the scene materials. **Crowd Punch → Cartoons → The Safest Place → Render shot 06B (frames 507-533)** writes shaded PNGs to `Library/SafestPlace/06B`. The editor-only changes in `SafestPlaceExport.cs`, `SafestPlaceFrame.cs` and `SafestBoltClip.cs` extend the export, posed shadows and projectile trail. The export keeps Standoff lighting, the 8192 shadow map, four cascades and High soft filtering.

### Verification

- Opened the saved scene separately to preserve unsaved work in the live Editor. The scene file and all 177 prior supporting files match the backup in `Library/Safe06B`. Checked 40 prior PNGs including every 06A frame. The cumulative export preserves all 507 earlier decoded frames and uses the approved PCM mix through the cut.
- Unity Pipeline checks in `Temp` covered 24 tracks, 3,615 animation channels, 59 audio placements and one active camera and listener. Two forward passes and seeks repeated all 17 measured transforms. No drift measured on the 20 foot and toe joints across 06A and 06B. Verified the camera matrix, the projectile's position along the 06A arc, sole height, hands against legs and wristband exteriors across the turn.
- Reviewed the decoded frame sheets, the incoming dodge, the full-size pose, enlarged shadow edges and the three soundtracks. FFmpeg and ffprobe confirmed H.264 at 1080 × 1920 and 60 fps with 48 kHz stereo AAC. The shot has 27 distinct frames in 0.450 seconds, the transition 54 in 0.900 seconds and the full cut 534 in 8.900 seconds. No clipping.
- Agent A on `audit-a`, Unity 6000.6.11f1. Editor compilation succeeded and `dotnet build Assembly-CSharp.csproj --no-restore` passed with existing warnings. The full selection of 82 scenes with 6,557 dependencies and demo selection of 11 scenes with 1,135 dependencies contain no cartoon assets. No Build Profiles or player builds. No changes to the first cartoon or gameplay. The Console started with 15 errors and recorded three Pipeline timeouts and two unsupported CLI status requests. The dependency check completed and wrote its results after the timeout. No new animation or rendering errors.
- Verified replay from a closed Timeline, restart during 06B, the receding light and two loop boundaries on retry. Left Timeline open and paused. The unfocused Editor reported zero meter readings, so live speaker output remains unconfirmed. The three exported soundtracks were checked separately.
- Unity guidance included using-unity, unity-cli, unity-pipeline and the installed Pipeline pages `scripts.md`, `runtime.md`, `animation.md`, `build-and-compilation.md` and `wait.md`.

## Shot 06A · Take v01 · Approved

[Watch Shot 06A with sound](Shot-06A-v01.mp4) · [Watch the cast and dodge together](Shots-05-06A-v01.mp4) · [See the pass at frame 500](Shot-06A-v01.png) · [Watch Shots 01–06A](Shots-01-06A-v01.mp4)

Shot 06A v01 is approved through frame 506. The director authorized Shot 06B only and flagged the placement change at the Shot 01 to 02 cut.

### Direction and sound

The hero lets his torso drift screen left with his feet planted and his arms hanging loose. His head stays forward. The bolt enters from the lower left and shrinks past the shoulder on screen right, leaving a small light in view at the cut. The frame is a little wider than the board to keep both hands and buckles visible. For this reverse angle the hero and camera face the populated end of the lane, with the troopers staged behind the lens. The camera stays fixed throughout.

The second clip on **Ranged - cyan comet** uses the same projectile mesh, white center and cyan trail as Shot 05. Its own arc is keyed for this angle. **By a whisker** combines a falling whistle, the redirect effect and a swish panning right. **Easy lean** uses a soft first-cartoon movement cue. The whistle peaks at frame 493 and the closest pass is at 495. No impact, dialogue or music.

### Replay

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay The Safest Place** in Edit Mode. The scene director binds `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. The new cut is **06A - By a whisker**. The hero, travel and breeze clips are labeled **06A**. The two cues are on **Hero - crack R** and **Hero - lift**.

Use the MP4s for the final look. Game view plays the scene materials. **Crowd Punch → Cartoons → The Safest Place → Render shot 06A (frames 480-506)** writes shaded PNGs to `Library/SafestPlace/06A`. The editor-only changes in `SafestPlaceExport.cs`, `SafestPlaceFrame.cs` and `SafestBoltClip.cs` extend the export, posed shadows and projectile to this angle. The export keeps Standoff lighting, the 8192 shadow map, four cascades and High soft filtering.

### Verification

- Opened the saved scene separately to preserve unsaved work in the live Editor. The scene file and all 167 prior supporting assets match the backup in `Library/Safe06A`. Re-rendered frames 0, 89, 90, 179, 180, 329, 330, 389, 390, 418, 426, 438 and 479 matched the approved PNGs. The cumulative export preserves all 480 earlier decoded frames and uses the approved PCM mix through the cut.
- Unity Pipeline checks in `Temp` covered 24 tracks, 3,119 animation channels, 57 audio placements and one active camera and listener. Two forward passes and seeks repeated all 17 measured transforms. No drift measured on 20 foot and toe joints in 06A. Checked all 27 frames for hand and band contact with the legs, skin crossing the outer leather, planted soles and projectile clearance. The closest sampled bolt surface was about 0.09 Unity units from the hero mesh.
- Reviewed the decoded frame sheets, the cast into the dodge, a full-size pose, enlarged wrist and shadow edges, and all three soundtracks. FFmpeg and ffprobe confirmed H.264 at 1080 × 1920 and 60 fps with 48 kHz stereo AAC. The shot has 27 distinct frames in 0.450 seconds, the transition 117 in 1.950 seconds and the full cut 507 in 8.450 seconds. No clipping.
- Agent A on `audit-a`, Unity 6000.6.11f1. Editor compilation succeeded and `dotnet build Assembly-CSharp.csproj --no-restore` passed with existing warnings. The full selection of 82 scenes with 6,557 dependencies and demo selection of 11 scenes with 1,135 dependencies contain no cartoon assets. No Build Profiles or player builds. No changes to the first cartoon or gameplay.
- Verified replay from a closed Timeline, restart during 06A, visible bolt and two loop boundaries. Left Timeline open and paused. The unfocused Editor reported zero meter readings, so live speaker output remains unconfirmed. Console status and console get showed no new errors after the starting snapshot of 15, which included a CLI status command the installed package did not recognize.
- Unity guidance included using-unity, unity-cli, unity-pipeline and the installed Pipeline pages `scripts.md`, `runtime.md`, `animation.md`, `build-and-compilation.md` and `wait.md`.

## Shot 05 · Take v01 · Approved

[Watch Shot 05 with sound](Shot-05-v01.mp4) · [See the bolt at frame 426](Shot-05-v01.png) · [Watch Shots 01–05](Shots-01-05-v01.mp4)

Shot 05 v01 is approved through frame 479. The director authorized Shot 06A only.

### Direction and sound

The camera looks up from behind the troopers. For this angle I crouched them and widened the single file into a shallow arc to frame the wizard and give him cover. The actual Ranged enemy raises Wand 01, fires once at frame 418, ducks until just Hat 06 shows and peeks out around the middle trooper. The white core and cyan trail travel up toward screen right. Use frame 426 for the color and direction match when 06A is authorized.

The six new editable cues cover the charge, flick, short goblin effort, streak, duck and hat bob. The release peaks at frame 419. The bell from Shot 04 clears before this cut. The mix uses project effects and first-cartoon cue material, with no music or dialogue.

### Replay

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay The Safest Place** in Edit Mode. The scene director binds `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. The **05 - Over their heads** cut has its own travel, breeze and character clips. The **Ranged - cyan comet** track uses the Ranged projectile mesh, keyed to the wand's Orb during the charge.

The MP4s show the finished look. Game view plays the scene materials. **Crowd Punch → Cartoons → The Safest Place → Render shot 05 (frames 390-479)** writes shaded PNGs to `Library/SafestPlace/05`. The export uses the first cartoon's Standoff lighting, pose-matched shadow meshes, 8192 shadow map, four cascades and High soft filtering.

### Verification

- Reopened the saved scene separately, preserving live Editor edits. The scene and prior clips and cues are unchanged. Re-rendered frames 0, 89, 90, 179, 180, 329, 330, 348, 361 and 389 matched the approved PNGs. The cumulative export preserves all 390 earlier decoded frames and uses the approved PCM mix through the cut.
- Checked 24 tracks, 2,623 animation channels and 55 audio placements, with one active camera and listener. Two forward passes and seeks repeated all 17 measured transforms. Checked the grips, cuffs, staff, hat, floor and character contacts over 90 frames. Maximum drift across 20 planted joints was 0.000001 Unity units. The charge stayed within 0.000008 units of the Orb.
- Reviewed the frame sheets, incoming cut, full-size cast, enlarged moving edges and both decoded soundtracks. The H.264 exports are 1080 × 1920 at 60 fps with 48 kHz stereo AAC. The shot has 90 distinct frames in 1.500 seconds and the cumulative cut has 480 in 8.000 seconds. Neither mix clips.
- Verified replay from a closed Timeline, restart during Shot 05, the bolt and two loop boundaries. Left Timeline open and paused. The unfocused Editor reported zero meter readings, so live speaker output remains unconfirmed.
- Agent A on `audit-a`, Unity 6000.6.11f1. Corrected an obsolete scene handle conversion and verified successful Editor compilation. The Console retained a Pipeline timeout from authoring in addition to the 13 prior errors. The saved assets passed subsequent checks with no further errors. The runtime build passed with existing warnings. Neither the full selection of 82 scenes with 6,557 dependencies nor the demo selection of 11 scenes with 1,135 dependencies references the cartoon. No Build Profiles or player builds. No changes to the first cartoon or gameplay.
- Unity guidance included using-unity, unity-cli, unity-pipeline and the installed Pipeline pages `connectivity.md`, `scripts.md`, `runtime.md`, `build-and-compilation.md`, `animation.md`, `scenes.md`, `prefabs.md` and `wait.md`.

## Shot 04 · Take v01 · Approved

[Watch Shot 04 with sound](Shot-04-v01.mp4) · [See the lineup at frame 348](Shot-04-v01.png) · [Watch Shots 01–04](Shots-01-04-v01.mp4)

Shot 04 v01 is approved through frame 389. The director authorized Shot 05 only.

### Direction and sound

The high cut places the hero at the bottom of the lane and the actual Ranged trooper at the top. The three club carriers keep their order. The spacing opens up for this angle to show a strip of ground between each pair. The wizard is now centered behind the line. His hand settles onto his hip, his chin rises, then he nods with a brief squint. A single bright, soft bell lands at frame 360 and decays before the cut. The editable cue **04 - Just right** uses a pitched and filtered copy of the project’s `impactBell_heavy_000.ogg`. No voice or music.

### Replay

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16. Choose **Crowd Punch → Cartoons → Replay The Safest Place** in Edit Mode. The scene director binds `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. The **04 - The safest place - overhead** cut reuses the camera on **Camera - Just so**. The framing is keyed in **Travel and dolly - 04** and the ding is on **Ranged - actions**. The character and breeze clips each have their own 04 keys.

For the final look use the linked MP4s. Game view plays the scene materials. **Crowd Punch → Cartoons → The Safest Place → Render shot 04 (frames 330-389)** writes the shaded PNGs to `Library/SafestPlace/04`. At the overhead cut a skinned shadow retained the raised fists from an earlier pose. The adapter now bakes temporary shadow meshes from the evaluated pose on each of these 60 frames. It uses the Standoff lighting, 8192 shadow map, four cascades and High soft filtering, then restores the previous pipeline.

### Verification

- The saved scene was opened separately for verification, preserving unsaved work in the live Editor. The scene file, previous animation clips and prior cue assets are unchanged. Re-rendered frames 0, 89, 90, 179, 180, 224 and 329 matched the previous PNGs.
- Checked all 23 bindings, 2,055 animation channels and 49 audio placements, with one active camera and listener. Two passes and additional seeks repeated all 17 measured transforms. No planted drift measured on the 20 feet and toe joints in Shot 04. Checked the grips, cuffs, staff, hat and outgoing pose. Across all 60 overhead frames the tightest vertical gap between silhouettes measured 54 pixels, with at least 82 pixels of clearance from the image edges. Sole contact stayed within 0.0004 Unity units of ground.
- Checked both MP4s, the frame sheets, the cut from Shot 03, the full-size pose, enlarged shadow edges and the decoded sound. H.264 at 1080 × 1920 and 60 fps with 48 kHz stereo AAC. Shot 04 runs for 1.000 second with 60 distinct frames. The cumulative cut runs for 6.500 seconds with 390 distinct frames. No clipping. The first 330 decoded frames match the approved cut and its original PCM mix was reused.
- Agent A on `audit-a`, Unity 6000.6.11f1. Editor compilation succeeded and the runtime build passed with existing warnings. The full selection of 82 scenes with 6,557 dependencies and the demo selection of 11 scenes with 1,135 dependencies contain no cartoon assets. No Build Profiles or player builds. No changes to the first cartoon or gameplay.
- Verified replay from a closed Timeline, restart during Shot 04 and two loop boundaries. Left the Timeline open and paused. The Editor reported zero meter readings, so live speaker output remains unconfirmed. Both exported mixes were checked separately. No new Console errors since the initial snapshot. The existing 13 errors remain.
- Unity guidance included using-unity, unity-cli, unity-pipeline and the installed Pipeline pages `connectivity.md`, `animation.md`, `scripts.md`, `build-and-compilation.md`, `runtime.md` and `wait.md`.

## Shot 03 · Take v02 · Approved

[Watch Shot 03 with sound](Shot-03-v02.mp4) · [See the lineup at frame 329](Shot-03-v02.png) · [Watch Shots 01–03](Shots-01-03-v02.mp4)

The first take looked like the wizard was pushing the troopers away. In this take they step into single file from opposite sides. Pip sets the front of the line, the Ranged trooper guides Moss in with the staff, then turns Skip to match them. He steps back, squints and corrects the last small offset. The camera widens so both ends stay visible. This shows more of the formation than the board suggested. The three-quarter angle leaves the overhead view for the next cut.

The lighter first touch lands around frame 189. The wand tap lands around 224 and the final squeak peaks at 316. The sound follows the revised positions across the screen. Six extra footfalls cover the faster shuffle. There are 33 editable sound placements in Shot 03, with no music or dialogue.

### Replay

In Agent A open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone. Set Game view to 9:16. In Edit Mode select **Crowd Punch → Cartoons → Replay The Safest Place**. The director uses `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.playable`. Shot 03 covers frames 180–329 at 60 fps, from 3.00 to 5.50 seconds. Inspect the group **03 - Just so**, the character tracks and **Blocking**. Use **Crowd Punch → Cartoons → The Safest Place → Render shot 03 (frames 180-329)** for the fully shaded images in `Library/SafestPlace/03`. The MP4s include the final Standoff shading, filtered shadows and sound. Game view uses the scene shaders.

### Checks

- Saved the revised clips and Timeline. The open scene already had unsaved changes, so verification used a fresh preview instance of the saved scene. The scene file stayed unchanged. The final three troopers share X = 0 to three decimal places, face 180 degrees and stand about 1.4 units apart. The wizard stands just outside the line.
- Two full evaluations and repeated seeks gave identical readings for 15 sampled transforms. All 23 bindings, 1,442 animation channels and 48 audio placements were present. Checked the cameras and listeners, foot contacts, cuffs, grips, hat and staff. Maximum planted foot drift was about 0.000002 Unity units.
- Reviewed the full sequence as frame sheets, the outgoing pose, a full-size frame, enlarged moving shadow edges and the decoded audio. Both MP4s are 1080 × 1920 H.264 at 60 fps with 48 kHz stereo AAC. The shot has 150 distinct frames over 2.5 seconds and the cumulative cut has 330 over 5.5 seconds. Audio and video durations match. Neither mix clips. All 180 decoded frames of Shots 01–02 match the approved cut and its original PCM mix was reused.
- Verified the replay menu from a closed Timeline, restart during Shot 03 and two loop boundaries. Left the Timeline open and paused. Editor audio meters reported zero, so live speaker output is unconfirmed. Both exported soundtracks were decoded and checked separately.
- Agent A on `audit-a`. No new compilation failures. The Unity Pipeline dependency query timed out once and succeeded on retry. No cartoon references in the full selection of 82 scenes with 6,557 dependencies or the demo selection of 11 scenes with 1,135 dependencies. No Build Profiles found. No player builds or changes to gameplay, the first cartoon or project settings.

Shot 03 v02 was approved for frames 180–329. The director authorized Shot 04 only.

## Shot 03 · Take v01 · Superseded

[Watch Shot 03 with sound](Shot-03-v01.mp4) · [Watch Shots 01–03](Shots-01-03-v01.mp4) · [Inspect frame 265](Shot-03-v01.png)

**Decision and scope**  
This first take added frames 180–329 inclusive, from 3.00 to 5.50 seconds. The director requested clearer staging of the lineup.

### Direction and sound

Pip shuffles left after a shove with the wand arm. The Ranged trooper lowers the staff to guide Moss, then crosses the lane to turn Skip with his free hand. He steps back, squints and makes one last correction. The three-quarter camera tracks the action and moves closer for the inspection. The troopers are staged for this angle, keeping the full arrangement out of view. The ordinary Ranged model wears its own hat and carries its purple wand. A local duplicate of its body has one new eye blend shape for the squint.

The shove lands near 190, the staff tap at 221, the pivot around 261–276 and the small squeak at 315. The 27 new stereo cues include separate footfalls. Sources include the first cartoon's Goblin A, Guard up, Glance left, Check fist and step recordings, the project’s wood tap, medium punch and concrete footfalls, and the goblin's pinched squeak. The inspection leaves a short pause before the correction. No dialogue or music.

### Replay

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16. In Edit Mode use **Crowd Punch → Cartoons → Replay The Safest Place**. The director binds the adjacent `The Safest Place.playable`. Group **03 - Just so** contains the cut and sound tracks. Pose, travel, camera motion and breeze clips continue on the existing animation tracks. For fully shaded stills use **Crowd Punch → Cartoons → The Safest Place → Render shot 03 (frames 180-329)**. PNGs go to `Library/SafestPlace/03`. Game view uses the scene shaders. Use the linked MP4s for the final Standoff shading, filtered shadows and sound.

### Verification

- All 180 decoded frames from the previous cut match the start of the new cut. The original PCM mix for frames 0–179 is unchanged. Earlier individual exports, animation clips and audio assets are intact. Re-rendered frames 0, 89, 90, 142 and 179 matched the previous PNGs.
- Saved and reopened the scene, then sampled two full passes and random seeks including both cuts. All 23 bindings, 1,430 animation channels and 42 audio placements were present. One camera and listener were active at a time. The 15 tracked transforms repeated exactly. Maximum planted foot and toe drift measured about 0.000001 Unity units. Checked the grips, cuffs, brim and weapons, including mesh contact tests between the actors during their interactions.
- Inspected all frames in sequence, a full-size pose, enlarged moving shadow edges and the cut with sound. Both exports are 1080 × 1920 H.264 at 60 fps with 48 kHz stereo AAC. Verified 150 distinct frames and 2.500 seconds for Shot 03, and 330 distinct frames and 5.500 seconds for the cumulative cut. Audio and video lengths match. No clipping in the encoded audio.
- Verified the replay menu from a closed Timeline, restart from within Shot 03 and two loop boundaries. The unfocused Editor reported zero live meter readings. Live speaker output is unconfirmed. The MP4 audio was decoded and checked separately.
- Agent A on `audit-a` at `6900eaa98`, Unity 6000.6.11f1. Editor compilation succeeded. The runtime build passed with warnings. Pipeline reported timeouts and an unsupported Editor status command. The direct dependency check succeeded on retry. The full selection contained 82 scenes with 6,557 dependencies and the demo 11 scenes with 1,135 dependencies. Neither used cartoon assets. No Build Profiles or player builds. No changes to the earlier cartoon, production assets or project settings.

## Shot 02 · Take v01 · Approved

[Watch Shot 02](Shot-02-v01.mp4) · [See the march at frame 142](Shot-02-v01.png) · [Watch Shots 01–02](Shots-01-02-v01.mp4)

[Watch revised Shot 01](Shot-01-v03.mp4) · [Inspect both bracelets at frame 0](Shot-01-v03.png)

**Decision and scope**  
After reviewing Shot 01 v02, the director requested better clearance for the hero's bracelets at the opening and expressly authorized proceeding to Shot 02 only. Frames 0–89 now use v03. Keep that range intact unless the director requests changes. No separate approval of v03 has been recorded. Shot 02 covers 90–179 inclusive, 1.50–3.00 seconds. The director approved Shot 02 v01, frames 90–179, and authorized Shot 03 only. Preserve both prior shots and their audio.

### What changed

- Shot 01 v03 widens both leather bands slightly and keys their positions and rotations to follow the bend between the fist and forearm. This reduces the skin poking through the straps while retaining the buckles. The fists, timing and original AAC stream are unchanged from v02. Frame hashes for 0, 28 and 89 matched v03 after the new tracks were added.
- Shot 02 uses the actual Ranged visual. He raises one finger, lifts his chin, nudges the brim and high-steps toward the rear. The club troopers follow with staggered head turns. The eye-level camera arcs around him. I brought the troopers closer together for this angle and shifted the group along the orchard lane at the cut. The fixed eyes stay open. The ordinary brown hat, gold band and purple wand replace the drawn costume.
- The [Standoff preset](Standoff.json), filtered 8192 shadow profile and full-resolution portrait finish carry over. The exporter now orders the goblins by camera depth during the turn.
- The idea and brim cues begin on 94 and 109. The seven step cues start two frames before foot contact on 129, 137, 145, 153, 161, 169 and 177. They combine the first cartoon's Careful, Pip and Skip steps with project concrete footfalls. The gesture uses Goblin A, Check fist, Guard up and Glance left. No music or dialogue.

### Replay and checks

Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16. In Edit Mode use **Crowd Punch → Cartoons → Replay The Safest Place**. The adjacent `The Safest Place.playable` keeps poses on continuous actor tracks. The 02 group contains the camera cut, travel, gesture and march audio. Use **Crowd Punch → Cartoons → The Safest Place → Render shot 02 (frames 90-179)** for silent shaded frames in `Library/SafestPlace/02`. The MP4s combine the shaded renders with the timed stereo cues. The live Game view uses the scene shaders.

- Reopened the scene. All 16 bindings, 879 channels, 360 renderers, 15 audio clip placements and both cameras checked. Exactly one camera and listener were active at each frame. Two passes and random seeks matched across 15 sampled transforms. Maximum planted foot and toe drift was about 0.000002 Unity units. Checked the hand, cuff, weapon and brim meshes over all 90 new frames. No intersections detected by the grip and hand-to-hat tests.
- Inspected contact sheets of all 90 frames, a full-size frame and enlarged moving shadow edges. Both H.264 exports are 1080 × 1920 at 60 fps with 48 kHz stereo AAC. Verified 90 and 180 distinct frames and matching video and audio durations of 1.500 and 3.000 seconds. Checked the encoded sound, including the cut and all seven steps. The live Editor remained unfocused and returned zero audio meter readings. Live speaker output is unverified.
- Replay restarted at zero and crossed two loop boundaries after reopening. Unity compiled successfully. The runtime dotnet build passed with warnings using a separate intermediate directory after access failed on the default generated files. The three new Console errors were Pipeline request timeouts. The dependency check completed on retry. The full selection had 82 scenes and 6,557 dependencies, the demo 11 and 1,135. Neither included cartoon assets. No Build Profiles or gameplay changes. No player builds run.

## Shot 01 · Take v02 · Original review

[Watch Shot 01 with sound](Shot-01-v02.mp4) · [Open frame 60](Shot-01-v02.png)

The shot is also the cumulative cut. It covers frames 0–89 inclusive at 60 fps, 1080 × 1920, 1.5 seconds. The hero flexes his fists in succession. The ordinary Ranged trooper glances between them, opens his hand, swallows and stays with that thought. The cut comes before the idea.

**Original review status**  
Only Shot 01 had been authored at submission. The director's subsequent revision and instruction to proceed are recorded above.

Review order is 01 → 02 → 03 → 04 → 05 → 06A → 06B → 06C → 07 → 08 → 09 → 10A → 10B. End at 827. The later gameplay and title boards are outside this production.

### Direction and sources

- The camera looks over the hero from the orchard lane. Pip stands screen left, Moss in the distance and Skip screen right. Each has a separate travel root, the first cartoon's corrected body and a gripped club. The hero carries forward the Heavy Fighter pose, bare hands and modeled leather straps and buckles.
- The front trooper is the nested visual instantiated from `Assets/CrowdPunch/Prefabs/EnemyRanged.prefab` (192063df06f40a24191ebd533a755656), including the ordinary hat, wand, purple stone and disabled Orb marker. The gold band and brown hat replace the illustrated boss costume. The caster keeps the game's fixed eyes. The head turn, jaw, recoil and open fingers carry the reaction. No spell is staged.
- All troopers use the original 1.3 visual scale and the first cartoon's 0.76 stage scale. Ranged uses the matching v04 bracers on the same body, with a scene-local wrist adjustment and a narrowed grip on a separate Wand 01 mesh. The shared meshes and gameplay prefabs are unchanged.
- The saved [Standoff look](Standoff.json) matches the supplied file and Grip04 preset. Camera, orchard, lighting, breeze, matte portrait lighting, supersampling, inks, fighter smoothing and goblin texture treatment follow the first cartoon. The new exporter uses a temporary URP copy with 8192 main shadows, four cascades at 0.105, 0.239 and 0.50, and High soft filtering on the sun and pipeline. It warms up before capture and restores the original pipeline.

### Replay

1. Open `Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity` alone in Agent A. Set Game view to 9:16.
2. In Edit Mode choose **Crowd Punch → Cartoons → Replay The Safest Place**. The scene director binds **The Safest Place.playable** next to the scene. The group **01 - A show of hands** contains the locked camera, actors, breeze and six audio clips. The scene is also set to loop on Play.
3. Use the linked MP4 for finished shading and audio. The live Game view uses the scene shaders. **Crowd Punch → Cartoons → The Safest Place → Render shot 01 (frames 0-89)** regenerates silent, fully shaded PNGs under `Library/SafestPlace/01` from the saved scene. The check-poses entry renders selected frames only.

### Sound

Frame 14 begins the raise. The left and right cracks start at 20 and 27, peaking at 21 and 28. Goblin A reacts at 30, the palm swish starts at 47, and the gulp starts at 67. Cues use the first cartoon's Guard up v03, Flinch - Goblin A, Check fist v03 and Nervous breath, plus project wood cracks 01/02, light wood impacts 003/002 and bubble 02. The mix uses the six local stereo PCM files at their Timeline start samples, 800 samples per frame. No dialogue, music, settling metal or spectator bark.

### Take history

- [v01](Shot-01-v01.mp4) was the first complete internal render. The second fist briefly overlapped the hero's hair in projection.
- v02 adjusts that wrist and forearm and retains the identical AAC stream. This is the first take submitted for approval.

### Verification

Agent A started clean on `audit-a` at `6900eaa98` in Unity 6000.6.11f1. All additions are confined to the new cartoon, editor adapter and review folders and their Unity metadata. To return to that starting state, set aside these new folders with their metadata. The personal Editor and original cartoon were left alone.

- Saved and reopened the scene, checked all 12 bindings and 408 animated channels, and sampled two passes plus nonsequential seeks. All 15 sampled transforms matched. No drift measured on the 16 goblin foot and toe joints. The scene has one camera and listener and no gameplay scripts, rigidbodies or colliders.
- The adapted Grip04 triangle checks covered all four troopers over frames 0–89. No remaining hand/cuff or prop/body intersections were detected in those checks. Inspected full-size frames, moving shadow crops and the encoded cut. No obvious shadow shimmer seen.
- Verified restart and two loop boundaries using the replay menu from a closed Timeline. The unfocused Agent A Editor required an update fallback for a paused or stalled Timeline. Its audio meters read zero, so live speaker output remains unconfirmed. The review MP4 was checked separately with sound.
- The H.264 review has 90 distinct frames and stereo AAC at 48 kHz. Both streams are 1.500 seconds. The MP4 doubles as the cumulative cut.
- Full build selection returned 82 scenes and 6,557 dependencies. Demo selection returned 11 scenes and 1,135 dependencies. Neither references cartoon assets. No project Build Profile assets were found. No player builds were run.
- Unity compilation passed with no warnings in the new scripts. The runtime dotnet build passed with existing warnings. The Console had a pre-existing error. Pipeline also logged a timed-out dependency query during rendering and unsupported Editor status lookups. The dependency query subsequently passed. No cartoon exceptions remained.
- Unity guidance consulted included using-unity, unity-cli, unity-pipeline, worktrees.md, common-workflows.md, diagnostics-maintenance.md, integration-advanced.md, connectivity.md, scripts.md, runtime.md, build-and-compilation.md and editor-lifecycle-and-observability.md.
