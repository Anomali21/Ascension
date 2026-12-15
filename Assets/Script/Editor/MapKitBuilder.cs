using UnityEditor;
using UnityEngine;

/// <summary>
/// Map construction kit (menu Escalade > Créer le kit de construction).
/// </summary>
/// <remarks>
/// <para>Creates ready-to-place prefabs for building maps, in Assets/Asset/Prefab/MapKit/:</para>
/// <list type="bullet">
/// <item>Blocks: Bloc_1m, Mur_2x3, Sol_4x4, Pilier, Rebord_2m, Escalier.</item>
/// <item>Climbing: Mur_Escalade_2x3 (wall with holds).</item>
/// <item>Lights: Lampe_Murale, Lampe_Plafond, Lanterne_Sol.</item>
/// <item>Gameplay: Checkpoint, Zone_Sombre (volume where the ambience turns dark, see <see cref="DarkZone"/>).</item>
/// </list>
/// <para>Every prefab has its PIVOT ON THE GROUND (bottom centre), so it can be dropped on a floor without sinking into it
/// (exception: Lampe_Plafond, whose pivot is its ceiling attachment point). Walls face -Z (the player stands in front, on the -Z side).
/// Wall lamps attach to a wall by their back (+Z side).</para>
/// <para>The menu can be run again: prefabs are recreated in place, and instances already placed in scenes follow the update.</para>
/// </remarks>
public static class MapKitBuilder
{
    /// <summary>Output folder of the kit prefabs.</summary>
    public const string Folder = "Assets/Asset/Prefab/MapKit/";
    private const string MatFolder = "Assets/Asset/Climbing/Map/";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";

    private static Material wall, ledge, floor, pad, metal, bulb;

    /// <summary>Creates (or recreates) every prefab of the construction kit.</summary>
    [MenuItem("Escalade/Créer le kit de construction")]
    public static void BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
            AssetDatabase.CreateFolder("Assets/Asset/Prefab", "MapKit");
        LoadMaterials();

        // ---- Blocks ----
        Save("Bloc_1m", r => Box("Bloc", r, new Vector3(0f, 0.5f, 0f), Vector3.one, wall));
        Save("Mur_2x3", r => Box("Mur", r, new Vector3(0f, 1.5f, 0f), new Vector3(2f, 3f, 0.5f), wall));
        Save("Sol_4x4", r => Box("Sol", r, new Vector3(0f, -0.15f, 0f), new Vector3(4f, 0.3f, 4f), floor)); // Top surface at y = 0.
        Save("Pilier", r => Box("Pilier", r, new Vector3(0f, 2f, 0f), new Vector3(0.6f, 4f, 0.6f), wall));
        Save("Rebord_2m", r => Box("Rebord", r, new Vector3(0f, 0.1f, 0f), new Vector3(2f, 0.2f, 0.6f), ledge));
        Save("Escalier", r =>
        {
            for (int i = 0; i < 5; i++) // 5 steps of 20 cm, rising towards +Z; each step is a block resting on the ground.
                Box("Marche_" + i, r, new Vector3(0f, 0.1f + i * 0.1f, i * 0.3f), new Vector3(1.5f, 0.2f + i * 0.2f, 0.3f), floor);
        });

