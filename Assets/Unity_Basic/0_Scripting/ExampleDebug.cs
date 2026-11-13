using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ExampleDebug : MonoBehaviour
{
    void OnEnable()
    {
        Debug.Log("<color=green>OnEnable: Called when the object becomes enabled and active.</color>", gameObject);
    }

    void OnDisable()
    {
        Debug.Log("<color=orange>OnDisable: Called when the behaviour becomes disabled.</color>", gameObject);
    }

    void Awake()
    {
        Debug.Log("<color=cyan>Awake: This is called when the script instance is being loaded.</color>", gameObject);

    }

    void Start()
    {
        Debug.Log("<color=blue>Start: Called before the first frame update.</color>", gameObject);

    }

    void Update()
    {
        Debug.Log("Update: Called once per frame.", gameObject);
    }

    void FixedUpdate()
    {
        Debug.Log("FixedUpdate: Called every fixed framerate frame.", gameObject);
    }

    void LateUpdate()
    {
        Debug.Log("LateUpdate: Called every frame, after all Update functions have been called.", gameObject);
    }


    void OnDestroy()
    {
        Debug.LogError("<color=red>OnDestroy: Called when the MonoBehaviour will be destroyed.</color>", gameObject);
    }


    /// <summary>
    /// Gizmos are visual aids that can be used in the Unity Editor to help you visualize the components and behavior of objects in your scene. 
    /// Gizmos do not appear in the actual game when it is played; they are only visible in the Scene view.
    /// </summary>
    private void OnDrawGizmos()
    {
        // Draw a red sphere at the transform's position
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(transform.position, 1f);

        // Draw a green line forward from the transform's position
        Gizmos.color = Color.green;
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 5f);

        // Draw a wireframe cube at the transform's position
        Gizmos.color = Color.blue;
        Gizmos.DrawWireCube(transform.position, new Vector3(2, 2, 2));
    }

}
