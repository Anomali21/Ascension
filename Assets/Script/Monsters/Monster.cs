using UnityEngine;

/// <summary>
/// BASE DE TOUS LES MONSTRES : points de vie, clignotement quand il est touché, poussée, mort.
///
/// Pour créer un nouveau monstre :
///   1. Crée un script qui hérite de Monster (ex : "public class MonstreQuiRampe : Monster").
///   2. Écris son comportement dans Update() (utilise Player, PlayerHead, HitPlayer()...).
///   3. Fais-en un prefab : il suffit ensuite de le dupliquer / le glisser dans la scène.
///
/// Le monstre a besoin d'un collider (de préférence "Is Trigger") pour être touché par le marteau.
/// </summary>
public class Monster : MonoBehaviour, IDamageable
{
    [Header("Vie")]
    [SerializeField] protected int maxHealth = 3;

    [Header("Attaque")]
    [Tooltip("Endurance retirée à CHAQUE main quand il touche le joueur (0.35 = 35 %).")]
    [SerializeField] protected float staminaDamage = 0.35f;
    [Tooltip("Poussée donnée au joueur quand il est touché (seulement s'il n'est pas accroché).")]
    [SerializeField] protected float playerKnockback = 3f;
    [Tooltip("Si coché : quand une main du joueur tombe à 0 d'endurance à cause de ce monstre, le joueur MEURT.")]
    [SerializeField] protected bool lethalHits = false;

    [Header("Perception (vue limitée)")]
    [Tooltip("Distance max à laquelle il peut VOIR le joueur.")]
    [SerializeField] protected float viewRange = 10f;
    [Tooltip("Il faut une ligne de vue dégagée (pas de mur entre lui et le joueur).")]
    [SerializeField] protected bool needLineOfSight = true;
    [Tooltip("Après avoir perdu le joueur de vue, il le cherche encore pendant ce temps (secondes).")]
    [SerializeField] protected float memoryTime = 3f;
    [Tooltip("Au-delà de cette distance, il abandonne même s'il le voit encore.")]
    [SerializeField] protected float loseRange = 16f;

    [Header("Zone")]
    [Tooltip("Section où il est actif. Vide = trouvée automatiquement (la MonsterZone qui le contient au départ).\n" +
             "Il ne chasse que si le joueur est dans cette zone, et n'en sort pas.")]
    [SerializeField] protected MonsterZone zone;

    [Header("Retour visuel")]
    [SerializeField] private Color hitFlashColor = Color.white;
    [SerializeField] private float hitFlashDuration = 0.12f;

    protected int health;
    protected Vector3 knockbackVelocity;     // poussée reçue (diminue toute seule)

    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private float flashUntil;

    /// <summary>Le joueur (null s'il n'y en a pas dans la scène).</summary>
    protected ClimbingLocomotion Player { get; private set; }

    /// <summary>La tête du joueur (ou le joueur lui-même si pas de tête).</summary>
    protected Transform PlayerHead { get; private set; }

    public bool IsDead => health <= 0;
    public int Health => health;

    /// <summary>Vrai s'il est en train de chasser le joueur (il le voit, ou l'a vu il y a peu).</summary>
    public bool HasTarget { get; private set; }

    /// <summary>Sa zone (null = aucune).</summary>
    public MonsterZone Zone => zone;

    private float lastSeenTime = float.NegativeInfinity;
    private float nextSightCheck;
    private readonly RaycastHit[] sightHits = new RaycastHit[16];

    protected virtual void Awake()
    {
        health = maxHealth;
        renderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
    }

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

    /// <summary>Met à jour HasTarget : zone, distance, ligne de vue, mémoire.</summary>
    private void UpdatePerception()
    {
        if (PlayerHead == null) { HasTarget = false; return; }

        // Joueur mort, hors de la zone, ou trop loin : on oublie tout de suite.
        var hp = Player != null ? Player.GetComponent<PlayerHealth>() : null;
        float dist = Vector3.Distance(transform.position, PlayerHead.position);
        if ((hp != null && hp.IsDead) || !PlayerInMyZone() || dist > loseRange)
        {
            HasTarget = false;
            lastSeenTime = float.NegativeInfinity;
            return;
        }

        // On ne teste la vue que 5 fois par seconde (les raycasts coûtent un peu).
        if (Time.time >= nextSightCheck)
        {
            nextSightCheck = Time.time + 0.2f;
            if (dist <= viewRange && (!needLineOfSight || HasLineOfSight())) lastSeenTime = Time.time;
        }
        HasTarget = Time.time - lastSeenTime <= memoryTime;
    }

    /// <summary>Le joueur est-il dans la zone de ce monstre ? (toujours vrai si pas de zone)</summary>
    protected bool PlayerInMyZone() => zone == null || PlayerHead == null || zone.Contains(PlayerHead.position);

    /// <summary>Aucun obstacle solide entre ses yeux et la tête du joueur ?</summary>
    protected bool HasLineOfSight()
    {
        Vector3 from = transform.position;
        Vector3 to = PlayerHead.position;
        Vector3 dir = to - from;
        int n = Physics.RaycastNonAlloc(from, dir.normalized, sightHits, dir.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = sightHits[i].collider.transform;
            if (t.IsChildOf(transform)) continue;                         // lui-même
            if (Player != null && t.IsChildOf(Player.transform)) continue; // le joueur
            if (sightHits[i].collider.GetComponentInParent<Monster>() != null) continue; // un autre monstre
            return false; // un mur
        }
        return true;
    }

    /// <summary>Garde une position dans la zone du monstre (inchangée s'il n'a pas de zone).</summary>
    protected Vector3 ClampToZone(Vector3 position) => zone != null ? zone.Clamp(position) : position;

