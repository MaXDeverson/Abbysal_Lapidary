using Game.Audio;

namespace Game.TutorialSystem
{
    /// <summary>Plain composition of the facades exposed to tutorial units. Built once by DI and reused for the session.</summary>
    public sealed class TutorialContext : ITutorialContext
    {
        public ITutorialUIFacade UI { get; }
        public ITutorialSceneRegistry Scene { get; }
        public ITutorialEntityRegistry Entities { get; }
        public IAudioService Audio { get; }
        public TutorialObjectGroupManager ObjectGroups { get; private set; }

        public TutorialContext(ITutorialUIFacade ui, ITutorialSceneRegistry scene, ITutorialEntityRegistry entities,
            IAudioService audio)
        {
            UI = ui;
            Scene = scene;
            Entities = entities;
            Audio = audio;
        }

        public void RegisterObjectGroups(TutorialObjectGroupManager objectGroups) => ObjectGroups = objectGroups;
    }
}
