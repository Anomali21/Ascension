using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu "Jeu" de l'éditeur :
///   - Créer la scène Menu principal : copie TestArena (pour garder le rig PC/VR réglé), enlève la map,
///     ajoute un sol et le MainMenu.
///   - Mettre à jour les Build Settings : MainMenu en premier (c'est la scène lancée au démarrage du jeu).
/// </summary>
public static class GameScenesBuilder
{
    private const string RigSourceScene = "Assets/Scenes/TestArena.unity";
    private const string RigSourceMapRoot = "Aire_Essais";

    /// <summary>Scènes du jeu, dans l'ordre des Build Settings (la première est lancée au démarrage).</summary>
    public static readonly string[] GameScenes =
    {
        GameSession.MainMenuScene,
        GameSession.CampaignScene,
        "Assets/Scenes/ClimbingTower.unity",
        "Assets/Scenes/TestArena.unity",
    };

    [MenuItem("Jeu/Créer la scène Menu principal")]
    private static void BuildMainMenuMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameSession.MainMenuScene) != null &&
            !EditorUtility.DisplayDialog("Menu principal", "La scène MainMenu existe déjà. La recréer ?", "Recréer", "Annuler"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildMainMenu();
    }

    public static void BuildMainMenu()
    {
        var scene = CopyRigScene(GameSession.MainMenuScene);
        if (!scene.IsValid()) return;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Sol";
        floor.transform.position = new Vector3(0f, -0.5f, 0f);
        floor.transform.localScale = new Vector3(20f, 1f, 20f);
        var floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Asset/Climbing/Map/M_Map_Mur.mat");
        if (floorMat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

        var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
        var head = FindHead();
        if (head != null)
        {
            var so = new SerializedObject(menu);
            so.FindProperty("head").objectReferenceValue = head;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.SaveScene(scene);
        UpdateBuildSettings();
        Debug.Log("[GameScenesBuilder] Scène MainMenu créée.");
    }

    /// <summary>Copie la scène source (rig + lumière + GameManager), l'ouvre et retire sa map.</summary>
    public static UnityEngine.SceneManagement.Scene CopyRigScene(string targetPath)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(targetPath) != null) AssetDatabase.DeleteAsset(targetPath);
        if (!AssetDatabase.CopyAsset(RigSourceScene, targetPath))
        {
            Debug.LogError($"Impossible de copier {RigSourceScene} vers {targetPath}");
            return default;
        }
        var scene = EditorSceneManager.OpenScene(targetPath, OpenSceneMode.Single);
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == RigSourceMapRoot) Object.DestroyImmediate(root);
        var rig = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (rig != null) rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return scene;
    }

    public static Transform FindHead()
    {
        var rig = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (rig == null) return Camera.main != null ? Camera.main.transform : null;
        return rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CenterEyeAnchor");
    }

    /// <summary>
    /// Règle les objets de départ du joueur de la scène ouverte (noms des prefabs Item_xxx,
    /// ex : "Marteau"). Le premier est sélectionné au lancement.
    /// </summary>
    public static void SetStartingItems(params string[] itemNames)
    {
        var inv = Object.FindFirstObjectByType<PlayerInventory>();
        if (inv == null) { Debug.LogWarning("Pas de PlayerInventory dans la scène."); return; }
        var so = new SerializedObject(inv);
        var list = so.FindProperty("startingItems");
        list.ClearArray();
        foreach (var n in itemNames)
        {
            var item = AssetDatabase.LoadAssetAtPath<Item>("Assets/Asset/Prefab/Items/Item_" + n + ".prefab");
            if (item == null) { Debug.LogWarning("Objet introuvable : Item_" + n); continue; }
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
        }
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(inv.gameObject.scene);
    }

    [MenuItem("Jeu/Mettre à jour les Build Settings")]
    public static void UpdateBuildSettings()
    {
        var list = new List<EditorBuildSettingsScene>();
        foreach (var path in GameScenes)
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                list.Add(new EditorBuildSettingsScene(path, true));
        // On garde les autres scènes déjà présentes, après celles du jeu.
        foreach (var s in EditorBuildSettings.scenes)
            if (!list.Any(x => x.path == s.path)) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("[GameScenesBuilder] Build Settings : " + string.Join(", ", list.Select(s => s.path)));
    }
}
