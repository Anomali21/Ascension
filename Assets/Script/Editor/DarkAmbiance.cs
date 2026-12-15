using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Applies the dark ambiance to the currently open scene (menu Escalade > Appliquer l'ambiance sombre).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>No skybox: near-black background.</item>
/// <item>Dark exponential-squared fog: visibility is short, which makes height feel threatening.</item>
/// <item>Very low flat ambient light plus a weak, cold "moon" (the scene's directional light).</item>
/// <item>A HEADLAMP on the player's head (warm spot light): this is the main light source.</item>
/// </list>
/// Everything can then be tweaked by hand in Window > Rendering > Lighting (Environment tab)
/// and on the "Lampe frontale" light under CenterEyeAnchor.
/// </remarks>
public static class DarkAmbiance
{
    /// <summary>Fog colour, also used as the solid background colour of the cameras.</summary>
    public static readonly Color FogColor = new Color(0.015f, 0.015f, 0.025f);

    /// <summary>
    /// Configures render settings (skybox, ambient, fog, reflections), dims every directional light, sets every camera
    /// to a solid fog-coloured background and adds the headlamp to the player. Changes are undoable and mark the scene dirty.
    /// </summary>
    [MenuItem("Escalade/Appliquer l'ambiance sombre")]
    public static void Apply()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.045f, 0.045f, 0.065f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.045f;
        RenderSettings.fogColor = FogColor;
        RenderSettings.reflectionIntensity = 0.3f;

        // The "moon": the scene's directional light, weak and bluish.
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            Undo.RecordObject(l, "Ambiance");
            l.color = new Color(0.55f, 0.6f, 0.85f);
            l.intensity = 0.12f;
            l.shadows = LightShadows.Soft;
        }

        // Player cameras: solid background matching the fog colour.
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            Undo.RecordObject(c, "Ambiance");
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = FogColor;
        }

        AddHeadlamp();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[DarkAmbiance] Ambiance sombre appliquée.");
    }

    // Attaches the headlamp (and its aura) under the player's CenterEyeAnchor, unless it is already there.
    private static void AddHeadlamp()
    {
        var player = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (player == null) return;
        Transform head = player.transform.Find("TrackingSpace/CenterEyeAnchor");
        if (head == null || head.Find(HeadLamp.LampName) != null) return;
        Light lamp = HeadLamp.Attach(head); // Same lamp as the one added at runtime.
        Undo.RegisterCreatedObjectUndo(lamp.gameObject, "Lampe");
        Transform aura = head.Find(HeadLamp.AuraName);
        if (aura != null) Undo.RegisterCreatedObjectUndo(aura.gameObject, "Lampe");
    }
}
