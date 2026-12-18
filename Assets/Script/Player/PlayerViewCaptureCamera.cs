using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Mono "recording" camera that reproduces the player's point of view into a RenderTexture.
/// </summary>
/// <remarks>
/// <para>
/// In VR the player camera (CenterEyeAnchor) renders in stereo straight to the headset and its pose is updated by
/// the XR runtime just before rendering, so recording it directly gives a wrong or frozen image. This camera is a
/// regular (non-XR) camera: every frame, right before rendering, it copies the head pose of the
/// <see cref="Source"/> camera and renders into <see cref="Target"/>, which the Recorder records.
/// </para>
/// <para>
/// Head rotation is slightly smoothed (<see cref="rotationSmoothing"/>), like the "stabilised" casting of
/// headsets: small head jitters are filtered out so the video is comfortable to watch, while large head turns
/// are still followed. Position is copied as is. Set the smoothing to 0 to get the raw head rotation.
/// </para>
/// <para>Created and destroyed by the editor tool PlayerViewRecorder; it works the same in PC mode.</para>
/// </remarks>
[RequireComponent(typeof(Camera))]
public class PlayerViewCaptureCamera : MonoBehaviour
{
    [Tooltip("Rotation smoothing time (s). 0 = raw head rotation; 0.1-0.2 = stable video.")]
    [Range(0f, 0.5f)] public float rotationSmoothing = 0.12f;

    [Tooltip("Vertical field of view of the video (degrees). A headset sees ~90-100°, a flat video looks best around 70-80°.")]
    [Range(40f, 110f)] public float fieldOfView = 75f;

    [Tooltip("Keeps the horizon level (removes head roll), which is more comfortable on a flat screen.")]
    public bool removeRoll = true;

    /// <summary>Camera whose point of view is reproduced (the player's head).</summary>
    public Camera Source { get; private set; }

    /// <summary>Texture the view is rendered into.</summary>
    public RenderTexture Target { get; private set; }

    private Camera cam;
    private Quaternion smoothed;
    private bool initialised;

    /// <summary>
    /// Creates the capture camera for <paramref name="source"/>, rendering into a new <paramref name="width"/> x
    /// <paramref name="height"/> texture.
    /// </summary>
    public static PlayerViewCaptureCamera Create(Camera source, int width, int height)
    {
        var go = new GameObject("PlayerViewCaptureCamera");
        var cam = go.AddComponent<Camera>();
        cam.CopyFrom(source);                 // same culling mask, clear flags, background, clipping planes...
        cam.stereoTargetEye = StereoTargetEyeMask.None; // plain mono camera, never sent to the headset
        cam.targetDisplay = 0;
        cam.depth = source.depth - 1f;
        cam.tag = "Untagged";
        var srcData = source.GetComponent<UniversalAdditionalCameraData>();
        var data = cam.GetUniversalAdditionalCameraData();
        data.allowXRRendering = false; // render a normal image, not a stereo pair
        if (srcData != null)
        {
            data.renderPostProcessing = srcData.renderPostProcessing;
            data.antialiasing = srcData.antialiasing;
            data.renderShadows = srcData.renderShadows;
        }

        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "PlayerViewCapture", antiAliasing = 4 };
        rt.Create();
        cam.targetTexture = rt;

        var capture = go.AddComponent<PlayerViewCaptureCamera>();
        capture.cam = cam;
        capture.Source = source;
        capture.Target = rt;
        capture.Follow(true);
        return capture;
    }

    private void OnEnable() => Application.onBeforeRender += OnBeforeRender;

    private void OnDisable() => Application.onBeforeRender -= OnBeforeRender;

    private void OnDestroy()
    {
        if (Target != null) { Target.Release(); Destroy(Target); }
    }

    // onBeforeRender runs once per frame, after the XR runtime has written the latest head pose (OVRCameraRig
    // updates its anchors there) and after every LateUpdate in PC mode, so the video matches what the player sees.
    private void OnBeforeRender() => Follow(false);

    private void Follow(bool snap)
    {
        if (Source == null) { Destroy(gameObject); return; }
        if (cam == null) cam = GetComponent<Camera>();

        Transform head = Source.transform;
        Quaternion target = head.rotation;
        if (removeRoll)
        {
            Vector3 fwd = head.forward;
            if (Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) < 0.99f) target = Quaternion.LookRotation(fwd, Vector3.up);
        }

        if (snap || !initialised || rotationSmoothing <= 0f)
        {
            smoothed = target;
            initialised = true;
        }
        else
        {
            // Frame-rate independent exponential smoothing; a very fast head turn is followed faster so the
            // video never lags far behind the player.
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / rotationSmoothing);
            if (Quaternion.Angle(smoothed, target) > 30f) k = Mathf.Max(k, 0.35f);
            smoothed = Quaternion.Slerp(smoothed, target, k);
        }

        transform.SetPositionAndRotation(head.position, smoothed);
        cam.fieldOfView = fieldOfView;
    }
}
