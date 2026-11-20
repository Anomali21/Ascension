using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Quitte le jeu quand on appuie sur Échap.
/// À mettre sur n'importe quel objet de la scène (ex : un objet vide "GameManager").
///
/// - Dans un jeu compilé (build .exe) : ferme l'application.
/// - Dans l'éditeur Unity : arrête le Play mode (Application.Quit ne fait rien dans l'éditeur).
/// </summary>
public class GameQuit : MonoBehaviour
{
    [Tooltip("Touche pour quitter. Modifiable dans l'Inspector.")]
    [SerializeField] private InputAction quitAction = new InputAction("Quit", InputActionType.Button, "<Keyboard>/escape");

    private void OnEnable()  => quitAction.Enable();
    private void OnDisable() => quitAction.Disable();

    private void Update()
    {
        if (!quitAction.WasPressedThisFrame()) return;

#if UNITY_EDITOR
        // Ce code n'existe QUE dans l'éditeur (il est retiré du jeu compilé).
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
