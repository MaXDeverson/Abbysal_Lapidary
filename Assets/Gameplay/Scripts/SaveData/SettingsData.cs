using Game.SaveSystem;

public class SettingsData : ISavableData
{
    public bool IsFpsCounterEnabled = false;
    public bool IsPostProcessingEnabled = true;
    public bool IsShowConsole = false;

    // Admin: every ad off, rewarded ones answered as watched. Counts only while the admin mode is on.
    public bool IsAdsDisabled = false;

    // Unity keeps a quality level for the running session only. False until the settings window has picked
    // one; until then the game starts on the platform's default level.
    public bool HasQualityLevel;
    public int QualityLevel;

    // The volumes of the settings window, 0 to 1. The saves of the versions before hold both as 0 without anybody
    // having chosen it, so they count only once the flag is set; until then the sound plays at full volume.
    public bool HasSoundVolumes;
    public float MusicVolume = 1f;
    public float SfxVolume = 1f;
}
