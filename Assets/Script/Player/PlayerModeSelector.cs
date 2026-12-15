using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Chooses the control mode at startup: PC or VR (Auto = VR if a headset is detected).
/// Enables the matching input provider, sets the camera height and the tracking origin.
/// </summary>
/// <remarks>
/// Works with <see cref="PlayerController"/>, <see cref="PCInputProvider"/> and <see cref="VRInputProvider"/>.
/// Detection is deferred by one frame so the XR subsystem has time to start.
/// </remarks>
[RequireComponent(typeof(PlayerController))]
public class PlayerModeSelector : MonoBehaviour
{
    /// <summary>Requested control mode. <c>Auto</c> picks VR when an XR device is active.</summary>
    public enum Mode { Auto, PC, VR }

    [SerializeField] private Mode mode = Mode.Auto;

    [Header("Providers")]
    [SerializeField] private PCInputProvider pcInput;
    [SerializeField] private VRInputProvider vrInput;

    [Header("Rig")]
    [Tooltip("Parent of the camera. In PC mode it is placed at eye height; in VR it stays on the floor (the headset provides the height).")]
    [SerializeField] private Transform cameraOffset;
    [SerializeField] private float pcEyeHeight = 1.6f;
    [Tooltip("Objects active only in VR (hands/controllers...).")]
    [SerializeField] private GameObject[] vrOnlyObjects;
    [Tooltip("Components active only in VR (e.g. the camera's TrackedPoseDriver).")]
    [SerializeField] private Behaviour[] vrOnlyComponents;

    /// <summary>True once VR mode has been applied; false in PC mode.</summary>
    public bool IsVR { get; private set; }

    private void Awake()
    {
        // Nothing is active until the mode has been chosen.
        if (pcInput != null) pcInput.enabled = false;
        if (vrInput != null) vrInput.enabled = false;
    }

    private IEnumerator Start()
    {
        // Give the XR subsystem one frame to start before detecting the headset.
        yield return null;
        bool vr = mode == Mode.VR || (mode == Mode.Auto && XRSettings.isDeviceActive);
        Apply(vr);
    }

    /// <summary>
    /// Switches to VR or PC mode: toggles the input providers, camera offset, VR-only objects/components,
    /// sets the floor tracking origin in VR and plugs the provider into <see cref="PlayerController"/>.
    /// </summary>
    /// <param name="vr">True for VR mode, false for PC mode.</param>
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

    /// <summary>Asks the XR runtime for "floor" tracking (the camera gets the player's real height).</summary>
    private static void SetFloorTrackingOrigin()
    {
        var subsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (var s in subsystems) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
    }
}
