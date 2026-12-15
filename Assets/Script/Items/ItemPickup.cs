using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// OBJET À RAMASSER posé dans le monde.
/// Son visuel (modèle 3D, sinon son image, sinon un petit cube) est POSÉ AU SOL sous le point de ramassage,
/// sur un petit disque lumineux de la couleur de l'objet pour qu'on le repère dans le noir.
/// Pour le ramasser : approcher une main et SERRER LE GRIP (comme pour attraper une prise).
/// L'objet est alors ajouté à l'inventaire (ou ses charges s'ajoutent s'il l'a déjà).
/// C'est ClimbHand qui appelle TryPickupWith au moment où le grip est serré.
/// </summary>
public class ItemPickup : MonoBehaviour
{
    [Tooltip("Le prefab de l'objet (Item_Piton, Item_Jet...).")]
    [SerializeField] private Item itemPrefab;
    [Tooltip("Charges ajoutées si le joueur a déjà cet objet (0 = celles du prefab).")]
    [SerializeField] private int amount = 0;
    [Tooltip("Distance main -> objet (au sol) pour pouvoir l'attraper (m).")]
    [SerializeField] private float pickupRadius = 0.6f;
    [Tooltip("Réapparaît après ce délai (secondes). Négatif = une seule fois.")]
    [SerializeField] private float respawnDelay = 20f;

    [Header("Visuel")]
    [Tooltip("Taille du modèle / de l'image posé au sol (m).")]
    [SerializeField] private float visualSize = 0.35f;
    [Tooltip("Hauteur max où on cherche le sol sous le point de ramassage (m).")]
    [SerializeField] private float groundSearch = 4f;

    // Tous les objets à ramasser actifs (pour que les mains les trouvent vite).
    private static readonly List<ItemPickup> all = new List<ItemPickup>();

    private PlayerInventory inventory;
    private Transform visual;
    private Material glowMat;
    private Vector3 groundPoint;
    private float availableAt;

    /// <summary>Peut-on le ramasser maintenant (pas en attente de réapparition) ?</summary>
    public bool Available => Time.time >= availableAt && itemPrefab != null;

    /// <summary>Point (au sol) où se trouve l'objet.</summary>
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
            // Le disque "respire" doucement pour attirer l'œil.
            Color c = itemPrefab != null ? itemPrefab.Color : Color.white;
            glowMat.color = c * Mathf.Lerp(0.45f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * 2.5f));
        }
    }

    // ------------------------------------------------------------------
    //  Ramassage à la main
    // ------------------------------------------------------------------

    /// <summary>
    /// Appelé par une main qui vient de serrer le grip : ramasse l'objet disponible le plus proche
    /// à portée de cette main. Renvoie vrai si un objet a été ramassé.
    /// </summary>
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
    //  Visuel posé au sol
    // ------------------------------------------------------------------

    /// <summary>Le sol sous le point de ramassage (ignore les triggers, le joueur et les prises).</summary>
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
    /// Ce qui est posé au sol, dans cet ordre :
    /// un enfant déjà placé à la main > le modèle 3D de l'objet > son image (Icon) > un petit cube coloré.
    /// </summary>
    private Transform CreateVisual()
    {
        // Les anciennes étiquettes de texte ne servent plus.
        foreach (TextMesh tm in GetComponentsInChildren<TextMesh>(true)) Destroy(tm.gameObject);

        var root = new GameObject("PickupVisual").transform;
        root.SetParent(transform, false);
        root.position = groundPoint;
        root.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        CreateGlowDisc(root);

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

    /// <summary>Le modèle 3D, couché au sol (sa plus grande longueur à l'horizontale).</summary>
    private void CreateModelVisual(GameObject model, Transform root)
    {
        GameObject m = ModelUtil.Spawn(model, root, "Model");
        Bounds b = ModelUtil.LocalBounds(m);
        float biggest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        float scale = biggest > 0.0001f ? visualSize / biggest : 1f;
        m.transform.localScale = Vector3.one * scale;
        // Si le modèle est "debout" (plus haut que large), on le couche.
        if (b.size.y >= b.size.x && b.size.y >= b.size.z) m.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // Pose le bas du modèle sur le sol.
        Bounds w = WorldBounds(m);
        m.transform.position += Vector3.up * (groundPoint.y + 0.015f - w.min.y)
                              + new Vector3(groundPoint.x - w.center.x, 0f, groundPoint.z - w.center.z);
    }

    /// <summary>L'image de l'objet, à plat sur le sol (face vers le haut).</summary>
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

    /// <summary>Petit disque lumineux (non éclairé = visible dans le noir) de la couleur de l'objet.</summary>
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
        // Matériau "Unlit" rangé dans Resources : toujours inclus dans le build.
        Material template = Resources.Load<Material>("M_PickupGlow");
        if (template != null) { glowMat = new Material(template); r.sharedMaterial = glowMat; }
        else glowMat = r.material;
    }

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
        Gizmos.color = itemPrefab != null ? itemPrefab.Color : Color.white;
        Gizmos.DrawWireSphere(Application.isPlaying ? groundPoint : transform.position, pickupRadius);
    }
}
