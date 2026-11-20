using UnityEngine;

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

    [Header("Momentum (le lancer)")]
    [Tooltip("Multiplie la vitesse au moment du lâcher. 1 = réaliste, >1 = plus 'jeu vidéo'.")]
    [SerializeField] private float launchMultiplier = 1.5f;

    [Tooltip("Vitesse maximum (m/s) qu'un lancer peut donner. Évite d'être envoyé dans l'espace.")]
    [SerializeField] private float maxLaunchSpeed = 12f;

    [Tooltip("Nombre de frames utilisées pour calculer la vitesse moyenne. Plus = plus lisse, moins réactif.")]
    [SerializeField, Range(1, 20)] private int velocitySamples = 6;

    [Header("Physique en l'air")]
    [SerializeField] private float gravity = -9.81f;
    [Tooltip("Vitesse de chute maximum (m/s).")]
    [SerializeField] private float maxFallSpeed = 30f;
    [Tooltip("Freinage horizontal au sol (plus grand = s'arrête plus vite après un atterrissage).")]
    [SerializeField] private float groundFriction = 8f;

    [Header("Marche au sol (stick gauche en VR, ZQSD sur PC)")]
    [SerializeField] private bool enableStickWalk = true;
    [SerializeField] private float walkSpeed = 2f;

    [Header("Sécurité")]
    [Tooltip("Si le joueur tombe sous cette hauteur, il est replacé à sa position de départ.")]
    [SerializeField] private float respawnBelowY = -20f;

    // ---- État ----
    private CharacterController controller;
    private ClimbHand[] hands;          // les 2 mains (trouvées automatiquement dans les enfants)
    private ClimbHand activeHand;       // la main qui "porte" le joueur (la dernière qui a attrapé)
    private Vector3 velocity;           // vitesse actuelle quand on est libre
    private Vector3 startPosition;

    // Historique des vitesses pendant l'escalade (tableau "circulaire").
    private Vector3[] samples;
    private int sampleIndex, sampleCount;

    /// <summary>Vrai si le joueur est accroché à une prise.</summary>
    public bool IsClimbing => activeHand != null;

    /// <summary>La main qui porte le joueur en ce moment (null si aucune main ne tient de prise).</summary>
    public ClimbHand ActiveHand => activeHand;

    /// <summary>
    /// Déplacement demandé par une autre source que la manette VR (ex : ZQSD sur PC).
    /// x = gauche/droite, y = avant/arrière, entre -1 et 1. Rempli par DesktopClimbSimulator.
    /// </summary>
    public Vector2 DesktopMoveInput { get; set; }

    /// <summary>Vitesse actuelle (pratique pour du debug / de l'UI).</summary>
    public Vector3 Velocity => velocity;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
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

        if (IsClimbing) ClimbingMovement(dt);
        else            FreeMovement(dt);

        if (transform.position.y < respawnBelowY) Respawn();
    }

    // ------------------------------------------------------------------
    //  État 1 : accroché
    // ------------------------------------------------------------------

    private void ClimbingMovement(float dt)
    {
        // De combien faut-il bouger le corps pour que la main revienne sur son point d'ancrage ?
        Vector3 offset = activeHand.AnchorWorldPosition - activeHand.transform.position;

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

        Vector3 walk = enableStickWalk && controller.isGrounded ? StickWalkVelocity() : Vector3.zero;

        CollisionFlags hit = controller.Move((velocity + walk) * dt);

        // Touché le sol : on arrête la chute et on freine le glissement horizontal.
        if ((hit & CollisionFlags.Below) != 0)
        {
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
        // On part de l'input PC (clavier), et on prend le stick VR à la place s'il est plus poussé.
        Vector2 stick = Vector2.ClampMagnitude(DesktopMoveInput, 1f);
        // Stick de la manette gauche (API OVRInput du Meta XR SDK).
        Vector2 vrStick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.LTouch);
        if (vrStick.sqrMagnitude > stick.sqrMagnitude) stick = vrStick;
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
        activeHand = hand;
        velocity = Vector3.zero;  // on s'arrête net en attrapant
        sampleCount = 0;          // on repart d'un historique de vitesse vide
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
                return;
            }
        }

        // Plus aucune main : LANCER ! On garde la vitesse moyenne, amplifiée et limitée.
        activeHand = null;
        velocity = Vector3.ClampMagnitude(AverageVelocity() * launchMultiplier, maxLaunchSpeed);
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
        foreach (ClimbHand h in hands) h.Release();
        activeHand = null;
        velocity = Vector3.zero;
        // On ne peut pas "téléporter" un CharacterController actif : on le coupe le temps du déplacement.
        controller.enabled = false;
        transform.position = startPosition;
        controller.enabled = true;
    }
}
