using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Choisit le mode de contrôle au démarrage : PC ou VR (Auto = VR si un casque est détecté).
/// Active le bon provider, règle la hauteur de la caméra et le tracking.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerModeSelector : MonoBehaviour
{
    public enum Mode { Auto, PC, VR }

    [SerializeField] private Mode mode = Mode.Auto;

    [Header("Providers")]
    [SerializeField] private PCInputProvider pcInput;
    [SerializeField] private VRInputProvider vrInput;

    [Header("Rig")]
    [Tooltip("Parent de la caméra. En PC il est placé à hauteur des yeux ; en VR il reste au sol (le casque donne la hauteur).")]
    [SerializeField] private Transform cameraOffset;
    [SerializeField] private float pcEyeHeight = 1.6f;
    [Tooltip("Objets actifs seulement en VR (mains/manettes...).")]
    [SerializeField] private GameObject[] vrOnlyObjects;
    [Tooltip("Composants actifs seulement en VR (ex : TrackedPoseDriver de la caméra).")]
    [SerializeField] private Behaviour[] vrOnlyComponents;

    public bool IsVR { get; private set; }

    private void Awake()
    {
        // Rien n'est actif tant que le mode n'est pas choisi.
        if (pcInput != null) pcInput.enabled = false;
        if (vrInput != null) vrInput.enabled = false;
    }

    private IEnumerator Start()
    {
        // Laisse un frame au sous-système XR pour démarrer avant de détecter le casque.
        yield return null;
        bool vr = mode == Mode.VR || (mode == Mode.Auto && XRSettings.isDeviceActive);
        Apply(vr);
    }

    public void Apply(bool vr)
    {
        IsVR = vr;
        if (pcInput != null) pcInput.enabled = !vr;
        if (vrInput != null) vrInput.enabled = vr;

        if (cameraOffset != null)
            cameraOffset.localPosition = new Vector3(0f, vr ? 0f : pcEyeHeight, 0f);

        if (vr) SetFloorTrackingOrigin();

        if (vrOnlyObjects != null) foreach (var go in vrOnlyObjects) if (go != null) go.SetActive(vr);
        if (vrOnlyComponents != null) foreach (var c in vrOnlyComponents) if (c != null) c.enabled = vr;

        GetComponent<PlayerController>().SetInputProvider(vr ? (IPlayerInputProvider)vrInput : pcInput);
        Debug.Log($"[PlayerModeSelector] Mode {(vr ? "VR" : "PC")} activé.");
    }

    /// <summary>Demande au runtime XR un tracking "sol" (la caméra prend la vraie hauteur du joueur).</summary>
    private static void SetFloorTrackingOrigin()
    {
        var subsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (var s in subsystems) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
    }
}
