using UnityEngine;

/// <summary>
/// The metal bar once thrown (created by <see cref="GrappleBarItem"/>).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>Flying</b>: moves kinematically in a straight line; if it hits a solid surface it sticks into it and
/// becomes a HOLD (<see cref="ClimbHold"/>). If it hits a monster (<see cref="IDamageable"/>), it damages it and returns.
/// If nothing is hit within <c>maxFlightTime</c>, it returns on its own.</item>
/// <item><b>Stuck</b>: the player can grab it.</item>
/// <item><b>Returning</b>: no longer grabbable, flies back to the player and goes back to the inventory.</item>
/// </list>
/// </remarks>
[RequireComponent(typeof(Rigidbody))]
public class ThrownBar : MonoBehaviour
{
    /// <summary>Lifecycle state of a thrown bar.</summary>
    public enum State { Flying, Stuck, Returning }

    [Tooltip("Depth (m) the tip sinks into the wall.")]
    [SerializeField] private float embedDepth = 0.15f;
    [Tooltip("If it has hit nothing after this time (s), it returns on its own.")]
    [SerializeField] private float maxFlightTime = 2f;
    [SerializeField] private float returnSpeed = 20f;
    [Tooltip("On return: true = the tip points at the player, false = the other end (the handle) arrives first.")]
    [SerializeField] private bool returnTipFirst = true;
    [Tooltip("Speed at which the bar turns toward the player while returning (°/s).")]
    [SerializeField] private float returnTurnSpeed = 720f;
    [SerializeField] private int damage = 1;

    /// <summary>Current lifecycle state.</summary>
    public State CurrentState { get; private set; } = State.Flying;

