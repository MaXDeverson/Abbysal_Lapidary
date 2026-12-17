using Game.Audio;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Narrow facade-context handed to actions/tasks/steps at Play/Stop time. This is the only way tutorial
    /// units are allowed to reach the scene — they never hold direct references to scene objects.
    /// Keep this interface small; add a new facade only once a concrete action/task needs one, rather than
    /// growing it into a god object.
    /// </summary>
    public interface ITutorialContext
    {
        ITutorialUIFacade UI { get; }
        ITutorialSceneRegistry Scene { get; }

        /// <summary>Resolves ids to gameplay entities (see <see cref="ITutorialEntity"/>) a step has to reach.</summary>
        ITutorialEntityRegistry Entities { get; }

        /// <summary>Plays sound cues for units that need one — e.g. <see cref="TutorialTask"/>'s completion chime.</summary>
        IAudioService Audio { get; }

        /// <summary>
        /// Resolves ids to lists of scene objects, used to toggle groups of objects on/off by id. Null in a scene
        /// with no <see cref="TutorialObjectGroupManager"/> — the actions then do nothing.
        /// </summary>
        TutorialObjectGroupManager ObjectGroups { get; }

        /// <summary>Called by <see cref="TutorialObjectGroupManager"/> itself once injected, so the context never needs a scene lookup for it.</summary>
        void RegisterObjectGroups(TutorialObjectGroupManager objectGroups);
    }
}
