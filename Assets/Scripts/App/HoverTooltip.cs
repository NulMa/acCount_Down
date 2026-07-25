using UnityEngine;
using UnityEngine.EventSystems;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// Shows a target object (a tooltip — e.g. the DEF/AGG document tray) while the
    /// pointer is over this element, and hides it on exit. The target sits inactive
    /// until hovered. Optional DOTween fade via a CanvasGroup.
    /// </summary>
    public sealed class HoverTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private GameObject target;
        [SerializeField] private bool fade = true;
        [SerializeField] private float duration = 0.12f;

        private CanvasGroup _cg;

        private void Awake()
        {
            if (target != null && fade)
            {
                _cg = target.GetComponent<CanvasGroup>();
                if (_cg == null) _cg = target.AddComponent<CanvasGroup>();
            }
            if (target != null) target.SetActive(false);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (target == null) return;
            target.SetActive(true);
            if (_cg != null) { _cg.DOKill(); _cg.alpha = 0f; _cg.DOFade(1f, duration); }
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (target == null) return;
            if (_cg != null) { _cg.DOKill(); _cg.DOFade(0f, duration).OnComplete(() => target.SetActive(false)); }
            else target.SetActive(false);
        }
    }
}
