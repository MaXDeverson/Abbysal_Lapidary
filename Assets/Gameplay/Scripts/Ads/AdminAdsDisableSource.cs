using System;
using Game.Ads;
using Game.Cheating;

/// <summary>
/// The adblock of the admin panel: tells the ads module to switch every ad off — banners, interstitials and rewarded
/// ads, which are answered as watched — while "Adblock" is on in the settings <b>and</b> the admin mode is on.
/// </summary>
/// <remarks>
/// The admin mode is part of the condition on purpose. A rewarded ad answered without being watched is a free reward, so
/// a switch left on in the save, or put there by editing it, must do nothing on a device the admin mode is not
/// available on, and turning the admin mode off brings the ads back.
/// </remarks>
public class AdminAdsDisableSource : IAdsDisableSource, IDisposable
{
    private readonly ICheatingService _cheating;
    private readonly SettingsManager _settings;

    public AdminAdsDisableSource(ICheatingService cheating, SettingsManager settings)
    {
        _cheating = cheating;
        _settings = settings;

        _cheating.AdminEnabledChanged += OnChanged;
        _settings.OnAdsDisabledChanged += OnChanged;
    }

    public event Action Changed;

    public bool AdsDisabled => _cheating.IsAdminEnabled && _settings.IsAdsDisabled;

    public void Dispose()
    {
        _cheating.AdminEnabledChanged -= OnChanged;
        _settings.OnAdsDisabledChanged -= OnChanged;
    }

    private void OnChanged(bool value)
    {
        Changed?.Invoke();
    }
}
