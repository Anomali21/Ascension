using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GÉNÈRE LA CAMPAGNE au lancement de la scène, en enchaînant des bouts de map préconçus (MapChunk).
///
/// Ordre : Depart -> Normal x N (une pause "Repos" tous les X bouts) -> Arrivee.
/// La difficulté monte de "difficultyStart" à "difficultyEnd" au fil des bouts : seuls les bouts
/// dont la plage de difficulté contient la difficulté du moment peuvent sortir.
///
/// Même graine = même campagne (la graine vient du menu principal via GameSession).
/// Clic droit sur le composant > "Aperçu" pour voir une campagne dans l'éditeur sans lancer le jeu.
/// </summary>
[DefaultExecutionOrder(-100)] // avant le joueur et les checkpoints
public class CampaignGenerator : MonoBehaviour
{
    [SerializeField] private ChunkLibrary library;

    [Header("Longueur et difficulté")]
    [Tooltip("Nombre de bouts d'escalade (sans compter départ, pauses et arrivée).")]
    [Min(1)] [SerializeField] private int normalChunkCount = 6;
    [Tooltip("Une pause (bout Repos) tous les X bouts d'escalade. 0 = jamais.")]
    [Min(0)] [SerializeField] private int restEvery = 3;
    [Range(1, 5)] [SerializeField] private int difficultyStart = 1;
    [Range(1, 5)] [SerializeField] private int difficultyEnd = 5;
    [Tooltip("Évite de tirer deux fois de suite le même bout.")]
    [SerializeField] private bool avoidRepeat = true;

    [Header("Graine (hasard)")]
    [Tooltip("Coché : la graine vient du menu principal (nouvelle campagne à chaque fois). Décoché : 'seed' ci-dessous.")]
    [SerializeField] private bool useSessionSeed = true;
    [SerializeField] private int seed = 12345;

    private const string RootName = "Campagne_Generee";
    private readonly List<Bounds> placedBounds = new List<Bounds>();
    private System.Random rng;
    private Transform root;

    public int UsedSeed { get; private set; }
    public List<MapChunk> Placed { get; } = new List<MapChunk>();

    private void Awake()
    {
        Generate(useSessionSeed ? GameSession.CampaignSeed : seed);
        PlacePlayer();
    }

    // ------------------------------------------------------------------
    //  Génération
    // ------------------------------------------------------------------

    public void Generate(int usedSeed)
    {
        Clear();
        if (library == null) { Debug.LogError("[Campagne] Pas de bibliothèque (ChunkLibrary) !"); return; }
        UsedSeed = usedSeed;
        rng = new System.Random(usedSeed);
        root = new GameObject(RootName).transform;
        if (!Application.isPlaying) root.gameObject.hideFlags = HideFlags.DontSave; // l'aperçu n'est pas enregistré

        // 1. Départ
        MapChunk prev = Spawn(Pick(library.OfType(MapChunk.ChunkType.Depart)), null);
        if (prev == null) { Debug.LogError("[Campagne] Il faut au moins un bout de type Depart."); return; }

        // 2. Bouts d'escalade (+ pauses)
        for (int i = 0; i < normalChunkCount; i++)
        {
            float t = normalChunkCount <= 1 ? 1f : i / (float)(normalChunkCount - 1);
            int difficulty = Mathf.RoundToInt(Mathf.Lerp(difficultyStart, difficultyEnd, t));
            var candidates = library.OfType(MapChunk.ChunkType.Normal).FindAll(c => c.FitsDifficulty(difficulty));
            if (candidates.Count == 0)
            {
                Debug.LogWarning($"[Campagne] Aucun bout Normal pour la difficulté {difficulty} : on prend n'importe lequel.");
                candidates = library.OfType(MapChunk.ChunkType.Normal);
            }
            prev = SpawnBest(candidates, prev) ?? prev;

            bool isLast = i == normalChunkCount - 1;
            if (restEvery > 0 && (i + 1) % restEvery == 0 && !isLast)
                prev = SpawnBest(library.OfType(MapChunk.ChunkType.Repos), prev) ?? prev;
        }

        // 3. Arrivée
        SpawnBest(library.OfType(MapChunk.ChunkType.Arrivee), prev);

        var names = new System.Text.StringBuilder();
        foreach (var c in Placed) names.Append(c.name.Replace("(Clone)", "")).Append(" > ");
        Debug.Log($"[Campagne] Graine {usedSeed} : {Placed.Count} bouts. {names}FIN");
    }

