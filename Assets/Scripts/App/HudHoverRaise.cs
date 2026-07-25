using UnityEngine;
using UnityEngine.EventSystems;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// Slides this RectTransform up on hover and back to its rest spot on exit.
    /// Built for the hand envelopes that sit tucked below the desk edge and peek up
    /// when pointed at. The rest position is captured on Awake; a layout that moves
    /// the envelope (e.g. re-centring the hand) should call <see cref="SetRestY"/> so
    /// the raise stays relative to the new spot.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HudHoverRaise : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("How far up the prop slides while hovered (canvas units).")]
        [SerializeField] private float raiseBy = 160f;
        [SerializeField] private float duration = 0.18f;
        [SerializeField] private Ease ease = Ease.OutCubic;

        private RectTransform _rt;
        private float _restY;
        private bool _hovered;

        private void Awake()
        {
            _rt = (RectTransform)transform;
            _restY = _rt.anchoredPosition.y;
        }

        /// <summary>Update the resting height (call from the hand layout). Snaps there if not hovered.</summary>
        public void SetRestY(float y)
        {
            _restY = y;
            if (!_hovered) _rt.anchoredPosition = new Vector2(_rt.anchoredPosition.x, y);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            _hovered = true;
            Slide(_restY + raiseBy);
        }

        public void OnPointerExit(PointerEventData e)
        {
            _hovered = false;
            Slide(_restY);
        }

        private void Slide(float y)
        {
            _rt.DOKill();
            _rt.DOAnchorPosY(y, duration).SetEase(ease);
        }
    }
}
