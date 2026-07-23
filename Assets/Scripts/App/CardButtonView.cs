using System;
using AccountDown.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// One card slot in the hand. Laid out in-scene (per the UI convention);
    /// the board binds/unbinds it as the hand changes rather than spawning it.
    /// </summary>
    public sealed class CardButtonView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;

        private Action<int> _onClick;
        private int _index;

        private void Awake()
        {
            if (button != null)
                button.onClick.AddListener(() => _onClick?.Invoke(_index));
        }

        /// <summary>Show this slot as the card at <paramref name="handIndex"/>.</summary>
        public void Bind(int handIndex, Card card, Action<int> onClick, bool interactable)
        {
            _index = handIndex;
            _onClick = onClick;
            if (label != null) label.text = card.ToString();
            if (button != null) button.interactable = interactable;
            gameObject.SetActive(true);
        }

        /// <summary>Hide this slot (no card in this position).</summary>
        public void SetEmpty()
        {
            _onClick = null;
            gameObject.SetActive(false);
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
