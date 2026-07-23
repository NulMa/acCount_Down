using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// One-shot board/UI sound effects. A plain AudioSource rather than a sound
    /// manager package — the board only needs a handful of unpitched one-shots.
    /// Clips are Kenney Interface Sounds (CC0); wired in the scene.
    /// </summary>
    public sealed class BoardSfx : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [Range(0f, 1f)]
        [SerializeField] private float volume = 0.7f;

        [Header("Clips")]
        [SerializeField] private AudioClip cardPlay;
        [SerializeField] private AudioClip discard;
        [SerializeField] private AudioClip interest;
        [SerializeField] private AudioClip steer;
        [SerializeField] private AudioClip uiClick;
        [SerializeField] private AudioClip win;
        [SerializeField] private AudioClip lose;
        [SerializeField] private AudioClip tick;

        private void Awake()
        {
            if (source == null) source = GetComponent<AudioSource>();
        }

        public void CardPlay() => Play(cardPlay);
        public void Discard()  => Play(discard);
        public void Interest() => Play(interest);
        public void Steer()    => Play(steer);
        public void UiClick()  => Play(uiClick);
        public void Win()      => Play(win);
        public void Lose()     => Play(lose);
        public void Tick()     => Play(tick);

        private void Play(AudioClip clip)
        {
            if (clip == null || source == null) return;
            source.PlayOneShot(clip, volume);
        }
    }
}
