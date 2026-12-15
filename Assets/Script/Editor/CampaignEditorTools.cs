using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor "Campagne" menu: creates map chunks, maintains the chunk library and builds the Campaign scene.
/// </summary>
/// <remarks>
/// Full guide: Docs/Campagne_Bouts_De_Map.md
/// </remarks>
public static class CampaignEditorTools
{
    /// <summary>Folder where chunk prefabs are created.</summary>
    public const string ChunksFolder = "Assets/Asset/Prefab/Chunks";
    /// <summary>Asset path of the <see cref="ChunkLibrary"/> used by the campaign generator.</summary>
    public const string LibraryPath = "Assets/Asset/Campaign/ChunkLibrary.asset";

    // ------------------------------------------------------------------
    //  Menus
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates a new template chunk (an enclosed climbing room with its exit tunnel), adds it to the library and opens it in prefab mode for editing.
    /// </summary>
    [MenuItem("Campagne/Nouveau bout de map (modèle)", priority = 0)]
    public static void NewChunk()
    {
        EnsureFolders();
        string path = AssetDatabase.GenerateUniqueAssetPath(ChunksFolder + "/Chunk_Nouveau.prefab");
        var prefab = InteriorChunksBuilder.BuildTemplate(path);
        AddToLibrary(prefab);
        Selection.activeObject = prefab;
        AssetDatabase.OpenAsset(prefab); // Open the prefab so the user can edit it right away.
        FocusSceneViewOnPrefabStage();
        Debug.Log($"[Campagne] Nouveau bout créé : {path}. Modifie-le, puis lance la scène Campagne.");
    }

    /// <summary>
    /// Brings the Scene view to the front (prefab mode is only drawn there, never in the Game view),
    /// selects the root of the opened prefab and frames it.
    /// Deferred by one editor tick so the prefab stage is fully loaded.
    /// </summary>
    public static void FocusSceneViewOnPrefabStage()
    {
        EditorApplication.delayCall += () =>
        {
            var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null) return;
            SceneView sv = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView : EditorWindow.GetWindow<SceneView>();
            sv.Focus();
            Selection.activeGameObject = stage.prefabContentsRoot;
            sv.FrameSelected();
        };
    }

    /// <summary>
    /// Builds every generated chunk (start, walls, turns, halls, tube, rest rooms, finish) as enclosed rooms
    /// and refreshes the library. Kept for <see cref="BuildCampaignScene"/>; the menu is <c>Campagne &gt; Reconstruire tous les bouts de map</c>.
    /// </summary>
    public static void CreateExampleChunks()
    {
        EnsureFolders();
        InteriorChunksBuilder.BuildAll();
    }

    /// <summary>
    /// Rebuilds the chunk library from every prefab under Assets that carries a <see cref="MapChunk"/>,
    /// sorted by chunk type then by name.
    /// </summary>
    /// <returns>The updated (and saved) library asset.</returns>
    [MenuItem("Campagne/Ranger tous les bouts dans la bibliothèque", priority = 2)]
    public static ChunkLibrary RefreshLibrary()
    {
        var lib = GetOrCreateLibrary();
        lib.chunks = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
            .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
            .Select(go => go != null ? go.GetComponent<MapChunk>() : null)
            .Where(c => c != null)
            .OrderBy(c => c.Type).ThenBy(c => c.name)
            .ToList();
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Campagne] Bibliothèque : {string.Join(", ", lib.chunks.Select(c => $"{c.name} ({c.Type})"))}");
        return lib;
    }

    // Menu wrapper: asks for confirmation before overwriting an existing scene and lets the user save pending changes.
    [MenuItem("Campagne/Créer la scène Campagne", priority = 20)]
    private static void BuildCampaignSceneMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameSession.CampaignScene) != null &&
            !EditorUtility.DisplayDialog("Campagne", "La scène Campaign existe déjà. La recréer ?", "Recréer", "Annuler"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildCampaignScene();
    }

    /// <summary>
    /// Builds the Campaign scene: copies the player rig scene, adds a <see cref="CampaignGenerator"/> wired to the chunk library,
    /// sets the starting items and registers the scene in the build settings.
    /// </summary>
    /// <remarks>Creates the example chunks first if the library is missing or empty. Does not prompt the user.</remarks>
    public static void BuildCampaignScene()
    {
        var lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(LibraryPath);
        if (lib == null || lib.chunks.Count == 0) { CreateExampleChunks(); lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(LibraryPath); }

        var scene = GameScenesBuilder.CopyRigScene(GameSession.CampaignScene);
        if (!scene.IsValid()) return;
        lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(LibraryPath); // Opening a scene unloads previously loaded assets, so reload the library.
        var gen = new GameObject("CampaignGenerator").AddComponent<CampaignGenerator>();
        var so = new SerializedObject(gen);
        so.FindProperty("library").objectReferenceValue = lib;
        so.ApplyModifiedPropertiesWithoutUndo();
        GameScenesBuilder.SetStartingItems("Marteau", "Barre"); // Hammer + recallable bar; other items are picked up inside the chunks.
        EditorSceneManager.SaveScene(scene);
        GameScenesBuilder.UpdateBuildSettings();
        Debug.Log("[Campagne] Scène Campaign créée.");
    }

    // ------------------------------------------------------------------
    //  Utilities
    // ------------------------------------------------------------------

    // Creates the chunk and campaign folders if they do not exist yet.
    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(ChunksFolder)) AssetDatabase.CreateFolder("Assets/Asset/Prefab", "Chunks");
        if (!AssetDatabase.IsValidFolder("Assets/Asset/Campaign")) AssetDatabase.CreateFolder("Assets/Asset", "Campaign");
    }

    // Loads the chunk library asset, creating an empty one if needed.
    private static ChunkLibrary GetOrCreateLibrary()
    {
        EnsureFolders();
        var lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(LibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<ChunkLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }
        return lib;
    }

    // Appends a single chunk prefab to the library (no duplicates) and saves it.
    private static void AddToLibrary(GameObject prefab)
    {
        var lib = GetOrCreateLibrary();
        var chunk = prefab.GetComponent<MapChunk>();
        if (!lib.chunks.Contains(chunk)) lib.chunks.Add(chunk);
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
    }
}

