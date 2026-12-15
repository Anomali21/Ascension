using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor "Jeu" menu and shared scene-building helpers.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>"Créer la scène Menu principal": copies TestArena (to keep the configured PC/VR rig), removes its map,
/// then adds a floor and the <see cref="MainMenu"/>.</item>
/// <item>"Mettre à jour les Build Settings": puts MainMenu first (it is the scene launched when the game starts).</item>
/// </list>
/// </remarks>
public static class GameScenesBuilder
{
    private const string RigSourceScene = "Assets/Scenes/TestArena.unity";
    private const string RigSourceMapRoot = "Aire_Essais";

    /// <summary>Game scenes, in Build Settings order (the first one is launched at startup).</summary>
    public static readonly string[] GameScenes =
    {
        GameSession.MainMenuScene,
        GameSession.CampaignScene,
        "Assets/Scenes/ClimbingTower.unity",
        "Assets/Scenes/TestArena.unity",
    };

    // Menu wrapper: asks for confirmation before overwriting an existing scene and lets the user save pending changes.
    [MenuItem("Jeu/Créer la scène Menu principal")]
    private static void BuildMainMenuMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameSession.MainMenuScene) != null &&
            !EditorUtility.DisplayDialog("Menu principal", "La scène MainMenu existe déjà. La recréer ?", "Recréer", "Annuler"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildMainMenu();
    }

    /// <summary>
    /// Builds the MainMenu scene from a copy of the rig scene: adds a 20 x 20 m floor and a <see cref="MainMenu"/>
    /// whose head reference is wired to the player's camera, then saves it and updates the build settings.
    /// </summary>
    /// <remarks>Does not prompt the user; any existing MainMenu scene is overwritten.</remarks>
    public static void BuildMainMenu()
    {
        var scene = CopyRigScene(GameSession.MainMenuScene);
        if (!scene.IsValid()) return;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Sol";
        floor.transform.position = new Vector3(0f, -0.5f, 0f);
        floor.transform.localScale = new Vector3(20f, 1f, 20f);
        var floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Asset/Climbing/Map/M_Map_Sol.mat");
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

    /// <summary>
    /// Copies the source scene (player rig, lighting, GameManager) to <paramref name="targetPath"/>, opens it,
    /// removes its map root and resets the rig to the origin.
    /// </summary>
    /// <param name="targetPath">Asset path of the scene to create; an existing scene at this path is deleted first.</param>
    /// <returns>The opened scene, or an invalid (default) scene if the copy failed.</returns>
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

    /// <summary>Finds the player's head transform (CenterEyeAnchor under the climbing rig).</summary>
    /// <returns>The CenterEyeAnchor, or the main camera's transform if there is no rig, or null if neither exists.</returns>
    public static Transform FindHead()
    {
        var rig = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (rig == null) return Camera.main != null ? Camera.main.transform : null;
        return rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CenterEyeAnchor");
    }

    /// <summary>
    /// Sets the starting items of the player's <see cref="PlayerInventory"/> in the open scene.
    /// The first item is selected when the game starts.
    /// </summary>
    /// <param name="itemNames">Item prefab name suffixes, i.e. "Item_xxx" prefabs (e.g. "Marteau"). Unknown names are skipped with a warning.</param>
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

    /// <summary>
    /// Writes the Build Settings scene list: the existing <see cref="GameScenes"/> first, in order,
    /// followed by any other scenes that were already listed.
    /// </summary>
    [MenuItem("Jeu/Mettre à jour les Build Settings")]
    public static void UpdateBuildSettings()
    {
        var list = new List<EditorBuildSettingsScene>();
        foreach (var path in GameScenes)
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                list.Add(new EditorBuildSettingsScene(path, true));
        // Keep the other scenes already present, after the game scenes.
        foreach (var s in EditorBuildSettings.scenes)
            if (!list.Any(x => x.path == s.path)) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("[GameScenesBuilder] Build Settings : " + string.Join(", ", list.Select(s => s.path)));
    }
}
