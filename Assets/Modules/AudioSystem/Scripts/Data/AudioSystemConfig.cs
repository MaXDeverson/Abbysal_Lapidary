using System.Collections.Generic;
using System.Text;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>
    /// The single asset the audio module is configured through: which mixer and mixer groups the channels come out
    /// of, how large the <c>AudioSource</c> pool is, and which <see cref="SoundsGroup"/> banks make up the library.
    /// </summary>
    /// <remarks>
    /// One of these is dropped on the <c>AudioSystemInstaller</c>. Nothing else in the game needs to see it — the
    /// service reads it once at startup and hands out <see cref="SoundId"/>-shaped answers from then on.
    /// </remarks>
    [CreateAssetMenu(fileName = "AudioSystemConfig", menuName = "Audio/Audio System Config")]
    public class AudioSystemConfig : ScriptableObject
    {
        [TabGroup("Mixer")]
        [Required("Without a mixer the channel volumes cannot be changed from code.")]
        [LabelText("Audio Mixer")]
        [SerializeField] private AudioMixer _mixer;

        [TabGroup("Mixer")]
        [InfoBox("One row per channel. \"Rebuild From Mixer\" fills in any row whose group is empty by looking for " +
                 "a mixer group of the matching name.")]
        [TableList(AlwaysExpanded = true)]
        [LabelText("Channels")]
        [SerializeField] private List<AudioChannelSetup> _channels = new List<AudioChannelSetup>();

        [TabGroup("Pool")]
        [MinValue(1), LabelText("Initial Pool Size")]
        [Tooltip("Sources created up front, before the first sound plays.")]
        [SerializeField] private int _initialPoolSize = 16;

        [TabGroup("Pool")]
        [MinValue(1), LabelText("Max Pool Size")]
        [Tooltip("Hard ceiling on live AudioSources. Sources between the initial size and this one are created the " +
                 "first time they are needed and then reused for the rest of the session.")]
        [SerializeField] private int _maxPoolSize = 32;

        [TabGroup("Pool")]
        [ToggleLeft, LabelText("Steal the oldest one-shot when the pool is full")]
        [Tooltip("On: a new sound cuts off the longest-running non-looping one. Off: the new sound is dropped. " +
                 "Looping sounds are never stolen either way.")]
        [SerializeField] private bool _stealOldestWhenPoolIsFull = true;

        [TabGroup("Library")]
        [InfoBox("Every definition in every listed group is flattened into one Sound Id lookup at startup.")]
        [ListDrawerSettings(ShowIndexLabels = false, DraggableItems = true)]
        [LabelText("Sound Groups")]
        [SerializeField] private List<SoundsGroup> _groups = new List<SoundsGroup>();

        public AudioMixer Mixer => _mixer;
        public IReadOnlyList<AudioChannelSetup> Channels => _channels;
        public IReadOnlyList<SoundsGroup> Groups => _groups;
        public int InitialPoolSize => _initialPoolSize;
        public int MaxPoolSize => _maxPoolSize;
        public bool StealOldestWhenPoolIsFull => _stealOldestWhenPoolIsFull;

        private void OnValidate()
        {
            if (_maxPoolSize < _initialPoolSize)
                _maxPoolSize = _initialPoolSize;
        }

        /// <summary>
        /// The mixer group name a channel looks for when the table is rebuilt. The enum spells two of them the way
        /// C# wants and the mixer spells them the way sound people do, so the two are mapped rather than assumed
        /// equal.
        /// </summary>
        private string DefaultGroupName(AudioChannel channel)
        {
            switch (channel)
            {
                case AudioChannel.Sfx: return "SFX";
                case AudioChannel.Ui: return "UI";
                default: return channel.ToString();
            }
        }

        private string DefaultVolumeParameter(AudioChannel channel) => DefaultGroupName(channel) + "Volume";

        [TabGroup("Mixer")]
        [PropertySpace(8)]
        [Button("Rebuild From Mixer", ButtonSizes.Medium)]
        private void RebuildChannelsFromMixer()
        {
            var existing = new Dictionary<AudioChannel, AudioChannelSetup>();
            for (int i = 0; i < _channels.Count; i++)
            {
                AudioChannelSetup setup = _channels[i];
                if (setup != null)
                    existing[setup.Channel] = setup;
            }

            var rebuilt = new List<AudioChannelSetup>();
            foreach (AudioChannel channel in System.Enum.GetValues(typeof(AudioChannel)))
            {
                // A row that is already filled in is left exactly as it is: the names below are only a convention,
                // and a project is free to route, say, Voice through a group called "Dialogue".
                if (existing.TryGetValue(channel, out AudioChannelSetup setup) && setup.Group != null)
                {
                    rebuilt.Add(setup);
                    continue;
                }

                rebuilt.Add(new AudioChannelSetup(channel, FindGroup(DefaultGroupName(channel)),
                    DefaultVolumeParameter(channel)));
            }

            _channels = rebuilt;

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        private AudioMixerGroup FindGroup(string groupName)
        {
            if (_mixer == null)
                return null;

            AudioMixerGroup[] matches = _mixer.FindMatchingGroups(groupName);
            for (int i = 0; i < matches.Length; i++)
            {
                if (string.Equals(matches[i].name, groupName, System.StringComparison.OrdinalIgnoreCase))
                    return matches[i];
            }

            return null;
        }

        /// <summary>
        /// Reports everything that would make the library misbehave at runtime, all at once, instead of leaving it
        /// to be discovered one silent sound at a time.
        /// </summary>
        [TabGroup("Library")]
        [PropertySpace(8)]
        [Button("Validate Library", ButtonSizes.Medium)]
        private void ValidateLibrary()
        {
            var seen = new Dictionary<SoundId, SoundDefinition>();
            var report = new StringBuilder();
            int total = 0;

            for (int groupIndex = 0; groupIndex < _groups.Count; groupIndex++)
            {
                SoundsGroup group = _groups[groupIndex];
                if (group == null)
                {
                    report.AppendLine($"  - Sound group slot {groupIndex} is empty.");
                    continue;
                }

                IReadOnlyList<SoundDefinition> sounds = group.Sounds;
                for (int i = 0; i < sounds.Count; i++)
                {
                    SoundDefinition definition = sounds[i];
                    if (definition == null)
                    {
                        report.AppendLine($"  - \"{group.name}\" has an empty slot at index {i}.");
                        continue;
                    }

                    total++;

                    if (definition.Id == SoundId.None)
                        report.AppendLine($"  - \"{definition.name}\" in \"{group.name}\" has no Sound Id.");
                    else if (seen.TryGetValue(definition.Id, out SoundDefinition other))
                        report.AppendLine($"  - {definition.Id} is claimed by both \"{other.name}\" and " +
                                          $"\"{definition.name}\".");
                    else
                        seen.Add(definition.Id, definition);

                    if (definition.ClipCount == 0)
                        report.AppendLine($"  - \"{definition.name}\" has no clip and will play nothing.");

                    if (definition.IsMissingCredits)
                        report.AppendLine($"  - \"{definition.name}\" is marked as copyrighted but credits nobody.");
                }
            }

            for (int i = 0; i < _channels.Count; i++)
            {
                if (_channels[i] != null && _channels[i].Group == null)
                    report.AppendLine($"  - Channel {_channels[i].Channel} has no mixer group.");
            }

            if (report.Length == 0)
            {
                Debug.Log($"[AudioSystem] \"{name}\": {total} sounds across {_groups.Count} groups, nothing to report.",
                    this);
                return;
            }

            Debug.LogWarning($"[AudioSystem] \"{name}\" has problems:\n{report}", this);
        }
    }
}
