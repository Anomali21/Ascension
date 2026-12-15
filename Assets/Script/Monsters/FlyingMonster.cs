using UnityEngine;

/// <summary>
/// MONSTRE VOLANT : tourne autour du joueur, prend son élan, puis fonce sur sa tête.
/// S'il le touche, les mains du joueur perdent de l'endurance (voir Monster.staminaDamage).
///
/// Cycle :  Repos (flotte près de son point de départ)
///      ->  Chasse (le joueur est assez près : il vient tourner autour de lui)
///      ->  Élan (s'arrête et tremble : c'est le signal pour se préparer !)
///      ->  Piqué (fonce là où était la tête)
///      ->  Recul (s'éloigne un moment, puis recommence)
/// Un coup (marteau, barre) l'étourdit et le fait reculer.
/// </summary>
public class FlyingMonster : Monster
{
    private enum State { Idle, Chase, Windup, Dive, Retreat }

    [Header("Vol")]
    [SerializeField] private float flySpeed = 3f;
    [Tooltip("Distance à laquelle il tourne autour du joueur avant d'attaquer.\n" +
             "Garder < 1,3 m : sinon le marteau ne peut pas l'atteindre.")]
    [SerializeField] private float orbitDistance = 1.1f;
    [Tooltip("Hauteur au-dessus des yeux pendant qu'il tourne (m).")]
    [SerializeField] private float orbitHeight = 0.2f;
    [Tooltip("Vitesse de rotation autour du joueur (degrés / seconde).")]
    [SerializeField] private float orbitSpeed = 40f;
    [Tooltip("Accélération : plus grand = virages plus secs.")]
    [SerializeField] private float steering = 4f;

    [Header("Attaque")]
    [Tooltip("Temps passé à tourner autour avant d'attaquer (secondes, au hasard entre min et max).")]
    [SerializeField] private Vector2 timeBeforeAttack = new Vector2(2f, 4f);
    [SerializeField] private float windupTime = 0.6f;
    [SerializeField] private float diveSpeed = 9f;
    [SerializeField] private float maxDiveTime = 1.2f;
    [Tooltip("Distance à la tête (ou à une main) qui compte comme un coup.")]
    [SerializeField] private float hitDistance = 0.5f;
    [SerializeField] private float retreatTime = 1.5f;
    [Tooltip("Temps étourdi après avoir reçu un coup.")]
    [SerializeField] private float stunTime = 1f;

    [Header("Visuel (optionnel)")]
    [Tooltip("Les ailes : elles battent automatiquement (rotation autour de leur axe Z local).")]
    [SerializeField] private Transform[] wings;
    [SerializeField] private float flapSpeed = 14f;
    [SerializeField] private float flapAngle = 35f;

    protected override bool CollidesWithWalls => true;

    private State state = State.Idle;
    private float stateTimer;
    private Vector3 home;
    private Vector3 velocity;
    private Vector3 diveTarget;
    private float orbitAngle;
    private bool hitThisDive;

    protected override void Start()
    {
        base.Start();
        home = transform.position;
        orbitAngle = Random.Range(0f, 360f);
    }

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

        // Avance sans traverser les murs, et sans sortir de sa zone.
        transform.position = ClampToZone(MoveWithCollision(transform.position, velocity * dt, ref velocity));
        FaceMovement(dt);
        FlapWings();
    }

    // ------------------------------------------------------------------
    //  États
    // ------------------------------------------------------------------

    private void UpdateIdle()
    {
        // Flotte doucement autour de son point de départ.
        Vector3 bob = home + new Vector3(Mathf.Sin(Time.time * 0.7f), Mathf.Sin(Time.time * 1.3f) * 0.3f, Mathf.Cos(Time.time * 0.7f)) * 0.8f;
        Steer((bob - transform.position) * 1.5f, flySpeed * 0.5f);

        // Il voit le joueur (portée de vue, ligne de vue, même zone : voir Monster).
        if (HasTarget) Enter(State.Chase, Random.Range(timeBeforeAttack.x, timeBeforeAttack.y));
    }

    private void UpdateChase(float dt)
    {
        if (!HasTarget) { Enter(State.Idle, 0f); return; } // perdu de vue : il rentre chez lui

        // Tourne autour de la tête du joueur, un peu au-dessus.
        orbitAngle += orbitSpeed * dt;
        Vector3 offset = Quaternion.Euler(0f, orbitAngle, 0f) * Vector3.forward * orbitDistance + Vector3.up * orbitHeight;
        Steer((PlayerHead.position + offset - transform.position) * 2f, flySpeed);

        if (stateTimer <= 0f) Enter(State.Windup, windupTime);
    }

    private void UpdateWindup()
    {
        // Freine et tremble : le joueur voit qu'il va attaquer.
        velocity = Vector3.Lerp(velocity, Vector3.zero, 8f * Time.deltaTime);
        velocity += Random.insideUnitSphere * 0.6f;

        if (stateTimer <= 0f)
        {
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
        // Raté (arrivé au point visé, ou trop long) : il recule et recommencera.
        if (toTarget.magnitude < 0.2f || stateTimer <= 0f) Enter(State.Retreat, retreatTime);
    }

    private void UpdateRetreat()
    {
        // S'éloigne du joueur, vers le haut.
        if (PlayerHead != null)
        {
            Vector3 away = (transform.position - PlayerHead.position).normalized + Vector3.up * 0.5f;
            Steer(away * flySpeed, flySpeed);
        }
        if (stateTimer <= 0f) Enter(State.Chase, Random.Range(timeBeforeAttack.x, timeBeforeAttack.y));
    }

    protected override void OnHurt()
    {
        // Touché : étourdi, il recule (la poussée du coup est gérée par Monster).
        velocity = Vector3.zero;
        Enter(State.Retreat, stunTime);
    }

    // ------------------------------------------------------------------
    //  Utilitaires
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
        // Les mains comptent aussi (un monstre qui fonce sur la main accrochée).
        foreach (ClimbHand h in Player.GetComponentsInChildren<ClimbHand>())
            if (Vector3.Distance(transform.position, h.transform.position) < hitDistance * 0.7f) return true;
        return false;
    }

    /// <summary>Tourne doucement la vitesse vers "desired" (limitée à maxSpeed).</summary>
    private void Steer(Vector3 desired, float maxSpeed)
    {
        desired = Vector3.ClampMagnitude(desired, maxSpeed);
        velocity = Vector3.Lerp(velocity, desired, steering * Time.deltaTime);
    }

    private void FaceMovement(float dt)
    {
        // Regarde le joueur quand il tourne autour / prend son élan, sinon regarde où il va.
        Vector3 look = (state == State.Chase || state == State.Windup) && PlayerHead != null
            ? PlayerHead.position - transform.position
            : velocity;
        look.y *= 0.5f;
        if (look.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 6f * dt);
    }

    private void FlapWings()
    {
        if (wings == null) return;
        float speed = state == State.Dive ? flapSpeed * 0.3f : flapSpeed; // ailes repliées en piqué
        float angle = Mathf.Sin(Time.time * speed) * flapAngle;
        for (int i = 0; i < wings.Length; i++)
        {
            if (wings[i] == null) continue;
            float side = i % 2 == 0 ? 1f : -1f; // une aile sur deux en miroir
            wings[i].localRotation = Quaternion.Euler(0f, 0f, angle * side);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, viewRange);
    }
}
