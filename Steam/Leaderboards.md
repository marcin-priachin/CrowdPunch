# Steam leaderboard operations

The [83-board checklist](5756220-leaderboards.csv) is a review sheet for App ID
`5756220`. On 2026-12-24 the Unity Editor tool created 83 boards, then
verified all 83 by name, descending sort and numeric display in a second
read-only session. The Community Name column lists intended display names.
Community visibility, permissions and gameplay score QA remain unverified.
Do not send test scores to production.

## Unity Editor setup

On Windows, sign in to the Steam client with access to Crowd Punch and open
the Unity project in Edit Mode. The tool checks the project and Steam App ID
against 5756220. It uses a temporary session and the same V1 catalog as the
game. It does not submit scores.

- **Crowd Punch → Steamworks → Create Leaderboards** checks each API name.
  A successful lookup reporting no match triggers creation with descending
  numeric scores. It leaves existing definitions untouched.
- **Crowd Punch → Steamworks → Verify Leaderboards** performs read-only
  lookups and checks names, handles, sort direction and display type.
- **Crowd Punch → Steamworks → Cancel Leaderboard Setup** stops further
  requests. Already issued requests may complete on Steam. Verify before
  retrying. Entering Play Mode or recompiling also interrupts the run.

Check the Unity progress indicator and Console for the final count. Each run
writes a timestamped CSV in `Library/SteamLeaderboard-*.csv`. Handles are
session-specific. The client cannot verify Community Names or read and
write restrictions. Review those fields in App Admin.

## Steamworks settings

1. Use the exact API names in the CSV. Set numeric display, descending sort,
   global reads and ordinary client writes. Trusted boards require a separate
   server submission path. No publisher credentials belong in the game.
2. Leave Community Name empty for all level boards. Their ranking integer
   encodes points and inverse punches. Use the two supplied Community Names
   for Campaign Score and Biggest Punch. All 83 remain visible in game.
3. Check the configured names, visibility, reads and writes in Steamworks.
   The release adapter uses FindLeaderboard, validates name, sort and
   display type, then caches current-session handles. A failed definition
   check pauses that board until restart. A lookup never creates a board.
4. Validate using authorized accounts and an isolated Steam test environment.
   A game branch under the same App ID can still share production boards.
   The editor mock has no network connection. Disable the debug campaign
   for an ordinary mock campaign test. Real uploads require the Windows
   non-development player with a valid Steam account.

Use the Steam launch option `-leaderboards-read-only` for preflight in a
Windows release. It suppresses ranked attempts and all leaderboard uploads,
including queued work. It does not disable normal campaign saves or achievements.
Open Leaderboards to inspect views. Background checks visit one board at a
time. Look for `[Leaderboards]` diagnostics in the player log. Verify the
Steamworks definitions separately. To pause only one board while retaining
new attempts, use e.g. `-leaderboards-pause=CP_LEVEL_008_V1`. Repeat the
option for additional boards. Remove these options on the next launch to
resume normal processing.

## V1 record contract

All boards use KeepBest. Never reassign a board name to a different encoding.
The detail arrays below contain signed 32-bit integers.

| Category | Ranking value | Details in order |
|---|---|---|
| Level | points × 10,000 + 9,999 − punches | 1, level number, points, punches, credited defeats, maximum multi-KO count, 1 |
| Campaign | sum of best confirmed level points | 1, count, 3 completion mask words, 1 |
| Biggest Punch | highest multi-KO count | 1, level number, victory flag, 1 |

Bit 0 represents level 1. Bit 80 represents level 81. A tie retains existing
metadata. Identical clear points with fewer punches improve the level
ranking but do not change the campaign sum. V1 accepts 0–214,747 points and
0–9,999 punches. An out-of-range result is retained in local campaign play.
The authored normal, linked and elite allocations for the 45 wave and
defense encounters reach at most 336 first-life units in this revision.
Check objective replenishment, delayed bonuses and long attempts separately
when balancing. The network range is not a gameplay cap.

Biggest Punch accepts at least two credited KOs on an ordinary wave-clear
level listed in the checklist, on victory or normal defeat. An abandoned
attempt does not qualify. Only a fresh eligible run produces a record.
No previously stored campaign score is imported. Clearing a campaign
leaves account records and pending uploads intact.

## Verification and recovery

- Run LeaderboardTests and SteamIntegrationTests in EditMode. Check the
  08 wave, 04 objective, 24 defense, 78 crowd and 81 finale result flows.
  Verify that the last delayed KO is counted and an abandoned save is not.
- On the test service, upload one clear and improve the same score by one
  punch. Compare two friends and a nearby rank. Test a new chain on defeat,
  an offline reconnect, two devices with different bests and rapid retries.
  Confirm that gameplay, menu focus and cloud saves remain independent.
- Each verified account uses its own local leaderboard cache with a backup.
  Preserve pending records before troubleshooting. Corrupt snapshots are
  isolated. A stalled request keeps its upload slot until a callback or
  session restart. Restart after correcting a missing definition.
- Client records are untrusted. Investigate impossible records in Steamworks.
  Removing an individual score alone cannot lower a KeepBest aggregate.
  Coordinate aggregate correction and invalidation of stale cached records
  before resuming uploads. Use new versioned IDs for incompatible rule changes.

See Valve's [leaderboard configuration](https://partner.steamgames.com/doc/features/leaderboards)
and [score and request API](https://partner.steamgames.com/doc/api/ISteamUserStats#UploadLeaderboardScore).
