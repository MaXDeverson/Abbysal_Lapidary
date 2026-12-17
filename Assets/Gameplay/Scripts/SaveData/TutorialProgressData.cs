using System.Collections.Generic;
using Game.SaveSystem;

/// <summary>
/// The tutorial steps the player has done, by step id, and the last one done: see <see cref="SaveManagerTutorialStorage"/>.
/// </summary>
public class TutorialProgressData : ISavableData
{
    public List<string> CompletedSteps = new List<string>();
    public string LastActiveStep = string.Empty;
}
