using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns monsters around this point and replaces them when they die.
/// </summary>
/// <remarks>
/// Handy for populating a map: place a spawner, drag in the monster prefab, and set the count.
/// Spawn positions are random inside a sphere of <c>radius</c>; no wall check is performed.
/// </remarks>
public class MonsterSpawner : MonoBehaviour
{
    [SerializeField] private Monster monsterPrefab;
    [Tooltip("Number of monsters alive at the same time.")]
    [SerializeField] private int count = 1;
    [Tooltip("Radius around the spawner in which they appear.")]
    [SerializeField] private float radius = 2f;
    [Tooltip("Delay before a dead monster is replaced (seconds). Negative = never.")]
    [SerializeField] private float respawnDelay = 10f;

    private readonly List<Monster> alive = new List<Monster>();
    private float nextSpawnTime;

    private void Start()
    {
        for (int i = 0; i < count; i++) Spawn();
    }

    private void Update()
    {
        alive.RemoveAll(m => m == null); // dead monsters have been destroyed
        // While the quota is full, keep pushing the timer back so the delay counts from the moment one dies.
        if (alive.Count >= count || respawnDelay < 0f) { nextSpawnTime = Time.time + respawnDelay; return; }
        if (Time.time >= nextSpawnTime) { Spawn(); nextSpawnTime = Time.time + respawnDelay; }
    }

    private void Spawn()
    {
        if (monsterPrefab == null) return;
        Vector3 pos = transform.position + Random.insideUnitSphere * radius;
        alive.Add(Instantiate(monsterPrefab, pos, Quaternion.identity));
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
