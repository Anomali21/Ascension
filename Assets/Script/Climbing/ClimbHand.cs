using UnityEngine;

/// <summary>
/// UNE MAIN DU JOUEUR (à mettre sur LeftHandAnchor ET sur RightHandAnchor de l'OVRCameraRig).
///
/// Rôle :
///  1. Lire le bouton "grip" (gâchette du majeur) de la manette correspondante.
///  2. Chercher la prise (ClimbHold) la plus proche dans un petit rayon autour de la main.
///  3. Quand on serre le grip près d'une prise -> la main "s'accroche" et le prévient ClimbingLocomotion.
///  4. Quand on relâche -> la main se décroche.
///
/// L'idée clé : au moment où on attrape, on mémorise l'endroit EXACT de la prise où se trouvait
/// la main (le "point d'ancrage"). Ensuite, ClimbingLocomotion déplace tout le joueur pour que
/// la main reste collée à ce point. Si tu tires ta main vers le bas, le joueur monte !
/// </summary>
public class ClimbHand : MonoBehaviour
{
    public enum Side { Left, Right }

    [Header("Manette")]
    [Tooltip("Quelle manette correspond à cette main.")]
    [SerializeField] private Side side = Side.Left;

    [Tooltip("Le grip doit dépasser cette valeur (0 à 1) pour attraper.")]
    [SerializeField, Range(0.1f, 1f)] private float gripPressThreshold = 0.6f;

    [Tooltip("Le grip doit redescendre sous cette valeur pour lâcher. Plus bas que le seuil d'appui,\n" +
             "pour éviter que la main lâche/rattrape en boucle quand le doigt tremble (hystérésis).")]
    [SerializeField, Range(0f, 1f)] private float gripReleaseThreshold = 0.4f;

    [Header("Détection des prises")]
    [Tooltip("Rayon (en mètres) autour de la main dans lequel une prise peut être attrapée.")]
    [SerializeField] private float grabRadius = 0.1f;

    [Tooltip("Layers (calques) dans lesquels on cherche des prises. 'Everything' par défaut.")]
    [SerializeField] private LayerMask holdLayers = ~0;

    [Tooltip("Si coché : en gardant le grip serré, la main attrape AUTOMATIQUEMENT la première prise\n" +
             "qu'elle touche. Très pratique pour rattraper un rocher en plein saut !")]
    [SerializeField] private bool autoGrabWhileHeld = true;

