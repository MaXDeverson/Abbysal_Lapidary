namespace Game.TutorialSystem
{
    /// <summary>
    /// Anything in the scene the tutorial is allowed to reach by a designer-facing string id — a cube factory, a
    /// door, a turret. The interface deliberately carries the id only: what an entity can actually <b>do</b> is
    /// described by narrow capability interfaces it implements alongside this one (e.g. a spawner interface), which
    /// actions/tasks ask for through <see cref="ITutorialEntityRegistry.Resolve{T}"/>. That way the tutorial module
    /// never references a concrete gameplay class.
    /// </summary>
    public interface ITutorialEntity
    {
        /// <summary>Id this entity is registered under, as typed into a tutorial config. Empty means "not exposed to the tutorial".</summary>
        string TutorialId { get; }
    }
}
