using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An item pickup placed in the world.
/// </summary>
/// <remarks>
/// Its visual (a hand-placed child, else the item's 3D model, else its icon, else a small cube) is laid ON THE
/// GROUND below the pickup point, on a small glowing disc in the item's color so it can be spotted in the dark.
/// To pick it up, bring a hand close to it and SQUEEZE THE GRIP (same gesture as grabbing a hold).
/// <see cref="ClimbHand"/> calls <see cref="TryPickupWith"/> when the grip is squeezed; the item is then
/// added to the <see cref="PlayerInventory"/> (or its charges are added if the player already owns it).
/// Note that a hand holding an item cannot grab holds; picking up does not equip the item.
/// </remarks>
public class ItemPickup : MonoBehaviour
{
    [Tooltip("The item prefab (Item_Piton, Item_Barre...).")]
    [SerializeField] private Item itemPrefab;
    [Tooltip("Charges added if the player already owns this item (0 = the prefab's charges).")]
    [SerializeField] private int amount = 0;
    [Tooltip("Hand-to-item (ground point) distance within which the item can be grabbed (m).")]
    [SerializeField] private float pickupRadius = 0.6f;
    [Tooltip("Respawns after this delay (seconds). Negative = one-time pickup (destroyed when collected).")]
    [SerializeField] private float respawnDelay = 20f;

    [Header("Visual")]
    [Tooltip("Size of the model / image laid on the ground (m).")]
    [SerializeField] private float visualSize = 0.35f;
    [Tooltip("Maximum distance searched downward for the ground below the pickup point (m).")]
    [SerializeField] private float groundSearch = 4f;

    // Registry of all enabled pickups, so hands can find the nearest one quickly without physics queries.
    private static readonly List<ItemPickup> all = new List<ItemPickup>();

    private PlayerInventory inventory;
    private Transform visual;
    private Material glowMat;
    private Vector3 groundPoint;
    private float availableAt;

    /// <summary>Can it be picked up right now (not waiting to respawn, and has an item)?</summary>
    public bool Available => Time.time >= availableAt && itemPrefab != null;

    /// <summary>World point (on the ground) where the item lies; pickup distance is measured from here.</summary>
    public Vector3 GroundPoint => groundPoint;

    private void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    private void OnDisable() => all.Remove(this);

    private void Start()
    {
        inventory = FindFirstObjectByType<PlayerInventory>();
        groundPoint = FindGround();
        visual = CreateVisual();
    }

