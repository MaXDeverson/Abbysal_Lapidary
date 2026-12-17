using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

// UnityEngine.Random is a grab bag of static state; the service owns a System.Random instance instead, so this
// alias keeps the two from colliding here and states which one the module means.
using Random = System.Random;

namespace Game.Audio
{
    /// <summary>
    /// Everything one <see cref="SoundId"/> needs in order to be heard: the clip (or clips) behind it, how loud and
    /// how fast it plays, which mixer channel it belongs to, whether it is placed in the world, and how often the
    /// game is allowed to trigger it — plus, for a sound built from someone else's work, who to credit for it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The asset is pure data and holds <b>no</b> runtime state. Which clip played last, when the sound was last
    /// triggered and how many copies are live are all tracked by the service — a <c>ScriptableObject</c> keeps its
    /// fields between play sessions in the editor, so anything mutable stored here would leak from one run into the
    /// next and behave differently in a build.
    /// </para>
    /// <para>
    /// Definitions are collected by a <see cref="SoundsGroup"/>, which is what the <see cref="AudioSystemConfig"/>
    /// actually lists.
    /// </para>
    /// </remarks>
    [CreateAssetMenu(fileName = "SoundDefinition", menuName = "Audio/Sound Definition")]
    public class SoundDefinition : ScriptableObject
    {
        private const float MinimumPitch = 0.1f;
        private const float MaximumPitch = 3f;

        [Title("Identity")]
        [Tooltip("The id gameplay code passes to IAudioService. Two definitions must never claim the same one.")]
        [LabelText("Sound Id")]
        [SerializeField] private SoundId _id = SoundId.None;

        [EnumToggleButtons, LabelText("Channel")]
        [Tooltip("The mixer bus this sound is routed to. Master is the sum of the others - prefer a specific one.")]
        [SerializeField] private AudioChannel _channel = AudioChannel.Sfx;

        [Title("Clips")]
        [ToggleLeft, LabelText("Multiple clips (one is picked at random)")]
        [SerializeField] private bool _isMultipleSound;

        [HideIf(nameof(_isMultipleSound))]
        [Required("With no clip assigned this sound plays nothing.")]
        [LabelText("Clip")]
        [SerializeField] private AudioClip _clip;

        [ShowIf(nameof(_isMultipleSound))]
        [InfoBox("Assign at least two clips, or turn the toggle off and use the single-clip field.",
            InfoMessageType.Warning, nameof(HasTooFewClipsForRandomisation))]
        [ListDrawerSettings(ShowIndexLabels = false, DraggableItems = true)]
        [LabelText("Clips")]
        [SerializeField] private AudioClip[] _clips = Array.Empty<AudioClip>();

        [ToggleLeft, LabelText("Loops start at a random point")]
        [Tooltip("Only for PlayLoop: the loop opens somewhere inside the clip instead of at its first sample, so a " +
                 "loop that is started again and again (a scrape, a drill) does not always begin with the same " +
                 "half second. Leave it off for music and anything with an authored intro.")]
        [SerializeField] private bool _randomLoopStart;

        [Title("Volume and Pitch")]
        [HideIf(nameof(_randomizeVolume))]
        [PropertyRange(0f, 1f), LabelText("Volume")]
        [SerializeField] private float _volume = 1f;

        [ToggleLeft, LabelText("Randomise volume")]
        [SerializeField] private bool _randomizeVolume;

        [ShowIf(nameof(_randomizeVolume))]
        [MinMaxSlider(0f, 1f, true), LabelText("Volume range")]
        [SerializeField] private Vector2 _volumeRange = new Vector2(0.85f, 1f);

        [HideIf(nameof(_randomizePitch))]
        [PropertyRange(MinimumPitch, MaximumPitch), LabelText("Pitch")]
        [SerializeField] private float _pitch = 1f;

        [ToggleLeft, LabelText("Randomise pitch")]
        [SerializeField] private bool _randomizePitch;

        [ShowIf(nameof(_randomizePitch))]
        [MinMaxSlider(MinimumPitch, MaximumPitch, true), LabelText("Pitch range")]
        [SerializeField] private Vector2 _pitchRange = new Vector2(0.95f, 1.05f);

        [Title("Spatialisation")]
        [ToggleLeft, LabelText("3D (heard from a place in the world)")]
        [SerializeField] private bool _is3D;

        [ShowIf(nameof(_is3D))]
        [PropertyRange(0f, 1f), LabelText("Spatial Blend")]
        [SuffixLabel("0 = flat, 1 = fully positioned", true)]
        [SerializeField] private float _spatialBlend = 1f;

        [ShowIf(nameof(_is3D))]
        [MinValue(0f), LabelText("Min Distance")]
        [SuffixLabel("full volume inside this radius", true)]
        [SerializeField] private float _minDistance = 1f;

