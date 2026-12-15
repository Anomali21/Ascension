using UnityEngine;

/// <summary>
/// Flying monster: circles around the player, winds up, then dives at the player's head.
/// On contact, the player's hands lose stamina (see <c>Monster.staminaDamage</c>).
/// </summary>
/// <remarks>
/// State cycle:
/// <list type="bullet">
///   <item><b>Idle</b>: hovers around its spawn point.</item>
///   <item><b>Chase</b>: the player has been spotted; it orbits around the player's head.</item>
///   <item><b>Windup</b>: stops and shakes. This is the player's cue to get ready!</item>
///   <item><b>Dive</b>: charges at where the head was when the windup ended.</item>
///   <item><b>Retreat</b>: backs away for a while, then starts chasing again.</item>
/// </list>
/// A hit (hammer, bar) stuns it and makes it retreat. Its movement collides with walls and is clamped to its zone.
/// </remarks>
public class FlyingMonster : Monster
{
    private enum State { Idle, Chase, Windup, Dive, Retreat }

    [Header("Flight")]
    [SerializeField] private float flySpeed = 3f;
    [Tooltip("Distance at which it circles the player before attacking.\n" +
             "Keep below 1.3 m, otherwise the hammer cannot reach it.")]
    [SerializeField] private float orbitDistance = 1.1f;
    [Tooltip("Height above eye level while circling (m).")]
    [SerializeField] private float orbitHeight = 0.2f;
    [Tooltip("Rotation speed around the player (degrees / second).")]
    [SerializeField] private float orbitSpeed = 40f;
    [Tooltip("Acceleration: higher = sharper turns.")]
    [SerializeField] private float steering = 4f;

    [Header("Attack")]
    [Tooltip("Time spent circling before attacking (seconds, random between min and max).")]
    [SerializeField] private Vector2 timeBeforeAttack = new Vector2(2f, 4f);
    [SerializeField] private float windupTime = 0.6f;
    [SerializeField] private float diveSpeed = 9f;
    [SerializeField] private float maxDiveTime = 1.2f;
    [Tooltip("Distance to the head (or to a hand) that counts as a hit.")]
    [SerializeField] private float hitDistance = 0.5f;
    [SerializeField] private float retreatTime = 1.5f;
    [Tooltip("Time spent stunned after being hit.")]
    [SerializeField] private float stunTime = 1f;

    [Header("Visuals (optional)")]
    [Tooltip("The wings: they flap automatically (rotation around their local Z axis).")]
    [SerializeField] private Transform[] wings;
    [SerializeField] private float flapSpeed = 14f;
    [SerializeField] private float flapAngle = 35f;

    /// <inheritdoc/>
    /// <remarks>Always true: a flying monster moves freely and must not pass through walls.</remarks>
    protected override bool CollidesWithWalls => true;

    private State state = State.Idle;
    private float stateTimer;
    private Vector3 home;
    private Vector3 velocity;
    private Vector3 diveTarget;
    private float orbitAngle;
    private bool hitThisDive;

    /// <summary>Records the home position and randomises the starting orbit angle.</summary>
    protected override void Start()
    {
        base.Start();
        home = transform.position;
        orbitAngle = Random.Range(0f, 360f);
    }

    /// <summary>Runs the state machine, then moves (wall-aware, zone-clamped), orients and animates the wings.</summary>
    protected override void Update()
    {
        base.Update();
        if (IsDead) return;
        float dt = Time.deltaTime;
        stateTimer -= dt;

        switch (state)
        {
            case State.Idle:    UpdateIdle(); break;
            case State.Chase:   UpdateChase(dt); break;
            case State.Windup:  UpdateWindup(); break;
            case State.Dive:    UpdateDive(); break;
            case State.Retreat: UpdateRetreat(); break;
        }

        // Move without passing through walls or leaving its zone.
        transform.position = ClampToZone(MoveWithCollision(transform.position, velocity * dt, ref velocity));
        FaceMovement(dt);
        FlapWings();
    }

    // ------------------------------------------------------------------
    //  States
    // ------------------------------------------------------------------

    private void UpdateIdle()
    {
        // Gently hovers along a loop around its home position.
        Vector3 bob = home + new Vector3(Mathf.Sin(Time.time * 0.7f), Mathf.Sin(Time.time * 1.3f) * 0.3f, Mathf.Cos(Time.time * 0.7f)) * 0.8f;
        Steer((bob - transform.position) * 1.5f, flySpeed * 0.5f);

        // It sees the player (view range, line of sight, same zone: see Monster).
        if (HasTarget) Enter(State.Chase, Random.Range(timeBeforeAttack.x, timeBeforeAttack.y));
    }

