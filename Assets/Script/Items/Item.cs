using UnityEngine;

/// <summary>
/// Everything an item receives when it is used. Built by <see cref="PlayerInventory.UseSelected"/>
/// and passed to <see cref="Item.TryUse"/>.
/// </summary>
public struct ItemUseContext
{
    /// <summary>The inventory that owns and is using the item.</summary>
    public PlayerInventory Inventory;
    /// <summary>The player's locomotion (velocity, grounded/climbing state).</summary>
    public ClimbingLocomotion Locomotion;
    /// <summary>The player's head (camera) transform.</summary>
    public Transform Head;

    /// <summary>The hand using the item (desktop: a free hand if possible, otherwise the right hand).</summary>
    public ClimbHand Hand;

    /// <summary>World-space start point of the action (desktop: the camera; VR: the controller).</summary>
    public Vector3 Origin;
    /// <summary>Normalized world-space direction of the action (desktop: camera forward; VR: controller aim direction).</summary>
    public Vector3 Direction;
}

/// <summary>
/// Abstract base class for every inventory item.
/// </summary>
/// <remarks>
/// To create a new item:
/// <list type="number">
/// <item>Create a script deriving from <see cref="Item"/> (e.g. <c>public class MyItem : Item</c>).</item>
/// <item>Implement <see cref="OnUse"/>: what happens when the item is used. Return true on success.</item>
/// <item>Put the script on an empty GameObject, make it a prefab, and add it to
/// "Starting Items" on the <see cref="PlayerInventory"/> (or reference it from an <see cref="ItemPickup"/>).</item>
/// </list>
/// Charges: -1 means infinite. Otherwise each successful use removes one charge,
/// and the item is removed from the inventory when it runs out.
/// </remarks>
public abstract class Item : MonoBehaviour
{
    [Header("Item")]
    [Tooltip("Identifier: two items with the same id stack (their charges are added together).\n" +
             "Empty = the script's class name.")]
    [SerializeField] private string itemId = "";
    [SerializeField] private string displayName = "Objet";
    [Tooltip("Color of the item in the UI.")]
    [SerializeField] private Color color = Color.white;
    [Tooltip("Optional: item image (shown on the ground for pickups when the item has no 3D model).")]
    [SerializeField] private Sprite icon;

    [Tooltip("Number of uses. -1 = infinite.")]
    [SerializeField] private int charges = -1;

    [Tooltip("Minimum time (seconds) between two uses.")]
    [SerializeField] private float cooldown = 0f;

    // Time.time at which the cooldown expires.
    private float nextUseTime;

    /// <summary>Stacking identifier; falls back to the class name when no id is set.</summary>
    public string Id => string.IsNullOrEmpty(itemId) ? GetType().Name : itemId;
    /// <summary>Name shown in the inventory UI.</summary>
    public string DisplayName => displayName;
    /// <summary>Item color used by the UI, the pickup glow and the held visual.</summary>
    public Color Color => color;
    /// <summary>Optional sprite used as a pickup visual when there is no <see cref="PreviewModel"/>.</summary>
    public Sprite Icon => icon;

    /// <summary>3D model of the item (displayed on the ground for pickups). Null = no model.</summary>
    public virtual GameObject PreviewModel => null;

    /// <summary>
    /// True when the item renders its own model while equipped (e.g. the hammer, which animates its swing).
    /// <see cref="HandVisual"/> then skips its generic in-fist visual for this item.
    /// </summary>
    public virtual bool HasOwnHeldModel => false;

    /// <summary>
    /// False while the item is physically away from the hand (e.g. the grapple bar after being thrown).
    /// <see cref="HandVisual"/> then hides the in-fist visual and opens the hand, even though the item stays equipped.
    /// </summary>
    public virtual bool IsInHand => true;
    /// <summary>Remaining charges (-1 = infinite).</summary>
    public int Charges => charges;
    /// <summary>True when the item has unlimited uses.</summary>
    public bool InfiniteCharges => charges < 0;
    /// <summary>Seconds left before the item can be used again (0 when ready).</summary>
    public float CooldownRemaining => Mathf.Max(0f, nextUseTime - Time.time);

    /// <summary>The inventory that owns this item.</summary>
    public PlayerInventory Owner { get; private set; }

    /// <summary>Short status text displayed next to the name (e.g. "thrown", "active").</summary>
    public virtual string Status => "";

    /// <summary>
    /// If true (default), one charge is removed on each successful use.
    /// Override to false to remove the charge later yourself with <see cref="Consume"/> (e.g. the jet).
    /// </summary>
    protected virtual bool ConsumeOnUse => true;

