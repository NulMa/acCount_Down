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
    public sealed class CardButtonView : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;
        [Tooltip("Resulting balance shown while the pointer is over this card.")]
        [SerializeField] private TMP_Text previewLabel;

        [Tooltip("Colour the value takes when this card is the tutorial's spotlighted answer.")]
        [SerializeField] private Color highlightColor = new Color(1f, 0.86f, 0.36f);

        [Tooltip("Colour the value takes while a stamp is rewriting it.")]
        [SerializeField] private Color stampedColor = new Color(0.62f, 0.83f, 1f);

        private Action<int> _onClick;
        private Action<int> _onArm;
        private Action<int, bool> _onHover;
        private int _index;
        private CanvasGroup _group;
        private Color _labelBase;
        private bool _highlighted;
        private bool _armed;
        private Tween _scaleTween;

        private void Awake()
        {
            // The click is handled through IPointerClickHandler rather than Button.onClick
            // because the decision needs the event: a mouse click commits immediately, a
            // touch has to preview first (see OnPointerClick).
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            if (label != null) _labelBase = label.color;
            HidePreview();
        }

        /// <summary>
        /// Show this slot as the card at <paramref name="handIndex"/>.
        ///
        /// <paramref name="effectiveValue"/> is what the play would actually spend. It
        /// differs from the face only while a stamp is selected, and then the slot prints
        /// the rewritten number instead of the original — the player reads the board they
        /// are about to commit to, not the one before the stamp. Doing the arithmetic in
        /// their head is exactly the work the stamp layer would otherwise add.
        /// </summary>
        public void Bind(int handIndex, Card card, int effectiveValue,
                         Action<int> onClick, Action<int> onArm, Action<int, bool> onHover, bool interactable)
        {
            _index = handIndex;
            _onClick = onClick;
            _onArm = onArm;
            _onHover = onHover;

            bool stamped = effectiveValue != card.Value;
            if (label != null) label.text = MoneyFormat.Short(effectiveValue);
            if (button != null) button.interactable = interactable;
            // A blocked card dims but still reports hovers, so its BUST preview can teach.
            if (_group != null) _group.alpha = interactable ? 1f : 0.4f;
            // Hard-reset the spotlight (guarded SetHighlight would no-op from a stale pop).
            _highlighted = false;
            _armed = false;
            _scaleTween?.Kill();
            transform.localScale = Vector3.one;
            if (label != null) label.color = stamped ? stampedColor : _labelBase;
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
            _onArm = null;
            _onHover = null;
            _armed = false;
            SetHighlight(false);
            if (_group != null) _group.alpha = 1f;
            HidePreview();
            gameObject.SetActive(false);
        }

        public void OnPointerEnter(PointerEventData eventData) => _onHover?.Invoke(_index, true);

        public void OnPointerExit(PointerEventData eventData) => _onHover?.Invoke(_index, false);

        /// <summary>
        /// Mouse commits on the click; touch needs one tap in between.
        ///
        /// A touch fires enter, down, up, click and exit inside a single tap, so a
        /// hover-driven preview appears and is committed in the same instant — the player
        /// never gets to read the number they are deciding on. Tapping once arms the card
        /// and leaves the preview up; tapping the armed card plays it.
        ///
        /// The distinction is per event, not per platform, so a machine with both a mouse
        /// and a touchscreen behaves correctly for whichever the player just used.
        /// </summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            // Button.OnPointerClick opens with this same test, and dropping its listener
            // dropped the filter with it — leaving a right-click to play the card outright.
            // ExecuteEvents delivers the click to every handler on the object, and the
            // input module raises it for the right and middle buttons too.
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (button != null && !button.interactable) return;

            if (!IsTouch(eventData) || _armed) { _onClick?.Invoke(_index); return; }

            _onArm?.Invoke(_index);
        }

        /// <summary>
        /// Whether this click came from a finger.
        ///
        /// Not <c>pointerId >= 0</c>. That is the legacy StandaloneInputModule convention,
        /// where the mouse owns ids -1..-3; this project drives uGUI through
        /// InputSystemUIInputModule, which hands the mouse a non-negative id like anything
        /// else. Reading the id there classifies every mouse click as a tap, which is what
        /// made the board demand two clicks to play a card.
        ///
        /// The Input System reports the real device on its own event type; the id check
        /// stays only as a fallback for a scene wired to the legacy module.
        /// </summary>
        private static bool IsTouch(PointerEventData eventData)
        {
            if (eventData is UnityEngine.InputSystem.UI.ExtendedPointerEventData ext)
                return ext.pointerType == UnityEngine.InputSystem.UI.UIPointerType.Touch;
            return eventData.pointerId >= 0;
        }

        /// <summary>
        /// Mark this card as the one a second tap would play. Deliberately has no visual
        /// of its own: the board leaves this card's preview label up while it is armed,
        /// and that label — the number the player is deciding on — is the clearer signal
        /// than any extra glow would be.
        /// </summary>
        public void SetArmed(bool on) => _armed = on;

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
