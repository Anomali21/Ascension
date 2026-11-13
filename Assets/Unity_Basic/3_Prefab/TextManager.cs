using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using System.Linq;// Required to use LINQ methods like Last()

public class TextManager : MonoBehaviour
{
    [Tooltip("Ensure the GameObject name follows the format 'Cube_X'. For example, 'Cube_Gravity'.")]
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI cubeText;

    // Start is called before the first frame update
    void Start()
    {
        cubeText = GetComponentInChildren<TextMeshProUGUI>();

        //Exemple of name: Cube_Gravity 
        string text = transform.name.Split('_').Last();
        cubeText.text = text;
    }

   
}
