using System.Collections;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    /// <summary>Covers the persistent camera and HUD while the next encounter is prepared.</summary>
    internal sealed class LevelTransitionOverlay
    {
        private readonly GameObject root;
        private readonly Image shade;
        private readonly Text loading;
        private GameObject recovery;
        private Text recoveryMessage;
        private Button exitGame;
        private int recoveryOpenedFrame;

        public LevelTransitionOverlay(Scene scene)
        {
            root = new GameObject("Level Transition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(root, scene);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            shade = PauseMenu.CreateUiObject("Blackout", root.transform).AddComponent<Image>();
            CelComicUi.Stretch(shade.rectTransform);
            shade.color = Color.black;

            loading = PauseMenu.CreateLabel(root.transform, "Loading\u2026", 24, 48f);
            loading.rectTransform.anchorMin = new Vector2(.1f, .5f);
            loading.rectTransform.anchorMax = new Vector2(.9f, .5f);
            loading.rectTransform.sizeDelta = new Vector2(0, 64f);
            loading.raycastTarget = false;
            Hide();
        }

        public void Show(bool alreadyBlack)
        {
            SetAlpha(alreadyBlack ? 1f : 0f);
            root.SetActive(true);
        }

        public IEnumerator Fade(float from, float to, float seconds)
        {
            double start = Time.unscaledTimeAsDouble;
            float progress;
            do
            {
                progress = (float)((Time.unscaledTimeAsDouble - start) / seconds);
                SetAlpha(Mathf.Lerp(from, to, progress));
                if (progress < 1f) yield return null;
            } while (progress < 1f);
        }

        public void ShowLoading(bool visible) => loading.gameObject.SetActive(visible && !ShowingRecovery);

        private bool ShowingRecovery => recovery != null && recovery.activeInHierarchy;

        public void ShowRecovery(string reason)
        {
            if (recovery == null)
            {
                recovery = PauseMenu.CreateUiObject("Level Load Recovery", root.transform);
                CelComicUi.Stretch((RectTransform)recovery.transform);
                recoveryMessage = PauseMenu.CreateLabel(recovery.transform, "", 32, 132f);
                recoveryMessage.rectTransform.anchorMin = new Vector2(.12f, .5f);
                recoveryMessage.rectTransform.anchorMax = new Vector2(.88f, .5f);
                recoveryMessage.rectTransform.sizeDelta = new Vector2(0f, 132f);
                recoveryMessage.rectTransform.anchoredPosition = new Vector2(0f, 18f);
                recoveryMessage.raycastTarget = false;
                exitGame = PauseMenu.CreateButton(recovery.transform, "Exit Game", () =>
                {
                    if (Time.frameCount != recoveryOpenedFrame && !PlatformSession.BlocksInput) PauseMenu.ExitGame();
                }, primary: true);
                var buttonRect = (RectTransform)exitGame.transform;
                buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(.5f, .5f);
                buttonRect.sizeDelta = new Vector2(320f, 64f);
                buttonRect.anchoredPosition = new Vector2(0f, -92f);
            }
            recoveryMessage.text = reason + "\n" + GameText.Get("You can exit now or wait for Unity to finish.");
            recoveryOpenedFrame = Time.frameCount;
            recovery.SetActive(true);
            ShowLoading(false);
            RefreshRecoveryInput();
        }

        public void RefreshRecoveryInput()
        {
            if (!ShowingRecovery || PlatformSession.BlocksInput) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != exitGame.gameObject)
                events.SetSelectedGameObject(exitGame.gameObject);
        }

        public void Dispose()
        {
            // The overlay root can already be gone during scene teardown.
            if (root == null) return;
            Hide();
            Object.Destroy(root);
        }

        public void Hide()
        {
            ShowLoading(false);
            if (recovery != null)
            {
                var events = EventSystem.current;
                if (events != null && events.currentSelectedGameObject == exitGame.gameObject)
                    events.SetSelectedGameObject(null);
                recovery.SetActive(false);
            }
            root.SetActive(false);
        }

        private void SetAlpha(float alpha) => shade.color = new Color(0f, 0f, 0f, alpha);
    }
}
