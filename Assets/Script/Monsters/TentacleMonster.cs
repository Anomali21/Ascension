using UnityEngine;

/// <summary>
/// MONSTRE À TENTACULES : il rampe sur les murs, le sol et les plafonds pour suivre le joueur,
/// en accrochant ses tentacules aux surfaces. Quand il est assez près, il fouette avec une tentacule
/// vers la main (ou la tête) la plus proche :
///   - la main touchée perd beaucoup d'endurance (la tête : les deux mains) ;
///   - si une main tombe à 0 à cause de lui, le joueur MEURT ("Lethal Hits", coché par défaut).
///
/// Comment il "colle" aux murs : à chaque image, il lance des rayons tout autour de lui pour trouver
/// la surface la plus proche. Il avance dans le plan de cette surface (vers le joueur) et reste à
/// "hoverHeight" au-dessus. Dans un coin, la surface la plus proche change : il passe sur l'autre mur.
/// S'il n'y a plus aucune surface à portée, il tombe.
///
/// Visuel : le corps est un enfant quelconque (sphère, ton modèle Blender...). Les tentacules sont
/// dessinées avec des LineRenderer (courbes), donc pas besoin de modèle pour elles.
/// </summary>
public class TentacleMonster : Monster
{
    [Header("Déplacement")]
    [SerializeField] private float moveSpeed = 1.6f;
    [Tooltip("Distance de recherche des surfaces autour de lui.")]
    [SerializeField] private float surfaceSearch = 2f;
    [Tooltip("Hauteur du corps au-dessus de la surface.")]
    [SerializeField] private float hoverHeight = 0.35f;
    [SerializeField] private float gravity = -9.81f;

    [Header("Tentacules")]
    [SerializeField] private int tentacleCount = 6;
    [Tooltip("Longueur max d'une tentacule (m).")]
    [SerializeField] private float tentacleReach = 1.3f;
    [Tooltip("Durée d'un 'pas' de tentacule (s).")]
    [SerializeField] private float stepDuration = 0.18f;
    [SerializeField] private float tentacleWidth = 0.07f;
    [SerializeField] private Material tentacleMaterial;
    [SerializeField] private Color tentacleColor = new Color(0.12f, 0.03f, 0.1f);

    [Header("Attaque")]
    [Tooltip("Distance à laquelle il fouette (depuis le corps).")]
    [SerializeField] private float attackRange = 1.9f;
    [SerializeField] private float attackCooldown = 1.6f;
    [Tooltip("Temps que met la tentacule pour atteindre sa cible.")]
    [SerializeField] private float whipDuration = 0.25f;
    [Tooltip("Distance tentacule-cible qui compte comme un coup.")]
    [SerializeField] private float whipHitRadius = 0.3f;

    // ---- État ----
    private Vector3 surfaceNormal = Vector3.up;
    private bool onSurface;

    /// <summary>Vrai s'il est collé à une surface (faux s'il tombe).</summary>
    public bool IsOnSurface => onSurface;
    private Vector3 fallVelocity;
    private Vector3 moveDir;
    private float nextAttackTime;
    private Tentacle[] tentacles;
    private Collider[] ownColliders;

    // Directions de recherche des surfaces (26 directions autour d'un cube).
    private static Vector3[] searchDirs;

    // ------------------------------------------------------------------
    //  Une tentacule
    // ------------------------------------------------------------------

    private class Tentacle
    {
        public LineRenderer line;
        public Vector3 restDir;        // direction de repos, dans le repère du corps
        public Vector3 tip;            // position actuelle du bout
        public Vector3 anchor;         // point accroché sur la surface
        public bool anchored;
        public Vector3 stepFrom, stepTo;
        public float stepT = 1f;       // 1 = pas terminé
        public float phase;            // pour l'ondulation
        public bool whipping;
        public float whipT;
        public Transform whipTarget;
        public bool whipHit;
        public bool Stepping => stepT < 1f;
    }

    // ------------------------------------------------------------------

