# Entities SubScene asset lifetime

CP-LS-01 affects campaign scene transitions (LOOP-006/007) in the Entities source shipped with Unity 6000.6.11f1. The original loader adds each section's object IDs to the asset collector's roots for the rest of the session. This includes generated lightmap textures and materials.

The patch gives each load operation ownership of its ID array. During deserialization the job and asset collector both read the array. Successful completion moves the entities to the destination world before disposing the load operation. At that point the normal Entities and graphics root scanners can find the live assets. The disposal path also waits for deserialization if a load is canceled, then releases the array. Other operations retain their own roots.

## Apply to a fresh checkout or build worker

Run this before opening or building the project on Windows. Set the path to the project's pinned Unity Editor.

```powershell
& ./Tools/UnityPatches/Install-EntitiesSceneStreamingFix.ps1 -UnityEditorPath 'C:/Program Files/Unity/Hub/Editor/6000.6.11f1/Editor/Unity.exe'
```

The script copies Unity's installed Entities package to an ignored embedded package in this checkout. Git tracks the patch and the installer. Fresh checkouts need this command for the fix to take effect. Unity's package resolver may update its lock file to reflect the local source and dependency depth. In the Editor, verify that Entities resolves to `Packages/com.unity.entities` before testing or building. The installer checks the original loader's hash to avoid silently patching a different Unity revision.

When upgrading Unity, compare the new loader and rerun the reproduction before carrying this patch forward. To revert locally, close Unity and move the generated `Packages/com.unity.entities` directory out of `Packages`, then reopen the project and let Unity resolve the built-in version.

## Reproduce and verify

Use the Bootstrap Editor preview with level 81 selected. Alternate level 81 and the main menu at least five times. Sample one second after each entry finishes. The main menu intentionally loads level 1, so compare menu samples with menu samples and level 81 samples with level 81 samples. With the patch, the active operation set should be empty at each settled checkpoint. Texture array and lightmapped material counts should plateau after warm-up. Check that the active level still has its lightmaps, actors and physics. The same test can also run in a standalone development build with a disposable campaign save. Use same-chapter cleanup behavior as a separate test for CP-LS-02.

On Unity 6000.6.11f1, the patched Editor held at four texture arrays across
eight round trips. Each level 81 checkpoint had 25 shadow-mask materials and
488 entities. Each menu checkpoint had 10 shadow-mask materials and 51 entities.
The loader had zero temporary roots at every checkpoint, and the sampled live
ECS lightmap arrays and baked probes remained valid.

A Windows development Player built with Bootstrap and campaign levels 1 and 81
also passed eight round trips. It held at three texture arrays, with 25
shadow-mask materials in level 81 and 10 in the menu preview. Every settled
checkpoint had zero temporary loader roots, valid lightmap arrays and baked
probes. Graphics allocation at the first and last visit was stable within 1 MiB
for both destinations. This exercised the Player's content loading path with the
patch installed.
