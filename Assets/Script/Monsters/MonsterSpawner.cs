using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// FAIT APPARAÎTRE DES MONSTRES autour de ce point, et les remplace quand ils meurent.
/// Pratique pour remplir une carte : pose un spawner, glisse le prefab du monstre, règle le nombre.
/// </summary>
public class MonsterSpawner : MonoBehaviour
{
    [SerializeField] private Monster monsterPrefab;
    [Tooltip("Nombre de monstres vivants en même temps.")]
    [SerializeField] private int count = 1;
    [Tooltip("Rayon autour du spawner où ils apparaissent.")]
    [SerializeField] private float radius = 2f;
    [Tooltip("Délai avant qu'un monstre mort soit remplacé (secondes). Négatif = jamais.")]
    [SerializeField] private float respawnDelay = 10f;

    private readonly List<Monster> alive = new List<Monster>();
    private float nextSpawnTime;

    private void Start()
    {
        for (int i = 0; i < count; i++) Spawn();
    }

    private void Update()
    {
        alive.RemoveAll(m => m == null); // les morts ont été détruits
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
