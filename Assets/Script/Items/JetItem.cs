using System.Collections;
using UnityEngine;

/// <summary>
/// JET : sauve d'une chute. Utilisable seulement en l'air : pendant "duration" secondes
/// la chute est freinée, puis l'objet est retiré de l'inventaire (une charge consommée).
/// </summary>
public class JetItem : Item
{
    [Header("Jet")]
    [Tooltip("Durée du ralentissement (secondes).")]
    [SerializeField] private float duration = 2f;
    [Tooltip("Vitesse de chute maximum pendant le jet (m/s).")]
    [SerializeField] private float slowFallSpeed = 1.5f;
    [Tooltip("Force du freinage (m/s perdus par seconde). 25 = on passe de 30 m/s à 1,5 m/s en ~1 s.")]
    [SerializeField] private float brake = 25f;
    [SerializeField] private Color flameColor = new Color(1f, 0.55f, 0.1f);

    private float activeUntil;

    // La charge est retirée À LA FIN de l'effet (pas au moment de l'utilisation).
    protected override bool ConsumeOnUse => false;

    private bool IsActive => Time.time < activeUntil;

    protected override bool OnUse(ItemUseContext ctx)
    {
        ClimbingLocomotion loco = ctx.Locomotion;
        if (IsActive || loco == null || loco.IsClimbing || loco.IsGrounded) return false; // seulement en l'air

        loco.StartSlowFall(duration, slowFallSpeed, brake);
        activeUntil = Time.time + duration;
        StartCoroutine(Burn(loco.transform));
        return true;
    }

    private IEnumerator Burn(Transform player)
    {
        // Petite "flamme" sous le joueur pendant l'effet.
        GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(flame.GetComponent<Collider>());
        flame.name = "JetFlame";
        flame.transform.SetParent(player, false);
        flame.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        flame.GetComponent<Renderer>().material.color = flameColor;

        while (IsActive)
        {
            flame.transform.localScale = Vector3.one * Random.Range(0.15f, 0.25f); // ça "vacille"
            yield return null;
        }

        Destroy(flame);
        Consume(); // retire une charge -> l'objet quitte l'inventaire s'il n'en reste plus
    }

    public override string Status => IsActive ? $"actif {activeUntil - Time.time:0.0}s" : "en l'air seulement";
}
