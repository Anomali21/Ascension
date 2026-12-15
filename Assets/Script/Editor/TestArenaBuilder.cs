using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the test arena (menu Escalade > Construire l'aire d'essais): an open area where every feature can be tested.
/// </summary>
/// <remarks>
/// <para>Built in the currently open scene under "Aire_Essais" (running the menu again rebuilds it, with Undo support).</para>
/// <para>The player starts at the centre (on a checkpoint). Numbered zones surround them, each with a sign and a lamp:</para>
/// <list type="number">
/// <item>Holds &amp; stamina: wall covered with holds, ledges, pads to refill/drain stamina.</item>
/// <item>Flat surfaces &amp; mantling: 1.2 / 2 / 3 m blocks, slopes at 20, 35 and 50 degrees.</item>
/// <item>Items: every pickup, a bare wall (piton) and a distant wall (bar).</item>
/// <item>Falling: 20 m tower plus a "go to the top" pad (jet, double jump, catching a ledge).</item>
/// <item>Monsters: training dummy (hammer) and pads that spawn each monster type.</item>
/// <item>Tentacle monster room: closed room (its monster ZONE) with holds on the walls and ceiling.</item>
/// <item>Effects &amp; death: light hit / heavy hit / death pads.</item>
/// </list>
/// <para>Pads trigger when the player walks onto them (PC and VR). Floating text signs are currently disabled (see <c>ShowLabels</c>).</para>
/// </remarks>
public static class TestArenaBuilder
{
    private const string RootName = "Aire_Essais";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";
    private const string MonstersFolder = "Assets/Asset/Prefab/Monsters/";
    private const string ItemsFolder = "Assets/Asset/Prefab/Items/";
    private const string MatFolder = "Assets/Asset/Climbing/Map";

    // Item prefab name suffixes (Item_xxx): spawned as pickups in zone 3 and assigned to every debug pad's item list.
    private static readonly string[] AllItems = { "Piton", "DoubleSaut", "Barre", "Jet", "Marteau" };

    // Build state shared by the helper methods during a single Build() call.
    private static Transform root;
    private static GameObject holdPrefab;
    private static Material wallMat, ledgeMat, padMat, padHitMat, padGoodMat;
    private static Font font;

