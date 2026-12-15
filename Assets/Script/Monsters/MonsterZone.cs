using UnityEngine;

/// <summary>
/// ZONE DE MONSTRES : une boîte (BoxCollider) qui délimite une section de la map.
///
///  - Un monstre qui se trouve dans une zone au démarrage lui appartient (ou on l'assigne à la main
///    dans son champ "Zone").
///  - Il ne chasse le joueur QUE si le joueur est dans la même zone.
///  - Il ne sort jamais de sa zone : s'il est poussé dehors, il y revient.
///
/// Un monstre sans zone chasse partout (mais toujours avec sa portée de vue limitée).
/// La boîte est un trigger : elle ne bloque rien et n'est pas attrapable.
/// </summary>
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

    private BoxCollider Box => box != null ? box : (box = GetComponent<BoxCollider>());

    /// <summary>Le point est-il dans la zone ?</summary>
    public bool Contains(Vector3 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint) - Box.center;
        Vector3 half = Box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    /// <summary>Le point de la zone le plus proche (le point lui-même s'il est dedans).</summary>
    public Vector3 Clamp(Vector3 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint) - Box.center;
        Vector3 half = Box.size * 0.5f;
        local = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), Mathf.Clamp(local.y, -half.y, half.y), Mathf.Clamp(local.z, -half.z, half.z));
        return transform.TransformPoint(local + Box.center);
    }

    /// <summary>Trouve la zone qui contient ce point (null si aucune).</summary>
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
