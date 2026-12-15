using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Head lamp: a light attached to the player's view (CenterEyeAnchor), to see in the dark.
/// </summary>
/// <remarks>
/// <para>
/// Nothing to set up by hand: on every scene load, if a player (<see cref="ClimbingLocomotion"/>) is present
/// and its head has no lamp yet, one is added automatically (a spot light plus a small point-light aura).
/// </para>
/// <para>
/// If the lamp already exists in the scene (editor menu "Escalade &gt; Appliquer l'ambiance sombre"),
/// that one is kept, so it can be tuned in the Inspector on a per-scene basis.
/// Lamps are identified by GameObject name (<see cref="LampName"/>, <see cref="AuraName"/>).
/// </para>
/// </remarks>
public static class HeadLamp
{
    /// <summary>GameObject name of the spot light under the head (used to detect an existing lamp).</summary>
    public const string LampName = "Lampe frontale";
    /// <summary>GameObject name of the short-range point light around the player.</summary>
    public const string AuraName = "Lueur proche";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        // Unsubscribe first so the handler is never registered twice.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInScene(); // the first scene is already loaded
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => EnsureInScene();

    /// <summary>Adds the lamp to the head of every player in the loaded scenes, if missing.</summary>
    /// <remarks>
    /// The head is looked up at "TrackingSpace/CenterEyeAnchor" under the player, falling back to
    /// <see cref="Camera.main"/> when it is a child of the player.
    /// </remarks>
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

    /// <summary>
    /// Creates the lamp (spot light) and a small glow around the player under <paramref name="head"/>.
    /// Does nothing if the lamp already exists.
    /// </summary>
    /// <param name="head">The camera / head transform to attach the lights to.</param>
    /// <returns>The new or existing spot light.</returns>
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
        lamp.shadows = LightShadows.Hard; // hard shadows: cheaper on Quest
        lamp.renderMode = LightRenderMode.ForcePixel; // always takes priority over other lights

        if (head.Find(AuraName) == null)
        {
            // Small light around the player to see their hands and the nearby wall.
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
