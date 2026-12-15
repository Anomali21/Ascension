using UnityEngine;

/// <summary>
/// Tentacle monster: crawls over walls, floors and ceilings to follow the player, anchoring its
/// tentacles to the surfaces. When close enough, it whips a tentacle at the nearest hand (or the head):
/// <list type="bullet">
///   <item>the hit hand loses a lot of stamina (a head hit affects both hands);</item>
///   <item>if a hand drops to 0 because of it, the player DIES ("Lethal Hits", enabled by default).</item>
/// </list>
/// </summary>
/// <remarks>
/// <para>
/// How it "sticks" to walls: every frame it casts rays in 26 directions around itself to find the closest
/// surface. It moves within the plane of that surface (towards the player) and stays <c>hoverHeight</c> above it.
/// In a corner the closest surface changes, so it transfers onto the other wall.
/// If no surface is within <c>surfaceSearch</c> range, it falls.
/// </para>
/// <para>
/// Visuals: the body is any child object (sphere, Blender model...). Tentacles are drawn procedurally
/// with <see cref="LineRenderer"/>s (Bezier curves), so they need no model.
/// </para>
/// </remarks>
public class TentacleMonster : Monster
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 1.6f;
    [Tooltip("Search distance for surfaces around it.")]
    [SerializeField] private float surfaceSearch = 2f;
    [Tooltip("Height of the body above the surface.")]
    [SerializeField] private float hoverHeight = 0.35f;
    [SerializeField] private float gravity = -9.81f;

    [Header("Tentacles")]
    [SerializeField] private int tentacleCount = 6;
    [Tooltip("Maximum length of a tentacle (m).")]
    [SerializeField] private float tentacleReach = 1.3f;
    [Tooltip("Duration of a tentacle 'step' (s).")]
    [SerializeField] private float stepDuration = 0.18f;
    [SerializeField] private float tentacleWidth = 0.07f;
    [SerializeField] private Material tentacleMaterial;
    [SerializeField] private Color tentacleColor = new Color(0.12f, 0.03f, 0.1f);

    [Header("Attack")]
    [Tooltip("Distance (from the body) at which it whips.")]
    [SerializeField] private float attackRange = 1.9f;
    [SerializeField] private float attackCooldown = 1.6f;
    [Tooltip("Time the tentacle takes to reach its target.")]
    [SerializeField] private float whipDuration = 0.25f;
    [Tooltip("Tentacle-to-target distance that counts as a hit.")]
    [SerializeField] private float whipHitRadius = 0.3f;

    // ---- State ----
    private Vector3 surfaceNormal = Vector3.up; // smoothed normal of the surface it is crawling on
    private bool onSurface;

    /// <summary>True while it is stuck to a surface (false while falling).</summary>
    public bool IsOnSurface => onSurface;
    private Vector3 fallVelocity;
    private Vector3 moveDir;
    private float nextAttackTime;
    private Tentacle[] tentacles;
    private Collider[] ownColliders;

    // Surface search directions (the 26 directions towards a cube's faces, edges and corners).
    private static Vector3[] searchDirs;

    // ------------------------------------------------------------------
    //  A single tentacle
    // ------------------------------------------------------------------

    /// <summary>Runtime state of one tentacle (stepping, anchoring and whipping).</summary>
    private class Tentacle
    {
        public LineRenderer line;
        public Vector3 restDir;        // rest direction, in the body's local space
        public Vector3 tip;            // current tip position (world)
        public Vector3 anchor;         // point gripped on the surface (world)
        public bool anchored;
        public Vector3 stepFrom, stepTo; // step start/end; stepFrom is also reused as the whip start point
        public float stepT = 1f;       // step progress, 1 = step finished
        public float phase;            // for the wave motion
        public bool whipping;
        public float whipT;            // 0..1 = strike, 1..2 = retract
        public Transform whipTarget;
        public bool whipHit;           // already hit during this whip
        public bool Stepping => stepT < 1f;
    }

    // ------------------------------------------------------------------

    /// <summary>Forces lethal hits, builds the tentacles and caches colliders/search directions.</summary>
    protected override void Awake()
    {
        // Default for this monster. NOTE: assigned in Awake, so it overrides the Inspector value.
        lethalHits = true;
        CreateTentacles();            // before base.Awake, so the tentacles also flash when it is hit
        base.Awake();
        ownColliders = GetComponentsInChildren<Collider>();
        if (searchDirs == null) BuildSearchDirs();
    }

    /// <summary>Anchors each tentacle on the surrounding surfaces at start.</summary>
    protected override void Start()
    {
        base.Start();
        FindSurface(out _, out _);
        foreach (Tentacle t in tentacles) { t.tip = transform.position; PickAnchor(t); t.tip = t.anchored ? t.anchor : t.tip; }
    }

    /// <summary>Crawls, animates the tentacles, attacks if possible and redraws the tentacles.</summary>
    protected override void Update()
    {
        base.Update(); // received knockback + hit flash
        if (IsDead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Move(dt);
        UpdateTentacles(dt);
        TryAttack();
        DrawTentacles();
    }

    // ------------------------------------------------------------------
    //  Surface-bound movement
    // ------------------------------------------------------------------

    private void Move(float dt)
    {
        bool found = FindSurface(out Vector3 point, out Vector3 normal);
        if (!found)
        {
            // No surface: it falls (no collision or zone clamp while falling).
            onSurface = false;
            fallVelocity.y += gravity * dt;
            transform.position += fallVelocity * dt;
            return;
        }

        onSurface = true;
        fallVelocity = Vector3.zero;
        surfaceNormal = Vector3.Slerp(surfaceNormal, normal, 10f * dt).normalized;

        // Move towards the player, within the plane of the surface.
        Vector3 desired = Vector3.zero;
        if (PlayerHead != null)
        {
            Vector3 toPlayer = ChaseTarget() - transform.position;
            // HasTarget: it sees the player (view range, line of sight, same zone: see Monster).
            if (HasTarget && toPlayer.magnitude > attackRange * 0.6f)
            {
                Vector3 along = Vector3.ProjectOnPlane(toPlayer, surfaceNormal);
                // Stuck: the player is "in front of" our surface (e.g. we are on the wall, they stand on the floor in front).
                // Crawl up or down the surface (depending on where they are) to reach another surface.
                if (along.magnitude < 0.4f && toPlayer.magnitude > attackRange)
                    along = Vector3.ProjectOnPlane(toPlayer.y < 0f ? Vector3.down : Vector3.up, surfaceNormal);
                desired = along.normalized;
            }
        }
        moveDir = Vector3.Lerp(moveDir, desired, 4f * dt);
        Vector3 pos = transform.position + moveDir * moveSpeed * dt;

        // Stay hoverHeight above the surface (smooth correction).
        float height = Vector3.Dot(pos - point, normal);
        pos += normal * (hoverHeight - height) * Mathf.Clamp01(12f * dt);
        transform.position = ClampToZone(pos); // never leaves its zone

        // Orientation: the monster's "up" is the surface normal; it faces where it is going (or the player).
        Vector3 look = moveDir.sqrMagnitude > 0.01f ? moveDir
                     : PlayerHead != null ? Vector3.ProjectOnPlane(PlayerHead.position - pos, surfaceNormal) : transform.forward;
        if (look.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look, surfaceNormal), 6f * dt);
    }

    /// <summary>
    /// Where to go? If the player is climbing, aim for the closest gripping hand: it is ON the wall,
    /// so the path goes over the wall (aiming for the head, which floats in front of the wall, would leave
    /// the monster waiting underneath). Otherwise, aim for the player's feet (the floor they stand on).
    /// </summary>
    private Vector3 ChaseTarget()
    {
        // Feet = below the head (in VR the player may have walked around their room relative to the rig).
        Vector3 target = Player != null
            ? new Vector3(PlayerHead.position.x, Player.transform.position.y + 0.3f, PlayerHead.position.z)
            : PlayerHead.position;
        if (Player != null && Player.IsClimbing)
        {
            float best = float.MaxValue;
            foreach (ClimbHand h in Player.GetComponentsInChildren<ClimbHand>())
            {
                if (!h.IsGrabbing) continue;
                float d = (h.AnchorWorldPosition - transform.position).sqrMagnitude;
                if (d < best) { best = d; target = h.AnchorWorldPosition; }
            }
        }
        return target;
    }

    /// <summary>Finds the closest solid surface around the body.</summary>
    /// <returns>True if a surface was found within <c>surfaceSearch</c>; <paramref name="point"/> and <paramref name="normal"/> describe it.</returns>
    private bool FindSurface(out Vector3 point, out Vector3 normal)
    {
        point = transform.position; normal = Vector3.up;
        float best = float.MaxValue;
        bool found = false;
        foreach (Vector3 d in searchDirs)
        {
            if (!RaycastWorld(transform.position, d, surfaceSearch, out RaycastHit hit)) continue;
            if (hit.distance < best) { best = hit.distance; point = hit.point; normal = hit.normal; found = true; }
        }
        return found;
    }

    /// <summary>Raycast returning the closest hit, ignoring the monster itself, the player, other monsters and triggers.</summary>
    private bool RaycastWorld(Vector3 origin, Vector3 dir, float length, out RaycastHit result)
    {
        result = default;
        RaycastHit[] hits = Physics.RaycastAll(origin, dir, length, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            if (h.distance >= best) continue;
            if (System.Array.IndexOf(ownColliders, h.collider) >= 0) continue;
            if (Player != null && h.collider.transform.IsChildOf(Player.transform)) continue;
            if (h.collider.GetComponentInParent<Monster>() != null) continue;
            best = h.distance; result = h; found = true;
        }
        return found;
    }

    // ------------------------------------------------------------------
    //  Tentacles: stepping, wave motion, whip
    // ------------------------------------------------------------------

    private void UpdateTentacles(float dt)
    {
        // Alternating steps like legs: at most half of the tentacles step at the same time.
        int stepping = 0;
        foreach (Tentacle t in tentacles) if (t.Stepping) stepping++;

        for (int i = 0; i < tentacles.Length; i++)
        {
            Tentacle t = tentacles[i];
            t.phase += dt * (2f + i * 0.3f);

            if (t.whipping) { UpdateWhip(t, dt); continue; }

            if (t.Stepping)
            {
                t.stepT = Mathf.Min(1f, t.stepT + dt / stepDuration);
                // The tip lifts off in an arc during the step.
                Vector3 p = Vector3.Lerp(t.stepFrom, t.stepTo, t.stepT);
                t.tip = p + surfaceNormal * Mathf.Sin(t.stepT * Mathf.PI) * 0.25f;
                continue;
            }

            // Re-anchor once the grip point is out of reach (or the tentacle is free).
            bool tooFar = !t.anchored || (t.anchor - transform.position).magnitude > tentacleReach;
            if (tooFar && stepping < Mathf.Max(1, tentacles.Length / 2))
            {
                Vector3 old = t.tip;
                PickAnchor(t);
                if (t.anchored)
                {
                    t.stepFrom = old; t.stepTo = t.anchor; t.stepT = 0f;
                    stepping++;
                    continue;
                }
            }

            if (t.anchored) t.tip = t.anchor;
            else
            {
                // No surface: the tentacle hangs down and wriggles.
                Vector3 rest = transform.TransformDirection(t.restDir) * tentacleReach * 0.6f + Vector3.down * 0.4f;
                t.tip = Vector3.Lerp(t.tip, transform.position + rest + Random.insideUnitSphere * 0.03f, 5f * dt);
            }
        }
    }

    /// <summary>Chooses a new anchor point on a surface, ahead of / around the body. Sets <c>anchored</c> to false if none is found.</summary>
    private void PickAnchor(Tentacle t)
    {
        Vector3 rest = transform.TransformDirection(t.restDir);
        // Anchor far from the body: start from an offset point (outwards + in the walking direction)
        // and aim at the surface below it. This keeps the tentacles nicely stretched.
        Vector3 outward = Vector3.ProjectOnPlane(rest + moveDir * 0.5f, surfaceNormal);
        Vector3 origin = transform.position + outward.normalized * tentacleReach * 0.55f;
        if (outward.sqrMagnitude > 0.01f
            && !RaycastWorld(transform.position, origin - transform.position, (origin - transform.position).magnitude, out _)
            && RaycastWorld(origin, -surfaceNormal, tentacleReach, out RaycastHit far))
        {
            t.anchor = far.point;
            t.anchored = true;
            return;
        }
        // Otherwise (e.g. a wall right next to it): cast outwards + towards the surface + slightly in the walking direction.
        Vector3 dir = (rest * 0.8f - surfaceNormal * 0.9f + moveDir * 0.6f).normalized;
        if (RaycastWorld(transform.position, dir, tentacleReach * 1.2f, out RaycastHit hit))
        {
            t.anchor = hit.point;
            t.anchored = true;
        }
        else t.anchored = false;
    }

    private void TryAttack()
    {
        if (Player == null || PlayerHead == null || !HasTarget || Time.time < nextAttackTime) return;
        if (Player.GetComponent<PlayerHealth>() is PlayerHealth hp && hp.IsDead) return;

        // Target = the closest hand or the head.
        Transform target = PlayerHead;
        float best = Vector3.Distance(transform.position, PlayerHead.position);
        foreach (ClimbHand h in Player.GetComponentsInChildren<ClimbHand>())
        {
            float d = Vector3.Distance(transform.position, h.transform.position);
            if (d < best) { best = d; target = h.transform; }
        }
        if (best > attackRange) return;

        // The tentacle closest to the target performs the whip.
        Tentacle whip = null;
        float bestT = float.MaxValue;
        foreach (Tentacle t in tentacles)
        {
            float d = (t.tip - target.position).sqrMagnitude;
            if (!t.whipping && d < bestT) { bestT = d; whip = t; }
        }
        if (whip == null) return;

        whip.whipping = true;
        whip.whipT = 0f;
        whip.whipHit = false;
        whip.whipTarget = target;
        whip.stepFrom = whip.tip;
        nextAttackTime = Time.time + attackCooldown;
    }

    private void UpdateWhip(Tentacle t, float dt)
    {
        t.whipT += dt / whipDuration;
        if (t.whipTarget == null) { t.whipping = false; return; }

        if (t.whipT <= 1f)
        {
            // Strike: the tip shoots towards the (possibly moving) target.
            float k = t.whipT * t.whipT; // accelerating
            t.tip = Vector3.Lerp(t.stepFrom, t.whipTarget.position, k);
            if (!t.whipHit && (t.tip - t.whipTarget.position).magnitude < whipHitRadius)
            {
                t.whipHit = true;
                ClimbHand hand = t.whipTarget.GetComponent<ClimbHand>();
                HitPlayer(t.whipTarget.position - transform.position, hand); // hand == null means the head was hit
            }
        }
        else if (t.whipT <= 2f)
        {
            // Retract towards the body; afterwards the tentacle re-anchors normally.
            t.tip = Vector3.Lerp(t.tip, transform.position, 10f * dt);
        }
        else
        {
            t.whipping = false;
            t.anchored = false;
        }
    }

    // ------------------------------------------------------------------
    //  Tentacle rendering (curves)
    // ------------------------------------------------------------------

    private const int Segments = 14;

    private void DrawTentacles()
    {
        foreach (Tentacle t in tentacles)
        {
            Vector3 root = transform.position + transform.TransformDirection(t.restDir) * 0.15f;
            Vector3 toTip = t.tip - root;
            // Control point: the tentacle arches upwards (away from the surface).
            Vector3 ctrl = root + toTip * 0.5f + surfaceNormal * (0.15f + toTip.magnitude * 0.3f);
            Vector3 side = Vector3.Cross(toTip, surfaceNormal).normalized;

            for (int i = 0; i < Segments; i++)
            {
                float s = i / (Segments - 1f);
                // Quadratic Bezier curve (root -> control -> tip).
                Vector3 p = (1 - s) * (1 - s) * root + 2 * (1 - s) * s * ctrl + s * s * t.tip;
                // Wave motion, strongest in the middle, zero at both ends.
                p += side * Mathf.Sin(t.phase * 3f + s * 7f) * 0.05f * Mathf.Sin(s * Mathf.PI);
                t.line.SetPosition(i, p);
            }
        }
    }

    private void CreateTentacles()
    {
        // Remove old tentacles saved in the prefab (otherwise they stay frozen in place).
        // They are deactivated first so base.Awake does not pick up their renderers for the hit flash.
        foreach (LineRenderer old in GetComponentsInChildren<LineRenderer>(true))
            if (old.name.StartsWith("Tentacule_")) { old.gameObject.SetActive(false); Destroy(old.gameObject); }

        tentacles = new Tentacle[tentacleCount];
        Material mat = tentacleMaterial;
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", tentacleColor);
            mat.SetFloat("_Smoothness", 0.7f); // slimy look
        }

        for (int i = 0; i < tentacleCount; i++)
        {
            var go = new GameObject("Tentacule_" + i);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = Segments;
            line.useWorldSpace = true;
            line.sharedMaterial = mat;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.generateLightingData = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, tentacleWidth), new Keyframe(1f, tentacleWidth * 0.15f));

            // Rest directions evenly spread around the body in its local horizontal plane.
            float a = i * Mathf.PI * 2f / tentacleCount;
            tentacles[i] = new Tentacle
            {
                line = line,
                restDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)),
                phase = i * 1.3f,
            };
        }
    }

    private static void BuildSearchDirs()
    {
        var list = new System.Collections.Generic.List<Vector3>();
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
            if (x != 0 || y != 0 || z != 0) list.Add(new Vector3(x, y, z).normalized);
        searchDirs = list.ToArray();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = new Color(1f, 0f, 1f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, viewRange);
    }
}
