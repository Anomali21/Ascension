using UnityEngine;

/// <summary>
/// LA BARRE DE MÉTAL UNE FOIS LANCÉE (créée par GrappleBarItem).
///
///   En vol    -> si elle touche une surface solide, elle s'y plante et devient une PRISE (ClimbHold).
///                Si elle touche un monstre, elle lui fait mal puis revient.
///   Plantée   -> on peut s'y accrocher.
///   Rappelée  -> elle n'est plus attrapable, vole jusqu'au joueur et retourne dans l'inventaire.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class ThrownBar : MonoBehaviour
{
    public enum State { Flying, Stuck, Returning }

    [Tooltip("Profondeur (m) à laquelle la pointe s'enfonce dans le mur.")]
    [SerializeField] private float embedDepth = 0.15f;
    [Tooltip("Si elle n'a rien touché après ce temps (s), elle revient toute seule.")]
    [SerializeField] private float maxFlightTime = 2f;
    [SerializeField] private float returnSpeed = 20f;
    [Tooltip("Au retour : true = la pointe vise le joueur, false = c'est l'autre bout (le manche) qui arrive en premier.")]
    [SerializeField] private bool returnTipFirst = true;
    [Tooltip("Vitesse à laquelle la barre se tourne vers le joueur au retour (°/s).")]
    [SerializeField] private float returnTurnSpeed = 720f;
    [SerializeField] private int damage = 1;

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
        if (hold != null) hold.enabled = false; // pas attrapable en vol
    }

    /// <summary>Lance la barre. "ignore" = colliders à ne pas toucher (le corps du joueur).</summary>
    public void Launch(GrappleBarItem item, Vector3 velocity, float barHalfLength, Collider ignore)
    {
        owner = item;
        halfLength = barHalfLength;
        launchTime = Time.time;
        ignoreRoot = ignore != null ? ignore.transform : null;
        if (ignore != null) foreach (Collider c in colliders) Physics.IgnoreCollision(c, ignore);

        // Vol "à la main" (kinématique) : la barre va TOUT DROIT là où on vise.
        // (Avant, la gravité la faisait piquer vers le sol : elle ne marchait que tout près du mur.)
        rb.isKinematic = true;
        rb.useGravity = false;
        lastVelocity = velocity;
        transform.rotation = Quaternion.LookRotation(velocity);
        // Le Rigidbody ne recopie le Transform qu'au prochain pas de physique : on le fait tout de suite,
        // sinon le 1er balayage partirait de l'ancienne position (0,0,0 = dans le sol).
        rb.position = transform.position;
        rb.rotation = transform.rotation;
    }

    [Tooltip("Gravité appliquée en vol (m/s²). 0 = vol parfaitement droit.")]
    [SerializeField] private float flightGravity = 0f;
    [Tooltip("Épaisseur de la pointe pour détecter les surfaces (m).")]
    [SerializeField] private float tipRadius = 0.04f;

    private Transform ignoreRoot; // le joueur : la barre ne s'y plante jamais

    private void FixedUpdate()
    {
        if (CurrentState != State.Flying) return;
        if (Time.time - launchTime > maxFlightTime) { Recall(); return; }

        float dt = Time.fixedDeltaTime;
        lastVelocity += Vector3.down * flightGravity * dt;
        Vector3 step = lastVelocity * dt;
        Vector3 dir = step.normalized;
        Vector3 tip = rb.position + dir * halfLength;

        // On balaie le trajet de la pointe pendant ce pas : impossible de traverser un mur.
        if (SweepTip(tip, dir, step.magnitude, out RaycastHit hit, out IDamageable target))
        {
            if (target != null) { target.TakeDamage(damage, dir * 4f); Recall(); return; }
            StickAt(hit.distance > 0f ? hit.point : tip, dir);
            return;
        }

        rb.MovePosition(rb.position + step);
        rb.MoveRotation(Quaternion.LookRotation(dir)); // pointe dans le sens du vol (comme un javelot)
    }

    /// <summary>Premier obstacle sur le trajet : un monstre (target) ou une surface solide.</summary>
    private bool SweepTip(Vector3 from, Vector3 dir, float distance, out RaycastHit best, out IDamageable target)
    {
        best = default;
        target = null;
        RaycastHit[] hits = Physics.SphereCastAll(from, tipRadius, dir, distance, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;                       // elle-même
            if (ignoreRoot != null && h.collider.transform.IsChildOf(ignoreRoot)) continue; // le joueur
            IDamageable dmg = h.collider.GetComponentInParent<IDamageable>();
            if (dmg != null) { best = h; target = dmg; return true; }
            if (h.collider.isTrigger) continue; // prises, zones... on passe à travers
            best = h;
            return true;
        }
        return false;
    }

    private void Update()
    {
        if (CurrentState != State.Returning) return;

        Vector3 target = owner != null ? owner.ReturnPoint : transform.position;

        // La barre se tourne vers le joueur pendant qu'elle revient.
        Vector3 toPlayer = target - transform.position;
        if (toPlayer.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(returnTipFirst ? toPlayer : -toPlayer);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, returnTurnSpeed * Time.deltaTime);
        }

        transform.position = Vector3.MoveTowards(transform.position, target, returnSpeed * Time.deltaTime);
        if ((transform.position - target).sqrMagnitude < 0.3f * 0.3f || owner == null)
        {
            if (owner != null) owner.OnBarReturned(this);
            Destroy(gameObject);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (CurrentState != State.Flying) return;

        IDamageable target = collision.collider.GetComponentInParent<IDamageable>();
        if (target != null) { target.TakeDamage(damage, lastVelocity.normalized * 4f); Recall(); return; }

        ContactPoint contact = collision.GetContact(0);
        StickAt(contact.point, lastVelocity.normalized);
    }

    // Les monstres ont un collider "trigger" : on les détecte ici.
    private void OnTriggerEnter(Collider other)
    {
        if (CurrentState != State.Flying) return;
        IDamageable target = other.GetComponentInParent<IDamageable>();
        if (target == null) return;
        target.TakeDamage(damage, lastVelocity.normalized * 4f);
        Recall();
    }

    /// <summary>Plante la barre : la pointe entre dans la surface au point "point".</summary>
    public void StickAt(Vector3 point, Vector3 direction)
    {
        CurrentState = State.Stuck;
        rb.isKinematic = true;
        rb.useGravity = false;
        transform.rotation = Quaternion.LookRotation(direction);
        // Le pivot est au milieu de la barre : on recule d'une demi-longueur, moins la partie enfoncée.
        transform.position = point - direction * (halfLength - embedDepth);
        if (hold != null) hold.enabled = true;
    }

    /// <summary>Rappelle la barre : elle n'est plus une prise et revient vers le joueur.</summary>
    public void Recall()
    {
        if (CurrentState == State.Returning) return;
        CurrentState = State.Returning;
        if (hold != null) hold.enabled = false; // les mains qui la tenaient lâchent
        rb.isKinematic = true;
        foreach (Collider c in colliders) c.enabled = false; // elle traverse tout en revenant
    }
}
