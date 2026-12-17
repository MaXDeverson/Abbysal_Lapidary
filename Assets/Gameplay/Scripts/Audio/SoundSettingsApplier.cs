using System;
using Game.Audio;
using Zenject;

/// <summary>
/// Puts the volumes of the settings window on the mixer (AudioSystem module): the music one on the Music channel, the
/// sound one on the SFX and UI channels. Once at the start and again on every change. After the audio service has
/// started (its order is later), which sets each channel to the config's default volume first.
/// </summary>
public sealed class SoundSettingsApplier : IInitializable, IDisposable
{
    private readonly SettingsManager _settings;
    private readonly IAudioService _audio;

    public SoundSettingsApplier(SettingsManager settings, IAudioService audio)
    {
        _settings = settings;
        _audio = audio;
    }

    public void Initialize()
    {
        ApplyMusic(_settings.MusicVolume);
        ApplySfx(_settings.SfxVolume);

        _settings.OnMusicVolumeChanged += ApplyMusic;
        _settings.OnSfxVolumeChanged += ApplySfx;
    }

    public void Dispose()
    {
        _settings.OnMusicVolumeChanged -= ApplyMusic;
        _settings.OnSfxVolumeChanged -= ApplySfx;
    }

    private void ApplyMusic(float volume) => _audio.SetChannelVolume(AudioChannel.Music, volume);

    private void ApplySfx(float volume)
    {
        _audio.SetChannelVolume(AudioChannel.Sfx, volume);
        _audio.SetChannelVolume(AudioChannel.Ui, volume);
    }
}
