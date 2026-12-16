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

## Win64 release check (HW-01)

For the Windows player use **Crowd Punch > Build > Windows Release** after the
package setup above. The same entry point for batch builds is
`-executeMethod CrowdPunch.Editor.WindowsReleaseBuild.Build`. It builds the
registered campaign into a new `Builds/Windows-<UTC timestamp>/` folder. Use a
clean checkout and keep private debug symbols and Unity's backup folder outside
the depot. No upload is performed.

The release command maps the checkout to `/_/CrowdPunch` in compiler-generated
source and symbol paths (BI-08). Remap that prefix to the matching checkout
when debugging privately. A regular Build Profiles build bypasses the compiler
mapping. Check the output DLLs for workstation paths and demo assemblies before
staging. Keep the approved package record and test the offline guest path with
a disposable owner and guest profile (BI-02, BI-03).

Campaign scene packing shares identical imported color textures in the Windows
player, keeping each original shadow mask and lightmap slot (BI-06, VISION-006).
Source EXRs and SubScene baking inputs remain independent. Compare the finished
lightmaps after a rebake, especially levels 63 and 79. Demo-only assets belong
outside Resources and demo assemblies should remain Editor-only (BI-07).

Run the installer above as the first step on every new release worker, before launching Unity. The Win64 non-development build callback checks the package Unity resolved for the Unity.Scenes assembly and verifies the patched loader's SHA-256 after normalizing line endings to LF and encoding as UTF-8. A built-in, missing or different loader stops the build. Do not repair a running build by swapping packages.

Archive `Library/CrowdPunch/Builds/<build GUID>.txt` with the successful build log and depot ID. This records the output, Unity version and loader identity outside the player. Development builds remain available for controlled comparisons. For a Unity upgrade, review the loader changes and repeat the lifetime checks before updating the approved hash in `EntitiesLoaderBuildCheck.cs`.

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
