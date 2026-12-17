using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Ads.Tests
{
    /// <summary>
    /// Every ad switched off through the <see cref="IAdsDisableSource"/> — the adblock of the game's admin panel: what it
    /// stops, what it answers instead, and that nothing of it outlives the switch.
    /// </summary>
    [TestFixture]
    internal sealed class AdsDisabledTests : AdsServiceFixture
    {
        private FakeDisableSource _source;

        [SetUp]
        public void CreateSource()
        {
            _source = new FakeDisableSource();
        }

        [Test]
        public void WithoutASourceNothingIsSwitchedOff()
        {
            AdsManagerService ads = Create();
            ads.ShowBanner();
            ads.ShowInterstitial(Record);

            Assert.That(ads.IsBannerVisible, Is.True);
            Assert.That(Provider.InterstitialShows, Is.EqualTo(1));
        }

        [Test]
        public void AnInterstitialIsHeldBackAndTheNetworkIsNotAsked()
        {
            _source.Set(true);
            AdsManagerService ads = Create(disable: _source);

            Assert.That(ads.IsAdAvailable(AdType.Interstitial), Is.False);
            ads.ShowInterstitial(Record);

            Assert.That(Last.Status, Is.EqualTo(AdStatus.AdBlock));
            Assert.That(Provider.InterstitialShows, Is.EqualTo(0));
            Assert.That(ads.IsShowingFullscreenAd, Is.False);
        }

        [Test]
        public void AnInterstitialStartsNoCooldown()
        {
            _source.Set(true);
            AdsManagerService ads = Create(disable: _source);
            ads.ShowInterstitial(Record);

            _source.Set(false);

            Assert.That(ads.IsAdAvailable(AdType.Interstitial), Is.True);
        }

        [Test]
        public void ARewardedAdIsAnsweredAtOnceAsWatchedWithoutTheNetwork()
        {
            _source.Set(true);
            AdsManagerService ads = Create(disable: _source);

            ads.ShowRewarded(Record, "double_coins");

            Assert.That(Results.Count, Is.EqualTo(1), "the callback ran before the call returned");
            Assert.That(Last.Type, Is.EqualTo(AdType.Rewarded));
            Assert.That(Last.Status, Is.EqualTo(AdStatus.Completed));
            Assert.That(Last.IsSuccess, Is.True, "the reward is given");
            Assert.That(Last.Placement, Is.EqualTo("double_coins"));
            Assert.That(Last.Network, Is.EqualTo(AdResult.DisabledNetwork));
            Assert.That(Provider.RewardedShows, Is.EqualTo(0));
            Assert.That(ads.IsShowingFullscreenAd, Is.False);
        }

        [Test]
        public void ARewardedAdIsOfferedEvenWhenTheNetworkHasNone()
        {
            Provider.RewardedReady = false;
            _source.Set(true);
            AdsManagerService ads = Create(disable: _source);

            Assert.That(ads.IsAdAvailable(AdType.Rewarded), Is.True);

            ads.ShowRewarded(Record);
            Assert.That(Last.IsSuccess, Is.True);
        }

        [Test]
        public void ARewardedAdPausesNothingAndStartsNoCooldown()
        {
            _source.Set(true);
            AdsManagerService ads = Create(disable: _source);

            ads.ShowRewarded(Record);

            Assert.That(Pause.PauseCalls, Is.EqualTo(0));

            _source.Set(false);
            Assert.That(ads.IsAdAvailable(AdType.Interstitial), Is.True, "a rewarded ad that was not shown restarts nothing");
        }

        [Test]
        public void AnAnsweredRewardedAdIsAnnouncedWithTheDisabledNetwork()
        {
            _source.Set(true);
            AdsManagerService ads = Create(disable: _source);
            AdResult announced = default(AdResult);
            ads.FullscreenAdFinished += result => announced = result;

            ads.ShowRewarded(Record);

            Assert.That(announced.Network, Is.EqualTo(AdResult.DisabledNetwork));
            Assert.That(announced.IsSuccess, Is.True);
        }

        [Test]
        public void TheBannerGoesAtOnceAndComesBackWhenTheAdsAreSwitchedOn()
        {
            AdsManagerService ads = Create(disable: _source);
            ads.ShowBanner();
            Assert.That(ads.IsBannerVisible, Is.True);

            _source.Set(true);

            Assert.That(ads.IsBannerVisible, Is.False, "without waiting for the next refresh");
            Assert.That(Provider.BannerOnScreen, Is.False);
            Assert.That(ads.IsAdAvailable(AdType.Banner), Is.False);

            _source.Set(false);

            Assert.That(ads.IsBannerVisible, Is.True);
            Assert.That(Provider.BannerOnScreen, Is.True);
        }

        [Test]
        public void ABannerIsNotBroughtUpWhileTheAdsAreSwitchedOff()
        {
            _source.Set(true);
            AdsManagerService ads = Create(disable: _source);
            ads.ShowBanner();

            TickAfter(ads, 600);

            Assert.That(ads.IsBannerVisible, Is.False);
            Assert.That(Provider.BannerShows, Is.EqualTo(0));
        }

        [Test]
        public void ASourceThatForgetsToAnnounceIsHeardAtTheNextRefresh()
        {
            AdsManagerService ads = Create(disable: _source);
            ads.ShowBanner();

            _source.SetQuietly(true);
            Assert.That(ads.IsBannerVisible, Is.True);

            TickAfter(ads, 1);

            Assert.That(ads.IsBannerVisible, Is.False);
        }

        [Test]
        public void SwitchedOnAgainTheNetworkIsAskedAsBefore()
        {
            AdsManagerService ads = Create(disable: _source);
            _source.Set(true);
            _source.Set(false);

            ads.ShowRewarded(Record);
            Assert.That(Provider.RewardedShows, Is.EqualTo(1));
            Assert.That(Results, Is.Empty, "it is up on the network, not answered");

            Provider.Close(AdStatus.Completed);
            Assert.That(Last.Network, Is.EqualTo("fake"));
        }

        [Test]
        public void AnAdAlreadyUpStaysUpWhenTheAdsAreSwitchedOff()
        {
            AdsManagerService ads = Create(disable: _source);
            ads.ShowRewarded(Record);

            _source.Set(true);

            Assert.That(ads.IsShowingFullscreenAd, Is.True);
            Provider.Close(AdStatus.Completed);
            Assert.That(Last.Network, Is.EqualTo("fake"), "the ad that was shown answers as shown");
        }

        [Test]
        public void ItIsNotThePlayersAdBlock()
        {
            _source.Set(true);
            AdsManagerService ads = Create(disable: _source);

            Assert.That(ads.IsAdBlockActive, Is.False);
            Assert.That(ads.IsAdBlockPermanent, Is.False);
            Assert.That(Storage.GetInt(AdBlock.PermanentKey), Is.EqualTo(0), "nothing is saved");
        }

        [Test]
        public void ASourceThatFailsLeavesTheAdsOnAndIsReportedOnce()
        {
            AdsManagerService ads = Create(disable: _source);
            _source.Throw = true;

            LogAssert.Expect(LogType.Exception, new Regex("admin mode is not known yet"));
            Assert.That(ads.IsAdAvailable(AdType.Interstitial), Is.True);

            ads.ShowRewarded(Record);

            Assert.That(Provider.RewardedShows, Is.EqualTo(1), "no reward given for a source nobody can read");
            Assert.That(Results, Is.Empty, "it is up on the network, not answered");
        }

        [Test]
        public void DisposeLetsGoOfTheSource()
        {
            AdsManagerService ads = Create(disable: _source);
            Assert.That(_source.Subscribers, Is.EqualTo(1));

            ads.Dispose();

            Assert.That(_source.Subscribers, Is.Zero);
        }
    }
}
