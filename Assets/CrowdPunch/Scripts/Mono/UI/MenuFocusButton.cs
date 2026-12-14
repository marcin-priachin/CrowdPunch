using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    internal sealed class MenuFocusButton : UnityEngine.UI.Button
    {
        private Text focusArrow;
        private bool focused;
        internal event Action BeforeSubmit;

        internal void AddFocusArrow(Transform parent, int size, float left, float right, Color color,
            bool alignRight = false)
        {
            focusArrow = RingsideUi.Label(parent, ">", size, 0, color, localized: false);
            focusArrow.name = "Focus arrow";
            focusArrow.alignment = TextAnchor.MiddleCenter;
            focusArrow.raycastTarget = false;
            var rect = focusArrow.rectTransform;
            rect.anchorMin = alignRight ? Vector2.right : Vector2.zero;
            rect.anchorMax = alignRight ? Vector2.one : Vector2.up;
            rect.offsetMin = new Vector2(left, 0);
            rect.offsetMax = new Vector2(right, 0);
            RefreshArrow();
        }

        internal void SetFocusArrowColor(Color color) => focusArrow.color = color;

        protected override void OnEnable()
        {
            focused = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            base.OnEnable();
        }

        public override void OnSelect(BaseEventData eventData)
        {
            focused = true;
            base.OnSelect(eventData);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            focused = false;
            base.OnDeselect(eventData);
        }

        public override void OnSubmit(BaseEventData eventData)
        {
            if (IsActive() && IsInteractable()) BeforeSubmit?.Invoke();
            base.OnSubmit(eventData);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            RefreshArrow();
        }

        protected override void InstantClearState()
        {
            focused = false;
            base.InstantClearState();
            RefreshArrow();
        }

        private void RefreshArrow()
        {
            if (focusArrow != null)
                focusArrow.enabled = focused && IsActive() && IsInteractable();
        }
    }
}
