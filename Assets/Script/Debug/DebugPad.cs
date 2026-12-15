using UnityEngine;

/// <summary>
/// Test pad: when the player steps onto it, an action is triggered (once per entry).
/// Works on both PC and VR (it only checks whether the player's feet are inside the zone).
/// Used in the test arena, but it can be placed anywhere.
/// </summary>
public class DebugPad : MonoBehaviour
{
    /// <summary>Action performed when the player enters the pad.</summary>
    public enum PadAction
    {
        CoupLeger,          // light hit (effects + stamina)
        CoupFort,           // heavy hit
        Mort,               // kills the player
        RemplirEndurance,   // refills both hands' stamina
        ViderEndurance,     // sets both hands to 10% stamina
        Teleporter,         // teleports to "target"
        FaireApparaitreMonstre, // spawns "monsterPrefab" at "target" (replaces the previous one)
        DonnerTousLesObjets,    // adds / recharges every entry of "items"
    }

    [SerializeField] private PadAction action = PadAction.CoupLeger;
    [Tooltip("Teleport: destination. Monster: spawn point.")]
    [SerializeField] private Transform target;
    [SerializeField] private Monster monsterPrefab;
    [SerializeField] private Item[] items;
    [Tooltip("Size of the detection zone (m, in the pad's local space).")]
    [SerializeField] private Vector3 size = new Vector3(1.5f, 1f, 1.5f);

    private ClimbingLocomotion player;
    private PlayerInventory inventory;
    private PlayerHealth health;
    private bool wasInside; // used to fire only when entering, not every frame while standing on it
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

    // Feet = under the head at rig height (in VR the player may have walked away from the rig origin).
    private Vector3 Feet()
    {
        Transform head = inventory != null ? inventory.Head : null;
        Vector3 p = player.transform.position;
        return head != null ? new Vector3(head.position.x, p.y, head.position.z) : p;
    }

    private bool IsInside(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        // Zone sitting on top of the pad: from slightly below (-0.2, tolerance) up to size.y above it.
        return Mathf.Abs(local.x) <= size.x / 2f && Mathf.Abs(local.z) <= size.z / 2f && local.y >= -0.2f && local.y <= size.y;
    }

    /// <summary>Performs the configured action (can also be called from another script).</summary>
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

    // Releases both hands, then moves the rig; the CharacterController must be disabled to be teleported.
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
