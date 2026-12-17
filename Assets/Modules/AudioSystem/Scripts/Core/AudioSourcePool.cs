using System.Collections.Generic;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Owns every <c>AudioSource</c> the module will ever use. Sources are created once — up front for the initial
    /// size, lazily up to the ceiling after that — and then handed out and taken back for the rest of the session,
    /// so playing a sound never allocates a GameObject or a component.
    /// </summary>
    /// <remarks>
    /// The pool has no opinion about what a voice is for; it only tracks which slots are free and stamps a fresh
    /// version on each one it hands out. Deciding whether a voice may be taken away from the sound already using
    /// it is the service's job, because only the service knows what is looping and what is not.
    /// </remarks>
    internal sealed class AudioSourcePool
    {
        private readonly Transform _root;
        private readonly int _maxSize;
        private readonly List<AudioVoice> _voices;
        private readonly Stack<AudioVoice> _free;

        private int _nextVersion = 1;

        public AudioSourcePool(Transform root, int initialSize, int maxSize)
        {
            _root = root;
            _maxSize = Mathf.Max(1, maxSize);

            int prewarm = Mathf.Clamp(initialSize, 1, _maxSize);
            _voices = new List<AudioVoice>(_maxSize);
            _free = new Stack<AudioVoice>(_maxSize);

            for (int i = 0; i < prewarm; i++)
                _free.Push(Create());
        }

        /// <summary>Sources that exist right now, which is between the initial size and <see cref="MaxSize"/>.</summary>
        public int Capacity => _voices.Count;

        public int MaxSize => _maxSize;

        /// <summary>
        /// Takes a voice out of the pool, or returns <c>null</c> when every source is busy and the ceiling has been
        /// reached. A caller that cannot accept <c>null</c> has to free one up first.
        /// </summary>
        public AudioVoice Rent()
        {
            if (_free.Count > 0)
                return Activate(_free.Pop());

            if (_voices.Count < _maxSize)
                return Activate(Create());

            return null;
        }

        public void Return(AudioVoice voice)
        {
            if (voice == null || !voice.IsActive)
                return;

            voice.Reset();
            voice.Source.transform.localPosition = Vector3.zero;
            _free.Push(voice);
        }

        /// <summary>
        /// Resolves a handle to the voice it was issued for. Fails for a handle whose sound has since finished,
        /// because the slot's version has moved on — which is exactly what makes a stale <c>Stop</c> harmless.
        /// </summary>
        public bool TryGet(AudioHandle handle, out AudioVoice voice)
        {
            voice = null;

            if (!handle.IsValid || handle.Index < 0 || handle.Index >= _voices.Count)
                return false;

            AudioVoice candidate = _voices[handle.Index];
            if (!candidate.IsActive || candidate.Version != handle.Version)
                return false;

            voice = candidate;
            return true;
        }

        public void StopAllSources()
        {
            for (int i = 0; i < _voices.Count; i++)
            {
                AudioVoice voice = _voices[i];
                voice.Source.Stop();
                voice.Source.clip = null;
            }
        }

        private AudioVoice Activate(AudioVoice voice)
        {
            // Version 0 means "no handle", so the counter skips it when it wraps.
            voice.Version = _nextVersion++;
            if (_nextVersion <= 0)
                _nextVersion = 1;

            voice.IsActive = true;
            return voice;
        }

        private AudioVoice Create()
        {
            var holder = new GameObject($"Voice {_voices.Count:00}");
            holder.transform.SetParent(_root, false);

            var source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;

            var voice = new AudioVoice(_voices.Count, source);
            _voices.Add(voice);
            return voice;
        }
    }
}
