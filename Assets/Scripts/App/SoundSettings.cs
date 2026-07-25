using System;
using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// Two persisted volumes on their own sliders — background music/ambience (BGM)
    /// and one-shot effects (SFX). The master <see cref="AudioListener.volume"/> stays
    /// at unity; category sources scale themselves by these values, so music and
    /// effects balance independently and the settings survive scene loads.
    ///
    /// Live sources stay in sync by subscribing to <see cref="Changed"/> (looping beds,
    /// via <see cref="CategoryVolume"/>) or by reading the value at play time (SFX
    /// one-shots, via <see cref="BoardSfx"/>).
    /// </summary>
    public static class SoundSettings
    {
        public const string BgmKey = "acd.vol.bgm";
        public const string SfxKey = "acd.vol.sfx";
        // Gentle out of the box so launching doesn't blast the player's ears.
        private const float DefaultBgm = 0.3f;
        private const float DefaultSfx = 0.3f;

        /// <summary>Raised after either volume changes so live sources can re-read.</summary>
        public static event Action Changed;

        public static float Bgm
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(BgmKey, DefaultBgm));
            set => Set(BgmKey, value);
        }

        public static float Sfx
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, DefaultSfx));
            set => Set(SfxKey, value);
        }

        private static void Set(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Reset the master listener to unity and push current values to live sources.
        /// Call on scene start (categories, not the listener, carry the volume now).
        /// </summary>
        public static void Apply()
        {
            AudioListener.volume = 1f;
            Changed?.Invoke();
        }
    }
}