    /// <summary>
    /// Rebuilds the whole test arena (floor, central checkpoint, zones 1 to 7) and moves the player to the centre.
    /// </summary>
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
        ApplyBrightAmbience();
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log("[TestArenaBuilder] Aire d'essais construite.");
    }

    // ------------------------------------------------------------------
    //  Zones (each one takes its world-space origin `o`)
    // ------------------------------------------------------------------

    // 1. Holds & stamina: dense staggered hold grid, two resting ledges, refill/drain stamina pads.
    private static void Zone1_Holds(Vector3 o)
    {
        Transform z = Group("1_Prises_Endurance", o);
        Label("1. PRISES & ENDURANCE", o + new Vector3(0f, 9.5f, 0f), 0.3f, z);
        ZoneLight(o + new Vector3(0f, 5f, -3f), z, 12f);
        // 6 x 8 m wall, front face towards -Z (towards the centre, where the player comes from).
        Box("Mur", o + new Vector3(0f, 4f, 0.5f), new Vector3(6f, 8f, 1f), wallMat, z);
        // Every other row is shifted by 0.35 m to stagger the grid.
        for (float y = 0.8f; y < 7.8f; y += 0.5f)
            for (float x = -2.5f; x <= 2.5f; x += 0.7f)
                Hold(o + new Vector3(x + ((int)(y * 2) % 2) * 0.35f, y, -0.08f), z);
        Box("Rebord_3m", o + new Vector3(-2f, 3f, -0.3f), new Vector3(1.5f, 0.2f, 0.6f), ledgeMat, z);
        Box("Rebord_6m", o + new Vector3(2f, 6f, -0.3f), new Vector3(1.5f, 0.2f, 0.6f), ledgeMat, z);
        Pad("Remplir l'endurance", DebugPad.PadAction.RemplirEndurance, o + new Vector3(-1.5f, 0f, -3f), padGoodMat, z);
        Pad("Vider l'endurance", DebugPad.PadAction.ViderEndurance, o + new Vector3(1.5f, 0f, -3f), padHitMat, z);
    }

    // 2. Flat surfaces & mantling: blocks of increasing height and slopes of increasing steepness.
    private static void Zone2_Flat(Vector3 o)
    {
        Transform z = Group("2_Surfaces_Plates", o);
        Label("2. SURFACES PLATES & HISSAGE\nattrape le dessus, hisse-toi, lâche", o + new Vector3(0f, 5f, 0f), 0.25f, z);
        ZoneLight(o + new Vector3(0f, 5f, -3f), z, 12f);
        Box("Bloc_1m2", o + new Vector3(-3f, 0.6f, 0f), new Vector3(2f, 1.2f, 2f), ledgeMat, z);
        Box("Bloc_2m", o + new Vector3(0f, 1f, 0f), new Vector3(2f, 2f, 2f), ledgeMat, z);
        Box("Bloc_3m", o + new Vector3(3f, 1.5f, 0f), new Vector3(2f, 3f, 2f), ledgeMat, z);
        // Slopes: 20 degrees (grabbable), 35 degrees (borderline), 50 degrees (too steep).
        Ramp("Pente_20", o + new Vector3(-3f, 1f, 4f), 20f, z);
        Ramp("Pente_35", o + new Vector3(0f, 1f, 4f), 35f, z);
        Ramp("Pente_50", o + new Vector3(3f, 1f, 4f), 50f, z);
        Label("20°", o + new Vector3(-3f, 2.6f, 4f), 0.2f, z);
        Label("35°", o + new Vector3(0f, 2.6f, 4f), 0.2f, z);
        Label("50°", o + new Vector3(3f, 2.6f, 4f), 0.2f, z);
    }

    // 3. Items: a row with every pickup (3 s respawn), a bare wall for pitons and a wall 20 m away as a bar target.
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

    // 4. Falling: a 20 m tower with holds and catch ledges, and a pad that teleports the player to its top.
    private static void Zone4_Fall(Vector3 o)
    {
        Transform z = Group("4_Chute", o);
        Label("4. CHUTE\njet, double saut, rattrapage", o + new Vector3(-3f, 4f, 0f), 0.25f, z);
        ZoneLight(o + new Vector3(-3f, 5f, 0f), z, 12f);
        Box("Tour", o + new Vector3(2f, 10f, 0f), new Vector3(3f, 20f, 3f), wallMat, z);
        // Holds on the west face (towards the centre), alternating left/right, plus catch ledges.
        for (float y = 0.8f; y < 19.6f; y += 0.6f) Hold(o + new Vector3(0.42f, y, ((int)(y * 3) % 2 == 0) ? -0.4f : 0.4f), z);
        Box("Rattrapage_6m", o + new Vector3(0.2f, 6f, 0f), new Vector3(0.6f, 0.2f, 2.5f), ledgeMat, z);
        Box("Rattrapage_12m", o + new Vector3(0.2f, 12f, 0f), new Vector3(0.6f, 0.2f, 2.5f), ledgeMat, z);
        // Teleport target, just above the tower's top surface.
        var top = new GameObject("Haut_Tour").transform;
        top.SetParent(z, false);
        top.position = o + new Vector3(2f, 20.05f, 0f);
        ZoneLight(o + new Vector3(2f, 22f, 0f), z, 8f);
        Pad("Monter en haut de la tour", DebugPad.PadAction.Teleporter, o + new Vector3(-3f, 0f, -2.5f), padMat, z, target: top);
    }

    // 5. Monsters: a training dummy to hit with the hammer, pads spawning each monster type, and a "give all items" pad.
    private static void Zone5_Monsters(Vector3 o)
    {
        Transform z = Group("5_Monstres", o);
        Label("5. MONSTRES\nmarteau sur le mannequin", o + new Vector3(0f, 4.5f, 0f), 0.25f, z);
        ZoneLight(o + new Vector3(0f, 5f, 0f), z, 14f);

        // Training dummy (trigger collider so hammer hits are detected without blocking the player).
        var dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        dummy.name = "Mannequin";
        dummy.transform.SetParent(z, false);
        dummy.transform.position = o + new Vector3(0f, 1.2f, 2f);
        dummy.transform.localScale = new Vector3(0.7f, 0.8f, 0.7f);
        dummy.GetComponent<Collider>().isTrigger = true;
        dummy.GetComponent<Renderer>().sharedMaterial = padHitMat;
        dummy.AddComponent<TrainingDummy>();
        Label("Mannequin", dummy.transform.position + Vector3.up * 1.3f, 0.15f, dummy.transform);

        // Monster spawn pads, inside a 16 x 10 x 14 m monster zone.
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

    // 6. Tentacle monster room: a closed room that doubles as the monster's zone, so the monster never leaves it.
    private static void Zone6_TentacleRoom(Vector3 o)
    {
        Transform z = Group("6_Salle_Tentacules", o);
        Label("6. SALLE DU MONSTRE A TENTACULES\nil ne sort pas de la salle", o + new Vector3(0f, 6.5f, 4.6f), 0.25f, z);
        // 9 x 5 x 9 m room, 2 m wide door on the north side (towards the centre), 2 m wide slot in the ceiling.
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
        // Holds on the west, east and south inner faces, drifting sideways with height.
        for (float y = 0.8f; y < 4.6f; y += 0.6f)
        {
            Hold(o + new Vector3(-w / 2f + 0.28f, y, -2f + (y % 1.2f)), z);
            Hold(o + new Vector3(w / 2f - 0.28f, y, 1f - (y % 1.2f)), z);
            Hold(o + new Vector3(1.5f - (y % 1.2f), y, -w / 2f + 0.28f), z);
        }
        ZoneLight(o + new Vector3(0f, 3.5f, 0f), z, 7f, 1.8f, new Color(0.6f, 0.2f, 0.25f)); // Eerie red light.
        Zone("Zone_Salle", o + new Vector3(0f, h / 2f, 0f), new Vector3(w - 0.4f, h + 0.4f, w - 0.4f), z);
        Spawner(MonstersFolder + "TentacleMonster.prefab", o + new Vector3(2f, 0.5f, -2.5f), z);
    }

    // 7. Effects & death: pads applying a light hit, a heavy hit, or killing the player.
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
    //  Building blocks (all positions are in world space)
    // ------------------------------------------------------------------

    // Creates a zone container under the arena root at the given world position.
    private static Transform Group(string name, Vector3 pos)
    {
        var g = new GameObject(name).transform;
        g.SetParent(root, false);
        g.position = pos;
        return g;
    }

    // Creates a cube at a world-space center with the given scale and material.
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

    // Creates a 2 x 3 m ramp tilted by `angle` degrees around X.
    private static void Ramp(string name, Vector3 center, float angle, Transform parent)
    {
        GameObject r = Box(name, center, new Vector3(2f, 0.2f, 3f), ledgeMat, parent);
        r.transform.rotation = Quaternion.Euler(-angle, 0f, 0f); // Rises towards the back (+Z).
    }

    // Instantiates the hold prefab (kept as a prefab link) at a world position, without rotation.
    private static void Hold(Vector3 pos, Transform parent)
    {
        if (holdPrefab == null) return;
        var h = (GameObject)PrefabUtility.InstantiatePrefab(holdPrefab, parent);
        h.transform.position = pos;
    }

    /// <summary>Set to true to bring back the floating text signs in the arena.</summary>
    private const bool ShowLabels = false;

    // Creates a floating TextMesh sign facing away from the arena centre (so it reads correctly from the centre).
    // Disabled while ShowLabels is false.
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

    // Adds a shadowless point light (warm by default) to light a zone.
    /// <summary>
    /// Bright, readable lighting for the training arena (unlike the dark campaign ambience):
    /// light ambient, thin fog, a stronger neutral directional light and a light-grey background.
    /// </summary>
    public static void ApplyBrightAmbience()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.36f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.fogColor = new Color(0.35f, 0.36f, 0.4f);
        RenderSettings.reflectionIntensity = 0.6f;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            l.color = new Color(1f, 0.96f, 0.9f);
            l.intensity = 0.9f;
        }
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = RenderSettings.fogColor;
        }
    }

    private static void ZoneLight(Vector3 pos, Transform parent, float range, float intensity = 3f, Color? color = null)
    {
        var go = new GameObject("Lampe_Zone");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range * 1.5f; // wide, overlapping pools of light: the arena must be easy to read
        l.intensity = intensity;
        l.color = color ?? new Color(1f, 0.8f, 0.55f);
        l.shadows = LightShadows.None;
    }

    // Creates a DebugPad: a flat visual disc plus the component configured with its action, optional target transform
    // (teleport destination / spawn point), optional monster prefab, and the full item list.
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

    // Creates an ItemPickup with a 3 s respawn delay (silently skipped if the item prefab is missing).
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

    // Creates the starting checkpoint: a 3 x 2 x 3 m trigger box plus a visual pad.
    // `global::` is needed because this method's name hides the Checkpoint component type.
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

    // Creates a monster zone (invisible trigger box): monsters only hunt while the player is inside it.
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

    // Creates a MonsterSpawner for a single monster of the given prefab, within a 0.5 m radius.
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

    // Creates or updates the arena materials (URP Lit, flat colours): wall, ledge, checkpoint, red and green pads.
    private static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Asset/Climbing", "Map");
        wallMat    = Mat("M_Map_Mur",        new Color(0.55f, 0.55f, 0.58f));
        ledgeMat   = Mat("M_Map_Rebord",     new Color(0.85f, 0.75f, 0.55f));
        padMat     = Mat("M_Map_Checkpoint", new Color(0.75f, 0.75f, 0.75f));
        padHitMat  = Mat("M_Map_DalleRouge", new Color(0.7f, 0.15f, 0.15f));
        padGoodMat = Mat("M_Map_DalleVerte", new Color(0.2f, 0.65f, 0.3f));
    }

    // Loads the material asset or creates it, then (re)applies its base colour.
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
