using System.Collections;
using UnityEngine;

/// <summary>
/// Jet: saves the player from a fall. Usable only in the air: for <c>duration</c> seconds
/// the fall is braked (via <see cref="ClimbingLocomotion.StartSlowFall"/>), then one charge is consumed
/// (removing the item from the inventory when none remain).
/// </summary>
public class JetItem : Item
{
    [Header("Jet")]
    [Tooltip("Duration of the slow-fall effect (seconds).")]
    [SerializeField] private float duration = 2f;
    [Tooltip("Maximum fall speed while the jet is active (m/s).")]
    [SerializeField] private float slowFallSpeed = 1.5f;
    [Tooltip("Braking strength (m/s lost per second). 25 = from 30 m/s down to 1.5 m/s in ~1 s.")]
    [SerializeField] private float brake = 25f;
    [SerializeField] private Color flameColor = new Color(1f, 0.55f, 0.1f);

    private float activeUntil;

    /// <summary>False: the charge is removed at the END of the effect (not when the item is used); see <c>Burn</c>.</summary>
    protected override bool ConsumeOnUse => false;

    private bool IsActive => Time.time < activeUntil;

    /// <inheritdoc />
    protected override bool OnUse(ItemUseContext ctx)
    {
        ClimbingLocomotion loco = ctx.Locomotion;
        if (IsActive || loco == null || loco.IsClimbing || loco.IsGrounded) return false; // airborne only

        loco.StartSlowFall(duration, slowFallSpeed, brake);
        activeUntil = Time.time + duration;
        StartCoroutine(Burn(loco.transform));
        return true;
    }

    /// <summary>Shows a flickering flame under the player while active, then consumes the charge.</summary>
    private IEnumerator Burn(Transform player)
    {
        // Small placeholder "flame" sphere under the player for the duration of the effect.
        GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(flame.GetComponent<Collider>());
        flame.name = "JetFlame";
        flame.transform.SetParent(player, false);
        flame.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        flame.GetComponent<Renderer>().material.color = flameColor;

        while (IsActive)
        {
            flame.transform.localScale = Vector3.one * Random.Range(0.15f, 0.25f); // random scale = flicker
            yield return null;
        }

        Destroy(flame);
        Consume(); // removes a charge -> the item leaves the inventory if none remain
    }

    /// <summary>"actif Xs" (active, time left) while braking; otherwise a reminder that it only works in the air.</summary>
    public override string Status => IsActive ? $"actif {activeUntil - Time.time:0.0}s" : "en l'air seulement";
}
