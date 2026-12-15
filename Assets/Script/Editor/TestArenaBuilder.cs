using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// AIRE D'ESSAIS (menu Escalade > Construire l'aire d'essais) : une place où tout se teste.
/// Construit dans la scène ouverte sous "Aire_Essais" (relancer = reconstruire).
///
/// Le joueur part au centre. Autour de lui, des zones numérotées avec un panneau et une lampe :
///   1. Prises & endurance        : mur avec plein de prises, rebords, dalles remplir/vider l'endurance.
///   2. Surfaces plates & hissage : blocs de 1,2 / 2 / 3 m, pentes à 20°, 35° et 50°.
///   3. Objets                    : tous les objets à ramasser, un mur nu (piton), un mur lointain (barre).
///   4. Chute                     : tour de 20 m + dalle "monter en haut" (jet, double saut, rattrapage).
///   5. Monstres                  : mannequin (marteau), dalles pour faire apparaître chaque monstre.
///   6. Salle du monstre à tentacules : salle fermée (sa ZONE), prises aux murs et au plafond.
///   7. Effets & mort             : dalles coup léger / coup fort / mort.
/// Les dalles se déclenchent en marchant dessus (PC et VR).
/// </summary>
public static class TestArenaBuilder
{
    private const string RootName = "Aire_Essais";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";
    private const string MonstersFolder = "Assets/Asset/Prefab/Monsters/";
    private const string ItemsFolder = "Assets/Asset/Prefab/Items/";
    private const string MatFolder = "Assets/Asset/Climbing/Map";

    private static readonly string[] AllItems = { "Piton", "DoubleSaut", "Barre", "Jet", "Marteau" };

    private static Transform root;
    private static GameObject holdPrefab;
    private static Material wallMat, ledgeMat, padMat, padHitMat, padGoodMat;
    private static Font font;

    [MenuItem("Escalade/Construire l'aire d'essais")]
    public static void Build()
    {
        holdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoldPrefabPath);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CreateMaterials();

        GameObject old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Aire d'essais");

        Box("Sol", new Vector3(0f, -0.5f, 0f), new Vector3(70f, 1f, 70f), AssetDatabase.LoadAssetAtPath<Material>("Assets/Asset/Climbing/Map/M_Map_Sol.mat") ?? wallMat, root);
        Label("AIRE D'ESSAIS\nmarche sur les dalles pour tester", new Vector3(0f, 3f, 3f), 0.25f, root);
        ZoneLight(Vector3.zero + Vector3.up * 4f, root, 8f);
        Checkpoint(Vector3.zero, root);

        Zone1_Holds(new Vector3(-12f, 0f, 10f));
        Zone2_Flat(new Vector3(-3f, 0f, 12f));
        Zone3_Items(new Vector3(7f, 0f, 10f));
        Zone4_Fall(new Vector3(16f, 0f, 0f));
        Zone5_Monsters(new Vector3(-14f, 0f, -8f));
        Zone6_TentacleRoom(new Vector3(0f, 0f, -16f));
        Zone7_Effects(new Vector3(12f, 0f, -12f));

        var player = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (player != null)
        {
            Undo.RecordObject(player.transform, "Placer le joueur");
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log("[TestArenaBuilder] Aire d'essais construite.");
    }

    // ------------------------------------------------------------------
    //  Zones
    // ------------------------------------------------------------------