    protected override void Awake()
    {
        lethalHits = true;            // valeur par défaut pour ce monstre (modifiable dans l'Inspector)
        CreateTentacles();            // avant base.Awake : les tentacules clignotent aussi quand il est touché
        base.Awake();
        ownColliders = GetComponentsInChildren<Collider>();
        if (searchDirs == null) BuildSearchDirs();
    }

    protected override void Start()
    {
        base.Start();
        FindSurface(out _, out _);
        foreach (Tentacle t in tentacles) { t.tip = transform.position; PickAnchor(t); t.tip = t.anchored ? t.anchor : t.tip; }
    }

    protected override void Update()
    {
        base.Update(); // poussée reçue + clignotement
        if (IsDead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Move(dt);
        UpdateTentacles(dt);
        TryAttack();
        DrawTentacles();
    }

    // ------------------------------------------------------------------
    //  Déplacement collé aux surfaces
    // ------------------------------------------------------------------

    private void Move(float dt)
    {
        bool found = FindSurface(out Vector3 point, out Vector3 normal);
        if (!found)
        {
            // Aucune surface : il tombe.
            onSurface = false;
            fallVelocity.y += gravity * dt;
            transform.position += fallVelocity * dt;
            return;
        }

        onSurface = true;
        fallVelocity = Vector3.zero;
        surfaceNormal = Vector3.Slerp(surfaceNormal, normal, 10f * dt).normalized;

        // Avance vers le joueur, dans le plan de la surface.
        Vector3 desired = Vector3.zero;
        if (PlayerHead != null)
        {
            Vector3 toPlayer = ChaseTarget() - transform.position;
            // HasTarget : il voit le joueur (portée de vue, ligne de vue, même zone : voir Monster).
            if (HasTarget && toPlayer.magnitude > attackRange * 0.6f)
            {
                Vector3 along = Vector3.ProjectOnPlane(toPlayer, surfaceNormal);
                // Bloqué : le joueur est "devant" notre surface (ex : on est sur le mur, il est au sol devant).
                // On longe la surface vers le haut ou le bas (selon où il est) pour rejoindre une autre surface.
                if (along.magnitude < 0.4f && toPlayer.magnitude > attackRange)
                    along = Vector3.ProjectOnPlane(toPlayer.y < 0f ? Vector3.down : Vector3.up, surfaceNormal);
                desired = along.normalized;
            }
        }
        moveDir = Vector3.Lerp(moveDir, desired, 4f * dt);
        Vector3 pos = transform.position + moveDir * moveSpeed * dt;

        // Reste à hoverHeight au-dessus de la surface (correction douce).
        float height = Vector3.Dot(pos - point, normal);
        pos += normal * (hoverHeight - height) * Mathf.Clamp01(12f * dt);
        transform.position = ClampToZone(pos); // ne sort pas de sa zone

        // Orientation : le "haut" du monstre = la normale de la surface, il regarde là où il va (ou le joueur).
        Vector3 look = moveDir.sqrMagnitude > 0.01f ? moveDir
                     : PlayerHead != null ? Vector3.ProjectOnPlane(PlayerHead.position - pos, surfaceNormal) : transform.forward;
        if (look.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look, surfaceNormal), 6f * dt);
    }