    /// <summary>Essaie les candidats (tirés au hasard) jusqu'à en trouver un qui ne chevauche rien.</summary>
    private MapChunk SpawnBest(List<MapChunk> candidates, MapChunk prev)
    {
        if (candidates.Count == 0) return null;
        var pool = new List<MapChunk>(candidates);
        MapChunk lastPrefabUsed = Placed.Count > 0 ? prefabOf[Placed[Placed.Count - 1]] : null;
        if (avoidRepeat && pool.Count > 1) pool.Remove(lastPrefabUsed);

        while (pool.Count > 0)
        {
            MapChunk prefab = Pick(pool);
            MapChunk chunk = Spawn(prefab, prev);
            if (chunk == null) return null;
            if (!Overlaps(chunk)) { Commit(chunk); return chunk; }
            // Chevauchement (ex : un virage qui revient sur la map) -> on essaie un autre bout.
            Placed.Remove(chunk);
            DestroyChunk(chunk);
            pool.Remove(prefab);
        }
        Debug.LogWarning("[Campagne] Tous les bouts chevauchent la map : on garde le premier quand même.");
        var forced = Spawn(Pick(candidates), prev);
        Commit(forced);
        return forced;
    }

    private readonly Dictionary<MapChunk, MapChunk> prefabOf = new Dictionary<MapChunk, MapChunk>();

    private MapChunk Spawn(MapChunk prefab, MapChunk prev)
    {
        if (prefab == null) return null;
        if (prefab.Entree == null) { Debug.LogError($"[Campagne] {prefab.name} n'a pas d'Entree."); return null; }
        MapChunk chunk = Instantiate(prefab, root);
        chunk.name = $"{Placed.Count:00}_{prefab.name}";
        if (Application.isPlaying) WorldUV.Apply(chunk.transform); // textures à la bonne taille
        if (prev != null)
        {
            if (prev.Sortie == null) { Debug.LogError($"[Campagne] {prev.name} n'a pas de Sortie."); DestroyChunk(chunk); return null; }
            chunk.AlignEntreeTo(prev.Sortie.position, prev.Sortie.rotation);
        }
        else
        {
            chunk.AlignEntreeTo(transform.position, transform.rotation);
            Commit(chunk);
        }
        Physics.SyncTransforms(); // les bounds des colliders suivent la nouvelle position
        prefabOf[chunk] = prefab;
        Placed.Add(chunk);
        return chunk;
    }

    private void Commit(MapChunk chunk)
    {
        if (chunk == null) return;
        Bounds b = chunk.ComputeBounds();
        b.Expand(-0.2f); // petite marge : deux bouts qui se touchent ne "chevauchent" pas
        placedBounds.Add(b);
    }

    private bool Overlaps(MapChunk chunk)
    {
        Bounds b = chunk.ComputeBounds();
        b.Expand(-0.2f);
        // On ignore le bout précédent (on est collé à lui, c'est normal).
        for (int i = 0; i < placedBounds.Count - 1; i++)
            if (placedBounds[i].Intersects(b)) return true;
        return false;
    }

    /// <summary>Tirage au sort pondéré par le "weight" de chaque bout.</summary>
    private MapChunk Pick(List<MapChunk> list)
    {
        float total = 0f;
        foreach (var c in list) total += c.Weight;
        if (total <= 0f) return null;
        float r = (float)rng.NextDouble() * total;
        foreach (var c in list)
        {
            r -= c.Weight;
            if (r <= 0f) return c;
        }
        return list[list.Count - 1];
    }

    private void PlacePlayer()
    {
        if (Placed.Count == 0) return;
        var player = FindFirstObjectByType<ClimbingLocomotion>();
        if (player == null) return;
        Transform start = Placed[0].Entree;
        var cc = player.GetComponent<CharacterController>();
        bool ccOn = cc != null && cc.enabled;
        if (ccOn) cc.enabled = false;
        player.transform.SetPositionAndRotation(start.position, Quaternion.Euler(0f, start.eulerAngles.y, 0f));
        if (ccOn) cc.enabled = true;
        player.SetRespawnPoint(start.position);
    }

    // ------------------------------------------------------------------
    //  Nettoyage + aperçu dans l'éditeur
    // ------------------------------------------------------------------

    [ContextMenu("Aperçu (nouvelle graine)")]
    private void PreviewNewSeed() => Generate(Random.Range(1, int.MaxValue));

    [ContextMenu("Aperçu (graine 'seed')")]
    private void PreviewSeed() => Generate(seed);

    [ContextMenu("Effacer l'aperçu")]
    public void Clear()
    {
        Placed.Clear();
        placedBounds.Clear();
        prefabOf.Clear();
        GameObject old;
        while ((old = GameObject.Find(RootName)) != null) DestroyChunk(old);
        root = null;
    }

    private static void DestroyChunk(Component c) => DestroyChunk(c.gameObject);
    private static void DestroyChunk(GameObject g)
    {
        g.SetActive(false); // Destroy() n'agit qu'en fin de frame : on le cache tout de suite
        if (Application.isPlaying) Destroy(g); else DestroyImmediate(g);
    }
}
