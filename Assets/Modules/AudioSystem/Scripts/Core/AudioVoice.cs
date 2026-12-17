using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// One pooled <c>AudioSource</c> plus what the service needs to remember about the sound currently coming out
    /// of it: which id it is playing, when it started, what it is following, and where a fade has got to.
    /// </summary>
    /// <remarks>
    /// Internal on purpose — gameplay code gets an <see cref="AudioHandle"/>, never this. That is what keeps a
    /// caller from holding on to a source that the pool is about to hand to somebody else.
    /// </remarks>
    internal sealed class AudioVoice
    {
        private float _fadeFrom;
        private float _fadeTo;
        private float _fadeDuration;
        private float _fadeElapsed;

        public AudioVoice(int index, AudioSource source)
        {
            Index = index;
            Source = source;
        }

        public int Index { get; }
        public AudioSource Source { get; }

        /// <summary>Bumped by the pool on every rent, which is what makes old handles stop matching.</summary>
        public int Version { get; set; }

        public bool IsActive { get; set; }
        public SoundId Id { get; set; }
        public AudioChannel Channel { get; set; }
        public bool IsLooping { get; set; }

        /// <summary>Unscaled time the sound started, used to decide which voice is the oldest when one is stolen.</summary>
        public float StartedAt { get; set; }

        /// <summary>The volume the definition gave this playback: what a live volume scale of 1 means.</summary>
        public float BaseVolume { get; set; }

        /// <summary>The pitch the definition gave this playback: what a live pitch scale of 1 means.</summary>
        public float BasePitch { get; set; }

        public Transform FollowTarget { get; set; }

        /// <summary>
        /// Whether this voice was asked to follow something. Kept separately from <see cref="FollowTarget"/>
        /// because a destroyed target reads as null, and a sound following an object that no longer exists should
        /// stop rather than carry on from wherever it last was.
        /// </summary>
        public bool HasFollowTarget { get; set; }

        public bool IsFading { get; private set; }
        public bool StopWhenFadeEnds { get; private set; }

        public AudioHandle Handle => new AudioHandle(Index, Version);

        public void BeginFade(float from, float to, float duration, bool stopWhenDone)
        {
            _fadeFrom = from;
            _fadeTo = to;
            _fadeDuration = Mathf.Max(duration, 0.0001f);
            _fadeElapsed = 0f;
            IsFading = true;
            StopWhenFadeEnds = stopWhenDone;
            Source.volume = from;
        }

        /// <summary>Advances the fade and writes the new volume. Returns true on the frame the fade completes.</summary>
        public bool TickFade(float deltaTime)
        {
            if (!IsFading)
                return false;

            _fadeElapsed += deltaTime;
            float progress = Mathf.Clamp01(_fadeElapsed / _fadeDuration);
            Source.volume = Mathf.Lerp(_fadeFrom, _fadeTo, progress);

            if (progress < 1f)
                return false;

            IsFading = false;
            return true;
        }

        public void CancelFade()
        {
            IsFading = false;
            StopWhenFadeEnds = false;
        }

        /// <summary>Clears the playback state. The version is left alone — only the pool moves that on.</summary>
        public void Reset()
        {
            IsActive = false;
            Id = SoundId.None;
            Channel = AudioChannel.Master;
            IsLooping = false;
            StartedAt = 0f;
            BaseVolume = 1f;
            BasePitch = 1f;
            FollowTarget = null;
            HasFollowTarget = false;
            CancelFade();
        }
    }
}
