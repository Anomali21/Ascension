using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor menus that apply a global ambience preset (<see cref="AmbienceSettings"/>) to the currently open scene.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>Ascension > Apply the bright ambience</b>: the game's default, readable look (<see cref="AmbienceSettings.Bright"/>).</item>
/// <item><b>Ascension > Apply the dark ambience</b>: dark fog, near-black background, weak cold "moon"
/// (<see cref="AmbienceSettings.Dark"/>). To darken only part of a level, prefer a <see cref="DarkZone"/>
/// (MapKit prefab <c>Zone_Sombre</c>).</item>
/// </list>
/// Both add the headlamp to the player if missing. Everything can then be tweaked by hand in
/// Window > Rendering > Lighting (Environment tab) and on the "Lampe frontale" light under CenterEyeAnchor.
/// </remarks>
public static class DarkAmbiance
{
    /// <summary>Fog colour of the dark preset, also used as the cameras' background colour.</summary>
    public static Color FogColor => AmbienceSettings.Dark.fogColor;

    /// <summary>Applies the dark preset to the open scene (undoable, marks the scene dirty).</summary>
    [MenuItem("Ascension/Apply the dark ambience")]
    public static void Apply() => ApplyPreset(AmbienceSettings.Dark, "dark");

    /// <summary>Applies the bright preset to the open scene (undoable, marks the scene dirty).</summary>
    [MenuItem("Ascension/Apply the bright ambience")]
    public static void ApplyBright() => ApplyPreset(AmbienceSettings.Bright, "bright");

    // Records undo on the affected lights/cameras, applies the preset, removes the skybox and adds the headlamp.
    private static void ApplyPreset(AmbienceSettings preset, string label)
    {
        Light[] suns = AmbienceSettings.FindSuns();
        Camera[] cams = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        foreach (Light l in suns) Undo.RecordObject(l, "Ambience");
        foreach (Camera c in cams) Undo.RecordObject(c, "Ambience");

        RenderSettings.skybox = null;
        preset.Apply(suns, cams);
        foreach (Light l in suns) l.shadows = LightShadows.Soft;

        AddHeadlamp();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[DarkAmbiance] {label} ambience applied.");
    }

    // Attaches the headlamp (and its aura) under the player's CenterEyeAnchor, unless it is already there.
    private static void AddHeadlamp()
    {
        var player = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (player == null) return;
        Transform head = player.transform.Find("TrackingSpace/CenterEyeAnchor");
        if (head == null || head.Find(HeadLamp.LampName) != null) return;
        Light lamp = HeadLamp.Attach(head); // Same lamp as the one added at runtime.
        Undo.RegisterCreatedObjectUndo(lamp.gameObject, "Lamp");
        Transform aura = head.Find(HeadLamp.AuraName);
        if (aura != null) Undo.RegisterCreatedObjectUndo(aura.gameObject, "Lamp");
    }
}
