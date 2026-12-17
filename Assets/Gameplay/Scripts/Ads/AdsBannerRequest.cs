using Game.Ads;
using Zenject;

/// <summary>
/// Asks for the banner as the game boots. The ads manager holds it back until the player's level and its delay allow it
/// (<c>AdsConfig</c>: Banner From Level, Banner Delay, Banner Without Delay From Level), the privacy choices allow ads
/// and there is no ad block, then brings it up on its own.
/// </summary>
public class AdsBannerRequest : IInitializable
{
    private readonly IAdsManagerService _ads;

    public AdsBannerRequest(IAdsManagerService ads)
    {
        _ads = ads;
    }

    public void Initialize()
    {
        _ads.ShowBanner();
    }
}
