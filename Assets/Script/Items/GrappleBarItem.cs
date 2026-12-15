using UnityEngine;

/// <summary>
/// Metal grapple bar. Use THROWS it (it sticks into a surface and becomes a climbable hold, see
/// <see cref="ThrownBar"/>) and the throwing hand becomes EMPTY (free to climb). Pressing use with an empty hand
/// RECALLS it: it flies back into that hand. Only one bar exists at a time.
/// </summary>
/// <remarks>
/// Gotcha: recalling the bar while hanging on it makes the player let go (the hold is disabled).
/// In VR, a faint aim line shows where the bar will be thrown while the item is held in a free hand.
/// </remarks>
public class GrappleBarItem : Item
{
    [Header("Bar")]
    [SerializeField] private float throwSpeed = 25f;
    [Tooltip("Bar length (m).")]
    [SerializeField] private float barLength = 1f;
    [SerializeField] private Color barColor = new Color(0.55f, 0.6f, 0.65f);

    [Tooltip("Optional: your own prefab (Rigidbody + collider + ThrownBar + ClimbHold).\n" +
             "Empty = a simple bar is built automatically.")]
    [SerializeField] private ThrownBar barPrefab;

    [Tooltip("Optional: the bar's 3D model (Assets/blender/Metal_Bar.fbx).\n" +
             "It is automatically laid along the flight axis and scaled to the bar length. Empty = grey cylinder.")]
    [SerializeField] private GameObject barModel;

    private ThrownBar bar; // the thrown bar (null = in the inventory)

    /// <inheritdoc />
    public override GameObject PreviewModel => barModel;

    /// <summary>The bar is only in the hand when it has not been thrown (flying, stuck or returning = away).</summary>
    public override bool IsInHand => bar == null;

    /// <summary>Where the recalled bar flies back to: slightly below the player's head.</summary>
    public Vector3 ReturnPoint => Owner != null && Owner.Head != null
        ? Owner.Head.position - Vector3.up * 0.3f
        : transform.position;

    private ClimbHand returnHand; // hand that receives the bar when it comes back (null = stays in the inventory)

    /// <inheritdoc />
    protected override bool OnUse(ItemUseContext ctx)
    {
        if (bar != null) { RecallInto(ctx.Hand); return true; } // re-equipped from the menu while away

        bar = barPrefab != null ? Instantiate(barPrefab) : BuildBar();
        // The throwing hand is now empty and free to climb; it gets the bar back if it auto-returns (miss, monster hit).
        returnHand = HandFor(ctx.Hand);
        if (Owner != null) Owner.Equip(returnHand, null);
        Throw(ctx);
        return true;
    }

    /// <summary>
    /// "Use" pressed with an EMPTY hand while the bar is away: recalls it into that hand.
    /// </summary>
    /// <param name="ctx">Use context; <see cref="ItemUseContext.Hand"/> is the empty hand.</param>
    /// <returns>True if the bar was away and is now returning.</returns>
    public override bool OnEmptyHandUse(ItemUseContext ctx)
    {
        if (bar == null || bar.CurrentState == ThrownBar.State.Returning) return false;
        RecallInto(ctx.Hand);
        return true;
    }

    /// <summary>Starts the recall and remembers which hand will receive the bar.</summary>
    private void RecallInto(ClimbHand hand)
    {
        returnHand = HandFor(hand);
        bar.Recall();
    }

    /// <summary>Desktop always uses the right hand's item slot; VR uses the actual hand.</summary>
    private ClimbHand HandFor(ClimbHand hand) =>
        Owner != null && (Owner.IsDesktop || hand == null) ? Owner.RightHand : hand;

    /// <summary>Spawns and launches the bar along the aim (or sticks it at once into a wall right in front).</summary>
    private void Throw(ItemUseContext ctx)
    {
        bar.name = "Barre (lancée)";
        Collider body = ctx.Locomotion != null ? ctx.Locomotion.GetComponent<CharacterController>() : null;

        // Wall very close: stick the bar immediately (otherwise it would spawn INSIDE the wall).
        float spawnDistance = 0.6f;
        // From slightly behind the hand, so a hand already pushed into the wall still finds the wall's surface.
        if (RaycastFromHand(ctx, ctx.Origin, ctx.Direction, spawnDistance + barLength, out RaycastHit hit))
        {
            bar.transform.position = hit.point - ctx.Direction * (barLength / 2f); // never left at the world origin
            bar.Launch(this, ctx.Direction * throwSpeed, barLength / 2f, body);
            bar.StickAt(hit.point, ctx.Direction);
            return;
        }

        bar.transform.position = ctx.Origin + ctx.Direction * (spawnDistance + barLength / 2f);
        bar.Launch(this, ctx.Direction * throwSpeed, barLength / 2f, body);
    }

    /// <summary>
    /// Called by the bar once it has returned to the player; frees the slot for a new throw and puts the bar
    /// back in the hand that recalled it (if that hand is still empty and not gripping a hold).
    /// </summary>
    /// <param name="returned">The bar that came back (ignored if it is not the current one).</param>
    public void OnBarReturned(ThrownBar returned)
    {
        if (returned != bar) return;
        bar = null;
        ClimbHand hand = returnHand;
        returnHand = null;
        if (Owner == null || hand == null || Owner.HandHolding(this) != null) return; // already equipped somewhere
        if (Owner.ItemIn(hand) == null && !hand.IsGrabbing) Owner.Equip(hand, this);
    }

