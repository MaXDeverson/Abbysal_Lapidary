using System.Collections.Generic;
using Game.Privacy;
using Game.UIWindows;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

/// <summary>
/// The settings window: shows what <see cref="SettingsManager"/> holds and changes it through its setters. It also
/// follows the changes made from elsewhere, so the controls never show a stale value. The admin controls live in
/// <see cref="AdminPanelUI"/>: the Admin Panel button, shown only in the admin mode by the <c>CheatingContentActivator</c>
/// on the same object, closes the settings and opens it. The FPS counter itself is <see cref="FpsCounterUI"/>. The Credits
/// button opens a panel over the settings: a scroll with the hand-written credits (links in it open through
/// <see cref="TextLinkOpener"/>) followed by the sound credits, which the panel's <c>SoundCreditsList</c> collects
/// from the sounds themselves.
/// The window is opened by Open Button, or by a <c>HudButton</c> on a game's own HUD; the back overlay closes it.
/// </summary>
public class SettingsUI : BaseUIWindow
{
    [Inject] private SettingsManager _settingsManager;
    [Inject] private IPrivacyService _privacy;

    [Header("Window")]
    [Tooltip("Optional. Opens the window. Beside the content, so it stays on while the window is hidden.")]
    [SerializeField] private Button _openButton;

    [Tooltip("The close buttons of the window. The back overlay closes it by itself.")]
    [SerializeField] private Button[] _closeButtons = new Button[0];

    [Header("Settings")]
    [SerializeField] private TMP_Dropdown _qualityDropdown;

    [Tooltip("Optional. The music and ambience volume, 0 to 1.")]
    [SerializeField] private Slider _musicVolumeSlider;

    [Tooltip("Optional. The volume of the sound effects and the UI sounds, 0 to 1.")]
    [SerializeField] private Slider _sfxVolumeSlider;

    [Tooltip("Optional. Switches the post-processing on and off.")]
    [SerializeField] private Toggle _postProcessingToggle;

    [Tooltip("Optional. Shows the game version.")]
    [SerializeField] private TMP_Text _versionText;

    [Header("Privacy")]
    [Tooltip("Optional. Opens the privacy policy page. Google Play requires the policy inside the game.")]
    [SerializeField] private Button _privacyPolicyButton;

    [Tooltip("Optional. Brings the consent form back. Shown only where the law of the player's region requires it.")]
    [SerializeField] private Button _privacyOptionsButton;

    [Header("Admin")]
    [Tooltip("Shown only in the admin mode. Closes the settings and opens the admin panel.")]
    [SerializeField] private Button _adminPanelButton;

    [SerializeField] private AdminPanelUI _adminPanel;

    [Header("Credits")]
    [Tooltip("Optional. Opens the credits panel.")]
    [SerializeField] private Button _creditsButton;

    [Tooltip("Over the settings, inside the window. The models are credited in its text, edited in the prefab; " +
             "the sounds are listed from their own credits.")]
    [SerializeField] private GameObject _creditsPanel;

    [Tooltip("The panel's close button and the dimmed background around it.")]
    [SerializeField] private Button[] _creditsCloseButtons = new Button[0];

    private bool _isInited;

    // Hidden from the start, whatever the prefab or the scene was saved with.
    private void Awake()
    {
        HideImmediately();
    }

    private void Start()
    {
        if (_settingsManager == null)
        {
            Debug.LogError($"[SettingsUI] {name} was not injected, so it shows nothing. " +
                           "Put it in a scene with a SceneContext.", this);
            return;
        }

        _isInited = true;

        if (_openButton != null)
            _openButton.onClick.AddListener(Show);

        foreach (Button closeButton in _closeButtons)
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(Hide);
        }

        _qualityDropdown.ClearOptions();
        _qualityDropdown.AddOptions(new List<string>(QualitySettings.names));

        _qualityDropdown.onValueChanged.AddListener(_settingsManager.SetQualityLevel);
        if (_postProcessingToggle != null)
            _postProcessingToggle.onValueChanged.AddListener(_settingsManager.SetPostProcessing);
        if (_musicVolumeSlider != null)
            _musicVolumeSlider.onValueChanged.AddListener(_settingsManager.SetMusicVolume);
        if (_sfxVolumeSlider != null)
            _sfxVolumeSlider.onValueChanged.AddListener(_settingsManager.SetSfxVolume);
        if (_adminPanelButton != null && _adminPanel != null)
            _adminPanelButton.onClick.AddListener(OpenAdminPanel);

