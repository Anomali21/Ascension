using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Quit the game / return to the main menu.
/// Put on any object in the scene (e.g. an empty "GameManager" object).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>PC: Escape quits the game (<c>GameSession.Quit</c>).</item>
/// <item>VR: Menu button (≡, left controller) = back to the main menu
/// (in the main menu, the "Quit" entry closes the game). Ignored when already in the main menu.</item>
/// </list>
/// Quitting in a built game (.exe) closes the application; in the Unity Editor it stops Play mode
/// (Application.Quit does nothing in the Editor), which is handled by <c>GameSession</c>.
/// </remarks>
public class GameQuit : MonoBehaviour
{
    [Tooltip("Key used to quit. Editable in the Inspector.")]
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

        // Left controller Menu button (rising edge detected manually, OVRInput.Get only reports the held state).
        bool menuDown = OVRInput.Get(OVRInput.Button.Start, OVRInput.Controller.Touch);
        bool justPressed = menuDown && !menuButtonWasDown;
        menuButtonWasDown = menuDown;
        if (justPressed && SceneManager.GetActiveScene().path != GameSession.MainMenuScene)
            GameSession.LoadScene(GameSession.MainMenuScene);
    }
}
