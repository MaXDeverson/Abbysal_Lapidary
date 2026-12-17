using Game.Cheating;
using UnityEngine;
using Zenject;

/// <summary>
/// Shows the in-game debug console when "Show console" is on in the settings — and only while the admin mode is on:
/// the toggle is an admin one, and turning the admin mode off hides a console left open.
/// </summary>
public class ConsoleManager : MonoBehaviour
{
    [Inject] SettingsManager _settingsManager;
    [Inject] ICheatingService _cheatingService;

    [SerializeField] private GameObject _consoleObject;

    private bool _isInited;

    private void Start()
    {
        Init();
    }

    public void Init()
    {
        if (_settingsManager == null || _isInited)
            return;

        _isInited = true;
        _settingsManager.OnShowConsoleChanged += OnConsoleConditionChanged;
        _cheatingService.AdminEnabledChanged += OnConsoleConditionChanged;
        Refresh();
    }

    private void OnDestroy()
    {
        if (!_isInited)
            return;

        _settingsManager.OnShowConsoleChanged -= OnConsoleConditionChanged;
        _cheatingService.AdminEnabledChanged -= OnConsoleConditionChanged;
    }

    private void OnConsoleConditionChanged(bool _) => Refresh();

    private void Refresh()
    {
        _consoleObject.SetActive(_settingsManager.IsShowConsole && _cheatingService.IsAdminEnabled);
    }
}
