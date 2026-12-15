using UnityEngine;

/// <summary>
/// A hand-made map piece for the campaign (put this component on the root of a prefab).
/// </summary>
/// <remarks>
/// Rules (see Docs/Campagne_Bouts_De_Map.md):
/// <list type="bullet">
///   <item>"Entree": where the player ARRIVES (at floor level). The floor under the Entree is provided by the PREVIOUS chunk.</item>
///   <item>"Sortie": where the NEXT chunk begins. This chunk must provide the floor under the Sortie,
///         extending at least 1.5 m in front of it.</item>
///   <item>Both face forward (blue Z arrow): the walking / wall direction.</item>
///   <item>The generator snaps this chunk's Entree onto the previous chunk's Sortie (position + rotation),
///         so a Sortie rotated by 90 degrees creates a turn.</item>
/// </list>
/// </remarks>
public class MapChunk : MonoBehaviour
{
    /// <summary>Role of a chunk in the campaign sequence.</summary>
    public enum ChunkType
    {
        Depart,   // the very first chunk (the player spawns here)
        Normal,   // a climbing section
        Repos,    // a rest stop: checkpoint, items to pick up
        Arrivee,  // the last chunk (flag, end of the campaign)
    }

    [SerializeField] private ChunkType type = ChunkType.Normal;
    [Tooltip("Player arrival point (at floor level). Blue arrow = forward.")]
    [SerializeField] private Transform entree;
    [Tooltip("Point where the next chunk begins (at floor level). Not needed for an Arrivee chunk.")]
    [SerializeField] private Transform sortie;

    [Header("Generator selection")]
    [Tooltip("Minimum difficulty (1 = easy ... 5 = very hard) at which this chunk can be drawn.")]
    [Range(1, 5)] [SerializeField] private int difficultyMin = 1;
    [Range(1, 5)] [SerializeField] private int difficultyMax = 5;
    [Tooltip("Relative chance of being picked (2 = twice as often as a chunk with 1).")]
    [Min(0.01f)] [SerializeField] private float weight = 1f;

    /// <summary>Role of this chunk in the sequence.</summary>
    public ChunkType Type => type;
    /// <summary>Entry anchor: where the player arrives; snapped onto the previous chunk's <see cref="Sortie"/>.</summary>
    public Transform Entree => entree;
    /// <summary>Exit anchor: where the next chunk begins (unused for <see cref="ChunkType.Arrivee"/>).</summary>
    public Transform Sortie => sortie;
    /// <summary>Relative selection weight for the generator's weighted random draw.</summary>
    public float Weight => weight;
    /// <summary>Whether this chunk may be drawn at difficulty <paramref name="d"/> (inclusive range check).</summary>
    public bool FitsDifficulty(int d) => d >= difficultyMin && d <= difficultyMax;
    /// <summary>How far <paramref name="d"/> is from this chunk's difficulty range (0 = inside it).</summary>
    public int DifficultyDistance(int d) => d < difficultyMin ? difficultyMin - d : d > difficultyMax ? d - difficultyMax : 0;

    /// <summary>Computes the world-space box enclosing all solid (non-trigger) colliders of the chunk, used to avoid overlaps.</summary>
    /// <returns>The enclosing bounds, or a zero-size box at the root position if the chunk has no solid collider.</returns>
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

    /// <summary>Moves and rotates this chunk so that its Entree lands exactly on the given pose.</summary>
    /// <param name="position">Target world position for the Entree.</param>
    /// <param name="rotation">Target world rotation for the Entree.</param>
    public void AlignEntreeTo(Vector3 position, Quaternion rotation)
    {
        // Entree position / rotation relative to the chunk root.
        Vector3 localPos = transform.InverseTransformPoint(entree.position);
        Quaternion localRot = Quaternion.Inverse(transform.rotation) * entree.rotation;
        transform.rotation = rotation * Quaternion.Inverse(localRot);
        transform.position = position - transform.rotation * Vector3.Scale(localPos, transform.lossyScale);
    }

    // ------------------------------------------------------------------
    //  Visual aids in the Scene view
    // ------------------------------------------------------------------

    private void OnDrawGizmos()
    {
        DrawAnchor(entree, new Color(0.2f, 1f, 0.3f), "ENTREE");
        if (type != ChunkType.Arrivee) DrawAnchor(sortie, new Color(1f, 0.35f, 0.2f), "SORTIE");
    }

    private void OnDrawGizmosSelected()
    {
        // Player silhouette (1.8 m) at the Entree, to keep the scale in mind.
        if (entree != null)
        {
            Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.5f);
            Gizmos.DrawWireCube(entree.position + Vector3.up * 0.9f, new Vector3(0.5f, 1.8f, 0.5f));
        }
        // Floor area this chunk must provide around the Sortie (1 m behind to 1.5 m in front).
        if (sortie != null && type != ChunkType.Arrivee)
        {
            Gizmos.color = new Color(1f, 0.35f, 0.2f, 0.5f);
            Gizmos.matrix = Matrix4x4.TRS(sortie.position, sortie.rotation, Vector3.one);
            Gizmos.DrawWireCube(new Vector3(0f, 0f, 0.25f), new Vector3(2f, 0.05f, 2.5f));
            Gizmos.matrix = Matrix4x4.identity;
        }
    }

    // Draws a sphere + forward arrow for an anchor, with a text label in the editor.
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
