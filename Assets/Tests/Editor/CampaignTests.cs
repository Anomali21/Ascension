using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fast EditMode tests for the campaign: map chunk validity and correctness of the procedural generation.
/// </summary>
/// <remarks>
/// The Test Runner executes them in a temporary scene, so the scene currently open in the editor is not modified.
/// Requires the chunk library asset at <see cref="CampaignEditorTools.LibraryPath"/>.
/// </remarks>
public class CampaignTests
{
    private ChunkLibrary library;
    // Objects created by a test, destroyed in TearDown.
    private readonly List<GameObject> created = new List<GameObject>();

    /// <summary>Loads the chunk library and fails the test immediately if it is missing.</summary>
    [SetUp]
    public void SetUp()
    {
        library = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(CampaignEditorTools.LibraryPath);
        Assert.IsNotNull(library, "Library not found: " + CampaignEditorTools.LibraryPath);
    }

    /// <summary>Destroys everything the test created, including the generated campaign root (the Test Runner works in a temporary scene).</summary>
    [TearDown]
    public void TearDown()
    {
        foreach (var g in created) if (g != null) Object.DestroyImmediate(g);
        created.Clear();
        var generated = GameObject.Find("Campagne_Generee");
        if (generated != null) Object.DestroyImmediate(generated);
    }

    // Registers a component's GameObject for cleanup in TearDown and returns the component.
    private T Track<T>(T c) where T : Component { created.Add(c.gameObject); return c; }

    // Creates a CampaignGenerator wired to the library with the given chunk count and rest frequency.
    private CampaignGenerator NewGenerator(int normalCount = 6, int restEvery = 3)
    {
        var gen = Track(new GameObject("TestGenerator").AddComponent<CampaignGenerator>());
        var so = new SerializedObject(gen);
        so.FindProperty("library").objectReferenceValue = library;
        so.FindProperty("normalChunkCount").intValue = normalCount;
        so.FindProperty("restEvery").intValue = restEvery;
        so.ApplyModifiedPropertiesWithoutUndo();
        return gen;
    }

    // ------------------------------------------------------------------
    //  Map chunks
    // ------------------------------------------------------------------

    /// <summary>Verifies the library contains at least one start, normal and finish chunk, and no missing (deleted) entries.</summary>
    [Test]
    public void Library_HasEveryChunkType()
    {
        Assert.IsNotEmpty(library.OfType(MapChunk.ChunkType.Depart), "At least one Depart chunk is required.");
        Assert.IsNotEmpty(library.OfType(MapChunk.ChunkType.Normal), "At least one Normal chunk is required.");
        Assert.IsNotEmpty(library.OfType(MapChunk.ChunkType.Arrivee), "At least one Arrivee chunk is required.");
        CollectionAssert.AllItemsAreNotNull(library.chunks, "A library chunk was deleted: run Campaign > Add all chunks to the library again.");
    }

    /// <summary>Verifies every difficulty level from 1 to 5 has at least one normal chunk.</summary>
    [Test]
    public void EveryDifficulty_HasANormalChunk()
    {
        for (int d = 1; d <= 5; d++)
        {
            int level = d;
            Assert.IsTrue(library.OfType(MapChunk.ChunkType.Normal).Exists(c => c.FitsDifficulty(level)),
                $"No Normal chunk for difficulty {d}.");
        }
    }

    /// <summary>
    /// Verifies one library chunk (one test case per chunk): it has an entry point; non-finish chunks have an upright exit
    /// with floor under it and 1.5 m in front of it; start chunks have floor under the entry point.
    /// </summary>
    /// <param name="chunkName">Name of the chunk prefab in the library.</param>
    [TestCaseSource(nameof(ChunkNames))]
    public void Chunk_IsValid(string chunkName)
    {
        MapChunk prefab = library.chunks.Find(c => c != null && c.name == chunkName);
        MapChunk c = Track(Object.Instantiate(prefab));
        // Colliders of a freshly instantiated object must be synced before ClosestPoint/bounds queries.
        Physics.SyncTransforms();

        Assert.IsNotNull(c.Entree, "No Entree (entry).");
        if (c.Type != MapChunk.ChunkType.Arrivee)
        {
            Assert.IsNotNull(c.Sortie, "No Sortie (exit).");
            Assert.IsTrue(MapChunkEditor.HasFloor(c, c.Sortie.position), "No floor under the Sortie.");
            Assert.IsTrue(MapChunkEditor.HasFloor(c, c.Sortie.position + c.Sortie.forward * 1.4f),
                "The floor does not reach 1.5 m in front of the Sortie.");
            Assert.AreEqual(0f, Vector3.Angle(Vector3.up, c.Sortie.up), 0.5f, "The Sortie is tilted (X or Z rotation).");
        }
        if (c.Type == MapChunk.ChunkType.Depart)
            Assert.IsTrue(MapChunkEditor.HasFloor(c, c.Entree.position), "Start: no floor under the Entree.");
    }

