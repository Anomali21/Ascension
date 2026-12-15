using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates the climbing hold shapes (menu Escalade > Créer les formes de prises).
/// </summary>
/// <remarks>
/// <para>Creates 6 faceted, "boxy" climbing-gym hold meshes (saved in Assets/Asset/Climbing/Holds/), a glossy
/// emissive material M_Hold, and wires them into the ClimbHold_Rock prefab. Each hold picks one shape at random
/// at runtime (see ClimbHold).</para>
/// <para>Shape frame: each shape fits in a centred 1 x 1 x 1 cube; the BACK (Z = +0.5) sits against the wall and
/// the front (Z = -0.5) faces the player. The prefab's scale gives the actual size.</para>
/// </remarks>
public static class HoldShapesBuilder
{
    private const string Folder = "Assets/Asset/Climbing/Holds/";
    private const string HoldPrefab = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";

    /// <summary>
    /// Creates (or updates in place) the 6 hold meshes and the M_Hold material, then assigns them to the hold prefab
    /// (first mesh as the default MeshFilter mesh, all meshes in ClimbHold's "shapes" array).
    /// </summary>
    [MenuItem("Escalade/Créer les formes de prises")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
            AssetDatabase.CreateFolder("Assets/Asset/Climbing", "Holds");

        var meshes = new List<Mesh>
        {
            // Block: a slab that tapers towards the front.
            Save("Prise_Bloc", b => b.Frustum(new Vector2(1f, 1f), new Vector2(0.7f, 0.65f), Vector2.zero, -0.5f, 0.5f)),
            // Crimp: wide and flat, with a small lip at the top.
            Save("Prise_Reglette", b =>
            {
                b.Frustum(new Vector2(1f, 0.55f), new Vector2(0.9f, 0.4f), new Vector2(0f, 0.04f), 0.1f, 0.5f, 0f, 0.15f);
                b.Frustum(new Vector2(0.92f, 0.22f), new Vector2(0.85f, 0.16f), Vector2.zero, -0.45f, 0.1f, 0f, 0.3f);
            }),
            // Jug: a large block with a lip at the top (fingers go behind it).
            Save("Prise_Bac", b =>
            {
                b.Frustum(new Vector2(1f, 0.85f), new Vector2(0.75f, 0.55f), new Vector2(0f, -0.1f), -0.2f, 0.5f, 0f, -0.07f);
                b.Frustum(new Vector2(0.8f, 0.22f), new Vector2(0.7f, 0.18f), Vector2.zero, -0.5f, -0.2f, 0f, 0.25f);
            }),
            // Pinch: tall and narrow.
            Save("Prise_Pincette", b => b.Frustum(new Vector2(0.55f, 1f), new Vector2(0.38f, 0.82f), Vector2.zero, -0.5f, 0.5f)),
            // Sloper: a low truncated pyramid with its front shifted downwards.
            Save("Prise_Plat", b => b.Frustum(new Vector2(1f, 1f), new Vector2(0.4f, 0.35f), new Vector2(0f, -0.2f), -0.3f, 0.5f)),
            // Double: two small blocks side by side.
            Save("Prise_Double", b =>
            {
                b.Frustum(new Vector2(0.48f, 0.8f), new Vector2(0.34f, 0.58f), Vector2.zero, -0.5f, 0.5f, -0.26f, 0.05f);
                b.Frustum(new Vector2(0.44f, 0.65f), new Vector2(0.3f, 0.45f), Vector2.zero, -0.35f, 0.5f, 0.27f, -0.12f);
            }),
        };

        // Glossy material. Emission is enabled up front: this is required for Quest builds
        // (the _EMISSION keyword must be baked into the material so the variant is included in the build).
        string matPath = Folder + "M_Hold.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetColor("_BaseColor", new Color(1f, 0.45f, 0.42f)); // light red
        mat.SetFloat("_Smoothness", 0.88f); // glossy: strong specular highlight when lit
        mat.SetFloat("_SpecularHighlights", 1f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.42f) * 0.06f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);

