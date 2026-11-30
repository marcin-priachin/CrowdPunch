using CrowdPunch.Mono.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    /// <summary>
    /// Scene UI health bar for the GameObject-owned player.
    /// </summary>
    public sealed class PlayerHealthBar : MonoBehaviour
    {
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private Image fillImage;

        private bool isSubscribed;
        private RectTransform lostHealth;
        private float previousFill = -1f, chipStart, chipAge;

        public void Bind(PlayerHealth health)
        {
            Bind(health, fillImage);
        }

        public void Bind(PlayerHealth health, Image fill)
        {
            Unsubscribe();
            if (fillImage != fill && lostHealth != null)
            {
                Destroy(lostHealth.gameObject);
                lostHealth = null;
            }
            ResetChip();
            playerHealth = health;
            fillImage = fill;

            Subscribe();
            Refresh();
        }

        internal void StyleRingside()
        {
            if (fillImage == null || transform is not RectTransform track) return;
            track.sizeDelta = new Vector2(360, 14);
            track.anchoredPosition = new Vector2(80, -53);
            if (TryGetComponent<Image>(out var background))
                background.color = CelComicUi.HealthBarTrack;
            CelComicUi.Stretch(fillImage.rectTransform);
            fillImage.color = new Color32(120, 220, 96, 255);
        }

        private void Awake()
        {
            if (playerHealth == null)
            {
                playerHealth = FindFirstObjectByType<PlayerHealth>();
            }
        }

        private void OnEnable()
        {
            Subscribe();
            Refresh();
        }

        private void LateUpdate()
        {
            Refresh();
            if (lostHealth == null || !lostHealth.gameObject.activeSelf) return;
            chipAge += Time.unscaledDeltaTime;
            float t = Mathf.InverseLerp(.09f, .34f, chipAge);
            lostHealth.anchorMin = new Vector2(previousFill, 0f);
            lostHealth.anchorMax = new Vector2(Mathf.Lerp(chipStart, previousFill, Mathf.SmoothStep(0f, 1f, t)), 1f);
            if (t >= 1f) lostHealth.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            Unsubscribe();
            ResetChip();
        }

        private void Subscribe()
        {
            if (isSubscribed)
            {
                return;
            }

            if (playerHealth != null)
            {
                playerHealth.Changed += UpdateFill;
                isSubscribed = true;
            }
        }

        private void Unsubscribe()
        {
            if (!isSubscribed)
            {
                return;
            }

            if (playerHealth != null)
            {
                playerHealth.Changed -= UpdateFill;
            }

            isSubscribed = false;
        }

        private void Refresh()
        {
            if (playerHealth == null)
            {
                return;
            }

            UpdateFill(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }

        private void UpdateFill(float current, float max)
        {
            if (fillImage == null)
            {
                return;
            }

            float fraction = max <= 0f ? 0f : Mathf.Clamp01(current / max);
            if (fraction < previousFill)
            {
                // The green edge moves immediately. Only the strip that was just lost lingers.
                chipStart = previousFill;
                if (lostHealth == null)
                    lostHealth = RingsideUi.Image(fillImage.transform, "Recent damage", RingsideUi.Red).rectTransform;
                else if (lostHealth.gameObject.activeSelf)
                    chipStart = Mathf.Max(chipStart, lostHealth.anchorMax.x);
                lostHealth.anchorMin = new Vector2(fraction, 0f);
                lostHealth.anchorMax = new Vector2(chipStart, 1f);
                lostHealth.offsetMin = lostHealth.offsetMax = Vector2.zero;
                lostHealth.gameObject.SetActive(true);
                chipAge = 0f;
            }
            else if (fraction > previousFill) ResetChip();
            previousFill = fillImage.fillAmount = fraction;
        }

        private void ResetChip()
        {
            if (lostHealth != null) lostHealth.gameObject.SetActive(false);
            previousFill = -1f;
            chipAge = 0f;
        }
    }
}
