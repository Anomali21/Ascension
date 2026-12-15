using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// CONSTRUIT LA MAP DE TEST "TOUR" dans la scène ouverte (menu Escalade > Construire la map de test).
/// Tout est rangé sous un objet "Map_Tour" : relancer le menu le supprime et le reconstruit.
///
/// Parcours (le joueur part en bas, face au mur) :
///   A. Grand mur (0 -> 14 m) avec des prises en zigzag + 2 rebords pour se reposer.
///   B. Plateau (14 m) : checkpoint, objets à ramasser, entrée du TUNNEL.
///   C. Tunnel vertical (14 -> 32 m) : prises en spirale sur les 4 murs intérieurs, petits rebords dans les coins.
///   D. Plateforme haute (32 m) : checkpoint, objets.
///   E. Pilier final (32 -> 50 m) : prises plus rares, un TROU sans prise (piton / barre / double saut !),
///      rebords de rattrapage tous les ~5 m, prises flottantes, monstres volants.
///   F. Sommet (50 m) : checkpoint + drapeau.
///
/// Les couleurs : gris = mur, beige = rebord plat (on peut s'y accrocher et s'y reposer),
///                vert/gris = checkpoint, cube qui tourne = objet à ramasser.
/// </summary>
public static class ClimbingMapBuilder
{
    private const string RootName = "Map_Tour";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";
    private const string MonsterPrefabPath = "Assets/Asset/Prefab/Monsters/FlyingMonster.prefab";
    private const string ItemsFolder = "Assets/Asset/Prefab/Items/";
    private const string MaterialsFolder = "Assets/Asset/Climbing/Map";

    private static Transform root;
    private static GameObject holdPrefab;
    private static Material wallMat, ledgeMat, tunnelMat, padMat, flagMat;
    private static System.Random rng;

