using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

/// <summary>
/// Records the player's point of view to an MP4 video (1920x1080, 30 fps) with the Unity Recorder package.
/// </summary>
/// <remarks>
/// <para>
/// <b>Ascension > Recording > Start - stop recording the player view (F9)</b>: in Play mode, records what the
/// player sees until F9 is pressed again or Play mode ends. Works in PC mode and with a headset (Quest Link).
/// </para>
/// <para>
/// The headset camera cannot be recorded directly (stereo, pose written just before rendering), so a
/// <see cref="PlayerViewCaptureCamera"/> follows the player's head (rotation slightly stabilised, horizon kept
/// level) and renders into a RenderTexture that the Recorder encodes. Tune <see cref="RotationSmoothing"/> and
/// <see cref="FieldOfView"/> below. IMGUI overlays (PC help text, PC inventory bar) are not recorded;
/// world-space elements (menus, VR inventory, hands, items) are.
/// Videos go to <c>Recordings/</c> at the project root, which is not versioned.
/// </para>
/// </remarks>
public static class PlayerViewRecorder
{
    private const string MenuToggle = "Ascension/Recording/Start - stop recording the player view _F9";
    private const int Fps = 30;

    /// <summary>Head rotation smoothing of the video (s). 0 = raw head rotation.</summary>
    public static float RotationSmoothing = 0.12f;
    /// <summary>Vertical field of view of the video (degrees).</summary>
    public static float FieldOfView = 75f;

    private static RecorderController controller;
    private static PlayerViewCaptureCamera captureCamera;

    /// <summary>Folder that receives the videos (project root / Recordings).</summary>
    public static string OutputFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings"));

    /// <summary>True while a recording is running.</summary>
    public static bool IsRecording => controller != null && controller.IsRecording();

    /// <summary>Full path (without extension) of the last started recording.</summary>
    public static string LastOutput { get; private set; }

    [MenuItem(MenuToggle, priority = 0)]
    private static void Toggle()
    {
        if (IsRecording) Stop();
        else Start();
    }

    [MenuItem("Ascension/Recording/Open the Recordings folder", priority = 1)]
    private static void OpenFolder()
    {
        Directory.CreateDirectory(OutputFolder);
        EditorUtility.RevealInFinder(OutputFolder + Path.DirectorySeparatorChar);
    }

    /// <summary>Starts recording the player view to <c>Recordings/&lt;fileName&gt;.mp4</c>.</summary>
    /// <param name="fileName">File name without extension; null = <c>Player_&lt;date&gt;_&lt;time&gt;</c>.</param>
    /// <returns>False if not in Play mode or if the recording could not start.</returns>
    public static bool Start(string fileName = null)
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[Recorder] Enter Play mode first."); return false; }
        if (IsRecording) Stop();

        Camera head = FindPlayerCamera();
        if (head == null) { Debug.LogError("[Recorder] No player camera (MainCamera) found."); return false; }
        captureCamera = PlayerViewCaptureCamera.Create(head, 1920, 1080);
        captureCamera.rotationSmoothing = RotationSmoothing;
        captureCamera.fieldOfView = FieldOfView;

        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "Player view";
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
        };
        movie.CaptureAudio = false;
        movie.ImageInputSettings = new RenderTextureInputSettings
        {
            RenderTexture = captureCamera.Target,
            OutputWidth = 1920,
            OutputHeight = 1080,
        };
        Directory.CreateDirectory(OutputFolder);
        LastOutput = Path.Combine(OutputFolder, fileName ?? "Player_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        movie.OutputFile = LastOutput; // the Recorder adds the .mp4 extension

        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        settings.AddRecorderSettings(movie);
        settings.SetRecordModeToManual();
        settings.FrameRatePlayback = FrameRatePlayback.Constant;
        settings.FrameRate = Fps;
        settings.CapFrameRate = true;

        controller = new RecorderController(settings);
        controller.PrepareRecording();
        if (!controller.StartRecording())
        {
            Debug.LogError("[Recorder] Could not start the recording.");
            controller = null;
            DestroyCaptureCamera();
            return false;
        }

        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Debug.Log($"[Recorder] Recording the player view: {LastOutput}.mp4 (F9 to stop)");
        return true;
    }

    /// <summary>Stops the current recording (the file is finalised).</summary>
    public static void Stop()
    {
        if (controller == null) { DestroyCaptureCamera(); return; }
        if (controller.IsRecording()) controller.StopRecording();
        controller = null;
        DestroyCaptureCamera();
        Debug.Log($"[Recorder] Saved {LastOutput}.mp4");
    }

    // The player's head camera: the enabled MainCamera, else the OVR rig's centre eye.
    private static Camera FindPlayerCamera()
    {
        if (Camera.main != null) return Camera.main;
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (c.isActiveAndEnabled && c.name == "CenterEyeAnchor") return c;
        return null;
    }

    private static void DestroyCaptureCamera()
    {
        if (captureCamera != null) Object.Destroy(captureCamera.gameObject);
        captureCamera = null;
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingPlayMode) Stop();
    }
}
