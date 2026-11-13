using UnityEngine;

/// <summary>
/// Déplacement de base du joueur (CharacterController) : marche, sprint, saut, gravité, rotation.
/// Indépendant du mode de contrôle : il lit l'input via IPlayerInputProvider.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("La caméra (tête). Sert de référence pour la direction 'avant' et pour le pitch en mode PC.")]
    [SerializeField] private Transform head;

    [Header("Mouvement")]
    [SerializeField] private float walkSpeed = 3f;
    [SerializeField] private float sprintSpeed = 6f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -9.81f;

    [Header("Caméra (PC)")]
    [SerializeField] private float minPitch = -85f;
    [SerializeField] private float maxPitch = 85f;

    [Header("VR")]
    [Tooltip("En VR, recentre la capsule sous la tête du joueur (quand il se déplace physiquement dans la pièce).")]
    [SerializeField] private bool followHeadInVR = true;

    private CharacterController controller;
    private IPlayerInputProvider input;
    private float verticalVelocity;
    private float pitch;

    public IPlayerInputProvider CurrentInput => input;
    public Transform Head => head;

    private void Awake() => controller = GetComponent<CharacterController>();

    /// <summary>Appelé par PlayerModeSelector pour brancher la bonne source d'input.</summary>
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

    private void HandleRotation()
    {
        Vector2 look = input.LookDelta;
        // Yaw : on tourne le corps entier.
        transform.Rotate(0f, look.x, 0f, Space.World);

        // Pitch : seulement en PC (en VR c'est la vraie tête du joueur).
        if (input.ControlsPitch && head != null)
        {
            pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    private void HandleMovement()
    {
        // Direction "avant" = regard projeté au sol (marche aussi en VR où corps et tête diffèrent).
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
            if (verticalVelocity < 0f) verticalVelocity = -2f; // reste collé au sol
            if (input.JumpPressed) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalVelocity += gravity * Time.deltaTime;

        controller.Move((horizontal + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    /// <summary>En VR : adapte la capsule à la position/hauteur de la tête trackée.</summary>
    private void FollowHead()
    {
        if (head == null) return;
        Vector3 local = transform.InverseTransformPoint(head.position);
        controller.height = Mathf.Clamp(local.y, controller.radius * 2f, 2.5f);
        controller.center = new Vector3(local.x, controller.height / 2f + controller.skinWidth, local.z);
    }
}
