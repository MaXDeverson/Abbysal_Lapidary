using System;
using Game.Ads;
using Game.Cheating;

/// <summary>
/// Tells the ads module to use the stub ad network while the admin mode is on: testing the game never touches real ads,
/// which could get the AdMob account suspended and would count in its statistics.
/// </summary>
public class AdminAdsStubSource : IAdsStubSource, IDisposable
{
    private readonly ICheatingService _cheating;

    public AdminAdsStubSource(ICheatingService cheating)
    {
        _cheating = cheating;
        _cheating.AdminEnabledChanged += OnAdminEnabledChanged;
    }

    public event Action Changed;

    public bool UseStub => _cheating.IsAdminEnabled;

    public void Dispose()
    {
        _cheating.AdminEnabledChanged -= OnAdminEnabledChanged;
    }

    private void OnAdminEnabledChanged(bool isAdminEnabled)
    {
        Changed?.Invoke();
    }
}
