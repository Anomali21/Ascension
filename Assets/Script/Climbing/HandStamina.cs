using UnityEngine;

/// <summary>
/// ENDURANCE D'UNE MAIN (à mettre à côté de ClimbHand, sur LeftHandAnchor / RightHandAnchor).
/// Si elle manque, ClimbHand l'ajoute tout seul au démarrage.
///
///  - Quand la main tient une prise, l'endurance BAISSE (plus vite si c'est la seule main accrochée).
///  - Quand la main ne tient rien, elle REMONTE.
///  - À 0 : la main lâche toute seule et ne peut plus attraper tant qu'elle n'a pas récupéré un peu.
///  - La couleur de la main montre l'endurance : vert = pleine, jaune = moitié, rouge = vide
///    (et elle clignote quand la main est épuisée).
///
/// D'autres scripts peuvent aussi la modifier : Damage() (monstre), Restore().
/// </summary>
public class HandStamina : MonoBehaviour
{
    [Header("Endurance (1 = pleine, 0 = vide)")]
    [Tooltip("Endurance perdue par seconde quand CETTE main est la seule accrochée.")]
    [SerializeField] private float drainOneHand = 1f / 8f;      // ~8 s suspendu à une main

    [Tooltip("Endurance perdue par seconde par main quand les DEUX mains sont accrochées.")]
    [SerializeField] private float drainTwoHands = 1f / 20f;    // ~20 s à deux mains

    [Tooltip("Endurance regagnée par seconde quand la main ne tient rien.")]
    [SerializeField] private float regenPerSecond = 0.25f;      // ~4 s pour tout récupérer

    [Tooltip("Une main épuisée (0) ne peut plus attraper avant d'être remontée à cette valeur.")]
    [SerializeField, Range(0f, 1f)] private float regrabThreshold = 0.25f;

    [Header("Couleur de la main")]
    [Tooltip("Couleur selon l'endurance : à gauche = vide, à droite = pleine.")]
    [SerializeField] private Gradient colorByStamina = DefaultGradient();

    [Tooltip("Le rendu à colorer. Si vide, une petite sphère est créée automatiquement.")]
    [SerializeField] private Renderer visual;

    [SerializeField] private float visualSize = 0.06f;

    // ---- État ----
    private float stamina = 1f;
    private bool exhausted;          // tombée à 0, pas encore assez récupérée
    private ClimbHand hand;
    private MaterialPropertyBlock block;

    /// <summary>Endurance actuelle entre 0 et 1.</summary>
    public float Value => stamina;

    /// <summary>Vrai si la main est épuisée (elle ne peut pas attraper).</summary>
    public bool IsExhausted => exhausted;

    /// <summary>La main peut-elle attraper quelque chose ?</summary>
    public bool CanGrab => !exhausted;

    private void Awake()
    {
        hand = GetComponent<ClimbHand>();
        // No sphere when a HandVisual draws the hand (stamina is shown as the hand tint instead).
        if (visual == null && GetComponent<HandVisual>() == null) visual = CreateSphere();
        block = new MaterialPropertyBlock();
    }

    /// <summary>
    /// Appelé chaque frame par ClimbHand.
    /// grabbing = la main tient une prise ; bothHands = l'autre main tient aussi ;
    /// drainMultiplier = vient de la prise (ex : un rebord plat fatigue moins).
    /// </summary>
    public void Tick(float dt, bool grabbing, bool bothHands, float drainMultiplier)
    {
        if (grabbing)
            stamina -= (bothHands ? drainTwoHands : drainOneHand) * drainMultiplier * dt;
        else
            stamina += regenPerSecond * dt;

        stamina = Mathf.Clamp01(stamina);

        if (stamina <= 0f) exhausted = true;
        else if (exhausted && stamina >= regrabThreshold) exhausted = false;

        RefreshVisual();
    }

    /// <summary>Retire de l'endurance (ex : coup de monstre). 0.3 = 30 %.</summary>
    public void Damage(float amount)
    {
        stamina = Mathf.Clamp01(stamina - amount);
        if (stamina <= 0f) exhausted = true;
        RefreshVisual();
    }

    /// <summary>Rend de l'endurance (soin, bonus...). 0.5 = 50 %.</summary>
    public void Restore(float amount)
    {
        stamina = Mathf.Clamp01(stamina + amount);
        if (exhausted && stamina >= regrabThreshold) exhausted = false;
        RefreshVisual();
    }

    /// <summary>Remet l'endurance au maximum (respawn).</summary>
    public void Refill() => Restore(1f);

    // ------------------------------------------------------------------
    //  Visuel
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

    private void RefreshVisual()
    {
        if (visual == null) return;
        Color c = colorByStamina.Evaluate(stamina);
        // Épuisée : clignote entre rouge et noir.
        if (exhausted && Mathf.Repeat(Time.time * 4f, 1f) > 0.5f) c = Color.black;

        // MaterialPropertyBlock : change la couleur sans créer de copie du matériau.
        if (block == null) block = new MaterialPropertyBlock(); // perdu si on recompile pendant le Play mode
        visual.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c); // URP
        block.SetColor("_Color", c);     // Built-in / autres shaders
        visual.SetPropertyBlock(block);

        // La sphère grossit un peu quand une prise est à portée : on sait qu'on peut attraper.
        float scale = hand != null && hand.HasHoverTarget && !hand.IsGrabbing ? 1.4f : 1f;
        visual.transform.localScale = Vector3.one * visualSize * scale;
    }

    private Renderer CreateSphere()
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "HandStaminaVisual";
        Destroy(sphere.GetComponent<Collider>()); // juste visuel : pas de collision
        sphere.transform.SetParent(transform, false);
        sphere.transform.localScale = Vector3.one * visualSize;
        return sphere.GetComponent<Renderer>();
    }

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
