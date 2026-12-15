using UnityEngine;

/// <summary>
/// Basic player movement (CharacterController): walk, sprint, jump, gravity, rotation.
/// </summary>
/// <remarks>
/// Independent of the control mode: input is read through <see cref="IPlayerInputProvider"/>, which is
/// plugged in by <see cref="PlayerModeSelector"/>. This is a generic first-person controller, separate from
/// the climbing locomotion (<see cref="ClimbingLocomotion"/>).
/// </remarks>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The camera (head). Used as the reference for the 'forward' direction and for pitch in PC mode.")]
    [SerializeField] private Transform head;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 3f;
    [SerializeField] private float sprintSpeed = 6f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -9.81f;

    [Header("Camera (PC)")]
    [SerializeField] private float minPitch = -85f;
    [SerializeField] private float maxPitch = 85f;

    [Header("VR")]
    [Tooltip("In VR, re-centers the capsule under the player's head (when they physically move around the room).")]
    [SerializeField] private bool followHeadInVR = true;

    private CharacterController controller;
    private IPlayerInputProvider input;
    private float verticalVelocity;
    private float pitch;

    /// <summary>The input source currently driving the player (null until a mode is selected).</summary>
    public IPlayerInputProvider CurrentInput => input;
    /// <summary>The camera / head transform.</summary>
    public Transform Head => head;

    private void Awake() => controller = GetComponent<CharacterController>();

    /// <summary>Plugs in the input source. Called by <see cref="PlayerModeSelector"/>.</summary>
    /// <param name="provider">The new input provider (PC or VR).</param>
    /// <remarks>Resets the pitch; if the provider controls pitch, the head rotation is reset as well.</remarks>
    public void SetInputProvider(IPlayerInputProvider provider)
    {
        input = provider;
        pitch = 0f;
        if (head != null && provider != null && provider.ControlsPitch) head.localRotation = Quaternion.identity;
    }

    private void Update()
    {
        if (input == null) return;

        HandleRotation();
        if (!input.ControlsPitch && followHeadInVR) FollowHead();
        HandleMovement();
    }

    /// <summary>Applies yaw to the body and, in PC mode, pitch to the head.</summary>
    private void HandleRotation()
    {
        Vector2 look = input.LookDelta;
        // Yaw: rotate the whole body.
        transform.Rotate(0f, look.x, 0f, Space.World);

        // Pitch: PC only (in VR it is the player's real head).
        if (input.ControlsPitch && head != null)
        {
            pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    /// <summary>Horizontal movement relative to the gaze, plus jump and gravity.</summary>
    private void HandleMovement()
    {
        // "Forward" = gaze projected onto the ground (also works in VR where body and head differ).
        Transform reference = head != null ? head : transform;
        Vector3 forward = Vector3.ProjectOnPlane(reference.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        Vector2 m = input.Move;
        float speed = input.SprintHeld ? sprintSpeed : walkSpeed;
        Vector3 horizontal = (forward * m.y + right * m.x) * speed;

        if (controller.isGrounded)
        {
            if (verticalVelocity < 0f) verticalVelocity = -2f; // stay glued to the ground
            if (input.JumpPressed) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity); // v = sqrt(2gh)
        }
        verticalVelocity += gravity * Time.deltaTime;

        controller.Move((horizontal + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    /// <summary>VR: fits the capsule to the tracked head position/height.</summary>
    private void FollowHead()
    {
        if (head == null) return;
        Vector3 local = transform.InverseTransformPoint(head.position);
        controller.height = Mathf.Clamp(local.y, controller.radius * 2f, 2.5f);
        controller.center = new Vector3(local.x, controller.height / 2f + controller.skinWidth, local.z);
    }
}