    /// <summary>
    /// Où aller ? Si le joueur est accroché, on vise la main accrochée la plus proche : elle est SUR le mur,
    /// donc le chemin passe par le mur (viser la tête, qui flotte devant le mur, le ferait attendre en dessous).
    /// Sinon, on vise ses pieds (le sol sur lequel il se tient).
    /// </summary>
    private Vector3 ChaseTarget()
    {
        // Pieds = sous la tête (en VR, le joueur peut s'être déplacé dans sa pièce par rapport au rig).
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

    /// <summary>Cherche la surface solide la plus proche autour du corps.</summary>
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

    /// <summary>Raycast qui ignore le monstre lui-même, le joueur et les triggers.</summary>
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
    //  Tentacules : pas, ondulation, fouet
    // ------------------------------------------------------------------

    private void UpdateTentacles(float dt)
    {
        // Pas alternés comme des pattes : une tentacule sur deux à la fois.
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
                // Le bout se soulève en faisant un arc pendant le pas.
                Vector3 p = Vector3.Lerp(t.stepFrom, t.stepTo, t.stepT);
                t.tip = p + surfaceNormal * Mathf.Sin(t.stepT * Mathf.PI) * 0.25f;
                continue;
            }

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
                // Pas de surface : la tentacule pend et ondule.
                Vector3 rest = transform.TransformDirection(t.restDir) * tentacleReach * 0.6f + Vector3.down * 0.4f;
                t.tip = Vector3.Lerp(t.tip, transform.position + rest + Random.insideUnitSphere * 0.03f, 5f * dt);
            }
        }
    }

    /// <summary>Choisit un nouveau point d'accroche devant / autour du corps, sur une surface.</summary>
    private void PickAnchor(Tentacle t)
    {
        Vector3 rest = transform.TransformDirection(t.restDir);
        // Accroche loin du corps : on part d'un point écarté (vers l'extérieur + sens de la marche)
        // et on vise la surface en dessous. Les tentacules sont ainsi bien étirées.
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
        // Sinon (mur juste à côté...) : vers l'extérieur + vers la surface + un peu dans le sens de la marche.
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

        // Cible = la main ou la tête la plus proche.
        Transform target = PlayerHead;
        float best = Vector3.Distance(transform.position, PlayerHead.position);
        foreach (ClimbHand h in Player.GetComponentsInChildren<ClimbHand>())
        {
            float d = Vector3.Distance(transform.position, h.transform.position);
            if (d < best) { best = d; target = h.transform; }
        }
        if (best > attackRange) return;

        // La tentacule la plus proche de la cible fouette.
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
            // Aller : le bout fonce vers la cible (qui peut bouger).
            float k = t.whipT * t.whipT; // accélère
            t.tip = Vector3.Lerp(t.stepFrom, t.whipTarget.position, k);
            if (!t.whipHit && (t.tip - t.whipTarget.position).magnitude < whipHitRadius)
            {
                t.whipHit = true;
                ClimbHand hand = t.whipTarget.GetComponent<ClimbHand>();
                HitPlayer(t.whipTarget.position - transform.position, hand); // hand null = la tête
            }
        }
        else if (t.whipT <= 2f)
        {
            // Retour vers le corps, puis la tentacule se raccroche normalement.
            t.tip = Vector3.Lerp(t.tip, transform.position, 10f * dt);
        }
        else
        {
            t.whipping = false;
            t.anchored = false;
        }
    }

    // ------------------------------------------------------------------
    //  Dessin des tentacules (courbes)
    // ------------------------------------------------------------------

    private const int Segments = 14;

    private void DrawTentacles()
    {
        foreach (Tentacle t in tentacles)
        {
            Vector3 root = transform.position + transform.TransformDirection(t.restDir) * 0.15f;
            Vector3 toTip = t.tip - root;
            // Point de contrôle : la tentacule fait une bosse vers le haut (loin de la surface).
            Vector3 ctrl = root + toTip * 0.5f + surfaceNormal * (0.15f + toTip.magnitude * 0.3f);
            Vector3 side = Vector3.Cross(toTip, surfaceNormal).normalized;

            for (int i = 0; i < Segments; i++)
            {
                float s = i / (Segments - 1f);
                // Courbe de Bézier (racine -> contrôle -> bout).
                Vector3 p = (1 - s) * (1 - s) * root + 2 * (1 - s) * s * ctrl + s * s * t.tip;
                // Ondulation, plus forte au milieu, nulle aux extrémités.
                p += side * Mathf.Sin(t.phase * 3f + s * 7f) * 0.05f * Mathf.Sin(s * Mathf.PI);
                t.line.SetPosition(i, p);
            }
        }
    }

    private void CreateTentacles()
    {
        // Supprime d'anciennes tentacules enregistrées dans le prefab (sinon elles restent figées).
        foreach (LineRenderer old in GetComponentsInChildren<LineRenderer>(true))
            if (old.name.StartsWith("Tentacule_")) { old.gameObject.SetActive(false); Destroy(old.gameObject); }

        tentacles = new Tentacle[tentacleCount];
        Material mat = tentacleMaterial;
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", tentacleColor);
            mat.SetFloat("_Smoothness", 0.7f); // aspect visqueux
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
