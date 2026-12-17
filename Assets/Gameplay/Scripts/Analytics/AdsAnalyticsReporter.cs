using System;
using Game.Ads;
using Game.Analytics;
using UnityEngine;
using Zenject;
using AdsAdType = Game.Ads.AdType;
using AnalyticsAdType = Game.Analytics.AdType;

/// <summary>
/// Reports the ads to analytics. Every full screen ad that was on screen, every reward earned from one and every one the
/// network could not show, and every impression of the banner, go out as ad events on <c>&lt;type&gt;:&lt;placement&gt;</c>:
/// <c>Rewarded:boost_knife</c>, <c>AppOpen:loading_ad</c>, <c>Banner:banner</c>. What each impression earned goes out
/// as the design event <c>AdRevenue:&lt;type&gt;:&lt;placement&gt;</c>, worth its revenue in US dollars.
/// </summary>
/// <remarks>
/// <para>
/// The ads module knows nothing of analytics; this is the game's side of it. An ad the manager's rules held back — the
/// ad block, the level, the cooldown, another ad on screen — never reached a network and is not reported: counting it
/// as a failed show would make the fill rate the rules'. The same goes for a rewarded ad the admin adblock answered as
/// watched.
/// </para>
/// <para>
/// GameAnalytics has no revenue of its own for AdMob impressions (its impression events cover MAX, LevelPlay and Aequus
/// only), and its business event takes whole cents, while one impression earns a fraction of a cent. So the revenue is
/// a design event whose value is the amount: summed by placement, type or as a whole on <c>AdRevenue</c> in Explore. The
/// network, the precision, the currency and the amount in micros travel as custom fields. AdMob reports this revenue in
/// USD only; an amount in any other currency is kept apart under <c>AdRevenue_&lt;code&gt;</c> rather than added to
/// dollars.
/// </para>
/// </remarks>
public sealed class AdsAnalyticsReporter : IInitializable, IDisposable
{
    private const string AdShow = "ad_show";
    private const string AdReward = "ad_reward";
    private const string AdShowFail = "ad_show_fail";
    private const string AdRevenueEvent = "ad_revenue";

    /// <summary>The first hierarchy segment of every revenue event.</summary>
    internal const string RevenueSegment = "AdRevenue";

    /// <summary>The currency the revenue events add up in.</summary>
    internal const string RevenueCurrency = "USD";

    private readonly IAdsManagerService _ads;
    private readonly IAnalytics _analytics;
    private bool _otherCurrencyReported;

    public AdsAnalyticsReporter(IAdsManagerService ads, IAnalytics analytics)
    {
        _ads = ads;
        _analytics = analytics;
    }

    public void Initialize()
    {
        _ads.FullscreenAdFinished += OnFullscreenAdFinished;
        _ads.BannerImpression += OnBannerImpression;
        _ads.AdRevenuePaid += OnAdRevenuePaid;
    }

    public void Dispose()
    {
        _ads.FullscreenAdFinished -= OnFullscreenAdFinished;
        _ads.BannerImpression -= OnBannerImpression;
        _ads.AdRevenuePaid -= OnAdRevenuePaid;
    }

    private void OnFullscreenAdFinished(AdResult result)
    {
        // A rewarded ad the admin adblock answered as watched was never on screen: not a show, not a reward earned.
        if (result.Network == AdResult.DisabledNetwork)
            return;

        AnalyticsAdType type = ToAnalyticsType(result.Type);

        switch (result.Status)
        {
            case AdStatus.Completed:
            case AdStatus.Cancelled:
                _analytics.Track(AnalyticsEvent.Ad(AdShow, AdAction.Show, type, result.Placement, result.Network));

                if (type == AnalyticsAdType.Rewarded && result.IsSuccess)
                {
                    _analytics.Track(AnalyticsEvent.Ad(
                        AdReward, AdAction.RewardReceived, type, result.Placement, result.Network));
                }

                break;

            case AdStatus.NotReady:
            case AdStatus.Failed:
                _analytics.Track(AnalyticsEvent
                    .Ad(AdShowFail, AdAction.FailedShow, type, result.Placement, result.Network)
                    .WithFailureReason(result.Status == AdStatus.NotReady ? AdFailureReason.NoFill : AdFailureReason.Unknown));
                break;
        }
    }

    private void OnBannerImpression(AdResult result)
    {
        _analytics.Track(AnalyticsEvent.Ad(AdShow, AdAction.Show, AnalyticsAdType.Banner, result.Placement, result.Network));
    }

    private void OnAdRevenuePaid(AdRevenue revenue)
    {
        string root = RevenueSegment;
        if (!string.Equals(revenue.CurrencyCode, RevenueCurrency, StringComparison.OrdinalIgnoreCase))
        {
            root = RevenueSegment + "_" + AnalyticsEventValidator.SanitizeSegment(revenue.CurrencyCode);
            if (!_otherCurrencyReported)
            {
                _otherCurrencyReported = true;
                Debug.LogWarning("[Analytics] Ad revenue came in " + revenue.CurrencyCode + " rather than " +
                                 RevenueCurrency + "; it goes to " + root + ", apart from the dollars.");
            }
        }

        _analytics.Track(AnalyticsEvent
            .Design(
                AdRevenueEvent,
                root,
                ToAnalyticsType(revenue.Type).ToString(),
                AnalyticsEventValidator.SanitizeSegment(revenue.Placement))
            .WithValue(revenue.Value)
            .With("network", revenue.Network ?? "unknown")
            .With("precision", ToFieldValue(revenue.Precision))
            .With("currency", revenue.CurrencyCode ?? "unknown")
            .With("value_micros", revenue.ValueMicros));
    }

    /// <summary>
    /// The ads module's type as GameAnalytics names it: the loading ad is AdMob's app open ad.
    /// </summary>
    private static AnalyticsAdType ToAnalyticsType(AdsAdType type)
    {
        switch (type)
        {
            case AdsAdType.Rewarded:
                return AnalyticsAdType.Rewarded;
            case AdsAdType.LoadingAd:
                return AnalyticsAdType.AppOpen;
            case AdsAdType.Banner:
                return AnalyticsAdType.Banner;
            default:
                return AnalyticsAdType.Interstitial;
        }
    }

    private static string ToFieldValue(AdRevenuePrecision precision)
    {
        switch (precision)
        {
            case AdRevenuePrecision.Estimated:
                return "estimated";
            case AdRevenuePrecision.PublisherProvided:
                return "publisher_provided";
            case AdRevenuePrecision.Precise:
                return "precise";
            default:
                return "unknown";
        }
    }
}