    private static void Zone1_Holds(Vector3 o)
    {
        Transform z = Group("1_Prises_Endurance", o);
        Label("1. PRISES & ENDURANCE", o + new Vector3(0f, 9.5f, 0f), 0.3f, z);
        ZoneLight(o + new Vector3(0f, 5f, -3f), z, 12f);
        // Mur 6 x 8 m, face vers -z (vers le centre... le joueur arrive par le bas).
        Box("Mur", o + new Vector3(0f, 4f, 0.5f), new Vector3(6f, 8f, 1f), wallMat, z);
        for (float y = 0.8f; y < 7.8f; y += 0.5f)
            for (float x = -2.5f; x <= 2.5f; x += 0.7f)
                Hold(o + new Vector3(x + ((int)(y * 2) % 2) * 0.35f, y, -0.08f), z);
        Box("Rebord_3m", o + new Vector3(-2f, 3f, -0.3f), new Vector3(1.5f, 0.2f, 0.6f), ledgeMat, z);
        Box("Rebord_6m", o + new Vector3(2f, 6f, -0.3f), new Vector3(1.5f, 0.2f, 0.6f), ledgeMat, z);
        Pad("Remplir l'endurance", DebugPad.PadAction.RemplirEndurance, o + new Vector3(-1.5f, 0f, -3f), padGoodMat, z);
        Pad("Vider l'endurance", DebugPad.PadAction.ViderEndurance, o + new Vector3(1.5f, 0f, -3f), padHitMat, z);
    }

    private static void Zone2_Flat(Vector3 o)
    {
        Transform z = Group("2_Surfaces_Plates", o);
        Label("2. SURFACES PLATES & HISSAGE\nattrape le dessus, hisse-toi, lâche", o + new Vector3(0f, 5f, 0f), 0.25f, z);
        ZoneLight(o + new Vector3(0f, 5f, -3f), z, 12f);
        Box("Bloc_1m2", o + new Vector3(-3f, 0.6f, 0f), new Vector3(2f, 1.2f, 2f), ledgeMat, z);
        Box("Bloc_2m", o + new Vector3(0f, 1f, 0f), new Vector3(2f, 2f, 2f), ledgeMat, z);
        Box("Bloc_3m", o + new Vector3(3f, 1.5f, 0f), new Vector3(2f, 3f, 2f), ledgeMat, z);
        // Pentes : 20° (attrapable), 35° (limite), 50° (trop raide).
        Ramp("Pente_20", o + new Vector3(-3f, 1f, 4f), 20f, z);
        Ramp("Pente_35", o + new Vector3(0f, 1f, 4f), 35f, z);
        Ramp("Pente_50", o + new Vector3(3f, 1f, 4f), 50f, z);
        Label("20°", o + new Vector3(-3f, 2.6f, 4f), 0.2f, z);
        Label("35°", o + new Vector3(0f, 2.6f, 4f), 0.2f, z);
        Label("50°", o + new Vector3(3f, 2.6f, 4f), 0.2f, z);
    }

    private static void Zone3_Items(Vector3 o)
    {
        Transform z = Group("3_Objets", o);
        Label("3. OBJETS\nramasse-les (ils reviennent après 3 s)", o + new Vector3(0f, 5f, -2f), 0.25f, z);
        ZoneLight(o + new Vector3(0f, 5f, -2f), z, 12f);
        for (int i = 0; i < AllItems.Length; i++)
            Pickup(AllItems[i], o + new Vector3(-3f + i * 1.5f, 1.2f, -3f), z);
        Box("Mur_Nu_Piton", o + new Vector3(0f, 4f, 1f), new Vector3(6f, 8f, 1f), wallMat, z);
        Label("mur sans prise : plante des pitons !", o + new Vector3(0f, 2.5f, 0.4f), 0.15f, z);
        Box("Mur_Lointain_Barre", o + new Vector3(0f, 5f, 20f), new Vector3(10f, 10f, 1f), wallMat, z);
        Label("cible pour la barre (20 m)", o + new Vector3(0f, 10.8f, 19.4f), 0.3f, z);
        ZoneLight(o + new Vector3(0f, 6f, 16f), z, 10f);
    }

