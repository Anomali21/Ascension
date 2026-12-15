using UnityEngine.InputSystem;

/// <summary>
/// Lecture des entrées d'un menu, en PC ET en VR (partagée par MainMenu et RespawnMenu).
///   PC : molette / Z-S / flèches = choisir ; Entrée / E / Espace / clic gauche = valider
///   VR : stick (gauche ou droit) haut/bas = choisir ; gâchette index ou bouton A / X = valider
/// On ne renvoie que le MOMENT où une touche s'enfonce (sinon un appui long ferait défiler le menu).
/// </summary>
public class MenuInput
{
    private bool prevUp, prevDown, prevConfirm;

    public void Read(out bool up, out bool down, out bool confirm)
    {
        bool u = false, d = false, c = false;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            u |= kb.wKey.isPressed || kb.upArrowKey.isPressed;      // W = Z sur un AZERTY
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

    /// <summary>Mémorise l'état actuel sans rien déclencher (une touche déjà tenue ne valide pas).</summary>
    public void Prime() => Read(out _, out _, out _);
}
