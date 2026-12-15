using UnityEngine;

/// <summary>
/// One of the player's hands. Put one on LeftHandAnchor AND one on RightHandAnchor of the OVRCameraRig.
/// </summary>
/// <remarks>
/// <para>Responsibilities:</para>
/// <list type="number">
/// <item>Read the "grip": the middle-finger trigger on Touch / Touch Pro controllers,
/// or a thumb + index PINCH when playing with bare hands (Quest Pro hand tracking).</item>
/// <item>Find the closest hold (<see cref="ClimbHold"/>) or flat surface within a small radius around the hand.</item>
/// <item>When the grip is squeezed near a target, the hand attaches and notifies <see cref="ClimbingLocomotion"/>.</item>
/// <item>When the grip is released (or the hand is exhausted, or the hold disappears), the hand lets go.</item>
/// </list>
/// <para>
/// Key idea: at grab time, the EXACT point of the hold where the hand was is stored (the "anchor point"),
/// in the hold's local space. <see cref="ClimbingLocomotion"/> then moves the whole player so the hand stays
/// on that point. Pulling the hand down therefore lifts the player up.
/// </para>
/// <para>
/// Also drives item pickup (<see cref="ItemPickup"/>), per-hand stamina (<see cref="HandStamina"/>, added
/// automatically) and the hand model (<see cref="HandVisual"/>, added automatically). A hand holding an
/// inventory item cannot climb.
/// </para>
/// </remarks>
public class ClimbHand : MonoBehaviour
{
    /// <summary>Which physical hand / controller this component represents.</summary>
    public enum Side { Left, Right }

    [Header("Controller")]
    [Tooltip("Which controller corresponds to this hand.")]
    [SerializeField] private Side side = Side.Left;

    [Tooltip("The grip must exceed this value (0 to 1) to grab.")]
    [SerializeField, Range(0.1f, 1f)] private float gripPressThreshold = 0.6f;

    [Tooltip("The grip must drop below this value to release. Lower than the press threshold,\n" +
             "so the hand does not release/re-grab in a loop when the finger trembles (hysteresis).")]
    [SerializeField, Range(0f, 1f)] private float gripReleaseThreshold = 0.4f;

    [Header("Hands (hand tracking)")]
    [Tooltip("The OVRHand of this hand (OVRHandPrefab / Hand Tracking building block).\n" +
             "Searched automatically in children if empty. Without it, the pinch is read through OVRInput.")]
    [SerializeField] private OVRHand ovrHand;

    [Header("Hold Detection")]
    [Tooltip("Radius (in meters) around the hand within which a hold can be grabbed.")]
    [SerializeField] private float grabRadius = 0.1f;

    [Tooltip("Layers searched for holds. 'Everything' by default.")]
    [SerializeField] private LayerMask holdLayers = ~0;

    [Tooltip("If enabled: while the grip is held, the hand AUTOMATICALLY grabs the first hold\n" +
             "it touches. Very handy to catch a rock in mid-jump!")]
    [SerializeField] private bool autoGrabWhileHeld = true;

