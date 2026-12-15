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
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";
    private const string ItemsFolder = "Assets/Asset/Prefab/Items/";
    private const string MatFolder = "Assets/Asset/Climbing/Map/";

    // ------------------------------------------------------------------
    //  Menus
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates a new template chunk (wall, top platform and exit), adds it to the library and opens it in prefab mode for editing.
    /// </summary>
    [MenuItem("Campagne/Nouveau bout de map (modèle)", priority = 0)]
    public static void NewChunk()
    {
        EnsureFolders();
        string path = AssetDatabase.GenerateUniqueAssetPath(ChunksFolder + "/Chunk_Nouveau.prefab");
        var b = new ChunkBuilder("Chunk_Nouveau", MapChunk.ChunkType.Normal, 1, 5, 1f, 7);
        b.Wall(6f, 6f, 0.5f, 0.5f);
        b.TopPlatform(6f, 6f, 3f);
        b.Sortie(new Vector3(0f, 6f, 1.5f + 1f + 1.5f), 0f);
        var prefab = b.Save(path);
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
    /// Generates the set of example chunks (start, easy wall, zigzag wall, left/right turns, wall with a gap,
    /// rest area and finish), then refreshes the library.
    /// </summary>
    [MenuItem("Campagne/Créer les bouts d'exemple", priority = 1)]
    public static void CreateExampleChunks()
    {
        EnsureFolders();
        var made = new List<GameObject>();

        // Start: a large floor. The player spawns on the entry point.
        var b = new ChunkBuilder("Chunk_Depart", MapChunk.ChunkType.Depart, 1, 5, 1f, 1);
        b.Box("Sol", new Vector3(0f, -0.5f, 1f), new Vector3(12f, 1f, 12f), AssetDatabase.LoadAssetAtPath<Material>("Assets/Asset/Climbing/Map/M_Map_Sol.mat") ?? b.Wall_);
        b.Sortie(new Vector3(0f, 0f, 2f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Depart.prefab"));

        // Easy wall: many holds and a ledge at mid-height.
        b = new ChunkBuilder("Chunk_Mur_Facile", MapChunk.ChunkType.Normal, 1, 2, 1f, 2);
        b.Wall(6f, 8f, 0.45f, 0.5f);
        b.Ledge(new Vector3(-1.8f, 4f, 1.2f));
        b.TopPlatform(6f, 8f, 3f);
        b.Sortie(new Vector3(0f, 8f, 4f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Mur_Facile.prefab"));

        // Zigzag wall: taller, with more widely spaced holds.
        b = new ChunkBuilder("Chunk_Mur_Zigzag", MapChunk.ChunkType.Normal, 2, 4, 1f, 3);
        b.Wall(7f, 10f, 0.6f, 1f);
        b.Ledge(new Vector3(2f, 3.5f, 1.2f));
        b.Ledge(new Vector3(-2f, 7f, 1.2f));
        b.TopPlatform(7f, 10f, 3f);
        b.Sortie(new Vector3(0f, 10f, 4f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Mur_Zigzag.prefab"));

        // Turns: the exit is rotated by 90 degrees, so the rest of the map continues sideways.
        foreach (int side in new[] { 1, -1 })
        {
            string n = side > 0 ? "Chunk_Virage_Droite" : "Chunk_Virage_Gauche";
            b = new ChunkBuilder(n, MapChunk.ChunkType.Normal, 1, 5, 0.6f, 4 + side);
            b.Wall(6f, 6f, 0.5f, 0.6f);
            // Wide platform: x from -3 to +4.5 (on the turn side), z from 2.5 to 8.5.
            b.Box("Plateau", new Vector3(side * 0.75f, 5.85f, 5.5f), new Vector3(7.5f, 0.3f, 6f), b.Ledge_);
            b.Sortie(new Vector3(side * 3f, 6f, 5.5f), side * 90f);
            made.Add(b.Save(ChunksFolder + "/" + n + ".prefab"));
        }

        // Wall with a gap: a hold-free zone in the middle, to be crossed with a piton, the bar or a double jump.
        b = new ChunkBuilder("Chunk_Mur_Trou", MapChunk.ChunkType.Normal, 3, 5, 1f, 6);
        b.Wall(6f, 10f, 0.55f, 0.8f, gapFrom: 3.8f, gapTo: 6.6f);
        b.Ledge(new Vector3(0f, 3.4f, 1.2f));
        b.Pickup("Piton", new Vector3(1.2f, 1f, 0.6f), 3);
        b.TopPlatform(6f, 10f, 3f);
        b.Sortie(new Vector3(0f, 10f, 4f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Mur_Trou.prefab"));

        // Rest area: checkpoint plus item pickups.
        b = new ChunkBuilder("Chunk_Repos", MapChunk.ChunkType.Repos, 1, 5, 1f, 7);
        b.Box("Sol", new Vector3(0f, -0.15f, 3f), new Vector3(6f, 0.3f, 3f), b.Ledge_);
        b.Checkpoint(new Vector3(0f, 0f, 2.6f));
        b.Pickup("Jet", new Vector3(-2f, 0.6f, 2.6f), 1);
        b.Pickup("DoubleSaut", new Vector3(2f, 0.6f, 2.6f), 1);
        b.Sortie(new Vector3(0f, 0f, 3f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Repos.prefab"));

        // Finish: checkpoint plus a flag.
        b = new ChunkBuilder("Chunk_Arrivee", MapChunk.ChunkType.Arrivee, 1, 5, 1f, 8);
        b.Box("Sol", new Vector3(0f, -0.15f, 3f), new Vector3(6f, 0.3f, 4f), b.Ledge_);
        b.Checkpoint(new Vector3(0f, 0f, 2.5f));
        b.Box("Mat", new Vector3(0f, 1.5f, 4f), new Vector3(0.1f, 3f, 0.1f), b.Wall_);
        b.Box("Drapeau", new Vector3(0.5f, 2.6f, 4f), new Vector3(1f, 0.6f, 0.05f), b.Flag_);
        made.Add(b.Save(ChunksFolder + "/Chunk_Arrivee.prefab"));

        RefreshLibrary();
        Debug.Log($"[Campagne] {made.Count} bouts d'exemple créés dans {ChunksFolder}.");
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
        GameScenesBuilder.SetStartingItems("Marteau"); // Other items are picked up inside the chunks.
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

    /// <summary>
    /// Builds a map chunk in memory, then saves it as a prefab.
    /// </summary>
    /// <remarks>
    /// Local frame: the entry point ("Entree") is at (0,0,0), the player faces +Z and the foot of the wall is at z = 1.5.
    /// Hold placement is driven by a seeded <see cref="System.Random"/> so the generated chunks are reproducible.
    /// </remarks>
    private class ChunkBuilder
    {
        /// <summary>Z coordinate of the front face of the wall (in metres).</summary>
        public const float WallFront = 1.5f;
        private readonly GameObject root;
        private readonly MapChunk chunk;
        private readonly System.Random rng;
        private readonly GameObject holdPrefab;
        /// <summary>Shared map materials: wall, ledge/platform, checkpoint pad and flag.</summary>
        public readonly Material Wall_, Ledge_, Pad_, Flag_;

        /// <summary>Creates the chunk root with its <see cref="MapChunk"/> component and entry point.</summary>
        /// <param name="name">Name of the root object (and of the prefab).</param>
        /// <param name="type">Chunk type (start, normal, rest, finish).</param>
        /// <param name="dMin">Minimum difficulty at which the chunk can appear.</param>
        /// <param name="dMax">Maximum difficulty at which the chunk can appear.</param>
        /// <param name="weight">Random selection weight.</param>
        /// <param name="seed">Seed for the random hold layout.</param>
        public ChunkBuilder(string name, MapChunk.ChunkType type, int dMin, int dMax, float weight, int seed)
        {
            rng = new System.Random(seed);
            holdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoldPrefabPath);
            Wall_ = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Mur.mat");
            Ledge_ = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Rebord.mat");
            Pad_ = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Checkpoint.mat");
            Flag_ = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Drapeau.mat");

            root = new GameObject(name);
            chunk = root.AddComponent<MapChunk>();
            var entree = new GameObject("Entree").transform;
            entree.SetParent(root.transform, false);

            var so = new SerializedObject(chunk);
            so.FindProperty("type").enumValueIndex = (int)type;
            so.FindProperty("entree").objectReferenceValue = entree;
            so.FindProperty("difficultyMin").intValue = dMin;
            so.FindProperty("difficultyMax").intValue = dMax;
            so.FindProperty("weight").floatValue = weight;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Creates the exit point ("Sortie") where the next chunk will be attached.</summary>
        /// <param name="pos">Local position of the exit (must stand on this chunk's floor).</param>
        /// <param name="yaw">Rotation around Y in degrees; 90 or -90 makes a turn.</param>
        public void Sortie(Vector3 pos, float yaw)
        {
            var t = new GameObject("Sortie").transform;
            t.SetParent(root.transform, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var so = new SerializedObject(chunk);
            so.FindProperty("sortie").objectReferenceValue = t;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Creates a cube primitive with the given local center, size and material.</summary>
        /// <param name="name">Object name.</param>
        /// <param name="center">Local position of the cube center.</param>
        /// <param name="size">Local scale (dimensions in metres).</param>
        /// <param name="mat">Material to assign, or null to keep the default.</param>
        /// <param name="parent">Parent transform; defaults to the chunk root.</param>
        /// <returns>The created cube.</returns>
        public GameObject Box(string name, Vector3 center, Vector3 size, Material mat, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent != null ? parent : root.transform, false);
            g.transform.localPosition = center;
            g.transform.localScale = size;
            if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        /// <summary>
        /// Creates a 1 m thick wall (front face at z = 1.5) with holds laid out along a zigzag path.
        /// Optionally leaves a hold-free gap between two heights.
        /// </summary>
        /// <param name="width">Wall width in metres.</param>
        /// <param name="height">Wall height in metres.</param>
        /// <param name="rowStep">Vertical spacing between hold rows.</param>
        /// <param name="wander">Maximum horizontal drift of the climbing path per row.</param>
        /// <param name="gapFrom">Lower bound of the hold-free zone (negative = no gap).</param>
        /// <param name="gapTo">Upper bound of the hold-free zone (negative = no gap).</param>
        public void Wall(float width, float height, float rowStep, float wander, float gapFrom = -1f, float gapTo = -1f)
        {
            var wall = Box("Mur", new Vector3(0f, height / 2f, WallFront + 0.5f), new Vector3(width, height, 1f), Wall_);
            var holds = new GameObject("Prises").transform;
            holds.SetParent(root.transform, false);
            float limit = width / 2f - 0.5f, pathX = 0f;
            for (float y = 0.9f; y < height - 0.2f; y += rowStep)
            {
                // The path keeps drifting even inside the gap so the layout above it stays consistent.
                pathX = Mathf.Clamp(pathX + R(-wander, wander), -limit, limit);
                if (y > gapFrom && y < gapTo) continue;
                Hold(new Vector3(pathX - 0.35f, y, WallFront - 0.08f), holds);
                Hold(new Vector3(pathX + 0.35f, y + rowStep * 0.4f, WallFront - 0.08f), holds);
            }
        }

        /// <summary>Creates the platform on top of the wall, behind it (the player hauls themselves onto it). Provides the floor under the exit.</summary>
        /// <param name="width">Platform width (same as the wall).</param>
        /// <param name="height">Wall height; the platform's top surface is flush with it.</param>
        /// <param name="depth">Platform depth along Z.</param>
        public void TopPlatform(float width, float height, float depth)
            => Box("Plateau", new Vector3(0f, height - 0.15f, WallFront + 1f + depth / 2f), new Vector3(width, 0.3f, depth), Ledge_);

        /// <summary>Creates a flat (beige) ledge against the wall that the player can grab to rest their hands.</summary>
        /// <param name="center">Local center of the ledge.</param>
        public void Ledge(Vector3 center) => Box("Rebord", center, new Vector3(2f, 0.2f, 0.6f), Ledge_);

        /// <summary>Instantiates the hold prefab at the given position with a random rotation. Does nothing if the prefab is missing.</summary>
        /// <param name="pos">Local position of the hold.</param>
        /// <param name="parent">Parent transform (the "Prises" container).</param>
        public void Hold(Vector3 pos, Transform parent)
        {
            if (holdPrefab == null) return;
            var h = (GameObject)PrefabUtility.InstantiatePrefab(holdPrefab, parent);
            h.transform.localPosition = pos;
            h.transform.localRotation = Quaternion.Euler(R(0f, 360f), R(0f, 360f), R(0f, 360f));
        }

        /// <summary>Creates a checkpoint: a 2 m trigger box above the floor plus a visual pad (without collider).</summary>
        /// <param name="floorPos">Local floor position of the checkpoint.</param>
        public void Checkpoint(Vector3 floorPos)
        {
            var g = new GameObject("Checkpoint");
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = floorPos;
            var box = g.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1f, 0f);
            box.size = new Vector3(2f, 2f, 2f);
            g.AddComponent<Checkpoint>();
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "Pad";
            Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.transform.SetParent(g.transform, false);
            pad.transform.localPosition = Vector3.up * 0.02f;
            pad.transform.localScale = new Vector3(1.5f, 0.02f, 1.5f);
            pad.GetComponent<Renderer>().sharedMaterial = Pad_;
        }

        /// <summary>Creates an <see cref="ItemPickup"/> for the item prefab "Item_<paramref name="itemName"/>".</summary>
        /// <param name="itemName">Item name suffix (e.g. "Piton", "Jet", "DoubleSaut").</param>
        /// <param name="pos">Local position of the pickup.</param>
        /// <param name="amount">Number of items granted.</param>
        public void Pickup(string itemName, Vector3 pos, int amount)
        {
            var item = AssetDatabase.LoadAssetAtPath<Item>(ItemsFolder + "Item_" + itemName + ".prefab");
            if (item == null) { Debug.LogWarning("Objet introuvable : Item_" + itemName); return; }
            var g = new GameObject("Ramasser_" + itemName);
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = pos;
            var so = new SerializedObject(g.AddComponent<ItemPickup>());
            so.FindProperty("itemPrefab").objectReferenceValue = item;
            so.FindProperty("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Saves the chunk as a prefab asset and destroys the temporary scene object.</summary>
        /// <param name="path">Asset path of the prefab.</param>
        /// <returns>The saved prefab asset.</returns>
        public GameObject Save(string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // Seeded uniform random float in [min, max).
        private float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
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
            "et 1,5 m devant (le mur suivant commence là).\n" +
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