    // ------------------------------------------------------------------
    //  Déplacement qui ne traverse pas les murs
    // ------------------------------------------------------------------

    [Header("Collisions")]
    [Tooltip("Rayon du corps (m) utilisé pour ne pas rentrer dans les murs.")]
    [SerializeField] protected float bodyRadius = 0.15f;

    /// <summary>Les monstres qui bougent librement (volants) se cognent aux murs ; les autres non.</summary>
    protected virtual bool CollidesWithWalls => false;

    private readonly RaycastHit[] moveHits = new RaycastHit[16];
    private readonly Collider[] overlapHits = new Collider[16];
    private SphereCollider probe; // sphère "fantôme" pour calculer de combien sortir d'un mur

    /// <summary>
    /// Avance de "delta" sans traverser les surfaces solides : contre un mur, on glisse le long.
    /// "velocity" perd la partie qui allait dans le mur. Le joueur et les triggers ne bloquent pas.
    /// </summary>
    protected Vector3 MoveWithCollision(Vector3 from, Vector3 delta, ref Vector3 velocity)
    {
        const float skin = 0.01f;
        Vector3 pos = PushOutOfWalls(from);

        for (int iter = 0; iter < 3 && delta.sqrMagnitude > 1e-8f; iter++)
        {
            float dist = delta.magnitude;
            Vector3 dir = delta / dist;
            if (!FirstWallHit(pos, dir, dist + skin, out RaycastHit hit)) { pos += delta; break; }

            pos += dir * Mathf.Max(0f, hit.distance - skin);
            Vector3 n = hit.normal;
            delta = Vector3.ProjectOnPlane(dir * (dist - hit.distance), n); // le reste glisse le long du mur
            if (Vector3.Dot(velocity, n) < 0f) velocity = Vector3.ProjectOnPlane(velocity, n);
        }
        return pos;
    }

    private bool FirstWallHit(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
    {
        best = default;
        float bestDist = float.MaxValue;
        int n = Physics.SphereCastNonAlloc(from, bodyRadius, dir, moveHits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = moveHits[i];
            if (IsIgnoredForMove(h.collider)) continue;
            if (h.distance <= 0f && h.point == Vector3.zero) continue; // déjà dedans : géré par PushOutOfWalls
            if (h.distance < bestDist) { bestDist = h.distance; best = h; }
        }
        return bestDist < float.MaxValue;
    }

    /// <summary>Si le corps est (un peu) dans un mur, on le ressort par le chemin le plus court.</summary>
    private Vector3 PushOutOfWalls(Vector3 pos)
    {
        if (probe == null)
        {
            var go = new GameObject("WallProbe") { hideFlags = HideFlags.HideAndDontSave };
            probe = go.AddComponent<SphereCollider>();
            probe.isTrigger = true;
            probe.enabled = false; // ne sert qu'aux calculs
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

    private bool IsIgnoredForMove(Collider c) =>
        c.transform.IsChildOf(transform) || (Player != null && c.transform.IsChildOf(Player.transform));

    protected virtual void OnDestroy()
    {
        if (probe != null) Destroy(probe.gameObject);
    }

    protected virtual void Update()
    {
        UpdatePerception();

        // La poussée reçue s'applique puis s'amortit.
        if (knockbackVelocity.sqrMagnitude > 0.001f)
        {
            if (CollidesWithWalls)
                transform.position = MoveWithCollision(transform.position, knockbackVelocity * Time.deltaTime, ref knockbackVelocity);
            else
                transform.position += knockbackVelocity * Time.deltaTime;
            knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, 5f * Time.deltaTime);
        }

        // Fin du clignotement.
        if (flashUntil > 0f && Time.time >= flashUntil) { SetFlash(false); flashUntil = 0f; }
    }

    // ------------------------------------------------------------------
    //  Recevoir des coups (marteau, barre...)
    // ------------------------------------------------------------------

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

    /// <summary>Appelé quand il est touché (mais pas forcément mort). À personnaliser.</summary>
    protected virtual void OnHurt() { }

    protected virtual void Die()
    {
        // Petit "pouf" : une sphère qui grossit et disparaît.
        var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(puff.GetComponent<Collider>());
        puff.transform.position = transform.position;
        puff.transform.localScale = Vector3.one * 0.6f;
        Destroy(puff, 0.15f);
        Destroy(gameObject);
    }

    // ------------------------------------------------------------------
    //  Toucher le joueur
    // ------------------------------------------------------------------

    /// <summary>
    /// Le monstre touche le joueur : les deux mains perdent de l'endurance,
    /// et s'il n'est pas accroché, il est poussé.
    /// </summary>
    protected void HitPlayer(Vector3 direction, ClimbHand targetHand = null)
    {
        if (Player == null) return;

        // Cas normal : PlayerHealth gère les dégâts, la mort et les effets visuels.
        var health = Player.GetComponent<PlayerHealth>();
        if (health != null)
        {
            health.TakeHit(staminaDamage, direction.normalized * playerKnockback, lethalHits, targetHand);
            return;
        }

        // Sans PlayerHealth : on retire juste l'endurance.
        var inv = Player.GetComponent<PlayerInventory>();
        ClimbHand[] hands = inv != null ? new[] { inv.LeftHand, inv.RightHand } : Player.GetComponentsInChildren<ClimbHand>();
        foreach (ClimbHand h in hands)
            if (h != null && h.Stamina != null) h.Stamina.Damage(staminaDamage);

        Player.AddImpulse(direction.normalized * playerKnockback);
    }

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
            else r.SetPropertyBlock(null); // retour à la couleur du matériau
        }
    }
}
