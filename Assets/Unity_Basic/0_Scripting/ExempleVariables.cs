using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ExempleVariables : MonoBehaviour
{
    // Public Variables
    [Header("Public Variables")] // Title for the section
    public int publicVariable;

    [HideInInspector]
    public float hiddenPublicVariable; // Hidden in the Inspector

    // Private Variables
    [Header("Private Variables")]
    [SerializeField]
    private string privateVariable; // Shown in Inspector

    [Tooltip("This is a tooltip for privateVariable")]
    [SerializeField]
    private int anotherPrivateVariable;

    [Space(10)] // Space between variables
    [SerializeField]
    private float spacedVariable;

    [Space(10)] // Space between variables
    [SerializeField][Range(0,10)]
    private float valueInRange;

}