    private static void Zone4_Fall(Vector3 o)
    {
        Transform z = Group("4_Chute", o);
        Label("4. CHUTE\njet, double saut, rattrapage", o + new Vector3(-3f, 4f, 0f), 0.25f, z);
        ZoneLight(o + new Vector3(-3f, 5f, 0f), z, 12f);
        Box("Tour", o + new Vector3(2f, 10f, 0f), new Vector3(3f, 20f, 3f), wallMat, z);
        // Prises sur la face ouest (vers le centre) et rebords de rattrapage.
        for (float y = 0.8f; y < 19.6f; y += 0.6f) Hold(o + new Vector3(0.42f, y, ((int)(y * 3) % 2 == 0) ? -0.4f : 0.4f), z);
        Box("Rattrapage_6m", o + new Vector3(0.2f, 6f, 0f), new Vector3(0.6f, 0.2f, 2.5f), ledgeMat, z);
        Box("Rattrapage_12m", o + new Vector3(0.2f, 12f, 0f), new Vector3(0.6f, 0.2f, 2.5f), ledgeMat, z);
        var top = new GameObject("Haut_Tour").transform;
        top.SetParent(z, false);
        top.position = o + new Vector3(2f, 20.05f, 0f);
        ZoneLight(o + new Vector3(2f, 22f, 0f), z, 8f);
        Pad("Monter en haut de la tour", DebugPad.PadAction.Teleporter, o + new Vector3(-3f, 0f, -2.5f), padMat, z, target: top);
    }

    private static void Zone5_Monsters(Vector3 o)
    {
        Transform z = Group("5_Monstres", o);
        Label("5. MONSTRES\nmarteau sur le mannequin", o + new Vector3(0f, 4.5f, 0f), 0.25f, z);
        ZoneLight(o + new Vector3(0f, 5f, 0f), z, 14f);

        // Mannequin
        var dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        dummy.name = "Mannequin";
        dummy.transform.SetParent(z, false);
        dummy.transform.position = o + new Vector3(0f, 1.2f, 2f);
        dummy.transform.localScale = new Vector3(0.7f, 0.8f, 0.7f);
        dummy.GetComponent<Collider>().isTrigger = true;
        dummy.GetComponent<Renderer>().sharedMaterial = padHitMat;
        dummy.AddComponent<TrainingDummy>();
        Label("Mannequin", dummy.transform.position + Vector3.up * 1.3f, 0.15f, dummy.transform);

        // Dalles pour faire apparaître les monstres (dans une zone de monstres de 16 x 10 x 16 m).
        Zone("Zone_Monstres", o + new Vector3(0f, 4f, -1f), new Vector3(16f, 10f, 14f), z);
        var flySpot = new GameObject("Apparition_Volant").transform;
        flySpot.SetParent(z, false); flySpot.position = o + new Vector3(-3f, 3f, 4f);
        var tentSpot = new GameObject("Apparition_Tentacules").transform;
        tentSpot.SetParent(z, false); tentSpot.position = o + new Vector3(4f, 0.5f, 4f);
        Pad("Monstre volant", DebugPad.PadAction.FaireApparaitreMonstre, o + new Vector3(-2.5f, 0f, -3f), padHitMat, z,
            target: flySpot, monster: AssetDatabase.LoadAssetAtPath<Monster>(MonstersFolder + "FlyingMonster.prefab"));
        Pad("Monstre à tentacules", DebugPad.PadAction.FaireApparaitreMonstre, o + new Vector3(2.5f, 0f, -3f), padHitMat, z,
            target: tentSpot, monster: AssetDatabase.LoadAssetAtPath<Monster>(MonstersFolder + "TentacleMonster.prefab"));
        Pad("Recevoir tous les objets", DebugPad.PadAction.DonnerTousLesObjets, o + new Vector3(0f, 0f, -5f), padGoodMat, z);
    }

