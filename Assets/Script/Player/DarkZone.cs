using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Volume that switches the global ambience to <see cref="AmbienceSettings.Dark"/> while the player's head is inside it,
/// with a smooth fade in and out. The rest of the scene keeps its own (bright) ambience.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>The volume is the attached <see cref="BoxCollider"/> (forced to trigger, so it never blocks the player).
/// Rotated and scaled boxes are supported.</item>
/// <item>Works in hand-built scenes and inside campaign chunk prefabs (zones spawned at runtime register themselves).</item>
/// <item>A single hidden <see cref="Driver"/> per scene does the blending; the scene's ambience is captured
/// when the first zone appears and restored when the player leaves every zone.</item>
/// </list>
/// </remarks>
[RequireComponent(typeof(BoxCollider))]
public class DarkZone : MonoBehaviour
{
    [Tooltip("Duration (seconds) of the fade between the normal and the dark ambience.")]
    public float fadeTime = 1.5f;

    private static readonly List<DarkZone> Zones = new List<DarkZone>();
    private BoxCollider box;

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

    private void OnEnable()
    {
        Zones.Add(this);
        Driver.Ensure();
    }

    private void OnDisable() => Zones.Remove(this);

    /// <summary>True when the world-space point lies inside this zone's box.</summary>
    public bool Contains(Vector3 worldPoint)
    {
        if (box == null) return false;
        Vector3 local = transform.InverseTransformPoint(worldPoint) - box.center;
        Vector3 half = box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private void OnDrawGizmos()
    {
        var b = GetComponent<BoxCollider>();
        if (b == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.1f, 0.1f, 0.3f, 0.25f);
        Gizmos.DrawCube(b.center, b.size);
        Gizmos.color = new Color(0.3f, 0.3f, 0.8f, 0.8f);
        Gizmos.DrawWireCube(b.center, b.size);
    }

    /// <summary>
    /// Per-scene blender: each frame, checks whether the main camera is inside any <see cref="DarkZone"/> and moves
    /// the ambience towards dark (inside) or back to the captured scene ambience (outside).
    /// </summary>
    private class Driver : MonoBehaviour
    {
        private static Driver instance;
        private AmbienceSettings sceneAmbience;
        private Light[] suns;
        private float darkness; // 0 = scene ambience, 1 = fully dark
        private float applied = -1f;

        /// <summary>Creates the driver for the active scene if it does not exist yet.</summary>
        public static void Ensure()
        {
            if (instance != null || !Application.isPlaying) return;
            var go = new GameObject("DarkZone_Driver") { hideFlags = HideFlags.HideInHierarchy };
            instance = go.AddComponent<Driver>();
        }

        private void Awake()
        {
            suns = AmbienceSettings.FindSuns();
            sceneAmbience = AmbienceSettings.Capture(suns);
        }

        private void Update()
        {
            Camera cam = Camera.main;
            bool inside = false;
            float fade = 1.5f;
            if (cam != null)
            {
                Vector3 head = cam.transform.position;
                foreach (DarkZone z in Zones)
                    if (z.Contains(head)) { inside = true; fade = z.fadeTime; break; }
            }

            darkness = Mathf.MoveTowards(darkness, inside ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, fade));
            if (Mathf.Approximately(darkness, applied)) return;
            applied = darkness;
            float t = Mathf.SmoothStep(0f, 1f, darkness);
            AmbienceSettings.Lerp(sceneAmbience, AmbienceSettings.Dark, t)
                .Apply(suns, Camera.allCameras);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
