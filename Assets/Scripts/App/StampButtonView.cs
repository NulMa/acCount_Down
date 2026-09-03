using System;
using AccountDown.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// One stamp sitting on the desk. Laid out in-scene like the card slots, and bound
    /// by the board rather than spawned.
    ///
    /// There is deliberately no stamp deck screen: the run holds at most
    /// <see cref="RunManager.MaxStamps"/>, so they fit on the desk as physical props.
    /// A browse-and-select panel would be a whole extra UI layer for three objects, and
    /// the desk metaphor already has somewhere to put them.
    /// </summary>
    public sealed class StampButtonView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [Tooltip("The operator glyph — the part that needs no translating.")]
        [SerializeField] private TMP_Text symbolLabel;
        [Tooltip("Optional in-world name under the glyph.")]
        [SerializeField] private TMP_Text nameLabel;
        [Tooltip("Shown while this stamp is the one about to be pressed.")]
        [SerializeField] private GameObject selectedMarker;

        [Tooltip("Label inside this slot's tooltip tray. Filled with the bound stamp's rule.")]
        [SerializeField] private TMP_Text descriptionLabel;

        [SerializeField] private Color readyColor = new Color(0.91f, 0.86f, 0.78f);
        [SerializeField] private Color spentColor = new Color(0.45f, 0.42f, 0.38f);

        private Action<int> _onClick;
        private int _slot;
        private CanvasGroup _group;
        private Tween _scaleTween;

        private void Awake()
        {
            if (button != null)
                button.onClick.AddListener(() => _onClick?.Invoke(_slot));
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>
        /// Show this prop as <paramref name="stamp"/>.
        /// <paramref name="usable"/> is false once it has been pressed this account, or
        /// when nothing in hand is a legal target — a root with no square on the table
        /// reads as spent rather than broken.
        /// </summary>
        public void Bind(int slot, StampDefinition stamp, bool usable, bool selected, Action<int> onClick)
        {
            _slot = slot;
            _onClick = onClick;

            if (symbolLabel != null)
            {
                symbolLabel.text = stamp.Symbol;
                symbolLabel.color = usable ? readyColor : spentColor;
            }
            if (nameLabel != null)
            {
                nameLabel.text = stamp.Name;
                nameLabel.color = usable ? readyColor : spentColor;
            }

            // The tray is per-slot rather than shared, because which stamp sits in which
            // slot is a run-time fact — one tray between three slots could only ever show
            // whichever bound last. Written here, not on hover, so it is already correct
            // whenever HoverTooltip decides to reveal it.
            if (descriptionLabel != null)
                descriptionLabel.text = stamp.Name + "\n<size=65%>" + stamp.Desc + "</size>";

            if (button != null) button.interactable = usable;
            if (_group != null) _group.alpha = usable ? 1f : 0.45f;
            if (selectedMarker != null) selectedMarker.SetActive(selected);

            _scaleTween?.Kill();
            transform.localScale = Vector3.one;
            _scaleTween = transform.DOScale(selected ? Vector3.one * 1.12f : Vector3.one, 0.14f);

            gameObject.SetActive(true);
        }

        /// <summary>Hide this prop (the run is not carrying a stamp for this slot).</summary>
        public void SetEmpty()
        {
            _onClick = null;
            _scaleTween?.Kill();
            transform.localScale = Vector3.one;
            if (selectedMarker != null) selectedMarker.SetActive(false);
            gameObject.SetActive(false);
        }
    }
}