        // ---- Climbing ----
        Save("Mur_Escalade_2x3", r =>
        {
            Box("Mur", r, new Vector3(0f, 1.5f, 0.25f), new Vector3(2f, 3f, 0.5f), wall);
            var holds = new GameObject("Prises").transform;
            holds.SetParent(r, false);
            var rng = new System.Random(7);
            var holdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoldPrefabPath);
            float x = 0f;
            // Two holds per row around a meandering path, just in front of the wall face (z = 0).
            for (float y = 0.6f; y < 2.9f; y += 0.45f)
            {
                x = Mathf.Clamp(x + (float)(rng.NextDouble() - 0.5) * 0.6f, -0.55f, 0.55f);
                Hold(holdPrefab, holds, new Vector3(x - 0.3f, y, -0.08f), rng);
                Hold(holdPrefab, holds, new Vector3(x + 0.3f, y + 0.2f, -0.08f), rng);
            }
        });

        // ---- Lights (no shadows: keeps them cheap on Quest) ----
        Save("Lampe_Murale", r =>
        {
            Box("Support", r, new Vector3(0f, 1.8f, -0.06f), new Vector3(0.12f, 0.2f, 0.12f), metal);
            Ball("Ampoule", r, new Vector3(0f, 1.95f, -0.14f), 0.12f);
            PointLight(r, new Vector3(0f, 1.95f, -0.3f), 6f, 2.2f);
        });
        Save("Lampe_Plafond", r => // Pivot = attachment point on the ceiling.
        {
            Cylinder("Chaine", r, new Vector3(0f, -0.4f, 0f), new Vector3(0.03f, 0.4f, 0.03f), metal);
            Cylinder("Abat-jour", r, new Vector3(0f, -0.85f, 0f), new Vector3(0.45f, 0.06f, 0.45f), metal);
            Ball("Ampoule", r, new Vector3(0f, -0.93f, 0f), 0.14f);
            PointLight(r, new Vector3(0f, -1.1f, 0f), 9f, 2.5f);
        });
        Save("Lanterne_Sol", r =>
        {
            Box("Socle", r, new Vector3(0f, 0.03f, 0f), new Vector3(0.3f, 0.06f, 0.3f), metal);
            Ball("Flamme", r, new Vector3(0f, 0.22f, 0f), 0.18f);
            Box("Toit", r, new Vector3(0f, 0.4f, 0f), new Vector3(0.32f, 0.05f, 0.32f), metal);
            for (int i = 0; i < 4; i++) // Uprights at the 4 corners (visual only, no collider).
            {
                var m = Box("Montant", r, new Vector3(i < 2 ? -0.13f : 0.13f, 0.22f, i % 2 == 0 ? -0.13f : 0.13f), new Vector3(0.025f, 0.34f, 0.025f), metal);
                Object.DestroyImmediate(m.GetComponent<Collider>());
            }
            PointLight(r, new Vector3(0f, 0.3f, 0f), 4.5f, 1.8f);
        });

        // ---- Gameplay ----
        Save("Checkpoint", r =>
        {
            var box = r.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1f, 0f);
            box.size = new Vector3(2f, 2f, 2f);
            r.gameObject.AddComponent<Checkpoint>();
            var p = Cylinder("Pad", r, new Vector3(0f, 0.02f, 0f), new Vector3(1.5f, 0.02f, 1.5f), pad);
            Object.DestroyImmediate(p.GetComponent<Collider>());
        });

        BuildDarkZone();

        AssetDatabase.SaveAssets();
        Debug.Log("[MapKit] Kit de construction créé dans " + Folder);
    }

    // ------------------------------------------------------------------

    /// <summary>
    /// Creates Zone_Sombre: a 10 x 6 x 10 m trigger volume (pivot on the ground) that darkens the ambience while the
    /// player's head is inside. Scale it to cover the dark part of a level or chunk.
    /// </summary>
    public static void BuildDarkZone()
    {
        Save("Zone_Sombre", r =>
        {
            var box = r.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 3f, 0f);
            box.size = new Vector3(10f, 6f, 10f);
            r.gameObject.AddComponent<DarkZone>();
        });
    }

    // Builds a temporary root with the callback, saves it as Folder/<name>.prefab, and always destroys the temporary object.
    private static void Save(string name, System.Action<Transform> build)
    {
        var root = new GameObject(name);
        try
        {
            build(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, Folder + name + ".prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    // Creates a primitive with the given local position, scale and (optional) material.
    private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    // Shorthands for cube and cylinder primitives.
    private static GameObject Box(string n, Transform p, Vector3 pos, Vector3 size, Material m) => Prim(PrimitiveType.Cube, n, p, pos, size, m);
    private static GameObject Cylinder(string n, Transform p, Vector3 pos, Vector3 size, Material m) => Prim(PrimitiveType.Cylinder, n, p, pos, size, m);

    /// <summary>Creates a glowing sphere without collider or shadow casting (light bulb, flame).</summary>
    private static void Ball(string n, Transform p, Vector3 pos, float size)
    {
        var g = Prim(PrimitiveType.Sphere, n, p, pos, Vector3.one * size, bulb);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // Adds a warm, shadowless point light.
    private static void PointLight(Transform p, Vector3 pos, float range, float intensity)
    {
        var g = new GameObject("Lumiere");
        g.transform.SetParent(p, false);
        g.transform.localPosition = pos;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.78f, 0.5f);
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    // Instantiates a hold (prefab link) with a random roll around Z only, so it stays flush against the wall.
    private static void Hold(GameObject prefab, Transform parent, Vector3 pos, System.Random rng)
    {
        if (prefab == null) return;
        var h = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        h.transform.localPosition = pos;
        h.transform.localRotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
    }

    // ------------------------------------------------------------------

    // Loads the existing map materials and creates the kit-specific ones (floor, metal, emissive bulb) if missing.
    private static void LoadMaterials()
    {
        wall = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Mur.mat");
        ledge = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Rebord.mat");
        pad = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Checkpoint.mat");
        floor = GetOrCreate("M_Map_Sol", new Color(0.32f, 0.3f, 0.28f), false);
        metal = GetOrCreate("M_Kit_Metal", new Color(0.12f, 0.12f, 0.13f), false, 0.6f, 0.8f);
        bulb = GetOrCreate("M_Kit_Ampoule", new Color(1f, 0.85f, 0.55f), true);
    }

    // Returns the existing material untouched, or creates a URP Lit material with the given settings.
    private static Material GetOrCreate(string name, Color color, bool emissive, float smooth = 0.2f, float metallic = 0f)
    {
        string path = MatFolder + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metallic);
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 3f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