    /// <summary>Sets the owning inventory. Called by <see cref="PlayerInventory"/> when the item is registered.</summary>
    /// <param name="inventory">The new owner.</param>
    public void SetOwner(PlayerInventory inventory) => Owner = inventory;

    /// <summary>Tries to use the item, honoring cooldown and charges.</summary>
    /// <param name="ctx">Use context (hand, origin, direction...).</param>
    /// <returns>True if the use succeeded (cooldown started and, if applicable, a charge consumed).</returns>
    public bool TryUse(ItemUseContext ctx)
    {
        if (CooldownRemaining > 0f) return false;
        if (!InfiniteCharges && charges <= 0) return false;
        if (!OnUse(ctx)) return false;

        nextUseTime = Time.time + cooldown;
        if (ConsumeOnUse) Consume();
        return true;
    }

    /// <summary>
    /// Called when the player presses "use" with an EMPTY hand (no item equipped in it). Lets an item that is away
    /// from the player react, e.g. the thrown grapple bar is recalled into that hand. Charges and cooldown are not used.
    /// </summary>
    /// <param name="ctx">Use context; <see cref="ItemUseContext.Hand"/> is the empty hand.</param>
    /// <returns>True if the item handled the press (the inventory then stops looking at other items).</returns>
    public virtual bool OnEmptyHandUse(ItemUseContext ctx) => false;

    /// <summary>Item-specific behavior.</summary>
    /// <param name="ctx">Use context.</param>
    /// <returns>True if the use succeeded; false leaves cooldown and charges untouched.</returns>
    protected abstract bool OnUse(ItemUseContext ctx);

    /// <summary>Removes one charge; the item leaves the inventory (and is destroyed) when none remain.</summary>
    protected void Consume()
    {
        if (InfiniteCharges) return;
        charges--;
        if (charges <= 0 && Owner != null) Owner.RemoveItem(this);
    }

    /// <summary>
    /// Casts a ray that ignores the player itself and all triggers (holds, monsters...).
    /// </summary>
    /// <param name="ctx">Use context; its <see cref="ItemUseContext.Locomotion"/> identifies the player to ignore.</param>
    /// <param name="origin">Ray origin.</param>
    /// <param name="dir">Ray direction.</param>
    /// <param name="range">Maximum distance in meters.</param>
    /// <param name="hit">Nearest solid hit, if any.</param>
    /// <returns>True if a solid surface is hit within <paramref name="range"/> meters.</returns>
    protected static bool RaycastSolid(ItemUseContext ctx, Vector3 origin, Vector3 dir, float range, out RaycastHit hit)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, dir, range, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        Transform player = ctx.Locomotion != null ? ctx.Locomotion.transform : null;
        foreach (RaycastHit h in hits)
        {
            if (player != null && h.collider.transform.IsChildOf(player)) continue;
            hit = h;
            return true;
        }
        hit = default;
        return false;
    }

    /// <summary>How far behind the hand <see cref="RaycastFromHand"/> starts its ray (m).</summary>
    protected const float HandRayBackoff = 0.35f;

    /// <summary>
    /// Like <see cref="RaycastSolid"/>, but robust when the hand is already pushed INTO a wall (common in VR: the
    /// controller is pressed against the surface). A ray starting inside a collider does not see that collider and
    /// would hit a surface deep inside the wall, so the ray starts <see cref="HandRayBackoff"/> m behind the hand.
    /// </summary>
    /// <param name="ctx">Use context (identifies the player to ignore).</param>
    /// <param name="origin">Hand position.</param>
    /// <param name="dir">Aim direction (normalized).</param>
    /// <param name="range">Maximum distance in front of the hand (m).</param>
    /// <param name="hit">Nearest solid hit; its distance is measured from the backed-off start.</param>
    /// <returns>True if a solid surface lies between the backed-off start and <paramref name="range"/> m past the hand.</returns>
    protected static bool RaycastFromHand(ItemUseContext ctx, Vector3 origin, Vector3 dir, float range, out RaycastHit hit)
        => RaycastSolid(ctx, origin - dir * HandRayBackoff, dir, range + HandRayBackoff, out hit);

    /// <summary>Adds charges (picking up an item the player already owns). No effect on infinite items.</summary>
    /// <param name="amount">Number of charges to add.</param>
    public void AddCharges(int amount)
    {
        if (!InfiniteCharges) charges += amount;
    }
}
