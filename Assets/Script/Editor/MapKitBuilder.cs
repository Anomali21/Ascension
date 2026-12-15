using UnityEditor;
using UnityEngine;

/// <summary>
/// KIT DE CONSTRUCTION (menu Escalade > Créer le kit de construction).
/// Crée des prefabs prêts à poser pour fabriquer les maps, dans Assets/Asset/Prefab/MapKit/ :
///   Blocs : Bloc_1m, Mur_2x3, Sol_4x4, Pilier, Rebord_2m, Escalier
///   Escalade : Mur_Escalade_2x3 (mur + prises)
///   Lumières : Lampe_Murale, Lampe_Plafond, Lanterne_Sol
///   Jeu : Checkpoint
///
/// Tous ont leur PIVOT AU SOL (en bas, au centre) : pose-les sur le sol, ils ne s'enfoncent pas.
/// Les murs regardent vers -Z (le joueur est devant, côté -Z). Les lampes murales se collent
/// à un mur par leur dos (côté +Z).
/// Tu peux relancer le menu : les prefabs sont recréés (les objets déjà posés dans les scènes suivent).
/// </summary>
public static class MapKitBuilder
{
    public const string Folder = "Assets/Asset/Prefab/MapKit/";
    private const string MatFolder = "Assets/Asset/Climbing/Map/";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";

    private static Material wall, ledge, floor, pad, metal, bulb;

    [MenuItem("Escalade/Créer le kit de construction")]
    public static void BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
            AssetDatabase.CreateFolder("Assets/Asset/Prefab", "MapKit");
        LoadMaterials();

        // ---- Blocs ----
        Save("Bloc_1m", r => Box("Bloc", r, new Vector3(0f, 0.5f, 0f), Vector3.one, wall));
        Save("Mur_2x3", r => Box("Mur", r, new Vector3(0f, 1.5f, 0f), new Vector3(2f, 3f, 0.5f), wall));
        Save("Sol_4x4", r => Box("Sol", r, new Vector3(0f, -0.15f, 0f), new Vector3(4f, 0.3f, 4f), floor)); // dessus à y = 0
        Save("Pilier", r => Box("Pilier", r, new Vector3(0f, 2f, 0f), new Vector3(0.6f, 4f, 0.6f), wall));
        Save("Rebord_2m", r => Box("Rebord", r, new Vector3(0f, 0.1f, 0f), new Vector3(2f, 0.2f, 0.6f), ledge));
        Save("Escalier", r =>
        {
            for (int i = 0; i < 5; i++) // 5 marches de 20 cm, montent vers +Z
                Box("Marche_" + i, r, new Vector3(0f, 0.1f + i * 0.1f, i * 0.3f), new Vector3(1.5f, 0.2f + i * 0.2f, 0.3f), floor);
        });

        // ---- Escalade ----
        Save("Mur_Escalade_2x3", r =>
        {
            Box("Mur", r, new Vector3(0f, 1.5f, 0.25f), new Vector3(2f, 3f, 0.5f), wall);
            var holds = new GameObject("Prises").transform;
            holds.SetParent(r, false);
            var rng = new System.Random(7);
            var holdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoldPrefabPath);
            float x = 0f;
            for (float y = 0.6f; y < 2.9f; y += 0.45f)
            {
                x = Mathf.Clamp(x + (float)(rng.NextDouble() - 0.5) * 0.6f, -0.55f, 0.55f);
                Hold(holdPrefab, holds, new Vector3(x - 0.3f, y, -0.08f), rng);
                Hold(holdPrefab, holds, new Vector3(x + 0.3f, y + 0.2f, -0.08f), rng);
            }
        });

        // ---- Lumières (sans ombres : léger sur Quest) ----
        Save("Lampe_Murale", r =>
        {
            Box("Support", r, new Vector3(0f, 1.8f, -0.06f), new Vector3(0.12f, 0.2f, 0.12f), metal);
            Ball("Ampoule", r, new Vector3(0f, 1.95f, -0.14f), 0.12f);
            PointLight(r, new Vector3(0f, 1.95f, -0.3f), 6f, 2.2f);
        });
        Save("Lampe_Plafond", r => // pivot = point d'accroche au plafond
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
            for (int i = 0; i < 4; i++) // montants aux 4 coins
            {
                var m = Box("Montant", r, new Vector3(i < 2 ? -0.13f : 0.13f, 0.22f, i % 2 == 0 ? -0.13f : 0.13f), new Vector3(0.025f, 0.34f, 0.025f), metal);
                Object.DestroyImmediate(m.GetComponent<Collider>());
            }
            PointLight(r, new Vector3(0f, 0.3f, 0f), 4.5f, 1.8f);
        });

        // ---- Jeu ----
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

        AssetDatabase.SaveAssets();
        Debug.Log("[MapKit] Kit de construction créé dans " + Folder);
    }

    // ------------------------------------------------------------------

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

    private static GameObject Box(string n, Transform p, Vector3 pos, Vector3 size, Material m) => Prim(PrimitiveType.Cube, n, p, pos, size, m);
    private static GameObject Cylinder(string n, Transform p, Vector3 pos, Vector3 size, Material m) => Prim(PrimitiveType.Cylinder, n, p, pos, size, m);

    /// <summary>Boule lumineuse sans collision (ampoule, flamme).</summary>
    private static void Ball(string n, Transform p, Vector3 pos, float size)
    {
        var g = Prim(PrimitiveType.Sphere, n, p, pos, Vector3.one * size, bulb);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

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

    private static void Hold(GameObject prefab, Transform parent, Vector3 pos, System.Random rng)
    {
        if (prefab == null) return;
        var h = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        h.transform.localPosition = pos;
        h.transform.localRotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
    }

    // ------------------------------------------------------------------

    private static void LoadMaterials()
    {
        wall = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Mur.mat");
        ledge = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Rebord.mat");
        pad = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Checkpoint.mat");
        floor = GetOrCreate("M_Map_Sol", new Color(0.32f, 0.3f, 0.28f), false);
        metal = GetOrCreate("M_Kit_Metal", new Color(0.12f, 0.12f, 0.13f), false, 0.6f, 0.8f);
        bulb = GetOrCreate("M_Kit_Ampoule", new Color(1f, 0.85f, 0.55f), true);
    }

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
