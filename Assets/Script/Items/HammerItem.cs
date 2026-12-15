using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hammer: hits everything that can take damage (<see cref="IDamageable"/>: monsters...)
/// in a cone in front of the camera (desktop) or a small sphere in front of the hand (VR).
/// </summary>
/// <remarks>
/// When a <c>model</c> is assigned, the hammer renders its own held model (parented to the camera on
/// desktop or to the holding hand in VR) and animates a swing around the wrist; otherwise a brief
/// placeholder cube is flashed at the impact point.
/// </remarks>
public class HammerItem : Item
{
    [Header("Hammer")]
    [SerializeField] private int damage = 1;
    [Tooltip("Knockback force applied to the target.")]
    [SerializeField] private float pushForce = 6f;

    [Header("Desktop: cone in front of the camera")]
    [Tooltip("Hit range on desktop (m, from the camera).")]
    [SerializeField] private float desktopReach = 2f;
    [Tooltip("Half-angle of the hit cone on desktop (°): no need for pixel-perfect aiming.")]
    [SerializeField] private float coneAngleDesktop = 40f;

    [Header("VR: sphere in front of the hand")]
    [Tooltip("Distance of the hit center from the hand (VR).")]
    [SerializeField] private float reachVR = 0.35f;
    [Tooltip("Radius of the hit zone (VR).")]
    [SerializeField] private float hitRadius = 0.6f;
    [SerializeField] private Color hammerColor = new Color(0.45f, 0.3f, 0.2f);

    [Header("Held model")]
    [Tooltip("The hammer's 3D model (Assets/blender/Martal.fbx). Empty = legacy flashing cube.")]
    [SerializeField] private GameObject model;
    [Tooltip("Length of the held hammer (m): the model is scaled to this size.")]
    [SerializeField] private float modelLength = 0.45f;
    [Tooltip("Desktop: hammer position relative to the camera (right, down, forward).")]
    [SerializeField] private Vector3 desktopOffset = new Vector3(0.3f, -0.4f, 0.5f);
    [Tooltip("Desktop: rest tilt (°).")]
    [SerializeField] private Vector3 desktopRestEuler = new Vector3(-15f, -10f, 0f);

    [Tooltip("VR: rest tilt (°), relative to the controller.\n" +
             "(20, 0, 0) = handle out of the top of the fist, tilted 20° forward, head on top, striking face forward\n" +
             "(the controller anchor uses the OVR convention: +Z forward, +Y up).")]
    [SerializeField] private Vector3 vrRestEuler = new Vector3(20f, 0f, 0f);
    [Tooltip("VR: wrist offset relative to the controller (m).")]
    [SerializeField] private Vector3 vrOffset = Vector3.zero;
    [Tooltip("Rotation applied to the Blender model so the handle lies along +Y and the striking face points to +Z.")]
    [SerializeField] private Vector3 modelEuler = new Vector3(0f, 90f, 0f);
    [Tooltip("Where the hand holds the handle: 0 = very bottom, 1 = just below the head.")]
    [SerializeField, Range(0f, 1f)] private float gripPoint = 0.15f;

    [Header("Swing")]
    [Tooltip("Duration of the downswing (s).")]
    [SerializeField] private float swingDownTime = 0.09f;
    [Tooltip("Duration of the return (s).")]
    [SerializeField] private float swingBackTime = 0.22f;
    [Tooltip("Swing angle on desktop (°).")]
    [SerializeField] private float swingAngleDesktop = 85f;
    [Tooltip("Swing angle in VR (°): smaller, since the player's arm performs the real motion.")]
    [SerializeField] private float swingAngleVR = 45f;

    // Reused overlap buffer (no allocation per hit).
    private readonly Collider[] buffer = new Collider[64];

    /// <summary>Number of targets hit by the last swing (handy for testing).</summary>
    public int LastHitCount { get; private set; }

    /// <inheritdoc />
    protected override bool OnUse(ItemUseContext ctx)
    {
        bool desktop = ctx.Inventory != null && ctx.Inventory.IsDesktop;
        // Desktop: gather everything within reach, then keep only what lies inside the view cone.
        // VR: small sphere in front of the hand (the player's gesture does the aiming).
        Vector3 center = desktop ? ctx.Origin : ctx.Origin + ctx.Direction * reachVR;
        float radius = desktop ? desktopReach : hitRadius;

        // Include triggers too (monsters have one).
        int count = Physics.OverlapSphereNonAlloc(center, radius, buffer, ~0, QueryTriggerInteraction.Collide);
        var alreadyHit = new HashSet<IDamageable>(); // a monster with several colliders is hit only once
        for (int i = 0; i < count; i++)
        {
            IDamageable target = buffer[i].GetComponentInParent<IDamageable>();
            if (target == null || alreadyHit.Contains(target)) continue;
            if (desktop && !InCone(buffer[i], ctx.Origin, ctx.Direction)) continue;
            alreadyHit.Add(target);
            Vector3 push = (buffer[i].transform.position - ctx.Origin).normalized * pushForce;
            target.TakeDamage(damage, push);

            // Spark burst on the struck surface, sprayed back toward the player.
            Collider c = buffer[i];
            Vector3 hit = c is MeshCollider mc && !mc.convex ? c.bounds.ClosestPoint(center) : c.ClosestPoint(center);
            if ((hit - center).sqrMagnitude < 1e-6f) hit = c.bounds.center; // hit point inside the collider
            ImpactBurst.Spawn(hit, ctx.Origin - hit, ImpactBurst.DefaultColor);
        }
        LastHitCount = alreadyHit.Count;

        if (model != null) swingStart = Time.time;
        else ShowSwing(desktop ? ctx.Origin + ctx.Direction * 1.1f : center, ctx.Direction);
        return true; // swinging at nothing is still a valid use
    }