        [ShowIf(nameof(_is3D))]
        [MinValue(0f), LabelText("Max Distance")]
        [SuffixLabel("inaudible beyond this radius", true)]
        [SerializeField] private float _maxDistance = 25f;

        [ShowIf(nameof(_is3D))]
        [LabelText("Rolloff")]
        [SerializeField] private AudioRolloffMode _rolloff = AudioRolloffMode.Linear;

        [ShowIf(nameof(_is3D))]
        [PropertyRange(0f, 5f), LabelText("Doppler Level")]
        [SerializeField] private float _dopplerLevel;

        [Title("Playback Limits")]
        [MinValue(0f), LabelText("Cooldown")]
        [SuffixLabel("seconds, 0 = none", true)]
        [Tooltip("Requests arriving sooner than this after the last one are dropped. Stops a sound triggered every " +
                 "frame from turning into a buzz.")]
        [SerializeField] private float _cooldownSeconds;

        [MinValue(0), LabelText("Max Instances")]
        [SuffixLabel("0 = unlimited", true)]
        [Tooltip("How many copies of this sound may play at once. Set it to 1 on music and on looping ambience.")]
        [SerializeField] private int _maxInstances;

        [ShowIf("@_maxInstances > 0")]
        [EnumToggleButtons, LabelText("When the limit is reached")]
        [SerializeField] private SoundLimitPolicy _limitPolicy = SoundLimitPolicy.SkipNew;

        [Title("Fades and Priority")]
        [MinValue(0f), LabelText("Fade In")]
        [SuffixLabel("seconds", true)]
        [SerializeField] private float _fadeInSeconds;

        [MinValue(0f), LabelText("Fade Out")]
        [SuffixLabel("seconds", true)]
        [Tooltip("Used by Stop() when no explicit fade is passed. Mostly for music and looping ambience.")]
        [SerializeField] private float _fadeOutSeconds;

        [PropertyRange(0, 256), LabelText("Priority")]
        [SuffixLabel("0 = never dropped, 256 = dropped first", true)]
        [SerializeField] private int _priority = 128;

        [ToggleLeft, LabelText("Keeps playing while the game is paused")]
        [Tooltip("Leave this on for UI clicks and menu music, so they still answer while AudioListener.pause is set.")]
        [SerializeField] private bool _ignoreListenerPause;

        [Title("Copyright")]
        [ToggleLeft, LabelText("Contains copyrighted material")]
        [Tooltip("On for a sound built from someone else's work — a freesound download, a bought pack, a track. " +
                 "Its credits go on the credits screen. Switched off, they are neither drawn here nor shown in the " +
                 "game, though whatever was typed in is kept.")]
        [OnValueChanged(nameof(AddFirstCreditIfNone))]
        [SerializeField] private bool _containsCopyright;

        [ShowIf(nameof(_containsCopyright))]
        [InfoBox("Nothing is credited yet, so the credits screen has nothing to list for this sound.",
            InfoMessageType.Warning, nameof(IsMissingCredits))]
        [ListDrawerSettings(ListElementLabelName = "Label", ShowIndexLabels = false, DraggableItems = true)]
        [LabelText("Credits")]
        [Tooltip("One entry per source. A sound layered from several recordings credits every one of them; a " +
                 "recording cut into several sounds is credited on each, and the credits screen lists it once.")]
        [SerializeField] private List<SoundCredit> _credits = new List<SoundCredit>();

        public SoundId Id => _id;
        public AudioChannel Channel => _channel;
        public bool IsMultipleSound => _isMultipleSound;
        public bool RandomLoopStart => _randomLoopStart;
        public bool Is3D => _is3D;

        /// <summary>0 for a flat sound; the authored blend for a positioned one.</summary>
        public float SpatialBlend => _is3D ? _spatialBlend : 0f;

        public float MinDistance => _minDistance;
        public float MaxDistance => _maxDistance;
        public AudioRolloffMode Rolloff => _rolloff;
        public float DopplerLevel => _is3D ? _dopplerLevel : 0f;
        public float CooldownSeconds => _cooldownSeconds;
        public int MaxInstances => _maxInstances;
        public SoundLimitPolicy LimitPolicy => _limitPolicy;
        public float FadeInSeconds => _fadeInSeconds;
        public float FadeOutSeconds => _fadeOutSeconds;
        public int Priority => _priority;
        public bool IgnoreListenerPause => _ignoreListenerPause;
        public bool ContainsCopyright => _containsCopyright;

        /// <summary>
        /// Who to credit for this sound. Always empty while <see cref="ContainsCopyright"/> is off, so credits left
        /// on a sound that no longer needs them can never reach the screen.
        /// </summary>
        public IReadOnlyList<SoundCredit> Credits =>
            _containsCopyright ? (IReadOnlyList<SoundCredit>)_credits : Array.Empty<SoundCredit>();

