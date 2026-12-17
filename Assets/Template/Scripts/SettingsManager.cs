using Game.SaveSystem;
using ModestTree;
using System;
using UnityEngine;

/// <summary>
/// The settings of the game and their save. Loaded at boot (<see cref="BootInitialize"/>), once the saves can be read;
/// until then every setting reads as its default, and the change events tell whoever read them that they are loaded.
/// </summary>
public class SettingsManager : IBootStrapService
{
    // What a setting reads as before the boot has loaded the save: the defaults of a new SettingsData.
    private static readonly SettingsData Defaults = new SettingsData();

    private SettingsData _settingsData;
    private SaveManager _saveManager;
    public bool IsInited => _isInited;

    private SettingsData Current => _settingsData ?? Defaults;

    public bool IsFpsCounterEnabled => Current.IsFpsCounterEnabled;
    public bool IsPostProcessingEnabled => Current.IsPostProcessingEnabled;
    public bool IsShowConsole => Current.IsShowConsole;

    // The ads module asks before the settings are loaded, which is read as "not switched off".
    public bool IsAdsDisabled => Current.IsAdsDisabled;

    public event Action<bool> OnFpsCounterChanged;
    public event Action<bool> OnPostProcessingChanged;
    public event Action<bool> OnShowConsoleChanged;
    public event Action<bool> OnAdsDisabledChanged;
    public event Action<int> OnQualityLevelChanged;
    public event Action<float> OnMusicVolumeChanged;
    public event Action<float> OnSfxVolumeChanged;

    // Asked for by the sound before the settings are loaded, or from a save that never had a volume chosen: full volume.
    public float MusicVolume => _settingsData != null && _settingsData.HasSoundVolumes ? _settingsData.MusicVolume : 1f;
    public float SfxVolume => _settingsData != null && _settingsData.HasSoundVolumes ? _settingsData.SfxVolume : 1f;

    private bool _isDebug = false;
    private bool _isInited = false;
    private bool _hasUnsavedSoundVolumes;

    public SettingsManager(SaveManager saveManager)
    {
        Log("Create settings manager");
        _saveManager = saveManager;
        Log("Create settings manager completed, is null:" + (saveManager == null));
        if (saveManager == null) Debug.LogError("[SettingsManager] Save Manager is null");
    }

    /// <summary>Loads the settings and puts the saved quality level back. Once, at boot.</summary>
    public void BootInitialize()
    {
        if (_isInited)
            return;

        Log(" Init start");
        _settingsData = _saveManager.Load<SettingsData>();
        if(_settingsData == null)
        {
            _settingsData = new SettingsData();
            _saveManager.Save(_settingsData);
        }
        Log("Init coplete, and settings is null:" + (_settingsData == null));
        if (_settingsData == null) Log(" Save Manager is null");
        ApplySavedQualityLevel();
        _isInited = true;

        // Whoever started before the boot (the console, the admin adblock, the sound) has read the defaults so far.
        OnFpsCounterChanged?.Invoke(_settingsData.IsFpsCounterEnabled);
        OnPostProcessingChanged?.Invoke(_settingsData.IsPostProcessingEnabled);
        OnShowConsoleChanged?.Invoke(_settingsData.IsShowConsole);
        OnAdsDisabledChanged?.Invoke(_settingsData.IsAdsDisabled);
        OnMusicVolumeChanged?.Invoke(MusicVolume);
        OnSfxVolumeChanged?.Invoke(SfxVolume);
    }

    // Unity forgets a quality level picked at runtime when the game closes, so the one picked in the settings
    // is put back here, on every launch.
    private void ApplySavedQualityLevel()
    {
        if (!_settingsData.HasQualityLevel)
            return;

        int level = _settingsData.QualityLevel;
        if (level < 0 || level >= QualitySettings.names.Length || level == QualitySettings.GetQualityLevel())
            return;

        RememberEditorQualityLevel();
        QualitySettings.SetQualityLevel(level);
    }

    public void SetFpsCounter(bool value)
    {
        _settingsData.IsFpsCounterEnabled = value;
        OnFpsCounterChanged?.Invoke(value);
        _saveManager.Save(_settingsData);
    }

