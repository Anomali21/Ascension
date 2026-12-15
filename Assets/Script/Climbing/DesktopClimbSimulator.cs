using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>
/// PC mode: lets you test climbing WITHOUT a VR headset, using mouse and keyboard.
/// Put on the rig root (the same object as <see cref="ClimbingLocomotion"/>).
/// </summary>
/// <remarks>
/// <para>Controls (editable in the Inspector, "Controls" section):</para>
/// <list type="table">
/// <item><term>Mouse</term><description>look around (when no hand is holding)</description></item>
/// <item><term>Hold left click</term><description>LEFT hand grips (grabs the hold under the crosshair)</description></item>
/// <item><term>Hold right click</term><description>RIGHT hand grips</description></item>
/// <item><term>Mouse while holding</term><description>pulls the hand: moving the mouse down lifts the body</description></item>
/// <item><term>ZQSD (AZERTY) / WASD (QWERTY)</term><description>walk on the ground; while attached, forward/back moves the body forward/back</description></item>
/// <item><term>Top of a ledge</term><description>pull up (head above the hand) then release = climb onto it</description></item>
/// <item><term>E / mouse wheel / 1-9</term><description>items (see PlayerInventory)</description></item>
/// </list>
/// <para>
/// How it works: this script plays the role of the VR controllers. Every frame it POSITIONS the hands
/// (LeftHandAnchor, RightHandAnchor) and sets/clears <see cref="ClimbHand.simulatedGrip"/> on each
/// <see cref="ClimbHand"/>. ClimbHand and ClimbingLocomotion then behave exactly as in VR: they do not
/// know it is a mouse.
/// </para>
/// <para>
/// <c>[DefaultExecutionOrder(-50)]</c>: this script runs BEFORE the others (ClimbHand...), so the hands
/// are already in place when ClimbHand searches for a hold.
/// </para>
/// </remarks>
[DefaultExecutionOrder(-50)]
public class DesktopClimbSimulator : MonoBehaviour
{
    /// <summary>How the PC mode is selected.</summary>
    /// <remarks>
    /// <c>Auto</c>: PC mode only if no headset is detected. <c>ForceDesktop</c>: always PC mode.
    /// <c>ForceVR</c>: never PC mode.
    /// </remarks>
    public enum Mode { Auto, ForceDesktop, ForceVR }

    [Tooltip("Auto = PC mode only if no VR headset is detected.")]
    [SerializeField] private Mode mode = Mode.Auto;

    [Header("References")]
    [Tooltip("The camera (CenterEyeAnchor).")]
    [SerializeField] private Transform head;
    [SerializeField] private ClimbHand leftHand;
    [SerializeField] private ClimbHand rightHand;
    [Tooltip("VR components to disable in PC mode (OVRCameraRig, OVRManager...):\n" +
             "otherwise they would reposition the camera and hands every frame.")]
    [SerializeField] private Behaviour[] vrOnlyComponents;

    // =====================================================================
    //  CONTROLS: key bindings are chosen HERE.
    //  In the Inspector, each action has a list of "Bindings": click one to
    //  change the key, or add another with "+".
    //  Keyboard keys use QWERTY physical positions: "<Keyboard>/w" = the Z key on AZERTY.
    // =====================================================================
    [Header("Controls")]
    [SerializeField] private InputAction leftGripAction = new InputAction("Left Grip", InputActionType.Button, "<Mouse>/leftButton");
    [SerializeField] private InputAction rightGripAction = new InputAction("Right Grip", InputActionType.Button, "<Mouse>/rightButton");
    [SerializeField] private InputAction lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
    [SerializeField] private InputAction moveAction = new InputAction("Move", InputActionType.Value);

    [Header("Settings")]
    [Tooltip("Eye height in PC mode (meters).")]
    [SerializeField] private float eyeHeight = 1.6f;
    [Tooltip("Camera rotation, in degrees per mouse pixel.")]
    [SerializeField] private float lookSensitivity = 0.1f;
    [Tooltip("Hand movement when pulling, in meters per mouse pixel.")]
    [SerializeField] private float pullSensitivity = 0.002f;
    [Tooltip("Arm length: maximum distance between the head and the hand (meters).")]
    [SerializeField] private float armReach = 1.2f;

