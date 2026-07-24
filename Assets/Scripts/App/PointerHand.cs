using UnityEngine;
using UnityEngine.InputSystem;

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

        private void Awake()
        {
            _rt = (RectTransform)transform;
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
            if (mouse == null) { Cursor.visible = true; return; }
            // Overlay canvas: screen position maps straight to RectTransform.position.
            _rt.position = mouse.position.ReadValue();
        }
    }
}
