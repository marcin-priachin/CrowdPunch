using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using UnityEngine;

namespace CrowdPunch.Mono.UI
{
    /// <summary>Running score and chain callouts on the campaign canvas (SCORE-001).</summary>
    [DefaultExecutionOrder(100)] // Project after the camera has followed the player.
    public sealed class LevelScoreFeedback : MonoBehaviour
    {
        private GauntletSequence sequence;
        private PauseMenu menu;
        private PlayerEcsBridge bridge;
        private LevelScoreTally tally;
        private LevelChainCallouts callouts;
        private uint restartSequence;

        public void Configure(GauntletSequence gauntletSequence, PauseMenu pauseMenu)
        {
            sequence = gauntletSequence;
            menu = pauseMenu;
            tally = new LevelScoreTally(transform);
            callouts = new LevelChainCallouts(transform);
            restartSequence = GameRestartRegistry.Sequence;
        }

        private void LateUpdate()
        {
            if (sequence == null) return;
            PlayerBridgeRegistry.TryGetBridge(out var activeBridge);
            if (bridge != activeBridge)
            {
                Unsubscribe();
                bridge = activeBridge;
                if (bridge != null)
                {
                    bridge.ScoreAwarded += QueueAward;
                    bridge.PunchChainScored += QueueCallout;
                }
            }

            SyncRestart();
            bool visible = CanShowScore();
            if (visible && bridge != null) tally.SyncPoints(bridge.LevelPoints);
            tally.Tick(visible, Mathf.Min(Time.unscaledDeltaTime, .05f));
            if (visible) callouts.Tick(Time.unscaledTimeAsDouble);
            else callouts.Reset();
        }

        private bool CanShowScore() => sequence.Screen == CampaignScreen.Playing &&
            !menu.IsMenuOpen && !sequence.RunComplete && !sequence.TransitionInProgress && !sequence.RunFailed;

        private void QueueAward(Vector3 worldPosition, int points)
        {
            if (sequence.Screen != CampaignScreen.Playing || sequence.TransitionInProgress || sequence.RunFailed) return;
            SyncRestart();
            tally.Queue(worldPosition, points);
        }

        private void SyncRestart()
        {
            if (restartSequence == GameRestartRegistry.Sequence) return;
            restartSequence = GameRestartRegistry.Sequence;
            tally.Reset();
            callouts.Reset();
        }

        private void QueueCallout(uint punchSequence, int defeats)
        {
            if (!CanShowScore()) return;
            SyncRestart();
            callouts.Minimal = bridge.MinimalScoreHud;
            callouts.Queue(punchSequence, defeats, Time.unscaledTimeAsDouble);
        }

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (bridge == null) return;
            bridge.ScoreAwarded -= QueueAward;
            bridge.PunchChainScored -= QueueCallout;
        }
    }
}
