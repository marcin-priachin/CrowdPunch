# Marketing Studio

Open **Crowd Punch > Marketing Studio** in the Unity Editor. All artwork comes from project assets. Work in a wider dock or maximise the window for a larger preview.

## Starting points

| From preset | Saved compositions | Direction |
| --- | --- | --- |
| Impact | Aftershock, Dragon Rush | A warm punch close-up with the wordmark on the left |
| Face Off | Midnight Mob, Cold Snap | Cool colours with the wordmark between two opponents |

Use **Open** to edit a saved composition. **Save** updates that composition. Type a different name before saving or choose **Save copy** for a separate file. **Save preset** stores a new template with all layers, camera frames and overrides. **From preset** loads an independent draft. Presets can be renamed in the Project window.

## Campaign close-ups

Choose **Open > Village Haymaker** and select **Close-up** in the format menu for the text-free punch composition. The other five are Emberworks Hook, Aqueduct Launch, Twilight Knockout, Canyon Cross and Frostbound Fist. The background layers use stills from campaign scenes 01, 13, 26, 41, 53 and 64 respectively. The fighter and baseline goblin are independently posed models. The impact is made from separate image layers.

Under **Camera, lights & backdrop**, **Crisp lighting** adds sharper shading, texture detail and self-shadows within each model layer. The other compositions keep their original lighting by default. Select the campaign image layer and reduce **Defocus** to bring the scenery into focus. This setting uses the texture's mipmaps.

**Village Haymaker - Follow Through** adds a gold impact and a tapered trail. Adjust the opacity of Wake, Drift, Slipstream and Wind for a more subtle or pronounced trail. **Red as alpha** lets single-channel effect textures use the layer tint. On the fighter, **Smooth normals** reduces jagged lighting on folds in the posed mesh. It affects only the temporary skinned mesh used for preview and export.

## Character portraits

For a flat cartoon look, choose **Village Haymaker - Cartoon**. Under **Camera, lights & backdrop**, **Matte cartoon** uses three colour bands with no glossy highlights or rim reflections. It requires **Crisp lighting** and **Portrait lighting**. Adjust **Texture detail** to sharpen the paint. With **Fighter finish** on, the editor reads the original player atlas into a temporary texture to avoid game texture compression. The saved artwork uses zero **Catchlight** to keep the eye corner dark.

On the fighter layer, **Pose correction > Fold repair** uses the unposed mesh and bone weights to reduce creases at the shoulders, torso and arms. Lower the slider to retain more of the pose's original folds. It leaves the imported mesh, rig and animation clip untouched.

Open **Village Haymaker - Portrait** and select **Close-up**. Compare it with **Village Haymaker - Follow Through** for the same camera and layer placements. The new settings start disabled on other compositions.

- Select **Fighter - guard**. **Pose correction** blends joint rotations to restore arm volume, relaxes pinched areas, and blends angle-weighted normals. **Subdivide** rounds the silhouette with one subdivision pass. The arm controls use the fighter's Mixamo bone naming. Pose changes are saved in **Joint offsets**. All geometry edits apply to a temporary mesh.
- Under **Camera, lights & backdrop**, enable **Crisp lighting** and **Portrait lighting**. The key, fill and rim directions use pitch and yaw in degrees. Use **Band softness** to adjust transitions between tones and **Highlights** to adjust reflections.
- **Fighter finish** adds separate shading responses for skin, hair, cloth and leather under portrait lighting. The gaze and catchlight controls use the eye regions of the existing PlayerModel atlas. The corneal highlight is simulated in the shader. If the atlas layout changes, recalibrate the eye coordinates in StudioPortrait.cginc.
- **Supersample** renders four subpixel samples per model at the selected resolution. It increases preview and export time. Disable it for quicker pose adjustments and enable it before final export.

## Layout

