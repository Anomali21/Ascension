using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Keyboard/mouse and gamepad input, based on the InputSystem_Actions asset ("Player" action map).
/// ZQSD/WASD = move, mouse = look, Space = jump, Shift = sprint.
/// </summary>
/// <remarks>
/// Implements <see cref="IPlayerInputProvider"/> for <see cref="PlayerController"/>; enabled by
/// <see cref="PlayerModeSelector"/> in PC mode. Locks the cursor while enabled (Escape releases it,
/// left click locks it again).
/// </remarks>
public class PCInputProvider : MonoBehaviour, IPlayerInputProvider
{
    [SerializeField] private InputActionAsset actions;
    [SerializeField] private float mouseSensitivity = 0.1f;   // degrees per pixel
    [SerializeField] private float gamepadLookSpeed = 180f;   // degrees per second
    [SerializeField] private bool lockCursor = true;

    private InputActionMap map;
    private InputAction moveAction, lookAction, jumpAction, sprintAction;

    /// <inheritdoc/>
    public Vector2 Move => moveAction != null ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f) : Vector2.zero;
    /// <inheritdoc/>
    public bool JumpPressed => jumpAction != null && jumpAction.WasPressedThisFrame();
    /// <inheritdoc/>
    public bool SprintHeld => sprintAction != null && sprintAction.IsPressed();
    /// <inheritdoc/>
    /// <remarks>Always true on PC: pitch is driven by the mouse / right stick.</remarks>
    public bool ControlsPitch => true;

    /// <inheritdoc/>
    public Vector2 LookDelta
    {
        get
        {
            if (lookAction == null) return Vector2.zero;
            Vector2 raw = lookAction.ReadValue<Vector2>();
            // The mouse gives a delta in pixels, the stick a -1..1 value: they are scaled differently.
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
        // Escape releases the mouse, left click locks it again.
        if (!lockCursor || Keyboard.current == null) return;
        if (Keyboard.current.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) SetCursorLocked(true);
    }

    /// <summary>Locks and hides the cursor, or releases and shows it.</summary>
    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
