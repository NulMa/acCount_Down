using UnityEngine;
using UnityEngine.EventSystems;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// Click to pop this prop up to a large, centred read view; click again to send
    /// it home. Built for the clipboard (the cores list) so a first-person player can
    /// actually read it. Raises to the top of the canvas while zoomed and restores its
    /// sibling order on return.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HudClickZoom : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private float zoomScale = 2.4f;
        [SerializeField] private float duration = 0.25f;
        [Tooltip("anchoredPosition to move to while zoomed (the read spot; canvas centre = 0,0 for a centre-anchored prop).")]
        [SerializeField] private Vector2 zoomedPos = Vector2.zero;

        private RectTransform _rt;
        private Vector2 _homePos;
        private Vector3 _homeScale;
        private int _homeSibling;
        private bool _zoomed;

        private void Awake()
        {
            _rt = (RectTransform)transform;
            _homePos = _rt.anchoredPosition;
            _homeScale = _rt.localScale;
            _homeSibling = _rt.GetSiblingIndex();
        }

        public void OnPointerClick(PointerEventData e) => Toggle();

        public void Toggle()
        {
            _zoomed = !_zoomed;
            _rt.DOKill();
            if (_zoomed)
            {
                _rt.SetAsLastSibling();
                _rt.DOScale(_homeScale * zoomScale, duration).SetEase(Ease.OutBack);
                _rt.DOAnchorPos(zoomedPos, duration).SetEase(Ease.OutBack);
            }
            else
            {
                _rt.DOScale(_homeScale, duration).SetEase(Ease.OutCubic);
                _rt.DOAnchorPos(_homePos, duration).SetEase(Ease.OutCubic)
                   .OnComplete(() => _rt.SetSiblingIndex(_homeSibling));
            }
        }
    }
}
