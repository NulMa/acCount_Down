using System;
using AccountDown.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// One card slot in the hand. Laid out in-scene (per the UI convention);
    /// the board binds/unbinds it as the hand changes rather than spawning it.
    /// Hovering asks the board what this card would do and shows it in place.
    /// </summary>
    public sealed class CardButtonView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;
        [Tooltip("Resulting balance shown while the pointer is over this card.")]
        [SerializeField] private TMP_Text previewLabel;

        [Tooltip("Colour the value takes when this card is the tutorial's spotlighted answer.")]
        [SerializeField] private Color highlightColor = new Color(1f, 0.86f, 0.36f);

        private Action<int> _onClick;
        private Action<int, bool> _onHover;
        private int _index;
        private CanvasGroup _group;
        private Color _labelBase;
        private bool _highlighted;
        private Tween _scaleTween;

        private void Awake()
        {
            if (button != null)
                button.onClick.AddListener(() => _onClick?.Invoke(_index));
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            if (label != null) _labelBase = label.color;
            HidePreview();
        }

        /// <summary>Show this slot as the card at <paramref name="handIndex"/>.</summary>
        public void Bind(int handIndex, Card card, Action<int> onClick, Action<int, bool> onHover, bool interactable)
        {
            _index = handIndex;
            _onClick = onClick;
            _onHover = onHover;
            if (label != null) label.text = MoneyFormat.Short(card.Value);
            if (button != null) button.interactable = interactable;
            // A blocked card dims but still reports hovers, so its BUST preview can teach.
            if (_group != null) _group.alpha = interactable ? 1f : 0.4f;
            // Hard-reset the spotlight (guarded SetHighlight would no-op from a stale pop).
            _highlighted = false;
            _scaleTween?.Kill();
            transform.localScale = Vector3.one;
            if (label != null) label.color = _labelBase;
            HidePreview();
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Spotlight this slot as the tutorial's suggested answer: a gentle scale-up and a
        /// warm value colour. No-op visual outside the tutorial (the board never sets it).
        /// Kills only its own scale tween so hover-raise position tweens are untouched.
        /// </summary>
        public void SetHighlight(bool on)
        {
            if (_highlighted == on) return;
            _highlighted = on;
            _scaleTween?.Kill();
            _scaleTween = transform.DOScale(on ? Vector3.one * 1.14f : Vector3.one, 0.18f);
            if (label != null) label.color = on ? highlightColor : _labelBase;
        }

        /// <summary>Hide this slot (no card in this position).</summary>
        public void SetEmpty()
        {
            _onClick = null;
            _onHover = null;
            SetHighlight(false);
            if (_group != null) _group.alpha = 1f;
            HidePreview();
            gameObject.SetActive(false);
        }

        public void OnPointerEnter(PointerEventData eventData) => _onHover?.Invoke(_index, true);

        public void OnPointerExit(PointerEventData eventData) => _onHover?.Invoke(_index, false);

        /// <summary>Show the consequence of playing this card.</summary>
        public void ShowPreview(string text, Color color)
        {
            if (previewLabel == null) return;
            previewLabel.text = text;
            previewLabel.color = color;
            previewLabel.gameObject.SetActive(true);
        }

        public void HidePreview()
        {
            if (previewLabel != null) previewLabel.gameObject.SetActive(false);
        }

        /// <summary>Small feedback pop when this card is played.</summary>
        public void PlayPop()
        {
            transform.DOKill();
            transform.localScale = Vector3.one;
            transform.DOPunchScale(Vector3.one * 0.25f, 0.25f, 8, 0.8f);
        }
    }
}
