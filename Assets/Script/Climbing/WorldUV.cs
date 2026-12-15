using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// World-space (meter-based) UVs for the map's cubes (walls, floors...).
/// </summary>
/// <remarks>
/// <para>
/// Problem: a stretched cube (e.g. a 10 m x 3 m wall) spreads ONE texture image across each face,
/// so the texture is distorted and huge. Solution: at game start, the mesh of these cubes is replaced
/// by an identical cube whose UVs are expressed in meters. The texture keeps the same size everywhere,
/// controlled by the material's Tiling (0.5 = one image every 2 m).
/// </para>
/// <para>
/// Only affects Unity's built-in "Cube" mesh when its material name starts with "M_Map_" and it has a
/// texture in <c>_BaseMap</c>. Runs automatically on every scene load; CampaignGenerator also calls
/// <see cref="Apply"/> for generated map chunks. Generated meshes are cached per scale (1 cm precision).
/// </para>
/// <para>
/// In the editor's Scene view the texture still appears stretched: this is expected, it is fixed at runtime.
/// </para>
/// </remarks>
public static class WorldUV
{
    // Generated meshes keyed by absolute scale in centimeters.
    private static readonly Dictionary<Vector3Int, Mesh> cache = new Dictionary<Vector3Int, Mesh>();
    // Reference to Unity's built-in unit cube, captured from the first matching MeshFilter.
    private static Mesh unitCube;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        // Unsubscribe first so the handler is never registered twice (e.g. with domain reload disabled).
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++) ApplyScene(SceneManager.GetSceneAt(i));
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => ApplyScene(s);

    private static void ApplyScene(Scene s)
    {
        if (!s.isLoaded) return;
        foreach (GameObject root in s.GetRootGameObjects()) Apply(root.transform);
    }

    /// <summary>Fixes the UVs of every eligible textured cube under <paramref name="root"/> (inactive objects included).</summary>
    /// <param name="root">Root of the hierarchy to process.</param>
    public static void Apply(Transform root)
    {
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null || mesh.name != "Cube") continue; // Unity's built-in cube only
            var r = mf.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.name.StartsWith("M_Map_")) continue;
            if (!r.sharedMaterial.HasProperty("_BaseMap") || r.sharedMaterial.GetTexture("_BaseMap") == null) continue;
            if (unitCube == null) unitCube = mesh;
            mf.sharedMesh = GetMesh(mf.transform.lossyScale);
        }
    }

    /// <summary>Returns (cached or newly built) a unit cube mesh whose UVs are in meters for the given scale.</summary>
    /// <param name="scale">World scale of the cube; sign is ignored.</param>
    private static Mesh GetMesh(Vector3 scale)
    {
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        var key = Vector3Int.RoundToInt(scale * 100f); // 1 cm precision
        if (cache.TryGetValue(key, out Mesh m) && m != null) return m;

        Vector3[] v = unitCube.vertices;
        Vector3[] n = unitCube.normals;
        var uv = new Vector2[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = Vector3.Scale(v[i], scale); // position in meters
            // Planar projection chosen by the dominant axis of the face normal; signs keep the texture un-mirrored.
            Vector3 a = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
            if (a.x > a.y && a.x > a.z) uv[i] = new Vector2(p.z * Mathf.Sign(n[i].x) * -1f, p.y);
            else if (a.y > a.z)         uv[i] = new Vector2(p.x, p.z * Mathf.Sign(n[i].y));
            else                        uv[i] = new Vector2(p.x * Mathf.Sign(n[i].z), p.y);
        }

        m = new Mesh { name = "Cube_UVm" };
        m.vertices = v;
        m.normals = n;
        m.triangles = unitCube.triangles;
        m.uv = uv;
        m.RecalculateTangents(); // required for the normal map
        m.RecalculateBounds();
        cache[key] = m;
        return m;
    }
}
