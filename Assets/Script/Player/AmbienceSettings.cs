using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A snapshot of the global lighting ambience: flat ambient colour, exponential-squared fog, reflection strength
/// and the "sun" (every directional light). Shared by the editor menus and by <see cref="DarkZone"/> at runtime.
/// </summary>
/// <remarks>
/// Two presets are provided: <see cref="Bright"/> (default look of the game) and <see cref="Dark"/>
/// (oppressive look, reserved for specific areas). Cameras use a solid background matching the fog colour,
/// so the horizon blends into the fog.
/// </remarks>
[System.Serializable]
public struct AmbienceSettings
{
    /// <summary>Flat ambient light colour.</summary>
    public Color ambient;
    /// <summary>Fog colour, also used as the cameras' background colour.</summary>
    public Color fogColor;
    /// <summary>Exponential-squared fog density.</summary>
    public float fogDensity;
    /// <summary>Environment reflection intensity.</summary>
    public float reflection;
    /// <summary>Colour of the directional lights.</summary>
    public Color sunColor;
    /// <summary>Intensity of the directional lights.</summary>
    public float sunIntensity;

    /// <summary>Default, readable ambience used by the whole game.</summary>
    public static AmbienceSettings Bright => new AmbienceSettings
    {
        ambient = new Color(0.32f, 0.32f, 0.36f),
        fogColor = new Color(0.35f, 0.36f, 0.4f),
        fogDensity = 0.012f,
        reflection = 0.6f,
        sunColor = new Color(1f, 0.96f, 0.9f),
        sunIntensity = 0.9f,
    };

    /// <summary>Dark ambience (short visibility, the headlamp becomes the main light source).</summary>
    public static AmbienceSettings Dark => new AmbienceSettings
    {
        ambient = new Color(0.045f, 0.045f, 0.065f),
        fogColor = new Color(0.015f, 0.015f, 0.025f),
        fogDensity = 0.045f,
        reflection = 0.3f,
        sunColor = new Color(0.55f, 0.6f, 0.85f),
        sunIntensity = 0.12f,
    };

    /// <summary>Linear interpolation between two ambiences (used for smooth transitions).</summary>
    public static AmbienceSettings Lerp(AmbienceSettings a, AmbienceSettings b, float t) => new AmbienceSettings
    {
        ambient = Color.Lerp(a.ambient, b.ambient, t),
        fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
        fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
        reflection = Mathf.Lerp(a.reflection, b.reflection, t),
        sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
        sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
    };

    /// <summary>Reads the current ambience from <see cref="RenderSettings"/> and the first directional light found.</summary>
    public static AmbienceSettings Capture(Light[] suns)
    {
        var s = new AmbienceSettings
        {
            ambient = RenderSettings.ambientLight,
            fogColor = RenderSettings.fogColor,
            fogDensity = RenderSettings.fog ? RenderSettings.fogDensity : 0f,
            reflection = RenderSettings.reflectionIntensity,
            sunColor = Color.white,
            sunIntensity = 0f,
        };
        if (suns != null && suns.Length > 0 && suns[0] != null)
        {
            s.sunColor = suns[0].color;
            s.sunIntensity = suns[0].intensity;
        }
        return s;
    }

    /// <summary>Returns every enabled directional light of the loaded scenes.</summary>
    public static Light[] FindSuns() =>
        System.Array.FindAll(Object.FindObjectsByType<Light>(FindObjectsSortMode.None), l => l.type == LightType.Directional);

    /// <summary>
    /// Applies this ambience to <see cref="RenderSettings"/>, to the given directional lights and to the given cameras
    /// (solid background in the fog colour). Null arrays are skipped.
    /// </summary>
    public void Apply(Light[] suns, Camera[] cameras)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ambient;
        RenderSettings.fog = fogDensity > 0f;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.fogColor = fogColor;
        RenderSettings.reflectionIntensity = reflection;

        if (suns != null)
            foreach (Light l in suns)
            {
                if (l == null) continue;
                l.color = sunColor;
                l.intensity = sunIntensity;
            }

        if (cameras != null)
            foreach (Camera c in cameras)
            {
                if (c == null) continue;
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = fogColor;
            }
    }
}