    private static void Zone6_TentacleRoom(Vector3 o)
    {
        Transform z = Group("6_Salle_Tentacules", o);
        Label("6. SALLE DU MONSTRE A TENTACULES\nil ne sort pas de la salle", o + new Vector3(0f, 6.5f, 4.6f), 0.25f, z);
        // Salle 9 x 5 x 9 m, porte côté nord (vers le centre), trou dans le plafond.
        const float w = 9f, h = 5f, t = 0.4f;
        Box("Mur_Sud", o + new Vector3(0f, h / 2f, -w / 2f), new Vector3(w, h, t), wallMat, z);
        Box("Mur_Ouest", o + new Vector3(-w / 2f, h / 2f, 0f), new Vector3(t, h, w), wallMat, z);
        Box("Mur_Est", o + new Vector3(w / 2f, h / 2f, 0f), new Vector3(t, h, w), wallMat, z);
        Box("Mur_Nord_G", o + new Vector3(-2.75f, h / 2f, w / 2f), new Vector3(3.5f, h, t), wallMat, z);
        Box("Mur_Nord_D", o + new Vector3(2.75f, h / 2f, w / 2f), new Vector3(3.5f, h, t), wallMat, z);
        Box("Linteau", o + new Vector3(0f, 4f, w / 2f), new Vector3(2f, 2f, t), wallMat, z);
        Box("Plafond_G", o + new Vector3(-2.75f, h, 0f), new Vector3(3.5f, t, w), wallMat, z);
        Box("Plafond_D", o + new Vector3(2.75f, h, 0f), new Vector3(3.5f, t, w), wallMat, z);
        Box("Pilier", o + new Vector3(0f, h / 2f, -1f), new Vector3(1f, h, 1f), wallMat, z);
        for (float y = 0.8f; y < 4.6f; y += 0.6f)
        {
            Hold(o + new Vector3(-w / 2f + 0.28f, y, -2f + (y % 1.2f)), z);
            Hold(o + new Vector3(w / 2f - 0.28f, y, 1f - (y % 1.2f)), z);
            Hold(o + new Vector3(1.5f - (y % 1.2f), y, -w / 2f + 0.28f), z);
        }
        ZoneLight(o + new Vector3(0f, 3.5f, 0f), z, 7f, 0.8f, new Color(0.6f, 0.2f, 0.25f)); // lumière rouge inquiétante
        Zone("Zone_Salle", o + new Vector3(0f, h / 2f, 0f), new Vector3(w - 0.4f, h + 0.4f, w - 0.4f), z);
        Spawner(MonstersFolder + "TentacleMonster.prefab", o + new Vector3(2f, 0.5f, -2.5f), z);
    }

    private static void Zone7_Effects(Vector3 o)
    {
        Transform z = Group("7_Effets", o);
        Label("7. EFFETS & MORT", o + new Vector3(0f, 3.5f, 0f), 0.3f, z);
        ZoneLight(o + new Vector3(0f, 4f, 0f), z, 10f);
        Pad("Coup léger", DebugPad.PadAction.CoupLeger, o + new Vector3(-2.5f, 0f, 0f), padHitMat, z);
        Pad("Coup fort", DebugPad.PadAction.CoupFort, o + new Vector3(0f, 0f, 0f), padHitMat, z);
        Pad("Mort", DebugPad.PadAction.Mort, o + new Vector3(2.5f, 0f, 0f), padHitMat, z);
    }

    // ------------------------------------------------------------------
    //  Briques
    // ------------------------------------------------------------------

    private static Transform Group(string name, Vector3 pos)
    {
        var g = new GameObject(name).transform;
        g.SetParent(root, false);
        g.position = pos;
        return g;
    }

    private static GameObject Box(string name, Vector3 center, Vector3 size, Material mat, Transform parent)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.position = center;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    private static void Ramp(string name, Vector3 center, float angle, Transform parent)
    {
        GameObject r = Box(name, center, new Vector3(2f, 0.2f, 3f), ledgeMat, parent);
        r.transform.rotation = Quaternion.Euler(-angle, 0f, 0f); // monte vers le fond
    }

    private static void Hold(Vector3 pos, Transform parent)
    {
        if (holdPrefab == null) return;
        var h = (GameObject)PrefabUtility.InstantiatePrefab(holdPrefab, parent);
        h.transform.position = pos;
    }

    /// <summary>Mettre true pour remettre les panneaux de texte flottants dans l'arène.</summary>
    private const bool ShowLabels = false;

