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

        private Action<int> _onClick;
        private Action<int, bool> _onHover;
        private int _index;

        private void Awake()
        {
            if (button != null)
                button.onClick.AddListener(() => _onClick?.Invoke(_index));
            HidePreview();
        }

        /// <summary>Show this slot as the card at <paramref name="handIndex"/>.</summary>
        public void Bind(int handIndex, Card card, Action<int> onClick, Action<int, bool> onHover, bool interactable)
        {
            _index = handIndex;
            _onClick = onClick;
            _onHover = onHover;
            if (label != null) label.text = card.ToString();
            if (button != null) button.interactable = interactable;
            HidePreview();
            gameObject.SetActive(true);
        }

        /// <summary>Hide this slot (no card in this position).</summary>
        public void SetEmpty()
        {
            _onClick = null;
            _onHover = null;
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