    [Header("Haptic Feedback (vibration)")]
    [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.4f;
    [SerializeField] private float hapticDuration = 0.08f;

    /// <summary>Forces the grip as held (Inspector debug toggle, for testing without a headset).</summary>
    [Header("Debug")]
    [Tooltip("Enable this in Play mode to simulate the grip without a headset.")]
    public bool debugGrip;

    /// <summary>Grip driven by another script (e.g. <see cref="DesktopClimbSimulator"/> in PC mode).</summary>
    [HideInInspector] public bool simulatedGrip;

    /// <summary>If true, the hand cannot grab anything (e.g. the player is dead).</summary>
    [HideInInspector] public bool GrabBlocked;

    [Tooltip("The script that moves the player. Found automatically in parents if empty.")]
    [SerializeField] private ClimbingLocomotion locomotion;

    // Stamina of this hand (added automatically if missing).
    private HandStamina stamina;

    [Header("Flat Surfaces (ledges, floors, rock tops)")]
    [Tooltip("If enabled: the hand can also hang on any sufficiently flat surface (without a ClimbHold).")]
    [SerializeField] private bool allowFlatSurfaceGrab = true;

    [Tooltip("Maximum slope (in degrees) for a surface to count as 'flat'. 0 = perfectly horizontal.")]
    [SerializeField, Range(0f, 89f)] private float maxFlatSurfaceAngle = 35f;

    [Tooltip("Hand fatigue on a flat surface (1 = same as a hold, 0.35 = good resting spot).")]
    [SerializeField] private float flatSurfaceDrainMultiplier = 0.35f;

    // ---- Hand state ----
    private bool gripHeld;               // grip currently squeezed (with hysteresis)
    private bool pickupLock;             // true if this grip press was used to pick up an item
    private PlayerInventory inventory;   // used to know whether this hand holds an item

    // What can be grabbed (hovered): a ClimbHold OR a flat surface.
    private ClimbHold hoveredHold;
    private Collider hoveredSurface;

    // What is held. "grabbedTransform" is the object carrying the anchor point
    // (the hold, or the flat surface's object). grabbedHold is null for a flat surface.
    private bool isGrabbing;
    private ClimbHold grabbedHold;
    private Transform grabbedTransform;
    private float grabbedDrainMultiplier = 1f;
    private Vector3 anchorLocal;         // anchor point, expressed in the held object's LOCAL space

    // Preallocated buffer for overlap queries (no per-frame allocation).
    private readonly Collider[] overlapBuffer = new Collider[16];

    /// <summary>True if the hand is attached (to a hold or a flat surface).</summary>
    public bool IsGrabbing => isGrabbing;

    /// <summary>True when the inventory has an item equipped in this hand (such a hand cannot grab holds).</summary>
    public bool HoldsItem => inventory != null && inventory.ItemIn(this) != null;

    /// <summary>True if the last thing released was a flat surface (not a hold). Used for ledge mantling.</summary>
    public bool LastReleaseWasFlatSurface { get; private set; }

    /// <summary>World position of the anchor point at the moment of the last release.</summary>
    public Vector3 LastAnchorWorldPosition { get; private set; }

    /// <summary>Left or right hand.</summary>
    public Side HandSide => side;

    /// <summary>True if something is within reach (not grabbed yet).</summary>
    public bool HasHoverTarget => hoveredHold != null || hoveredSurface != null;

    /// <summary>The stamina component of this hand.</summary>
    public HandStamina Stamina => stamina;

    /// <summary>
    /// True if the held object still exists and is still grabbable
    /// (false if the hold was destroyed / disabled, e.g. a recalled bar).
    /// </summary>
    public bool GrabTargetValid =>
        isGrabbing && grabbedTransform != null && (grabbedHold == null || grabbedHold.isActiveAndEnabled);

    /// <summary>
    /// Current world position of the anchor point.
    /// Recomputed from the held object, so it stays correct even if that object moves (moving platform...).
    /// Falls back to the hand position when nothing is held.
    /// </summary>
    public Vector3 AnchorWorldPosition => grabbedTransform != null ? grabbedTransform.TransformPoint(anchorLocal) : transform.position;

    private void Awake()
    {
        // Look up the locomotion script if it was not assigned in the Inspector.
        if (locomotion == null) locomotion = GetComponentInParent<ClimbingLocomotion>();
        // Error if it cannot be found in the parents either.
        if (locomotion == null) Debug.LogError($"[ClimbHand] Aucun ClimbingLocomotion trouvé dans les parents de {name}.", this);

        if (ovrHand == null) ovrHand = GetComponentInChildren<OVRHand>(true);

        stamina = GetComponent<HandStamina>();
        if (stamina == null) stamina = gameObject.AddComponent<HandStamina>();

        // Hand model (replaces the stamina sphere) and inventory lookup for the "empty hand to climb" rule.
        if (GetComponent<HandVisual>() == null) gameObject.AddComponent<HandVisual>();
        inventory = GetComponentInParent<PlayerInventory>();
    }

    private void Update()
    {
        // Stop the vibration once its duration has elapsed.
        if (hapticStopTime > 0f && Time.time >= hapticStopTime)
        {
            OVRInput.SetControllerVibration(0f, 0f, TouchController);
            hapticStopTime = 0f;
        }

        bool wasHeld = gripHeld;
        gripHeld = ReadGrip(gripHeld);
        bool justPressed = gripHeld && !wasHeld;
        bool justReleased = !gripHeld && wasHeld;

        // Pickup: grip pressed near an item on the ground -> take it, and grab nothing else while the
        // grip stays held (otherwise the hand would also attach to the floor).
        if (!gripHeld) pickupLock = false;
        if (justPressed && !IsGrabbing && !GrabBlocked && ItemPickup.TryPickupWith(this)) { pickupLock = true; Vibrate(); }

        // No need to search for a hold while already holding one.
        // A hand holding an item cannot grab holds or surfaces: no hover either, so nothing is highlighted.
        if (!IsGrabbing) { if (HoldsItem) SetHovered(null, null); else FindTarget(); }

        if (IsGrabbing && (justReleased || stamina.IsExhausted || !GrabTargetValid))
        {
            // Let go: grip released, hand exhausted, or hold gone.
            Release();
        }
        else if (!IsGrabbing && HasHoverTarget && stamina.CanGrab && !GrabBlocked && !pickupLock
                 && (justPressed || (gripHeld && autoGrabWhileHeld)))
        {
            GrabHovered();
        }

        // Stamina: drains while holding, recovers otherwise (slower drain when both hands hold).
        bool bothHands = locomotion != null && locomotion.GrabbingHandCount >= 2;
        stamina.Tick(Time.deltaTime, IsGrabbing, bothHands, IsGrabbing ? grabbedDrainMultiplier : 1f);
    }

    private void OnDisable()
    {
        // If the hand gets disabled (controller lost...), release cleanly.
        if (IsGrabbing) Release();
        SetHovered(null, null);
    }

    // ------------------------------------------------------------------
    //  Grab / release
    // ------------------------------------------------------------------

    /// <summary>Attaches the hand to the currently hovered hold or flat surface and notifies the locomotion.</summary>
    private void GrabHovered()
    {
        ClimbHold hold = hoveredHold;
        Collider surface = hoveredSurface;
        SetHovered(null, null);

        isGrabbing = true;
        grabbedHold = hold;
        if (hold != null)
        {
            grabbedTransform = hold.transform;
            grabbedDrainMultiplier = hold.StaminaDrainMultiplier;
            hold.AddGrab(+1);
        }
        else
        {
            grabbedTransform = surface.transform;
            grabbedDrainMultiplier = flatSurfaceDrainMultiplier;
        }

        ReAnchor();
        Vibrate();
        locomotion?.OnHandGrab(this);
    }

    /// <summary>
    /// Releases the current grab (grip released, hand exhausted, hold gone...) and notifies
    /// <see cref="ClimbingLocomotion.OnHandRelease"/>. Does nothing if the hand is not grabbing.
    /// </summary>
    public void Release()
    {
        if (!IsGrabbing) return;

        // Remember what was held (used to mantle onto a ledge on release, see ClimbingLocomotion).
        LastReleaseWasFlatSurface = grabbedHold == null && grabbedTransform != null;
        LastAnchorWorldPosition = AnchorWorldPosition;

        if (grabbedHold != null) grabbedHold.AddGrab(-1); // "!= null": the hold may have been destroyed
        isGrabbing = false;
        grabbedHold = null;
        grabbedTransform = null;
        locomotion?.OnHandRelease(this);
    }

    /// <summary>
    /// Stores the hand's current position as the new anchor point, in the held object's local space
    /// (InverseTransformPoint converts a world position into the held object's local space).
    /// </summary>
    public void ReAnchor()
    {
        if (IsGrabbing && grabbedTransform != null)
            anchorLocal = grabbedTransform.InverseTransformPoint(transform.position);
    }

    // ------------------------------------------------------------------
    //  Detection
    // ------------------------------------------------------------------

    /// <summary>
    /// Searches for something grabbable within a sphere of radius <c>grabRadius</c>.
    /// Real holds (<see cref="ClimbHold"/>) take priority; otherwise, a sufficiently flat surface.
    /// </summary>
    private void FindTarget()
    {
        Vector3 p = transform.position;
        // QueryTriggerInteraction.Collide = also detect colliders set to "Is Trigger".
        int count = Physics.OverlapSphereNonAlloc(p, grabRadius, overlapBuffer, holdLayers, QueryTriggerInteraction.Collide);

        ClimbHold bestHold = null;
        Collider bestSurface = null;
        float bestHoldDist = float.MaxValue, bestSurfaceDist = float.MaxValue;
        float minUp = Mathf.Cos(maxFlatSurfaceAngle * Mathf.Deg2Rad);

        for (int i = 0; i < count; i++)
        {
            Collider col = overlapBuffer[i];

            // 1. A real hold? (GetComponentInParent: the collider may be on a child of the rock.)
            ClimbHold hold = col.GetComponentInParent<ClimbHold>();
            if (hold != null)
            {
                if (!hold.isActiveAndEnabled) continue;
                float d = Vector3.Distance(p, SafeClosestPoint(col, p));
                if (d < bestHoldDist) { bestHoldDist = d; bestHold = hold; }
                continue;
            }

            // 2. Otherwise: a flat surface?
            if (!allowFlatSurfaceGrab || col.isTrigger) continue;
            if (locomotion != null && col.transform.IsChildOf(locomotion.transform)) continue; // our own body
            if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue; // moving physics object

            // Cast a short ray DOWN from just above the hand: if it hits the top of this collider and the
            // surface faces up (normal close to Vector3.up), it is flat.
            // (A ceiling is never hit: the ray would start inside the object.)
            var ray = new Ray(p + Vector3.up * grabRadius, Vector3.down);
            if (col.Raycast(ray, out RaycastHit hit, grabRadius * 2f + 0.05f) && hit.normal.y >= minUp)
            {
                float d = Mathf.Abs(hit.point.y - p.y);
                if (d < bestSurfaceDist) { bestSurfaceDist = d; bestSurface = col; }
            }
        }

        if (bestHold != null) SetHovered(bestHold, null);
        else SetHovered(null, bestSurface);
    }

    /// <summary>ClosestPoint does not work on a non-convex MeshCollider: its bounding box is used instead.</summary>
    private static Vector3 SafeClosestPoint(Collider col, Vector3 p)
    {
        if (col is MeshCollider mc && !mc.convex) return col.bounds.ClosestPoint(p);
        return col.ClosestPoint(p);
    }

    /// <summary>Updates the hover target, keeping each hold's hover counter (highlight) in sync.</summary>
    private void SetHovered(ClimbHold hold, Collider surface)
    {
        hoveredSurface = surface;
        if (hold == hoveredHold) return;
        if (hoveredHold != null) hoveredHold.AddHover(-1);
        hoveredHold = hold;
        if (hoveredHold != null) hoveredHold.AddHover(+1);
    }

    // ------------------------------------------------------------------
    //  Meta inputs (OVRInput): Touch / Touch Pro controllers AND hands (hand tracking)
    // ------------------------------------------------------------------

    private float hapticStopTime;

    // LTouch/RTouch = controllers, LHand/RHand = hands tracked by the headset cameras.
    private OVRInput.Controller TouchController => side == Side.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
    private OVRInput.Controller HandController  => side == Side.Left ? OVRInput.Controller.LHand  : OVRInput.Controller.RHand;

    /// <summary>Returns true if the grip is considered held (with hysteresis).</summary>
    /// <param name="currentlyHeld">Previous grip state, selects the release or press threshold.</param>
    private bool ReadGrip(bool currentlyHeld)
    {
        if (debugGrip || simulatedGrip) return true;

        float value;
        if (OVRInput.IsControllerConnected(TouchController))
        {
            // Controller: middle-finger (hand) trigger.
            value = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, TouchController);
        }
        else if (ovrHand != null)
        {
            // Hand: if the headset briefly loses sight of the hand, keep the current state
            // (otherwise the player would drop the hold and fall).
            if (!ovrHand.IsTracked) return currentlyHeld;
            value = ovrHand.GetFingerPinchStrength(OVRHand.HandFinger.Index);
        }
        else if (OVRInput.IsControllerConnected(HandController))
        {
            // Hand without an OVRHand in the scene: OVRInput reports the index pinch on this axis.
            value = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, HandController);
        }
        else return false; // nothing connected

        // Hysteresis: avoids releasing too early when the finger trembles.
        return currentlyHeld ? value > gripReleaseThreshold : value > gripPressThreshold;
    }

    /// <summary>Short haptic pulse on the controller (no-op with bare hands).</summary>
    private void Vibrate()
    {
        // Vibration is only possible with controllers, not bare hands.
        if (hapticAmplitude <= 0f || !OVRInput.IsControllerConnected(TouchController)) return;
        OVRInput.SetControllerVibration(1f, hapticAmplitude, TouchController);
        hapticStopTime = Time.time + hapticDuration;
    }

    // Draws the grab zone in the Scene view (yellow sphere, green while grabbing).
    private void OnDrawGizmos()
    {
        Gizmos.color = IsGrabbing ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}
