using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// FORMES DE PRISES (menu Escalade > Créer les formes de prises).
/// Crée 6 formes "carrées" de prises de salle d'escalade (maillages dans Assets/Asset/Climbing/Holds/),
/// un matériau brillant M_Hold, et les branche sur le prefab ClimbHold_Rock.
/// Chaque prise en tire une au hasard au lancement (voir ClimbHold).
///
/// Repère d'une forme : tient dans un cube de 1 x 1 x 1 centré ; le DOS (Z = +0.5) se colle au mur,
/// l'avant (Z = -0.5) regarde le joueur. Le Scale du prefab donne la taille réelle.
/// </summary>
public static class HoldShapesBuilder
{
    private const string Folder = "Assets/Asset/Climbing/Holds/";
    private const string HoldPrefab = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";

    [MenuItem("Escalade/Créer les formes de prises")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
            AssetDatabase.CreateFolder("Assets/Asset/Climbing", "Holds");

        var meshes = new List<Mesh>
        {
            // Bloc : pavé qui s'affine vers l'avant.
            Save("Prise_Bloc", b => b.Frustum(new Vector2(1f, 1f), new Vector2(0.7f, 0.65f), Vector2.zero, -0.5f, 0.5f)),
            // Réglette : large et plate, avec un petit rebord en haut.
            Save("Prise_Reglette", b =>
            {
                b.Frustum(new Vector2(1f, 0.55f), new Vector2(0.9f, 0.4f), new Vector2(0f, 0.04f), 0.1f, 0.5f, 0f, 0.15f);
                b.Frustum(new Vector2(0.92f, 0.22f), new Vector2(0.85f, 0.16f), Vector2.zero, -0.45f, 0.1f, 0f, 0.3f);
            }),
            // Bac : gros bloc avec une lèvre en haut (on met les doigts derrière).
            Save("Prise_Bac", b =>
            {
                b.Frustum(new Vector2(1f, 0.85f), new Vector2(0.75f, 0.55f), new Vector2(0f, -0.1f), -0.2f, 0.5f, 0f, -0.07f);
                b.Frustum(new Vector2(0.8f, 0.22f), new Vector2(0.7f, 0.18f), Vector2.zero, -0.5f, -0.2f, 0f, 0.25f);
            }),
            // Pincette : haute et étroite.
            Save("Prise_Pincette", b => b.Frustum(new Vector2(0.55f, 1f), new Vector2(0.38f, 0.82f), Vector2.zero, -0.5f, 0.5f)),
            // Plat (pyramide tronquée basse, avant décalé vers le bas).
            Save("Prise_Plat", b => b.Frustum(new Vector2(1f, 1f), new Vector2(0.4f, 0.35f), new Vector2(0f, -0.2f), -0.3f, 0.5f)),
            // Double : deux petits blocs côte à côte.
            Save("Prise_Double", b =>
            {
                b.Frustum(new Vector2(0.48f, 0.8f), new Vector2(0.34f, 0.58f), Vector2.zero, -0.5f, 0.5f, -0.26f, 0.05f);
                b.Frustum(new Vector2(0.44f, 0.65f), new Vector2(0.3f, 0.45f), Vector2.zero, -0.35f, 0.5f, 0.27f, -0.12f);
            }),
        };

        // Matériau brillant (émission activée dès le départ : indispensable pour les builds Quest).
        string matPath = Folder + "M_Hold.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetColor("_BaseColor", new Color(1f, 0.42f, 0.1f));
        mat.SetFloat("_Smoothness", 0.72f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(1f, 0.42f, 0.1f) * 0.35f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);

        // Branche tout sur le prefab.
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

    /// <summary>Assemble des troncs de pyramide à faces plates (look "taillé").</summary>
    private class Builder
    {
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<int> t = new List<int>();
        private readonly List<Vector2> uv = new List<Vector2>();

        /// <summary>Rectangle "back" (taille) en zBack, rectangle "front" en zFront décalé de frontOffset ; le tout centré en (cx, cy).</summary>
        public void Frustum(Vector2 back, Vector2 front, Vector2 frontOffset, float zFront, float zBack, float cx = 0f, float cy = 0f)
        {
            Vector3 c = new Vector3(cx, cy, 0f);
            Vector3 B(float sx, float sy) => c + new Vector3(sx * back.x / 2f, sy * back.y / 2f, zBack);
            Vector3 F(float sx, float sy) => c + new Vector3(frontOffset.x + sx * front.x / 2f, frontOffset.y + sy * front.y / 2f, zFront);
            // Ordre des sommets : sens horaire vu de l'extérieur (convention Unity).
            Quad(F(-1, -1), F(-1, 1), F(1, 1), F(1, -1));   // avant
            Quad(B(1, -1), B(1, 1), B(-1, 1), B(-1, -1));   // dos
            Quad(B(-1, 1), B(1, 1), F(1, 1), F(-1, 1));     // haut
            Quad(F(-1, -1), F(1, -1), B(1, -1), B(-1, -1)); // bas
            Quad(B(-1, -1), B(-1, 1), F(-1, 1), F(-1, -1)); // gauche
            Quad(F(1, -1), F(1, 1), B(1, 1), B(1, -1));     // droite
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        public void Fill(Mesh m, string name)
        {
            m.Clear();
            m.name = name;
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.SetUVs(0, uv);
            m.RecalculateNormals(); // sommets séparés par face -> facettes nettes
            m.RecalculateTangents();
            m.RecalculateBounds();
        }
    }
}
