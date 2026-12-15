using UnityEngine;

/// <summary>Small helpers for placing Blender (FBX) models in the game.</summary>
public static class ModelUtil
{
    /// <summary>
    /// Instantiates a copy of the model under <paramref name="parent"/> and strips all its colliders
    /// (collisions are handled by the gameplay scripts, not by the imported mesh).
    /// </summary>
    /// <param name="model">Model asset or prefab to copy.</param>
    /// <param name="parent">Parent transform (local transform is kept).</param>
    /// <param name="name">Name given to the instance.</param>
    /// <returns>The new instance.</returns>
    public static GameObject Spawn(GameObject model, Transform parent, string name)
    {
        GameObject m = Object.Instantiate(model, parent, false);
        m.name = name;
        // DestroyImmediate so the colliders do not linger for one frame.
        foreach (Collider c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return m;
    }

    /// <summary>
    /// Bounding box enclosing all meshes of the model, expressed in the root's local space.
    /// </summary>
    /// <param name="root">Model root.</param>
    /// <returns>Local-space bounds (empty bounds at the origin if there is no mesh).</returns>
    public static Bounds LocalBounds(GameObject root)
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 toRoot = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            // Transform the 8 corners of each mesh's bounds into root space and encapsulate them.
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
