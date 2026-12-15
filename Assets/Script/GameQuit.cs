using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Quitter le jeu / revenir au menu.
/// À mettre sur n'importe quel objet de la scène (ex : un objet vide "GameManager").
///
/// - PC : Échap quitte le jeu.
/// - VR : bouton Menu (≡, manette gauche) = retour au menu principal
///        (dans le menu principal, l'entrée "Quitter" ferme le jeu).
///
/// Quitter dans un jeu compilé (build .exe) ferme l'application ;
/// dans l'éditeur Unity, ça arrête le Play mode (Application.Quit ne fait rien dans l'éditeur).
/// </summary>
public class GameQuit : MonoBehaviour
{
    [Tooltip("Touche pour quitter. Modifiable dans l'Inspector.")]
    [SerializeField] private InputAction quitAction = new InputAction("Quit", InputActionType.Button, "<Keyboard>/escape");

    private bool menuButtonWasDown;

    private void OnEnable()  => quitAction.Enable();
    private void OnDisable() => quitAction.Disable();

    private void Update()
    {
        if (quitAction.WasPressedThisFrame())
        {
            GameSession.Quit();
            return;
        }

        // Bouton Menu de la manette gauche (front montant détecté nous-mêmes).
        bool menuDown = OVRInput.Get(OVRInput.Button.Start, OVRInput.Controller.Touch);
        bool justPressed = menuDown && !menuButtonWasDown;
        menuButtonWasDown = menuDown;
        if (justPressed && SceneManager.GetActiveScene().path != GameSession.MainMenuScene)
            GameSession.LoadScene(GameSession.MainMenuScene);
    }
}
