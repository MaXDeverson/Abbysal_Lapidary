using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Ads.Tests
{
    /// <summary>The revenue and the banner impressions the network reports, passed on with the placement filled in.</summary>
    [TestFixture]
    internal sealed class AdRevenueTests : AdsServiceFixture
    {
        [Test]
        public void TheRevenueOfAFullscreenAdGoesToItsPlacement()
        {
            AdsManagerService ads = Create();
            List<AdRevenue> paid = Listen(ads);

            ads.ShowRewarded(Record, "boost_knife");
            Provider.Pay(AdType.Rewarded, 12500);

            Assert.That(paid.Count, Is.EqualTo(1));
            Assert.That(paid[0].Type, Is.EqualTo(AdType.Rewarded));
            Assert.That(paid[0].Placement, Is.EqualTo("boost_knife"));
            Assert.That(paid[0].Network, Is.EqualTo("fake"), "the network in use, when the provider names none");
            Assert.That(paid[0].ValueMicros, Is.EqualTo(12500));
            Assert.That(paid[0].Value, Is.EqualTo(0.0125).Within(1e-12));
            Assert.That(paid[0].CurrencyCode, Is.EqualTo("USD"));
            Assert.That(paid[0].Precision, Is.EqualTo(AdRevenuePrecision.Precise));
        }

        [Test]
        public void RevenueReportedAfterTheAdClosedStillGoesToItsPlacement()
        {
            AdsManagerService ads = Create();
            List<AdRevenue> paid = Listen(ads);

            ads.ShowRewarded(Record, "boost_knife");
            Provider.Close(AdStatus.Completed);
            Provider.Pay(AdType.Rewarded, 100);

            Assert.That(paid[0].Placement, Is.EqualTo("boost_knife"));
        }

        [Test]
        public void EachTypeKeepsThePlacementOfItsOwnLastAd()
        {
            AdsManagerService ads = Create();
            List<AdRevenue> paid = Listen(ads);

            ads.ShowLoadingAd(Record, "loading_ad");
            Provider.Close(AdStatus.Completed);
            ads.ShowRewarded(Record, "reward_item");
            Provider.Close(AdStatus.Completed);
            ads.ShowRewarded(Record, "boost_move_speed");
            Provider.Close(AdStatus.Completed);

            Provider.Pay(AdType.LoadingAd, 1);
            Provider.Pay(AdType.Rewarded, 2);

            Assert.That(paid[0].Placement, Is.EqualTo("loading_ad"));
            Assert.That(paid[1].Placement, Is.EqualTo("boost_move_speed"));
        }

        [Test]
        public void TheBannersRevenueGoesToTheBannerPlacement()
        {
            AdsManagerService ads = Create();
            List<AdRevenue> paid = Listen(ads);

            ads.ShowBanner();
            Provider.Pay(AdType.Banner, 300, AdRevenuePrecision.Estimated);

            Assert.That(paid[0].Type, Is.EqualTo(AdType.Banner));
            Assert.That(paid[0].Placement, Is.EqualTo("banner"));
            Assert.That(paid[0].Precision, Is.EqualTo(AdRevenuePrecision.Estimated));
        }

        [Test]
        public void RevenueOfATypeNeverShownGoesToTheNameOfTheType()
        {
            AdsManagerService ads = Create();
            List<AdRevenue> paid = Listen(ads);

            Provider.Pay(AdType.Interstitial, 1);
            Provider.Pay(AdType.LoadingAd, 1);

            Assert.That(paid[0].Placement, Is.EqualTo("interstitial"));
            Assert.That(paid[1].Placement, Is.EqualTo("loading_ad"));
        }

        [Test]
        public void TheNetworkTheProviderNamesIsKept()
        {
            AdsManagerService ads = Create();
            List<AdRevenue> paid = Listen(ads);

            Provider.Pay(AdType.Banner, 1, network: "admob");

            Assert.That(paid[0].Network, Is.EqualTo("admob"));
        }

        [Test]
        public void EveryBannerImpressionIsAnnounced()
        {
            AdsManagerService ads = Create();
            List<AdResult> impressions = new List<AdResult>();
            ads.BannerImpression += impressions.Add;

            ads.ShowBanner();
            Provider.RecordBannerImpression();
            Provider.RecordBannerImpression();

            Assert.That(impressions.Count, Is.EqualTo(2), "the first ad and a refresh");
            Assert.That(impressions[0].Type, Is.EqualTo(AdType.Banner));
            Assert.That(impressions[0].Status, Is.EqualTo(AdStatus.Completed));
            Assert.That(impressions[0].Placement, Is.EqualTo("banner"));
            Assert.That(impressions[0].Network, Is.EqualTo("fake"));
        }

        [Test]
        public void NothingIsAnnouncedOnceDisposed()
        {
            AdsManagerService ads = Create();
            List<AdRevenue> paid = Listen(ads);
            Assert.That(Provider.AdPaidSubscribers, Is.EqualTo(1));

            ads.Dispose();
            Provider.Pay(AdType.Rewarded, 1);

            Assert.That(paid, Is.Empty);
            Assert.That(Provider.AdPaidSubscribers, Is.EqualTo(0));
        }

        [Test]
        public void ListeningStartsBeforeTheProviderDoes()
        {
            FakeConsentSource consent = new FakeConsentSource();
            AdsManagerService ads = Create(consent: consent);

            Assert.That(Provider.InitializeCalls, Is.EqualTo(0), "waits for the privacy choices");
            Assert.That(Provider.AdPaidSubscribers, Is.EqualTo(1));
        }

        private static List<AdRevenue> Listen(AdsManagerService ads)
        {
            List<AdRevenue> paid = new List<AdRevenue>();
            ads.AdRevenuePaid += paid.Add;
            return paid;
        }
    }
}
