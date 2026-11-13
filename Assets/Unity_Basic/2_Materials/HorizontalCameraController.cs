using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HorizontalCameraController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 2.0f; // Speed at which the camera moves

    [Header("X Position Limits")]
    [Tooltip("x is left limit(min) and y is right limit(max)")]
    [SerializeField] private Vector2 xPositionLimits = new Vector2(-5.0f, 5.0f); // Use Vector2 to define min (x) and max (y) limits

    private Camera mainCamera;

    private void Awake()
    {
        // Find the Camera component on the GameObject or its children
        mainCamera = Camera.main;

        // If no camera was found, log a warning
        if (mainCamera == null)
        {
            Debug.LogWarning("No Camera component found on this GameObject or its children.\r" +
                " If you have camera, check the Tag ! Use the Tag 'mainCamera'");
        }
    }

    /// <summary>
    /// Moves the camera to the left by a certain speed, respecting the left margin.
    /// This method should be assigned to a UI button's OnClick event.
    /// </summary>
    public void MoveCameraLeft()
    {
        if (mainCamera != null)
        {
            // Calculate the new position
            Vector3 newPosition = mainCamera.transform.position + Vector3.left * moveSpeed * Time.deltaTime;

            // Apply min limit
            if (newPosition.x >= xPositionLimits.x)
            {
                mainCamera.transform.position = newPosition;
            }
        }
    }

    /// <summary>
    /// Moves the camera to the right by a certain speed, respecting the right margin.
    /// This method should be assigned to a UI button's OnClick event.
    /// </summary>
    public void MoveCameraRight()
    {
        if (mainCamera != null)
        {
            // Calculate the new position
            Vector3 newPosition = mainCamera.transform.position + Vector3.right * moveSpeed * Time.deltaTime;

            // Apply max limit
            if (newPosition.x <= xPositionLimits.y)
            {
                mainCamera.transform.position = newPosition;
            }
        }
    }
}
