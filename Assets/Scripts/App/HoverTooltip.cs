using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// Shows a target object (a tooltip — e.g. the DEF/AGG document tray) while the
    /// pointer is over this element. The target sits inactive until asked for. Optional
    /// DOTween fade via a CanvasGroup.
    ///
    /// Mouse hovers; touch taps. A finger fires enter, click and exit inside a single
    /// tap, so a purely hover-driven tooltip flashes and is gone before it can be read —
    /// the same trap that broke card previews (M-04). Touch therefore gets a toggle:
    /// tap to open, tap again or tap anywhere outside to close.
    /// </summary>
    public sealed class HoverTooltip : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private GameObject target;
        [SerializeField] private bool fade = true;
        [SerializeField] private float duration = 0.12f;

        /// <summary>
        /// The one tooltip a finger is currently holding open. Two open tooltips would
        /// overlap on a phone, where they are sized to be readable rather than small.
        /// </summary>
        private static HoverTooltip _openByTouch;

        private CanvasGroup _cg;
        private Camera _uiCamera;
        private bool _heldByTouch;
        private int _openedFrame = -1;

        private void Awake()
        {
            if (target != null && fade)
            {
                _cg = target.GetComponent<CanvasGroup>();
                if (_cg == null) _cg = target.AddComponent<CanvasGroup>();
            }
            if (target != null) target.SetActive(false);

            // Overlay canvases take a null camera; anything else needs the real one, or
            // the outside-tap hit test below silently reports every point as outside.
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                canvas = canvas.rootCanvas;
                _uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                    ? null : canvas.worldCamera;
            }
        }

        private void OnDisable()
        {
            if (_openByTouch == this) _openByTouch = null;
            _heldByTouch = false;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (PointerKind.IsTouch(e)) return;   // the tap is handled on click
            Show();
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (PointerKind.IsTouch(e)) return;
            if (_heldByTouch) return;             // a finger opened this; only a tap closes it
            Hide();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!PointerKind.IsTouch(e)) return;
            if (e.button != PointerEventData.InputButton.Left) return;

            if (_heldByTouch) { Hide(); return; }

            if (_openByTouch != null && _openByTouch != this) _openByTouch.Hide();
            Show();
            _heldByTouch = true;
            _openedFrame = Time.frameCount;
            _openByTouch = this;
        }

        /// <summary>
        /// Close a touch-held tooltip when the next tap lands somewhere else.
        ///
        /// Without this the only way out is finding the small element again, which on a
        /// phone means a tooltip parked over the board. The frame guard is because a fast
        /// tap can deliver the press and the click in the same frame — the tooltip would
        /// dismiss itself on the tap that opened it.
        /// </summary>
        private void Update()
        {
            if (!_heldByTouch) return;
            if (Time.frameCount == _openedFrame) return;

            Touchscreen touch = Touchscreen.current;
            if (touch == null || !touch.primaryTouch.press.wasPressedThisFrame) return;

            Vector2 point = touch.primaryTouch.position.ReadValue();
            if (Inside(transform as RectTransform, point)) return;
            if (target != null && Inside(target.transform as RectTransform, point)) return;

            Hide();
        }

        private bool Inside(RectTransform rt, Vector2 screenPoint)
            => rt != null && rt.gameObject.activeInHierarchy
               && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPoint, _uiCamera);

        private void Show()
        {
            if (target == null) return;
            target.SetActive(true);
            if (_cg == null) return;
            _cg.DOKill();
            _cg.alpha = 0f;
            _cg.DOFade(1f, duration);
        }

        private void Hide()
        {
            _heldByTouch = false;
            if (_openByTouch == this) _openByTouch = null;
            if (target == null) return;

            if (_cg == null) { target.SetActive(false); return; }
            _cg.DOKill();
            _cg.DOFade(0f, duration).OnComplete(() => target.SetActive(false));
        }
    }
}
