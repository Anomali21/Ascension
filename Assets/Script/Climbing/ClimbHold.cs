using UnityEngine;

/// <summary>
/// PRISE D'ESCALADE (le "petit rocher" attrapable).
///
/// À mettre sur n'importe quel objet qu'on veut pouvoir attraper.
/// Ce script ne fait presque rien tout seul : il sert surtout d'ÉTIQUETTE.
/// Les mains (ClimbHand) cherchent les colliders autour d'elles, et si elles trouvent
/// un ClimbHold, elles savent qu'elles peuvent s'y accrocher.
///
/// Besoins :
///  - un Collider (Sphere, Box, Mesh convexe...). Conseil : cocher "Is Trigger"
///    pour que le corps du joueur passe à travers les petites prises au lieu de s'y cogner.
///  - un Renderer (optionnel) pour la surbrillance quand une main est assez proche.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ClimbHold : MonoBehaviour
{
    [Header("Surbrillance")]
    [Tooltip("Couleur affichée quand une main est assez proche pour attraper la prise.")]
    [SerializeField] private Color hoverColor = new Color(1f, 0.85f, 0.3f);

    [Tooltip("Couleur affichée quand une main tient la prise.")]
    [SerializeField] private Color grabbedColor = new Color(0.4f, 1f, 0.4f);

    [Header("Endurance")]
    [Tooltip("Multiplie la fatigue des mains sur cette prise. 1 = normal, 0.3 = prise reposante, 2 = prise difficile.")]
    [SerializeField] private float staminaDrainMultiplier = 1f;
    public float StaminaDrainMultiplier => staminaDrainMultiplier;

    // Le Renderer (l'objet visible) dont on change la couleur. Peut être sur un enfant.
    private Renderer rend;
    private Color baseColor;

    // Combien de mains survolent / tiennent cette prise (il y a 2 mains, donc ça peut valoir 0, 1 ou 2).
    private int hoverCount;
    private int grabCount;

    /// <summary>Vrai si au moins une main tient la prise.</summary>
    public bool IsGrabbed => grabCount > 0;

    private void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        // "rend.material" crée une COPIE du matériau pour cet objet uniquement :
        // changer sa couleur ne colore donc pas toutes les autres prises.
        if (rend != null) baseColor = rend.material.color;
    }

    // ---- Appelées par ClimbHand ----

    public void AddHover(int amount) { hoverCount = Mathf.Max(0, hoverCount + amount); RefreshColor(); }
    public void AddGrab(int amount)  { grabCount  = Mathf.Max(0, grabCount  + amount); RefreshColor(); }

    private void RefreshColor()
    {
        if (rend == null) return;
        if (grabCount > 0)       rend.material.color = grabbedColor;
        else if (hoverCount > 0) rend.material.color = hoverColor;
        else                     rend.material.color = baseColor;
    }
}
