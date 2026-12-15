using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the "Tower" test map in the currently open scene (menu Escalade > Construire la map de test (tour)).
/// </summary>
/// <remarks>
/// <para>Everything is parented under a "Map_Tour" object: running the menu again deletes it and rebuilds it (with Undo support).
/// The layout uses a fixed random seed, so the map is identical on every build.</para>
/// <para>Route (the player starts at the bottom, facing the wall):</para>
/// <list type="bullet">
/// <item>A. Main wall (0 to 14 m) with zigzag holds and 2 resting ledges.</item>
/// <item>B. Plateau (14 m): checkpoint, item pickups, entrance of the tunnel.</item>
/// <item>C. Vertical tunnel (14 to 32 m): holds spiralling across the 4 inner walls, small corner ledges.</item>
/// <item>D. Upper platform (32 m): checkpoint, item pickups.</item>
/// <item>E. Final pillar (32 to 50 m): sparser holds, a hold-free gap (requires piton / bar / double jump),
/// catch ledges every ~5 m, floating holds, flying monsters.</item>
/// <item>F. Summit (50 m): checkpoint and flag.</item>
/// </list>
/// <para>Colour code: grey = wall, beige = flat ledge (can be grabbed to rest), grey/green = checkpoint,
/// spinning cube = item pickup.</para>
/// </remarks>
public static class ClimbingMapBuilder
{
    private const string RootName = "Map_Tour";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";
    private const string MonsterPrefabPath = "Assets/Asset/Prefab/Monsters/FlyingMonster.prefab";
    private const string ItemsFolder = "Assets/Asset/Prefab/Items/";
    private const string MaterialsFolder = "Assets/Asset/Climbing/Map";

    // Build state shared by the helper methods during a single Build() call.
    private static Transform root;
    private static GameObject holdPrefab;
    private static Material wallMat, ledgeMat, tunnelMat, padMat, flagMat;
    private static System.Random rng;

    /// <summary>
    /// Rebuilds the whole tower map (floor, sections A to F, materials), moves the player to the start
    /// and places the test items.
    /// </summary>
    [MenuItem("Escalade/Construire la map de test (tour)")]
    public static void Build()
    {
        rng = new System.Random(42); // Same "randomness" every time: the map is always identical.
        holdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoldPrefabPath);
        if (holdPrefab == null) { Debug.LogError("Prefab de prise introuvable : " + HoldPrefabPath); return; }
        CreateMaterials();

        GameObject old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Construire la map");

        Box("Sol", new Vector3(0f, -0.5f, 5f), new Vector3(80f, 1f, 80f), AssetDatabase.LoadAssetAtPath<Material>("Assets/Asset/Climbing/Map/M_Map_Sol.mat") ?? wallMat);

        BuildMainWall();     // A
        BuildPlateau();      // B
        BuildTunnel();       // C
        BuildTopPlatform();  // D
        BuildPillar();       // E + F