- Select a format at the top right. The preview renders at the listed pixel dimensions and scales to fit. The small capsule also shows a half-size proof. Guides are preview-only.
- Layers are listed front to back. Select one to drag it over the preview or scroll to scale. A centre of (0.5, 0.5) is the middle. Height 1 means one canvas height. Place an image or environment behind the characters with **Back**.
- Turn on **Override layout** before moving a layer for one format. The asterisk indicates a local layout, including visibility. Turning it off discards the override and restores the shared layout. The examples use Steam Main as their shared layout. Camera framing and colour wash have a separate override.
- Use **+ Model** for mesh prefabs or imported models. Select a compatible animation clip, scrub its normalised time, then add local joint rotations. Each model is a separate 3D layer with internal depth. Camera controls affect the 3D layers together. Use model rotation for individual angles.
- Use **+ Image** for a project texture, including a transparent logo. **+ Text** takes a dynamic project font. Use separate layers to position words independently. Ink, tracking, colours, poses, assets and lights are shared across sizes.

## Steam Library

Choose **Export Library** to write all four PNGs for the open draft at Steam's upload dimensions. Individual Library formats also work with **Export current**. Steam creates the smaller versions automatically.

| Format | Upload size | Preview and layout |
| --- | --- | --- |
| Library Capsule | 600 x 900 | Starts from Steam Vertical. Use the 300 x 450 proof to check readability. |
| Library Header | 920 x 430 | Starts from Steam Header and can be adjusted independently. |
| Library Hero | 3840 x 1240 | Starts from Close-up or Wide Banner. Keep the face inside the centred 860 x 380 guide. Use **Shift all X / Y** to move the shot together. |
| Library Logo | 1280 wide or 720 tall | Only title layers, with transparency. Set **Width / height** under **Camera, lights & backdrop**. |

**Library role** controls which layers appear. Automatic recognises the existing CROWD and PUNCH words and the combined CROWD PUNCH title. Set a custom title image or text to **Title**. Exclude any additional branding baked into separate images with **Exclude**. Only title text appears in the Capsule or Header. The Hero omits all text and designated title images. Check background images for embedded lettering.

Moving, scaling or hiding a layer in a Library format creates a local override automatically. Turn off **Override layout** to restore its starting placement. Save changes to the composition or a preset to reuse them. In the Hero preview, try the logo at bottom left, top centre, middle centre or bottom centre. Placement is approximate and preview-only. Upload the Hero and Logo separately and set the final position in Steam.

## Steam icons

Choose **Open** and select an **Icon -** composition. Knockout, Mean Green, Prizefighter and Wordmark each have separate full game and Demo versions. The Demo lettering is an editable text layer. Use **Save copy** for a new design.

For any existing composition, start with **Steam Shortcut 512 x 512** in the format menu. This starts from Social Square. Editing the icon layout or camera creates an override and leaves Social Square unchanged. Both smaller icons follow the 512 px frame until you edit them separately. Use the 16, 32 and 64 px previews to check the silhouette.

**Export icons** writes four files for the current draft. The export scale does not change their dimensions.

| Output | Files |
| --- | --- |
| Steam Shortcut 512 | 512 x 512 PNG |
| Steam Shortcut 256 | 256 x 256 PNG and an ICO containing 256, 128, 64, 32 and 16 px images |
| Steam App Icon | 184 x 184 opaque JPG |

Use **Export current** for just the selected row. **Transparent backdrop** applies to shortcuts. The app icon always uses the composition backdrop. To use the dedicated app artwork, uncheck **Convert shortcut icon to app icon at upload time** in Steamworks, upload one shortcut PNG or ICO, and upload the JPG separately.

## Export

Choose **Batch export** for all formats, the previous 16 without icons, or the original 12 including separate left and right broadcast panels. Choose 1x for exact platform dimensions. Higher multipliers up to 4x produce larger masters. **Transparent backdrop** removes the generated backdrop. Hide image or scenery layers as well to isolate a subject. Library outputs always use their specified dimensions and transparency. The trailer card contains editable sample call-to-action text. Review it before publication.

For a 2886 x 2232 master choose **Close-up**, **2x** and **Export current**. For 3840 x 2160 artwork choose **Trailer End Card**, hide the three text layers and use **Export current** at **2x**.

Exports go to a new timestamped folder in `MarketingExports` beside `Assets`. A cancelled batch keeps completed files. Templates and compositions live under this editor-only directory. The tool uses a preview scene and an isolated mesh shader for base textures, colour, key light, fill and rim. It does not reproduce gameplay effects, particles, procedural scenery scripts, full custom material shaders or post-processing. It never needs a level open or Play mode.