    public void SetPostProcessing(bool value)
    {
        _settingsData.IsPostProcessingEnabled = value;
        OnPostProcessingChanged?.Invoke(value);
        _saveManager.Save(_settingsData);
    }

    public void SetIsShowConsole(bool value)
    {
        _settingsData.IsShowConsole = value;
        OnShowConsoleChanged?.Invoke(value);
        _saveManager.Save(_settingsData);
    }

    // The admin adblock. The switch alone does nothing: AdminAdsDisableSource lets it through only in the admin mode.
    public void SetAdsDisabled(bool value)
    {
        _settingsData.IsAdsDisabled = value;
        OnAdsDisabledChanged?.Invoke(value);
        _saveManager.Save(_settingsData);
    }

    // The volumes are applied at once but not saved: a slider sends a value on every frame of a drag. The settings
    // window saves them with SaveSoundVolumes when it closes or the app goes to the background.
    public void SetMusicVolume(float value)
    {
        TakeSoundVolumes();
        _settingsData.MusicVolume = Mathf.Clamp01(value);
        _hasUnsavedSoundVolumes = true;
        OnMusicVolumeChanged?.Invoke(_settingsData.MusicVolume);
    }

    public void SetSfxVolume(float value)
    {
        TakeSoundVolumes();
        _settingsData.SfxVolume = Mathf.Clamp01(value);
        _hasUnsavedSoundVolumes = true;
        OnSfxVolumeChanged?.Invoke(_settingsData.SfxVolume);
    }

    public void SaveSoundVolumes()
    {
        if (!_hasUnsavedSoundVolumes)
            return;

        _hasUnsavedSoundVolumes = false;
        _saveManager.Save(_settingsData);
    }

    // The first volume chosen: the other one starts from full volume, not from the 0 of an old save.
    private void TakeSoundVolumes()
    {
        if (_settingsData.HasSoundVolumes)
            return;

        _settingsData.HasSoundVolumes = true;
        _settingsData.MusicVolume = 1f;
        _settingsData.SfxVolume = 1f;
    }

    public int QualityLevel => QualitySettings.GetQualityLevel();

    // Applied, saved for the next launches and pushed out to whatever reacts to it.
    public void SetQualityLevel(int level)
    {
        RememberEditorQualityLevel();
        QualitySettings.SetQualityLevel(level);

        _settingsData.HasQualityLevel = true;
        _settingsData.QualityLevel = level;
        _saveManager.Save(_settingsData);

        OnQualityLevelChanged?.Invoke(level);
    }

    // In the editor the quality level belongs to the project settings: a level put back from the saves or picked in
    // play mode would still be there after it. The level play mode started on is restored once it is over.
    private static void RememberEditorQualityLevel()
    {
#if UNITY_EDITOR
        if (_editorQualityLevelBeforePlay >= 0)
            return;

        _editorQualityLevelBeforePlay = QualitySettings.GetQualityLevel();
        UnityEditor.EditorApplication.playModeStateChanged += RestoreEditorQualityLevel;
#endif
    }

#if UNITY_EDITOR
    private static int _editorQualityLevelBeforePlay = -1;

    private static void RestoreEditorQualityLevel(UnityEditor.PlayModeStateChange state)
    {
        if (state != UnityEditor.PlayModeStateChange.EnteredEditMode)
            return;

        UnityEditor.EditorApplication.playModeStateChanged -= RestoreEditorQualityLevel;

        if (QualitySettings.GetQualityLevel() != _editorQualityLevelBeforePlay)
            QualitySettings.SetQualityLevel(_editorQualityLevelBeforePlay);

        _editorQualityLevelBeforePlay = -1;
    }
#endif

    private void Log(string message)
    {
        if(_isDebug) Debug.Log("[SettingsManager]" + message);
    }

    public void RemoveSaves()
    {
        _saveManager.RemoveAll();
        // Resetting the game also forgets what the modules keep in PlayerPrefs: tutorial, privacy notice, ads, analytics.
        PlayerPrefs.DeleteAll();
    }

}