    private void Update()
    {
        bool available = Available;
        if (visual != null && visual.gameObject.activeSelf != available) visual.gameObject.SetActive(available);
        if (glowMat != null && available)
        {
            // The disc gently "breathes" to catch the eye.
            Color c = itemPrefab != null ? itemPrefab.Color : Color.white;
            glowMat.color = c * Mathf.Lerp(0.45f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * 2.5f));
        }
    }

    // ------------------------------------------------------------------
    //  Hand pickup
    // ------------------------------------------------------------------

    /// <summary>
    /// Called by a hand that has just squeezed its grip: collects the nearest available pickup
    /// within reach of that hand.
    /// </summary>
    /// <param name="hand">The hand component (its position is used).</param>
    /// <returns>True if an item was picked up (the hand should then not try to grab a hold).</returns>
    public static bool TryPickupWith(Component hand)
    {
        if (hand == null) return false;
        Vector3 p = hand.transform.position;
        ItemPickup best = null;
        float bestD = float.MaxValue;
        foreach (ItemPickup pk in all)
        {
            if (!pk.Available) continue;
            float d = (pk.groundPoint - p).sqrMagnitude;
            if (d < pk.pickupRadius * pk.pickupRadius && d < bestD) { bestD = d; best = pk; }
        }
        return best != null && best.Collect();
    }

    /// <summary>Adds the item to the inventory, then either destroys the pickup or schedules its respawn.</summary>
    private bool Collect()
    {
        if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
        if (inventory == null || !Available) return false;
        inventory.AddItem(itemPrefab, amount);
        Debug.Log($"[Ramassage] {itemPrefab.DisplayName}");
        if (respawnDelay < 0f) { Destroy(gameObject); return true; }
        availableAt = Time.time + respawnDelay;
        if (visual != null) visual.gameObject.SetActive(false);
        return true;
    }

    // ------------------------------------------------------------------
    //  Ground visual
    // ------------------------------------------------------------------

    /// <summary>
    /// Finds the ground below the pickup point (ignores triggers, the player, holds and this pickup's own children).
    /// Falls back to the pickup's own position when nothing is found.
    /// </summary>
    private Vector3 FindGround()
    {
        Vector3 from = transform.position + Vector3.up * 0.1f;
        float best = float.MaxValue;
        Vector3 point = transform.position;
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, groundSearch, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<ClimbingLocomotion>() != null) continue;
            if (h.collider.GetComponentInParent<ClimbHold>() != null) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance < best) { best = h.distance; point = h.point; }
        }
        return point;
    }

    /// <summary>
    /// Builds what is laid on the ground, in order of priority:
    /// a child already placed by hand > the item's 3D model > its image (Icon) > a small colored cube.
    /// A glowing disc is always added underneath.
    /// </summary>
    private Transform CreateVisual()
    {
        // Legacy text labels are no longer used: remove them.
        foreach (TextMesh tm in GetComponentsInChildren<TextMesh>(true)) Destroy(tm.gameObject);

        var root = new GameObject("PickupVisual").transform;
        root.SetParent(transform, false);
        root.position = groundPoint;
        root.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        CreateGlowDisc(root);

        // First hand-placed child that is not a (legacy) text label.
        Transform custom = null;
        foreach (Transform child in transform)
            if (child != root && child.GetComponentInChildren<TextMesh>(true) == null) { custom = child; break; }

        if (custom != null) { custom.SetParent(root, true); custom.position = groundPoint + Vector3.up * visualSize * 0.5f; }
        else if (itemPrefab != null && itemPrefab.PreviewModel != null) CreateModelVisual(itemPrefab.PreviewModel, root);
        else if (itemPrefab != null && itemPrefab.Icon != null) CreateSpriteVisual(itemPrefab.Icon, root);
        else
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cube.GetComponent<Collider>());
            cube.name = "Cube";
            cube.transform.SetParent(root, false);
            float s = visualSize * 0.6f;
            cube.transform.localScale = Vector3.one * s;
            cube.transform.localPosition = Vector3.up * (s * 0.5f + 0.01f);
            if (itemPrefab != null) cube.GetComponent<Renderer>().material.color = itemPrefab.Color;
        }
        return root;
    }

    /// <summary>The 3D model, scaled to <c>visualSize</c> and lying on the ground (longest dimension horizontal).</summary>
    private void CreateModelVisual(GameObject model, Transform root)
    {
        GameObject m = ModelUtil.Spawn(model, root, "Model");
        Bounds b = ModelUtil.LocalBounds(m);
        float biggest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        float scale = biggest > 0.0001f ? visualSize / biggest : 1f;
        m.transform.localScale = Vector3.one * scale;
        // If the model is "standing" (taller than wide), lay it down.
        if (b.size.y >= b.size.x && b.size.y >= b.size.z) m.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // Rest the bottom of the model on the ground, centered horizontally on the ground point.
        Bounds w = WorldBounds(m);
        m.transform.position += Vector3.up * (groundPoint.y + 0.015f - w.min.y)
                              + new Vector3(groundPoint.x - w.center.x, 0f, groundPoint.z - w.center.z);
    }

    /// <summary>The item's image, lying flat on the ground (facing up).</summary>
    private void CreateSpriteVisual(Sprite sprite, Transform root)
    {
        var go = new GameObject("Image");
        go.transform.SetParent(root, false);
        go.transform.localPosition = Vector3.up * 0.015f;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        Vector2 size = sprite.bounds.size;
        float biggest = Mathf.Max(size.x, size.y);
        go.transform.localScale = Vector3.one * (biggest > 0.0001f ? visualSize / biggest : 1f);
    }

    /// <summary>Small glowing disc in the item's color (unlit, so it stays visible in the dark).</summary>
    private void CreateGlowDisc(Transform root)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(disc.GetComponent<Collider>());
        disc.name = "Lueur";
        disc.transform.SetParent(root, false);
        disc.transform.localPosition = Vector3.up * 0.004f;
        disc.transform.localScale = new Vector3(visualSize * 1.4f, 0.002f, visualSize * 1.4f);
        var r = disc.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Unlit material stored in Resources so it is always included in the build.
        Material template = Resources.Load<Material>("M_PickupGlow");
        if (template != null) { glowMat = new Material(template); r.sharedMaterial = glowMat; }
        else glowMat = r.material;
    }

    /// <summary>World-space bounds enclosing all renderers under <paramref name="go"/>.</summary>
    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private void OnDrawGizmos()
    {
        // Pickup radius, drawn around the ground point at runtime (the pickup position in edit mode).
        Gizmos.color = itemPrefab != null ? itemPrefab.Color : Color.white;
        Gizmos.DrawWireSphere(Application.isPlaying ? groundPoint : transform.position, pickupRadius);
    }
}
