using System.Collections.Generic;
using Game.SaveSystem;
using Game.TutorialSystem;

/// <summary>
/// Keeps the tutorial's progress in the game's save files (<see cref="TutorialProgressData"/>), with everything else the
/// player has, instead of the PlayerPrefs the tutorial system falls back to: encrypted like the rest. Bound in the project context
/// (<see cref="BootInstaller"/>);
/// <see cref="TutorialInstaller"/> then binds no storage of its own.
/// </summary>
/// <remarks>
/// <see cref="TutorialManager"/> marks a step and calls <see cref="Save"/> once the step's completion is committed, so a
/// step is written the moment it is done: a whole tutorial is only a handful of them.
/// </remarks>
public sealed class SaveManagerTutorialStorage : ITutorialProgressStorage
{
    private readonly SaveManager _saveManager;
    private TutorialProgressData _data;

    public SaveManagerTutorialStorage(SaveManager saveManager)
    {
        _saveManager = saveManager;
    }

    // Read on first use, not as the project context is built: the saves cannot be read before the boot.
    private TutorialProgressData Data => _data ??= Read();

    public bool IsStepCompleted(string stepId)
    {
        return Data.CompletedSteps.Contains(stepId);
    }

    public void MarkStepCompleted(string stepId)
    {
        if (!Data.CompletedSteps.Contains(stepId))
            Data.CompletedSteps.Add(stepId);

        Data.LastActiveStep = stepId;
    }

    public void MarkStepIncomplete(string stepId)
    {
        Data.CompletedSteps.Remove(stepId);

        if (Data.LastActiveStep == stepId)
            Data.LastActiveStep = string.Empty;
    }

    public string GetLastActiveStepId()
    {
        return Data.LastActiveStep;
    }

    public void Save()
    {
        _saveManager.Save(Data);
    }

    public void Load()
    {
        _data = Read();
    }

    private TutorialProgressData Read()
    {
        // Nothing saved yet on the first launch.
        TutorialProgressData data = _saveManager.Load<TutorialProgressData>() ?? new TutorialProgressData();
        data.CompletedSteps ??= new List<string>();
        data.LastActiveStep ??= string.Empty;
        return data;
    }
}
