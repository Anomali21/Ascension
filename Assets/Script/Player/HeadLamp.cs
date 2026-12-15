using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// LAMPE FRONTALE : une lumière attachée à la vision du joueur (CenterEyeAnchor), pour voir dans le noir.
///
/// Rien à faire à la main : à chaque chargement de scène, si un joueur (ClimbingLocomotion) est présent
/// et que sa tête n'a pas encore de "Lampe frontale", elle est ajoutée automatiquement.
/// Si la lampe est déjà dans la scène (menu Escalade > Appliquer l'ambiance sombre), on garde celle-là :
/// tu peux donc la régler dans l'Inspector scène par scène.
/// </summary>
public static class HeadLamp
{
    public const string LampName = "Lampe frontale";
    public const string AuraName = "Lueur proche";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInScene(); // la première scène est déjà chargée
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => EnsureInScene();

    /// <summary>Ajoute la lampe sur la tête de chaque joueur de la scène, si elle manque.</summary>
    public static void EnsureInScene()
    {
        foreach (ClimbingLocomotion player in Object.FindObjectsByType<ClimbingLocomotion>(FindObjectsSortMode.None))
        {
            Transform head = player.transform.Find("TrackingSpace/CenterEyeAnchor");
            if (head == null && Camera.main != null && Camera.main.transform.IsChildOf(player.transform))
                head = Camera.main.transform;
            if (head != null) Attach(head);
        }
    }

    /// <summary>Crée la lampe (spot) + une petite lueur autour du joueur sous "head". Ne fait rien si elle existe.</summary>
    public static Light Attach(Transform head)
    {
        Transform existing = head.Find(LampName);
        if (existing != null) return existing.GetComponent<Light>();

        var go = new GameObject(LampName);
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
        lamp.renderMode = LightRenderMode.ForcePixel; // toujours prioritaire sur les autres lumières

        if (head.Find(AuraName) == null)
        {
            // Petite lumière autour du joueur pour voir ses mains et le mur tout proche.
            var aura = new GameObject(AuraName);
            aura.transform.SetParent(head, false);
            var p = aura.AddComponent<Light>();
            p.type = LightType.Point;
            p.color = new Color(1f, 0.85f, 0.7f);
            p.intensity = 0.6f;
            p.range = 2.5f;
            p.shadows = LightShadows.None;
        }
        return lamp;
    }
}
