using Game.Cheating;
using TMPro;
using UnityEngine;
using Zenject;

/// <summary>
/// The frame rate in a corner of the screen, for checking how the game runs on a device. Shown while "FPS counter" is on
/// in the settings — and only while the admin mode is on: the toggle is an admin one, and turning the admin mode off
/// hides a counter left on. Shows the average over <see cref="_updateInterval"/>, so the number is readable, coloured
/// by how good it is.
/// </summary>
public class FpsCounterUI : MonoBehaviour
{
    [Inject] private SettingsManager _settingsManager;
    [Inject] private ICheatingService _cheatingService;

    [Tooltip("Shown and hidden. A child, not this object: this one keeps following the settings while it is hidden.")]
    [SerializeField] private GameObject _view;

    [SerializeField] private TMP_Text _label;

    [Tooltip("How often the number changes, in seconds (real time: a paused game is counted too).")]
    [SerializeField, Min(0.05f)] private float _updateInterval = 0.5f;

    [Header("Colours")]
    [Tooltip("This many frames a second and more is good.")]
    [SerializeField, Min(0)] private int _goodFps = 50;

    [Tooltip("This many and more, up to Good Fps, is playable; less is bad.")]
    [SerializeField, Min(0)] private int _playableFps = 30;

    [SerializeField] private Color _goodColor = new Color(0.40f, 0.85f, 0.45f);
    [SerializeField] private Color _playableColor = new Color(1f, 0.80f, 0.30f);
    [SerializeField] private Color _badColor = new Color(0.95f, 0.35f, 0.35f);

    private int _frames;
    private float _elapsed;
    private bool _isInited;

    private void Start()
    {
        if (_settingsManager == null || _cheatingService == null)
        {
            Debug.LogError($"[FpsCounterUI] {name} was not injected, so the counter never shows. " +
                           "Put it in a scene with a SceneContext.", this);
            _view.SetActive(false);
            return;
        }

        _isInited = true;

        // Both live in the project context and outlive this scene: OnDestroy lets go of them.
        _settingsManager.OnFpsCounterChanged += OnShowConditionChanged;
        _cheatingService.AdminEnabledChanged += OnShowConditionChanged;
        Refresh();
    }

    private void OnDestroy()
    {
        if (!_isInited)
            return;

        _settingsManager.OnFpsCounterChanged -= OnShowConditionChanged;
        _cheatingService.AdminEnabledChanged -= OnShowConditionChanged;
    }

    private void Update()
    {
        if (!_view.activeSelf)
            return;

        _frames++;
        _elapsed += Time.unscaledDeltaTime;
        if (_elapsed < _updateInterval)
            return;

        Show(_frames / _elapsed);
        _frames = 0;
        _elapsed = 0f;
    }

    private void OnShowConditionChanged(bool _) => Refresh();

    private void Refresh()
    {
        bool isShown = _settingsManager.IsFpsCounterEnabled && _cheatingService.IsAdminEnabled;
        if (isShown == _view.activeSelf)
            return;

        _view.SetActive(isShown);
        if (!isShown)
            return;

        // The frames counted before it was hidden are long gone: start over, and show no number until there is one.
        _frames = 0;
        _elapsed = 0f;
        _label.text = "-- FPS";
        _label.color = _goodColor;
    }

    private void Show(float fps)
    {
        _label.SetText("{0:0} FPS", fps);
        _label.color = fps >= _goodFps ? _goodColor
            : fps >= _playableFps ? _playableColor
            : _badColor;
    }
}