    private Rigidbody rb;
    private ClimbHold hold;
    private Collider[] colliders;
    private GrappleBarItem owner;
    private float launchTime;
    private Vector3 lastVelocity;
    private float halfLength = 0.5f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        hold = GetComponent<ClimbHold>();
        colliders = GetComponentsInChildren<Collider>();
        if (hold != null) hold.enabled = false; // not grabbable while flying
    }

    /// <summary>Launches the bar.</summary>
    /// <param name="item">The owning item, notified when the bar returns.</param>
    /// <param name="velocity">Initial velocity (direction × throw speed).</param>
    /// <param name="barHalfLength">Half the bar length (m): distance from the pivot to the tip.</param>
    /// <param name="ignore">Collider the bar must never touch or stick into (the player's body); may be null.</param>
    public void Launch(GrappleBarItem item, Vector3 velocity, float barHalfLength, Collider ignore)
    {
        owner = item;
        halfLength = barHalfLength;
        launchTime = Time.time;
        ignoreRoot = ignore != null ? ignore.transform : null;
        if (ignore != null) foreach (Collider c in colliders) Physics.IgnoreCollision(c, ignore);

        // Kinematic, script-driven flight: the bar goes STRAIGHT to where the player aims.
        // (Previously gravity made it dive toward the ground, so it only worked very close to a wall.)
        rb.isKinematic = true;
        rb.useGravity = false;
        lastVelocity = velocity;
        transform.rotation = Quaternion.LookRotation(velocity);
        // The Rigidbody only syncs from the Transform on the next physics step: do it now,
        // otherwise the first sweep would start from the old position ((0,0,0) = inside the floor).
        rb.position = transform.position;
        rb.rotation = transform.rotation;
    }

    [Tooltip("Gravity applied during flight (m/s²). 0 = perfectly straight flight.")]
    [SerializeField] private float flightGravity = 0f;
    [Tooltip("Thickness of the tip used to detect surfaces (m).")]
    [SerializeField] private float tipRadius = 0.04f;

    private Transform ignoreRoot; // the player: the bar never sticks into it

    private void FixedUpdate()
    {
        if (CurrentState != State.Flying) return;
        if (Time.time - launchTime > maxFlightTime) { Recall(); return; }

        float dt = Time.fixedDeltaTime;
        lastVelocity += Vector3.down * flightGravity * dt;
        Vector3 step = lastVelocity * dt;
        Vector3 dir = step.normalized;
        Vector3 tip = rb.position + dir * halfLength;

        // Sweep the tip's path for this step so the bar can never tunnel through a wall.
        if (SweepTip(tip, dir, step.magnitude, out RaycastHit hit, out IDamageable target))
        {
            if (target != null) { target.TakeDamage(damage, dir * 4f); Recall(); return; }
            // distance == 0 means the sweep started inside the collider (point is invalid): use the tip instead.
            StickAt(hit.distance > 0f ? hit.point : tip, dir);
            return;
        }

        rb.MovePosition(rb.position + step);
        rb.MoveRotation(Quaternion.LookRotation(dir)); // point along the flight direction (like a javelin)
    }

    /// <summary>
    /// Finds the first obstacle along the tip's path: a monster (<paramref name="target"/> set) or a solid surface.
    /// Ignores the bar itself, the player and non-damageable triggers.
    /// </summary>
    private bool SweepTip(Vector3 from, Vector3 dir, float distance, out RaycastHit best, out IDamageable target)
    {
        best = default;
        target = null;
        RaycastHit[] hits = Physics.SphereCastAll(from, tipRadius, dir, distance, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;                       // the bar itself
            if (ignoreRoot != null && h.collider.transform.IsChildOf(ignoreRoot)) continue; // the player
            IDamageable dmg = h.collider.GetComponentInParent<IDamageable>();
            if (dmg != null) { best = h; target = dmg; return true; }
            if (h.collider.isTrigger) continue; // holds, zones...: pass through
            best = h;
            return true;
        }
        return false;
    }

    private void Update()
    {
        if (CurrentState != State.Returning) return;

        Vector3 target = owner != null ? owner.ReturnPoint : transform.position;

        // The bar turns toward the player while returning.
        Vector3 toPlayer = target - transform.position;
        if (toPlayer.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(returnTipFirst ? toPlayer : -toPlayer);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, returnTurnSpeed * Time.deltaTime);
        }

        transform.position = Vector3.MoveTowards(transform.position, target, returnSpeed * Time.deltaTime);
        // Arrived (within 30 cm) or orphaned: notify the item and disappear.
        if ((transform.position - target).sqrMagnitude < 0.3f * 0.3f || owner == null)
        {
            if (owner != null) owner.OnBarReturned(this);
            Destroy(gameObject);
        }
    }

    // Fallback for physics contacts (the sweep in FixedUpdate normally catches hits first).
    private void OnCollisionEnter(Collision collision)
    {
        if (CurrentState != State.Flying) return;

        IDamageable target = collision.collider.GetComponentInParent<IDamageable>();
        if (target != null) { target.TakeDamage(damage, lastVelocity.normalized * 4f); Recall(); return; }

        ContactPoint contact = collision.GetContact(0);
        StickAt(contact.point, lastVelocity.normalized);
    }

    // Monsters have a trigger collider: they are detected here.
    private void OnTriggerEnter(Collider other)
    {
        if (CurrentState != State.Flying) return;
        IDamageable target = other.GetComponentInParent<IDamageable>();
        if (target == null) return;
        target.TakeDamage(damage, lastVelocity.normalized * 4f);
        Recall();
    }

    /// <summary>Sticks the bar so that its tip enters the surface at <paramref name="point"/>, and makes it grabbable.</summary>
    /// <param name="point">Impact point on the surface.</param>
    /// <param name="direction">Flight direction (the bar is aligned with it).</param>
    public void StickAt(Vector3 point, Vector3 direction)
    {
        CurrentState = State.Stuck;
        rb.isKinematic = true;
        rb.useGravity = false;
        transform.rotation = Quaternion.LookRotation(direction);
        // The pivot is at the middle of the bar: back off by half a length, minus the embedded part.
        transform.position = point - direction * (halfLength - embedDepth);
        // Sync the (interpolated) Rigidbody too: when the bar is stuck at point-blank range right after Launch, the body
        // still sits where the bar was spawned and interpolation would drag the visual back there (the bar "vanished").
        rb.position = transform.position;
        rb.rotation = transform.rotation;
        if (hold != null) hold.enabled = true;
    }

    /// <summary>Recalls the bar: it stops being a hold and flies back to the player. No-op if already returning.</summary>
    public void Recall()
    {
        if (CurrentState == State.Returning) return;
        CurrentState = State.Returning;
        if (hold != null) hold.enabled = false; // hands holding it let go
        rb.isKinematic = true;
        foreach (Collider c in colliders) c.enabled = false; // passes through everything on the way back
    }
}
