using System.Collections.Generic;
using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    /// <summary>
    /// Pooled screen-space presentation for enemy health.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class EnemyHealthBarCanvas : MonoBehaviour
    {
        private const float BarWidth = 64f;
        private const float BarHeight = 7f;
        private const float StateLabelHeight = 16f;
        private const float WorldHeightOffset = 1.5f;

        private sealed class BarView
        {
            public RectTransform Root;
            public GameObject HealthBar;
            public RectTransform Fill;
            public Text StateLabel;
            public bool WasPublished;
            public float HitTime, Health;
        }

        [SerializeField] private bool showHealthBars = true;
        [SerializeField] private bool showStateLabels = true;

        private readonly Dictionary<int, BarView> activeViews = new Dictionary<int, BarView>();
        private readonly Stack<BarView> availableViews = new Stack<BarView>();
        private readonly List<int> hiddenIds = new List<int>();
        private RectTransform canvasRect;
        private Canvas canvas;
        private UnityEngine.Camera worldCamera;
        private BossHealthBar bossHealthBar;
        private bool bossWasPublished;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvasRect = (RectTransform)transform;
        }

        private void OnEnable()
        {
            EnemyHealthBarCanvasRegistry.Register(this);
        }

        private void OnDisable()
        {
            EnemyHealthBarCanvasRegistry.Unregister(this);
            if (bossHealthBar != null) bossHealthBar.Hide();
        }

        public void Configure(bool healthBarsVisible, bool stateLabelsVisible)
        {
            showHealthBars = healthBarsVisible;
            showStateLabels = stateLabelsVisible;
        }

        public void BeginFrame()
        {
            bossWasPublished = false;
            foreach (BarView view in activeViews.Values)
            {
                view.WasPublished = false;
            }
        }

        public void PublishBoss(float normalizedHealth)
        {
            if (bossHealthBar == null) bossHealthBar = gameObject.AddComponent<BossHealthBar>();
            bossWasPublished = true;
            bossHealthBar.Present(normalizedHealth);
        }

        public void Publish(
            int displayId,
            Vector3 worldPosition,
            float normalizedHealth,
            bool healthVisible,
            bool ignoreGlobalHealthBarOption,
            string stateLabel)
        {
            bool displayHealth = (showHealthBars || ignoreGlobalHealthBarOption) && healthVisible;
            bool displayState = showStateLabels && !string.IsNullOrEmpty(stateLabel);
            if (!displayHealth && !displayState)
            {
                return;
            }

            if (!TryProject(worldPosition, out Vector2 localPosition)) return;

            bool fresh = !activeViews.TryGetValue(displayId, out BarView view);
            if (fresh)
            {
                view = GetOrCreateView();
                activeViews.Add(displayId, view);
            }

            view.WasPublished = true;
            view.Root.anchoredPosition = localPosition;
            float health = Mathf.Clamp01(normalizedHealth);
            if (fresh) view.HitTime = float.NegativeInfinity;
            if (displayHealth && health < (fresh ? 1f : view.Health))
                view.HitTime = Time.unscaledTime;
            view.Health = health;
            view.Fill.anchorMax = new Vector2(health, 1f);
            float recoil = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects) ? 0f
                : 1f - Mathf.Clamp01((Time.unscaledTime - view.HitTime) / .19f);
            view.HealthBar.transform.localScale = new Vector3(1f, 1f + .65f * recoil * recoil, 1f);
            view.StateLabel.text = stateLabel;
            view.HealthBar.SetActive(displayHealth);
            view.StateLabel.gameObject.SetActive(displayState);
        }

        private bool TryProject(Vector3 worldPosition, out Vector2 localPosition)
        {
            localPosition = default;
            worldCamera ??= UnityEngine.Camera.main;
            if (worldCamera == null) return false;
            Vector3 screenPosition = worldCamera.WorldToScreenPoint(worldPosition + Vector3.up * WorldHeightOffset);
            return screenPosition.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, screenPosition, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                out localPosition);
        }

        public void EndFrame()
        {
            if (!bossWasPublished && bossHealthBar != null) bossHealthBar.Hide();
            hiddenIds.Clear();
            foreach (KeyValuePair<int, BarView> pair in activeViews)
            {
                if (!pair.Value.WasPublished)
                {
                    hiddenIds.Add(pair.Key);
                }
            }

            foreach (int displayId in hiddenIds)
            {
                BarView view = activeViews[displayId];
                activeViews.Remove(displayId);
                view.Root.gameObject.SetActive(false);
                availableViews.Push(view);
            }
        }

        private BarView GetOrCreateView()
        {
            if (availableViews.Count > 0)
            {
                BarView pooledView = availableViews.Pop();
                pooledView.Root.gameObject.SetActive(true);
                return pooledView;
            }

            GameObject rootObject = new GameObject("Enemy Status", typeof(RectTransform));
            rootObject.layer = gameObject.layer;
            RectTransform root = (RectTransform)rootObject.transform;
            root.SetParent(canvasRect, false);
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(BarWidth, BarHeight + StateLabelHeight);

            GameObject healthBarObject = new GameObject("Health Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            healthBarObject.layer = gameObject.layer;
            RectTransform healthBar = (RectTransform)healthBarObject.transform;
            healthBar.SetParent(root, false);
            healthBar.anchorMin = new Vector2(0f, StateLabelHeight / (BarHeight + StateLabelHeight));
            healthBar.anchorMax = Vector2.one;
            healthBar.offsetMin = Vector2.zero;
            healthBar.offsetMax = Vector2.zero;

            Image background = healthBarObject.GetComponent<Image>();
            background.color = new Color(0.04f, 0.04f, 0.04f, 0.85f);
            background.raycastTarget = false;

            GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillObject.layer = gameObject.layer;
            RectTransform fill = (RectTransform)fillObject.transform;
            fill.SetParent(healthBar, false);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(1.5f, 1.5f);
            fill.offsetMax = new Vector2(-1.5f, -1.5f);
            fill.pivot = new Vector2(0f, 0.5f);

            Image fillImage = fillObject.GetComponent<Image>();
            fillImage.color = new Color(0.9f, 0.2f, 0.16f, 0.95f);
            fillImage.raycastTarget = false;

            GameObject labelObject = new GameObject("State", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelObject.layer = gameObject.layer;
            RectTransform labelTransform = (RectTransform)labelObject.transform;
            labelTransform.SetParent(root, false);
            labelTransform.anchorMin = new Vector2(0f, 0f);
            labelTransform.anchorMax = new Vector2(1f, 0f);
            labelTransform.pivot = new Vector2(0.5f, 0f);
            labelTransform.sizeDelta = new Vector2(0f, StateLabelHeight);

            Text stateLabel = labelObject.GetComponent<Text>();
            stateLabel.alignment = TextAnchor.MiddleCenter;
            stateLabel.color = Color.white;
            stateLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            stateLabel.fontSize = 11;
            stateLabel.raycastTarget = false;

            return new BarView
            {
                Root = root,
                HealthBar = healthBarObject,
                Fill = fill,
                StateLabel = stateLabel,
                WasPublished = true
            };
        }
    }
}
