using UnityEngine;

/// <summary>
/// Checkpoint zone. When the player enters the zone (a trigger <see cref="BoxCollider"/>),
/// their respawn point is moved to this checkpoint.
/// </summary>
/// <remarks>
/// The zone's renderer turns from <c>inactiveColor</c> to <c>activeColor</c> once activated.
/// Detection is done by a simple bounds test every frame rather than physics callbacks,
/// so the player does not need a Rigidbody or a matching collision layer.
/// </remarks>
[RequireComponent(typeof(BoxCollider))]
public class Checkpoint : MonoBehaviour
{
    [Tooltip("Where the player respawns (if empty: the bottom-center of the zone).")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Color inactiveColor = new Color(0.75f, 0.75f, 0.75f);
    [SerializeField] private Color activeColor = new Color(0.3f, 1f, 0.4f);

    private BoxCollider zone;
    private ClimbingLocomotion player;
    private Renderer rend;
    private bool activated;

    private void Awake()
    {
        zone = GetComponent<BoxCollider>();
        zone.isTrigger = true;
        rend = GetComponentInChildren<Renderer>();
        SetColor(inactiveColor);
    }

    private void Start() => player = FindFirstObjectByType<ClimbingLocomotion>();

    private void Update()
    {
        if (player == null) return;
        // Test directly whether the player (slightly above the feet) is inside the box; no physics needed.
        if (!zone.bounds.Contains(player.transform.position + Vector3.up * 0.5f)) return;

        Vector3 spawn = spawnPoint != null ? spawnPoint.position
                      : new Vector3(zone.bounds.center.x, zone.bounds.min.y, zone.bounds.center.z);
        // Already the current respawn point: nothing to do (avoids re-logging every frame).
        // If another checkpoint took over in the meantime, this one is re-applied on re-entry.
        if (activated && player.RespawnPoint == spawn) return;

        player.SetRespawnPoint(spawn);
        activated = true;
        SetColor(activeColor);
        Debug.Log($"[Checkpoint] {name} activated.");
    }

    /// <summary>Tints the zone's renderer (uses an instanced material so other checkpoints are unaffected).</summary>
    private void SetColor(Color c)
    {
        if (rend != null) rend.material.color = c;
    }
}