        /// <summary>How many clips are actually assigned, ignoring empty slots left in the list.</summary>
        public int ClipCount
        {
            get
            {
                if (!_isMultipleSound)
                    return _clip != null ? 1 : 0;

                int count = 0;
                if (_clips != null)
                {
                    for (int i = 0; i < _clips.Length; i++)
                    {
                        if (_clips[i] != null)
                            count++;
                    }
                }

                return count;
            }
        }

        /// <summary>
        /// Picks the clip to play. With <see cref="IsMultipleSound"/> off this is simply the single clip; with it on
        /// a random one is drawn, never the one identified by <paramref name="lastClipIndex"/> — an immediately
        /// repeated one-shot is what makes a sound bank sound canned.
        /// </summary>
        /// <param name="random">The service's generator, so nothing here reaches for a shared global one.</param>
        /// <param name="lastClipIndex">Index returned by the previous call for this sound, or -1 if there was none.</param>
        /// <param name="clipIndex">Index of the clip returned, to be fed back in as <paramref name="lastClipIndex"/>.</param>
        /// <returns>The clip, or <c>null</c> when nothing usable is assigned.</returns>
        public AudioClip ResolveClip(Random random, int lastClipIndex, out int clipIndex)
        {
            clipIndex = 0;

            if (!_isMultipleSound)
                return _clip;

            int count = _clips?.Length ?? 0;
            if (count == 0)
                return null;
            if (count == 1)
                return _clips[0];

            int pick;
            if (lastClipIndex >= 0 && lastClipIndex < count)
            {
                // Draw from one fewer slot and step over the clip we must not repeat. That keeps every other clip
                // equally likely, and cannot spin waiting for a different one to come up.
                pick = random.Next(count - 1);
                if (pick >= lastClipIndex)
                    pick++;
            }
            else
            {
                pick = random.Next(count);
            }

            // A designer leaving a hole in the list should cost a neighbouring clip, not silence.
            for (int offset = 0; offset < count; offset++)
            {
                int candidate = (pick + offset) % count;
                if (_clips[candidate] == null)
                    continue;

                clipIndex = candidate;
                return _clips[candidate];
            }

            return null;
        }

        /// <summary>The volume this playback should use, drawn from the range when randomisation is on.</summary>
        public float ResolveVolume(Random random) =>
            _randomizeVolume ? RandomInRange(random, _volumeRange.x, _volumeRange.y) : _volume;

        /// <summary>The pitch this playback should use, drawn from the range when randomisation is on.</summary>
        public float ResolvePitch(Random random) =>
            _randomizePitch ? RandomInRange(random, _pitchRange.x, _pitchRange.y) : _pitch;

        private float RandomInRange(Random random, float min, float max) =>
            min + (float)random.NextDouble() * (max - min);

        private bool HasTooFewClipsForRandomisation => _isMultipleSound && ClipCount < 2;

        /// <summary>Marked as someone else's work, yet not one credit is filled in.</summary>
        internal bool IsMissingCredits
        {
            get
            {
                if (!_containsCopyright)
                    return false;

                for (int i = 0; i < _credits.Count; i++)
                {
                    if (_credits[i] != null && !_credits[i].IsEmpty)
                        return false;
                }

                return true;
            }
        }

        // Switching the toggle on should bring up the fields to fill in, not an empty list waiting for "+".
        private void AddFirstCreditIfNone()
        {
            if (_containsCopyright && _credits.Count == 0)
                _credits.Add(new SoundCredit());
        }

        private void OnValidate()
        {
            if (_minDistance > _maxDistance)
                _minDistance = _maxDistance;

            _volumeRange.x = Mathf.Min(_volumeRange.x, _volumeRange.y);
            _pitchRange.x = Mathf.Min(_pitchRange.x, _pitchRange.y);
        }

#if UNITY_EDITOR
        /// <summary>Editor-only hook so <see cref="SoundsGroup"/> can stamp the id on a definition it just created.</summary>
        internal void SetIdFromEditor(SoundId id) => _id = id;

        [PropertySpace(10)]
        [ButtonGroup("Preview")]
        [Button("Preview", ButtonSizes.Medium)]
        [Tooltip("Plays this sound the way the game would: the clip is drawn by the rules above and the volume, " +
                 "pitch, spatialisation, priority, fade-in and mixer channel are all applied. Press it again for " +
                 "a fresh draw when volume, pitch or the clip is randomised. Cooldown and Max Instances are the " +
                 "only knobs it does not reproduce - each press simply restarts the preview.")]
        private void PreviewInEditor() => SoundPreviewPlayer.Play(this);

        [ButtonGroup("Preview")]
        [Button("Stop Preview", ButtonSizes.Medium)]
        [Tooltip("Stops the preview, fading it out over Fade Out just as Stop() would at runtime.")]
        private void StopPreviewInEditor() => SoundPreviewPlayer.Stop(this);
#endif
    }
}
