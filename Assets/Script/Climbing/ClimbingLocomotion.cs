using UnityEngine;

// Everything related to player movement (climbing, swinging, falling, walking, mantling, respawn).


/// <summary>
/// Player locomotion for climbing. Put on the root of the VR rig (e.g. "OVRCameraRig").
/// </summary>
/// <remarks>
/// <para>The player has two states:</para>
/// <list type="number">
/// <item><b>Attached</b> (at least one hand holds something): the whole rig is moved so the active hand
/// stays on its anchor point. Pulling the hand down lifts the body; no gravity is applied directly.
/// A spring-pendulum ("swing") adds a small elastic offset when catching a hold while moving.
/// Meanwhile the body velocity is measured (average over the last frames).</item>
/// <item><b>Free</b> (no hand attached): gravity plus the velocity kept at release = MOMENTUM.
/// Pull hard downwards then let go: the player is thrown upwards and can catch another rock mid-air.
/// On the ground the player can walk with the left stick (or the keyboard in PC mode).</item>
/// </list>
/// <para>
/// The <see cref="CharacterController"/> (capsule) handles collisions with floors and walls; the capsule
/// follows the headset position and height every frame. Hands (<see cref="ClimbHand"/>) report grabs and
/// releases through <see cref="OnHandGrab"/> / <see cref="OnHandRelease"/>. Checkpoints set the respawn point.
/// </para>
/// </remarks>
[RequireComponent(typeof(CharacterController))]
public class ClimbingLocomotion : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The player's camera / head (CenterEyeAnchor on the OVRCameraRig).")]
    [SerializeField] private Transform head;

    [Header("Momentum")]
    [Tooltip("Multiplies the velocity at release. 1 = realistic, >1 = more 'arcade'.")]
    [SerializeField] private float launchMultiplier = 1.5f;

    [Tooltip("Maximum speed (m/s) a throw can give. Prevents being launched into space.")]
    [SerializeField] private float maxLaunchSpeed = 5f;

    [Tooltip("Number of frames used to compute the average velocity. More = smoother, less responsive.")]
    [SerializeField, Range(1, 20)] private int velocitySamples = 6;

    [Header("Air Physics")]
    [SerializeField] private float gravity = -9.81f;
    [Tooltip("Maximum fall speed (m/s).")]
    [SerializeField] private float maxFallSpeed = 30f;
    [Tooltip("Horizontal braking on the ground (higher = stops faster after landing).")]
    [SerializeField] private float groundFriction = 8f;

    [Header("Swing (when catching a hold while moving)")]
    [Tooltip("Length of the virtual 'rope' between the hold and the body (m). Longer = slower swing.")]
    [SerializeField] private float ropeLength = 0.8f;
    [Tooltip("Arm stiffness. High = almost dead stop vertically, low = big elastic bounce.")]
    [SerializeField] private float ropeStiffness = 150f;
    [Tooltip("Damps the bounce along the arm axis (prevents a yo-yo effect).")]
    [SerializeField] private float ropeDamping = 12f;
    [Tooltip("Overall friction: higher = the swing dies out faster.")]
    [SerializeField] private float swingDamping = 1.5f;

    [Header("Ledge Mantling")]
    [Tooltip("Letting go near the top of a platform (its edge OR a hold just below it) with the head above the hand\n" +
             "= climbing onto it.")]
    [SerializeField] private bool enableMantle = true;
    [Tooltip("How far (m) the head must be above the hand to be able to mantle.")]
    [SerializeField] private float mantleHeadClearance = 0.1f;
    [Tooltip("First distance (m) past the hand at which the player is placed on the surface;\n" +
             "if there is no room there, 1.5x and 2.25x this distance are tried.")]
    [SerializeField] private float mantleForward = 0.35f;
    [Tooltip("How high above the hand (m) the walkable top may be (a hold a little below the edge still works).")]
    [SerializeField] private float mantleReachUp = 0.7f;
    [Tooltip("Duration (s) of the smooth move onto the platform.")]
    [SerializeField] private float mantleDuration = 0.25f;

    [Header("Ground Walking (left stick)")]
    [SerializeField] private bool enableStickWalk = true;
    [SerializeField] private float walkSpeed = 2f;

    [Header("Snap Turn (right stick)")]
    [Tooltip("Rotation per right-stick flick (degrees), so the player can turn around without turning their body\n" +
             "(Link cable, small play area). 0 = disabled.")]
    [SerializeField] private float snapTurnAngle = 45f;
    [Tooltip("How far the stick must be pushed sideways to trigger a turn (0-1).")]
    [SerializeField, Range(0.3f, 1f)] private float snapTurnThreshold = 0.7f;

    [Header("Safety")]
    [Tooltip("If the player falls below this height, they are moved back to their respawn position.")]
    [SerializeField] private float respawnBelowY = -20f;

    [Tooltip("Checkpoints: if the player LANDS ON THE GROUND more than X meters below their last checkpoint,\n" +
             "they are moved back to it (avoids re-climbing everything after a big fall).")]
    [SerializeField] private float respawnFallDistance = 8f;

    // ---- State ----
    private CharacterController controller;
    private PlayerHealth health;
    private ClimbHand[] hands;          // both hands (found automatically in children)
    private ClimbHand activeHand;       // the hand "carrying" the player (the last one that grabbed)
    private bool snapTurnArmed = true;  // the stick must come back to the centre between two turns
    private Vector3 velocity;           // current velocity while free
    private Vector3 startPosition;      // respawn point (initial position, then last checkpoint)

    // Swing: position/velocity of a virtual point hanging from the hold (relative to the hold).
    private Vector3 swingPos;
    private Vector3 swingVelocity;
    private Vector3 swingOffset;        // current body offset relative to "hand exactly on the hold"

    // Velocity history while climbing (ring buffer).
    private Vector3[] samples;
    private int sampleIndex, sampleCount;

    // Ground: last time the ground was touched, and tolerance (seconds).
    private float lastGroundedTime = float.NegativeInfinity;
    private const float groundedGraceTime = 0.12f;

    // Slowed fall (jetpack).
    private float slowFallTimer, slowFallSpeed, slowFallBrake;

    /// <summary>True if the player is attached to a hold or surface.</summary>
    public bool IsClimbing => activeHand != null;

    /// <summary>Current free-movement velocity (handy for debugging / UI).</summary>
    public Vector3 Velocity => velocity;

    /// <summary>
    /// True if the player is standing on the ground (and not attached).
    /// </summary>
    /// <remarks>
    /// <c>controller.isGrounded</c> flickers from one frame to the next while standing, so a small
    /// tolerance (<c>groundedGraceTime</c>) is kept after the last ground contact.
    /// </remarks>
    public bool IsGrounded => !IsClimbing && Time.time - lastGroundedTime <= groundedGraceTime;

    /// <summary>
    /// Replaces the player's velocity (e.g. a jump). Does nothing while attached:
    /// in that case the hands are holding the player.
    /// </summary>
    /// <param name="newVelocity">New velocity in m/s, world space.</param>
    public void SetVelocity(Vector3 newVelocity)
    {
        if (IsClimbing) return;
        velocity = newVelocity;
        // Taking off: no longer "grounded", even during the grace period.
        if (newVelocity.y > 0f) lastGroundedTime = float.NegativeInfinity;
    }

    /// <summary>Adds a push to the velocity (e.g. a monster hit). Ignored while the player is attached.</summary>
    /// <param name="impulse">Velocity change in m/s, world space.</param>
    public void AddImpulse(Vector3 impulse)
    {
        if (!IsClimbing) velocity += impulse;
    }

    /// <summary>
    /// Slowed fall for <paramref name="duration"/> seconds (e.g. the jetpack): the fall speed is braked
    /// (by <paramref name="brake"/> m/s per second) until it no longer exceeds <paramref name="maxFallSpeed"/>.
    /// </summary>
    /// <param name="duration">Duration in seconds. Keeps counting down even while attached.</param>
    /// <param name="maxFallSpeed">Allowed fall speed in m/s (sign ignored).</param>
    /// <param name="brake">Deceleration in m/s² applied until the allowed fall speed is reached.</param>
    public void StartSlowFall(float duration, float maxFallSpeed, float brake)
    {
        slowFallTimer = duration;
        slowFallSpeed = Mathf.Abs(maxFallSpeed);
        slowFallBrake = brake;
    }

    /// <summary>True during a slowed fall.</summary>
    public bool IsSlowFalling => slowFallTimer > 0f;

    /// <summary>The hand carrying the player (null if no hand is attached).</summary>
    public ClimbHand ActiveHand => activeHand;

    /// <summary>Number of hands currently attached (0, 1 or 2).</summary>
    public int GrabbingHandCount
    {
        get { int n = 0; foreach (ClimbHand h in hands) if (h.IsGrabbing) n++; return n; }
    }

    /// <summary>Keyboard movement (ZQSD/WASD) sent by <see cref="DesktopClimbSimulator"/> in PC mode.</summary>
    public Vector2 DesktopMoveInput { get; set; }

    private PlayerInventory inventory; // its left-hand menu uses the left stick

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<PlayerHealth>();
        inventory = GetComponent<PlayerInventory>();
        hands = GetComponentsInChildren<ClimbHand>(true);
        samples = new Vector3[velocitySamples];
        startPosition = transform.position;
    }

    // LateUpdate runs AFTER every Update: the hands have already read their controllers,
    // and the VR rig has already updated the hand and head positions.
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // game paused

        SnapTurn();
        FollowHead();
        if (slowFallTimer > 0f) slowFallTimer -= dt; // the jetpack wears off even if the player grabs something meanwhile

        // The held object disappeared in the meantime (recalled bar, destroyed object...): let go.
        if (IsClimbing && !activeHand.GrabTargetValid) activeHand.Release();

        if (IsMantling) { UpdateMantle(dt); return; } // gliding onto a platform: nothing else moves the body
        if (IsClimbing) ClimbingMovement(dt);
        else FreeMovement(dt);

        if (transform.position.y < respawnBelowY) Respawn();
        else if (IsGrounded && transform.position.y < startPosition.y - respawnFallDistance) Respawn();
    }

    /// <summary>Sets a new respawn point (called by a <see cref="Checkpoint"/>).</summary>
    /// <param name="position">World position of the player's feet at respawn.</param>
    public void SetRespawnPoint(Vector3 position) => startPosition = position;

    /// <summary>Current respawn point (initial position until a checkpoint is reached).</summary>
    public Vector3 RespawnPoint => startPosition;

    // ------------------------------------------------------------------
    //  State 1: attached
    // ------------------------------------------------------------------

    private void ClimbingMovement(float dt)
    {
        // The swing computes how far the body should be offset from the hold.
        swingOffset = UpdateSwing(dt);

        // How much must the body move so the hand ends up at "hold + swing offset"?
        Vector3 offset = activeHand.AnchorWorldPosition + swingOffset - activeHand.transform.position;

        Vector3 before = transform.position;
        controller.Move(offset);  // Move respects collisions (no going through walls).

        // Actual velocity this frame = distance travelled / time.
        AddVelocitySample((transform.position - before) / dt);
    }

    /// <summary>Pushes a velocity sample into the ring buffer.</summary>
    private void AddVelocitySample(Vector3 v)
    {
        samples[sampleIndex] = v;
        sampleIndex = (sampleIndex + 1) % samples.Length;
        sampleCount = Mathf.Min(sampleCount + 1, samples.Length);
    }

    /// <summary>Average of the stored velocity samples (zero if none).</summary>
    private Vector3 AverageVelocity()
    {
        if (sampleCount == 0) return Vector3.zero;
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < sampleCount; i++) sum += samples[i];
        return sum / sampleCount;
    }

    // ------------------------------------------------------------------
    //  State 2: free (in the air or on the ground)
    // ------------------------------------------------------------------

    private void FreeMovement(float dt)
    {
        // Gravity (with a fall speed limit).
        velocity.y = Mathf.Max(velocity.y + gravity * dt, -maxFallSpeed);

        // Slowed fall (jetpack): brake progressively down to the allowed fall speed.
        if (slowFallTimer > 0f && velocity.y < -slowFallSpeed)
            velocity.y = Mathf.MoveTowards(velocity.y, -slowFallSpeed, slowFallBrake * dt);

        bool dead = health != null && health.IsDead; // dead: no walking (forward/back keys drive the menu)
        Vector3 walk = enableStickWalk && IsGrounded && !dead ? StickWalkVelocity() : Vector3.zero;

        CollisionFlags hit = controller.Move((velocity + walk) * dt);

        // Hit the ground: stop falling and brake horizontal sliding.
        if ((hit & CollisionFlags.Below) != 0)
        {
            lastGroundedTime = Time.time;
            velocity.y = -1f; // small negative value to stay "glued" to the ground
            float keep = Mathf.Exp(-groundFriction * dt); // framerate-independent braking
            velocity.x *= keep;
            velocity.z *= keep;
        }
        // Hit a ceiling: stop going up.
        if ((hit & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
    }

    /// <summary>
    /// Right-stick snap turn: one flick rotates the rig by <see cref="snapTurnAngle"/> around the head (on the ground)
    /// or around the hand carrying the player (while climbing, so the grip is kept). Disabled while the right-hand item menu
    /// is open (it uses the same stick) and while dead.
    /// </summary>
    private void SnapTurn()
    {
        if (snapTurnAngle <= 0f || (health != null && health.IsDead)) return;
        float x = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.RTouch).x;
        if (inventory != null && inventory.MenuHand != null && inventory.MenuHand == inventory.RightHand) x = 0f;
        if (Mathf.Abs(x) < 0.3f) { snapTurnArmed = true; return; }
        if (!snapTurnArmed || Mathf.Abs(x) < snapTurnThreshold) return;
        snapTurnArmed = false;

        Vector3 pivot = activeHand != null ? activeHand.transform.position : head != null ? head.position : transform.position;
        controller.enabled = false; // the CharacterController must not fight the direct transform change
        transform.RotateAround(pivot, Vector3.up, Mathf.Sign(x) * snapTurnAngle);
        controller.enabled = true;
    }

    /// <summary>Walking velocity from the left stick (or desktop keyboard), relative to the gaze direction.</summary>
    private Vector3 StickWalkVelocity()
    {
        // Left stick of the Touch / Touch Pro controller. (0,0) when playing with bare hands.
        Vector2 stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.LTouch);
        if (inventory != null && inventory.BlocksLeftStick) stick = Vector2.zero; // the player is choosing an item
        // PC mode: the keyboard overrides the stick if it is pushed further.
        if (DesktopMoveInput.sqrMagnitude > stick.sqrMagnitude) stick = Vector2.ClampMagnitude(DesktopMoveInput, 1f);
        if (stick == Vector2.zero) return Vector3.zero;

        // "Forward" = gaze direction flattened onto the horizontal plane (don't walk into the ground).
        Transform reference = head != null ? head : transform;
        Vector3 forward = Vector3.ProjectOnPlane(reference.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        return (forward * stick.y + right * stick.x) * walkSpeed;
    }

    // ------------------------------------------------------------------
    //  Events sent by the hands (ClimbHand)
    // ------------------------------------------------------------------

    /// <summary>
    /// Called by a <see cref="ClimbHand"/> when it grabs something. The hand becomes the active hand,
    /// unless the player is falling fast and the grab point is too low relative to the head
    /// (the hand is then released immediately).
    /// </summary>
    /// <param name="hand">The hand that just grabbed.</param>
    public void OnHandGrab(ClimbHand hand)
    {
        // The last hand that grabs becomes the "active" hand.
        // If the player was in the air, the fall velocity becomes the swing's initial velocity.
        // (If a hand was already holding, the current swing velocity is kept.)
        // While falling (no hand holding): refuse a grab that is too low relative to the head.
        bool falling = activeHand == null && velocity.y < -3f;
        bool holdTooLow = head != null && hand.transform.position.y < head.position.y - 0.2f;
        if (falling && holdTooLow)
        {
            hand.Release();
            return;
        }

        if (activeHand == null) swingVelocity = velocity;
        activeHand = hand;
        //velocity = Vector3.zero; // Previously used to stop dead instead of applying the swing effect
        sampleCount = 0;
        ResetSwingPosition();
    }

    /// <summary>
    /// Restarts the swing from its rest position (below the new hold) while keeping its velocity.
    /// Must be called on every hold change: the new anchor is placed where the hand is,
    /// so the offset accumulated with the previous hold no longer makes sense.
    /// </summary>
    private void ResetSwingPosition()
    {
        swingPos = SwingRestPos;
        swingOffset = Vector3.zero;
    }

    // Rest position: straight below the hold, rope slightly stretched by the player's weight (static equilibrium).
    private Vector3 SwingRestPos => Vector3.down * (ropeLength + Mathf.Abs(gravity) / ropeStiffness);

    /// <summary>
    /// Simulates an elastic pendulum hanging from the hold and returns the body's offset
    /// relative to the "hand exactly on the hold" position.
    /// </summary>
    /// <param name="dt">Frame delta time in seconds.</param>
    /// <returns>Offset to add to the anchor position (zero at rest).</returns>
    private Vector3 UpdateSwing(float dt)
    {
        // Gravity acting on the pendulum mass.
        swingVelocity += Vector3.up * gravity * dt;

        // Elastic arm (spring + damper along the rope axis) that makes the body swing.
        float length = swingPos.magnitude;
        if (length > 0.0001f)
        {
            Vector3 dir = swingPos / length;                       // hold -> body direction
            float stretch = length - ropeLength;                   // how much the rope is stretched
            float radialSpeed = Vector3.Dot(swingVelocity, dir);   // velocity along the rope axis
            swingVelocity += dir * (-ropeStiffness * stretch - ropeDamping * radialSpeed) * dt;
        }

        // Global damping so the swing dies out (framerate-independent).
        swingVelocity *= Mathf.Exp(-swingDamping * dt);

        // Integrate position (semi-implicit Euler).
        swingPos += swingVelocity * dt;
        return swingPos - SwingRestPos;
    }

    /// <summary>
    /// Called by a <see cref="ClimbHand"/> when it lets go. If the other hand still holds, it takes over;
    /// otherwise the player either mantles onto a ledge or is launched with the averaged climbing velocity.
    /// </summary>
    /// <param name="hand">The hand that just released.</param>
    public void OnHandRelease(ClimbHand hand)
    {
        if (hand != activeHand) return; // the other hand let go: nothing changes

        // Is the other hand still holding something? If so, it takes over.
        foreach (ClimbHand other in hands)
        {
            if (other != hand && other.IsGrabbing)
            {
                activeHand = other;
                other.ReAnchor(); // new anchor = current position, to avoid a "jump"
                ResetSwingPosition(); // the swing continues, but around the new hold
                return;
            }
        }

        activeHand = null;

        // Released the top of a ledge with the head above it: climb onto it.
        if (TryMantle(hand)) return;

        // No hand left: LAUNCH! Keep the average velocity, amplified and clamped.
        velocity = Vector3.ClampMagnitude(AverageVelocity() * launchMultiplier, maxLaunchSpeed);
    }

    /// <summary>
    /// Ledge mantling. The body capsule always stays below the hand, so without help the player could
    /// never get over an edge. If the top of a flat surface is released while the head is higher than the
    /// hand, the player is placed STANDING on the surface (if there is room).
    /// </summary>
    /// <param name="hand">The hand that just released.</param>
    /// <returns>True if the player was moved onto the ledge.</returns>
    private bool TryMantle(ClimbHand hand)
    {
        if (!enableMantle || head == null) return false;

        Vector3 anchor = hand.LastAnchorWorldPosition;
        if (head.position.y < anchor.y + mantleHeadClearance) return false; // not pulled up enough
        if (anchor.y < transform.position.y + controller.stepOffset) return false; // that's the ground under our feet

        // Direction "body -> hand" (onto the platform).
        Vector3 inward = anchor - head.position;
        inward.y = 0f;
        if (inward.sqrMagnitude < 0.0001f) inward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        inward.Normalize();

        float radius = controller.radius;
        float height = Mathf.Max(controller.height, radius * 2f);
        controller.enabled = false; // our own capsule must not block the probes
        try
        {
            // Try a few spots further and further onto the platform. For each, look down for a walkable top
            // between mantleReachUp above the hand and 0.3 m below it (the hand may hold the edge or a hold under it).
            foreach (float k in new[] { 1f, 1.5f, 2.25f })
            {
                Vector3 probe = anchor + inward * (mantleForward * k) + Vector3.up * mantleReachUp;
                if (Physics.CheckSphere(probe, 0.05f, ~0, QueryTriggerInteraction.Ignore)) continue; // probe starts inside a wall
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, mantleReachUp + 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.7f) continue; // too steep to stand on

                Vector3 feet = hit.point + Vector3.up * 0.02f;
                bool blocked = Physics.CheckCapsule(feet + Vector3.up * (radius + 0.05f), feet + Vector3.up * (height - radius),
                                                    radius, ~0, QueryTriggerInteraction.Ignore);
                if (blocked) continue;

                // The capsule bottom is offset from the rig pivot (in VR the player walks around their room).
                Vector3 capsuleOffset = transform.TransformVector(new Vector3(controller.center.x, 0f, controller.center.z));
                StartMantle(feet - capsuleOffset);
                return true;
            }
            return false;
        }
        finally
        {
            if (!IsMantling) controller.enabled = true;
        }
    }

    // ---- Smooth mantle (the body glides onto the platform instead of teleporting) ----
    private Vector3 mantleFrom, mantleTo;
    private float mantleTime = -1f;

    /// <summary>True while the player is gliding onto a platform (movement and gravity are paused).</summary>
    public bool IsMantling => mantleTime >= 0f;

    private void StartMantle(Vector3 target)
    {
        mantleFrom = transform.position;
        mantleTo = target;
        mantleTime = 0f;
        velocity = Vector3.zero;
        controller.enabled = false; // the glide may brush the edge: collisions are already checked at the target
    }

    /// <summary>Moves the rig along a short arc (up first, then forward) toward the mantle target.</summary>
    private void UpdateMantle(float dt)
    {
        mantleTime += dt;
        float t = Mathf.Clamp01(mantleTime / Mathf.Max(0.01f, mantleDuration));
        float s = t * t * (3f - 2f * t); // smoothstep
        // Rise faster than the forward motion so the body clears the edge.
        Vector3 pos = Vector3.Lerp(mantleFrom, mantleTo, s);
        pos.y = Mathf.Lerp(mantleFrom.y, mantleTo.y, Mathf.Sin(t * Mathf.PI * 0.5f));
        transform.position = pos;
        if (t < 1f) return;

        mantleTime = -1f;
        controller.enabled = true;
        velocity = Vector3.zero;
        lastGroundedTime = Time.time;
    }

    // ------------------------------------------------------------------
    //  Utilities
    // ------------------------------------------------------------------

    /// <summary>
    /// In VR the player can physically move around their room: the capsule is placed
    /// under the head, and its height is adapted to the player's height.
    /// </summary>
    private void FollowHead()
    {
        if (head == null) return;
        Vector3 local = transform.InverseTransformPoint(head.position);
        controller.height = Mathf.Clamp(local.y, controller.radius * 2f, 2.5f);
        controller.center = new Vector3(local.x, controller.height / 2f + controller.skinWidth, local.z);
    }

    /// <summary>
    /// Moves the player back to the respawn point (after a fall into the void, a big fall below the
    /// checkpoint, or death). Releases both hands, refills their stamina and resets velocity.
    /// </summary>
    public void Respawn()
    {
        foreach (ClimbHand h in hands) { h.Release(); h.Stamina?.Refill(); }
        activeHand = null;
        mantleTime = -1f; // abort a glide in progress
        velocity = Vector3.zero;
        // An active CharacterController cannot be "teleported": disable it during the move.
        controller.enabled = false;
        transform.position = startPosition;
        controller.enabled = true;
        lastGroundedTime = float.NegativeInfinity;
    }
}
