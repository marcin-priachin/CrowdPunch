using CrowdPunch.Mono.Audio;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using UnityEngine;

namespace CrowdPunch.Mono.UI
{
    /// <summary>
    /// Scene-level MonoBehaviour bootstrap for hybrid player-to-ECS bridge wiring.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private PlayerEcsBridge playerBridge;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerPunch playerPunch;
        [SerializeField] private GameObject gameCanvasPrefab;
        [SerializeField] private bool createGameCanvas = true;
        [SerializeField] private bool showEnemyHealthBars = true;
        [SerializeField] private bool showEnemyStates = true;

        [SerializeField] private CrowdPunch.Configuration.CombatFeedbackSettings combatFeedbackSettings;

        private void Awake()
        {
            var graphics = gameObject.AddComponent<GameplayGraphics>();
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener != null && !listener.TryGetComponent<ListenerPeakLimiter>(out _))
                listener.gameObject.AddComponent<ListenerPeakLimiter>();
            if (playerBridge == null)
            {
                playerBridge = FindFirstObjectByType<PlayerEcsBridge>();
            }

            EnsurePlayerController();
            EnsurePlayerPunch();
            EnsurePlayerHealth();
            EnsurePlayerHitAnimation();
            if (playerHealth != null && !playerHealth.TryGetComponent<PlayerDefeatAnimation>(out _))
                playerHealth.gameObject.AddComponent<PlayerDefeatAnimation>();
            if (GetComponent<FeedbackTimeController>() == null) gameObject.AddComponent<FeedbackTimeController>();
            if (combatFeedbackSettings == null)
                combatFeedbackSettings = Resources.Load<CrowdPunch.Configuration.CombatFeedbackSettings>("CombatFeedbackSettings");
            if (combatFeedbackSettings == null)
                combatFeedbackSettings = ScriptableObject.CreateInstance<CrowdPunch.Configuration.CombatFeedbackSettings>();
            graphics.Configure(combatFeedbackSettings);
            var combatFeedback = GetComponent<CombatFeedback>();
            if (combatFeedback == null) combatFeedback = gameObject.AddComponent<CombatFeedback>();
            combatFeedback.Configure(playerBridge, combatFeedbackSettings);
            if (!TryGetComponent<GameplaySfx>(out var gameplaySfx)) gameplaySfx = gameObject.AddComponent<GameplaySfx>();
            gameplaySfx.Configure(playerBridge, combatFeedbackSettings, FindAnyObjectByType<GauntletSequence>());
            EnsurePunchTrajectoryPreview();
            EnsureExplosionFeedback();
            if (playerBridge != null && playerBridge.GetComponent<ProjectileVfxPresentation>() == null)
                playerBridge.gameObject.AddComponent<ProjectileVfxPresentation>();
            PlayerBridgeRegistry.Register(playerBridge);
            EnsureGameCanvas();
            EnsurePauseMenu();
            EnsureEnemyHealthBarCanvas();
            BindPlayerHealthBars();
        }

        private void OnDestroy()
        {
            PlayerBridgeRegistry.Unregister(playerBridge);
        }

        public void RestartGame()
        {
            CrowdPunch.Mono.Player.FeedbackTimeController.CancelEffects();
            var sequence = FindFirstObjectByType<CrowdPunch.Mono.Levels.GauntletSequence>();
            if (sequence != null && sequence.CurrentLevelIndex >= 0)
            {
                sequence.RestartCurrentLevel();
                return;
            }
            ReactivatePlayerObject();
            EnsurePlayerController();
            EnsurePlayerPunch();
            EnsurePlayerHealth();

            playerController?.ResetPlayerState();
            playerPunch?.ResetPunchState();
            playerHealth?.ResetHealth();
            GameRestartRegistry.RequestRestart();
            BindPlayerHealthBars();
        }

        private void ReactivatePlayerObject()
        {
            GameObject playerObject = null;

            if (playerBridge != null)
            {
                playerObject = playerBridge.gameObject;
            }
            else if (playerHealth != null)
            {
                playerObject = playerHealth.gameObject;
            }
            else if (playerController != null)
            {
                playerObject = playerController.gameObject;
            }

            if (playerObject != null && !playerObject.activeSelf)
            {
                playerObject.SetActive(true);
            }
        }

        private void EnsurePlayerController()
        {
            if (playerController != null || playerBridge == null)
            {
                return;
            }

            playerController = playerBridge.GetComponent<PlayerController>();
        }

        private void EnsurePlayerPunch()
        {
            if (playerPunch != null || playerBridge == null)
            {
                return;
            }

            playerPunch = playerBridge.GetComponent<PlayerPunch>();
        }

        private void EnsurePlayerHealth()
        {
            if (playerHealth != null || playerBridge == null)
            {
                return;
            }

            playerHealth = playerBridge.GetComponent<PlayerHealth>();
            if (playerHealth == null)
            {
                playerHealth = playerBridge.gameObject.AddComponent<PlayerHealth>();
            }
        }

        private void EnsurePlayerHitAnimation()
        {
            if (playerBridge != null && playerBridge.GetComponent<PlayerHitAnimation>() == null)
            {
                playerBridge.gameObject.AddComponent<PlayerHitAnimation>();
            }
        }

        private void EnsurePunchTrajectoryPreview()
        {
            if (playerBridge != null && playerBridge.GetComponent<PunchTrajectoryPreview>() == null)
            {
                playerBridge.gameObject.AddComponent<PunchTrajectoryPreview>();
            }
        }

        private void EnsureExplosionFeedback()
        {
            if (playerBridge != null && playerBridge.GetComponent<ExplosionFeedback>() == null)
            {
                playerBridge.gameObject.AddComponent<ExplosionFeedback>();
            }
        }

        private void EnsureGameCanvas()
        {
            if (!createGameCanvas || FindFirstObjectByType<PlayerHealthBar>() != null)
            {
                return;
            }

            GameObject prefab = gameCanvasPrefab != null
                ? gameCanvasPrefab
                : Resources.Load<GameObject>("GameCanvas");

            if (prefab != null)
            {
                Instantiate(prefab);
            }
        }

        private void BindPlayerHealthBars()
        {
            if (playerHealth == null)
            {
                return;
            }

            foreach (PlayerHealthBar healthBar in FindObjectsByType<PlayerHealthBar>(FindObjectsSortMode.None))
            {
                healthBar.Bind(playerHealth);
            }
        }

        private void EnsurePauseMenu()
        {
            PauseMenu pauseMenu = FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include);
            if (pauseMenu == null)
            {
                Canvas canvas = FindFirstObjectByType<Canvas>();
                if (canvas != null)
                {
                    pauseMenu = canvas.gameObject.AddComponent<PauseMenu>();
                }
            }

            var movement = playerController?.MovementSettings;
            pauseMenu?.Configure(movement?.InputActions, movement, playerPunch?.PunchAction);
        }

        private void EnsureEnemyHealthBarCanvas()
        {
            EnemyHealthBarCanvas enemyCanvas = FindFirstObjectByType<EnemyHealthBarCanvas>();
            if (enemyCanvas != null)
            {
                enemyCanvas.Configure(showEnemyHealthBars, showEnemyStates);
                return;
            }

            Canvas canvas = FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                enemyCanvas = canvas.gameObject.AddComponent<EnemyHealthBarCanvas>();
                enemyCanvas.Configure(showEnemyHealthBars, showEnemyStates);
            }
        }
    }
}