    private static void Label(string text, Vector3 pos, float size, Transform parent)
    {
        if (!ShowLabels) return;
        var go = new GameObject("Panneau");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(pos - new Vector3(0f, pos.y, 0f) == Vector3.zero ? Vector3.forward : new Vector3(pos.x, 0f, pos.z).normalized);
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = size * 0.15f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.95f, 0.9f, 0.75f);
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    private static void ZoneLight(Vector3 pos, Transform parent, float range, float intensity = 1.5f, Color? color = null)
    {
        var go = new GameObject("Lampe_Zone");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = color ?? new Color(1f, 0.8f, 0.55f);
        l.shadows = LightShadows.None;
    }

    private static void Pad(string label, DebugPad.PadAction action, Vector3 pos, Material mat, Transform parent,
                            Transform target = null, Monster monster = null)
    {
        var go = new GameObject("Dalle_" + label);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.name = "Disque";
        visual.transform.SetParent(go.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        visual.transform.localScale = new Vector3(1.4f, 0.02f, 1.4f);
        visual.GetComponent<Renderer>().sharedMaterial = mat;
        Label(label, pos + Vector3.up * 1.2f, 0.12f, go.transform);

        var pad = go.AddComponent<DebugPad>();
        var so = new SerializedObject(pad);
        so.FindProperty("action").enumValueIndex = (int)action;
        so.FindProperty("target").objectReferenceValue = target;
        so.FindProperty("monsterPrefab").objectReferenceValue = monster;
        var items = so.FindProperty("items");
        items.arraySize = AllItems.Length;
        for (int i = 0; i < AllItems.Length; i++)
            items.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Item>(ItemsFolder + "Item_" + AllItems[i] + ".prefab");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Pickup(string itemName, Vector3 pos, Transform parent)
    {
        var item = AssetDatabase.LoadAssetAtPath<Item>(ItemsFolder + "Item_" + itemName + ".prefab");
        if (item == null) return;
        var g = new GameObject("Ramasser_" + itemName);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        var p = g.AddComponent<ItemPickup>();
        var so = new SerializedObject(p);
        so.FindProperty("itemPrefab").objectReferenceValue = item;
        so.FindProperty("respawnDelay").floatValue = 3f;
        so.ApplyModifiedPropertiesWithoutUndo();
        Label(item.DisplayName, pos + Vector3.up * 0.5f, 0.1f, g.transform);
    }

    private static void Checkpoint(Vector3 floor, Transform parent)
    {
        var g = new GameObject("Checkpoint_Depart");
        g.transform.SetParent(parent, false);
        g.transform.position = floor;
        var box = g.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = Vector3.up;
        box.size = new Vector3(3f, 2f, 3f);
        g.AddComponent<global::Checkpoint>();
        var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(pad.GetComponent<Collider>());
        pad.transform.SetParent(g.transform, false);
        pad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        pad.transform.localScale = new Vector3(2f, 0.02f, 2f);
        pad.GetComponent<Renderer>().sharedMaterial = padMat;
    }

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

    private static void Spawner(string prefabPath, Vector3 pos, Transform parent)
    {
        var g = new GameObject("Apparition_Monstre");
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        var sp = g.AddComponent<MonsterSpawner>();
        var so = new SerializedObject(sp);
        so.FindProperty("monsterPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Monster>(prefabPath);
        so.FindProperty("count").intValue = 1;
        so.FindProperty("radius").floatValue = 0.5f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Asset/Climbing", "Map");
        wallMat    = Mat("M_Map_Mur",        new Color(0.55f, 0.55f, 0.58f));
        ledgeMat   = Mat("M_Map_Rebord",     new Color(0.85f, 0.75f, 0.55f));
        padMat     = Mat("M_Map_Checkpoint", new Color(0.75f, 0.75f, 0.75f));
        padHitMat  = Mat("M_Map_DalleRouge", new Color(0.7f, 0.15f, 0.15f));
        padGoodMat = Mat("M_Map_DalleVerte", new Color(0.2f, 0.65f, 0.3f));
    }

    private static Material Mat(string name, Color color)
    {
        string path = MatFolder + "/" + name + ".mat";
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
}
