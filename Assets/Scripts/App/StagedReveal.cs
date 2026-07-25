using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// Plays a hand-authored cutscene as an ordered list of steps, each with its own
    /// wait time and an optional fade — built for the finale reveal (fade the HUD out,
    /// siren, door sound, open-door swap, detective fades in). Everything is set per
    /// step in the Inspector: the delay (seconds) before it runs, a CanvasGroup to fade
    /// in or out, objects to toggle, and a UnityEvent for anything else (SFX, sprite
    /// swap). No art needed to wire the timing — drop the open-door art into a step's
    /// toggle/fade slot when it exists.
    /// </summary>
    public sealed class StagedReveal : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Step
        {
            [Tooltip("For your own reference in the Inspector.")]
            public string label;
            [Tooltip("Seconds to wait BEFORE this step runs (after the previous one).")]
            public float delay = 1f;

            [Header("Fade (optional)")]
            [Tooltip("CanvasGroup to fade. Left empty = no fade.")]
            public CanvasGroup fadeTarget;
            [Tooltip("On = fade in (→1), Off = fade out (→0).")]
            public bool fadeIn;
            public float fadeDuration = 0.5f;

            [Header("Toggle (optional)")]
            public GameObject activate;
            public GameObject deactivate;

            [Header("Sound (optional)")]
            [Tooltip("Played when this step runs. One-shot on the shared source, unless a Source Override is set (then it plays there so it can be faded).")]
            public AudioClip sound;
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("Play the sound on this source (clip + Play) instead of a one-shot — use for a long sound you'll fade out later.")]
            public AudioSource sourceOverride;

            [Tooltip("Fade the override source UP from 0 (e.g. siren swelling in) over Audio Fade In Duration.")]
            public bool audioFadeIn;
            public float audioFadeInDuration = 2f;

            [Header("Fade out a sound (optional — e.g. cut a long siren)")]
            public AudioSource fadeOutSource;
            public float fadeOutDuration = 1f;

            [Header("Scale (optional — e.g. a silhouette thrown forward, shrinking)")]
            public RectTransform scaleTarget;
            public Vector3 scaleTo = Vector3.one;
            public float scaleDuration = 0.4f;
            public Ease scaleEase = Ease.OutBack;

            [Header("Tint (optional — e.g. black silhouette → full colour)")]
            public UnityEngine.UI.Graphic tintTarget;
            public Color tintTo = Color.white;
            public float tintDuration = 0.5f;

            [Header("Bounce (optional — punch on arrival)")]
            public RectTransform punch;
            public float punchStrength = 0.2f;
            public float punchDuration = 0.3f;

            [Header("Move (optional — slide to a spot, e.g. down onto the desk)")]
            public RectTransform moveTarget;
            public Vector2 moveTo;
            public float moveDuration = 0.5f;

            [Header("Layer (optional — drop behind another element, e.g. below the desk)")]
            public RectTransform siblingTarget;
            public RectTransform putBehind;

            [Header("Swap a sprite (optional — e.g. door → open door)")]
            public UnityEngine.UI.Image swapImage;
            public Sprite swapSprite;

            [Header("Anything else")]
            public UnityEvent onStep;
        }

        [Tooltip("Source the step sounds play through (e.g. the BoardSfx AudioSource).")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private Step[] steps;
        [Tooltip("Play automatically when this object is enabled.")]
        [SerializeField] private bool playOnEnable;

        private Coroutine _running;

        private void OnEnable()
        {
            if (playOnEnable) Play();
        }

        /// <summary>Start the sequence from the top. Safe to call again — it restarts.</summary>
        public void Play()
        {
            if (_running != null) StopCoroutine(_running);
            _running = StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            if (steps == null) yield break;
            foreach (Step s in steps)
            {
                if (s.delay > 0f) yield return new WaitForSeconds(s.delay);

                if (s.activate != null) s.activate.SetActive(true);

                if (s.fadeTarget != null)
                {
                    if (s.fadeIn) s.fadeTarget.gameObject.SetActive(true);
                    s.fadeTarget.DOKill();
                    s.fadeTarget.DOFade(s.fadeIn ? 1f : 0f, s.fadeDuration)
                                .OnComplete(() => { if (!s.fadeIn) s.fadeTarget.gameObject.SetActive(false); });
                }

                if (s.deactivate != null) s.deactivate.SetActive(false);

                if (s.swapImage != null && s.swapSprite != null) s.swapImage.sprite = s.swapSprite;

                if (s.sound != null)
                {
                    float vol = s.volume * SoundSettings.Sfx;
                    if (s.sourceOverride != null)
                    {
                        s.sourceOverride.clip = s.sound;
                        s.sourceOverride.Play();
                        if (s.audioFadeIn)
                        {
                            s.sourceOverride.volume = 0f;
                            s.sourceOverride.DOFade(vol, s.audioFadeInDuration);
                        }
                        else s.sourceOverride.volume = vol;
                    }
                    else if (audioSource != null)
                    {
                        audioSource.PlayOneShot(s.sound, vol);
                    }
                }

                if (s.fadeOutSource != null)
                    s.fadeOutSource.DOFade(0f, s.fadeOutDuration);

                if (s.scaleTarget != null)
                {
                    s.scaleTarget.DOKill();
                    s.scaleTarget.DOScale(s.scaleTo, s.scaleDuration).SetEase(s.scaleEase);
                }

                if (s.tintTarget != null)
                    s.tintTarget.DOColor(s.tintTo, s.tintDuration);

                if (s.moveTarget != null)
                    s.moveTarget.DOAnchorPos(s.moveTo, s.moveDuration).SetEase(Ease.InQuad);

                if (s.siblingTarget != null && s.putBehind != null)
                    s.siblingTarget.SetSiblingIndex(s.putBehind.GetSiblingIndex());

                if (s.punch != null)
                {
                    s.punch.DOKill();
                    s.punch.DOPunchScale(Vector3.one * s.punchStrength, s.punchDuration, 6, 0.7f);
                }

                s.onStep?.Invoke();
            }
            _running = null;
        }
    }
}
