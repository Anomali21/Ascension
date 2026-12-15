using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor helper that keeps climbing holds glued to the level geometry.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>Automatic mode</b> (menu Escalade > Prises : coller automatiquement au décor, on by default): when a hold
/// (<see cref="ClimbHold"/>) has been moved in the Scene view, it is snapped as soon as the mouse button is released:
/// its back is placed against the nearest surface and it is turned to face away from it.</item>
/// <item><b>Manual command</b> (Escalade > Coller les prises sélectionnées au décor, Alt+H): snaps every selected hold,
/// including holds nested under a selected parent.</item>
/// </list>
/// The search uses <see cref="Collider.ClosestPoint"/> against the solid colliders of the hold's own scene, so it works
/// both in regular scenes and in prefab mode (campaign chunks), without relying on the physics simulation.
/// Triggers, other holds, the player and non-convex mesh colliders are ignored. Everything is undoable.
/// At runtime, <see cref="ClimbHold"/> still re-orients the hold (random roll), so only the position really matters here.
/// </remarks>
[InitializeOnLoad]
public static class HoldSnapper
{
    private const string PrefKey = "HoldSnapper.Auto";
    private const string AutoMenu = "Escalade/Prises : coller automatiquement au décor";

    /// <summary>Maximum distance (metres) between a hold and a surface for the snap to happen.</summary>
    public const float MaxDistance = 1.5f;

    /// <summary>How deep the back of the hold sinks into the surface (metres), so no gap is visible.</summary>
    private const float Embed = 0.02f;

    private static readonly HashSet<ClimbHold> Pending = new HashSet<ClimbHold>();
    private static bool snapping;

    static HoldSnapper()
    {
        Undo.postprocessModifications += OnModifications;
        EditorApplication.update += OnUpdate;
    }

    private static bool Auto
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    /// <summary>Toggles the automatic snapping of moved holds.</summary>
    [MenuItem(AutoMenu, priority = 50)]
    private static void ToggleAuto() => Auto = !Auto;

    [MenuItem(AutoMenu, true)]
    private static bool ToggleAutoValidate()
    {
        Menu.SetChecked(AutoMenu, Auto);
        return true;
    }

    /// <summary>Snaps every selected hold (and holds under selected objects) to the nearest surface.</summary>
    [MenuItem("Escalade/Coller les prises sélectionnées au décor &h", priority = 51)]
    public static void SnapSelection()
    {
        int n = 0, total = 0;
        foreach (GameObject go in Selection.gameObjects)
            foreach (ClimbHold h in go.GetComponentsInChildren<ClimbHold>())
            {
                total++;
                if (Snap(h)) n++;
            }
        Debug.Log($"[Prises] {n}/{total} prise(s) collée(s) au décor.");
    }

    // Records holds whose position was changed through the editor (Move tool, inspector...).
    private static UndoPropertyModification[] OnModifications(UndoPropertyModification[] mods)
    {
        if (snapping || !Auto) return mods;
        foreach (UndoPropertyModification m in mods)
        {
            if (m.currentValue == null || !(m.currentValue.target is Transform t)) continue;
            if (!m.currentValue.propertyPath.StartsWith("m_LocalPosition")) continue;
            var hold = t.GetComponent<ClimbHold>();
            if (hold != null) Pending.Add(hold);
        }
        return mods;
    }

    // Snaps pending holds once the user has released the handle (no control is being dragged anymore).
    private static void OnUpdate()
    {
        if (Pending.Count == 0 || GUIUtility.hotControl != 0 || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var list = new List<ClimbHold>(Pending);
        Pending.Clear();
        foreach (ClimbHold h in list)
            if (h != null) Snap(h);
    }

    /// <summary>
    /// Moves the hold so that its back lies on the nearest solid surface (within <see cref="MaxDistance"/>)
    /// and rotates it so its back (local +Z) faces that surface, keeping it as upright as possible.
    /// </summary>
    /// <returns>True if a surface was found and the hold was snapped.</returns>
    public static bool Snap(ClimbHold hold)
    {
        Transform t = hold.transform;
        if (!FindSurface(hold, t.position, out Vector3 point, out Vector3 normal)) return false;

        float back = 0.5f * Mathf.Abs(t.lossyScale.z); // hold meshes have their back face at local z = +0.5
        Vector3 up = Vector3.ProjectOnPlane(t.up, normal);
        if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(Vector3.up, normal);
        if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(Vector3.forward, normal);

        snapping = true;
        try
        {
            Undo.RecordObject(t, "Coller la prise");
            t.SetPositionAndRotation(point + normal * (back - Embed), Quaternion.LookRotation(-normal, up));
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        finally { snapping = false; }
        return true;
    }

    // Closest point on any solid collider of the hold's scene, with the outward surface normal at that point.
    private static bool FindSurface(ClimbHold hold, Vector3 p, out Vector3 bestPoint, out Vector3 bestNormal)
    {
        bestPoint = bestNormal = Vector3.zero;
        float best = MaxDistance;
        Physics.SyncTransforms(); // in edit mode, collider poses are not refreshed automatically after a move

        foreach (GameObject root in hold.gameObject.scene.GetRootGameObjects())
            foreach (Collider c in root.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger) continue;
                if (c is MeshCollider mc && !mc.convex) continue; // ClosestPoint is not supported on concave meshes
                if (c is TerrainCollider) continue;
                if (c.GetComponentInParent<ClimbHold>() != null) continue;
                if (c.GetComponentInParent<ClimbingLocomotion>() != null) continue;

                if (!ClosestOnSurface(c, p, out Vector3 q, out Vector3 n)) continue;
                float d = Vector3.Distance(p, q);
                if (d < best) { best = d; bestPoint = q; bestNormal = n; }
            }
        return bestNormal != Vector3.zero;
    }

    // Closest surface point and outward normal. Handles points inside a BoxCollider (pushed to the nearest face);
    // for other shapes, a point inside the collider is ignored.
    private static bool ClosestOnSurface(Collider c, Vector3 p, out Vector3 point, out Vector3 normal)
    {
        point = c.ClosestPoint(p);
        normal = p - point;
        if (normal.sqrMagnitude > 1e-8f)
        {
            normal.Normalize();
            return true;
        }
        if (!(c is BoxCollider box)) return false;

        // Inside the box: find the face with the smallest world-space distance.
        Transform bt = box.transform;
        Vector3 local = bt.InverseTransformPoint(p) - box.center;
        Vector3 half = box.size * 0.5f;
        Vector3 scale = bt.lossyScale;
        int axis = 0;
        float bestGap = float.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            float gap = (half[i] - Mathf.Abs(local[i])) * Mathf.Abs(scale[i]);
            if (gap < bestGap) { bestGap = gap; axis = i; }
        }
        float sign = local[axis] >= 0f ? 1f : -1f;
        Vector3 onFace = local;
        onFace[axis] = half[axis] * sign;
        point = bt.TransformPoint(onFace + box.center);
        Vector3 localNormal = Vector3.zero;
        localNormal[axis] = sign;
        normal = bt.TransformDirection(localNormal).normalized;
        return true;
    }
}
