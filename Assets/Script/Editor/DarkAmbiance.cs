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
        if (head == null || head.Find(HeadLamp.LampName) != null) return;
        Light lamp = HeadLamp.Attach(head); // même lampe que celle ajoutée en jeu
        Undo.RegisterCreatedObjectUndo(lamp.gameObject, "Lampe");
        Transform aura = head.Find(HeadLamp.AuraName);
        if (aura != null) Undo.RegisterCreatedObjectUndo(aura.gameObject, "Lampe");
    }
}
