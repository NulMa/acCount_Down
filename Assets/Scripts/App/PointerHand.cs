using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AccountDown.App
{
    /// <summary>
    /// The frog's right hand IS the cursor. This RectTransform (top-most in the
    /// canvas) tracks the mouse each frame and the hardware cursor is hidden, so
    /// the first-person fiction extends to the pointer itself.
    ///
    /// Art goes on this object's Image with its pivot at the fingertip, so the
    /// click point lands where the finger points. No-ops safely if there is no
    /// mouse (e.g. touch-only), leaving the hardware cursor visible.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class PointerHand : MonoBehaviour
    {
        [Tooltip("Hide the OS cursor while this hand stands in for it.")]
        [SerializeField] private bool hideSystemCursor = true;

        private RectTransform _rt;
        private Graphic[] _graphics;

        private void Awake()
        {
            _rt = (RectTransform)transform;

            // The hand sits top-most in the canvas and follows the mouse, so any
            // raycast-able graphic on it (the hand art, or a placeholder label) would
            // swallow every click. It stands in for the cursor — it must never catch
            // pointer events itself. Kill raycasting on the whole subtree so dropping
            // in art later can't silently reintroduce the block.
            _graphics = GetComponentsInChildren<Graphic>(true);
            foreach (Graphic g in _graphics)
                g.raycastTarget = false;
        }

        private void OnEnable()
        {
            if (hideSystemCursor && Mouse.current != null) Cursor.visible = false;
        }

        private void OnDisable()
        {
            Cursor.visible = true;
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) { RestoreCursor(); return; }

            // When the pointer leaves the game window (or the app loses focus), give the
            // OS cursor back and hide the hand — otherwise the hand freezes at the edge
            // and the real cursor stays hidden until you click back in.
            Vector2 p = mouse.position.ReadValue();
            bool inside = Application.isFocused
                          && p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height;
            if (!inside) { RestoreCursor(); SetHandVisible(false); return; }

            if (hideSystemCursor) Cursor.visible = false;
            SetHandVisible(true);
            // Overlay canvas: screen position maps straight to RectTransform.position.
            _rt.position = p;
        }

        private void RestoreCursor() => Cursor.visible = true;

        private void SetHandVisible(bool visible)
        {
            if (_graphics == null) return;
            foreach (Graphic g in _graphics)
                if (g != null) g.enabled = visible;
        }

        // Losing focus (alt-tab, clicking another window) must free the OS cursor.
        private void OnApplicationFocus(bool focus)
        {
            if (!focus) { Cursor.visible = true; SetHandVisible(false); }
        }

        // The hand stands in for the cursor, so it must draw above everything —
        // including modals (item offer, event, pause) that raise themselves to the
        // top when shown. Re-assert last-sibling after those reorders, but only when
        // displaced, so we don't dirty the canvas every frame for nothing.
        private void LateUpdate()
        {
            Transform parent = _rt.parent;
            if (parent == null) return;
            int last = parent.childCount - 1;
            if (_rt.GetSiblingIndex() != last) _rt.SetAsLastSibling();
        }
    }
}
