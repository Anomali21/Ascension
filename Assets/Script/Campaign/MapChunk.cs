using UnityEngine;

/// <summary>
/// UN BOUT DE MAP PRÉCONÇU pour la campagne (à mettre sur la racine d'un prefab).
///
/// Règles (voir Docs/Campagne_Bouts_De_Map.md) :
///   - "Entree" : là où le joueur ARRIVE (au sol). Le sol sous l'Entree est fourni par le bout PRÉCÉDENT.
///   - "Sortie" : là où le bout SUIVANT commence. Ce bout doit fournir le sol sous la Sortie,
///                jusqu'à au moins 1,5 m devant elle.
///   - Les deux regardent vers l'avant (flèche bleue Z) : la direction de la marche / du mur.
///   - Le générateur colle l'Entree de ce bout sur la Sortie du précédent (position + rotation),
///     donc une Sortie tournée de 90° fait un virage.
/// </summary>
public class MapChunk : MonoBehaviour
{
    public enum ChunkType
    {
        Depart,   // tout premier bout (le joueur y apparaît)
        Normal,   // un passage d'escalade
        Repos,    // une pause : checkpoint, objets à ramasser
        Arrivee,  // le dernier bout (drapeau, fin de la campagne)
    }

    [SerializeField] private ChunkType type = ChunkType.Normal;
    [Tooltip("Point d'arrivée du joueur (au sol). Flèche bleue = vers l'avant.")]
    [SerializeField] private Transform entree;
    [Tooltip("Point où commence le bout suivant (au sol). Inutile pour un bout Arrivee.")]
    [SerializeField] private Transform sortie;

    [Header("Choix par le générateur")]
    [Tooltip("Difficulté minimale (1 = facile ... 5 = très dur) à laquelle ce bout peut sortir.")]
    [Range(1, 5)] [SerializeField] private int difficultyMin = 1;
    [Range(1, 5)] [SerializeField] private int difficultyMax = 5;
    [Tooltip("Chance relative d'être choisi (2 = deux fois plus souvent qu'un bout à 1).")]
    [Min(0.01f)] [SerializeField] private float weight = 1f;

    public ChunkType Type => type;
    public Transform Entree => entree;
    public Transform Sortie => sortie;
    public float Weight => weight;
    public bool FitsDifficulty(int d) => d >= difficultyMin && d <= difficultyMax;

    /// <summary>Boîte qui englobe tous les colliders solides du bout (pour éviter les chevauchements).</summary>
    public Bounds ComputeBounds()
    {
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        return b;
    }

    /// <summary>Place ce bout pour que son Entree tombe exactement sur "anchor" (position + direction).</summary>
    public void AlignEntreeTo(Vector3 position, Quaternion rotation)
    {
        // Position / rotation de l'Entree par rapport à la racine du bout.
        Vector3 localPos = transform.InverseTransformPoint(entree.position);
        Quaternion localRot = Quaternion.Inverse(transform.rotation) * entree.rotation;
        transform.rotation = rotation * Quaternion.Inverse(localRot);
        transform.position = position - transform.rotation * Vector3.Scale(localPos, transform.lossyScale);
    }

    // ------------------------------------------------------------------
    //  Aide visuelle dans la Scene view
    // ------------------------------------------------------------------

    private void OnDrawGizmos()
    {
        DrawAnchor(entree, new Color(0.2f, 1f, 0.3f), "ENTREE");
        if (type != ChunkType.Arrivee) DrawAnchor(sortie, new Color(1f, 0.35f, 0.2f), "SORTIE");
    }

    private void OnDrawGizmosSelected()
    {
        // Silhouette du joueur (1,8 m) à l'Entree, pour avoir l'échelle en tête.
        if (entree != null)
        {
            Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.5f);
            Gizmos.DrawWireCube(entree.position + Vector3.up * 0.9f, new Vector3(0.5f, 1.8f, 0.5f));
        }
        // Zone de sol que ce bout doit fournir devant la Sortie.
        if (sortie != null && type != ChunkType.Arrivee)
        {
            Gizmos.color = new Color(1f, 0.35f, 0.2f, 0.5f);
            Gizmos.matrix = Matrix4x4.TRS(sortie.position, sortie.rotation, Vector3.one);
            Gizmos.DrawWireCube(new Vector3(0f, 0f, 0.25f), new Vector3(2f, 0.05f, 2.5f));
            Gizmos.matrix = Matrix4x4.identity;
        }
    }

    private static void DrawAnchor(Transform t, Color color, string label)
    {
        if (t == null) return;
        Gizmos.color = color;
        Gizmos.DrawSphere(t.position, 0.15f);
        Gizmos.DrawLine(t.position, t.position + t.forward * 1f);
        Gizmos.DrawLine(t.position + t.forward * 1f, t.position + t.forward * 0.75f + t.right * 0.2f);
        Gizmos.DrawLine(t.position + t.forward * 1f, t.position + t.forward * 0.75f - t.right * 0.2f);
#if UNITY_EDITOR
        UnityEditor.Handles.color = color;
        UnityEditor.Handles.Label(t.position + Vector3.up * 0.4f, label);
#endif
    }
}
