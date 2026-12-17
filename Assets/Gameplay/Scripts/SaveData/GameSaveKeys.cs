using Game.GameResources;
using Game.SaveSystem;

/// <summary>
/// Registers every type of the game's save data with the <see cref="SaveManager"/>, once, at boot.
/// A key is the file name on the players' devices: never rename one, give a new type a new key.
/// </summary>
public static class GameSaveKeys
{
    public static void Register(SaveManager saveManager)
    {
        saveManager.Register<SettingsData>("settings_data");
        saveManager.Register<GameResourcesData>("game_resources_data");
        saveManager.Register<TutorialProgressData>("tutorial_progress_data");
    }
}
