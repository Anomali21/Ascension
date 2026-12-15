using UnityEngine;

/// <summary>
/// CHECKPOINT : quand le joueur entre dans la zone (BoxCollider en trigger),
/// son point de réapparition devient ce checkpoint.
/// La zone devient verte une fois activée.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class Checkpoint : MonoBehaviour
{
    [Tooltip("Où le joueur réapparaît (si vide : le centre du bas de la zone).")]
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
        // On teste directement si le joueur est dans la boîte (pas besoin de physique).
        if (!zone.bounds.Contains(player.transform.position + Vector3.up * 0.5f)) return;

        Vector3 spawn = spawnPoint != null ? spawnPoint.position
                      : new Vector3(zone.bounds.center.x, zone.bounds.min.y, zone.bounds.center.z);
        if (activated && player.RespawnPoint == spawn) return;

        player.SetRespawnPoint(spawn);
        activated = true;
        SetColor(activeColor);
        Debug.Log($"[Checkpoint] {name} activé.");
    }

    private void SetColor(Color c)
    {
        if (rend != null) rend.material.color = c;
    }
}
