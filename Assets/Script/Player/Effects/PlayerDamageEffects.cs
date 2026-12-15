using UnityEngine;

/// <summary>
/// EFFETS QUAND LE JOUEUR EST TOUCHÉ (à mettre sur le rig, à côté de PlayerHealth).
///
///  - Des MAINS NOIRES rampent depuis les bords de la vision puis s'effacent.
///  - Du SANG coule du haut de l'écran en transparence puis disparaît vite.
///  - Un FLASH rouge sur les bords.
///  - À la mort : tout devient noir jusqu'à la réapparition.
///  - En VR : les manettes vibrent.
///
/// Ça marche en PC ET en VR : les effets sont des plaques transparentes collées devant la caméra
/// (l'interface écran classique n'existe pas dans un casque).
///
/// Les textures sont fabriquées par code. Tu peux mettre les tiennes (faites dans Blender / un logiciel
/// de dessin) dans "Hands Texture" et "Blood Textures" : image PNG avec transparence.
/// Bonus : le canal VERT sert d'"ordre d'apparition" (0 = apparaît en premier, 1 = en dernier).
/// </summary>
[RequireComponent(typeof(PlayerHealth))]
public class PlayerDamageEffects : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("La caméra du joueur (CenterEyeAnchor). Trouvée automatiquement si vide.")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("Le shader Climbing/DamageOverlay (doit être assigné pour fonctionner dans un build).")]
    [SerializeField] private Shader overlayShader;

    [Header("Textures (optionnel : vide = générées par code)")]
    [SerializeField] private Texture2D handsTexture;
    [SerializeField] private Texture2D[] bloodTextures;

    [Header("Couleurs")]
    [SerializeField] private Color handsColor = new Color(0.02f, 0.01f, 0.02f, 1f);
    [SerializeField] private Color bloodColor = new Color(0.32f, 0f, 0.01f, 0.8f);
    [SerializeField] private Color flashColor = new Color(0.6f, 0f, 0f, 1f);

    [Header("Durées (secondes)")]
    [SerializeField] private float handsCreepTime = 0.15f;
    [SerializeField] private float handsHoldTime = 0.25f;
    [SerializeField] private float handsFadeTime = 0.5f;
    [SerializeField] private float bloodFlowTime = 1.0f;
    [SerializeField] private float bloodFadeTime = 0.6f;
    [SerializeField] private float flashTime = 0.35f;
    [SerializeField] private float deathFadeTime = 1.2f;

    [Header("Placement")]
    [Tooltip("Distance des plaques devant l'œil (m). Elles s'affichent par-dessus tout de toute façon.")]
    [SerializeField] private float overlayDistance = 0.3f;

    [Header("VR")]
    [SerializeField, Range(0f, 1f)] private float hapticStrength = 0.8f;
    [SerializeField] private float hapticDuration = 0.25f;

    // Une plaque = un quad + son matériau.
    private class Overlay
    {
        public Transform transform;
        public Material material;
        public float reveal, alpha;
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

    // Animation en cours
    private float hitTime = -999f, hitIntensity;
    private float bloodTime = -999f;
    private bool dead;
    private float deathTime;
    private float respawnTime = -999f;
    private float hapticUntil;

    /// <summary>Vrai tant qu'un effet est visible (pratique pour les tests).</summary>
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

        // Ordre d'affichage : sang (derrière) < flash < mains < noir (devant).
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
    //  Déclencheurs (appelables aussi depuis d'autres scripts, ex : aire d'essais)
    // ------------------------------------------------------------------

    /// <summary>Joue l'effet "touché". intensity entre 0 et 1.</summary>
    public void PlayHit(float intensity)
    {
        hitIntensity = Mathf.Clamp01(intensity);
        hitTime = Time.unscaledTime;
        bloodTime = Time.unscaledTime;

        // Une coulure de sang différente à chaque fois, parfois retournée gauche/droite.
        blood.material.mainTexture = bloodVariants[Random.Range(0, bloodVariants.Length)];
        bool flip = Random.value < 0.5f;
        blood.material.mainTextureScale = new Vector2(flip ? -1f : 1f, 1f);
        blood.material.mainTextureOffset = new Vector2(flip ? 1f : 0f, 0f);

        Vibrate(Mathf.Lerp(0.4f, 1f, hitIntensity));
    }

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
        if (hands == null) return; // plaques perdues (recompilation pendant le Play mode)
        float now = Time.unscaledTime;

        // --- Mains noires : rampent depuis les bords, restent un peu, s'effacent.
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

        // --- Sang : coule vers le bas, puis disparaît vite.
        float tb = now - bloodTime;
        blood.reveal = Mathf.Clamp01(tb / bloodFlowTime);
        float bloodFadeStart = bloodFlowTime * 0.6f;
        blood.alpha = dead ? 1f : 1f - Mathf.Clamp01((tb - bloodFadeStart) / bloodFadeTime);
        if (tb < 0f) blood.alpha = 0f;

        // --- Flash rouge sur les bords.
        flash.reveal = 1f;
        flash.alpha = Mathf.Lerp(0.35f, 0.75f, hitIntensity) * (1f - Mathf.Clamp01(th / flashTime));
        if (th < 0f) flash.alpha = 0f;

        // --- Fondu au noir (mort) puis retour.
        fade.reveal = 1f;
        if (dead) fade.alpha = Mathf.Clamp01((now - deathTime) / deathFadeTime);
        else fade.alpha = 1f - Mathf.Clamp01((now - respawnTime) / 0.8f);

        blood.Apply(); hands.Apply(); flash.Apply(); fade.Apply();
        PlaceOverlays();

        if (hapticUntil > 0f && now > hapticUntil) StopHaptics();
    }

    /// <summary>Les plaques suivent la caméra et couvrent tout son champ de vision.</summary>
    private void PlaceOverlays()
    {
        if (playerCamera == null) return;
        float h = 2f * overlayDistance * Mathf.Tan(playerCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.1f; // marge
        // En VR, camera.aspect = format de la fenêtre Game (les 2 yeux côte à côte, ~3.3) : beaucoup trop large,
        // les mains (qui arrivent par les bords) sortaient du champ. On prend le format d'UN œil.
        // Le champ de chaque œil est décalé vers l'extérieur : petite marge en plus sur la largeur.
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
    //  Vibrations (VR)
    // ------------------------------------------------------------------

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
