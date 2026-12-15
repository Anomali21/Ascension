using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates the campaign when the scene loads by chaining hand-made map pieces (<see cref="MapChunk"/>).
/// </summary>
/// <remarks>
/// <para>
/// Order: Depart -> Normal x N (with a "Repos" rest chunk every X chunks) -> Arrivee (finish flag). N = 0 uses every
/// Normal chunk exactly once; otherwise N chunks are drawn without repeats (a new round starts if N exceeds the library).
/// Difficulty rises from <c>difficultyStart</c> to <c>difficultyEnd</c> along the chunks: only chunks whose
/// difficulty range contains the current difficulty can be drawn (falls back to the unused chunks with the closest difficulty if none fits).
/// </para>
/// <para>
/// Each chunk's Entree is snapped onto the previous chunk's Sortie. Candidates whose bounds overlap already
/// placed chunks (e.g. a turn looping back onto the map) are rejected and another one is tried. Candidates whose
/// junction is blocked (the previous exit opens onto one of their walls) are always rejected.
/// </para>
/// <para>
/// Same seed = same campaign (the seed comes from the main menu through <see cref="GameSession"/>).
/// Right-click the component > "Aperçu" to preview a campaign in the editor without entering Play mode.
/// </para>
/// Runs early (execution order -100) so the level exists before the player and checkpoints initialise.
/// </remarks>
[DefaultExecutionOrder(-100)] // before the player and the checkpoints
public class CampaignGenerator : MonoBehaviour
{
    [SerializeField] private ChunkLibrary library;

    [Header("Length and difficulty")]
    [Tooltip("Number of climbing chunks (not counting the start, rest and finish chunks).\n" +
             "0 = EVERY climbing chunk of the library, each exactly once. A chunk is never drawn twice in a round.")]
    [Min(0)] [SerializeField] private int normalChunkCount = 0;
    [Tooltip("A rest stop (Repos chunk) every X climbing chunks. 0 = never.")]
    [Min(0)] [SerializeField] private int restEvery = 3;
    [Range(1, 5)] [SerializeField] private int difficultyStart = 1;
    [Range(1, 5)] [SerializeField] private int difficultyEnd = 5;
    [Tooltip("Avoids drawing the same chunk twice in a row.")]
    [SerializeField] private bool avoidRepeat = true;

    [Header("Seed (randomness)")]
    [Tooltip("Checked: the seed comes from the main menu (a new campaign every time). Unchecked: uses 'seed' below.")]
    [SerializeField] private bool useSessionSeed = true;
    [SerializeField] private int seed = 12345;

    private const string RootName = "Campagne_Generee";
    private readonly List<Bounds> placedBounds = new List<Bounds>(); // committed chunk bounds, in placement order
    private System.Random rng;
    private Transform root;

    /// <summary>The seed used by the last call to <see cref="Generate"/>.</summary>
    public int UsedSeed { get; private set; }
    /// <summary>Chunk instances placed so far, in order (index 0 = the Depart chunk).</summary>
    public List<MapChunk> Placed { get; } = new List<MapChunk>();

    private void Awake()
    {
        Generate(useSessionSeed ? GameSession.CampaignSeed : seed);
        PlacePlayer();
    }

    // ------------------------------------------------------------------
    //  Generation
    // ------------------------------------------------------------------

    /// <summary>
    /// Clears any previous campaign and builds a new one under a "Campagne_Generee" root object.
    /// In edit mode the result is flagged DontSave (preview only, not saved with the scene).
    /// </summary>
    /// <param name="usedSeed">Random seed; the same seed always produces the same campaign.</param>
    public void Generate(int usedSeed)
    {
        Clear();
        if (library == null) { Debug.LogError("[Campagne] Pas de bibliothèque (ChunkLibrary) !"); return; }
        UsedSeed = usedSeed;
        rng = new System.Random(usedSeed);
        root = new GameObject(RootName).transform;
        if (!Application.isPlaying) root.gameObject.hideFlags = HideFlags.DontSave; // the preview is not saved

        // 1. Start
        MapChunk prev = Spawn(Pick(library.OfType(MapChunk.ChunkType.Depart)), null);
        if (prev == null) { Debug.LogError("[Campagne] Il faut au moins un bout de type Depart."); return; }

        // 2. Climbing chunks (+ rest stops). Each Normal chunk is used at most once (0 = every one of them, once).
        List<MapChunk> allNormal = library.OfType(MapChunk.ChunkType.Normal);
        var unused = new List<MapChunk>(allNormal);
        int total = normalChunkCount > 0 ? normalChunkCount : allNormal.Count;
        for (int i = 0; i < total; i++)
        {
            if (unused.Count == 0) unused.AddRange(allNormal); // more slots than chunks: start a new round

            // Difficulty ramps linearly from difficultyStart (first chunk) to difficultyEnd (last chunk).
            float t = total <= 1 ? 1f : i / (float)(total - 1);
            int difficulty = Mathf.RoundToInt(Mathf.Lerp(difficultyStart, difficultyEnd, t));
            MapChunk placed = SpawnBest(ClosestDifficulty(unused, difficulty), prev);
            if (placed == null) continue;
            unused.Remove(prefabOf[placed]);
            prev = placed;

            // No rest stop right before the finish.
            bool isLast = i == total - 1;
            if (restEvery > 0 && (i + 1) % restEvery == 0 && !isLast)
                prev = SpawnBest(library.OfType(MapChunk.ChunkType.Repos), prev) ?? prev;
        }

        // 3. Finish
        SpawnBest(library.OfType(MapChunk.ChunkType.Arrivee), prev);

        var names = new System.Text.StringBuilder();
        foreach (var c in Placed) names.Append(c.name.Replace("(Clone)", "")).Append(" > ");
        Debug.Log($"[Campagne] Graine {usedSeed} : {Placed.Count} bouts. {names}FIN");
    }

