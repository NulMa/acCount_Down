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
        [Tooltip("Authoring switch: let this hand stand in for the OS cursor at all. " +
                 "The player's own choice lives in CursorSettings and can override it off.")]
        [SerializeField] private bool hideSystemCursor = true;

        private RectTransform _rt;
        private Graphic[] _graphics;

        /// <summary>
        /// Whether the hand is standing in for the cursor right now. Both the scene's
        /// intent and the player's setting have to agree — the setting can only turn the
        /// costume off, never force it onto a scene that did not ask for it.
        /// </summary>
        private bool HandActive => hideSystemCursor && CursorSettings.UseHandCursor;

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
            CursorSettings.Changed += OnCursorSettingChanged;
            if (HandActive && Mouse.current != null) Cursor.visible = false;
        }

        private void OnDisable()
        {
            CursorSettings.Changed -= OnCursorSettingChanged;
            Cursor.visible = true;
        }

        /// <summary>Turning the hand off mid-session must give the real cursor back at once.</summary>
        private void OnCursorSettingChanged()
        {
            if (HandActive) return;
            RestoreCursor();
            SetHandVisible(false);
        }

        private void Update()
        {
            if (!HandActive) { RestoreCursor(); SetHandVisible(false); return; }

            Mouse mouse = Mouse.current;
            if (mouse == null) { RestoreCursor(); return; }

            // When the pointer leaves the game window (or the app loses focus), give the
            // OS cursor back and hide the hand — otherwise the hand freezes at the edge
            // and the real cursor stays hidden until you click back in.
            Vector2 p = mouse.position.ReadValue();
            bool inside = Application.isFocused
                          && p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height;
            if (!inside) { RestoreCursor(); SetHandVisible(false); return; }

            Cursor.visible = false;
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
