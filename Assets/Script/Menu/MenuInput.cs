using UnityEngine.InputSystem;

/// <summary>
/// Reads menu input on both PC AND VR (shared by MainMenu and RespawnMenu).
/// </summary>
/// <remarks>
/// <list type="bullet">
///   <item>PC: mouse wheel / W-S (Z-S on AZERTY) / arrow keys = navigate; Enter / E / Space / left click = confirm.</item>
///   <item>VR: thumbstick (left or right) up/down = navigate; index trigger or A / X button = confirm.</item>
/// </list>
/// Only the MOMENT a key goes down is reported (otherwise holding a key would scroll through the menu).
/// Plain C# class: call <see cref="Read"/> once per frame from the owning MonoBehaviour.
/// </remarks>
public class MenuInput
{
    private bool prevUp, prevDown, prevConfirm; // last frame's raw states, for edge detection

    /// <summary>Polls all devices and returns which actions were triggered this frame (rising edge only).</summary>
    /// <param name="up">True on the frame "previous item" was pressed.</param>
    /// <param name="down">True on the frame "next item" was pressed.</param>
    /// <param name="confirm">True on the frame "confirm" was pressed.</param>
    public void Read(out bool up, out bool down, out bool confirm)
    {
        bool u = false, d = false, c = false;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            u |= kb.wKey.isPressed || kb.upArrowKey.isPressed;      // physical W key = Z on an AZERTY keyboard
            d |= kb.sKey.isPressed || kb.downArrowKey.isPressed;
            c |= kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.eKey.isPressed || kb.spaceKey.isPressed;
        }
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            u |= scroll > 0.1f;
            d |= scroll < -0.1f;
            c |= mouse.leftButton.isPressed;
        }

        // Both thumbsticks are summed, so either hand can navigate.
        float stickY = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.LTouch).y
                     + OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.RTouch).y;
        u |= stickY > 0.7f;
        d |= stickY < -0.7f;
        c |= OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.Touch)
          || OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.Touch)
          || OVRInput.Get(OVRInput.Button.Three, OVRInput.Controller.Touch);

        up = u && !prevUp; down = d && !prevDown; confirm = c && !prevConfirm;
        prevUp = u; prevDown = d; prevConfirm = c;
    }

    /// <summary>Records the current input state without triggering anything (a key already held down will not confirm).</summary>
    public void Prime() => Read(out _, out _, out _);
}
