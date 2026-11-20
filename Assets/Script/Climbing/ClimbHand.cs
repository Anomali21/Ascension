using UnityEngine;
using UnityEngine.XR;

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
/// 
/// 
/// Les tooltip permettent d'afficher une explication lorsqu'on passe la souris sur la variable dans unity
/// Les headers permettent d'en faire des catégoris dans unity
/// Serialize field permets de rendre la variable visible dans unity sans qu'elle soit publique 
/// 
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

    [Header("Debug")]
    [Tooltip("Coche cette case en Play mode pour simuler le grip sans casque.")]
    public bool debugGrip;

    [Tooltip("Le script qui déplace le joueur. Trouvé automatiquement dans les parents si vide.")]
    [SerializeField] private ClimbingLocomotion locomotion;

    // ---- État de la main ----
    private bool gripHeld;               // grip actuellement serré (avec hystérésis)
    private ClimbHold hoveredHold;       // la prise est à portée de main (ou null)
    private ClimbHold grabbedHold;       // la prise tenue (ou null)
    private Vector3 anchorLocal;         // point d'ancrage, exprimé DANS le repère de la prise

    // Tableau pour la détection.
    private readonly Collider[] overlapBuffer = new Collider[16];

    /// <summary>Vrai si la main est accrochée à une prise.</summary>
    public bool IsGrabbing => grabbedHold != null;

    /// <summary>
    /// Position actuelle (dans le monde) du point d'ancrage.
    /// On la recalcule depuis la prise : ça marche donc même si la prise bouge (plateforme mobile...).
    /// </summary>
    public Vector3 AnchorWorldPosition => grabbedHold.transform.TransformPoint(anchorLocal);

    private void Awake()
    {
        ///on va chercher le script s'il n'est pas attaché à l'objets unity
        if (locomotion == null) locomotion = GetComponentInParent<ClimbingLocomotion>();
        //erreur si le script n'est pas trouvé dans les parents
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
    //  Manette (API XR native de Unity : marche avec OpenXR / Meta Quest)
    // ------------------------------------------------------------------

    private InputDevice Device =>
        InputDevices.GetDeviceAtXRNode(side == Side.Left ? XRNode.LeftHand : XRNode.RightHand);

    /// <summary>Renvoie vrai si le grip est considéré comme serré (avec hystérésis).</summary>
    private bool ReadGrip(bool currentlyHeld)
    {
        if (debugGrip) return true;
        if (!Device.TryGetFeatureValue(CommonUsages.grip, out float value)) return false;
        // évite de relacher trop vite si le doigts tremble
        return currentlyHeld ? value > gripReleaseThreshold : value > gripPressThreshold;
    }

    private void Vibrate()
    {
        if (hapticAmplitude > 0f) Device.SendHapticImpulse(0u, hapticAmplitude, hapticDuration);
    }

    // Dessine la zone d'attrape dans la vue Scene (sphère jaune / verte si accrochée).
    private void OnDrawGizmos()
    {
        ///if is grabbing --> green else yellor
        Gizmos.color = IsGrabbing ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}
