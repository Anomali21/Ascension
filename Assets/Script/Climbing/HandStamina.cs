using UnityEngine;

/// <summary>
/// Stamina of one hand. Put next to <see cref="ClimbHand"/> on LeftHandAnchor / RightHandAnchor;
/// if missing, ClimbHand adds it automatically at startup.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>While the hand holds something, stamina DRAINS (faster if it is the only attached hand).</item>
/// <item>While the hand holds nothing, stamina RECOVERS.</item>
/// <item>At 0 the hand lets go on its own and cannot grab again until it has recovered up to
/// <c>regrabThreshold</c>.</item>
/// <item>Optional built-in visual: a small sphere colored by stamina (green = full, yellow = half,
/// red = empty, blinking when exhausted). It is not created / is removed when a <see cref="HandVisual"/>
/// is present, which shows stamina as the hand tint instead.</item>
/// </list>
/// Other scripts can also modify stamina through <see cref="Damage"/> (monsters), <see cref="Restore"/>
/// and <see cref="Refill"/>.
/// </remarks>
public class HandStamina : MonoBehaviour
{
    [Header("Stamina (1 = full, 0 = empty)")]
    [Tooltip("Stamina lost per second when THIS hand is the only one attached.")]
    [SerializeField] private float drainOneHand = 1f / 8f;      // ~8 s hanging from one hand

    [Tooltip("Stamina lost per second per hand when BOTH hands are attached.")]
    [SerializeField] private float drainTwoHands = 1f / 20f;    // ~20 s with both hands

    [Tooltip("Stamina regained per second when the hand holds nothing.")]
    [SerializeField] private float regenPerSecond = 0.25f;      // ~4 s for a full recovery

    [Tooltip("An exhausted hand (0) cannot grab again until it has recovered to this value.")]
    [SerializeField, Range(0f, 1f)] private float regrabThreshold = 0.25f;

    [Header("Hand Color")]
    [Tooltip("Color by stamina: left = empty, right = full.")]
    [SerializeField] private Gradient colorByStamina = DefaultGradient();

    [Tooltip("The renderer to color. If empty, a small sphere is created automatically (unless a HandVisual is present).")]
    [SerializeField] private Renderer visual;

    [SerializeField] private float visualSize = 0.06f;

    // ---- State ----
    private float stamina = 1f;
    private bool exhausted;          // dropped to 0 and not recovered enough yet
    private ClimbHand hand;
    private MaterialPropertyBlock block;

    /// <summary>Current stamina, between 0 and 1.</summary>
    public float Value => stamina;

    /// <summary>True if the hand is exhausted (it cannot grab).</summary>
    public bool IsExhausted => exhausted;

    /// <summary>Whether the hand is allowed to grab something.</summary>
    public bool CanGrab => !exhausted;

    private void Awake()
    {
        hand = GetComponent<ClimbHand>();
        // No sphere when a HandVisual draws the hand (stamina is shown as the hand tint instead).
        if (visual == null && GetComponent<HandVisual>() == null) visual = CreateSphere();
        block = new MaterialPropertyBlock();
    }

    /// <summary>
    /// Updates stamina for this frame. Called every frame by <see cref="ClimbHand"/>.
    /// </summary>
    /// <param name="dt">Frame delta time in seconds.</param>
    /// <param name="grabbing">True if the hand is holding something (drain), otherwise it recovers.</param>
    /// <param name="bothHands">True if the other hand is also holding (slower drain).</param>
    /// <param name="drainMultiplier">Comes from the held hold/surface (e.g. a flat ledge is less tiring).</param>
    public void Tick(float dt, bool grabbing, bool bothHands, float drainMultiplier)
    {
        if (grabbing)
            stamina -= (bothHands ? drainTwoHands : drainOneHand) * drainMultiplier * dt;
        else
            stamina += regenPerSecond * dt;

        stamina = Mathf.Clamp01(stamina);

        // Hysteresis: exhausted at 0, usable again only once above regrabThreshold.
        if (stamina <= 0f) exhausted = true;
        else if (exhausted && stamina >= regrabThreshold) exhausted = false;

        RefreshVisual();
    }

    /// <summary>Removes stamina (e.g. a monster hit).</summary>
    /// <param name="amount">Fraction of full stamina to remove (0.3 = 30 %).</param>
    public void Damage(float amount)
    {
        stamina = Mathf.Clamp01(stamina - amount);
        if (stamina <= 0f) exhausted = true;
        RefreshVisual();
    }

    /// <summary>Gives stamina back (healing, bonus...).</summary>
    /// <param name="amount">Fraction of full stamina to restore (0.5 = 50 %).</param>
    public void Restore(float amount)
    {
        stamina = Mathf.Clamp01(stamina + amount);
        if (exhausted && stamina >= regrabThreshold) exhausted = false;
        RefreshVisual();
    }

    /// <summary>Resets stamina to full (used on respawn).</summary>
    public void Refill() => Restore(1f);

    // ------------------------------------------------------------------
    //  Visual
    // ------------------------------------------------------------------

    /// <summary>
    /// Removes the built-in stamina sphere. Called by <see cref="HandVisual"/>, which shows stamina
    /// on the hand model instead (the stamina value itself keeps working).
    /// </summary>
    public void DisableBuiltInVisual()
    {
        if (visual != null && visual.name == "HandStaminaVisual") Destroy(visual.gameObject);
        visual = null;
    }

    /// <summary>Colors and scales the built-in visual according to stamina and hover state.</summary>
    private void RefreshVisual()
    {
        if (visual == null) return;
        Color c = colorByStamina.Evaluate(stamina);
        // Exhausted: blink between red and black.
        if (exhausted && Mathf.Repeat(Time.time * 4f, 1f) > 0.5f) c = Color.black;

        // MaterialPropertyBlock: changes the color without creating a material copy.
        if (block == null) block = new MaterialPropertyBlock(); // lost on script recompilation during Play mode
        visual.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c); // URP
        block.SetColor("_Color", c);     // Built-in / other shaders
        visual.SetPropertyBlock(block);

        // The sphere grows a little when a hold is in reach, so the player knows they can grab.
        float scale = hand != null && hand.HasHoverTarget && !hand.IsGrabbing ? 1.4f : 1f;
        visual.transform.localScale = Vector3.one * visualSize * scale;
    }

    /// <summary>Creates the fallback stamina sphere as a child of the hand.</summary>
    private Renderer CreateSphere()
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "HandStaminaVisual";
        Destroy(sphere.GetComponent<Collider>()); // visual only: no collision
        sphere.transform.SetParent(transform, false);
        sphere.transform.localScale = Vector3.one * visualSize;
        return sphere.GetComponent<Renderer>();
    }

    /// <summary>Default stamina gradient: red (empty) -> yellow (half) -> green (full).</summary>
    private static Gradient DefaultGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.15f, 0.1f), 0f),
                    new GradientColorKey(new Color(1f, 0.85f, 0.1f), 0.5f),
                    new GradientColorKey(new Color(0.2f, 1f, 0.3f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }
}
