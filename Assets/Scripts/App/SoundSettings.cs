using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// One master volume, shared by every scene and persisted.
    ///
    /// Rides on <see cref="AudioListener.volume"/> rather than per-source volumes so
    /// the setting survives scene loads and needs no wiring to <see cref="BoardSfx"/>.
    /// </summary>
    public static class SoundSettings
    {
        public const string VolumeKey = "acd.volume";
        private const float DefaultVolume = 0.8f;

        public static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
            set
            {
                float v = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, v);
                PlayerPrefs.Save();
                AudioListener.volume = v;
            }
        }

        /// <summary>Push the stored volume onto the listener. Call on scene start.</summary>
        public static void Apply() => AudioListener.volume = Volume;
    }
}
