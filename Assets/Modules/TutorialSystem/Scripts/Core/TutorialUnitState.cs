namespace Game.TutorialSystem
{
    /// <summary>Lifecycle state of a single <see cref="ITutorialUnit"/> (an action or a task).</summary>
    public enum TutorialUnitState
    {
        NotStarted,
        Active,
        Completed
    }
}
