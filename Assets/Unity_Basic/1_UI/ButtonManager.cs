using UnityEngine;
using UnityEngine.UI;
using TMPro; // TextMeshPro namespace
using UnityEngine.Events; // For UnityEvent
using UnityEngine.SceneManagement; // For getting the scene name
using System.Collections.Generic; // For List
using UnityEngine.EventSystems;

// Define a serializable struct to hold button data
[System.Serializable]
public struct CustomButton
{
    public string buttonText; // The text for the button
    public Button refButton; // The button
    public UnityEvent onClickEvent; // The event to invoke on click
}


public class ButtonManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI sceneTitleText;

    [Header("Button Configurations")]
    [SerializeField] private List<CustomButton> buttons = new List<CustomButton>();

    private void Start()
    {
        // Set the scene title text to the current scene's name
        sceneTitleText.text = SceneManager.GetActiveScene().name;

        // Check if button configurations are provided
        if (buttons.Count >= 2)
        {
            // Apply configuration for left button
            ConfigureButton(buttons[0]);

            // Apply configuration for right button
            ConfigureButton(buttons[1]);
        }
        else
        {
            Debug.LogWarning("Not enough button configurations provided. Please provide at least 2 configurations.");
        }

        //Check if the EventSystem GameObject is in Scene. Event System and Input Modure are presrequis to Interact with UI
        if (!FindFirstObjectByType<EventSystem>())
        {
            Debug.Log("Not event System in Scene, Add this in scene : UI/EventSytem");
        }
    }

    /// <summary>
    /// Configures a button's properties, including setting its display text and assigning a click event.
    /// This method takes a CustomButton struct, sets the text of the button to the specified string,
    /// clears any existing click listeners to avoid duplication, and adds a new listener based on the
    /// UnityEvent defined in the CustomButton struct.
    /// </summary>
    /// <param name="customButton">The CustomButton struct containing the button reference, text, and the event to be assigned on button click.</param>
    private void ConfigureButton(CustomButton customButton)
    {
        // Set the button text
        customButton.refButton.GetComponentInChildren<TextMeshProUGUI>().text = customButton.buttonText;

        // Clear any existing listeners to prevent duplication
        customButton.refButton.onClick.RemoveAllListeners();

        // Add the event from the struct
        if (customButton.onClickEvent != null)
        {
            customButton.refButton.onClick.AddListener(customButton.onClickEvent.Invoke);
        }
        else
        {
            Debug.LogWarning("No event assigned to button: " + customButton.buttonText);
        }
    }

    public void GetLeftMessage()
    {
        Debug.Log("Left Button Click");
    }

    public void GetRightMessage()
    {
        Debug.Log("Righ Button Click");
    }
}
