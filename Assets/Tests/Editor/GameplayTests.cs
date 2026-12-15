using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// In-game tests: Play mode is entered automatically, so they are slower (a few seconds each).
/// </summary>
/// <remarks>
/// Each test loads its own scene in Play mode, so the scene currently open in the editor is not modified.
/// Monsters and monster spawners are removed after each scene load so they cannot interfere with the tests.
/// </remarks>
public class GameplayTests
{
    private const string TowerScene = "Assets/Scenes/ClimbingTower.unity";

    /// <summary>Enters Play mode on the first test and stays in it for the whole fixture; resets the time scale.</summary>
    /// <remarks>
    /// Each test reloads its scene instead. Exiting and re-entering Play mode between tests disrupts the Test Runner
    /// (and is slower).
    /// </remarks>
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying) yield return new EnterPlayMode();
        Time.timeScale = 1f;
    }

    /// <summary>Exits Play mode once all tests of the fixture have run.</summary>
    [OneTimeTearDown]
    public void StopPlayMode()
    {
        if (Application.isPlaying) EditorApplication.isPlaying = false;
    }

    // ------------------------------------------------------------------
    //  Hammer
    // ------------------------------------------------------------------

    /// <summary>Verifies the hammer kills a flying monster in exactly as many hits as it has health points.</summary>
    [UnityTest]
    public IEnumerator Hammer_KillsFlyingMonster() => HammerKills("FlyingMonster");

    /// <summary>Verifies the hammer kills a tentacle monster in exactly as many hits as it has health points.</summary>
    [UnityTest]
    public IEnumerator Hammer_KillsTentacleMonster() => HammerKills("TentacleMonster");

    // Shared body: spawns a frozen monster 1.2 m in front of the head, hits it with the starting hammer (waiting out the
    // cooldown between hits) and checks it dies after exactly `Health` hits.
    private IEnumerator HammerKills(string monsterName)
    {
        yield return Load(TowerScene);
        var inv = Object.FindFirstObjectByType<PlayerInventory>();
        Assert.IsInstanceOf<HammerItem>(inv.SelectedItem, "Le marteau devrait être sélectionné au départ.");

        Monster m = SpawnFrozenMonster(monsterName, inv.Head, 1.2f);
        int hp = m.Health, hits = 0;
        // Unity's overloaded null check turns true once the monster has been destroyed.
        while (m != null && hits < hp + 2)
        {
            Assert.IsTrue(inv.UseSelected(inv.RightHand, inv.Head.position, inv.Head.forward), "Le marteau n'a pas pu être utilisé.");
            hits++;
            yield return Wait(0.45f); // Hammer cooldown.
        }
        Assert.IsTrue(m == null, $"{monsterName} toujours vivant après {hits} coups (PV {m?.Health}).");
        Assert.AreEqual(hp, hits, $"{monsterName} devrait mourir en {hp} coups.");
    }

    /// <summary>Verifies a hammer swing does not damage a monster located behind the player.</summary>
    [UnityTest]
    public IEnumerator Hammer_DoesNotHitMonsterBehind()
    {
        yield return Load(TowerScene);
        var inv = Object.FindFirstObjectByType<PlayerInventory>();
        Monster m = SpawnFrozenMonster("FlyingMonster", inv.Head, -1.2f);
        int hp = m.Health;
        inv.UseSelected(inv.RightHand, inv.Head.position, inv.Head.forward);
        yield return null;
        Assert.AreEqual(hp, m.Health, "Le marteau a touché un monstre DERRIÈRE le joueur.");
    }

    // ------------------------------------------------------------------
    //  Items
    // ------------------------------------------------------------------

    /// <summary>
    /// Verifies the tower scene starts with the hammer as the only item, and that walking onto each test pickup
    /// adds exactly one item to the inventory.
    /// </summary>
    [UnityTest]
    public IEnumerator Tower_StartsWithHammerOnly_ThenPicksUpTestItems()
    {
        yield return Load(TowerScene);
        var inv = Object.FindFirstObjectByType<PlayerInventory>();
        Assert.AreEqual(1, inv.Items.Count, "Au départ, seulement le marteau.");
        Assert.IsInstanceOf<HammerItem>(inv.Items[0]);

        var pickups = GameObject.Find("Objets_A_Tester").GetComponentsInChildren<ItemPickup>();
        Assert.Greater(pickups.Length, 0);
        foreach (var p in pickups)
        {
            int before = inv.Items.Count;
            // Place the player on the ground just in front of the pickup.
            Teleport(new Vector3(p.transform.position.x, 0f, p.transform.position.z - 0.3f));
            yield return Wait(0.5f);
            Assert.AreEqual(before + 1, inv.Items.Count, $"{p.name} n'a pas été ramassé.");
        }
    }

    // ------------------------------------------------------------------
    //  Menus and campaign
    // ------------------------------------------------------------------

    /// <summary>
    /// Verifies every main menu entry (except Quit) loads its scene; "New campaign" must load the Campaign scene.
    /// The menu scene is reloaded before each entry.
    /// </summary>
    [UnityTest]
    public IEnumerator MainMenu_EveryEntryLoadsItsScene()
    {
        yield return Load(GameSession.MainMenuScene);
        var menu = Object.FindFirstObjectByType<MainMenu>();
        // The entries array is private: read it through reflection.
        var entries = (MainMenu.Entry[])typeof(MainMenu)
            .GetField("entries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .GetValue(menu);

        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].action == MainMenu.Action.Quit) continue;
            string expected = entries[i].action == MainMenu.Action.NewCampaign ? GameSession.CampaignScene : entries[i].scenePath;
            yield return Load(GameSession.MainMenuScene);
            Object.FindFirstObjectByType<MainMenu>().Choose(i);
            yield return WaitForScene(expected);
            Assert.AreEqual(expected, SceneManager.GetActiveScene().path, $"« {entries[i].label} » n'a pas chargé {expected}.");
        }
    }

    /// <summary>
    /// Verifies the Campaign scene generates with the seed set in <see cref="GameSession"/>, sets the player's respawn point
    /// to the start chunk's entry, and that the player is still standing there after half a second.
    /// </summary>
    [UnityTest]
    public IEnumerator Campaign_GeneratesAndPlacesPlayerAtStart()
    {
        GameSession.CampaignSeed = 42;
        yield return Load(GameSession.CampaignScene);
        var gen = Object.FindFirstObjectByType<CampaignGenerator>();
        Assert.AreEqual(42, gen.UsedSeed);
        Assert.Greater(gen.Placed.Count, 2);
        var player = Object.FindFirstObjectByType<ClimbingLocomotion>();
        Assert.Less(Vector3.Distance(player.RespawnPoint, gen.Placed[0].Entree.position), 0.01f, "Mauvais point de réapparition.");
        yield return Wait(0.5f);
        Assert.Less(Vector3.Distance(player.transform.position, gen.Placed[0].Entree.position), 0.5f, "Le joueur n'est pas au départ (ou est tombé).");
    }

    /// <summary>Verifies that killing the player shows the respawn menu (within 5 s) and that its third option returns to the main menu.</summary>
    [UnityTest]
    public IEnumerator Death_RespawnMenu_CanGoBackToMainMenu()
    {
        yield return Load(TowerScene);
        Object.FindFirstObjectByType<PlayerHealth>().Kill();
        var menu = Object.FindFirstObjectByType<RespawnMenu>();
        // Real time is used because the death sequence may slow down or pause game time.
        float t = Time.realtimeSinceStartup;
        while (!menu.IsVisible && Time.realtimeSinceStartup - t < 5f) yield return null;
        Assert.IsTrue(menu.IsVisible, "Le menu de mort n'est pas apparu.");
        menu.Choose(2);
        yield return WaitForScene(GameSession.MainMenuScene);
        Assert.AreEqual(GameSession.MainMenuScene, SceneManager.GetActiveScene().path);
    }

    // ------------------------------------------------------------------
    //  Helpers
    // ------------------------------------------------------------------

    // Loads a scene in Play mode, asserts it became active, then removes all monsters and spawners
    // (they could interfere with the test) and waits two frames for the destruction to take effect.
    private static IEnumerator Load(string path)
    {
        EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
        yield return WaitForScene(path);
        Assert.AreEqual(path, SceneManager.GetActiveScene().path, "Scène non chargée : " + path);
        // Remove the monsters from the scene: they could interfere with the test.
        foreach (var s in Object.FindObjectsByType<MonsterSpawner>(FindObjectsSortMode.None)) Object.Destroy(s.gameObject);
        foreach (var m in Object.FindObjectsByType<Monster>(FindObjectsSortMode.None)) Object.Destroy(m.gameObject);
        yield return null;
        yield return null;
    }

    // Waits until the given scene is the active, loaded scene (15 s real-time timeout; the caller asserts the result), plus one frame.
    private static IEnumerator WaitForScene(string path)
    {
        float t = Time.realtimeSinceStartup;
        while ((SceneManager.GetActiveScene().path != path || !SceneManager.GetActiveScene().isLoaded)
               && Time.realtimeSinceStartup - t < 15f)
            yield return null;
        yield return null;
    }

    // Waits for the given duration in real time (independent of Time.timeScale).
    private static IEnumerator Wait(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    /// <summary>
    /// Spawns a motionless monster in front of the head (<paramref name="distance"/> &gt; 0) or behind it (<paramref name="distance"/> &lt; 0).
    /// </summary>
    /// <param name="prefabName">Monster prefab name in Assets/Asset/Prefab/Monsters/.</param>
    /// <param name="head">Player head transform used as reference.</param>
    /// <param name="distance">Signed distance along the head's forward axis, in metres.</param>
    /// <returns>The spawned monster, with its behaviour disabled.</returns>
    private static Monster SpawnFrozenMonster(string prefabName, Transform head, float distance)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<Monster>($"Assets/Asset/Prefab/Monsters/{prefabName}.prefab");
        Assert.IsNotNull(prefab, "Prefab introuvable : " + prefabName);
        Monster m = Object.Instantiate(prefab, head.position + head.forward * distance, Quaternion.identity);
        m.enabled = false; // It does not move (TakeDamage still works).
        Physics.SyncTransforms();
        return m;
    }

    // Moves the player rig; the CharacterController is disabled during the move because it would otherwise override the position.
    private static void Teleport(Vector3 position)
    {
        var p = Object.FindFirstObjectByType<ClimbingLocomotion>();
        var cc = p.GetComponent<CharacterController>();
        cc.enabled = false;
        p.transform.position = position;
        cc.enabled = true;
    }
}
