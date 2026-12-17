using Cysharp.Threading.Tasks;
using Game.Ads;
using Game.Privacy;
using Game.SaveSystem;
using UnityEngine;
using Zenject;

public class GameBoot : MonoBehaviour
{
    [Inject] private SceneLoader _sceneLoader;
    [Inject] private BootStrapRunner _bootStrap;
    [Inject] private IPrivacyService _privacy;
    [Inject] private LaunchAnalyticsReporter _launchAnalytics;
    [Inject] private IAdsManagerService _ads;

    /// <summary>
    /// Every service that reads a save starts here, in order (<see cref="IBootStrapService"/>): the files of the device
    /// can be read at once. In Awake, before the services of the project context start (its kernel runs at -9998, in
    /// Start), so they find their data loaded, as in a scene played without Boot.
    /// </summary>
    /// <remarks>
    /// A step the saves have to wait for (a platform SDK that starts asynchronously) moves this call into
    /// <see cref="RunBoot"/>, after that step. The services then start on their defaults and hear about the load from
    /// their change events.
    /// </remarks>
    private void Awake()
    {
        _bootStrap.Run();
    }

    private void Start()
    {
        Initialize();
    }
    public void Initialize()
    {
        InitProjectAdjustments();
        RunBoot().Forget();
    }

    private void InitProjectAdjustments()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 120;
    }
    async UniTask RunBoot()
    {
        // Before anything is collected: the consent platform shows its form where the law requires one (the EEA, the
        // UK, Switzerland) and nothing anywhere else. Ads and analytics wait for its answer.
        await GatherConsent();

        _launchAnalytics.ReportLaunch();

        // After the consent: the ad network starts only once the player's privacy choices allow it.
        await ShowLoadingAd();

        _sceneLoader.LoadScene(SceneLoader.SceneType.GameplayScene);
    }

    /// <summary>
    /// Answered when the consent platform is done, has failed or has timed out: boot never hangs on it. The timeout
    /// waits while the player reads the form.
    /// </summary>
    private UniTask GatherConsent()
    {
        var completion = new UniTaskCompletionSource();
        _privacy.GatherConsent(() => completion.TrySetResult());
        return completion.Task;
    }

    /// <summary>
    /// The loading ad (an app open ad), from the level in AdsConfig (Loading Ad From Level) on. Answered at once below
    /// that level or with an ad block; otherwise when the ad closes, or after Loading Ad Max Wait seconds when the
    /// network has none loaded by then: the game goes on either way.
    /// </summary>
    private UniTask ShowLoadingAd()
    {
        var completion = new UniTaskCompletionSource();
        _ads.ShowLoadingAd(_ => completion.TrySetResult(), "loading_ad");
        return completion.Task;
    }
}
