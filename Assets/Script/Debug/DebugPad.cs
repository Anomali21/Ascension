using UnityEngine;

/// <summary>
/// DALLE DE TEST : quand le joueur marche dessus, une action se déclenche (une fois par passage).
/// Marche en PC et en VR (on teste juste si les pieds du joueur sont dans la zone).
/// Utilisée dans l'aire d'essais, mais on peut en poser n'importe où.
/// </summary>
public class DebugPad : MonoBehaviour
{
    public enum PadAction
    {
        CoupLeger,          // petit coup (effets + endurance)
        CoupFort,           // gros coup
        Mort,               // tue le joueur
        RemplirEndurance,
        ViderEndurance,     // met les deux mains à 10 %
        Teleporter,         // vers "target"
        FaireApparaitreMonstre, // "monsterPrefab" sur "target" (remplace le précédent)
        DonnerTousLesObjets,    // ajoute / recharge "items"
    }

    [SerializeField] private PadAction action = PadAction.CoupLeger;
    [Tooltip("Téléporter : destination. Monstre : point d'apparition.")]
    [SerializeField] private Transform target;
    [SerializeField] private Monster monsterPrefab;
    [SerializeField] private Item[] items;
    [Tooltip("Taille de la zone de détection (m).")]
    [SerializeField] private Vector3 size = new Vector3(1.5f, 1f, 1.5f);

    private ClimbingLocomotion player;
    private PlayerInventory inventory;
    private PlayerHealth health;
    private bool wasInside;
    private Monster spawned;

    private void Start()
    {
        player = FindFirstObjectByType<ClimbingLocomotion>();
        if (player != null)
        {
            inventory = player.GetComponent<PlayerInventory>();
            health = player.GetComponent<PlayerHealth>();
        }
    }

    private void Update()
    {
        if (player == null) return;
        bool inside = IsInside(Feet());
        if (inside && !wasInside) Trigger();
        wasInside = inside;
    }

    private Vector3 Feet()
    {
        Transform head = inventory != null ? inventory.Head : null;
        Vector3 p = player.transform.position;
        return head != null ? new Vector3(head.position.x, p.y, head.position.z) : p;
    }

    private bool IsInside(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        // Zone posée sur la dalle : de 0 à size.y au-dessus.
        return Mathf.Abs(local.x) <= size.x / 2f && Mathf.Abs(local.z) <= size.z / 2f && local.y >= -0.2f && local.y <= size.y;
    }

    /// <summary>Déclenche l'action (appelable aussi depuis un autre script).</summary>
    public void Trigger()
    {
        Debug.Log($"[DebugPad] {name} : {action}");
        switch (action)
        {
            case PadAction.CoupLeger:  health?.TakeHit(0.2f, Vector3.zero); break;
            case PadAction.CoupFort:   health?.TakeHit(0.6f, Vector3.zero); break;
            case PadAction.Mort:       health?.Kill(); break;
            case PadAction.RemplirEndurance:
                foreach (ClimbHand h in Hands()) h.Stamina.Refill();
                break;
            case PadAction.ViderEndurance:
                foreach (ClimbHand h in Hands()) h.Stamina.Damage(h.Stamina.Value - 0.1f);
                break;
            case PadAction.Teleporter:
                if (target != null) Teleport(target.position);
                break;
            case PadAction.FaireApparaitreMonstre:
                if (monsterPrefab == null) break;
                if (spawned != null) Destroy(spawned.gameObject);
                Transform at = target != null ? target : transform;
                spawned = Instantiate(monsterPrefab, at.position, at.rotation);
                break;
            case PadAction.DonnerTousLesObjets:
                if (inventory != null && items != null)
                    foreach (Item it in items) if (it != null) inventory.AddItem(it, 0);
                break;
        }
    }

    private ClimbHand[] Hands() =>
        inventory != null ? new[] { inventory.LeftHand, inventory.RightHand } : player.GetComponentsInChildren<ClimbHand>();

    private void Teleport(Vector3 position)
    {
        var cc = player.GetComponent<CharacterController>();
        foreach (ClimbHand h in Hands()) h.Release();
        cc.enabled = false;
        player.transform.position = position;
        cc.enabled = true;
        player.SetVelocity(Vector3.zero);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.5f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.up * size.y / 2f, size);
    }
}
