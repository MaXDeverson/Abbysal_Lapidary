using Game.Audio;
using UnityEngine;
using Zenject;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Wires the tutorial system's scene-side facades into Zenject. Place one instance in any scene that hosts a
    /// tutorial, assign the scene's <see cref="TutorialSceneRegistry"/> and <see cref="TutorialUGUIFacade"/>.
    /// This is the only place that knows about the concrete facade implementations; everything else in the
    /// tutorial system depends on the interfaces only.
    /// </summary>
    public class TutorialInstaller : MonoInstaller
    {
        [SerializeField] private TutorialSceneRegistry _sceneRegistry;
        [SerializeField] private TutorialUGUIFacade _uiFacade;

        public override void InstallBindings()
        {
            Container.Bind<ITutorialSceneRegistry>().FromInstance(_sceneRegistry).AsSingle();
            Container.Bind<ITutorialUIFacade>().FromInstance(_uiFacade).AsSingle();
            // Not a scene object: scene entities register themselves into it by id, so there is nothing to assign here.
            Container.Bind<ITutorialEntityRegistry>().To<TutorialEntityRegistry>().AsSingle();
            // Built lazily (FromMethod runs at resolve time) so IAudioService can come from the project context
            // no matter which installer runs first. Audio is optional: without it tasks complete silently.
            Container.Bind<ITutorialContext>()
                .FromMethod(ctx => new TutorialContext(_uiFacade, _sceneRegistry,
                    ctx.Container.Resolve<ITutorialEntityRegistry>(),
                    ctx.Container.TryResolve<IAudioService>()))
                .AsSingle();
            // A game that keeps the progress in its own saves binds the storage in a parent context (the project
            // context); a binding here would shadow it. PlayerPrefs only when nobody has.
            if (!Container.HasBinding<ITutorialProgressStorage>())
                Container.Bind<ITutorialProgressStorage>().To<PlayerPrefsTutorialStorage>().AsSingle();
        }
    }
}
