namespace Game.TutorialSystem
{
    /// <summary>
    /// Resolves a designer-facing string id into a scene entity, so that actions/tasks (plain C# classes) never hold
    /// a direct reference to a scene object. Unlike <see cref="ITutorialSceneRegistry"/>, which maps ids to UI
    /// <c>RectTransform</c>s for highlights, this one maps ids to gameplay entities and hands them back as a
    /// capability interface (a spawner interface, …) rather than as a concrete component type.
    /// </summary>
    public interface ITutorialEntityRegistry
    {
        /// <summary>Registers (or overwrites) an entity under its own <see cref="ITutorialEntity.TutorialId"/>. Entities with an empty id are ignored.</summary>
        void Register(ITutorialEntity entity);

        /// <summary>Removes the entity's mapping, e.g. when it is destroyed. Ignores entities that are no longer the ones registered under their id.</summary>
        void Unregister(ITutorialEntity entity);

        /// <summary>Resolves <paramref name="id"/> to an entity implementing <typeparamref name="T"/>, throwing if it is not registered or does not implement it.</summary>
        T Resolve<T>(string id) where T : class;

        /// <summary>Attempts to resolve <paramref name="id"/> to an entity implementing <typeparamref name="T"/> without throwing.</summary>
        bool TryResolve<T>(string id, out T entity) where T : class;
    }
}
