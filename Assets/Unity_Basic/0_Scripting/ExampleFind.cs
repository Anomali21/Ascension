using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody))] // Automatically add BoxCollider if not present, you can't remove in Unity
public class ExampleFind : MonoBehaviour
{
    // References
    [SerializeField]
    private Rigidbody crtRB; // Reference to RigidBody
    [SerializeField]
    private GameObject foundObject;


    void Start()
    {
        Debug.Log("<color=blue>Start: Called before the first frame update.</color>", gameObject);

        // Example of finding a component by name and adding a new one if it doesn't exist
        GameObject foundObject = GameObject.Find("TargetObject");

        if (foundObject != null && foundObject.GetComponent<Rigidbody>() == null)
        {
            foundObject.AddComponent<Rigidbody>();
            foundObject.isStatic = true;

            Debug.Log("Rigidbody added to " + foundObject.name, foundObject);
        }


    }

    public void Update()
    {
              // The URP template only enables the Input System: the legacy Input class throws there.
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        bool searchPressed = keyboard != null && (keyboard.gKey.isPressed || keyboard.fKey.isPressed);
        bool jumpPressed = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
#else
        bool searchPressed = Input.GetKey(KeyCode.G) || Input.GetKey(KeyCode.F);
        bool jumpPressed = Input.GetButtonDown("Jump");
#endif

        if (searchPressed)
        {
            GetRefByName();
        }

        if (jumpPressed)
        {
            Rigidbody childRB = null;

            // Check the number of children
            if (transform.childCount == 0)
            {
                // Instantiate a new cube as a child of the current transform
                GameObject child = GameObject.CreatePrimitive(PrimitiveType.Cube);
                child.name = "TargetObject";
                child.transform.position = transform.position;
                child.transform.SetParent(transform);

                // Add Rigidbody component
                childRB = child.AddComponent<Rigidbody>();

                // Set the child as static, if needed (although static with Rigidbody is contradictory)
                child.isStatic = true;
            }
            else if(childRB == null)
            {
                // Find the Rigidbody component in the first child object
                childRB = GetComponentInChildren<Rigidbody>();
            }else
            {
                // Remove the Rigidbody component if it exists
                Destroy(childRB);
                Debug.LogWarning("Rigidbody removed from child object.", gameObject);
            }
        }
    }

    //Get Reference searching by name in Hierachy
    /// <summary>
    /// Call Mehtode using input and triggers the GetRefByName method if the G key is pressed.
    /// For more details, see the 
    /// <a href="https://docs.unity3d.com/6000.0/Documentation/Manual/InputLegacy.html">official Unity documentation</a>.
    /// </summary>
    void GetRefByName()
    {
        GameObject target = GameObject.Find("TargetObject");
        crtRB = target != null ? target.GetComponent<Rigidbody>() : null;
        if (crtRB != null)
        {
            Debug.Log("Rigidbody component found on TargetObject.");
        }
        else
        {
            Debug.LogError("Rigidbody component not found on TargetObject.");
        }
    }

    // Get and call a function from another component
    void GetComponentAndCallFunction()
    {
        ExempleVariables exampleVariable = FindFirstObjectByType<ExempleVariables>();
        if (exampleVariable != null)
        {
            ;
            Debug.Log("Get Variable From : "+ exampleVariable.publicVariable);
        }
    }
}
