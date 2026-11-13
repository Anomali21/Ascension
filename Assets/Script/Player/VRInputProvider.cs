using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Input VR via l'API XR native de Unity (UnityEngine.XR.InputDevices) : aucun paquet requis pour compiler.
/// Pour que ça marche avec un vrai casque, il faudra installer un plugin XR (ex : OpenXR)
/// dans Project Settings > XR Plug-in Management.
///  - Stick gauche      : déplacement (relatif à la direction du regard)
///  - Clic stick gauche : sprint
///  - Stick droit       : rotation (snap turn ou smooth turn)
///  - Bouton A / X      : saut
/// </summary>
public class VRInputProvider : MonoBehaviour, IPlayerInputProvider
{
    public enum TurnMode { Snap, Smooth }

    [SerializeField] private TurnMode turnMode = TurnMode.Snap;
    [SerializeField] private float snapAngle = 45f;
    [SerializeField] private float smoothTurnSpeed = 90f;
    [SerializeField, Range(0.1f, 0.9f)] private float snapThreshold = 0.6f;

    private InputDevice left, right;
    private readonly List<InputDevice> buffer = new List<InputDevice>();
    private bool snapReady = true;
    private bool jumpPrev;

    public Vector2 Move { get; private set; }
    public Vector2 LookDelta { get; private set; }
    public bool JumpPressed { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool ControlsPitch => false;

    private void Update()
    {
        if (!left.isValid) left = FindDevice(InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller);
        if (!right.isValid) right = FindDevice(InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller);

        // Déplacement + sprint
        left.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 move);
        Move = Vector2.ClampMagnitude(move, 1f);
        left.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out bool sprint);
        SprintHeld = sprint;

        // Rotation
        right.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 turn);
        float yaw = 0f;
        if (turnMode == TurnMode.Smooth)
        {
            yaw = turn.x * smoothTurnSpeed * Time.deltaTime;
        }
        else if (Mathf.Abs(turn.x) > snapThreshold)
        {
            if (snapReady) { yaw = Mathf.Sign(turn.x) * snapAngle; snapReady = false; }
        }
        else snapReady = true;
        LookDelta = new Vector2(yaw, 0f);

        // Saut (seulement au moment de l'appui)
        right.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
        left.TryGetFeatureValue(CommonUsages.primaryButton, out bool x);
        bool jump = a || x;
        JumpPressed = jump && !jumpPrev;
        jumpPrev = jump;
    }

    private InputDevice FindDevice(InputDeviceCharacteristics c)
    {
        InputDevices.GetDevicesWithCharacteristics(c, buffer);
        return buffer.Count > 0 ? buffer[0] : default;
    }
}
