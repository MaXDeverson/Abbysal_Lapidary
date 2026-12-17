using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Resolves a designer-facing string id into a real scene object, so that actions/tasks (plain C# classes)
    /// never hold a direct reference to a scene object.
    /// </summary>
    public interface ITutorialSceneRegistry
    {
        /// <summary>Resolves <paramref name="id"/> to its target, throwing if it is not registered.</summary>
        RectTransform Resolve(string id);

        /// <summary>Attempts to resolve <paramref name="id"/> to its target without throwing.</summary>
        bool TryResolve(string id, out RectTransform target);

        /// <summary>Registers (or overwrites) a mapping, e.g. for dynamically spawned UI elements.</summary>
        void Register(string id, RectTransform target);

        /// <summary>Removes a mapping, e.g. when its target is destroyed.</summary>
        void Unregister(string id);
    }
}
