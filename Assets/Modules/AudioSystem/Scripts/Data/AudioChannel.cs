namespace Game.Audio
{
    /// <summary>
    /// The mixer bus a sound is routed to. Each value maps to one <c>AudioMixerGroup</c> through the
    /// <see cref="AudioSystemConfig"/>, which is also where the exposed parameter behind
    /// <c>IAudioService.SetChannelVolume</c> is named.
    /// </summary>
    /// <remarks>
    /// <see cref="Master"/> is the bus everything else feeds into. Routing a sound to it directly is legal but
    /// usually a mistake — it then cannot be ducked or muted with the rest of its kind. It exists here mainly so
    /// the master volume slider has a channel to address.
    /// </remarks>
    public enum AudioChannel
    {
        Master = 0,
        Music = 1,
        Sfx = 2,
        Ui = 3,
        Voice = 4,
        VoiceOver = 5,
    }
}
