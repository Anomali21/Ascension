using UnityEngine;

/// <summary>Petits outils pour poser un modèle Blender (FBX) dans le jeu.</summary>
public static class ModelUtil
{
    /// <summary>
    /// Crée une copie du modèle sous "parent", sans colliders (ce sont les scripts qui gèrent les collisions).
    /// </summary>
    public static GameObject Spawn(GameObject model, Transform parent, string name)
    {
        GameObject m = Object.Instantiate(model, parent, false);
        m.name = name;
        foreach (Collider c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return m;
    }

    /// <summary>Boîte qui entoure tous les meshes du modèle, mesurée dans le repère de sa racine.</summary>
    public static Bounds LocalBounds(GameObject root)
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 toRoot = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = toRoot.MultiplyPoint3x4(corner);
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        return b;
    }
}
