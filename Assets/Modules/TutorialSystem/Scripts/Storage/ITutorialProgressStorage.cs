namespace Game.TutorialSystem
{
    /// <summary>
    /// Abstracts where tutorial completion progress is persisted (PlayerPrefs, a JSON file, a backend, ...).
    /// <see cref="TutorialManager"/> only ever talks to this interface, so the storage backend can be swapped
    /// without touching any tutorial flow logic.
    /// </summary>
    public interface ITutorialProgressStorage
    {
        /// <summary>True if the step with the given id has already been completed.</summary>
        bool IsStepCompleted(string stepId);

        /// <summary>Marks the step with the given id as completed and records it as the latest progress checkpoint.</summary>
        void MarkStepCompleted(string stepId);

        /// <summary>Clears the recorded completion of the step with the given id, so it is treated as pending again.
        /// Used when the flow returns to an earlier revertible step whose condition was undone.</summary>
        void MarkStepIncomplete(string stepId);

        /// <summary>Id of the last step that had progress recorded via <see cref="MarkStepCompleted"/>, or null/empty if none.</summary>
        string GetLastActiveStepId();

        /// <summary>Persists the current in-memory progress to the backing store.</summary>
        void Save();

        /// <summary>Loads progress from the backing store into memory.</summary>
        void Load();
    }
}