    [Tooltip("While attached: speed (m/s) at which forward/back keys move the body relative to the hand.\n" +
             "Used to get OVER a ledge (the mouse only moves up/down).")]
    [SerializeField] private float mantleSpeed = 1f;

    // ---- State ----
    private bool desktopActive;            // true once PC mode is enabled
    private float yaw, pitch;              // camera orientation
    private ClimbingLocomotion locomotion;
    private PlayerHealth health;
    private ClimbHand pulledHand;          // the hand currently pulled by the mouse
    private Vector3 pulledHandOffset;      // its position relative to the head (hand - head)
    private readonly RaycastHit[] aimHits = new RaycastHit[16];

    /// <summary>True if playing in PC mode (keyboard + mouse) rather than VR.</summary>
    public bool IsDesktopActive => desktopActive;

    private void Awake()
    {
        locomotion = GetComponent<ClimbingLocomotion>();
        health = GetComponent<PlayerHealth>();

        // ZQSD/WASD: a "composite" combines 4 keys into a single Vector2. It cannot be created
        // in the field initializer, so it is added here if no binding exists yet.
        if (moveAction.bindings.Count == 0)
        {
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
        }
    }

    // Start can be a coroutine (IEnumerator): it can wait for frames.
    private IEnumerator Start()
    {
        // (The hand visuals are created by HandVisual, which also shows stamina as the hand tint.)

        yield return null; // give the XR system one frame to detect a possible headset

        bool vrConnected = XRSettings.isDeviceActive;
        bool useDesktop = mode == Mode.ForceDesktop || (mode == Mode.Auto && !vrConnected);
        if (!useDesktop) { enabled = false; yield break; } // headset present: this script is not needed

        // Disable the VR components that would drive the camera and hands.
        foreach (Behaviour b in vrOnlyComponents) if (b != null) b.enabled = false;

        head.localPosition = new Vector3(0f, eyeHeight, 0f);
        head.localRotation = Quaternion.identity;

        // Cursor hidden and locked to the screen center (FPS style).
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        EnableActions(true);
        desktopActive = true;
        Debug.Log("[DesktopClimbSimulator] Mode PC activé (aucun casque détecté).");
    }

    /// <summary>
    /// Leaves PC mode because a headset became active: releases the simulated grips and keyboard movement,
    /// re-enables the VR components (OVRManager, camera rig...) and disables this script
    /// (<see cref="OnDisable"/> then unlocks the cursor and disables the input actions).
    /// </summary>
    private void SwitchToVR()
    {
        desktopActive = false;
        leftHand.simulatedGrip = false;
        rightHand.simulatedGrip = false;
        locomotion.DesktopMoveInput = Vector2.zero;
        foreach (Behaviour b in vrOnlyComponents) if (b != null) b.enabled = true;
        enabled = false;
        Debug.Log("[DesktopClimbSimulator] Casque détecté : retour au mode VR.");
    }

