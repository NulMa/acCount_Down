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

        [Header("Clips — UI (Kenney CC0)")]
        [SerializeField] private AudioClip cardPlay;   // set to the stamp SFX: playing a card = stamping the file
        [SerializeField] private AudioClip discard;
        [SerializeField] private AudioClip interest;
        [SerializeField] private AudioClip steer;
        [SerializeField] private AudioClip uiClick;
        [SerializeField] private AudioClip win;
        [SerializeField] private AudioClip lose;
        [SerializeField] private AudioClip tick;

        [Header("Clips — diegetic (drop CC0 files in)")]
        [Tooltip("Snake hiss — the boss surfaces when you overshoot.")]
        [SerializeField] private AudioClip snakeHiss;
        [Tooltip("Door kicked in — the detective's raid on a loss.")]
        [SerializeField] private AudioClip doorKick;
        [Tooltip("Siren — police at the run-clear ending.")]
        [SerializeField] private AudioClip siren;
        [Tooltip("Frog croak — the boss, relaxed, at a successful ending.")]
        [SerializeField] private AudioClip frogCroak;
        [Tooltip("Frog cry — the boss going down on a loss / overshoot.")]
        [SerializeField] private AudioClip frogLose;
        [Tooltip("Dog bark — the detective arriving on a loss.")]
        [SerializeField] private AudioClip dogBark;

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
        public void SnakeHiss() => Play(snakeHiss);
        public void DoorKick()  => Play(doorKick);
        public void Siren()     => Play(siren);
        public void FrogCroak() => Play(frogCroak);
        public void FrogLose()  => Play(frogLose);
        public void DogBark()   => Play(dogBark);

        private void Play(AudioClip clip)
        {
            if (clip == null || source == null) return;
            // Read the SFX category per play so a slider drag takes effect immediately;
            // `volume` stays the per-clip balance authored on this component.
            source.PlayOneShot(clip, volume * SoundSettings.Sfx);
        }
    }
}