    [MenuItem("Escalade/Construire la map de test (tour)")]
    public static void Build()
    {
        rng = new System.Random(42); // même "hasard" à chaque fois : la map est toujours identique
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
    //  Objets à tester (au départ, à gauche et à droite) + marteau d'office
    // ------------------------------------------------------------------

    private const string TestItemsRootName = "Objets_A_Tester";
    private static readonly Vector3 PlayerStart = new Vector3(0f, 0f, 0.5f);

    /// <summary>
    /// Pose les objets à ramasser de part et d'autre du départ (rangés sous "Objets_A_Tester",
    /// relancer = reconstruire) et donne le marteau seul au départ.
    /// Ne touche PAS à la map (Map_Tour).
    /// </summary>
    [MenuItem("Escalade/Placer les objets à tester (gauche - droite)")]
    public static void BuildTestItems()
    {
        GameObject old = GameObject.Find(TestItemsRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        var group = new GameObject(TestItemsRootName).transform;
        Undo.RegisterCreatedObjectUndo(group.gameObject, "Objets à tester");

        // À gauche du départ.
        TestItem("Piton",      new Vector3(-3.0f, 1.1f, 0.5f), 5, group);
        TestItem("DoubleSaut", new Vector3(-4.2f, 1.1f, 0.5f), 0, group);
        // À droite du départ.
        TestItem("Barre",      new Vector3(1.8f, 1.1f, 0.5f), 0, group);
        TestItem("Jet",        new Vector3(3.0f, 1.1f, 0.5f), 2, group);

        GameScenesBuilder.SetStartingItems("Marteau");
        EditorSceneManager.MarkSceneDirty(group.gameObject.scene);
        Debug.Log("[ClimbingMapBuilder] Objets à tester placés (marteau d'office dans l'inventaire).");
    }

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
        so.FindProperty("respawnDelay").floatValue = 5f; // on peut le reprendre vite pour retester
        so.ApplyModifiedPropertiesWithoutUndo();

        // Nom de l'objet au-dessus, tourné vers le point de départ.
        var label = new GameObject("Nom");
        label.transform.SetParent(g.transform, false);
        label.transform.localPosition = Vector3.up * 0.45f;
        Vector3 look = label.transform.position - (PlayerStart + Vector3.up * 1.6f);
        look.y = 0f;
        label.transform.rotation = Quaternion.LookRotation(look);
        var tm = label.AddComponent<TextMesh>();
        tm.text = item.DisplayName;
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        tm.fontSize = 64;
        tm.characterSize = 0.012f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = new Color(1f, 0.9f, 0.6f);
    }

    // ------------------------------------------------------------------
    //  Sections
    // ------------------------------------------------------------------

    // A. Mur de départ : face avant en z = 3, de 0 à 14 m.
    private static void BuildMainWall()
    {
        Transform s = Group("A_MurPrincipal");
        Box("Mur", new Vector3(0f, 7f, 3.5f), new Vector3(8f, 14f, 1f), wallMat, s);

        // Prises en zigzag : 2 prises par rangée autour d'un "chemin" qui serpente.
        float pathX = 0f;
        for (float y = 0.9f; y < 13.8f; y += 0.5f)
        {
            pathX = Mathf.Clamp(pathX + Rand(-0.6f, 0.6f), -2.6f, 2.6f);
            Hold(new Vector3(pathX - 0.35f, y, 2.92f), s);
            Hold(new Vector3(pathX + 0.35f, y + 0.2f, 2.92f), s);
        }

        // Rebords pour se reposer (plats -> on s'y accroche et les mains fatiguent moins).
        Ledge("Rebord_4m", new Vector3(-2.5f, 4.5f, 2.7f), new Vector3(2f, 0.2f, 0.6f), s);
        Ledge("Rebord_9m", new Vector3(2.5f, 9f, 2.7f), new Vector3(2f, 0.2f, 0.6f), s);

        // Zone du monstre : seulement DEVANT le grand mur (pas sur le plateau ni dans le tunnel).
        Zone("Zone_Monstres_Mur", new Vector3(0f, 7.5f, -1.25f), new Vector3(12f, 17f, 9.5f), s);
        Spawner("Monstres_Mur", new Vector3(0f, 8f, -1.5f), 1, s);
    }

    // B. Plateau au sommet du mur (14 m).
    private static void BuildPlateau()
    {
        Transform s = Group("B_Plateau");
        Box("Plateau", new Vector3(0f, 13.85f, 6.75f), new Vector3(8f, 0.3f, 5.5f), ledgeMat, s); // commence derrière le mur (z = 4) : pas de chevauchement
        CheckpointZone("Checkpoint_14m", new Vector3(-2.5f, 14f, 5f), s);
        Pickup("Piton", new Vector3(2.5f, 14.6f, 4.5f), 3, s);
        Pickup("Jet", new Vector3(2.5f, 14.6f, 5.5f), 1, s);
    }

    // C. Tunnel vertical : intérieur 1,8 x 1,8 m, centré en (0, z = 7), de 14 à 32 m.
    private static void BuildTunnel()
    {
        Transform s = Group("C_Tunnel");
        const float inner = 1.8f, wall = 0.3f, bottom = 14f, top = 32f, cz = 7f;
        float h = top - bottom, cy = bottom + h / 2f, half = inner / 2f + wall / 2f, full = inner + 2f * wall;

        Box("Mur_Fond", new Vector3(0f, cy, cz + half), new Vector3(full, h, wall), tunnelMat, s);
        Box("Mur_Gauche", new Vector3(-half, cy, cz), new Vector3(wall, h, inner), tunnelMat, s);
        Box("Mur_Droit", new Vector3(half, cy, cz), new Vector3(wall, h, inner), tunnelMat, s);

        // Mur avant avec une porte (1,2 m de large, 2,4 m de haut) pour entrer depuis le plateau.
        const float doorW = 1.2f, doorH = 2.4f;
        float sideW = (full - doorW) / 2f;
        Box("Mur_Avant_G", new Vector3(-(doorW / 2f + sideW / 2f), cy, cz - half), new Vector3(sideW, h, wall), tunnelMat, s);
        Box("Mur_Avant_D", new Vector3(doorW / 2f + sideW / 2f, cy, cz - half), new Vector3(sideW, h, wall), tunnelMat, s);
        float lintelH = h - doorH;
        Box("Mur_Avant_Haut", new Vector3(0f, bottom + doorH + lintelH / 2f, cz - half), new Vector3(doorW, lintelH, wall), tunnelMat, s);

        // Prises en spirale : on change de mur toutes les 3 rangées (fond -> droite -> avant -> gauche).
        float face = inner / 2f - 0.08f; // juste devant la face intérieure
        int row = 0;
        for (float y = bottom + 1f; y < top - 0.3f; y += 0.5f, row++)
        {
            int side = (row / 3) % 4;
            if (side == 2 && y < bottom + doorH + 0.4f) side = 0; // pas de prises au-dessus du vide de la porte
            float a = Rand(-0.55f, 0.15f), b = a + 0.5f;
            switch (side)
            {
                case 0: Hold(new Vector3(a, y, cz + face), s); Hold(new Vector3(b, y + 0.15f, cz + face), s); break;
                case 1: Hold(new Vector3(face, y, cz + a), s); Hold(new Vector3(face, y + 0.15f, cz + b), s); break;
                case 2: Hold(new Vector3(a, y, cz - face), s); Hold(new Vector3(b, y + 0.15f, cz - face), s); break;
                default: Hold(new Vector3(-face, y, cz + a), s); Hold(new Vector3(-face, y + 0.15f, cz + b), s); break;
            }
        }

        // Petits rebords dans les coins pour souffler (et se rattraper en cas de chute).
        Ledge("Coin_20m", new Vector3(-0.6f, 20f, cz + 0.6f), new Vector3(0.6f, 0.15f, 0.6f), s);
        Ledge("Coin_26m", new Vector3(0.6f, 26f, cz - 0.6f), new Vector3(0.6f, 0.15f, 0.6f), s);
    }

    // D. Plateforme à la sortie du tunnel (32 m), sur la droite.
    private static void BuildTopPlatform()
    {
        Transform s = Group("D_PlateformeHaute");
        Box("Plateforme", new Vector3(4.35f, 31.85f, 8f), new Vector3(6.3f, 0.3f, 6f), ledgeMat, s); // collée au mur droit du tunnel (x = 1,2)
        CheckpointZone("Checkpoint_32m", new Vector3(4.5f, 32f, 7f), s);
        Pickup("Piton", new Vector3(6f, 32.6f, 6f), 3, s);
        Pickup("Jet", new Vector3(6.5f, 32.6f, 7f), 1, s);
    }

    // E. Pilier final : face avant en z = 11, de 32 à 50 m. F. Sommet.
    private static void BuildPillar()
    {
        Transform s = Group("E_Pilier");
        const float px = 4.5f, faceZ = 11f, bottom = 32f, top = 50f;
        Box("Pilier", new Vector3(px, (bottom + top) / 2f, faceZ + 1.5f), new Vector3(3f, top - bottom, 3f), wallMat, s);

        // Prises plus espacées (0,7 m), avec un TROU sans prise entre 38 et 40,5 m :
        // il faut un piton, la barre ou le double saut pour passer.
        float pathX = px;
        for (float y = bottom + 0.9f; y < top - 0.3f; y += 0.7f)
        {
            if (y > 38f && y < 40.5f) continue;
            pathX = Mathf.Clamp(pathX + Rand(-0.5f, 0.5f), px - 1.1f, px + 1.1f);
            Hold(new Vector3(pathX, y, faceZ - 0.08f), s);
            if (rng.NextDouble() < 0.5) Hold(new Vector3(pathX + (rng.NextDouble() < 0.5 ? -0.45f : 0.45f), y + 0.25f, faceZ - 0.08f), s);
        }

        // Rebords de rattrapage tous les ~5 m (larges : faciles à attraper en tombant).
        Ledge("Rattrapage_36m", new Vector3(px, 36f, faceZ - 0.4f), new Vector3(3f, 0.2f, 0.8f), s);
        Ledge("Rattrapage_41m", new Vector3(px, 41f, faceZ - 0.4f), new Vector3(3f, 0.2f, 0.8f), s);
        Ledge("Rattrapage_46m", new Vector3(px, 46f, faceZ - 0.4f), new Vector3(3f, 0.2f, 0.8f), s);

        // Prises flottantes : une route alternative depuis la plateforme (il faut sauter !).
        Hold(new Vector3(1.5f, 34f, 9.5f), s);
        Hold(new Vector3(1.2f, 35.5f, 10f), s);
        Hold(new Vector3(1.8f, 37f, 10.3f), s);

        // Zone à partir de 34 m : la plateforme de 32 m reste un endroit sûr.
        Zone("Zone_Monstres_Pilier", new Vector3(px, 43.5f, 7.5f), new Vector3(10f, 19f, 7f), s);
        Spawner("Monstres_Pilier", new Vector3(px, 42f, 7f), 2, s);

        // F. Sommet
        Transform f = Group("F_Sommet");
        CheckpointZone("Checkpoint_Sommet", new Vector3(px, top, faceZ + 1.5f), f);
        GameObject pole = Primitive(PrimitiveType.Cylinder, "Drapeau_Mat", new Vector3(px + 1f, top + 1f, faceZ + 2.5f), new Vector3(0.08f, 1f, 0.08f), flagMat, f);
        Object.DestroyImmediate(pole.GetComponent<Collider>());
        GameObject flag = Primitive(PrimitiveType.Cube, "Drapeau", new Vector3(px + 1.4f, top + 1.7f, faceZ + 2.5f), new Vector3(0.8f, 0.5f, 0.05f), flagMat, f);
        Object.DestroyImmediate(flag.GetComponent<Collider>());
    }

    // ------------------------------------------------------------------
    //  Briques de construction
    // ------------------------------------------------------------------

    private static Transform Group(string name)
    {
        var g = new GameObject(name).transform;
        g.SetParent(root, false);
        return g;
    }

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

    /// <summary>Un bloc solide (mur, sol, plateforme).</summary>
    private static GameObject Box(string name, Vector3 center, Vector3 size, Material mat, Transform parent = null)
        => Primitive(PrimitiveType.Cube, name, center, size, mat, parent);

    /// <summary>Un rebord plat (beige) : on peut s'y accrocher grâce aux "surfaces plates" de ClimbHand.</summary>
    private static GameObject Ledge(string name, Vector3 center, Vector3 size, Transform parent)
        => Box(name, center, size, ledgeMat, parent);

    private static void Hold(Vector3 pos, Transform parent)
    {
        var h = (GameObject)PrefabUtility.InstantiatePrefab(holdPrefab, parent);
        h.transform.position = pos;
        h.transform.rotation = Quaternion.Euler(Rand(0f, 360f), Rand(0f, 360f), Rand(0f, 360f));
    }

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

        // Visuel : un disque plat au sol (il devient vert une fois activé).
        GameObject pad = Primitive(PrimitiveType.Cylinder, "Pad", floorCenter + Vector3.up * 0.02f, new Vector3(1.5f, 0.02f, 1.5f), padMat, g.transform);
        Object.DestroyImmediate(pad.GetComponent<Collider>());
    }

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

    /// <summary>Une zone de monstres (boîte invisible) : ils ne chassent que si le joueur y est.</summary>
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

    private static void PlacePlayer(Vector3 pos)
    {
        var player = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (player == null) { Debug.LogWarning("Pas de joueur (ClimbingLocomotion) dans la scène."); return; }
        Undo.RecordObject(player.transform, "Placer le joueur");
        player.transform.SetPositionAndRotation(pos, Quaternion.identity);
    }

    private static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder("Assets/Asset/Climbing", "Map");
        wallMat   = Mat("M_Map_Mur",        new Color(0.55f, 0.55f, 0.58f));
        ledgeMat  = Mat("M_Map_Rebord",     new Color(0.85f, 0.75f, 0.55f));
        tunnelMat = Mat("M_Map_Tunnel",     new Color(0.45f, 0.42f, 0.4f));
        padMat    = Mat("M_Map_Checkpoint", new Color(0.75f, 0.75f, 0.75f));
        flagMat   = Mat("M_Map_Drapeau",    new Color(1f, 0.25f, 0.2f));
    }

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

    private static float Rand(float min, float max) => min + (float)rng.NextDouble() * (max - min);
}
