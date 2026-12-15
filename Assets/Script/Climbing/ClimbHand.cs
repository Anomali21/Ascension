using UnityEngine;

/// <summary>
/// UNE MAIN DU JOUEUR (à mettre sur LeftHandAnchor ET sur RightHandAnchor de l'OVRCameraRig).
///
/// Rôle :
///  1. Lire le "grip" : gâchette du majeur sur les manettes (Touch / Touch Pro),
///     ou PINCEMENT pouce + index quand on joue avec les mains (hand tracking du Quest Pro).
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

    [Header("Mains (hand tracking)")]
    [Tooltip("Le OVRHand de cette main (prefab OVRHandPrefab / building block Hand Tracking).\n" +
             "Cherché automatiquement dans les enfants si vide. Sans lui, on lit le pincement via OVRInput.")]
    [SerializeField] private OVRHand ovrHand;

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

    /// <summary>Grip piloté par un autre script (ex : DesktopClimbSimulator en mode PC).</summary>
    [HideInInspector] public bool simulatedGrip;

    /// <summary>Si vrai, la main ne peut rien attraper (ex : joueur mort).</summary>
    [HideInInspector] public bool GrabBlocked;

    [Tooltip("Le script qui déplace le joueur. Trouvé automatiquement dans les parents si vide.")]
    [SerializeField] private ClimbingLocomotion locomotion;

    // Endurance de cette main (ajoutée automatiquement si elle manque).
    private HandStamina stamina;

    [Header("Surfaces plates (rebords, sols, dessus de rochers)")]
    [Tooltip("Si coché : on peut aussi s'accrocher à n'importe quelle surface assez plate (sans ClimbHold).")]
    [SerializeField] private bool allowFlatSurfaceGrab = true;

    [Tooltip("Pente maximum (en degrés) pour qu'une surface compte comme 'plate'. 0 = parfaitement horizontale.")]
    [SerializeField, Range(0f, 89f)] private float maxFlatSurfaceAngle = 35f;

    [Tooltip("Fatigue des mains sur une surface plate (1 = comme une prise, 0.35 = on s'y repose bien).")]
    [SerializeField] private float flatSurfaceDrainMultiplier = 0.35f;

    // ---- État de la main ----
    private bool gripHeld;               // grip actuellement serré (avec hystérésis)
    private bool pickupLock;             // vrai si ce grip a servi à ramasser un objet
    private PlayerInventory inventory;   // used to know whether this hand holds an item

    // Ce qu'on peut attraper (survolé) : une prise ClimbHold OU une surface plate.
    private ClimbHold hoveredHold;
    private Collider hoveredSurface;

    // Ce qu'on tient. "grabbedTransform" est l'objet qui porte le point d'ancrage
    // (la prise, ou l'objet de la surface plate). grabbedHold est null pour une surface plate.
    private bool isGrabbing;
    private ClimbHold grabbedHold;
    private Transform grabbedTransform;
    private float grabbedDrainMultiplier = 1f;
    private Vector3 anchorLocal;         // point d'ancrage, exprimé DANS le repère de l'objet tenu

    // Tableau pour la détection.
    private readonly Collider[] overlapBuffer = new Collider[16];

    /// <summary>Vrai si la main est accrochée (prise ou surface plate).</summary>
    public bool IsGrabbing => isGrabbing;

    /// <summary>True when the inventory has an item equipped in this hand (such a hand cannot grab holds).</summary>
    public bool HoldsItem => inventory != null && inventory.ItemIn(this) != null;

    /// <summary>Vrai si la dernière chose lâchée était une surface plate (pas une prise).</summary>
    public bool LastReleaseWasFlatSurface { get; private set; }

    /// <summary>Point d'ancrage au moment du dernier lâcher.</summary>
    public Vector3 LastAnchorWorldPosition { get; private set; }

    /// <summary>Main gauche ou droite.</summary>
    public Side HandSide => side;

    /// <summary>Vrai si quelque chose est à portée de main (pas encore attrapé).</summary>
    public bool HasHoverTarget => hoveredHold != null || hoveredSurface != null;

    /// <summary>L'endurance de cette main.</summary>
    public HandStamina Stamina => stamina;

    /// <summary>
    /// Vrai si l'objet tenu existe toujours et est encore attrapable
    /// (faux si la prise a été détruite / désactivée, ex : barre rappelée).
    /// </summary>
    public bool GrabTargetValid =>
        isGrabbing && grabbedTransform != null && (grabbedHold == null || grabbedHold.isActiveAndEnabled);

    /// <summary>
    /// Position actuelle (dans le monde) du point d'ancrage.
    /// On la recalcule depuis l'objet tenu : ça marche donc même s'il bouge (plateforme mobile...).
    /// </summary>
    public Vector3 AnchorWorldPosition => grabbedTransform != null ? grabbedTransform.TransformPoint(anchorLocal) : transform.position;

    private void Awake()
    {
        ///on va chercher le script s'il n'est pas attaché à l'objets unity
        if (locomotion == null) locomotion = GetComponentInParent<ClimbingLocomotion>();
        //erreur si le script n'est pas trouvé dans les parents
        if (locomotion == null) Debug.LogError($"[ClimbHand] Aucun ClimbingLocomotion trouvé dans les parents de {name}.", this);

        if (ovrHand == null) ovrHand = GetComponentInChildren<OVRHand>(true);

        stamina = GetComponent<HandStamina>();
        if (stamina == null) stamina = gameObject.AddComponent<HandStamina>();

        // Hand model (replaces the stamina sphere) and inventory lookup for the "empty hand to climb" rule.
        if (GetComponent<HandVisual>() == null) gameObject.AddComponent<HandVisual>();
        inventory = GetComponentInParent<PlayerInventory>();
    }

    private void Update()
    {
        // Arrête la vibration une fois sa durée écoulée.
        if (hapticStopTime > 0f && Time.time >= hapticStopTime)
        {
            OVRInput.SetControllerVibration(0f, 0f, TouchController);
            hapticStopTime = 0f;
        }

        bool wasHeld = gripHeld;
        gripHeld = ReadGrip(gripHeld);
        bool justPressed = gripHeld && !wasHeld;
        bool justReleased = !gripHeld && wasHeld;

        // Ramassage : grip serré près d'un objet au sol -> on le prend (et on n'attrape rien d'autre
        // tant que le grip reste serré, sinon la main s'accrocherait aussi au sol).
        if (!gripHeld) pickupLock = false;
        if (justPressed && !IsGrabbing && !GrabBlocked && ItemPickup.TryPickupWith(this)) { pickupLock = true; Vibrate(); }

        // Pas besoin de chercher une prise si on en tient déjà une.
        // A hand holding an item cannot grab holds or surfaces: no hover either, so nothing is highlighted.
        if (!IsGrabbing) { if (HoldsItem) SetHovered(null, null); else FindTarget(); }

        if (IsGrabbing && (justReleased || stamina.IsExhausted || !GrabTargetValid))
        {
            // On lâche : grip relâché, main épuisée, ou prise disparue.
            Release();
        }
        else if (!IsGrabbing && HasHoverTarget && stamina.CanGrab && !GrabBlocked && !pickupLock
                 && (justPressed || (gripHeld && autoGrabWhileHeld)))
        {
            GrabHovered();
        }

        // Endurance : baisse si on tient une prise, remonte sinon.
        bool bothHands = locomotion != null && locomotion.GrabbingHandCount >= 2;
        stamina.Tick(Time.deltaTime, IsGrabbing, bothHands, IsGrabbing ? grabbedDrainMultiplier : 1f);
    }

    private void OnDisable()
    {
        // Si la main est désactivée (manette perdue...), on lâche proprement.
        if (IsGrabbing) Release();
        SetHovered(null, null);
    }

    // ------------------------------------------------------------------
    //  Attraper / lâcher
    // ------------------------------------------------------------------

    private void GrabHovered()
    {
        ClimbHold hold = hoveredHold;
        Collider surface = hoveredSurface;
        SetHovered(null, null);

        isGrabbing = true;
        grabbedHold = hold;
        if (hold != null)
        {
            grabbedTransform = hold.transform;
            grabbedDrainMultiplier = hold.StaminaDrainMultiplier;
            hold.AddGrab(+1);
        }
        else
        {
            grabbedTransform = surface.transform;
            grabbedDrainMultiplier = flatSurfaceDrainMultiplier;
        }

        ReAnchor();
        Vibrate();
        locomotion?.OnHandGrab(this);
    }

    /// <summary>Lâche la prise (grip relâché, main épuisée, prise disparue...).</summary>
    public void Release()
    {
        if (!IsGrabbing) return;

        // On retient ce qu'on tenait (sert à "se hisser" sur un rebord en lâchant, voir ClimbingLocomotion).
        LastReleaseWasFlatSurface = grabbedHold == null && grabbedTransform != null;
        LastAnchorWorldPosition = AnchorWorldPosition;

        if (grabbedHold != null) grabbedHold.AddGrab(-1); // "!= null" : la prise a peut-être été détruite
        isGrabbing = false;
        grabbedHold = null;
        grabbedTransform = null;
        locomotion?.OnHandRelease(this);
    }

    /// <summary>
    /// Mémorise la position actuelle de la main comme nouveau point d'ancrage.
    /// InverseTransformPoint convertit une position "monde" en position "locale" à l'objet tenu.
    /// </summary>
    public void ReAnchor()
    {
        if (IsGrabbing && grabbedTransform != null)
            anchorLocal = grabbedTransform.InverseTransformPoint(transform.position);
    }

    // ------------------------------------------------------------------
    //  Détection
    // ------------------------------------------------------------------

    /// <summary>
    /// Cherche ce que la main peut attraper dans la sphère de rayon grabRadius.
    /// Priorité aux vraies prises (ClimbHold) ; sinon, une surface assez plate.
    /// </summary>
    private void FindTarget()
    {
        Vector3 p = transform.position;
        // QueryTriggerInteraction.Collide = on détecte aussi les colliders en mode "Is Trigger".
        int count = Physics.OverlapSphereNonAlloc(p, grabRadius, overlapBuffer, holdLayers, QueryTriggerInteraction.Collide);

        ClimbHold bestHold = null;
        Collider bestSurface = null;
        float bestHoldDist = float.MaxValue, bestSurfaceDist = float.MaxValue;
        float minUp = Mathf.Cos(maxFlatSurfaceAngle * Mathf.Deg2Rad);

        for (int i = 0; i < count; i++)
        {
            Collider col = overlapBuffer[i];

            // 1. Une vraie prise ? (GetComponentInParent : le collider peut être sur un enfant du rocher.)
            ClimbHold hold = col.GetComponentInParent<ClimbHold>();
            if (hold != null)
            {
                if (!hold.isActiveAndEnabled) continue;
                float d = Vector3.Distance(p, SafeClosestPoint(col, p));
                if (d < bestHoldDist) { bestHoldDist = d; bestHold = hold; }
                continue;
            }

            // 2. Sinon : une surface plate ?
            if (!allowFlatSurfaceGrab || col.isTrigger) continue;
            if (locomotion != null && col.transform.IsChildOf(locomotion.transform)) continue; // notre propre corps
            if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue; // objet physique qui bouge

            // On tire un petit rayon vers le BAS juste au-dessus de la main : s'il touche le dessus de
            // ce collider et que la surface regarde vers le haut (normale proche de Vector3.up), c'est plat.
            // (Un plafond n'est jamais touché : le rayon partirait de l'intérieur de l'objet.)
            var ray = new Ray(p + Vector3.up * grabRadius, Vector3.down);
            if (col.Raycast(ray, out RaycastHit hit, grabRadius * 2f + 0.05f) && hit.normal.y >= minUp)
            {
                float d = Mathf.Abs(hit.point.y - p.y);
                if (d < bestSurfaceDist) { bestSurfaceDist = d; bestSurface = col; }
            }
        }

        if (bestHold != null) SetHovered(bestHold, null);
        else SetHovered(null, bestSurface);
    }

    /// <summary>ClosestPoint ne marche pas sur un MeshCollider non convexe : on utilise alors sa boîte englobante.</summary>
    private static Vector3 SafeClosestPoint(Collider col, Vector3 p)
    {
        if (col is MeshCollider mc && !mc.convex) return col.bounds.ClosestPoint(p);
        return col.ClosestPoint(p);
    }

    private void SetHovered(ClimbHold hold, Collider surface)
    {
        hoveredSurface = surface;
        if (hold == hoveredHold) return;
        if (hoveredHold != null) hoveredHold.AddHover(-1);
        hoveredHold = hold;
        if (hoveredHold != null) hoveredHold.AddHover(+1);
    }

    // ------------------------------------------------------------------
    //  Entrées Meta (OVRInput) : manettes Touch / Touch Pro ET mains (hand tracking)
    // ------------------------------------------------------------------

    private float hapticStopTime;

    // LTouch/RTouch = manettes, LHand/RHand = mains suivies par les caméras du casque.
    private OVRInput.Controller TouchController => side == Side.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
    private OVRInput.Controller HandController  => side == Side.Left ? OVRInput.Controller.LHand  : OVRInput.Controller.RHand;

    /// <summary>Renvoie vrai si le grip est considéré comme serré (avec hystérésis).</summary>
    private bool ReadGrip(bool currentlyHeld)
    {
        if (debugGrip || simulatedGrip) return true;

        float value;
        if (OVRInput.IsControllerConnected(TouchController))
        {
            // Manette : gâchette du majeur.
            value = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, TouchController);
        }
        else if (ovrHand != null)
        {
            // Main : si le casque perd la main de vue un instant, on garde l'état actuel
            // (sinon le joueur lâcherait la prise et tomberait).
            if (!ovrHand.IsTracked) return currentlyHeld;
            value = ovrHand.GetFingerPinchStrength(OVRHand.HandFinger.Index);
        }
        else if (OVRInput.IsControllerConnected(HandController))
        {
            // Main sans OVRHand dans la scène : OVRInput donne le pincement de l'index sur cet axe.
            value = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, HandController);
        }
        else return false; // rien de connecté

        // évite de relacher trop vite si le doigts tremble
        return currentlyHeld ? value > gripReleaseThreshold : value > gripPressThreshold;
    }

    private void Vibrate()
    {
        // Pas de vibration possible avec les mains nues, seulement avec les manettes.
        if (hapticAmplitude <= 0f || !OVRInput.IsControllerConnected(TouchController)) return;
        OVRInput.SetControllerVibration(1f, hapticAmplitude, TouchController);
        hapticStopTime = Time.time + hapticDuration;
    }

    // Dessine la zone d'attrape dans la vue Scene (sphère jaune / verte si accrochée).
    private void OnDrawGizmos()
    {
        ///if is grabbing --> green else yellor
        Gizmos.color = IsGrabbing ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}
