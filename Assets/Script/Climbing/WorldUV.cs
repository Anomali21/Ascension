using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// UV EN MÈTRES pour les cubes de la map (murs, sols...).
///
/// Problème : un cube étiré (ex : mur de 10 m x 3 m) étale UNE seule image de texture sur chaque face,
/// donc la texture est déformée et énorme. Solution : au lancement du jeu, on remplace le maillage de
/// ces cubes par un cube identique dont les UV sont en mètres. La texture garde la même taille partout,
/// réglée par le "Tiling" du matériau (0.5 = une image tous les 2 m).
///
/// Ne touche que les cubes dont le matériau commence par "M_Map_" et a une texture (_BaseMap).
/// Automatique à chaque chargement de scène ; CampaignGenerator l'appelle aussi pour les bouts de map générés.
/// (Dans la vue Scene de l'éditeur, la texture apparaît encore étirée : c'est normal, c'est corrigé en jeu.)
/// </summary>
public static class WorldUV
{
    private static readonly Dictionary<Vector3Int, Mesh> cache = new Dictionary<Vector3Int, Mesh>();
    private static Mesh unitCube;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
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

    /// <summary>Corrige les UV de tous les cubes texturés sous "root".</summary>
    public static void Apply(Transform root)
    {
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null || mesh.name != "Cube") continue; // cube intégré d'Unity uniquement
            var r = mf.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.name.StartsWith("M_Map_")) continue;
            if (!r.sharedMaterial.HasProperty("_BaseMap") || r.sharedMaterial.GetTexture("_BaseMap") == null) continue;
            if (unitCube == null) unitCube = mesh;
            mf.sharedMesh = GetMesh(mf.transform.lossyScale);
        }
    }

    private static Mesh GetMesh(Vector3 scale)
    {
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        var key = Vector3Int.RoundToInt(scale * 100f); // au cm près
        if (cache.TryGetValue(key, out Mesh m) && m != null) return m;

        Vector3[] v = unitCube.vertices;
        Vector3[] n = unitCube.normals;
        var uv = new Vector2[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = Vector3.Scale(v[i], scale); // position en mètres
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
        m.RecalculateTangents(); // pour la normal map
        m.RecalculateBounds();
        cache[key] = m;
        return m;
    }
}
