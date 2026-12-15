using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tests RAPIDES (EditMode) de la campagne : bouts de map valides et génération correcte.
/// Le Test Runner les lance dans une scène temporaire : ta scène ouverte n'est pas modifiée.
/// </summary>
public class CampaignTests
{
    private ChunkLibrary library;
    private readonly List<GameObject> created = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        library = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(CampaignEditorTools.LibraryPath);
        Assert.IsNotNull(library, "Bibliothèque introuvable : " + CampaignEditorTools.LibraryPath);
    }

    /// <summary>On supprime tout ce que le test a créé (le Test Runner travaille dans une scène temporaire).</summary>
    [TearDown]
    public void TearDown()
    {
        foreach (var g in created) if (g != null) Object.DestroyImmediate(g);
        created.Clear();
        var generated = GameObject.Find("Campagne_Generee");
        if (generated != null) Object.DestroyImmediate(generated);
    }

    private T Track<T>(T c) where T : Component { created.Add(c.gameObject); return c; }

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
    //  Les bouts de map
    // ------------------------------------------------------------------

    [Test]
    public void Library_HasEveryChunkType()
    {
        Assert.IsNotEmpty(library.OfType(MapChunk.ChunkType.Depart), "Il faut au moins un bout Depart.");
        Assert.IsNotEmpty(library.OfType(MapChunk.ChunkType.Normal), "Il faut au moins un bout Normal.");
        Assert.IsNotEmpty(library.OfType(MapChunk.ChunkType.Arrivee), "Il faut au moins un bout Arrivee.");
        CollectionAssert.AllItemsAreNotNull(library.chunks, "Un bout de la bibliothèque a été supprimé : relance Campagne > Ranger tous les bouts.");
    }

    [Test]
    public void EveryDifficulty_HasANormalChunk()
    {
        for (int d = 1; d <= 5; d++)
        {
            int level = d;
            Assert.IsTrue(library.OfType(MapChunk.ChunkType.Normal).Exists(c => c.FitsDifficulty(level)),
                $"Aucun bout Normal pour la difficulté {d}.");
        }
    }

    /// <summary>Un test par bout de map : Entree, Sortie, sol sous la Sortie et 1,5 m devant.</summary>
    [TestCaseSource(nameof(ChunkNames))]
    public void Chunk_IsValid(string chunkName)
    {
        MapChunk prefab = library.chunks.Find(c => c != null && c.name == chunkName);
        MapChunk c = Track(Object.Instantiate(prefab));
        Physics.SyncTransforms();

        Assert.IsNotNull(c.Entree, "Pas d'Entree.");
        if (c.Type != MapChunk.ChunkType.Arrivee)
        {
            Assert.IsNotNull(c.Sortie, "Pas de Sortie.");
            Assert.IsTrue(MapChunkEditor.HasFloor(c, c.Sortie.position), "Pas de sol sous la Sortie.");
            Assert.IsTrue(MapChunkEditor.HasFloor(c, c.Sortie.position + c.Sortie.forward * 1.4f),
                "Le sol ne va pas jusqu'à 1,5 m devant la Sortie.");
            Assert.AreEqual(0f, Vector3.Angle(Vector3.up, c.Sortie.up), 0.5f, "La Sortie est penchée (rotation X ou Z).");
        }
        if (c.Type == MapChunk.ChunkType.Depart)
            Assert.IsTrue(MapChunkEditor.HasFloor(c, c.Entree.position), "Départ : pas de sol sous l'Entree.");
    }

    private static IEnumerable<string> ChunkNames()
    {
        var lib = AssetDatabase.LoadAssetAtPath<ChunkLibrary>(CampaignEditorTools.LibraryPath);
        if (lib == null) yield break;
        foreach (var c in lib.chunks) if (c != null) yield return c.name;
    }

    // ------------------------------------------------------------------
    //  La génération
    // ------------------------------------------------------------------

    [Test]
    public void Generate_ManySeeds_StructureJointsAndNoOverlap()
    {
        var gen = NewGenerator(normalCount: 6, restEvery: 3);
        for (int seed = 1; seed <= 20; seed++)
        {
            gen.Generate(seed);
            Physics.SyncTransforms();
            var placed = gen.Placed;

            // Départ + 6 Normal + 1 Repos (après le 3e) + Arrivée = 9
            Assert.AreEqual(9, placed.Count, $"Graine {seed} : mauvais nombre de bouts.");
            Assert.AreEqual(MapChunk.ChunkType.Depart, placed[0].Type, $"Graine {seed} : ne commence pas par un Départ.");
            Assert.AreEqual(MapChunk.ChunkType.Arrivee, placed[placed.Count - 1].Type, $"Graine {seed} : ne finit pas par une Arrivée.");

            for (int i = 1; i < placed.Count; i++)
            {
                Assert.AreEqual(0f, Vector3.Distance(placed[i - 1].Sortie.position, placed[i].Entree.position), 0.01f,
                    $"Graine {seed} : {placed[i].name} n'est pas collé au bout précédent.");
                Assert.AreEqual(0f, Quaternion.Angle(placed[i - 1].Sortie.rotation, placed[i].Entree.rotation), 0.5f,
                    $"Graine {seed} : {placed[i].name} n'est pas tourné comme la Sortie précédente.");
            }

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

    [Test]
    public void Generate_RestChunkInsertedEveryX()
    {
        var gen = NewGenerator(normalCount: 6, restEvery: 2);
        gen.Generate(5);
        // D N N R N N R N N A
        var types = gen.Placed.ConvertAll(c => c.Type);
        Assert.AreEqual(MapChunk.ChunkType.Repos, types[3]);
        Assert.AreEqual(MapChunk.ChunkType.Repos, types[6]);
        Assert.AreEqual(10, types.Count);
        gen.Clear();
    }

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
