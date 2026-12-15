using UnityEngine;

/// <summary>
/// Common contract between the different control modes (PC, VR...).
/// </summary>
/// <remarks>
/// <see cref="PlayerController"/> reads ONLY this interface: it does not know where the input comes from.
/// To add a new mode (mobile, AI...), simply implement this interface.
/// </remarks>
public interface IPlayerInputProvider
{
    /// <summary>Movement (x = left/right, y = forward/back), between -1 and 1.</summary>
    Vector2 Move { get; }

    /// <summary>Rotation requested this frame, in degrees (x = yaw, y = pitch).</summary>
    Vector2 LookDelta { get; }

    /// <summary>True only on the frame the jump is requested.</summary>
    bool JumpPressed { get; }

    /// <summary>True while sprint is held.</summary>
    bool SprintHeld { get; }

    /// <summary>If true, pitch (up/down) is handled by script (PC). In VR, the player's real head handles it.</summary>
    bool ControlsPitch { get; }
}
