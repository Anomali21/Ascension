using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement; // For resetting the scene

public class RigidbodyManager : MonoBehaviour
{
    [Header("Rigidbody List")]
    [SerializeField] private List<Rigidbody> rigidbodies = new List<Rigidbody>();

    private void Start()
    {
        // Set all rigidbodies to kinematic at the start
        SetAllRigidbodiesKinematic(true);
    }

    /// <summary>
    /// Sets all rigidbodies in the list to be kinematic or non-kinematic.
    /// </summary>
    /// <param name="isKinematic">If true, sets all rigidbodies to kinematic; if false, sets them to non-kinematic.</param>
    private void SetAllRigidbodiesKinematic(bool isKinematic)
    {
        foreach (Rigidbody rb in rigidbodies)
        {
            if (rb != null)
            {
                rb.isKinematic = isKinematic;
            }
        }
    }

    /// <summary>
    /// Sets all rigidbodies in the list to be non-kinematic.
    /// This method can be called from the UI or other scripts.
    /// </summary>
    public void SetAllToNonKinematic()
    {
        SetAllRigidbodiesKinematic(false);
    }

    /// <summary>
    /// Resets the current scene.
    /// This method can be called from the UI or other scripts.
    /// </summary>
    public void ResetScene()
    {
        Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        // Works in Play mode even if the scene is not listed in the Build Settings
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.name);
#endif
    }
}
