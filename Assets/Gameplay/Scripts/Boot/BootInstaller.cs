using Game.Ads;
using Game.GameResources;
using Game.Orientation;
using Game.SaveSystem;
using UnityEngine;
using Zenject;

public class BootInstaller : MonoInstaller
{
    [SerializeField] private ConsoleManager _consoleManager;
    [SerializeField] private ConfigsContainer _configsContainer;

    private SceneLoader _sceneLoader;
    private SaveManager _saveManager;
    private SettingsManager _settingsManager;

    private bool _isLogMode = false;

    public override void InstallBindings()
    {
        Log("Install bindings start");

        IDataSerializer serializer = new JsonUtilitySerializer();
        // Picks where the saves live at boot (GameSaveStorage.BootInitialize): nothing reads or writes a save before.
        var storage = new GameSaveStorage();

        _sceneLoader = new SceneLoader();

        _saveManager = new SaveManager(serializer, storage);
        GameSaveKeys.Register(_saveManager);

        // Loaded at boot with the other boot services: until then every setting reads as its default.
        _settingsManager = new SettingsManager(_saveManager);

        // The services that read their saves at boot (IBootStrapService), started by GameBoot in this order: where the
        // saves live first, then each one before those that read it as they start. A scene played in the editor without
        // Boot gets them as soon as the project context is built. A new service that reads a save implements
        // IBootStrapService and gets its order here.
        Container.BindInterfacesAndSelfTo<BootStrapRunner>().AsSingle().NonLazy();
        Container.Bind<IBootStrapService>().FromInstance(storage);
        Container.BindBootStrapOrder<GameSaveStorage>(0);
        Container.BindBootStrapOrder<SettingsManager>(10);
        Container.BindBootStrapOrder<GameResourcesService>(20);

        Container.Bind<SceneLoader>().FromInstance(_sceneLoader).AsSingle().NonLazy();
        Container.Bind<SaveManager>().FromInstance(_saveManager).AsSingle().NonLazy();
        Container.BindInterfacesAndSelfTo<SettingsManager>().FromInstance(_settingsManager).AsSingle().NonLazy();
        Container.Bind<ConsoleManager>().FromInstance(_consoleManager).AsSingle().NonLazy();

        // The volumes of the settings go to the mixer of the audio service (AudioSystemInstaller, on a child of the project
        // context). Late: the service sets the config's default volumes as it starts, and these must land over them.
        Container.BindInterfacesTo<SoundSettingsApplier>().AsSingle();
        Container.BindInitializableExecutionOrder<SoundSettingsApplier>(100);

        // Which way the screen is turned: the windows with two layouts follow it (OrientationModule).
        OrientationInstaller.Install(Container);

        // The player's resources (GameResourcesModule): what they are is in the GameResourcesConfig.
        GameResourcesInstaller.Install(Container, _configsContainer.GameResources);

        // The tutorial's steps done (TutorialSystem, whose installer sits in the gameplay scene), kept in the saves.
        Container.Bind<Game.TutorialSystem.ITutorialProgressStorage>().To<SaveManagerTutorialStorage>().AsSingle();

        // Ads (AdsManagerModule, whose installer sits on the Ads child of the project context, AdMob behind it).
        // The ad network starts only once the player's privacy choices allow ads (PrivacyModule).
        Container.Bind<IAdsConsentSource>().To<PrivacyAdsConsentSource>().AsSingle();
        // While the admin mode is on the stub stands in for the real ad network (CheatingModule).
        Container.BindInterfacesTo<AdminAdsStubSource>().AsSingle();
        // The adblock of the admin panel.
        Container.BindInterfacesTo<AdminAdsDisableSource>().AsSingle();
        // The levels in the AdsConfig are counted by it: a game puts its own level there.
        Container.Bind<IAdsLevelSource>().To<GameAdsLevelSource>().AsSingle();
        // The banner is asked for at once; the ads manager brings it up when the AdsConfig allows it.
        Container.BindInterfacesTo<AdsBannerRequest>().AsSingle();

        // Analytics collect nothing before the consent platform has answered, and nothing where the player refused.
        // Before the analytics sinks attach (-100): the answer saved by the analytics module from the last launch must
        // not start GameAnalytics when the consent platform no longer agrees with it.
        Container.BindInterfacesTo<PrivacyAnalyticsConsent>().AsSingle();
        Container.BindInitializableExecutionOrder<PrivacyAnalyticsConsent>(-200);
        // Analytics (AnalyticsModule, GameAnalytics behind it): what became of every ad, and every launch.
        Container.BindInterfacesTo<AdsAnalyticsReporter>().AsSingle();
        Container.Bind<LaunchAnalyticsReporter>().AsSingle();

        Log("Install bindings completed");
    }

    private void Log(string message)
    {
        if(_isLogMode) Debug.Log("[BootInstaller] " + message);
    }
}