        // Wire everything into the prefab.
        var root = PrefabUtility.LoadPrefabContents(HoldPrefab);
        try
        {
            root.GetComponent<MeshFilter>().sharedMesh = meshes[0];
            root.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var so = new SerializedObject(root.GetComponent<ClimbHold>());
            var arr = so.FindProperty("shapes");
            arr.arraySize = meshes.Count;
            for (int i = 0; i < meshes.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = meshes[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, HoldPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        AssetDatabase.SaveAssets();
        Debug.Log("[Prises] " + meshes.Count + " formes créées et branchées sur " + HoldPrefab);
    }

    // Builds a mesh with the given builder callback and saves it as an asset. An existing asset is refilled in place
    // so that references to it (prefab, scenes) stay valid.
    private static Mesh Save(string name, System.Action<Builder> build)
    {
        var b = new Builder();
        build(b);
        string path = Folder + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        b.Fill(mesh, name);
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>Assembles flat-faced truncated pyramids (frustums) into a single mesh, for a "cut stone" look.</summary>
    private class Builder
    {
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<int> t = new List<int>();
        private readonly List<Vector2> uv = new List<Vector2>();

        /// <summary>
        /// Adds a frustum: a "back" rectangle at <paramref name="zBack"/> and a "front" rectangle at <paramref name="zFront"/>
        /// shifted by <paramref name="frontOffset"/>, the whole being centred on (<paramref name="cx"/>, <paramref name="cy"/>).
        /// </summary>
        /// <param name="back">Size (width, height) of the back rectangle.</param>
        /// <param name="front">Size (width, height) of the front rectangle.</param>
        /// <param name="frontOffset">XY offset of the front rectangle relative to the centre.</param>
        /// <param name="zFront">Z of the front face (towards the player, negative).</param>
        /// <param name="zBack">Z of the back face (towards the wall, positive).</param>
        /// <param name="cx">X of the frustum centre.</param>
        /// <param name="cy">Y of the frustum centre.</param>
        public void Frustum(Vector2 back, Vector2 front, Vector2 frontOffset, float zFront, float zBack, float cx = 0f, float cy = 0f)
        {
            Vector3 c = new Vector3(cx, cy, 0f);
            Vector3 B(float sx, float sy) => c + new Vector3(sx * back.x / 2f, sy * back.y / 2f, zBack);
            Vector3 F(float sx, float sy) => c + new Vector3(frontOffset.x + sx * front.x / 2f, frontOffset.y + sy * front.y / 2f, zFront);
            // Vertex order: clockwise when seen from outside (Unity's front-face convention).
            Quad(F(-1, -1), F(-1, 1), F(1, 1), F(1, -1));   // front
            Quad(B(1, -1), B(1, 1), B(-1, 1), B(-1, -1));   // back
            Quad(B(-1, 1), B(1, 1), F(1, 1), F(-1, 1));     // top
            Quad(F(-1, -1), F(1, -1), B(1, -1), B(-1, -1)); // bottom
            Quad(B(-1, -1), B(-1, 1), F(-1, 1), F(-1, -1)); // left
            Quad(F(1, -1), F(1, 1), B(1, 1), B(1, -1));     // right
        }

        // Adds a quad with its own 4 vertices (no sharing between faces) and unit UVs.
        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        /// <summary>Clears <paramref name="m"/> and fills it with the accumulated geometry, then recomputes normals, tangents and bounds.</summary>
        /// <param name="m">Target mesh (new or existing asset).</param>
        /// <param name="name">Mesh name.</param>
        public void Fill(Mesh m, string name)
        {
            m.Clear();
            m.name = name;
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.SetUVs(0, uv);
            m.RecalculateNormals(); // Vertices are split per face, so normals give crisp facets.
            m.RecalculateTangents();
            m.RecalculateBounds();
        }
    }
}
