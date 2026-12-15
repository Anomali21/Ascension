using UnityEngine;

/// <summary>
/// OBJET À RAMASSER posé dans le monde. Quand la tête ou une main du joueur passe assez près,
/// l'objet est ajouté à l'inventaire (ou ses charges s'ajoutent s'il l'a déjà).
/// Le modèle 3D de l'objet (ou son image, sinon un petit cube) flotte et tourne pour le rendre visible.
/// </summary>
public class ItemPickup : MonoBehaviour
{
    [Tooltip("Le prefab de l'objet (Item_Piton, Item_Jet...).")]
    [SerializeField] private Item itemPrefab;
    [Tooltip("Charges ajoutées si le joueur a déjà cet objet (0 = celles du prefab).")]
    [SerializeField] private int amount = 0;
    [SerializeField] private float pickupRadius = 0.6f;
    [Tooltip("Réapparaît après ce délai (secondes). Négatif = une seule fois.")]
    [SerializeField] private float respawnDelay = 20f;

    private PlayerInventory inventory;
    private Transform visual;
    private float availableAt;

    private void Start()
    {
        inventory = FindFirstObjectByType<PlayerInventory>();
        visual = CreateVisual();
    }

    private void Update()
    {
        bool available = Time.time >= availableAt;
        if (visual != null)
        {
            visual.gameObject.SetActive(available);
            if (billboard && inventory != null && inventory.Head != null)
            {
                Vector3 away = visual.position - inventory.Head.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.0001f) visual.rotation = Quaternion.LookRotation(away);
            }
            else visual.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            visual.localPosition = Vector3.up * (Mathf.Sin(Time.time * 2f) * 0.05f);
        }
        if (!available || inventory == null || itemPrefab == null) return;

        if (BodyIsNear() || IsNear(inventory.LeftHand) || IsNear(inventory.RightHand))
        {
            inventory.AddItem(itemPrefab, amount);
            Debug.Log($"[Ramassage] {itemPrefab.DisplayName}");
            if (respawnDelay < 0f) { Destroy(gameObject); return; }
            availableAt = Time.time + respawnDelay;
        }
    }

    private bool IsNear(Component c) =>
        c != null && (c.transform.position - transform.position).sqrMagnitude < pickupRadius * pickupRadius;

    /// <summary>Le corps entier (segment des pieds à la tête) passe-t-il près de l'objet ?</summary>
    private bool BodyIsNear()
    {
        if (inventory.Head == null) return false;
        Vector3 head = inventory.Head.position;
        Vector3 feet = new Vector3(head.x, inventory.transform.position.y, head.z);
        // Point du segment pieds -> tête le plus proche de l'objet.
        float y = Mathf.Clamp(transform.position.y, Mathf.Min(feet.y, head.y), Mathf.Max(feet.y, head.y));
        Vector3 closest = new Vector3(head.x, y, head.z);
        return (closest - transform.position).sqrMagnitude < pickupRadius * pickupRadius;
    }

    [Header("Visuel")]
    [Tooltip("Taille du modèle / de l'image qui flotte (m).")]
    [SerializeField] private float visualSize = 0.35f;

    private bool billboard; // image (sprite) : toujours tournée vers le joueur au lieu de tourner sur elle-même

    /// <summary>
    /// Ce qui flotte au-dessus du point de ramassage, dans cet ordre :
    /// un enfant déjà placé à la main > le modèle 3D de l'objet > son image (Icon) > un petit cube coloré.
    /// </summary>
    private Transform CreateVisual()
    {
        // Les anciennes étiquettes de texte ne servent plus.
        foreach (TextMesh tm in GetComponentsInChildren<TextMesh>(true)) Destroy(tm.gameObject);
        foreach (Transform child in transform)
            if (child.GetComponentInChildren<TextMesh>(true) == null) return child; // modèle déjà fourni

        if (itemPrefab != null && itemPrefab.PreviewModel != null) return CreateModelVisual(itemPrefab.PreviewModel);
        if (itemPrefab != null && itemPrefab.Icon != null) return CreateSpriteVisual(itemPrefab.Icon);

        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(cube.GetComponent<Collider>());
        cube.name = "PickupVisual";
        cube.transform.SetParent(transform, false);
        cube.transform.localScale = Vector3.one * 0.25f;
        cube.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        if (itemPrefab != null) cube.GetComponent<Renderer>().material.color = itemPrefab.Color;
        return cube.transform;
    }

    /// <summary>Le modèle 3D de l'objet, centré, mis à "visualSize" et un peu penché pour qu'on le voie bien.</summary>
    private Transform CreateModelVisual(GameObject model)
    {
        var pivot = new GameObject("PickupVisual").transform;
        pivot.SetParent(transform, false);

        GameObject m = ModelUtil.Spawn(model, pivot, "Model");
        Bounds b = ModelUtil.LocalBounds(m);
        float biggest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        float scale = biggest > 0.0001f ? visualSize / biggest : 1f;
        m.transform.localRotation = Quaternion.Euler(0f, 0f, 30f);
        m.transform.localScale = Vector3.one * scale;
        m.transform.localPosition = -(m.transform.localRotation * (b.center * scale));
        return pivot;
    }

    /// <summary>L'image de l'objet, toujours tournée vers le joueur.</summary>
    private Transform CreateSpriteVisual(Sprite sprite)
    {
        var go = new GameObject("PickupVisual");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        Vector2 size = sprite.bounds.size;
        float biggest = Mathf.Max(size.x, size.y);
        go.transform.localScale = Vector3.one * (biggest > 0.0001f ? visualSize / biggest : 1f);
        billboard = true;
        return go.transform;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = itemPrefab != null ? itemPrefab.Color : Color.white;
        Gizmos.DrawWireSphere(transform.position, pickupRadius);
    }
}