    /// <summary>Is the collider's point closest to the view axis inside the desktop hit cone?</summary>
    private bool InCone(Collider col, Vector3 origin, Vector3 dir)
    {
        Vector3 onAxis = origin + dir * Mathf.Min(desktopReach, Vector3.Distance(origin, col.bounds.center));
        Vector3 closest = col.ClosestPoint(onAxis);
        Vector3 to = closest - origin;
        if (to.sqrMagnitude < 0.0001f) return true; // touching the head
        return Vector3.Angle(dir, to) <= coneAngleDesktop;
    }

    // ------------------------------------------------------------------
    //  Held model + swing animation
    // ------------------------------------------------------------------

    private Transform pivot;          // grip point (the wrist): this is what rotates during the swing
    private ClimbHand holdingHand;    // VR: hand holding the hammer

    /// <inheritdoc />
    public override GameObject PreviewModel => model;

    /// <inheritdoc />
    /// <remarks>Only when a hammer model is assigned; otherwise <see cref="HandVisual"/> shows its generic in-fist visual.</remarks>
    public override bool HasOwnHeldModel => model != null;
    private float swingStart = -10f;

    /// <summary>Is the hammer currently mid-swing? (handy for testing)</summary>
    public bool IsSwinging => Time.time - swingStart < swingDownTime + swingBackTime;

    private void LateUpdate()
    {
        if (model == null || Owner == null) return;
        if (pivot == null) BuildHeldModel();

        bool desktop = Owner.IsDesktop;
        holdingHand = Owner.HandHolding(this); // null = the hammer is in no hand
        Transform parent = desktop ? Owner.Head : holdingHand != null ? holdingHand.transform : null;

        // Visible only when held (and, in VR, when that hand is not gripping a hold).
        bool show = parent != null && holdingHand != null
                    && (desktop || !holdingHand.IsGrabbing);
        pivot.gameObject.SetActive(show);
        if (!show) return;

        if (pivot.parent != parent) pivot.SetParent(parent, false);

        // Rest pose: desktop = bottom-right of the screen, handle up;
        //            VR = held like a real hammer: handle in the fist, head on top, face forward.
        PlaceModel(); // (re-applied every frame so values can be tuned in Play mode)
        Quaternion rest = Quaternion.Euler(desktop ? desktopRestEuler : vrRestEuler);
        pivot.localPosition = desktop ? desktopOffset : vrOffset;
        float angle = SwingCurve() * (desktop ? swingAngleDesktop : swingAngleVR);
        pivot.localRotation = rest * Quaternion.Euler(angle, 0f, 0f); // rotation around the wrist
    }

    /// <summary>Swing progress: 0 = rest, 1 = impact. Fast downswing, softer return.</summary>
    private float SwingCurve()
    {
        float t = Time.time - swingStart;
        if (t < 0f) return 0f;
        if (t < swingDownTime) { float k = t / swingDownTime; return k * k; } // accelerates into the impact
        t -= swingDownTime;
        if (t < swingBackTime) return 1f - Mathf.SmoothStep(0f, 1f, t / swingBackTime);
        return 0f;
    }

    /// <summary>
    /// Creates the held hammer. Pivot convention: handle along +Y, striking face toward +Z,
    /// grip near the bottom of the handle. The swing rotates around the pivot's X axis.
    /// </summary>
    private void BuildHeldModel()
    {
        pivot = new GameObject("HammerHeld").transform;
        heldModel = ModelUtil.Spawn(model, pivot, "HammerModel").transform;
        modelBounds = ModelUtil.LocalBounds(heldModel.gameObject); // measured in the model's own space
        PlaceModel();
    }

    private Transform heldModel;
    private Bounds modelBounds;

    /// <summary>Applies the model's scale, rotation and grip offset inside the pivot (the pivot = the wrist).</summary>
    private void PlaceModel()
    {
        if (heldModel == null) return;
        Bounds b = modelBounds;
        float scale = b.size.y > 0.0001f ? modelLength / b.size.y : 1f;

        // Blender model: handle along Y, striking face toward -X -> +90° around Y turns it toward +Z.
        heldModel.localRotation = Quaternion.Euler(modelEuler);
        heldModel.localScale = Vector3.one * scale;
        // The hand holds the handle at "gripPoint" of its height.
        Vector3 grip = new Vector3(0f, b.min.y + b.size.y * gripPoint, 0f);
        heldModel.localPosition = -(heldModel.localRotation * (grip * scale));
    }

    private void OnDestroy()
    {
        if (pivot != null) Destroy(pivot.gameObject);
    }

    /// <summary>Fallback visual when there is no model: shows a hammer-head cube for a brief moment.</summary>
    private void ShowSwing(Vector3 position, Vector3 direction)
    {
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(head.GetComponent<Collider>());
        head.name = "HammerSwing";
        head.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
        head.transform.localScale = new Vector3(0.25f, 0.15f, 0.15f);
        head.GetComponent<Renderer>().material.color = hammerColor;
        Destroy(head, 0.12f);
    }

    /// <summary>"..." while on cooldown, empty otherwise.</summary>
    public override string Status => CooldownRemaining > 0f ? "..." : "";
}
