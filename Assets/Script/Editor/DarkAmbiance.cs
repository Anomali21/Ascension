using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// AMBIANCE SOMBRE (menu Escalade > Appliquer l'ambiance sombre) pour la scène ouverte :
///  - pas de ciel : fond presque noir ;
///  - brume (fog) sombre : on ne voit pas loin, la hauteur devient angoissante ;
///  - lumière ambiante très faible + "lune" (lumière directionnelle) froide et faible ;
///  - une LAMPE FRONTALE sur la tête du joueur (spot chaud) : c'est la lumière principale.
///
/// Tout se règle ensuite à la main : Window > Rendering > Lighting (onglet Environment),
/// et la lumière "Lampe frontale" sous CenterEyeAnchor.
/// </summary>
public static class DarkAmbiance
{
    public static readonly Color FogColor = new Color(0.015f, 0.015f, 0.025f);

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

        // La "lune" : la lumière directionnelle de la scène, faible et bleutée.
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            Undo.RecordObject(l, "Ambiance");
            l.color = new Color(0.55f, 0.6f, 0.85f);
            l.intensity = 0.12f;
            l.shadows = LightShadows.Soft;
        }

        // Caméras du joueur : fond uni de la couleur de la brume.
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

    private static void AddHeadlamp()
    {
        var player = Object.FindFirstObjectByType<ClimbingLocomotion>();
        if (player == null) return;
        Transform head = player.transform.Find("TrackingSpace/CenterEyeAnchor");
        if (head == null) return;
        if (head.Find("Lampe frontale") != null) return;

        var go = new GameObject("Lampe frontale");
        Undo.RegisterCreatedObjectUndo(go, "Lampe");
        go.transform.SetParent(head, false);
        go.transform.localPosition = new Vector3(0f, 0.08f, 0.05f);
        var lamp = go.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.color = new Color(1f, 0.88f, 0.7f);
        lamp.intensity = 6f;
        lamp.range = 16f;
        lamp.spotAngle = 75f;
        lamp.innerSpotAngle = 35f;
        lamp.shadows = LightShadows.Hard; // ombres simples : moins coûteux sur Quest

        // Petite lumière autour du joueur pour voir ses mains et le mur tout proche.
        var aura = new GameObject("Lueur proche");
        aura.transform.SetParent(head, false);
        var p = aura.AddComponent<Light>();
        p.type = LightType.Point;
        p.color = new Color(1f, 0.85f, 0.7f);
        p.intensity = 0.6f;
        p.range = 2.5f;
        p.shadows = LightShadows.None;
    }
}
