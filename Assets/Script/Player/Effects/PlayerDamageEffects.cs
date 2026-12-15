using UnityEngine;

/// <summary>
/// Visual and haptic feedback when the player is hit or dies. Put on the rig, next to <see cref="PlayerHealth"/>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>DARK HANDS creep in from the edges of the view, then fade out.</item>
/// <item>BLOOD runs down from the top of the screen (semi-transparent), then disappears quickly.</item>
/// <item>A red FLASH (vignette) on the edges.</item>
/// <item>On death: everything fades to black until respawn.</item>
/// <item>In VR: the controllers vibrate.</item>
/// </list>
/// <para>
/// Works on PC AND in VR: effects are transparent quads attached in front of the camera
/// (classic screen-space UI does not exist in a headset). They use the <c>Climbing/DamageOverlay</c>
/// shader and are driven by the <see cref="PlayerHealth.Hit"/>, <see cref="PlayerHealth.Died"/> and
/// <see cref="PlayerHealth.Respawned"/> events. Timings use unscaled time.
/// </para>
/// <para>
/// Textures are generated in code by <see cref="DamageTextures"/>. You can provide your own (made in Blender
/// or a paint program) in "Hands Texture" and "Blood Textures": PNG images with transparency.
/// Bonus: the GREEN channel is used as the "reveal order" (0 = appears first, 1 = appears last).
/// </para>
/// </remarks>
[RequireComponent(typeof(PlayerHealth))]
public class PlayerDamageEffects : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The player's camera (CenterEyeAnchor). Found automatically if empty.")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("The Climbing/DamageOverlay shader (must be assigned to work in a build).")]
    [SerializeField] private Shader overlayShader;

    [Header("Textures (optional: empty = generated in code)")]
    [SerializeField] private Texture2D handsTexture;
    [SerializeField] private Texture2D[] bloodTextures;

    [Header("Colors")]
    [SerializeField] private Color handsColor = new Color(0.02f, 0.01f, 0.02f, 1f);
    [SerializeField] private Color bloodColor = new Color(0.32f, 0f, 0.01f, 0.8f);
    [SerializeField] private Color flashColor = new Color(0.6f, 0f, 0f, 1f);

    [Header("Durations (seconds)")]
    [SerializeField] private float handsCreepTime = 0.15f;
    [SerializeField] private float handsHoldTime = 0.25f;
    [SerializeField] private float handsFadeTime = 0.5f;
    [SerializeField] private float bloodFlowTime = 1.0f;
    [SerializeField] private float bloodFadeTime = 0.6f;
    [SerializeField] private float flashTime = 0.35f;
    [SerializeField] private float deathFadeTime = 1.2f;

    [Header("Placement")]
    [Tooltip("Distance of the overlay quads in front of the eye (m). They render on top of everything anyway.")]
    [SerializeField] private float overlayDistance = 0.3f;

    [Header("VR")]
    [SerializeField, Range(0f, 1f)] private float hapticStrength = 0.8f;
    [SerializeField] private float hapticDuration = 0.25f;

    // One overlay = a quad + its own material instance, with its animated reveal/alpha state.
    private class Overlay
    {
        public Transform transform;
        public Material material;
        public float reveal, alpha;
        // Pushes reveal/alpha to the material and hides the quad when fully transparent.
        public void Apply()
        {
            material.SetFloat("_Reveal", reveal);
            material.SetFloat("_Alpha", alpha);
            transform.gameObject.SetActive(alpha > 0.001f);
        }
    }

    private Overlay blood, hands, flash, fade;
    private Texture2D[] bloodVariants;
    private PlayerHealth health;

    // Current animation state (unscaled time stamps; -999 = never triggered)
    private float hitTime = -999f, hitIntensity;
    private float bloodTime = -999f;
    private bool dead;
    private float deathTime;
    private float respawnTime = -999f;
    private float hapticUntil;

    /// <summary>True while any effect is visible (handy for tests).</summary>
    public bool IsPlaying => hands.alpha > 0.001f || blood.alpha > 0.001f || flash.alpha > 0.001f || fade.alpha > 0.001f;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        if (playerCamera == null)
        {
            var inv = GetComponent<PlayerInventory>();
            playerCamera = inv != null && inv.Head != null ? inv.Head.GetComponent<Camera>() : null;
            if (playerCamera == null) playerCamera = Camera.main;
        }
        if (overlayShader == null) overlayShader = Shader.Find("Climbing/DamageOverlay");
        if (overlayShader == null) { Debug.LogError("[PlayerDamageEffects] Shader Climbing/DamageOverlay introuvable."); enabled = false; return; }

        Texture2D handsTex = handsTexture != null ? handsTexture : DamageTextures.Hands(512, 288, 7);
        bloodVariants = bloodTextures != null && bloodTextures.Length > 0
            ? bloodTextures
            : new[] { DamageTextures.Blood(256, 256, 11), DamageTextures.Blood(256, 256, 23), DamageTextures.Blood(256, 256, 37) };

        // Draw order: blood (back) < flash < hands < black (front).
        blood = CreateOverlay("Overlay_Sang", bloodVariants[0], bloodColor, 0);
        hands = CreateOverlay("Overlay_Mains", handsTex, handsColor, 2);
        flash = CreateOverlay("Overlay_Flash", DamageTextures.Vignette(128), flashColor, 1);
        fade  = CreateOverlay("Overlay_Noir", Texture2D.whiteTexture, Color.black, 3);
        fade.material.SetFloat("_Softness", 0.3f);
    }

    private void OnEnable()
    {
        if (health == null) return;
        health.Hit += OnHit;
        health.Died += OnDied;
        health.Respawned += OnRespawned;
    }

    private void OnDisable()
    {
        if (health == null) return;
        health.Hit -= OnHit;
        health.Died -= OnDied;
        health.Respawned -= OnRespawned;
        StopHaptics();
    }

    // ------------------------------------------------------------------
    //  Triggers (can also be called from other scripts, e.g. a test area)
    // ------------------------------------------------------------------

    /// <summary>Plays the "hit" effect (hands, blood, flash and vibration).</summary>
    /// <param name="intensity">Effect strength between 0 and 1 (how far the hands creep in, flash and vibration strength).</param>
    public void PlayHit(float intensity)
    {
        hitIntensity = Mathf.Clamp01(intensity);
        hitTime = Time.unscaledTime;
        bloodTime = Time.unscaledTime;

        // A different blood drip each time, randomly mirrored left/right.
        blood.material.mainTexture = bloodVariants[Random.Range(0, bloodVariants.Length)];
        bool flip = Random.value < 0.5f;
        blood.material.mainTextureScale = new Vector2(flip ? -1f : 1f, 1f);
        blood.material.mainTextureOffset = new Vector2(flip ? 1f : 0f, 0f);

        Vibrate(Mathf.Lerp(0.4f, 1f, hitIntensity));
    }

    // The hit direction is currently not used by the effects.
    private void OnHit(float intensity, Vector3 from) => PlayHit(intensity);

    private void OnDied()
    {
        dead = true;
        deathTime = Time.unscaledTime;
        PlayHit(1f);
        Vibrate(1f);
    }

    private void OnRespawned()
    {
        dead = false;
        respawnTime = Time.unscaledTime;
    }

    // ------------------------------------------------------------------
    //  Animation
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        if (hands == null) return; // overlays lost (script recompilation during Play mode)
        float now = Time.unscaledTime;

        // --- Dark hands: creep in from the edges, linger a little, fade out. Fully in while dead.
        float th = now - hitTime;
        float maxReveal = Mathf.Lerp(0.45f, 1f, hitIntensity);
        if (dead)
        {
            hands.reveal = Mathf.MoveTowards(hands.reveal, 1f, Time.unscaledDeltaTime / handsCreepTime);
            hands.alpha = 1f;
        }
        else
        {
            hands.reveal = Mathf.Clamp01(th / handsCreepTime) * maxReveal;
            hands.alpha = th < handsCreepTime + handsHoldTime ? 1f
                        : 1f - Mathf.Clamp01((th - handsCreepTime - handsHoldTime) / handsFadeTime);
            if (th < 0f) hands.alpha = 0f;
        }

        // --- Blood: runs down, then disappears quickly (starts fading at 60 % of the flow time).
        float tb = now - bloodTime;
        blood.reveal = Mathf.Clamp01(tb / bloodFlowTime);
        float bloodFadeStart = bloodFlowTime * 0.6f;
        blood.alpha = dead ? 1f : 1f - Mathf.Clamp01((tb - bloodFadeStart) / bloodFadeTime);
        if (tb < 0f) blood.alpha = 0f;

        // --- Red flash on the edges.
        flash.reveal = 1f;
        flash.alpha = Mathf.Lerp(0.35f, 0.75f, hitIntensity) * (1f - Mathf.Clamp01(th / flashTime));
        if (th < 0f) flash.alpha = 0f;

        // --- Fade to black (death), then back after respawn.
        fade.reveal = 1f;
        if (dead) fade.alpha = Mathf.Clamp01((now - deathTime) / deathFadeTime);
        else fade.alpha = 1f - Mathf.Clamp01((now - respawnTime) / 0.8f);

        blood.Apply(); hands.Apply(); flash.Apply(); fade.Apply();
        PlaceOverlays();

        if (hapticUntil > 0f && now > hapticUntil) StopHaptics();
    }

    /// <summary>Sizes the overlay quads (children of the camera) so they cover its whole field of view.</summary>
    private void PlaceOverlays()
    {
        if (playerCamera == null) return;
        float h = 2f * overlayDistance * Mathf.Tan(playerCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.1f; // margin
        // In VR, camera.aspect = the Game window format (both eyes side by side, ~3.3): far too wide,
        // the hands (coming in from the edges) ended up outside the view. Use the aspect of ONE eye instead.
        // Each eye's field of view is shifted outward: add a small extra margin on the width.
        float aspect = playerCamera.aspect;
        bool vr = UnityEngine.XR.XRSettings.isDeviceActive && UnityEngine.XR.XRSettings.eyeTextureHeight > 0;
        if (vr) aspect = 1.15f * UnityEngine.XR.XRSettings.eyeTextureWidth / (float)UnityEngine.XR.XRSettings.eyeTextureHeight;
        float w = h * Mathf.Max(aspect, 1f);
        foreach (Overlay o in new[] { blood, hands, flash, fade })
        {
            o.transform.localPosition = new Vector3(0f, 0f, overlayDistance);
            o.transform.localRotation = Quaternion.identity;
            o.transform.localScale = new Vector3(w, h, 1f);
        }
    }

    /// <summary>Creates a collider-less quad under the camera with its own overlay material.</summary>
    /// <param name="order">Draw order offset added to render queue 4000 (higher = drawn on top).</param>
    private Overlay CreateOverlay(string name, Texture tex, Color color, int order)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        DestroyImmediate(q.GetComponent<Collider>());
        q.name = name;
        q.transform.SetParent(playerCamera.transform, false);

        var r = q.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        var mat = new Material(overlayShader) { mainTexture = tex, renderQueue = 4000 + order };
        mat.SetColor("_Color", color);
        r.sharedMaterial = mat;

        var o = new Overlay { transform = q.transform, material = mat };
        o.Apply();
        return o;
    }

    // ------------------------------------------------------------------
    //  Haptics (VR)
    // ------------------------------------------------------------------

    /// <summary>Vibrates both Touch controllers for <c>hapticDuration</c> (stopped in LateUpdate).</summary>
    private void Vibrate(float strength)
    {
        if (hapticStrength <= 0f) return;
        float a = hapticStrength * strength;
        OVRInput.SetControllerVibration(1f, a, OVRInput.Controller.LTouch);
        OVRInput.SetControllerVibration(1f, a, OVRInput.Controller.RTouch);
        hapticUntil = Time.unscaledTime + hapticDuration;
    }

    private void StopHaptics()
    {
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        hapticUntil = 0f;
    }
}
