using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// One looping music bed that swaps tracks by audit and for the between-audit
    /// screens. Requesting the track already playing is a no-op, so it can be called
    /// every time an account binds without restarting the song.
    ///
    /// A <see cref="CategoryVolume"/> (BGM) on the same source scales it to the BGM
    /// slider; the volume authored on the source is that slider's 100% baseline.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [Tooltip("One track per audit (0/1/2); shorter arrays clamp.")]
        [SerializeField] private AudioClip[] auditTracks;
        [Tooltip("Event and item screens between audits.")]
        [SerializeField] private AudioClip intermissionTrack;

        private AudioClip _current;

        private void Awake()
        {
            SoundSettings.Apply();
            if (source == null) source = GetComponent<AudioSource>();
            if (source != null) source.loop = true;
        }

        /// <summary>Play the track for this audit (0-based). Safe to call repeatedly.</summary>
        public void PlayAudit(int audit)
        {
            if (auditTracks == null || auditTracks.Length == 0) return;
            Play(auditTracks[Mathf.Clamp(audit, 0, auditTracks.Length - 1)]);
        }

        /// <summary>Switch to the between-audit (event/item) track.</summary>
        public void PlayIntermission() => Play(intermissionTrack);

        private void Play(AudioClip clip)
        {
            if (clip == null || clip == _current || source == null) return;
            _current = clip;
            source.clip = clip;
            source.Play();
        }
    }
}
