using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    internal sealed class MenuFocusButton : UnityEngine.UI.Button
    {
        private Text focusArrow;
        private Image focusEdge;
        private bool focused;
        internal event Action BeforeSubmit;
        internal event Action<bool> FocusChanged;
        internal bool HasFocus => focused && IsActive() && IsInteractable();

        internal void AddFocusArrow(Transform parent, int size, float left, float right, Color color)
        {
            focusArrow = RingsideUi.Label(parent, ">", size, 0, color, localized: false);
            focusArrow.name = "Focus arrow";
            focusArrow.alignment = TextAnchor.MiddleCenter;
            focusArrow.raycastTarget = false;
            var rect = focusArrow.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.up;
            rect.offsetMin = new Vector2(left, 0);
            rect.offsetMax = new Vector2(right, 0);
            focusEdge = RingsideUi.Image(transform, "Focus edge", RingsideUi.Paper);
            var edge = focusEdge.rectTransform;
            edge.anchorMin = Vector2.zero;
            edge.anchorMax = Vector2.up;
            edge.offsetMin = Vector2.zero;
            edge.offsetMax = new Vector2(Mathf.Clamp(left, 4, 8), 0);
            RefreshFocus();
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
            RefreshFocus();
        }

        protected override void InstantClearState()
        {
            focused = false;
            base.InstantClearState();
            RefreshFocus();
        }

        private void RefreshFocus()
        {
            if (focusArrow == null || focusEdge == null) return;
            focusArrow.enabled = focusEdge.enabled = HasFocus;
            FocusChanged?.Invoke(HasFocus);
        }
    }
}
