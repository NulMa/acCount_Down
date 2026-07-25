using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// Binds a looping AudioSource's volume to a <see cref="SoundSettings"/> category
    /// so a slider drives it live. The volume authored on the source in the scene is
    /// the 100%-setting baseline; the category value scales it. Attach to the ambience
    /// bed and the music source (anything that isn't the <see cref="BoardSfx"/>
    /// one-shots, which read the SFX value per play instead).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class CategoryVolume : MonoBehaviour
    {
        public enum Category { Bgm, Sfx }

        [SerializeField] private AudioSource source;
        [SerializeField] private Category category = Category.Bgm;

        private float _baseVolume = 1f;

        private void Awake()
        {
            if (source == null) source = GetComponent<AudioSource>();
            if (source != null) _baseVolume = source.volume;
        }

        private void OnEnable()
        {
            SoundSettings.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            SoundSettings.Changed -= Apply;
        }

        private void Apply()
        {
            if (source == null) return;
            float cat = category == Category.Bgm ? SoundSettings.Bgm : SoundSettings.Sfx;
            source.volume = _baseVolume * cat;
        }
    }
}