/// <summary>Custom inspector for <see cref="MapChunk"/>: authoring help plus "check this chunk" and "refresh library" buttons.</summary>
[CustomEditor(typeof(MapChunk))]
public class MapChunkEditor : Editor
{
    /// <inheritdoc />
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox(
            "ENTREE (vert) : où le joueur arrive, au sol. Le sol sous l'Entree vient du bout précédent.\n" +
            "SORTIE (rouge) : où commence le bout suivant. CE bout doit avoir du sol sous la Sortie, " +
            "et 1,5 m devant (le tunnel de sortie ; la porte du bout suivant commence au bout).\n" +
            "Garde la salle FERMÉE (murs + plafond) pour ne pas voir le reste du niveau.\n" +
            "Flèche = vers l'avant (axe Z bleu). Tourner la Sortie de 90° = virage.",
            MessageType.Info);
        DrawDefaultInspector();
        EditorGUILayout.Space();
        if (GUILayout.Button("Vérifier ce bout")) Check((MapChunk)target);
        if (GUILayout.Button("Ranger tous les bouts dans la bibliothèque")) CampaignEditorTools.RefreshLibrary();
    }

    // Validates the chunk layout and reports problems in a dialog: entry/exit present, floor under the exit and
    // 1.5 m in front of it (where the next wall starts), exit rotated only around Y, and floor under the entry for start chunks.
    private static void Check(MapChunk c)
    {
        var problems = new List<string>();
        if (c.Entree == null) problems.Add("Pas d'Entree.");
        if (c.Type != MapChunk.ChunkType.Arrivee)
        {
            if (c.Sortie == null) problems.Add("Pas de Sortie.");
            else
            {
                if (!HasFloor(c, c.Sortie.position)) problems.Add("Pas de sol sous la Sortie.");
                if (!HasFloor(c, c.Sortie.position + c.Sortie.forward * 1.4f)) problems.Add("Le sol ne va pas jusqu'à 1,5 m devant la Sortie.");
                // Euler angles wrap around, so accept values close to either 0 or 360.
                if (Mathf.Abs(c.Sortie.eulerAngles.x) > 0.5f && Mathf.Abs(c.Sortie.eulerAngles.x - 360f) > 0.5f
                    || Mathf.Abs(c.Sortie.eulerAngles.z) > 0.5f && Mathf.Abs(c.Sortie.eulerAngles.z - 360f) > 0.5f)
                    problems.Add("La Sortie est penchée : ne la tourner qu'autour de l'axe Y (vertical).");
            }
        }
        if (c.Type == MapChunk.ChunkType.Depart && c.Entree != null && !HasFloor(c, c.Entree.position))
            problems.Add("Bout de Départ : il faut du sol sous l'Entree (le joueur y apparaît).");

        if (problems.Count == 0) EditorUtility.DisplayDialog("Vérifier", $"{c.name} : tout est bon !", "OK");
        else EditorUtility.DisplayDialog("Vérifier", $"{c.name} :\n- " + string.Join("\n- ", problems), "OK");
    }

    /// <summary>Checks whether a solid (non-trigger) collider of the chunk lies just below the given point.</summary>
    /// <param name="c">Chunk whose child colliders are tested.</param>
    /// <param name="point">World-space point to test.</param>
    /// <returns>True if a collider surface is within about 10 cm below the point and does not rise more than 10 cm above it.</returns>
    public static bool HasFloor(MapChunk c, Vector3 point)
    {
        Vector3 below = point - Vector3.up * 0.05f;
        foreach (var col in c.GetComponentsInChildren<Collider>())
        {
            if (col.isTrigger) continue;
            if ((col.ClosestPoint(below) - below).sqrMagnitude < 0.01f && col.bounds.max.y <= point.y + 0.1f) return true;
        }
        return false;
    }
}
