using Game.Cheating;
using Game.UIWindows;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

/// <summary>
/// The admin panel: every admin control in one window (Show console, FPS counter, Adblock, the resources of
/// <see cref="ResourceCheatsUI"/> — money among them — and Reset game). Opened by the Admin Panel button of
/// <see cref="SettingsUI"/>, which is shown only in the admin mode; the panel closes by itself when the admin mode is
/// switched off. Like the settings, it shows what <see cref="SettingsManager"/> holds and follows the changes made from
/// elsewhere. A window of its own, on its own canvas over the settings; the back overlay closes it.
/// </summary>
public class AdminPanelUI : BaseUIWindow
{
    [Inject] private SettingsManager _settingsManager;
    [Inject] private SceneLoader _sceneLoader;
    [Inject] private ICheatingService _cheatingService;

    [Header("Window")]
    [Tooltip("The close buttons of the window. The back overlay closes it by itself.")]
    [SerializeField] private Button[] _closeButtons = new Button[0];

    [Header("Controls")]
    [SerializeField] private Toggle _showConsoleToggle;
    [SerializeField] private Toggle _fpsCounterToggle;

    [Tooltip("Optional. Switches every ad off, rewarded ones too (they are answered as watched).")]
    [SerializeField] private Toggle _adblockToggle;

    [SerializeField] private Button _resetGameButton;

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
            Debug.LogError($"[AdminPanelUI] {name} was not injected, so it shows nothing. " +
                           "Put it in a scene with a SceneContext.", this);
            return;
        }

        _isInited = true;

        foreach (Button closeButton in _closeButtons)
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(Hide);
        }

        _showConsoleToggle.onValueChanged.AddListener(_settingsManager.SetIsShowConsole);
        _fpsCounterToggle.onValueChanged.AddListener(_settingsManager.SetFpsCounter);
        if (_adblockToggle != null)
            _adblockToggle.onValueChanged.AddListener(_settingsManager.SetAdsDisabled);
        _resetGameButton.onClick.AddListener(ResetGame);

        _settingsManager.OnShowConsoleChanged += OnShowConsoleChanged;
        _settingsManager.OnFpsCounterChanged += OnFpsCounterChanged;
        _settingsManager.OnAdsDisabledChanged += OnAdsDisabledChanged;
        _cheatingService.AdminEnabledChanged += OnAdminEnabledChanged;

        Refresh();
    }

    private void OnDestroy()
    {
        if (!_isInited)
            return;

        // The manager and the service live in the project context and outlive this scene.
        _settingsManager.OnShowConsoleChanged -= OnShowConsoleChanged;
        _settingsManager.OnFpsCounterChanged -= OnFpsCounterChanged;
        _settingsManager.OnAdsDisabledChanged -= OnAdsDisabledChanged;
        _cheatingService.AdminEnabledChanged -= OnAdminEnabledChanged;
    }

    public void Open()
    {
        if (_isInited)
        {
            if (!_cheatingService.IsAdminEnabled)
                return;

            Refresh();
        }

        Show();
    }

    public void Close() => Hide();

    private void Refresh()
    {
        _showConsoleToggle.SetIsOnWithoutNotify(_settingsManager.IsShowConsole);
        _fpsCounterToggle.SetIsOnWithoutNotify(_settingsManager.IsFpsCounterEnabled);
        OnAdsDisabledChanged(_settingsManager.IsAdsDisabled);
    }

    private void OnShowConsoleChanged(bool isShown) => _showConsoleToggle.SetIsOnWithoutNotify(isShown);

    private void OnFpsCounterChanged(bool isEnabled) => _fpsCounterToggle.SetIsOnWithoutNotify(isEnabled);

    private void OnAdsDisabledChanged(bool isDisabled)
    {
        if (_adblockToggle != null)
            _adblockToggle.SetIsOnWithoutNotify(isDisabled);
    }

    private void OnAdminEnabledChanged(bool isAdminEnabled)
    {
        // Switched off (a hotkey, say) while the panel is open: nothing in it works any more.
        if (!isAdminEnabled && this != null)
            Close();
    }

    private void ResetGame()
    {
        // Pressed once: the restart takes a frame to begin.
        _resetGameButton.interactable = false;

        // Not the scene alone: what the project context holds in memory (the resources, the settings) would outlive the
        // wiped files, and write them back. The boot scene builds all of it again.
        _sceneLoader.RestartFromBoot(_settingsManager.RemoveSaves);
    }
}