    private void OnDisable()
    {
        EnableActions(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>Enables or disables all input actions owned by this component.</summary>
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

        // Auto mode: the headset may only become active after launch (e.g. put on once Play has started).
        // Without this, PC mode would keep OVRManager disabled and the controllers' buttons would be ignored.
        if (mode == Mode.Auto && XRSettings.isDeviceActive) { SwitchToVR(); return; }

        // 1. Mouse clicks become the hands' "grip".
        leftHand.simulatedGrip = leftGripAction.IsPressed();
        rightHand.simulatedGrip = rightGripAction.IsPressed();

        // 2. Keyboard walking (used by ClimbingLocomotion while on the ground).
        locomotion.DesktopMoveInput = moveAction.ReadValue<Vector2>();

        Vector2 mouse = lookAction.ReadValue<Vector2>(); // mouse movement since last frame (pixels)
        ClimbHand active = locomotion.ActiveHand;        // the hand carrying the player (or null)

        // 3. Nobody is attached: the mouse rotates the camera.
        if (active == null)
        {
            yaw += mouse.x * lookSensitivity;
            pitch = Mathf.Clamp(pitch - mouse.y * lookSensitivity, -85f, 85f);
            head.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        // 4. Position each hand.
        PlaceHand(leftHand, active, mouse);
        PlaceHand(rightHand, active, mouse);
    }

    /// <summary>
    /// Positions one hand: the active hand follows the mouse pull, another attached hand stays on its anchor,
    /// and a free hand goes to the crosshair target.
    /// </summary>
    private void PlaceHand(ClimbHand hand, ClimbHand active, Vector2 mouse)
    {
        if (hand == active)
        {
            // ACTIVE hand: the mouse pulls it.
            // Mouse up/down -> hand up/down in WORLD space (not camera space: even when looking up,
            // pulling down lifts straight up). Mouse left/right -> sideways.
            if (pulledHand != hand)
            {
                // It just became active: start from its current position (relative to the head).
                pulledHand = hand;
                pulledHandOffset = hand.transform.position - head.position;
            }
            Vector3 sideways = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
            pulledHandOffset += (sideways * mouse.x + Vector3.up * mouse.y) * pullSensitivity;

            // Forward/back keys: the hand moves back/forward relative to the head = the body moves forward/back.
            // (E.g. at the top of a wall, move the mouse up then press forward to get over the ledge.)
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            pulledHandOffset -= forward * (moveAction.ReadValue<Vector2>().y * mantleSpeed * Time.deltaTime);

            pulledHandOffset = Vector3.ClampMagnitude(pulledHandOffset, armReach); // the arm has a maximum length
            hand.transform.position = head.position + pulledHandOffset;
        }
        else if (hand.IsGrabbing)
        {
            // Attached but not active hand: it stays on its hold.
            hand.transform.position = hand.AnchorWorldPosition;
        }
        else
        {
            // Free hand: placed where the crosshair (screen center) points.
            hand.transform.position = AimPoint();
        }

        if (active == null) pulledHand = null;
    }

    /// <summary>Point targeted by the screen center, at most at arm's reach.</summary>
    private Vector3 AimPoint()
    {
        // Cast an invisible ray from the eyes, straight ahead.
        // QueryTriggerInteraction.Collide: also hit holds (which are triggers)...
        int count = Physics.RaycastNonAlloc(head.position, head.forward, aimHits, armReach, ~0, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        Vector3 point = head.position + head.forward * armReach;
        for (int i = 0; i < count; i++)
        {
            Collider c = aimHits[i].collider;
            // ...but ignore other triggers (checkpoint zones, monsters...) and our own body.
            if (c.isTrigger && c.GetComponentInParent<ClimbHold>() == null) continue;
            if (c.transform.IsChildOf(transform)) continue;
            if (aimHits[i].distance < best) { best = aimHits[i].distance; point = aimHits[i].point; }
        }
        return point;
    }


    /// <summary>Shows the crosshair and help text (turned off by the main menu).</summary>
    public bool ShowHelp { get; set; } = true;

    // OnGUI: draws a very simple interface (crosshair + help), handy for debugging.
    private void OnGUI()
    {
        if (!desktopActive || !ShowHelp) return;
        if (health != null && health.IsDead) return; // respawn menu is on screen
        var center = new Rect(Screen.width / 2f - 10f, Screen.height / 2f - 12f, 20f, 24f);
        GUI.Label(center, "+");
        GUI.Label(new Rect(10, 10, 800, 60),
            "Clic gauche/droit maintenu : attraper (main gauche/droite)\n" +
            "Souris en tenant : tirer (vers le bas = monter), Z/S = avancer/reculer, puis lâcher pour se projeter\n" +
            "Haut d'un rebord : se hisser (souris vers le bas) puis lâcher = monter dessus  |  ZQSD : marcher  |  Échap : quitter");
    }
}
