using System;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>
    /// Binds one <see cref="AudioChannel"/> to the mixer group its sounds come out of, and to the exposed mixer
    /// parameter that a volume slider drives.
    /// </summary>
    /// <remarks>
    /// The parameter name is the one typed into the Audio Mixer window ("Expose … to script" on a group's volume),
    /// and it is a plain string on Unity's side — a mismatch is only discovered when a slider does nothing, so the
    /// service logs an error for a channel whose parameter the mixer does not know.
    /// </remarks>
    [Serializable]
    public class AudioChannelSetup
    {
        [ReadOnly, LabelText("Channel")]
        [SerializeField] private AudioChannel _channel;

        [Required("Sounds on this channel fall through to the mixer's default output until a group is assigned.")]
        [LabelText("Mixer Group")]
        [SerializeField] private AudioMixerGroup _group;

        [LabelText("Volume Parameter")]
        [Tooltip("The exposed mixer parameter behind SetChannelVolume for this channel. Leave empty if this " +
                 "channel's volume is never changed from code.")]
        [SerializeField] private string _volumeParameter;

        [PropertyRange(0f, 1f), LabelText("Default Volume")]
        [Tooltip("Applied to the exposed parameter once, when the service starts. Saved player settings should be " +
                 "pushed in afterwards with SetChannelVolume.")]
        [SerializeField] private float _defaultVolume = 1f;

        public AudioChannelSetup(AudioChannel channel, AudioMixerGroup group, string volumeParameter)
        {
            _channel = channel;
            _group = group;
            _volumeParameter = volumeParameter;
            _defaultVolume = 1f;
        }

        public AudioChannel Channel => _channel;
        public AudioMixerGroup Group => _group;
        public string VolumeParameter => _volumeParameter;
        public float DefaultVolume => _defaultVolume;
    }
}