        PlacePlayer(new Vector3(0f, 0f, 0.5f));
        BuildTestItems();
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log("[ClimbingMapBuilder] Map construite.");
    }

    // ------------------------------------------------------------------
    //  Test items (left and right of the start) + hammer given by default
    // ------------------------------------------------------------------

    private const string TestItemsRootName = "Objets_A_Tester";
    private static readonly Vector3 PlayerStart = new Vector3(0f, 0f, 0.5f);

    /// <summary>
    /// Places the item pickups on both sides of the start position (grouped under "Objets_A_Tester";
    /// running it again rebuilds them) and makes the hammer the only starting item.
    /// </summary>
    /// <remarks>Does NOT modify the map itself (Map_Tour).</remarks>
    [MenuItem("Escalade/Placer les objets à tester (gauche - droite)")]
    public static void BuildTestItems()
    {
        GameObject old = GameObject.Find(TestItemsRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        var group = new GameObject(TestItemsRootName).transform;
        Undo.RegisterCreatedObjectUndo(group.gameObject, "Objets à tester");

        // Left of the start.
        TestItem("Piton",      new Vector3(-3.0f, 1.1f, 0.5f), 5, group);
        TestItem("DoubleSaut", new Vector3(-4.2f, 1.1f, 0.5f), 0, group);
        // Right of the start.
        TestItem("Barre",      new Vector3(1.8f, 1.1f, 0.5f), 0, group);
        TestItem("Piton",      new Vector3(3.0f, 1.1f, 0.5f), 3, group);

        GameScenesBuilder.SetStartingItems("Marteau");
        EditorSceneManager.MarkSceneDirty(group.gameObject.scene);
        Debug.Log("[ClimbingMapBuilder] Objets à tester placés (marteau d'office dans l'inventaire).");
    }

    // Creates a test pickup with a short respawn delay so items can be re-tested quickly.
    private static void TestItem(string itemName, Vector3 pos, int amount, Transform parent)
    {
        var item = AssetDatabase.LoadAssetAtPath<Item>(ItemsFolder + "Item_" + itemName + ".prefab");
        if (item == null) { Debug.LogWarning("Objet introuvable : Item_" + itemName); return; }
        var g = new GameObject("Ramasser_" + itemName);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        var so = new SerializedObject(g.AddComponent<ItemPickup>());
        so.FindProperty("itemPrefab").objectReferenceValue = item;
        so.FindProperty("amount").intValue = amount;
        so.FindProperty("respawnDelay").floatValue = 5f; // Can be picked up again quickly for re-testing.
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------
    //  Sections
    // ------------------------------------------------------------------

    // A. Starting wall: front face at z = 3, from 0 to 14 m.
    private static void BuildMainWall()
    {
        Transform s = Group("A_MurPrincipal");
        Box("Mur", new Vector3(0f, 7f, 3.5f), new Vector3(8f, 14f, 1f), wallMat, s);

        // Zigzag holds: 2 holds per row around a meandering "path".
        float pathX = 0f;
        for (float y = 0.9f; y < 13.8f; y += 0.5f)
        {
            pathX = Mathf.Clamp(pathX + Rand(-0.6f, 0.6f), -2.6f, 2.6f);
            Hold(new Vector3(pathX - 0.35f, y, 2.92f), s);
            Hold(new Vector3(pathX + 0.35f, y + 0.2f, 2.92f), s);
        }

        // Resting ledges (flat surfaces: the player can grab them and the hands tire more slowly).
        Ledge("Rebord_4m", new Vector3(-2.5f, 4.5f, 2.7f), new Vector3(2f, 0.2f, 0.6f), s);
        Ledge("Rebord_9m", new Vector3(2.5f, 9f, 2.7f), new Vector3(2f, 0.2f, 0.6f), s);

        // Monster zone: only IN FRONT of the main wall (not on the plateau nor inside the tunnel).
        Zone("Zone_Monstres_Mur", new Vector3(0f, 7.5f, -1.25f), new Vector3(12f, 17f, 9.5f), s);
        Spawner("Monstres_Mur", new Vector3(0f, 8f, -1.5f), 1, s);
    }

    // B. Plateau on top of the main wall (14 m).
    private static void BuildPlateau()
    {
        Transform s = Group("B_Plateau");
        Box("Plateau", new Vector3(0f, 13.85f, 6.75f), new Vector3(8f, 0.3f, 5.5f), ledgeMat, s); // Starts behind the wall (z = 4): no overlap.
        CheckpointZone("Checkpoint_14m", new Vector3(-2.5f, 14f, 5f), s);
        Pickup("Piton", new Vector3(2.5f, 14.6f, 4.5f), 3, s);
        Pickup("DoubleSaut", new Vector3(2.5f, 14.6f, 5.5f), 1, s);
    }

    // C. Vertical tunnel: 1.8 x 1.8 m interior, centred at (x = 0, z = 7), from 14 to 32 m.
    private static void BuildTunnel()
    {
        Transform s = Group("C_Tunnel");
        const float inner = 1.8f, wall = 0.3f, bottom = 14f, top = 32f, cz = 7f;
        float h = top - bottom, cy = bottom + h / 2f, half = inner / 2f + wall / 2f, full = inner + 2f * wall;

        Box("Mur_Fond", new Vector3(0f, cy, cz + half), new Vector3(full, h, wall), tunnelMat, s);
        Box("Mur_Gauche", new Vector3(-half, cy, cz), new Vector3(wall, h, inner), tunnelMat, s);
        Box("Mur_Droit", new Vector3(half, cy, cz), new Vector3(wall, h, inner), tunnelMat, s);

        // Front wall with a doorway (1.2 m wide, 2.4 m high) to enter from the plateau.
        const float doorW = 1.2f, doorH = 2.4f;
        float sideW = (full - doorW) / 2f;
        Box("Mur_Avant_G", new Vector3(-(doorW / 2f + sideW / 2f), cy, cz - half), new Vector3(sideW, h, wall), tunnelMat, s);
        Box("Mur_Avant_D", new Vector3(doorW / 2f + sideW / 2f, cy, cz - half), new Vector3(sideW, h, wall), tunnelMat, s);
        float lintelH = h - doorH;
        Box("Mur_Avant_Haut", new Vector3(0f, bottom + doorH + lintelH / 2f, cz - half), new Vector3(doorW, lintelH, wall), tunnelMat, s);

        // Spiral holds: switch to the next wall every 3 rows (back -> right -> front -> left).
        float face = inner / 2f - 0.08f; // Just in front of the inner face.
        int row = 0;
        for (float y = bottom + 1f; y < top - 0.3f; y += 0.5f, row++)
        {
            int side = (row / 3) % 4;
            if (side == 2 && y < bottom + doorH + 0.4f) side = 0; // No holds floating over the doorway opening.
            float a = Rand(-0.55f, 0.15f), b = a + 0.5f;
            switch (side)
            {
                case 0: Hold(new Vector3(a, y, cz + face), s); Hold(new Vector3(b, y + 0.15f, cz + face), s); break;
                case 1: Hold(new Vector3(face, y, cz + a), s); Hold(new Vector3(face, y + 0.15f, cz + b), s); break;
                case 2: Hold(new Vector3(a, y, cz - face), s); Hold(new Vector3(b, y + 0.15f, cz - face), s); break;
                default: Hold(new Vector3(-face, y, cz + a), s); Hold(new Vector3(-face, y + 0.15f, cz + b), s); break;
            }
        }

        // Small corner ledges to catch a breath (and to catch oneself when falling).
        Ledge("Coin_20m", new Vector3(-0.6f, 20f, cz + 0.6f), new Vector3(0.6f, 0.15f, 0.6f), s);
        Ledge("Coin_26m", new Vector3(0.6f, 26f, cz - 0.6f), new Vector3(0.6f, 0.15f, 0.6f), s);
    }

    // D. Platform at the tunnel exit (32 m), on the right-hand side.
    private static void BuildTopPlatform()
    {
        Transform s = Group("D_PlateformeHaute");
        Box("Plateforme", new Vector3(4.35f, 31.85f, 8f), new Vector3(6.3f, 0.3f, 6f), ledgeMat, s); // Flush against the tunnel's right wall (x = 1.2).
        CheckpointZone("Checkpoint_32m", new Vector3(4.5f, 32f, 7f), s);
        Pickup("Piton", new Vector3(6f, 32.6f, 6f), 3, s);
        Pickup("DoubleSaut", new Vector3(6.5f, 32.6f, 7f), 1, s);
    }

    // E. Final pillar: front face at z = 11, from 32 to 50 m. F. Summit.
    private static void BuildPillar()
    {
        Transform s = Group("E_Pilier");
        const float px = 4.5f, faceZ = 11f, bottom = 32f, top = 50f;
        Box("Pilier", new Vector3(px, (bottom + top) / 2f, faceZ + 1.5f), new Vector3(3f, top - bottom, 3f), wallMat, s);

        // More widely spaced holds (0.7 m), with a hold-free GAP between 38 and 40.5 m:
        // a piton, the bar or the double jump is required to get past it.
        float pathX = px;
        for (float y = bottom + 0.9f; y < top - 0.3f; y += 0.7f)
        {
            if (y > 38f && y < 40.5f) continue;
            pathX = Mathf.Clamp(pathX + Rand(-0.5f, 0.5f), px - 1.1f, px + 1.1f);
            Hold(new Vector3(pathX, y, faceZ - 0.08f), s);
            // Optional second hold, randomly left or right of the first one.
            if (rng.NextDouble() < 0.5) Hold(new Vector3(pathX + (rng.NextDouble() < 0.5 ? -0.45f : 0.45f), y + 0.25f, faceZ - 0.08f), s);
        }

        // Catch ledges every ~5 m (wide, so they are easy to grab while falling).
        Ledge("Rattrapage_36m", new Vector3(px, 36f, faceZ - 0.4f), new Vector3(3f, 0.2f, 0.8f), s);
        Ledge("Rattrapage_41m", new Vector3(px, 41f, faceZ - 0.4f), new Vector3(3f, 0.2f, 0.8f), s);
        Ledge("Rattrapage_46m", new Vector3(px, 46f, faceZ - 0.4f), new Vector3(3f, 0.2f, 0.8f), s);

        // Floating holds: an alternative route from the platform (requires jumping).
        Hold(new Vector3(1.5f, 34f, 9.5f), s);
        Hold(new Vector3(1.2f, 35.5f, 10f), s);
        Hold(new Vector3(1.8f, 37f, 10.3f), s);

        // Monster zone starts at 34 m so the 32 m platform remains a safe spot.
        Zone("Zone_Monstres_Pilier", new Vector3(px, 43.5f, 7.5f), new Vector3(10f, 19f, 7f), s);
        Spawner("Monstres_Pilier", new Vector3(px, 42f, 7f), 2, s);

        // F. Summit
        Transform f = Group("F_Sommet");
        CheckpointZone("Checkpoint_Sommet", new Vector3(px, top, faceZ + 1.5f), f);
        GameObject pole = Primitive(PrimitiveType.Cylinder, "Drapeau_Mat", new Vector3(px + 1f, top + 1f, faceZ + 2.5f), new Vector3(0.08f, 1f, 0.08f), flagMat, f);
        Object.DestroyImmediate(pole.GetComponent<Collider>());
        GameObject flag = Primitive(PrimitiveType.Cube, "Drapeau", new Vector3(px + 1.4f, top + 1.7f, faceZ + 2.5f), new Vector3(0.8f, 0.5f, 0.05f), flagMat, f);
        Object.DestroyImmediate(flag.GetComponent<Collider>());
    }

    // ------------------------------------------------------------------
    //  Building blocks
    // ------------------------------------------------------------------

    // Creates an empty section container under the map root.
    private static Transform Group(string name)
    {
        var g = new GameObject(name).transform;
        g.SetParent(root, false);
        return g;
    }

    // Creates a primitive at a world position with the given scale and material.
    private static GameObject Primitive(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent != null ? parent : root, false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    /// <summary>Creates a solid block (wall, floor, platform).</summary>
    private static GameObject Box(string name, Vector3 center, Vector3 size, Material mat, Transform parent = null)
        => Primitive(PrimitiveType.Cube, name, center, size, mat, parent);

    /// <summary>Creates a flat (beige) ledge; it can be grabbed thanks to ClimbHand's "flat surfaces" support.</summary>
    private static GameObject Ledge(string name, Vector3 center, Vector3 size, Transform parent)
        => Box(name, center, size, ledgeMat, parent);

    // Instantiates the hold prefab (kept as a prefab link) at a world position with a random rotation.
    private static void Hold(Vector3 pos, Transform parent)
    {
        var h = (GameObject)PrefabUtility.InstantiatePrefab(holdPrefab, parent);
        h.transform.position = pos;
        h.transform.rotation = Quaternion.Euler(Rand(0f, 360f), Rand(0f, 360f), Rand(0f, 360f));
    }

    // Creates a checkpoint: a 2 m trigger box standing on the floor plus a visual pad.
    private static void CheckpointZone(string name, Vector3 floorCenter, Transform parent)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = floorCenter;
        var box = g.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 1f, 0f);
        box.size = new Vector3(2f, 2f, 2f);
        g.AddComponent<Checkpoint>();

        // Visual: a flat disc on the floor (turns green once the checkpoint is activated).
        GameObject pad = Primitive(PrimitiveType.Cylinder, "Pad", floorCenter + Vector3.up * 0.02f, new Vector3(1.5f, 0.02f, 1.5f), padMat, g.transform);
        Object.DestroyImmediate(pad.GetComponent<Collider>());
    }

    // Creates an ItemPickup for the prefab "Item_<itemName>" (warns and skips if it does not exist).
    private static void Pickup(string itemName, Vector3 pos, int amount, Transform parent)
    {
        var item = AssetDatabase.LoadAssetAtPath<Item>(ItemsFolder + "Item_" + itemName + ".prefab");
        if (item == null) { Debug.LogWarning("Objet introuvable : Item_" + itemName); return; }
        var g = new GameObject("Ramasser_" + itemName);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        var p = g.AddComponent<ItemPickup>();
        var so = new SerializedObject(p);
        so.FindProperty("itemPrefab").objectReferenceValue = item;
        so.FindProperty("amount").intValue = amount;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Creates a monster zone (invisible trigger box): monsters only hunt while the player is inside it.</summary>
    private static void Zone(string name, Vector3 center, Vector3 size, Transform parent)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = center;
        var box = g.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;
        g.AddComponent<MonsterZone>();
    }

    // Creates a MonsterSpawner that spawns `count` flying monsters at the given position.
    private static void Spawner(string name, Vector3 pos, int count, Transform parent)
    {
        var monster = AssetDatabase.LoadAssetAtPath<Monster>(MonsterPrefabPath);
        if (monster == null) { Debug.LogWarning("Monstre introuvable : " + MonsterPrefabPath); return; }
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        var sp = g.AddComponent<MonsterSpawner>();
        var so = new SerializedObject(sp);
        so.FindProperty("monsterPrefab").objectReferenceValue = monster;
        so.FindProperty("count").intValue = count;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Moves the player rig (found through its ClimbingLocomotion component) to the start position, with Undo.
    private static void PlacePlayer(Vector3 pos)
    {
        var player = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (player == null) { Debug.LogWarning("Pas de joueur (ClimbingLocomotion) dans la scène."); return; }
        Undo.RecordObject(player.transform, "Placer le joueur");
        player.transform.SetPositionAndRotation(pos, Quaternion.identity);
    }

    // Creates or updates the map materials (URP Lit, flat colours) in the map materials folder.
    private static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder("Assets/Asset/Climbing", "Map");
        wallMat   = Mat("M_Map_Mur",        new Color(0.55f, 0.55f, 0.58f));
        ledgeMat  = Mat("M_Map_Rebord",     new Color(0.85f, 0.75f, 0.55f));
        tunnelMat = Mat("M_Map_Tunnel",     new Color(0.45f, 0.42f, 0.4f));
        padMat    = Mat("M_Map_Checkpoint", new Color(0.75f, 0.75f, 0.75f));
        flagMat   = Mat("M_Map_Drapeau",    new Color(1f, 0.25f, 0.2f));
    }

    // Loads the material asset or creates it, then (re)applies its base colour.
    private static Material Mat(string name, Color color)
    {
        string path = MaterialsFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    // Seeded uniform random float in [min, max).
    private static float Rand(float min, float max) => min + (float)rng.NextDouble() * (max - min);
}
