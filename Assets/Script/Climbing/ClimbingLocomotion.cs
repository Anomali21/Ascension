using UnityEngine;

///TOut ce qui est rapport avec le mouvement du joueurs, 


/// <summary>
/// DÉPLACEMENT DU JOUEUR EN ESCALADE (à mettre sur la racine du rig VR, ex : "OVRCameraRig").
///
/// Le joueur a 2 états :
///
///  1. ACCROCHÉ (au moins une main tient une prise)
///     -> On déplace tout le rig pour que la main reste collée à son point d'ancrage.
///        Main tirée vers le bas = corps qui monte. Pas de gravité.
///     -> Pendant ce temps on mesure la vitesse du corps (moyenne des dernières frames).
///
///  2. LIBRE (aucune main accrochée)
///     -> Gravité + la vitesse gardée au moment du lâcher = le MOMENTUM.
///        Tire fort vers le bas puis lâche : tu es projeté vers le haut,
///        et tu peux rattraper un autre rocher en vol.
///     -> Au sol : on peut marcher avec le stick gauche.
///
/// Le CharacterController (capsule) gère les collisions avec le sol et les murs.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ClimbingLocomotion : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("La caméra / tête du joueur (CenterEyeAnchor sur l'OVRCameraRig).")]
    [SerializeField] private Transform head;

    [Header("Momentum")]
    [Tooltip("Multiplie la vitesse au moment du lâcher. 1 = réaliste, >1 = plus 'jeu vidéo'.")]
    [SerializeField] private float launchMultiplier = 1.5f;

    [Tooltip("Vitesse maximum (m/s) qu'un lancer peut donner. Évite d'être envoyé dans l'espace.")]
    [SerializeField] private float maxLaunchSpeed = 5f;

    [Tooltip("Nombre de frames utilisées pour calculer la vitesse moyenne. Plus = plus lisse, moins réactif.")]
    [SerializeField, Range(1, 20)] private int velocitySamples = 6;

    [Header("Physique en l'air")]
    [SerializeField] private float gravity = -9.81f;
    [Tooltip("Vitesse de chute maximum (m/s).")]
    [SerializeField] private float maxFallSpeed = 30f;
    [Tooltip("Freinage horizontal au sol (plus grand = s'arrête plus vite après un atterrissage).")]
    [SerializeField] private float groundFriction = 8f;

    [Header("Balancier (quand on attrape une prise en mouvement)")]
    [Tooltip("Longueur de la 'corde' virtuelle entre la prise et le corps (m). Plus long = balancement plus lent.")]
    [SerializeField] private float ropeLength = 0.8f;
    [Tooltip("Raideur du bras. Grand = on s'arrête presque net en vertical, petit = gros rebond élastique.")]
    [SerializeField] private float ropeStiffness = 150f;
    [Tooltip("Amortit le rebond dans l'axe du bras (évite l'effet yo-yo).")]
    [SerializeField] private float ropeDamping = 12f;
    [Tooltip("Frottement général : plus grand = le balancement s'arrête plus vite.")]
    [SerializeField] private float swingDamping = 1.5f;

    [Header("Se hisser sur un rebord")]
    [Tooltip("Lâcher le dessus d'une surface plate avec la tête au-dessus = monter dessus.")]
    [SerializeField] private bool enableMantle = true;
    [Tooltip("De combien la tête doit dépasser la main (m) pour pouvoir se hisser.")]
    [SerializeField] private float mantleHeadClearance = 0.25f;
    [Tooltip("Distance (m) à laquelle on est posé sur la surface, après le point où était la main.")]
    [SerializeField] private float mantleForward = 0.4f;

    [Header("Marche au sol (stick gauche)")]
    [SerializeField] private bool enableStickWalk = true;
    [SerializeField] private float walkSpeed = 2f;

    [Header("Sécurité")]
    [Tooltip("Si le joueur tombe sous cette hauteur, il est replacé à sa position de départ.")]
    [SerializeField] private float respawnBelowY = -20f;

    [Tooltip("Checkpoints : si le joueur RETOMBE AU SOL plus de X mètres sous son dernier checkpoint,\n" +
             "il y est replacé (évite de tout regrimper après une grosse chute).")]
    [SerializeField] private float respawnFallDistance = 8f;

    // ---- État ----
    private CharacterController controller;
    private PlayerHealth health;
    private ClimbHand[] hands;          // les 2 mains (trouvées automatiquement dans les enfants)
    private ClimbHand activeHand;       // la main qui "porte" le joueur (la dernière qui a attrapé)
    private Vector3 velocity;           // vitesse actuelle quand on est libre
    private Vector3 startPosition;

    // Balancier : position/vitesse d'un point virtuel accroché à la prise (relatif à la prise).
    private Vector3 swingPos;
    private Vector3 swingVelocity;
    private Vector3 swingOffset;        // décalage actuel du corps par rapport à "main sur la prise"

    // Historique des vitesses pendant l'escalade (tableau "circulaire").
    private Vector3[] samples;
    private int sampleIndex, sampleCount;

    // Sol : dernier moment où on a touché le sol, et tolérance (secondes).
    private float lastGroundedTime = float.NegativeInfinity;
    private const float groundedGraceTime = 0.12f;

    // Chute ralentie (jet).
    private float slowFallTimer, slowFallSpeed, slowFallBrake;

    /// <summary>Vrai si le joueur est accroché à une prise.</summary>
    public bool IsClimbing => activeHand != null;

    /// <summary>Vitesse actuelle (pratique pour du debug / de l'UI).</summary>
    public Vector3 Velocity => velocity;

    /// <summary>
    /// Vrai si le joueur est debout sur le sol (et pas accroché).
    /// controller.isGrounded "clignote" d'une frame à l'autre quand on est debout : on garde donc
    /// une petite tolérance (groundedGraceTime) après le dernier contact avec le sol.
    /// </summary>
    public bool IsGrounded => !IsClimbing && Time.time - lastGroundedTime <= groundedGraceTime;

    /// <summary>
    /// Remplace la vitesse du joueur (ex : saut). Ne fait rien s'il est accroché :
    /// dans ce cas ce sont les mains qui le tiennent.
    /// </summary>
    public void SetVelocity(Vector3 newVelocity)
    {
        if (IsClimbing) return;
        velocity = newVelocity;
        // On décolle : on n'est plus "au sol", même pendant la petite tolérance.
        if (newVelocity.y > 0f) lastGroundedTime = float.NegativeInfinity;
    }

    /// <summary>Ajoute une poussée à la vitesse (ex : coup de monstre). Ignoré si le joueur est accroché.</summary>
    public void AddImpulse(Vector3 impulse)
    {
        if (!IsClimbing) velocity += impulse;
    }

    /// <summary>
    /// Chute ralentie pendant "duration" secondes (ex : le jet) : la vitesse de chute est freinée
    /// (de "brake" m/s par seconde) jusqu'à ne plus dépasser "maxFallSpeed".
    /// </summary>
    public void StartSlowFall(float duration, float maxFallSpeed, float brake)
    {
        slowFallTimer = duration;
        slowFallSpeed = Mathf.Abs(maxFallSpeed);
        slowFallBrake = brake;
    }

    /// <summary>Vrai pendant une chute ralentie.</summary>
    public bool IsSlowFalling => slowFallTimer > 0f;

    /// <summary>La main qui porte le joueur (null si personne n'est accroché).</summary>
    public ClimbHand ActiveHand => activeHand;

    /// <summary>Nombre de mains accrochées en ce moment (0, 1 ou 2).</summary>
    public int GrabbingHandCount
    {
        get { int n = 0; foreach (ClimbHand h in hands) if (h.IsGrabbing) n++; return n; }
    }

    /// <summary>Déplacement clavier (ZQSD) envoyé par DesktopClimbSimulator en mode PC.</summary>
    public Vector2 DesktopMoveInput { get; set; }

    private PlayerInventory inventory; // son menu de main gauche utilise le stick gauche

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<PlayerHealth>();
        inventory = GetComponent<PlayerInventory>();
        hands = GetComponentsInChildren<ClimbHand>(true);
        samples = new Vector3[velocitySamples];
        startPosition = transform.position;
    }

    // LateUpdate s'exécute APRÈS tous les Update : les mains ont déjà lu leurs manettes,
    // et le rig VR a déjà mis à jour la position des mains et de la tête.
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // jeu en pause

        FollowHead();
        if (slowFallTimer > 0f) slowFallTimer -= dt; // le jet s'use même si on s'accroche entre-temps

        // La prise tenue a disparu entre-temps (barre rappelée, objet détruit...) : on la lâche.
        if (IsClimbing && !activeHand.GrabTargetValid) activeHand.Release();

        if (IsClimbing) ClimbingMovement(dt);
        else FreeMovement(dt);

        if (transform.position.y < respawnBelowY) Respawn();
        else if (IsGrounded && transform.position.y < startPosition.y - respawnFallDistance) Respawn();
    }

    /// <summary>Nouveau point de réapparition (appelé par un Checkpoint).</summary>
    public void SetRespawnPoint(Vector3 position) => startPosition = position;

    /// <summary>Point de réapparition actuel.</summary>
    public Vector3 RespawnPoint => startPosition;

    // ------------------------------------------------------------------
    //  État 1 : accroché
    // ------------------------------------------------------------------

    private void ClimbingMovement(float dt)
    {
        // Le balancier calcule de combien le corps doit être décalé par rapport à la prise.
        swingOffset = UpdateSwing(dt);

        // De combien faut-il bouger le corps pour que la main arrive à "prise + décalage du balancier" ?
        Vector3 offset = activeHand.AnchorWorldPosition + swingOffset - activeHand.transform.position;

        Vector3 before = transform.position;
        controller.Move(offset);  // Move respecte les collisions (on ne traverse pas les murs).

        // Vitesse réelle de cette frame = distance parcourue / temps.
        AddVelocitySample((transform.position - before) / dt);
    }

    private void AddVelocitySample(Vector3 v)
    {
        samples[sampleIndex] = v;
        sampleIndex = (sampleIndex + 1) % samples.Length;
        sampleCount = Mathf.Min(sampleCount + 1, samples.Length);
    }

    private Vector3 AverageVelocity()
    {
        if (sampleCount == 0) return Vector3.zero;
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < sampleCount; i++) sum += samples[i];
        return sum / sampleCount;
    }

    // ------------------------------------------------------------------
    //  État 2 : libre (en l'air ou au sol)
    // ------------------------------------------------------------------

    private void FreeMovement(float dt)
    {
        // Gravité (avec une limite de vitesse de chute).
        velocity.y = Mathf.Max(velocity.y + gravity * dt, -maxFallSpeed);

        // Chute ralentie (jet) : on freine progressivement jusqu'à la vitesse de chute permise.
        if (slowFallTimer > 0f && velocity.y < -slowFallSpeed)
            velocity.y = Mathf.MoveTowards(velocity.y, -slowFallSpeed, slowFallBrake * dt);

        bool dead = health != null && health.IsDead; // mort : on ne marche pas (Z/S servent au menu)
        Vector3 walk = enableStickWalk && IsGrounded && !dead ? StickWalkVelocity() : Vector3.zero;

        CollisionFlags hit = controller.Move((velocity + walk) * dt);

        // Touché le sol : on arrête la chute et on freine le glissement horizontal.
        if ((hit & CollisionFlags.Below) != 0)
        {
            lastGroundedTime = Time.time;
            velocity.y = -1f; // petite valeur négative pour rester "collé" au sol
            float keep = Mathf.Exp(-groundFriction * dt); // freinage indépendant du framerate
            velocity.x *= keep;
            velocity.z *= keep;
        }
        // Touché un plafond : on arrête de monter.
        if ((hit & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
    }

    private Vector3 StickWalkVelocity()
    {
        // Stick gauche de la manette (Touch / Touch Pro). Vaut (0,0) si on joue avec les mains.
        Vector2 stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.LTouch);
        if (inventory != null && inventory.BlocksLeftStick) stick = Vector2.zero; // on choisit un objet
        // Mode PC : le clavier remplace le stick s'il est plus "poussé".
        if (DesktopMoveInput.sqrMagnitude > stick.sqrMagnitude) stick = Vector2.ClampMagnitude(DesktopMoveInput, 1f);
        if (stick == Vector2.zero) return Vector3.zero;

        // "Avant" = la direction du regard, mise à plat (on ne veut pas marcher dans le sol).
        Transform reference = head != null ? head : transform;
        Vector3 forward = Vector3.ProjectOnPlane(reference.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        return (forward * stick.y + right * stick.x) * walkSpeed;
    }

    // ------------------------------------------------------------------
    //  Événements envoyés par les mains (ClimbHand)
    // ------------------------------------------------------------------

    public void OnHandGrab(ClimbHand hand)
    {
        // La dernière main qui attrape devient la main "active".
        // Si on était en l'air, la vitesse de chute devient la vitesse de départ du balancier.
        // (Si une main tenait déjà, on garde la vitesse du balancier en cours.)
        // En chute (aucune main ne tient) : on refuse une prise trop basse par rapport à la tête.
        bool falling = activeHand == null && velocity.y < -3f;
        bool holdTooLow = head != null && hand.transform.position.y < head.position.y - 0.2f;
        if (falling && holdTooLow)
        {
            hand.Release();
            return;
        }

        if (activeHand == null) swingVelocity = velocity;
        activeHand = hand;
        //velocity = Vector3.zero; //Utilisée avant pour stoper entièremement plutot que mettre un effets de balancier
        sampleCount = 0;
        ResetSwingPosition();
    }

    /// <summary>
    /// Le balancier repart de sa position de repos (sous la nouvelle prise), en gardant sa vitesse.
    /// À appeler à chaque changement de prise : la nouvelle ancre est posée là où est la main,
    /// donc le décalage accumulé avec l'ancienne prise n'a plus de sens.
    /// </summary>
    private void ResetSwingPosition()
    {
        swingPos = SwingRestPos;
        swingOffset = Vector3.zero;
    }

    // Position de repos : pile sous la prise, corde à peine étirée par le poids du joueur.
    private Vector3 SwingRestPos => Vector3.down * (ropeLength + Mathf.Abs(gravity) / ropeStiffness);

    /// <summary>
    /// Simule un pendule élastique accroché à la prise et renvoie le décalage du corps
    /// par rapport à la position "main pile sur la prise".
    /// </summary>
    private Vector3 UpdateSwing(float dt)
    {
        // crée le vecteur de direction
        swingVelocity += Vector3.up * gravity * dt;

        // bras qui permets de weing
        float length = swingPos.magnitude;
        if (length > 0.0001f)
        {
            Vector3 dir = swingPos / length;                       // direction prise -> corps
            float stretch = length - ropeLength;                   // de combien la corde est étirée
            float radialSpeed = Vector3.Dot(swingVelocity, dir);   // vitesse dans l'axe de la corde
            swingVelocity += dir * (-ropeStiffness * stretch - ropeDamping * radialSpeed) * dt;
        }

        // balancier pour amortir
        swingVelocity *= Mathf.Exp(-swingDamping * dt);

        // next step
        swingPos += swingVelocity * dt;
        return swingPos - SwingRestPos;
    }

    public void OnHandRelease(ClimbHand hand)
    {
        if (hand != activeHand) return; // l'autre main lâche : rien ne change

        // L'autre main tient-elle encore quelque chose ? Si oui, elle prend le relais.
        foreach (ClimbHand other in hands)
        {
            if (other != hand && other.IsGrabbing)
            {
                activeHand = other;
                other.ReAnchor(); // nouveau point d'ancrage = position actuelle, pour éviter un "saut"
                ResetSwingPosition(); // le balancier continue, mais autour de la nouvelle prise
                return;
            }
        }

        activeHand = null;

        // Lâché le dessus d'un rebord avec la tête au-dessus : on monte dessus.
        if (TryMantle(hand)) return;

        // Plus aucune main : LANCER ! On garde la vitesse moyenne, amplifiée et limitée.
        velocity = Vector3.ClampMagnitude(AverageVelocity() * launchMultiplier, maxLaunchSpeed);
    }

    /// <summary>
    /// SE HISSER SUR UN REBORD : la capsule du corps reste toujours sous la main, donc sans aide on ne
    /// passerait jamais par-dessus une arête. Si on lâche le dessus d'une surface plate alors que la tête
    /// est plus haute que la main, on pose le joueur DEBOUT sur la surface (s'il y a la place).
    /// </summary>
    private bool TryMantle(ClimbHand hand)
    {
        if (!enableMantle || !hand.LastReleaseWasFlatSurface || head == null) return false;

        Vector3 anchor = hand.LastAnchorWorldPosition;
        if (head.position.y < anchor.y + mantleHeadClearance) return false; // pas assez hissé
        if (anchor.y < transform.position.y + controller.stepOffset) return false; // c'est le sol sous nos pieds

        // On avance un peu sur la surface, dans la direction "corps -> main".
        Vector3 inward = anchor - head.position;
        inward.y = 0f;
        if (inward.sqrMagnitude < 0.0001f) inward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        Vector3 feet = anchor + inward.normalized * mantleForward + Vector3.up * 0.02f;

        // Y a-t-il la place pour le corps à cet endroit ? (on coupe notre capsule le temps du test)
        float radius = controller.radius;
        float height = Mathf.Max(controller.height, radius * 2f);
        controller.enabled = false;
        bool blocked = Physics.CheckCapsule(feet + Vector3.up * (radius + 0.05f), feet + Vector3.up * (height - radius),
                                            radius, ~0, QueryTriggerInteraction.Ignore);
        if (!blocked)
        {
            // Le bas de la capsule est décalé du pivot du rig (en VR, le joueur bouge dans sa pièce).
            Vector3 capsuleOffset = transform.TransformVector(new Vector3(controller.center.x, 0f, controller.center.z));
            transform.position = feet - capsuleOffset;
            velocity = Vector3.zero;
            lastGroundedTime = Time.time;
        }
        controller.enabled = true;
        return !blocked;
    }

    // ------------------------------------------------------------------
    //  Utilitaires
    // ------------------------------------------------------------------

    /// <summary>
    /// En VR le joueur peut se déplacer physiquement dans sa pièce : on place la capsule
    /// sous sa tête, et on adapte sa hauteur à la taille du joueur.
    /// </summary>
    private void FollowHead()
    {
        if (head == null) return;
        Vector3 local = transform.InverseTransformPoint(head.position);
        controller.height = Mathf.Clamp(local.y, controller.radius * 2f, 2.5f);
        controller.center = new Vector3(local.x, controller.height / 2f + controller.skinWidth, local.z);
    }

    /// <summary>Replace le joueur au point de départ (après une chute dans le vide).</summary>
    public void Respawn()
    {
        foreach (ClimbHand h in hands) { h.Release(); h.Stamina?.Refill(); }
        activeHand = null;
        velocity = Vector3.zero;
        // On ne peut pas "téléporter" un CharacterController actif : on le coupe le temps du déplacement.
        controller.enabled = false;
        transform.position = startPosition;
        controller.enabled = true;
        lastGroundedTime = float.NegativeInfinity;
    }
}
