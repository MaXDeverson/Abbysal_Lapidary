using UnityEngine;
using Zenject;

namespace Game.GameResources
{
    /// <summary>
    /// Binds <see cref="IGameResources"/> and its config. Belongs in the project context, after the
    /// <c>SaveManager</c> binding and the registration of <see cref="GameResourcesData"/>:
    /// <c>GameResourcesInstaller.Install(Container, config);</c>
    /// </summary>
    public sealed class GameResourcesInstaller : Installer<GameResourcesConfig, GameResourcesInstaller>
    {
        private readonly GameResourcesConfig _config;

        public GameResourcesInstaller(GameResourcesConfig config)
        {
            _config = config;
        }

        public override void InstallBindings()
        {
            GameResourcesConfig config = _config;
            if (config == null)
            {
                // Zenject cannot take a null argument, and the game should still boot: it has no resources then.
                Debug.LogError($"[GameResources] {nameof(GameResourcesInstaller)} has no config.");
                config = ScriptableObject.CreateInstance<GameResourcesConfig>();
            }

            Container.Bind<GameResourcesConfig>().FromInstance(config).AsSingle();
            Container.BindInterfacesAndSelfTo<GameResourcesService>().AsSingle();
            Container.BindInterfacesTo<GameResourcesAutoSave>().AsSingle().NonLazy();
        }
    }
}
