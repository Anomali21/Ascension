using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>
/// MODE PC : permet de tester l'escalade SANS casque VR, avec la souris et le clavier.
/// À mettre sur la racine du rig (le même objet que ClimbingLocomotion).
///
/// Contrôles (modifiables dans l'Inspector, section "Contrôles") :
///   Souris              : regarder autour (quand aucune main ne tient de prise)
///   Clic gauche maintenu : main GAUCHE serre (attrape la prise visée par le viseur)
///   Clic droit maintenu  : main DROITE serre
///   Souris en tenant     : tire la main -> descendre la souris = le corps monte
///   ZQSD (ou WASD)       : marcher au sol ; accroché : Z/S avance/recule le corps
///   Haut d'un rebord     : se hisser (tête au-dessus de la main) puis lâcher = monter dessus
///   E / molette / 1-9    : objets (voir PlayerInventory)
///
/// Comment ça marche ?
///   Ce script joue le rôle des manettes VR : à chaque frame, il PLACE les mains (LeftHandAnchor,
///   RightHandAnchor) et coche/décoche "simulatedGrip" sur chaque ClimbHand.
///   ClimbHand et ClimbingLocomotion fonctionnent ensuite exactement comme en VR : ils ne savent
///   pas que c'est une souris !
///
/// [DefaultExecutionOrder(-50)] : ce script s'exécute AVANT les autres (ClimbHand...),
/// pour que les mains soient déjà à leur place quand ClimbHand cherche une prise.
/// </summary>
[DefaultExecutionOrder(-50)]
public class DesktopClimbSimulator : MonoBehaviour
{
    public enum Mode { Auto, ForceDesktop, ForceVR }

    [Tooltip("Auto = mode PC seulement si aucun casque VR n'est détecté.")]
    [SerializeField] private Mode mode = Mode.Auto;

    [Header("Références")]
    [Tooltip("La caméra (CenterEyeAnchor).")]
    [SerializeField] private Transform head;
    [SerializeField] private ClimbHand leftHand;
    [SerializeField] private ClimbHand rightHand;
    [Tooltip("Composants VR à désactiver en mode PC (OVRCameraRig, OVRManager...) :\n" +
             "sinon ils replaceraient la caméra et les mains à chaque frame.")]
    [SerializeField] private Behaviour[] vrOnlyComponents;

    // =====================================================================
    //  CONTRÔLES : c'est ICI qu'on choisit les touches.
    //  Dans l'Inspector, chaque action a une liste de "Bindings" : clique dessus
    //  pour changer la touche, ou ajoute-en une avec le "+".
    //  Les touches clavier sont en position QWERTY : "<Keyboard>/w" = la touche Z sur un AZERTY.
    // =====================================================================
    [Header("Contrôles")]
    [SerializeField] private InputAction leftGripAction = new InputAction("Left Grip", InputActionType.Button, "<Mouse>/leftButton");
    [SerializeField] private InputAction rightGripAction = new InputAction("Right Grip", InputActionType.Button, "<Mouse>/rightButton");
    [SerializeField] private InputAction lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
    [SerializeField] private InputAction moveAction = new InputAction("Move", InputActionType.Value);

    [Header("Réglages")]
    [Tooltip("Hauteur des yeux en mode PC (mètres).")]
    [SerializeField] private float eyeHeight = 1.6f;
    [Tooltip("Rotation de la caméra, en degrés par pixel de souris.")]
    [SerializeField] private float lookSensitivity = 0.1f;
    [Tooltip("Déplacement de la main quand on tire, en mètres par pixel de souris.")]
    [SerializeField] private float pullSensitivity = 0.002f;
    [Tooltip("Longueur du bras : distance max entre la tête et la main (mètres).")]
    [SerializeField] private float armReach = 1.2f;

    [Tooltip("Accroché : vitesse (m/s) à laquelle Z/S avance/recule le corps par rapport à la main.\n" +
             "Sert à passer PAR-DESSUS un rebord (la souris ne fait que monter/descendre).")]
    [SerializeField] private float mantleSpeed = 1f;

    // ---- État ----
    private bool desktopActive;            // vrai une fois le mode PC activé
    private float yaw, pitch;              // orientation de la caméra
    private ClimbingLocomotion locomotion;
    private PlayerHealth health;
    private ClimbHand pulledHand;          // la main que la souris tire en ce moment
    private Vector3 pulledHandOffset;      // sa position par rapport à la tête (main - tête)
    private readonly RaycastHit[] aimHits = new RaycastHit[16];

    /// <summary>Vrai si on joue en mode PC (clavier + souris) plutôt qu'en VR.</summary>
    public bool IsDesktopActive => desktopActive;

    private void Awake()
    {
        locomotion = GetComponent<ClimbingLocomotion>();
        health = GetComponent<PlayerHealth>();

        // ZQSD/WASD : un "composite" combine 4 touches en un seul Vector2. Il ne peut pas être
        // créé dans la déclaration du champ, donc on l'ajoute ici s'il n'existe pas encore.
        if (moveAction.bindings.Count == 0)
        {
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
        }
    }

