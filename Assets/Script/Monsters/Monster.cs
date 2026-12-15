using UnityEngine;

/// <summary>
/// Base class for every monster: health, hit flash, knockback, death, player perception
/// (view range, line of sight, short-term memory), zone confinement and wall-aware movement.
/// </summary>
/// <remarks>
/// To create a new monster:
/// <list type="number">
///   <item>Create a script that derives from <see cref="Monster"/> (e.g. <c>public class CrawlingMonster : Monster</c>).</item>
///   <item>Implement its behaviour in <c>Update()</c> (call <c>base.Update()</c>; use <see cref="Player"/>, <see cref="PlayerHead"/>, <see cref="HitPlayer"/>...).</item>
///   <item>Turn it into a prefab, then simply duplicate it / drag it into the scene.</item>
/// </list>
/// The monster needs a collider (preferably "Is Trigger") so that the hammer can hit it.
/// </remarks>
public class Monster : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] protected int maxHealth = 3;

    [Header("Attack")]
    [Tooltip("Stamina removed from EACH hand when it hits the player (0.35 = 35%).")]
    [SerializeField] protected float staminaDamage = 0.35f;
    [Tooltip("Knockback applied to the player when hit (only if the player is not holding on).")]
    [SerializeField] protected float playerKnockback = 3f;
    [Tooltip("If checked: when one of the player's hands drops to 0 stamina because of this monster, the player DIES.")]
    [SerializeField] protected bool lethalHits = false;

    [Header("Perception (limited sight)")]
    [Tooltip("Maximum distance at which it can SEE the player.")]
    [SerializeField] protected float viewRange = 10f;
    [Tooltip("Requires a clear line of sight (no wall between it and the player).")]
    [SerializeField] protected bool needLineOfSight = true;
    [Tooltip("After losing sight of the player, it keeps hunting for this long (seconds).")]
    [SerializeField] protected float memoryTime = 3f;
    [Tooltip("Beyond this distance it gives up, even if it can still see the player.")]
    [SerializeField] protected float loseRange = 16f;

    [Header("Zone")]
    [Tooltip("Section in which it is active. Empty = found automatically (the MonsterZone containing it at start).\n" +
             "It only chases if the player is inside this zone, and never leaves it.")]
    [SerializeField] protected MonsterZone zone;

    [Header("Visual feedback")]
    [SerializeField] private Color hitFlashColor = Color.white;
    [SerializeField] private float hitFlashDuration = 0.12f;

    /// <summary>Current hit points. The monster dies when this reaches 0.</summary>
    protected int health;
    /// <summary>Knockback velocity received from hits (m/s); applied and damped every frame in <see cref="Update"/>.</summary>
    protected Vector3 knockbackVelocity;

    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private float flashUntil;

    /// <summary>The player's locomotion component (null if there is no player in the scene).</summary>
    protected ClimbingLocomotion Player { get; private set; }

    /// <summary>The player's head (falls back to the main camera, then to the player root).</summary>
    protected Transform PlayerHead { get; private set; }

    /// <summary>True once health has dropped to 0 or below.</summary>
    public bool IsDead => health <= 0;
    /// <summary>Current hit points.</summary>
    public int Health => health;

    /// <summary>True while it is chasing the player (it sees the player, or saw them recently).</summary>
    public bool HasTarget { get; private set; }

    /// <summary>The zone this monster is confined to (null = none).</summary>
    public MonsterZone Zone => zone;

    private float lastSeenTime = float.NegativeInfinity;
    private float nextSightCheck;
    private readonly RaycastHit[] sightHits = new RaycastHit[16];

    /// <summary>Initialises health and caches renderers for the hit flash. Call base when overriding.</summary>
    protected virtual void Awake()
    {
        health = maxHealth;
        renderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
    }

    /// <summary>Locates the player and their head, and auto-assigns the zone if none was set. Call base when overriding.</summary>
    protected virtual void Start()
    {
        Player = FindFirstObjectByType<ClimbingLocomotion>();
        if (Player != null)
        {
            var inv = Player.GetComponent<PlayerInventory>();
            PlayerHead = inv != null && inv.Head != null ? inv.Head
                       : Camera.main != null ? Camera.main.transform : Player.transform;
        }
        if (zone == null) zone = MonsterZone.FindAt(transform.position);
    }

    // ------------------------------------------------------------------
    //  Perception
    // ------------------------------------------------------------------

    /// <summary>Updates <see cref="HasTarget"/> from zone, distance, line of sight and memory.</summary>
    private void UpdatePerception()
    {
        if (PlayerHead == null) { HasTarget = false; return; }

        // Player dead, outside the zone, or too far away: forget them immediately.
        var hp = Player != null ? Player.GetComponent<PlayerHealth>() : null;
        float dist = Vector3.Distance(transform.position, PlayerHead.position);
        if ((hp != null && hp.IsDead) || !PlayerInMyZone() || dist > loseRange)
        {
            HasTarget = false;
            lastSeenTime = float.NegativeInfinity;
            return;
        }

        // Sight is only tested 5 times per second (raycasts are not free).
        if (Time.time >= nextSightCheck)
        {
            nextSightCheck = Time.time + 0.2f;
            if (dist <= viewRange && (!needLineOfSight || HasLineOfSight())) lastSeenTime = Time.time;
        }
        HasTarget = Time.time - lastSeenTime <= memoryTime;
    }

    /// <summary>Is the player inside this monster's zone?</summary>
    /// <returns>True if so, and always true when the monster has no zone (or the player head is unknown).</returns>
    protected bool PlayerInMyZone() => zone == null || PlayerHead == null || zone.Contains(PlayerHead.position);

    /// <summary>Checks that no solid obstacle lies between the monster and the player's head.</summary>
    /// <returns>True if the line of sight is clear. Triggers, the monster itself, the player and other monsters do not block it.</returns>
    protected bool HasLineOfSight()
    {
        Vector3 from = transform.position;
        Vector3 to = PlayerHead.position;
        Vector3 dir = to - from;
        int n = Physics.RaycastNonAlloc(from, dir.normalized, sightHits, dir.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = sightHits[i].collider.transform;
            if (t.IsChildOf(transform)) continue;                         // itself
            if (Player != null && t.IsChildOf(Player.transform)) continue; // the player
            if (sightHits[i].collider.GetComponentInParent<Monster>() != null) continue; // another monster
            return false; // a wall
        }
        return true;
    }

    /// <summary>Clamps a position inside the monster's zone.</summary>
    /// <param name="position">World-space position to clamp.</param>
    /// <returns>The clamped position, or <paramref name="position"/> unchanged if the monster has no zone.</returns>
    protected Vector3 ClampToZone(Vector3 position) => zone != null ? zone.Clamp(position) : position;

    // ------------------------------------------------------------------
    //  Movement that does not pass through walls
    // ------------------------------------------------------------------

    [Header("Collisions")]
    [Tooltip("Body radius (m) used to avoid entering walls.")]
    [SerializeField] protected float bodyRadius = 0.15f;

    /// <summary>
    /// Whether this monster's movement (including knockback) is blocked by walls.
    /// Free-moving monsters (flyers) collide with walls; others do not. Defaults to false.
    /// </summary>
    protected virtual bool CollidesWithWalls => false;

    private readonly RaycastHit[] moveHits = new RaycastHit[16];
    private readonly Collider[] overlapHits = new Collider[16];
    private SphereCollider probe; // "ghost" sphere used only to compute how far to push out of a wall

    /// <summary>
    /// Moves by <paramref name="delta"/> without passing through solid surfaces: against a wall, the motion slides along it.
    /// The player and triggers do not block movement.
    /// </summary>
    /// <param name="from">Start position (first pushed out of any wall it overlaps).</param>
    /// <param name="delta">Desired displacement for this frame.</param>
    /// <param name="velocity">Current velocity; the component pointing into a hit wall is removed.</param>
    /// <returns>The resulting position.</returns>
    protected Vector3 MoveWithCollision(Vector3 from, Vector3 delta, ref Vector3 velocity)
    {
        const float skin = 0.01f;
        Vector3 pos = PushOutOfWalls(from);

        // Up to 3 slide iterations handle corners (wall + floor, two walls...).
        for (int iter = 0; iter < 3 && delta.sqrMagnitude > 1e-8f; iter++)
        {
            float dist = delta.magnitude;
            Vector3 dir = delta / dist;
            if (!FirstWallHit(pos, dir, dist + skin, out RaycastHit hit)) { pos += delta; break; }

            pos += dir * Mathf.Max(0f, hit.distance - skin);
            Vector3 n = hit.normal;
            delta = Vector3.ProjectOnPlane(dir * (dist - hit.distance), n); // the remainder slides along the wall
            if (Vector3.Dot(velocity, n) < 0f) velocity = Vector3.ProjectOnPlane(velocity, n);
        }
        return pos;
    }

    // Sphere-casts the body and returns the closest blocking hit (ignoring self and player).
    private bool FirstWallHit(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
    {
        best = default;
        float bestDist = float.MaxValue;
        int n = Physics.SphereCastNonAlloc(from, bodyRadius, dir, moveHits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = moveHits[i];
            if (IsIgnoredForMove(h.collider)) continue;
            if (h.distance <= 0f && h.point == Vector3.zero) continue; // already overlapping at start: handled by PushOutOfWalls
            if (h.distance < bestDist) { bestDist = h.distance; best = h; }
        }
        return bestDist < float.MaxValue;
    }

    /// <summary>If the body is (slightly) inside a wall, pushes it out along the shortest path.</summary>
    private Vector3 PushOutOfWalls(Vector3 pos)
    {
        if (probe == null)
        {
            var go = new GameObject("WallProbe") { hideFlags = HideFlags.HideAndDontSave };
            probe = go.AddComponent<SphereCollider>();
            probe.isTrigger = true;
            probe.enabled = false; // only used for computations
        }
        probe.radius = bodyRadius;

        int n = Physics.OverlapSphereNonAlloc(pos, bodyRadius, overlapHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = overlapHits[i];
            if (IsIgnoredForMove(c)) continue;
            if (Physics.ComputePenetration(probe, pos, Quaternion.identity, c, c.transform.position, c.transform.rotation,
                                           out Vector3 dir, out float d))
                pos += dir * (d + 0.005f);
        }
        return pos;
    }

    // The monster's own colliders and the player never block its movement.
    private bool IsIgnoredForMove(Collider c) =>
        c.transform.IsChildOf(transform) || (Player != null && c.transform.IsChildOf(Player.transform));

    /// <summary>Destroys the hidden wall-probe object. Call base when overriding.</summary>
    protected virtual void OnDestroy()
    {
        if (probe != null) Destroy(probe.gameObject);
    }

    /// <summary>
    /// Updates perception, applies and damps knockback, and ends the hit flash.
    /// Derived classes must call <c>base.Update()</c>.
    /// </summary>
    protected virtual void Update()
    {
        UpdatePerception();

        // Received knockback is applied, then decays.
        if (knockbackVelocity.sqrMagnitude > 0.001f)
        {
            if (CollidesWithWalls)
                transform.position = MoveWithCollision(transform.position, knockbackVelocity * Time.deltaTime, ref knockbackVelocity);
            else
                transform.position += knockbackVelocity * Time.deltaTime;
            knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, 5f * Time.deltaTime);
        }

        // End of the hit flash.
        if (flashUntil > 0f && Time.time >= flashUntil) { SetFlash(false); flashUntil = 0f; }
    }

    // ------------------------------------------------------------------
    //  Taking hits (hammer, bar...)
    // ------------------------------------------------------------------

    /// <summary>Applies damage and knockback, flashes the monster, and kills it when health reaches 0.</summary>
    /// <param name="amount">Hit points to remove.</param>
    /// <param name="push">Knockback velocity added to the monster (m/s).</param>
    public virtual void TakeDamage(int amount, Vector3 push)
    {
        if (IsDead) return;
        health -= amount;
        knockbackVelocity += push;
        SetFlash(true);
        flashUntil = Time.time + hitFlashDuration;
        OnHurt();
        if (health <= 0) Die();
    }

    /// <summary>Called whenever the monster is hit (not necessarily killed). Override to customise.</summary>
    protected virtual void OnHurt() { }

    /// <summary>Spawns a small "puff" effect and destroys the monster. Override for custom death behaviour.</summary>
    protected virtual void Die()
    {
        // Small "puff": a sphere that appears briefly and disappears.
        var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(puff.GetComponent<Collider>());
        puff.transform.position = transform.position;
        puff.transform.localScale = Vector3.one * 0.6f;
        Destroy(puff, 0.15f);
        Destroy(gameObject);
    }

    // ------------------------------------------------------------------
    //  Hitting the player
    // ------------------------------------------------------------------

    /// <summary>
    /// The monster hits the player: hands lose stamina and, if the player is not holding on, they are pushed back.
    /// </summary>
    /// <param name="direction">Direction of the knockback (normalised internally).</param>
    /// <param name="targetHand">
    /// Optional hand specifically targeted by the attack, forwarded to <c>PlayerHealth.TakeHit</c>.
    /// Ignored in the fallback path (no <c>PlayerHealth</c>), where both hands lose stamina.
    /// </param>
    protected void HitPlayer(Vector3 direction, ClimbHand targetHand = null)
    {
        if (Player == null) return;

        // Normal case: PlayerHealth handles damage, death and visual effects.
        var health = Player.GetComponent<PlayerHealth>();
        if (health != null)
        {
            health.TakeHit(staminaDamage, direction.normalized * playerKnockback, lethalHits, targetHand);
            return;
        }

        // Without PlayerHealth: only remove stamina from both hands.
        var inv = Player.GetComponent<PlayerInventory>();
        ClimbHand[] hands = inv != null ? new[] { inv.LeftHand, inv.RightHand } : Player.GetComponentsInChildren<ClimbHand>();
        foreach (ClimbHand h in hands)
            if (h != null && h.Stamina != null) h.Stamina.Damage(staminaDamage);

        Player.AddImpulse(direction.normalized * playerKnockback);
    }

    // Tints every renderer via a property block (URP "_BaseColor" and legacy "_Color") without instancing materials.
    private void SetFlash(bool on)
    {
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (on)
            {
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", hitFlashColor);
                block.SetColor("_Color", hitFlashColor);
                r.SetPropertyBlock(block);
            }
            else r.SetPropertyBlock(null); // revert to the material's colour
        }
    }
}
