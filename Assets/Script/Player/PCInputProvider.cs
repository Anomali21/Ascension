using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Input clavier/souris + manette, basé sur l'asset InputSystem_Actions (map "Player").
/// ZQSD/WASD = bouger, souris = regarder, Espace = sauter, Shift = sprint.
/// </summary>
public class PCInputProvider : MonoBehaviour, IPlayerInputProvider
{
    [SerializeField] private InputActionAsset actions;
    [SerializeField] private float mouseSensitivity = 0.1f;   // degrés par pixel
    [SerializeField] private float gamepadLookSpeed = 180f;   // degrés par seconde
    [SerializeField] private bool lockCursor = true;

    private InputActionMap map;
    private InputAction moveAction, lookAction, jumpAction, sprintAction;

    public Vector2 Move => moveAction != null ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f) : Vector2.zero;
    public bool JumpPressed => jumpAction != null && jumpAction.WasPressedThisFrame();
    public bool SprintHeld => sprintAction != null && sprintAction.IsPressed();
    public bool ControlsPitch => true;

    public Vector2 LookDelta
    {
        get
        {
            if (lookAction == null) return Vector2.zero;
            Vector2 raw = lookAction.ReadValue<Vector2>();
            // La souris donne un delta en pixels, le stick une valeur -1..1 : on les traite différemment.
            bool fromGamepad = lookAction.activeControl?.device is Gamepad;
            return fromGamepad ? raw * gamepadLookSpeed * Time.deltaTime : raw * mouseSensitivity;
        }
    }

    private void Awake()
    {
        if (actions == null) { Debug.LogError("[PCInputProvider] Aucun InputActionAsset assigné.", this); return; }
        map = actions.FindActionMap("Player", true);
        moveAction = map.FindAction("Move");
        lookAction = map.FindAction("Look");
        jumpAction = map.FindAction("Jump");
        sprintAction = map.FindAction("Sprint");
    }

    private void OnEnable()
    {
        map?.Enable();
        if (lockCursor) SetCursorLocked(true);
    }

    private void OnDisable()
    {
        map?.Disable();
        SetCursorLocked(false);
    }

    private void Update()
    {
        // Échap libère la souris, clic gauche la reverrouille.
        if (!lockCursor || Keyboard.current == null) return;
        if (Keyboard.current.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) SetCursorLocked(true);
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
