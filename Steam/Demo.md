# Crowd Punch Demo on Windows

## Choose encounters

Select `Assets/CrowdPunch/Data/Campaign/DemoCampaign.asset` in the Project
window. Pick a stable ID and title on each row, drag rows to change order, or
use + and - to add and remove entries. Save and rebuild. The two-column Level
Select screen supports 1 to 10 distinct playable entries. The first is always
Level 1. Clearing the last entry ends the demo even when it is a normal arena.
Use the full Campaign asset for reference only. The initial selection is
`cp-001` through `cp-010` inclusive, ending with Falling Giants.

## Build and stage

Use the pinned Unity version and the [embedded Entities loader](../Tools/UnityPatches/README.md).
Select Windows x64. Keep CROWDPUNCH_DEMO out of Player Settings. The build
adds it to the demo player compilation only. Leave Bootstrap and Build Settings
on the full campaign.

1. Choose **Crowd Punch > Build > Windows Demo**. Batch entry point
   `CrowdPunch.Editor.WindowsReleaseBuild.BuildDemo`. Each build goes under
   `Builds/Windows-Demo-<UTC timestamp>/player/`. Keep the original and the
   report files private.
2. Run the following from the checkout root, substituting the build's actual
   timestamp. The script refuses to reuse an existing stage.

   ```powershell
   ./Tools/Stage-WindowsDemo.ps1 -BuildDirectory ./Builds/Windows-Demo-<timestamp>
   ```

3. Review `requested-scenes.txt`, `packed-scenes.txt`, `build-files.txt` and
   `upload-files.txt`. The stage contains only the release files under
   `content/`. Keep `output/` for the SteamPipe cache. The inline depot mapping in
   `scripts/app_build_5964740.vdf` uses the
   [Valve simple build format](https://partner.steamgames.com/doc/sdk/uploading).
   The staging script never logs in or uploads.
4. **Crowd Punch > Build > Windows Release** remains the full game. Batch
   entry point `CrowdPunch.Editor.WindowsReleaseBuild.Build`. Verify Bootstrap
   plus 81 levels in the full options and no demo define. Full builds go to
   `Builds/Windows-<UTC timestamp>/CrowdPunch.exe`.

## Identity and storage

`Assets/CrowdPunch/Scripts/Mono/Platform/PlatformSession.cs` defines
`DemoAppId` (5964740) and `FullAppId` (5756220). SteamSession uses the selected
ID for restart and validation. The wishlist button always opens the full game's
store page, with a browser fallback to https://store.steampowered.com/app/5756220/.
The demo never grants achievements, queues rankings, syncs Cloud, or opens a
campaign profile. Device preferences remain local. The staging script contains
the upload IDs, including the sole depot 5964741. Do not ship steam_appid.txt.

## Regression checklist

- Run Edit Mode DemoCampaignTests, CampaignTests, CampaignCloudTests,
  CampaignMusicTests, CampaignAchievementTests, LeaderboardTests,
  PlatformCompatibilityTests, InputGlyphTests and SteamIntegrationTests with
  the default asset. Use mock services and disposable saves. The demo tests
  clone the asset, exercise invalid lists and verify subsequent full options.
- In an isolated demo session, check Play Demo, failure, retry, best score,
  Continue, replay, Level Select, pause, final result and return to menu.
  Relaunch and verify only Level 1 is unlocked. Check keyboard, mouse, Xbox
  and PlayStation at 1280 x 800, including an overlay round trip and exit.
- For a custom test build use cp-011, cp-010, cp-005. Confirm Foundry then
  Village presentation, labels 1, 2, 3 and Demo Complete on Crossfire.
  Restore the intended lineup before staging. Check no ranking, save reset,
  cloud or chapter prompts appear. Verify the full edition retains progression,
  local preferences and the normal Steam service paths using mocks.

## Owner handoff

Submit demo Store Presence for review if pending. Check and publish only the
intended demo Steamworks settings. Use installation folder `Crowd Punch Demo`
and launch `CrowdPunchDemo.exe` at depot root with no arguments or working
directory override. Upload the reviewed VDF to app **5964740**, depot **5964741**.
Assign that build to the demo's default branch. Install and launch from Steam,
verify the running app ID and exit/relaunch behavior, and play for at least five
minutes before submitting the demo build for review. Check wishlist overlay
return on both controller types. January 8, 2027 is a scheduling date only.
