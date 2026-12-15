using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Infos gardées ENTRE les scènes (une classe statique survit au changement de scène).
/// Sert aussi à charger les scènes de la même façon partout (menu, mort, campagne...).
/// </summary>
public static class GameSession
{
    public const string MainMenuScene = "Assets/Scenes/MainMenu.unity";
    public const string CampaignScene = "Assets/Scenes/Campaign.unity";

    /// <summary>Graine de la campagne en cours : même graine = même enchaînement de bouts de map.</summary>
    public static int CampaignSeed { get; set; } = 12345;

    /// <summary>Tire une nouvelle graine au hasard (nouvelle campagne).</summary>
    public static void NewCampaignSeed() => CampaignSeed = Random.Range(1, int.MaxValue);

    /// <summary>Charge une scène par son chemin (ex : "Assets/Scenes/ClimbingTower.unity").</summary>
    public static void LoadScene(string scenePath)
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        // Dans l'éditeur, ça marche même si la scène n'est pas dans les Build Settings.
        if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(scenePath) == null)
        {
            Debug.LogError($"[GameSession] Scène introuvable : {scenePath}");
            return;
        }
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        // Dans un build, la scène doit être dans File > Build Settings (menu Jeu > Mettre à jour les Build Settings).
        if (SceneUtility.GetBuildIndexByScenePath(scenePath) < 0)
        {
            Debug.LogError($"[GameSession] Scène absente des Build Settings : {scenePath}");
            return;
        }
        SceneManager.LoadScene(scenePath);
#endif
    }

    public static void ReloadCurrentScene() => LoadScene(SceneManager.GetActiveScene().path);

    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