    // Test case source: names of all non-null chunks in the library (empty if the library is missing).
    private static IEnumerable<string> ChunkNames()
    {
        var lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(CampaignEditorTools.LibraryPath);
        if (lib == null) yield break;
        foreach (var c in lib.chunks) if (c != null) yield return c.name;
    }

    // ------------------------------------------------------------------
    //  Generation
    // ------------------------------------------------------------------

    /// <summary>
    /// Verifies, for seeds 1 to 20, the campaign structure (chunk count, start first, finish last), that each chunk's entry
    /// matches the previous chunk's exit in position and rotation, and that non-adjacent chunks do not overlap.
    /// </summary>
    [Test]
    public void Generate_ManySeeds_StructureJointsAndNoOverlap()
    {
        var gen = NewGenerator(normalCount: 6, restEvery: 3);
        for (int seed = 1; seed <= 20; seed++)
        {
            gen.Generate(seed);
            Physics.SyncTransforms();
            var placed = gen.Placed;

            // Start + 6 Normal + 1 Rest (after the 3rd) + Finish = 9
            Assert.AreEqual(9, placed.Count, $"Seed {seed}: wrong number of chunks.");
            Assert.AreEqual(MapChunk.ChunkType.Depart, placed[0].Type, $"Seed {seed}: does not start with a Depart chunk.");
            Assert.AreEqual(MapChunk.ChunkType.Arrivee, placed[placed.Count - 1].Type, $"Seed {seed}: does not end with an Arrivee chunk.");

            for (int i = 1; i < placed.Count; i++)
            {
                Assert.AreEqual(0f, Vector3.Distance(placed[i - 1].Sortie.position, placed[i].Entree.position), 0.01f,
                    $"Seed {seed}: {placed[i].name} is not attached to the previous chunk.");
                Assert.AreEqual(0f, Quaternion.Angle(placed[i - 1].Sortie.rotation, placed[i].Entree.rotation), 0.5f,
                    $"Seed {seed}: {placed[i].name} is not rotated like the previous Sortie.");
            }

            // Adjacent chunks touch by design, so only pairs at least 2 apart are checked; bounds are shrunk by 0.2 m
            // to tolerate contact at shared faces.
            for (int i = 0; i < placed.Count; i++)
                for (int j = i + 2; j < placed.Count; j++)
                {
                    Bounds a = placed[i].ComputeBounds(); a.Expand(-0.2f);
                    Bounds b = placed[j].ComputeBounds(); b.Expand(-0.2f);
                    Assert.IsFalse(a.Intersects(b), $"Graine {seed} : {placed[i].name} chevauche {placed[j].name}.");
                }
        }
        gen.Clear();
    }

    /// <summary>Verifies generation is deterministic: the same seed yields the same chunks at the same positions.</summary>
    [Test]
    public void Generate_SameSeed_SameCampaign()
    {
        var gen = NewGenerator();
        gen.Generate(777);
        var first = gen.Placed.ConvertAll(c => c.name + c.transform.position);
        gen.Generate(777);
        var second = gen.Placed.ConvertAll(c => c.name + c.transform.position);
        CollectionAssert.AreEqual(first, second);
        gen.Clear();
    }

    /// <summary>Verifies a rest chunk is inserted after every <c>restEvery</c> normal chunks (but not right before the finish).</summary>
    [Test]
    public void Generate_RestChunkInsertedEveryX()
    {
        var gen = NewGenerator(normalCount: 6, restEvery: 2);
        gen.Generate(5);
        // Expected sequence: Start N N Rest N N Rest N N Finish
        var types = gen.Placed.ConvertAll(c => c.Type);
        Assert.AreEqual(MapChunk.ChunkType.Repos, types[3]);
        Assert.AreEqual(MapChunk.ChunkType.Repos, types[6]);
        Assert.AreEqual(10, types.Count);
        gen.Clear();
    }

    /// <summary>Verifies <c>AlignEntreeTo</c> moves and rotates the chunk so its entry point lands exactly on the given anchor.</summary>
    [Test]
    public void AlignEntreeTo_PutsEntreeExactlyOnAnchor()
    {
        MapChunk c = Track(Object.Instantiate(library.OfType(MapChunk.ChunkType.Normal)[0]));
        var pos = new Vector3(3f, 7f, -2f);
        var rot = Quaternion.Euler(0f, 90f, 0f);
        c.AlignEntreeTo(pos, rot);
        Assert.AreEqual(0f, Vector3.Distance(pos, c.Entree.position), 0.001f);
        Assert.AreEqual(0f, Quaternion.Angle(rot, c.Entree.rotation), 0.1f);
    }
}
