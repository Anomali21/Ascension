using UnityEngine;

/// <summary>
/// Climbing hold: marks any object as grabbable by the player's hands.
/// </summary>
/// <remarks>
/// <para>
/// Hands (<see cref="ClimbHand"/>) query the colliders around them; when one belongs to a
/// <see cref="ClimbHold"/>, the hand knows it can attach to it.
/// </para>
/// <para>
/// Optional random look ("Random Look" section): at startup the hold picks a random SHAPE
/// (from <c>shapes</c>, generated with the editor menu "Escalade &gt; Créer les formes de prises")
/// and a random COLOR, snaps itself against the nearest wall (its local Z axis points into the wall)
/// and glows slightly to catch the eye. Its size is its Scale (X = width, Y = height, Z = thickness).
/// </para>
/// <para>
/// Requirements:
/// <list type="bullet">
/// <item>A Collider (Sphere, Box, convex Mesh...). Tip: enable "Is Trigger" so the player's body
/// passes through small holds instead of bumping into them.</item>
/// <item>A Renderer (optional) for the highlight shown when a hand is close enough.</item>
/// </list>
/// </para>
/// </remarks>
[RequireComponent(typeof(Collider))]
public class ClimbHold : MonoBehaviour
{
    [Header("Highlight")]
    [Tooltip("Color shown when a hand is close enough to grab the hold.")]
    [SerializeField] private Color hoverColor = new Color(1f, 0.85f, 0.3f);

    [Tooltip("Color shown while a hand is holding the hold.")]
    [SerializeField] private Color grabbedColor = new Color(0.4f, 1f, 0.4f);

    [Header("Stamina")]
    [Tooltip("Multiplies hand fatigue on this hold. 1 = normal, 0.3 = resting hold, 2 = hard hold.")]
    [SerializeField] private float staminaDrainMultiplier = 1f;
    /// <summary>
    /// Multiplier applied to the stamina drain of a hand holding this hold
    /// (1 = normal, below 1 = resting hold, above 1 = hard hold).
    /// </summary>
    public float StaminaDrainMultiplier => staminaDrainMultiplier;

    [Header("Random Look")]
    [Tooltip("At startup: random shape + color, and the hold snaps itself against the wall.")]
    [SerializeField] private bool randomLook = true;
    [Tooltip("Possible shapes (one is picked at random).")]
    [SerializeField] private Mesh[] shapes;
    [Tooltip("Possible colors (avoid yellow and green: they are the hover / grabbed colors).")]
    [SerializeField] private Color[] colors =
    {
        new Color(1f, 0.45f, 0.42f),   // light red
        new Color(0.95f, 0.36f, 0.34f), // soft red
        new Color(1f, 0.55f, 0.5f),    // pale coral red
    };
    [Tooltip("Glow intensity (emission). 0 = no glow.")]
    [SerializeField, Range(0f, 2f)] private float glow = 0.06f; // faint: holds mostly pop out when the head lamp lights them (glossy material)
    [Tooltip("Maximum random rotation around the wall normal (degrees).")]
    [SerializeField] private float maxRoll = 35f;

    // The visible Renderer whose color is changed. May live on a child object.
    private Renderer rend;
    private Color baseColor;

    // Number of hands hovering / holding this hold (two hands, so 0, 1 or 2).
    private int hoverCount;
    private int grabCount;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    /// <summary>True if at least one hand is holding this hold.</summary>
    public bool IsGrabbed => grabCount > 0;

    /// <summary>
    /// Adds a hold that keeps its own look and orientation (no random shape / color, no snapping against the wall).
    /// Use it for runtime objects that are already placed correctly, e.g. a planted piton or the thrown bar.
    /// </summary>
    /// <param name="go">Object to make grabbable (needs a trigger collider).</param>
    /// <returns>The added hold.</returns>
    public static ClimbHold AddFixed(GameObject go)
    {
        // Awake runs inside AddComponent on an active object: deactivate first so the flag is set before Awake.
        bool wasActive = go.activeSelf;
        go.SetActive(false);
        var hold = go.AddComponent<ClimbHold>();
        hold.randomLook = false;
        go.SetActive(wasActive);
        return hold;
    }