    private void UpdateChase(float dt)
    {
        if (!HasTarget) { Enter(State.Idle, 0f); return; } // lost sight: go back home

        // Circle around the player's head, slightly above it.
        orbitAngle += orbitSpeed * dt;
        Vector3 offset = Quaternion.Euler(0f, orbitAngle, 0f) * Vector3.forward * orbitDistance + Vector3.up * orbitHeight;
        Steer((PlayerHead.position + offset - transform.position) * 2f, flySpeed);

        if (stateTimer <= 0f) Enter(State.Windup, windupTime);
    }

    private void UpdateWindup()
    {
        // Brake and shake: telegraphs the attack to the player.
        velocity = Vector3.Lerp(velocity, Vector3.zero, 8f * Time.deltaTime);
        velocity += Random.insideUnitSphere * 0.6f;

        if (stateTimer <= 0f)
        {
            // The target is locked now, so the player can dodge by moving their head.
            diveTarget = PlayerHead != null ? PlayerHead.position : transform.position;
            hitThisDive = false;
            Enter(State.Dive, maxDiveTime);
        }
    }

    private void UpdateDive()
    {
        Vector3 toTarget = diveTarget - transform.position;
        velocity = toTarget.normalized * diveSpeed;

        if (!hitThisDive && TouchesPlayer())
        {
            hitThisDive = true;
            HitPlayer(velocity);
            Enter(State.Retreat, retreatTime);
            return;
        }
        // Missed (reached the target point, or took too long): back off and try again later.
        if (toTarget.magnitude < 0.2f || stateTimer <= 0f) Enter(State.Retreat, retreatTime);
    }

    private void UpdateRetreat()
    {
        // Move away from the player, and upwards.
        if (PlayerHead != null)
        {
            Vector3 away = (transform.position - PlayerHead.position).normalized + Vector3.up * 0.5f;
            Steer(away * flySpeed, flySpeed);
        }
        if (stateTimer <= 0f) Enter(State.Chase, Random.Range(timeBeforeAttack.x, timeBeforeAttack.y));
    }

    /// <summary>Stuns the monster: cancels its current action and makes it retreat for <c>stunTime</c>.</summary>
    protected override void OnHurt()
    {
        // Hit: stunned, it backs off (the knockback itself is handled by Monster).
        velocity = Vector3.zero;
        Enter(State.Retreat, stunTime);
    }

    // ------------------------------------------------------------------
    //  Helpers
    // ------------------------------------------------------------------

    private void Enter(State newState, float duration)
    {
        state = newState;
        stateTimer = duration;
    }


    private bool TouchesPlayer()
    {
        if (PlayerHead == null) return false;
        if (Vector3.Distance(transform.position, PlayerHead.position) < hitDistance) return true;
        // Hands count too (a monster diving into the hand holding a grip).
        foreach (ClimbHand h in Player.GetComponentsInChildren<ClimbHand>())
            if (Vector3.Distance(transform.position, h.transform.position) < hitDistance * 0.7f) return true;
        return false;
    }

    /// <summary>Smoothly turns the velocity towards <paramref name="desired"/> (clamped to <paramref name="maxSpeed"/>).</summary>
    private void Steer(Vector3 desired, float maxSpeed)
    {
        desired = Vector3.ClampMagnitude(desired, maxSpeed);
        velocity = Vector3.Lerp(velocity, desired, steering * Time.deltaTime);
    }

    private void FaceMovement(float dt)
    {
        // Look at the player while circling / winding up; otherwise look where it is going.
        Vector3 look = (state == State.Chase || state == State.Windup) && PlayerHead != null
            ? PlayerHead.position - transform.position
            : velocity;
        look.y *= 0.5f; // limit pitch so it does not point straight up/down
        if (look.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 6f * dt);
    }

    private void FlapWings()
    {
        if (wings == null) return;
        float speed = state == State.Dive ? flapSpeed * 0.3f : flapSpeed; // wings mostly folded during a dive
        float angle = Mathf.Sin(Time.time * speed) * flapAngle;
        for (int i = 0; i < wings.Length; i++)
        {
            if (wings[i] == null) continue;
            float side = i % 2 == 0 ? 1f : -1f; // every other wing is mirrored
            wings[i].localRotation = Quaternion.Euler(0f, 0f, angle * side);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, viewRange);
    }
}
