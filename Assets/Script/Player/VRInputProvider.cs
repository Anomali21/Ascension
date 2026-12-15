using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// VR input through Unity's native XR API (<c>UnityEngine.XR.InputDevices</c>): no package required to compile.
/// </summary>
/// <remarks>
/// <para>
/// To work with a real headset, an XR plug-in (e.g. OpenXR) must be installed in
/// Project Settings &gt; XR Plug-in Management. Implements <see cref="IPlayerInputProvider"/> for
/// <see cref="PlayerController"/>; enabled by <see cref="PlayerModeSelector"/> in VR mode.
/// </para>
/// <list type="table">
/// <item><term>Left stick</term><description>movement (relative to the gaze direction)</description></item>
/// <item><term>Left stick click</term><description>sprint</description></item>
/// <item><term>Right stick</term><description>rotation (snap turn or smooth turn)</description></item>
/// <item><term>A / X button</term><description>jump</description></item>
/// </list>
/// </remarks>
public class VRInputProvider : MonoBehaviour, IPlayerInputProvider
{
    /// <summary>Turning style for the right stick.</summary>
    public enum TurnMode { Snap, Smooth }

    [SerializeField] private TurnMode turnMode = TurnMode.Snap;
    [SerializeField] private float snapAngle = 45f;          // degrees per snap
    [SerializeField] private float smoothTurnSpeed = 90f;    // degrees per second
    [SerializeField, Range(0.1f, 0.9f)] private float snapThreshold = 0.6f;

    private InputDevice left, right;
    private readonly List<InputDevice> buffer = new List<InputDevice>();
    private bool snapReady = true;   // stick must return to center before the next snap
    private bool jumpPrev;

    /// <inheritdoc/>
    public Vector2 Move { get; private set; }
    /// <inheritdoc/>
    /// <remarks>Only yaw is produced (y is always 0): pitch comes from the headset.</remarks>
    public Vector2 LookDelta { get; private set; }
    /// <inheritdoc/>
    public bool JumpPressed { get; private set; }
    /// <inheritdoc/>
    public bool SprintHeld { get; private set; }
    /// <inheritdoc/>
    /// <remarks>Always false in VR: the player's real head controls pitch.</remarks>
    public bool ControlsPitch => false;

    private void Update()
    {
        // (Re)acquire the controllers if they are not connected yet or were lost.
        if (!left.isValid) left = FindDevice(InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller);
        if (!right.isValid) right = FindDevice(InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller);

        // Movement + sprint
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

        // Jump (only on the frame the button is pressed)
        right.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
        left.TryGetFeatureValue(CommonUsages.primaryButton, out bool x);
        bool jump = a || x;
        JumpPressed = jump && !jumpPrev;
        jumpPrev = jump;
    }

    /// <summary>Returns the first XR device matching the characteristics, or an invalid default device.</summary>
    private InputDevice FindDevice(InputDeviceCharacteristics c)
    {
        InputDevices.GetDevicesWithCharacteristics(c, buffer);
        return buffer.Count > 0 ? buffer[0] : default;
    }
}