    private void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        if (randomLook) RandomizeLook();
        // "rend.material" creates a per-object COPY of the material,
        // so changing its color does not recolor every other hold.
        if (rend != null) baseColor = rend.material.color;
        RefreshColor();
    }

    /// <summary>Picks a random mesh from <c>shapes</c> and a slightly brightness-jittered color from <c>colors</c>.</summary>
    private void RandomizeLook()
    {
        // Shape
        var mf = GetComponent<MeshFilter>();
        if (mf != null && shapes != null && shapes.Length > 0)
        {
            Mesh m = shapes[Random.Range(0, shapes.Length)];
            if (m != null) mf.sharedMesh = m;
        }

        // Color
        if (rend != null && colors != null && colors.Length > 0)
        {
            Color c = colors[Random.Range(0, colors.Length)];
            c *= Random.Range(0.85f, 1.05f);
            c.a = 1f;
            rend.material.color = c;
        }
    }

    // Orientation is done in Start (not Awake): generated map chunks are moved into place
    // right after being instantiated, so by Start the wall is at its final position.
    private void Start()
    {
        if (randomLook) StickToWall();
    }

    /// <summary>Orients the hold so its back (local +Z) faces the nearest surface, with a random roll.</summary>
    private void StickToWall()
    {
        // Back of the hold (+Z) against the nearest surface.
        if (FindWall(out Vector3 normal))
        {
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal);
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(transform.up, normal); // floor or ceiling
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(Vector3.forward, normal);
            Quaternion rot = Quaternion.AngleAxis(Random.Range(-maxRoll, maxRoll), normal) * Quaternion.LookRotation(-normal, up);
            transform.rotation = rot;
        }
    }

    /// <summary>Finds the nearest solid surface (raycasts along the 6 world axes) to snap onto.</summary>
    /// <param name="normal">Surface normal of the closest hit, or zero if none was found.</param>
    /// <returns>True if a surface was found within reach.</returns>
    private bool FindWall(out Vector3 normal)
    {
        normal = Vector3.zero;
        float best = float.MaxValue;
        Vector3 p = transform.position;
        float reach = Mathf.Max(transform.lossyScale.x, transform.lossyScale.y, transform.lossyScale.z) + 0.3f;
        foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down })
        {
            // Start slightly behind: if the hold's center is already inside the wall, it is still found.
            Vector3 from = p - d * 0.15f;
            foreach (RaycastHit h in Physics.RaycastAll(from, d, reach + 0.15f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<ClimbHold>() != null) continue;
                if (h.collider.GetComponentInParent<ClimbingLocomotion>() != null) continue; // the player
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue; // moving objects
                if (h.distance < best && h.distance > 0f) { best = h.distance; normal = h.normal; }
            }
        }
        return best < float.MaxValue;
    }

    // ---- Called by ClimbHand ----

    /// <summary>Adds (+1) or removes (-1) a hovering hand and refreshes the highlight. Clamped at 0.</summary>
    /// <param name="amount">+1 when a hand starts hovering, -1 when it stops.</param>
    public void AddHover(int amount) { hoverCount = Mathf.Max(0, hoverCount + amount); RefreshColor(); }
    /// <summary>Adds (+1) or removes (-1) a holding hand and refreshes the highlight. Clamped at 0.</summary>
    /// <param name="amount">+1 when a hand grabs the hold, -1 when it releases it.</param>
    public void AddGrab(int amount)  { grabCount  = Mathf.Max(0, grabCount  + amount); RefreshColor(); }

    /// <summary>Applies the color for the current state (grabbed &gt; hovered &gt; base) and its emission.</summary>
    private void RefreshColor()
    {
        if (rend == null) return;
        Color c = grabCount > 0 ? grabbedColor : hoverCount > 0 ? hoverColor : baseColor;
        Material m = rend.material;
        m.color = c;
        if (m.HasProperty(EmissionId))
            m.SetColor(EmissionId, c * (grabCount + hoverCount > 0 ? Mathf.Max(glow * 2.5f, 0.5f) : glow)); // brighter when hovered / held
    }
}
