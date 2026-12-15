using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Data kept BETWEEN scenes (a static class survives scene changes).
/// Also provides a single, consistent way to load scenes everywhere (menu, death, campaign...).
/// </summary>
public static class GameSession
{
    /// <summary>Asset path of the main menu scene.</summary>
    public const string MainMenuScene = "Assets/Scenes/MainMenu.unity";
    /// <summary>Asset path of the procedurally generated campaign scene.</summary>
    public const string CampaignScene = "Assets/Scenes/Campaign.unity";

    /// <summary>Seed of the current campaign: same seed = same sequence of map chunks.</summary>
    public static int CampaignSeed { get; set; } = 12345;

    /// <summary>Draws a new random seed (new campaign).</summary>
    public static void NewCampaignSeed() => CampaignSeed = Random.Range(1, int.MaxValue);

    /// <summary>Loads a scene by asset path (e.g. "Assets/Scenes/ClimbingTower.unity") and resets <see cref="Time.timeScale"/> to 1.</summary>
    /// <param name="scenePath">Project-relative scene asset path.</param>
    /// <remarks>
    /// In the editor the scene does not need to be in the Build Settings. In a build it must be listed there;
    /// otherwise an error is logged and nothing is loaded.
    /// </remarks>
    public static void LoadScene(string scenePath)
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        // In the editor, this works even if the scene is not in the Build Settings.
        if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(scenePath) == null)
        {
            Debug.LogError($"[GameSession] Scène introuvable : {scenePath}");
            return;
        }
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        // In a build, the scene must be in File > Build Settings (menu Jeu > Mettre à jour les Build Settings).
        if (SceneUtility.GetBuildIndexByScenePath(scenePath) < 0)
        {
            Debug.LogError($"[GameSession] Scène absente des Build Settings : {scenePath}");
            return;
        }
        SceneManager.LoadScene(scenePath);
#endif
    }

    /// <summary>Reloads the active scene (same campaign seed, so a campaign is regenerated identically).</summary>
    public static void ReloadCurrentScene() => LoadScene(SceneManager.GetActiveScene().path);

    /// <summary>Quits the application (or exits Play mode in the editor).</summary>
    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
