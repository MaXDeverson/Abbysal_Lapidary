using System;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Zenject;

public class SceneLoader
{
    private const string BootSceneName = "Boot";

    /// <summary>The name of the gameplay scene, the one <see cref="SceneType.GameplayScene"/> loads.</summary>
    public const string GameplaySceneName = "Gameplay";

    public void LoadScene(SceneType sceneType)
    {
        string sceneName = string.Empty;
        switch (sceneType)
        {
            case SceneType.MainMenuScene:
                sceneName = "MainMenuScene";
                break;
            case SceneType.LoadingScene:
                sceneName = "LoadingScene";
                break;
            case SceneType.GameplayScene:
                sceneName = GameplaySceneName;
                break;
            case SceneType.AdaptivePerformanceTestScene:
                sceneName = "AdaptivePerformanceTest";
                break;
        }
        LoadScene(sceneName);
    }
    private void LoadScene(string scene)
    {
        SceneManager.LoadSceneAsync(scene);
    }

    /// <summary>
    /// Starts the game over through the boot scene, as on the first launch: the project context with everything it
    /// built (the resources, the stats, the settings) is destroyed and the boot scene builds it again from the disk.
    /// <paramref name="wipeSaves"/> runs in between, once the old services are gone: they write their data when they
    /// are disposed and would bring the wiped saves back.
    /// </summary>
    public void RestartFromBoot(Action wipeSaves)
    {
        RestartFromBootAsync(wipeSaves).Forget();
    }

    private async UniTaskVoid RestartFromBootAsync(Action wipeSaves)
    {
        // The click that asked for this is being handled by the EventSystem of the project context, which goes away
        // below: let the frame finish first.
        await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);

        if (ProjectContext.HasInstance)
            ProjectContext.Instance.Container.Resolve<ProjectKernel>().DestroyEverythingInOrder();

        wipeSaves();
        SceneManager.LoadScene(BootSceneName);
    }

    //public async UniTask LoadScene(string scene)
    //{
    //    UnityEngine.Debug.Log("InternalLoad scene:" + scene);
    //    SceneManager.LoadSceneAsync(scene);
    //}

    public enum SceneType
    {
        MainMenuScene,
        LoadingScene,
        GameplayScene,
        AdaptivePerformanceTestScene,
    }
}