    // Start peut être une "coroutine" (IEnumerator) : elle peut attendre des frames.
    private IEnumerator Start()
    {
        // (Les petites boules des mains sont créées par HandStamina, qui les colore selon l'endurance.)

        yield return null; // on laisse 1 frame au système XR pour détecter un éventuel casque

        bool vrConnected = XRSettings.isDeviceActive;
        bool useDesktop = mode == Mode.ForceDesktop || (mode == Mode.Auto && !vrConnected);
        if (!useDesktop) { enabled = false; yield break; } // casque présent : ce script ne sert à rien

        // On coupe les composants VR qui piloteraient la caméra et les mains.
        foreach (Behaviour b in vrOnlyComponents) if (b != null) b.enabled = false;

        head.localPosition = new Vector3(0f, eyeHeight, 0f);
        head.localRotation = Quaternion.identity;

        // Curseur caché et bloqué au centre de l'écran (comme un FPS).
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        EnableActions(true);
        desktopActive = true;
        Debug.Log("[DesktopClimbSimulator] Mode PC activé (aucun casque détecté).");
    }

    private void OnDisable()
    {
        EnableActions(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void EnableActions(bool on)
    {
        foreach (InputAction a in new[] { leftGripAction, rightGripAction, lookAction, moveAction })
        {
            if (on) a.Enable(); else a.Disable();
        }
    }

    private void Update()
    {
        if (!desktopActive) return;

        // 1. Les clics deviennent le "grip" des mains.
        leftHand.simulatedGrip = leftGripAction.IsPressed();
        rightHand.simulatedGrip = rightGripAction.IsPressed();

        // 2. Marche au clavier (utilisé par ClimbingLocomotion quand on est au sol).
        locomotion.DesktopMoveInput = moveAction.ReadValue<Vector2>();

        Vector2 mouse = lookAction.ReadValue<Vector2>(); // déplacement de la souris depuis la dernière frame (pixels)
        ClimbHand active = locomotion.ActiveHand;        // la main qui porte le joueur (ou null)

        // 3. Personne n'est accroché : la souris fait tourner la caméra.
        if (active == null)
        {
            yaw += mouse.x * lookSensitivity;
            pitch = Mathf.Clamp(pitch - mouse.y * lookSensitivity, -85f, 85f);
            head.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        // 4. On place chaque main.
        PlaceHand(leftHand, active, mouse);
        PlaceHand(rightHand, active, mouse);
    }

    private void PlaceHand(ClimbHand hand, ClimbHand active, Vector2 mouse)
    {
        if (hand == active)
        {
            // Main ACTIVE : la souris la tire.
            // Souris haut/bas -> main vers le haut/bas du MONDE (pas de la caméra : même si on regarde
            // en l'air, tirer vers le bas fait monter tout droit). Souris gauche/droite -> sur le côté.
            if (pulledHand != hand)
            {
                // Elle vient de devenir active : on part de sa position actuelle (par rapport à la tête).
                pulledHand = hand;
                pulledHandOffset = hand.transform.position - head.position;
            }
            Vector3 sideways = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
            pulledHandOffset += (sideways * mouse.x + Vector3.up * mouse.y) * pullSensitivity;

            // Z/S : la main recule/avance par rapport à la tête = le corps avance/recule.
            // (Ex : arrivé en haut d'un mur, monter la souris puis Z pour passer par-dessus le rebord.)
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            pulledHandOffset -= forward * (moveAction.ReadValue<Vector2>().y * mantleSpeed * Time.deltaTime);

            pulledHandOffset = Vector3.ClampMagnitude(pulledHandOffset, armReach); // le bras a une longueur max
            hand.transform.position = head.position + pulledHandOffset;
        }
        else if (hand.IsGrabbing)
        {
            // Main accrochée mais pas active : elle reste collée à sa prise.
            hand.transform.position = hand.AnchorWorldPosition;
        }
        else
        {
            // Main libre : elle se place là où vise le viseur (centre de l'écran).
            hand.transform.position = AimPoint();
        }

        if (active == null) pulledHand = null;
    }

    /// <summary>Point visé par le centre de l'écran, à portée de bras au maximum.</summary>
    private Vector3 AimPoint()
    {
        // Raycast = on lance un rayon invisible depuis les yeux, droit devant.
        // QueryTriggerInteraction.Collide : on touche aussi les prises (qui sont des triggers)...
        int count = Physics.RaycastNonAlloc(head.position, head.forward, aimHits, armReach, ~0, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        Vector3 point = head.position + head.forward * armReach;
        for (int i = 0; i < count; i++)
        {
            Collider c = aimHits[i].collider;
            // ... mais on ignore les autres triggers (zones de checkpoint, monstres...) et notre propre corps.
            if (c.isTrigger && c.GetComponentInParent<ClimbHold>() == null) continue;
            if (c.transform.IsChildOf(transform)) continue;
            if (aimHits[i].distance < best) { best = aimHits[i].distance; point = aimHits[i].point; }
        }
        return point;
    }


    /// <summary>Affiche le viseur et le texte d'aide (coupé par le menu principal).</summary>
    public bool ShowHelp { get; set; } = true;

    // OnGUI : dessine une interface très simple (viseur + aide), pratique pour du debug.
    private void OnGUI()
    {
        if (!desktopActive || !ShowHelp) return;
        if (health != null && health.IsDead) return; // menu de réapparition à l'écran
        var center = new Rect(Screen.width / 2f - 10f, Screen.height / 2f - 12f, 20f, 24f);
        GUI.Label(center, "+");
        GUI.Label(new Rect(10, 10, 800, 60),
            "Clic gauche/droit maintenu : attraper (main gauche/droite)\n" +
            "Souris en tenant : tirer (vers le bas = monter), Z/S = avancer/reculer, puis lâcher pour se projeter\n" +
            "Haut d'un rebord : se hisser (souris vers le bas) puis lâcher = monter dessus  |  ZQSD : marcher  |  Échap : quitter");
    }
}