        _settingsManager.OnQualityLevelChanged += OnQualityLevelChanged;
        _settingsManager.OnPostProcessingChanged += OnPostProcessingChanged;

        if (_versionText != null)
            _versionText.text = "v" + Application.version;

        if (_privacyPolicyButton != null)
        {
            _privacyPolicyButton.onClick.AddListener(_privacy.OpenPrivacyPolicy);
            _privacyPolicyButton.gameObject.SetActive(_privacy.HasPrivacyPolicy);
        }

        if (_privacyOptionsButton != null)
            _privacyOptionsButton.onClick.AddListener(ShowPrivacyOptions);

        _privacy.ConsentChanged += RefreshPrivacyOptions;
        RefreshPrivacyOptions();

        if (_creditsButton != null && _creditsPanel != null)
        {
            _creditsButton.onClick.AddListener(OpenCredits);
            foreach (Button closeButton in _creditsCloseButtons)
                closeButton.onClick.AddListener(CloseCredits);
        }

        Refresh();
    }

    private void OnDestroy()
    {
        if (!_isInited)
            return;

        // The manager lives in the project context and outlives this scene.
        _settingsManager.OnQualityLevelChanged -= OnQualityLevelChanged;
        _settingsManager.OnPostProcessingChanged -= OnPostProcessingChanged;
        _privacy.ConsentChanged -= RefreshPrivacyOptions;
        _settingsManager.SaveSoundVolumes();
    }

    // The game can be closed from the background without coming back: a volume moved with the window still open is
    // saved on the way there.
    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused && _isInited)
            _settingsManager.SaveSoundVolumes();
    }

    public override void Show()
    {
        // The quality can also be changed past the manager, straight through QualitySettings.
        if (_isInited)
            Refresh();

        base.Show();
    }

    public override void ShowImmediately()
    {
        if (_isInited)
            Refresh();

        base.ShowImmediately();
    }

    public override void Hide()
    {
        base.Hide();
        OnClosed();
    }

    public override void HideImmediately()
    {
        base.HideImmediately();
        OnClosed();
    }

    private void OnClosed()
    {
        // Opened again, the window starts on the settings, not on the credits left open.
        CloseCredits();

        // The sliders only apply the volumes; they are written to the saves once, here.
        if (_isInited)
            _settingsManager.SaveSoundVolumes();
    }

    private void OpenAdminPanel()
    {
        Hide();
        _adminPanel.Open();
    }

    private void Refresh()
    {
        _qualityDropdown.SetValueWithoutNotify(_settingsManager.QualityLevel);
        OnPostProcessingChanged(_settingsManager.IsPostProcessingEnabled);

        if (_musicVolumeSlider != null)
            _musicVolumeSlider.SetValueWithoutNotify(_settingsManager.MusicVolume);
        if (_sfxVolumeSlider != null)
            _sfxVolumeSlider.SetValueWithoutNotify(_settingsManager.SfxVolume);
    }

    private void OnQualityLevelChanged(int level) => _qualityDropdown.SetValueWithoutNotify(level);

    private void OnPostProcessingChanged(bool isEnabled)
    {
        if (_postProcessingToggle != null)
            _postProcessingToggle.SetIsOnWithoutNotify(isEnabled);
    }

    private void ShowPrivacyOptions()
    {
        // The form is the consent platform's own and comes up over the game; the button waits until it has closed.
        _privacyOptionsButton.interactable = false;
        _privacy.ShowPrivacyOptions(() =>
        {
            if (this == null)
                return;

            _privacyOptionsButton.interactable = true;
            RefreshPrivacyOptions();
        });
    }

    private void RefreshPrivacyOptions()
    {
        if (_privacyOptionsButton != null)
            _privacyOptionsButton.gameObject.SetActive(_privacy.IsPrivacyOptionsRequired);
    }

    private void OpenCredits() => _creditsPanel.SetActive(true);

    private void CloseCredits()
    {
        if (_creditsPanel != null)
            _creditsPanel.SetActive(false);
    }
}
