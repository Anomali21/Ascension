using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor "Campaign" menu: creates map chunks, maintains the chunk library and builds the Campaign scene.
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
    [MenuItem("Campaign/New map chunk (template)", priority = 0)]
    public static void NewChunk()
    {
        EnsureFolders();
        string path = AssetDatabase.GenerateUniqueAssetPath(ChunksFolder + "/Chunk_Nouveau.prefab");
        var prefab = InteriorChunksBuilder.BuildTemplate(path);
        AddToLibrary(prefab);
        Selection.activeObject = prefab;
        AssetDatabase.OpenAsset(prefab); // Open the prefab so the user can edit it right away.
        FocusSceneViewOnPrefabStage();
        Debug.Log($"[Campaign] New chunk created: {path}. Edit it, then run the Campaign scene.");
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
    /// and refreshes the library. Kept for <see cref="BuildCampaignScene"/>; the menu is <c>Campaign &gt; Rebuild all map chunks</c>.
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
    [MenuItem("Campaign/Add all chunks to the library", priority = 2)]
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
        Debug.Log($"[Campaign] Library: {string.Join(", ", lib.chunks.Select(c => $"{c.name} ({c.Type})"))}");
        return lib;
    }

    // Menu wrapper: asks for confirmation before overwriting an existing scene and lets the user save pending changes.
    [MenuItem("Campaign/Create the Campaign scene", priority = 20)]
    private static void BuildCampaignSceneMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameSession.CampaignScene) != null &&
            !EditorUtility.DisplayDialog("Campaign", "The Campaign scene already exists. Recreate it?", "Recreate", "Cancel"))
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
        Debug.Log("[Campaign] Campaign scene created.");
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
            "ENTREE (green): where the player arrives, on the ground. The floor under the Entree comes from the previous chunk.\n" +
            "SORTIE (red): where the next chunk starts. THIS chunk must have floor under the Sortie, " +
            "and 1.5 m in front of it (the exit tunnel; the next chunk's door starts at its end).\n" +
            "Keep the room CLOSED (walls + ceiling) so the rest of the level cannot be seen.\n" +
            "Arrow = forward (blue Z axis). Rotating the Sortie by 90° = a turn.",
            MessageType.Info);
        DrawDefaultInspector();
        EditorGUILayout.Space();
        if (GUILayout.Button("Check this chunk")) Check((MapChunk)target);
        if (GUILayout.Button("Add all chunks to the library")) CampaignEditorTools.RefreshLibrary();
    }

    // Validates the chunk layout and reports problems in a dialog: entry/exit present, floor under the exit and
    // 1.5 m in front of it (where the next wall starts), exit rotated only around Y, and floor under the entry for start chunks.
    private static void Check(MapChunk c)
    {
        var problems = new List<string>();
        if (c.Entree == null) problems.Add("No Entree (entry).");
        if (c.Type != MapChunk.ChunkType.Arrivee)
        {
            if (c.Sortie == null) problems.Add("No Sortie (exit).");
            else
            {
                if (!HasFloor(c, c.Sortie.position)) problems.Add("No floor under the Sortie.");
                if (!HasFloor(c, c.Sortie.position + c.Sortie.forward * 1.4f)) problems.Add("The floor does not reach 1.5 m in front of the Sortie.");
                // Euler angles wrap around, so accept values close to either 0 or 360.
                if (Mathf.Abs(c.Sortie.eulerAngles.x) > 0.5f && Mathf.Abs(c.Sortie.eulerAngles.x - 360f) > 0.5f
                    || Mathf.Abs(c.Sortie.eulerAngles.z) > 0.5f && Mathf.Abs(c.Sortie.eulerAngles.z - 360f) > 0.5f)
                    problems.Add("The Sortie is tilted: only rotate it around the Y (vertical) axis.");
            }
        }
        if (c.Type == MapChunk.ChunkType.Depart && c.Entree != null && !HasFloor(c, c.Entree.position))
            problems.Add("Start chunk: there must be floor under the Entree (the player spawns there).");

        if (problems.Count == 0) EditorUtility.DisplayDialog("Check", $"{c.name}: all good!", "OK");
        else EditorUtility.DisplayDialog("Check", $"{c.name}:\n- " + string.Join("\n- ", problems), "OK");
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
