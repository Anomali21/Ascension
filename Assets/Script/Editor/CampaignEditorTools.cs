using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu "Campagne" de l'éditeur : créer des bouts de map, la bibliothèque et la scène Campagne.
/// Guide complet : Docs/Campagne_Bouts_De_Map.md
/// </summary>
public static class CampaignEditorTools
{
    public const string ChunksFolder = "Assets/Asset/Prefab/Chunks";
    public const string LibraryPath = "Assets/Asset/Campaign/ChunkLibrary.asset";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";
    private const string ItemsFolder = "Assets/Asset/Prefab/Items/";
    private const string MatFolder = "Assets/Asset/Climbing/Map/";

    // ------------------------------------------------------------------
    //  Menus
    // ------------------------------------------------------------------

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
        AssetDatabase.OpenAsset(prefab); // ouvre le prefab pour l'éditer
        Debug.Log($"[Campagne] Nouveau bout créé : {path}. Modifie-le, puis lance la scène Campagne.");
    }

    [MenuItem("Campagne/Créer les bouts d'exemple", priority = 1)]
    public static void CreateExampleChunks()
    {
        EnsureFolders();
        var made = new List<GameObject>();

        // Départ : un grand sol. Le joueur apparaît sur l'Entree.
        var b = new ChunkBuilder("Chunk_Depart", MapChunk.ChunkType.Depart, 1, 5, 1f, 1);
        b.Box("Sol", new Vector3(0f, -0.5f, 1f), new Vector3(12f, 1f, 12f), AssetDatabase.LoadAssetAtPath<Material>("Assets/Asset/Climbing/Map/M_Map_Sol.mat") ?? b.Wall_);
        b.Sortie(new Vector3(0f, 0f, 2f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Depart.prefab"));

        // Mur facile : beaucoup de prises, un rebord à mi-hauteur.
        b = new ChunkBuilder("Chunk_Mur_Facile", MapChunk.ChunkType.Normal, 1, 2, 1f, 2);
        b.Wall(6f, 8f, 0.45f, 0.5f);
        b.Ledge(new Vector3(-1.8f, 4f, 1.2f));
        b.TopPlatform(6f, 8f, 3f);
        b.Sortie(new Vector3(0f, 8f, 4f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Mur_Facile.prefab"));

        // Mur zigzag : plus haut, prises plus espacées.
        b = new ChunkBuilder("Chunk_Mur_Zigzag", MapChunk.ChunkType.Normal, 2, 4, 1f, 3);
        b.Wall(7f, 10f, 0.6f, 1f);
        b.Ledge(new Vector3(2f, 3.5f, 1.2f));
        b.Ledge(new Vector3(-2f, 7f, 1.2f));
        b.TopPlatform(7f, 10f, 3f);
        b.Sortie(new Vector3(0f, 10f, 4f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Mur_Zigzag.prefab"));

        // Virages : la Sortie est tournée de 90° -> la suite de la map part sur le côté.
        foreach (int side in new[] { 1, -1 })
        {
            string n = side > 0 ? "Chunk_Virage_Droite" : "Chunk_Virage_Gauche";
            b = new ChunkBuilder(n, MapChunk.ChunkType.Normal, 1, 5, 0.6f, 4 + side);
            b.Wall(6f, 6f, 0.5f, 0.6f);
            // Plateau large : x de -3 à +4,5 (côté du virage), z de 2,5 à 8,5.
            b.Box("Plateau", new Vector3(side * 0.75f, 5.85f, 5.5f), new Vector3(7.5f, 0.3f, 6f), b.Ledge_);
            b.Sortie(new Vector3(side * 3f, 6f, 5.5f), side * 90f);
            made.Add(b.Save(ChunksFolder + "/" + n + ".prefab"));
        }

        // Mur à trou : une zone SANS prise au milieu -> piton, barre ou double saut.
        b = new ChunkBuilder("Chunk_Mur_Trou", MapChunk.ChunkType.Normal, 3, 5, 1f, 6);
        b.Wall(6f, 10f, 0.55f, 0.8f, gapFrom: 3.8f, gapTo: 6.6f);
        b.Ledge(new Vector3(0f, 3.4f, 1.2f));
        b.Pickup("Piton", new Vector3(1.2f, 1f, 0.6f), 3);
        b.TopPlatform(6f, 10f, 3f);
        b.Sortie(new Vector3(0f, 10f, 4f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Mur_Trou.prefab"));

        // Repos : checkpoint + objets.
        b = new ChunkBuilder("Chunk_Repos", MapChunk.ChunkType.Repos, 1, 5, 1f, 7);
        b.Box("Sol", new Vector3(0f, -0.15f, 3f), new Vector3(6f, 0.3f, 3f), b.Ledge_);
        b.Checkpoint(new Vector3(0f, 0f, 2.6f));
        b.Pickup("Jet", new Vector3(-2f, 0.6f, 2.6f), 1);
        b.Pickup("DoubleSaut", new Vector3(2f, 0.6f, 2.6f), 1);
        b.Sortie(new Vector3(0f, 0f, 3f), 0f);
        made.Add(b.Save(ChunksFolder + "/Chunk_Repos.prefab"));

        // Arrivée : checkpoint + drapeau.
        b = new ChunkBuilder("Chunk_Arrivee", MapChunk.ChunkType.Arrivee, 1, 5, 1f, 8);
        b.Box("Sol", new Vector3(0f, -0.15f, 3f), new Vector3(6f, 0.3f, 4f), b.Ledge_);
        b.Checkpoint(new Vector3(0f, 0f, 2.5f));
        b.Box("Mat", new Vector3(0f, 1.5f, 4f), new Vector3(0.1f, 3f, 0.1f), b.Wall_);
        b.Box("Drapeau", new Vector3(0.5f, 2.6f, 4f), new Vector3(1f, 0.6f, 0.05f), b.Flag_);
        made.Add(b.Save(ChunksFolder + "/Chunk_Arrivee.prefab"));

        RefreshLibrary();
        Debug.Log($"[Campagne] {made.Count} bouts d'exemple créés dans {ChunksFolder}.");
    }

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

    [MenuItem("Campagne/Créer la scène Campagne", priority = 20)]
    private static void BuildCampaignSceneMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameSession.CampaignScene) != null &&
            !EditorUtility.DisplayDialog("Campagne", "La scène Campaign existe déjà. La recréer ?", "Recréer", "Annuler"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildCampaignScene();
    }

    public static void BuildCampaignScene()
    {
        var lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(LibraryPath);
        if (lib == null || lib.chunks.Count == 0) { CreateExampleChunks(); lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(LibraryPath); }

        var scene = GameScenesBuilder.CopyRigScene(GameSession.CampaignScene);
        if (!scene.IsValid()) return;
        lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(LibraryPath); // ouvrir une scène décharge les assets chargés avant
        var gen = new GameObject("CampaignGenerator").AddComponent<CampaignGenerator>();
        var so = new SerializedObject(gen);
        so.FindProperty("library").objectReferenceValue = lib;
        so.ApplyModifiedPropertiesWithoutUndo();
        GameScenesBuilder.SetStartingItems("Marteau"); // les autres objets se ramassent dans les bouts
        EditorSceneManager.SaveScene(scene);
        GameScenesBuilder.UpdateBuildSettings();
        Debug.Log("[Campagne] Scène Campaign créée.");
    }

    // ------------------------------------------------------------------
    //  Utilitaires
    // ------------------------------------------------------------------

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(ChunksFolder)) AssetDatabase.CreateFolder("Assets/Asset/Prefab", "Chunks");
        if (!AssetDatabase.IsValidFolder("Assets/Asset/Campaign")) AssetDatabase.CreateFolder("Assets/Asset", "Campaign");
    }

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

    private static void AddToLibrary(GameObject prefab)
    {
        var lib = GetOrCreateLibrary();
        var chunk = prefab.GetComponent<MapChunk>();
        if (!lib.chunks.Contains(chunk)) lib.chunks.Add(chunk);
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// Construit un bout de map en mémoire puis l'enregistre en prefab.
    /// Repère : l'Entree est en (0,0,0), on regarde vers +Z, le pied du mur est à z = 1,5.
    /// </summary>
    private class ChunkBuilder
    {
        public const float WallFront = 1.5f;
        private readonly GameObject root;
        private readonly MapChunk chunk;
        private readonly System.Random rng;
        private readonly GameObject holdPrefab;
        public readonly Material Wall_, Ledge_, Pad_, Flag_;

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

        /// <summary>Mur (1 m d'épaisseur, face avant à z = 1,5) + prises en zigzag. Option : un trou sans prise.</summary>
        public void Wall(float width, float height, float rowStep, float wander, float gapFrom = -1f, float gapTo = -1f)
        {
            var wall = Box("Mur", new Vector3(0f, height / 2f, WallFront + 0.5f), new Vector3(width, height, 1f), Wall_);
            var holds = new GameObject("Prises").transform;
            holds.SetParent(root.transform, false);
            float limit = width / 2f - 0.5f, pathX = 0f;
            for (float y = 0.9f; y < height - 0.2f; y += rowStep)
            {
                pathX = Mathf.Clamp(pathX + R(-wander, wander), -limit, limit);
                if (y > gapFrom && y < gapTo) continue;
                Hold(new Vector3(pathX - 0.35f, y, WallFront - 0.08f), holds);
                Hold(new Vector3(pathX + 0.35f, y + rowStep * 0.4f, WallFront - 0.08f), holds);
            }
        }

        /// <summary>Plateau en haut du mur, derrière lui (le joueur s'y hisse). Fournit le sol de la Sortie.</summary>
        public void TopPlatform(float width, float height, float depth)
            => Box("Plateau", new Vector3(0f, height - 0.15f, WallFront + 1f + depth / 2f), new Vector3(width, 0.3f, depth), Ledge_);

        /// <summary>Rebord plat (beige) collé au mur : on s'y accroche pour reposer les mains.</summary>
        public void Ledge(Vector3 center) => Box("Rebord", center, new Vector3(2f, 0.2f, 0.6f), Ledge_);

        public void Hold(Vector3 pos, Transform parent)
        {
            if (holdPrefab == null) return;
            var h = (GameObject)PrefabUtility.InstantiatePrefab(holdPrefab, parent);
            h.transform.localPosition = pos;
            h.transform.localRotation = Quaternion.Euler(R(0f, 360f), R(0f, 360f), R(0f, 360f));
        }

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

        public GameObject Save(string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}

/// <summary>Inspector de MapChunk : aide + bouton "Vérifier ce bout".</summary>
[CustomEditor(typeof(MapChunk))]
public class MapChunkEditor : Editor
{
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

    /// <summary>Y a-t-il un collider solide juste sous ce point ?</summary>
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
