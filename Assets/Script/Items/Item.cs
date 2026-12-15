using UnityEngine;

/// <summary>
/// Tout ce qu'un objet reçoit quand on l'utilise.
/// </summary>
public struct ItemUseContext
{
    public PlayerInventory Inventory;
    public ClimbingLocomotion Locomotion;
    public Transform Head;

    /// <summary>La main qui utilise l'objet (en PC : une main libre, sinon la droite).</summary>
    public ClimbHand Hand;

    /// <summary>D'où part l'action et vers où elle va (PC : la caméra ; VR : la manette).</summary>
    public Vector3 Origin;
    public Vector3 Direction;
}

/// <summary>
/// CLASSE DE BASE D'UN OBJET D'INVENTAIRE.
///
/// Pour créer un nouvel objet :
///   1. Crée un script qui hérite de Item (ex : "public class MonObjet : Item").
///   2. Écris OnUse(ctx) : ce qui se passe quand on l'utilise. Renvoie true si ça a marché.
///   3. Mets le script sur un GameObject vide, fais-en un prefab, et ajoute-le dans
///      "Starting Items" du PlayerInventory (ou dans un ItemPickup).
///
/// Les charges : -1 = infini. Sinon, chaque utilisation réussie en retire une,
/// et l'objet disparaît de l'inventaire quand il n'en a plus.
/// </summary>
public abstract class Item : MonoBehaviour
{
    [Header("Objet")]
    [Tooltip("Identifiant : deux objets avec le même id s'empilent (on additionne les charges).\n" +
             "Vide = le nom du script.")]
    [SerializeField] private string itemId = "";
    [SerializeField] private string displayName = "Objet";
    [Tooltip("Couleur de l'objet dans l'interface.")]
    [SerializeField] private Color color = Color.white;
    [Tooltip("Optionnel : image de l'objet (affichée au-dessus des objets à ramasser s'il n'a pas de modèle 3D).")]
    [SerializeField] private Sprite icon;

    [Tooltip("Nombre d'utilisations. -1 = infini.")]
    [SerializeField] private int charges = -1;

    [Tooltip("Temps minimum (secondes) entre deux utilisations.")]
    [SerializeField] private float cooldown = 0f;

    private float nextUseTime;

    public string Id => string.IsNullOrEmpty(itemId) ? GetType().Name : itemId;
    public string DisplayName => displayName;
    public Color Color => color;
    public Sprite Icon => icon;

    /// <summary>Modèle 3D de l'objet (pour l'afficher au sol, à ramasser). null = pas de modèle.</summary>
    public virtual GameObject PreviewModel => null;

    /// <summary>
    /// True when the item renders its own model while equipped (e.g. the hammer, which animates its swing).
    /// <see cref="HandVisual"/> then skips its generic in-fist visual for this item.
    /// </summary>
    public virtual bool HasOwnHeldModel => false;
    public int Charges => charges;
    public bool InfiniteCharges => charges < 0;
    public float CooldownRemaining => Mathf.Max(0f, nextUseTime - Time.time);

    /// <summary>L'inventaire qui possède cet objet.</summary>
    public PlayerInventory Owner { get; private set; }

    /// <summary>Petit texte d'état affiché à côté du nom (ex : "lancée", "actif").</summary>
    public virtual string Status => "";

    /// <summary>
    /// Si true (par défaut), une charge est retirée à chaque utilisation réussie.
    /// Mettre false pour retirer la charge plus tard soi-même avec Consume() (ex : le jet).
    /// </summary>
    protected virtual bool ConsumeOnUse => true;

    public void SetOwner(PlayerInventory inventory) => Owner = inventory;

    /// <summary>Essaie d'utiliser l'objet. Renvoie true si ça a marché.</summary>
    public bool TryUse(ItemUseContext ctx)
    {
        if (CooldownRemaining > 0f) return false;
        if (!InfiniteCharges && charges <= 0) return false;
        if (!OnUse(ctx)) return false;

        nextUseTime = Time.time + cooldown;
        if (ConsumeOnUse) Consume();
        return true;
    }

    /// <summary>Ce que fait l'objet. Renvoie true si l'utilisation a réussi.</summary>
    protected abstract bool OnUse(ItemUseContext ctx);

    /// <summary>Retire une charge ; l'objet quitte l'inventaire s'il n'en a plus.</summary>
    protected void Consume()
    {
        if (InfiniteCharges) return;
        charges--;
        if (charges <= 0 && Owner != null) Owner.RemoveItem(this);
    }

    /// <summary>
    /// Lance un rayon qui ignore le joueur lui-même et les triggers (prises, monstres...).
    /// Renvoie true s'il touche une surface solide avant "range" mètres.
    /// </summary>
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

    /// <summary>Ajoute des charges (ramassage d'un objet déjà possédé).</summary>
    public void AddCharges(int amount)
    {
        if (!InfiniteCharges) charges += amount;
    }
}