    [Header("Retour haptique (vibration)")]
    [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.4f;
    [SerializeField] private float hapticDuration = 0.08f;

    [Header("Simulation (sans casque)")]
    [Tooltip("Si vrai, la main se comporte comme si le grip était serré.\n" +
             "Mis à jour automatiquement par DesktopClimbSimulator (clic souris),\n" +
             "ou à cocher à la main en Play mode pour tester.")]
    public bool simulatedGrip;

    [Tooltip("Le script qui déplace le joueur. Trouvé automatiquement dans les parents si vide.")]
    [SerializeField] private ClimbingLocomotion locomotion;

    // ---- État de la main ----
    private bool gripHeld;               // le grip est-il serré en ce moment ?
    private ClimbHold hoveredHold;       // la prise à portée de main (ou null)
    private ClimbHold grabbedHold;       // la prise tenue (ou null)
    private Vector3 anchorLocal;         // point d'ancrage, exprimé DANS le repère de la prise

    // Tableau réutilisé pour la détection (évite de créer des déchets mémoire à chaque frame).
    private readonly Collider[] overlapBuffer = new Collider[16];

    /// <summary>Main gauche ou droite.</summary>
    public Side HandSide => side;

    /// <summary>Vrai si la main est accrochée à une prise.</summary>
    public bool IsGrabbing => grabbedHold != null;

    /// <summary>
    /// Position actuelle (dans le monde) du point d'ancrage.
    /// On la recalcule depuis la prise : ça marche donc même si la prise bouge (plateforme mobile...).
    /// </summary>
    public Vector3 AnchorWorldPosition => grabbedHold.transform.TransformPoint(anchorLocal);

    private void Awake()
    {
        if (locomotion == null) locomotion = GetComponentInParent<ClimbingLocomotion>();
        if (locomotion == null) Debug.LogError($"[ClimbHand] Aucun ClimbingLocomotion trouvé dans les parents de {name}.", this);
    }

    private void Update()
    {
        bool wasHeld = gripHeld;
        gripHeld = ReadGrip(gripHeld);
        bool justPressed = gripHeld && !wasHeld;
        bool justReleased = !gripHeld && wasHeld;

        // Pas besoin de chercher une prise si on en tient déjà une.
        if (!IsGrabbing) SetHovered(FindClosestHold());

        if (justReleased && IsGrabbing)
        {
            Release();
        }
        else if (!IsGrabbing && hoveredHold != null && (justPressed || (gripHeld && autoGrabWhileHeld)))
        {
            Grab(hoveredHold);
        }
    }

    private void OnDisable()
    {
        // Si la main est désactivée (manette perdue...), on lâche proprement.
        if (IsGrabbing) Release();
        SetHovered(null);
    }

    // ------------------------------------------------------------------
    //  Attraper / lâcher
    // ------------------------------------------------------------------

    private void Grab(ClimbHold hold)
    {
        SetHovered(null);
        grabbedHold = hold;
        grabbedHold.AddGrab(+1);
        ReAnchor();
        Vibrate();
        locomotion?.OnHandGrab(this);
    }

    /// <summary>Lâche la prise (appelé quand on relâche le grip).</summary>
    public void Release()
    {
        if (!IsGrabbing) return;
        grabbedHold.AddGrab(-1);
        grabbedHold = null;
        locomotion?.OnHandRelease(this);
    }

    /// <summary>
    /// Mémorise la position actuelle de la main comme nouveau point d'ancrage.
    /// InverseTransformPoint convertit une position "monde" en position "locale" à la prise.
    /// </summary>
    public void ReAnchor()
    {
        if (IsGrabbing) anchorLocal = grabbedHold.transform.InverseTransformPoint(transform.position);
    }

    // ------------------------------------------------------------------
    //  Détection
    // ------------------------------------------------------------------

    /// <summary>Cherche la prise la plus proche dans la sphère de rayon grabRadius autour de la main.</summary>
    private ClimbHold FindClosestHold()
    {
        // QueryTriggerInteraction.Collide = on détecte aussi les colliders en mode "Is Trigger".
        int count = Physics.OverlapSphereNonAlloc(transform.position, grabRadius, overlapBuffer,
                                                  holdLayers, QueryTriggerInteraction.Collide);
        ClimbHold best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            // GetComponentInParent : le collider peut être sur un enfant du rocher.
            ClimbHold hold = overlapBuffer[i].GetComponentInParent<ClimbHold>();
            if (hold == null) continue;

            float d = Vector3.Distance(transform.position, overlapBuffer[i].ClosestPoint(transform.position));
            if (d < bestDistance) { bestDistance = d; best = hold; }
        }
        return best;
    }

    private void SetHovered(ClimbHold hold)
    {
        if (hold == hoveredHold) return;
        if (hoveredHold != null) hoveredHold.AddHover(-1);
        hoveredHold = hold;
        if (hoveredHold != null) hoveredHold.AddHover(+1);
    }

    // ------------------------------------------------------------------
    //  Manette Meta Quest (API OVRInput du Meta XR SDK)
    //  Remarque : l'API XR générique de Unity (InputDevices) ne voit pas les manettes
    //  dans ce projet, car le Meta XR SDK gère lui-même les manettes. On passe donc par OVRInput.
    // ------------------------------------------------------------------

    // LTouch / RTouch = manette Touch gauche / droite.
    private OVRInput.Controller Controller =>
        side == Side.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;

    private float vibrationEndTime = -1f; // moment où il faudra couper la vibration

    /// <summary>Renvoie vrai si le grip est considéré comme serré (avec hystérésis).</summary>
    private bool ReadGrip(bool currentlyHeld)
    {
        if (simulatedGrip) return true;
        // PrimaryHandTrigger = le grip (gâchette du majeur). Valeur entre 0 (relâché) et 1 (serré à fond).
        float value = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, Controller);
        // Déjà serré ? On attend qu'il descende sous le seuil bas. Sinon on attend qu'il dépasse le seuil haut.
        return currentlyHeld ? value > gripReleaseThreshold : value > gripPressThreshold;
    }

    private void Vibrate()
    {
        if (hapticAmplitude <= 0f) return;
        // La vibration continue tant qu'on ne l'arrête pas : on note quand l'arrêter (voir LateUpdate).
        OVRInput.SetControllerVibration(1f, hapticAmplitude, Controller);
        vibrationEndTime = Time.time + hapticDuration;
    }

    private void LateUpdate()
    {
        if (vibrationEndTime > 0f && Time.time >= vibrationEndTime)
        {
            OVRInput.SetControllerVibration(0f, 0f, Controller);
            vibrationEndTime = -1f;
        }
    }

    // Dessine la zone d'attrape dans la vue Scene (sphère jaune / verte si accrochée).
    private void OnDrawGizmos()
    {
        Gizmos.color = IsGrabbing ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}
