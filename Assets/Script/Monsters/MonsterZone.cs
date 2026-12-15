using UnityEngine;

/// <summary>
/// Monster zone: a box (<see cref="BoxCollider"/>) that delimits a section of the map.
/// </summary>
/// <remarks>
/// <list type="bullet">
///   <item>A monster located inside a zone at start-up belongs to it (or it can be assigned manually through the monster's "Zone" field).</item>
///   <item>A monster chases the player ONLY while the player is inside the same zone.</item>
///   <item>A monster never leaves its zone: if pushed out, it is brought back in.</item>
/// </list>
/// A monster without a zone chases anywhere (still limited by its view range).
/// The box is a trigger: it blocks nothing and cannot be grabbed.
/// </remarks>
[RequireComponent(typeof(BoxCollider))]
public class MonsterZone : MonoBehaviour
{
    [SerializeField] private Color gizmoColor = new Color(1f, 0.2f, 0.2f, 0.15f);

    private BoxCollider box;

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

    // Lazy accessor: also works before Awake (edit-mode gizmos, or calls from other objects' Awake/Start).
    private BoxCollider Box => box != null ? box : (box = GetComponent<BoxCollider>());

    /// <summary>Tests whether a point lies inside the zone (oriented box, honours the transform's rotation and scale).</summary>
    /// <param name="worldPoint">Point in world space.</param>
    /// <returns>True if the point is inside the box (boundary included).</returns>
    public bool Contains(Vector3 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint) - Box.center;
        Vector3 half = Box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    /// <summary>Returns the closest point of the zone to <paramref name="worldPoint"/>.</summary>
    /// <param name="worldPoint">Point in world space.</param>
    /// <returns>The clamped point in world space (the point itself if it is already inside).</returns>
    public Vector3 Clamp(Vector3 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint) - Box.center;
        Vector3 half = Box.size * 0.5f;
        local = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), Mathf.Clamp(local.y, -half.y, half.y), Mathf.Clamp(local.z, -half.z, half.z));
        return transform.TransformPoint(local + Box.center);
    }

    /// <summary>Finds the zone containing a point.</summary>
    /// <param name="worldPoint">Point in world space.</param>
    /// <returns>The first zone found that contains the point, or null if none. If zones overlap, which one is returned is unspecified.</returns>
    public static MonsterZone FindAt(Vector3 worldPoint)
    {
        foreach (MonsterZone z in FindObjectsByType<MonsterZone>(FindObjectsSortMode.None))
            if (z.Contains(worldPoint)) return z;
        return null;
    }

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = gizmoColor;
        Gizmos.DrawCube(Box.center, Box.size);
        Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 1f);
        Gizmos.DrawWireCube(Box.center, Box.size);
    }
}