    /// <summary>Bar state: ready / stuck (empty-hand use = recall) / flying / returning (French UI strings).</summary>
    public override string Status => bar == null ? "prête"
        : bar.CurrentState == ThrownBar.State.Stuck ? "plantée (main vide + E/gâchette = rappel)"
        : bar.CurrentState == ThrownBar.State.Flying ? "en vol" : "revient";

    private void OnDestroy()
    {
        if (bar != null) Destroy(bar.gameObject);
        if (aimLine != null) Destroy(aimLine.gameObject);
    }

    // ------------------------------------------------------------------
    //  Aim line (VR): shows where the bar will be thrown
    // ------------------------------------------------------------------

    [Header("Aim (VR)")]
    [SerializeField] private bool showAimLine = true;
    [SerializeField] private float aimLineLength = 4f;
    [SerializeField] private Color aimLineColor = new Color(1f, 1f, 1f, 0.35f);

    private LineRenderer aimLine;

    private void LateUpdate()
    {
        // Only in VR, while the bar is in a hand that is not gripping a hold and has not been thrown yet.
        ClimbHand hand = Owner != null ? Owner.HandHolding(this) : null;
        bool show = showAimLine && hand != null && !Owner.IsDesktop && !hand.IsGrabbing && bar == null;
        if (!show) { if (aimLine != null) aimLine.enabled = false; return; }

        if (aimLine == null) aimLine = CreateAimLine();
        aimLine.enabled = true;
        Vector3 from = hand.transform.position;
        Vector3 dir = Owner.AimDirection(hand);
        float length = aimLineLength;
        if (RaycastSolid(new ItemUseContext { Locomotion = Owner.Locomotion }, from, dir, aimLineLength, out RaycastHit hit))
            length = hit.distance; // stop at the targeted wall
        aimLine.SetPosition(0, from);
        aimLine.SetPosition(1, from + dir * length);
    }

    /// <summary>Creates a thin, semi-transparent, unlit world-space line (URP Unlit, Sprites/Default fallback).</summary>
    private LineRenderer CreateAimLine()
    {
        var go = new GameObject("Barre_Visee");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.widthMultiplier = 0.006f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        var mat = new Material(shader);
        // Switch the URP material to transparent alpha blending at runtime.
        mat.SetFloat("_Surface", 1f); // transparent (URP)
        mat.SetFloat("_Blend", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetColor("_BaseColor", aimLineColor);
        mat.color = aimLineColor;
        lr.sharedMaterial = mat;
        lr.startColor = lr.endColor = aimLineColor;
        return lr;
    }

    /// <summary>
    /// Builds a default bar at runtime: visual (Blender model or cylinder), thin solid collider,
    /// wider trigger grab zone, kinematic-ready Rigidbody, <see cref="ClimbHold"/> and <see cref="ThrownBar"/>.
    /// </summary>
    private ThrownBar BuildBar()
    {
        var root = new GameObject("Barre");

        if (barModel != null) AddModel(root.transform);
        else
        {
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(visual.GetComponent<Collider>()); // immediately: otherwise it still exists for one frame
            visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);  // the cylinder is vertical: lay it along Z
            visual.transform.localScale = new Vector3(0.05f, barLength / 2f, 0.05f);
            visual.GetComponent<Renderer>().material.color = barColor;
        }

        // Thin solid collider: this is what hits walls. The player's body ignores it (see ThrownBar.Launch).
        var solid = root.AddComponent<CapsuleCollider>();
        solid.direction = 2; // Z axis
        solid.height = barLength;
        solid.radius = 0.03f;

        // Wider trigger along the bar: the zone the hands can grab.
        var grabZone = new GameObject("GrabZone");
        grabZone.transform.SetParent(root.transform, false);
        var trigger = grabZone.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.direction = 2;
        trigger.height = barLength;
        trigger.radius = 0.1f;

        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        ClimbHold.AddFixed(root); // no random look: it must stay aligned with its flight
        return root.AddComponent<ThrownBar>();
    }

    /// <summary>
    /// Places the Blender model: its longest axis is laid along Z (the flight direction),
    /// it is centered on the root and scaled to <c>barLength</c>.
    /// </summary>
    private void AddModel(Transform root)
    {
        GameObject m = ModelUtil.Spawn(barModel, root, "BarModel");
        Bounds b = ModelUtil.LocalBounds(m);
        Vector3 s = b.size;
        Vector3 longAxis = s.x >= s.y && s.x >= s.z ? Vector3.right : s.y >= s.z ? Vector3.up : Vector3.forward;
        float length = Vector3.Dot(s, longAxis);
        float scale = length > 0.0001f ? barLength / length : 1f;

        m.transform.localRotation = Quaternion.FromToRotation(longAxis, Vector3.forward);
        m.transform.localScale = Vector3.one * scale;
        m.transform.localPosition = -(m.transform.localRotation * (b.center * scale));
    }
}
