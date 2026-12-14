using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    // INFO-007, FINALE-007: consumes copied health only; ECS owns boss state.
    public sealed class BossHealthBar : MonoBehaviour
    {
        private const float PreferredWidth = 900f;
        private const float PlayerTrackGap = 24f;

        private GameObject root;
        private RectTransform viewport, track, fill, playerTrack;
        private GauntletSequence sequence;
        private bool hasHealth;

        private void OnEnable()
        {
            EnsureUi();
            sequence = FindFirstObjectByType<GauntletSequence>();
            playerTrack = FindAnyObjectByType<PlayerHealthBar>()?.transform as RectTransform;
            RefreshVisibility();
        }

        private void OnDisable() { Hide(); }
        private void OnDestroy() { if (root != null) Destroy(root); }

        private void LateUpdate()
        {
            RefreshVisibility();
        }

        public void Present(float healthFraction)
        {
            EnsureUi();
            fill.anchorMax = new Vector2(Mathf.Clamp01(healthFraction), 1);
            hasHealth = healthFraction > 0;
            RefreshVisibility();
        }

        public void Hide()
        {
            hasHealth = false;
            if (root != null) root.SetActive(false);
        }

        private void RefreshVisibility()
        {
            if (root == null) return;
            bool visible = isActiveAndEnabled && hasHealth && !FeedbackTimeController.IsSuspended &&
                (sequence == null || sequence.Screen == CampaignScreen.Playing && !sequence.RunFailed
                    && !sequence.PlayerDefeated && !sequence.RunComplete);
            root.SetActive(visible);
            if (visible) FitTrack();
        }

        private void FitTrack()
        {
            float width = PreferredWidth;
            if (playerTrack != null)
            {
                // Both HUDs are screen-space overlays. Measure the full track so the damage chip
                // has the same clearance as full health, including on the finale's separate canvas.
                Vector3 worldRightEdge = playerTrack.TransformPoint(new Vector3(playerTrack.rect.xMax, 0, 0));
                float playerRightEdge = viewport.InverseTransformPoint(worldRightEdge).x;
                float halfSpan = viewport.rect.center.x - playerRightEdge - PlayerTrackGap;
                width = Mathf.Clamp(2f * halfSpan, 0f, PreferredWidth);
            }
            if (!Mathf.Approximately(track.rect.width, width))
                track.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        private void EnsureUi()
        {
            if (root != null) return;
            root = new GameObject("Boss health", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(transform, false);
            // Campaign bars are nested under GameCanvas; span its full screen rect.
            viewport = (RectTransform)root.transform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 1;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            var bar = new GameObject("Boss health bar", typeof(RectTransform), typeof(Image));
            track = (RectTransform)bar.transform;
            track.SetParent(viewport, false);
            track.anchorMin = track.anchorMax = new Vector2(.5f, 1);
            track.pivot = new Vector2(.5f, .5f);
            track.anchoredPosition = new Vector2(0, -60);
            // Match the player's 14-pixel fill height; extend its length at the same top margin.
            track.sizeDelta = new Vector2(PreferredWidth, 14);
            var background = bar.GetComponent<Image>();
            background.color = CelComicUi.HealthBarTrack;
            background.raycastTarget = false;

            var fillObject = new GameObject("Health fill", typeof(RectTransform), typeof(Image));
            fill = (RectTransform)fillObject.transform;
            fill.SetParent(track, false);
            CelComicUi.Stretch(fill);
            var image = fillObject.GetComponent<Image>();
            image.color = new Color(.9f, .12f, .12f);
            image.raycastTarget = false;
        }
    }
}
