using UnityEngine;

/// <summary>
/// CANNE : redonne de l'endurance aux deux mains d'un coup.
/// Réutilisable (charges infinies par défaut), avec un temps de recharge.
/// </summary>
public class StaminaCaneItem : Item
{
    [Header("Canne")]
    [Tooltip("Endurance rendue à chaque main (0.6 = 60 %).")]
    [SerializeField, Range(0f, 1f)] private float restoreAmount = 0.6f;

    protected override bool OnUse(ItemUseContext ctx)
    {
        PlayerInventory inv = ctx.Inventory;
        bool any = false;
        foreach (ClimbHand h in new[] { inv.LeftHand, inv.RightHand })
        {
            if (h == null || h.Stamina == null) continue;
            h.Stamina.Restore(restoreAmount);
            any = true;
        }
        return any;
    }

    public override string Status => CooldownRemaining > 0f ? $"recharge {CooldownRemaining:0.0}s" : "";
}