    /// <summary>
    /// The chunks of <paramref name="pool"/> that fit <paramref name="difficulty"/>; if none does, the ones whose
    /// difficulty range is the closest to it (so every chunk still gets used, in a sensible order).
    /// </summary>
    private static List<MapChunk> ClosestDifficulty(List<MapChunk> pool, int difficulty)
    {
        var fitting = pool.FindAll(c => c.FitsDifficulty(difficulty));
        if (fitting.Count > 0) return fitting;
        int best = int.MaxValue;
        foreach (MapChunk c in pool) best = Mathf.Min(best, c.DifficultyDistance(difficulty));
        return pool.FindAll(c => c.DifficultyDistance(difficulty) == best);
    }

    /// <summary>
    /// Tries the candidates (drawn at random, weighted) until one does not overlap anything already placed.
    /// If all overlap, a random candidate is placed anyway.
    /// </summary>
    /// <returns>The placed chunk, or null if nothing could be spawned.</returns>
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
            bool passable = PassageClear(prev, chunk, out string blocker);
            if (passable && !Overlaps(chunk)) { Commit(chunk); return chunk; }
            if (!passable)
                Debug.LogWarning($"[Campagne] {prefab.name} rejeté après {prefabOf[prev].name} : la sortie donne contre « {blocker} ».");
            // Overlap (e.g. a turn that loops back onto the map) or blocked junction -> try another chunk.
            Placed.Remove(chunk);
            DestroyChunk(chunk);
            pool.Remove(prefab);
        }

        // Last resort: accept an overlap, but never a blocked junction (the player would be stuck).
        Debug.LogWarning("[Campagne] Tous les bouts chevauchent la map ou bloquent la sortie : on garde le premier passable.");
        foreach (MapChunk prefab in candidates)
        {
            MapChunk chunk = Spawn(prefab, prev);
            if (chunk == null) continue;
            if (PassageClear(prev, chunk, out _)) { Commit(chunk); return chunk; }
            Placed.Remove(chunk);
            DestroyChunk(chunk);
        }
        Debug.LogError("[Campagne] Aucun bout ne laisse passer le joueur après " + prefabOf[prev].name + ".");
        return null;
    }

    // ------------------------------------------------------------------
    //  Junction check
    // ------------------------------------------------------------------

    private const float PassageRadius = 0.25f;   // player body radius used by the probe (m)
    private const float PassageHeadroom = 1.5f;  // the probe checks from 0.2 m to PassageHeadroom + radius above the floor
    private const float PassageBehind = 0.6f;    // starts this far before the previous chunk's Sortie
    private const float PassageAhead = 3f;       // and ends this far past the new chunk's Entree

    /// <summary>
    /// Checks that the player can walk from <paramref name="prev"/>'s Sortie into <paramref name="chunk"/>:
    /// a body-sized capsule is swept (in 0.2 m steps) from just before the Sortie to <see cref="PassageAhead"/> m
    /// past the Entree, and must not touch any solid collider of either chunk (e.g. a climbing wall built right
    /// against the Entree, which would face the previous chunk's exit tunnel).
    /// </summary>
    /// <param name="prev">Chunk the player comes from (null = first chunk, always clear).</param>
    /// <param name="chunk">Newly aligned chunk.</param>
    /// <param name="blocker">Name of the first blocking collider, or null.</param>
    /// <returns>True if the junction is walkable.</returns>
    private static bool PassageClear(MapChunk prev, MapChunk chunk, out string blocker)
    {
        blocker = null;
        if (prev == null || prev.Sortie == null || chunk.Entree == null) return true;

        Vector3 lift = Vector3.up * 0.02f;
        Vector3 from = prev.Sortie.position - prev.Sortie.forward * PassageBehind + lift;
        Vector3 to = chunk.Entree.position + chunk.Entree.forward * PassageAhead + lift;
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / 0.2f));
        for (int i = 0; i <= steps; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / (float)steps);
            Collider[] hits = Physics.OverlapCapsule(p + Vector3.up * (0.2f + PassageRadius), p + Vector3.up * PassageHeadroom,
                                                     PassageRadius, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider h in hits)
            {
                if (!h.transform.IsChildOf(prev.transform) && !h.transform.IsChildOf(chunk.transform)) continue;
                blocker = h.name;
                return false;
            }
        }
        return true;
    }

    // Maps each placed instance to the prefab it was instantiated from (used by avoidRepeat).
    private readonly Dictionary<MapChunk, MapChunk> prefabOf = new Dictionary<MapChunk, MapChunk>();

    /// <summary>
    /// Instantiates <paramref name="prefab"/> under the root and snaps its Entree onto <paramref name="prev"/>'s Sortie
    /// (or onto this generator's transform for the first chunk, which is committed immediately).
    /// The chunk is added to <see cref="Placed"/> but, except for the first one, not committed to the overlap list.
    /// </summary>
    /// <returns>The new instance, or null if the prefab is null or an anchor is missing.</returns>
    private MapChunk Spawn(MapChunk prefab, MapChunk prev)
    {
        if (prefab == null) return null;
        if (prefab.Entree == null) { Debug.LogError($"[Campagne] {prefab.name} n'a pas d'Entree."); return null; }
        MapChunk chunk = Instantiate(prefab, root);
        chunk.name = $"{Placed.Count:00}_{prefab.name}";
        if (Application.isPlaying) WorldUV.Apply(chunk.transform); // textures at the correct world scale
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
        Physics.SyncTransforms(); // so collider bounds follow the new position
        prefabOf[chunk] = prefab;
        Placed.Add(chunk);
        return chunk;
    }

    // Records the chunk's bounds as occupied space for later overlap tests.
    private void Commit(MapChunk chunk)
    {
        if (chunk == null) return;
        Bounds b = chunk.ComputeBounds();
        b.Expand(-0.2f); // small margin: two chunks that merely touch do not "overlap"
        placedBounds.Add(b);
    }

    private bool Overlaps(MapChunk chunk)
    {
        Bounds b = chunk.ComputeBounds();
        b.Expand(-0.2f);
        // Skip the previous chunk (the last committed one): being attached to it is expected.
        for (int i = 0; i < placedBounds.Count - 1; i++)
            if (placedBounds[i].Intersects(b)) return true;
        return false;
    }

    /// <summary>Weighted random draw based on each chunk's <see cref="MapChunk.Weight"/>.</summary>
    /// <returns>The drawn chunk, or null if the list is empty or the total weight is 0.</returns>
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
        return list[list.Count - 1]; // floating-point safety net
    }

    // Teleports the player to the first chunk's Entree (yaw only) and makes it the respawn point.
    private void PlacePlayer()
    {
        if (Placed.Count == 0) return;
        var player = FindFirstObjectByType<ClimbingLocomotion>();
        if (player == null) return;
        Transform start = Placed[0].Entree;
        var cc = player.GetComponent<CharacterController>();
        // The CharacterController must be disabled, otherwise it overrides the teleport.
        bool ccOn = cc != null && cc.enabled;
        if (ccOn) cc.enabled = false;
        player.transform.SetPositionAndRotation(start.position, Quaternion.Euler(0f, start.eulerAngles.y, 0f));
        if (ccOn) cc.enabled = true;
        player.SetRespawnPoint(start.position);
    }

    // ------------------------------------------------------------------
    //  Cleanup + editor preview
    // ------------------------------------------------------------------

    [ContextMenu("Aperçu (nouvelle graine)")]
    private void PreviewNewSeed() => Generate(Random.Range(1, int.MaxValue));

    [ContextMenu("Aperçu (graine 'seed')")]
    private void PreviewSeed() => Generate(seed);

    /// <summary>Destroys every generated campaign root (including editor previews) and resets the generator's state.</summary>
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
        g.SetActive(false); // Destroy() only takes effect at the end of the frame: hide it right away (also stops GameObject.Find from looping)
        if (Application.isPlaying) Destroy(g); else DestroyImmediate(g);
    }
}
