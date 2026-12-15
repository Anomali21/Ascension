using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Tests EN JEU (le Play mode est lancé automatiquement, plus lents : quelques secondes chacun).
/// Chaque test charge sa scène en Play mode : ta scène ouverte n'est pas modifiée.
/// </summary>
public class GameplayTests
{
    private const string TowerScene = "Assets/Scenes/ClimbingTower.unity";

    // On entre en Play mode au 1er test et on y RESTE jusqu'à la fin (chaque test recharge sa scène).
    // Sortir / rentrer entre chaque test perturbe le Test Runner (et c'est plus lent).
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying) yield return new EnterPlayMode();
        Time.timeScale = 1f;
    }

    [OneTimeTearDown]
    public void StopPlayMode()
    {
        if (Application.isPlaying) EditorApplication.isPlaying = false;
    }

    // ------------------------------------------------------------------
    //  Marteau
    // ------------------------------------------------------------------

    [UnityTest]
    public IEnumerator Hammer_KillsFlyingMonster() => HammerKills("FlyingMonster");

    [UnityTest]
    public IEnumerator Hammer_KillsTentacleMonster() => HammerKills("TentacleMonster");

    private IEnumerator HammerKills(string monsterName)
    {
        yield return Load(TowerScene);
        var inv = Object.FindFirstObjectByType<PlayerInventory>();
        Assert.IsInstanceOf<HammerItem>(inv.SelectedItem, "Le marteau devrait être sélectionné au départ.");

        Monster m = SpawnFrozenMonster(monsterName, inv.Head, 1.2f);
        int hp = m.Health, hits = 0;
        while (m != null && hits < hp + 2)
        {
            Assert.IsTrue(inv.UseSelected(inv.RightHand, inv.Head.position, inv.Head.forward), "Le marteau n'a pas pu être utilisé.");
            hits++;
            yield return Wait(0.45f); // temps de recharge du marteau
        }
        Assert.IsTrue(m == null, $"{monsterName} toujours vivant après {hits} coups (PV {m?.Health}).");
        Assert.AreEqual(hp, hits, $"{monsterName} devrait mourir en {hp} coups.");
    }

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
    //  Objets
    // ------------------------------------------------------------------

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
            Teleport(new Vector3(p.transform.position.x, 0f, p.transform.position.z - 0.3f));
            yield return Wait(0.5f);
            Assert.AreEqual(before + 1, inv.Items.Count, $"{p.name} n'a pas été ramassé.");
        }
    }

    // ------------------------------------------------------------------
    //  Menus et campagne
    // ------------------------------------------------------------------

    [UnityTest]
    public IEnumerator MainMenu_EveryEntryLoadsItsScene()
    {
        yield return Load(GameSession.MainMenuScene);
        var menu = Object.FindFirstObjectByType<MainMenu>();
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

    [UnityTest]
    public IEnumerator Death_RespawnMenu_CanGoBackToMainMenu()
    {
        yield return Load(TowerScene);
        Object.FindFirstObjectByType<PlayerHealth>().Kill();
        var menu = Object.FindFirstObjectByType<RespawnMenu>();
        float t = Time.realtimeSinceStartup;
        while (!menu.IsVisible && Time.realtimeSinceStartup - t < 5f) yield return null;
        Assert.IsTrue(menu.IsVisible, "Le menu de mort n'est pas apparu.");
        menu.Choose(2);
        yield return WaitForScene(GameSession.MainMenuScene);
        Assert.AreEqual(GameSession.MainMenuScene, SceneManager.GetActiveScene().path);
    }

    // ------------------------------------------------------------------
    //  Outils
    // ------------------------------------------------------------------

    private static IEnumerator Load(string path)
    {
        EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
        yield return WaitForScene(path);
        Assert.AreEqual(path, SceneManager.GetActiveScene().path, "Scène non chargée : " + path);
        // On retire les monstres de la scène : ils pourraient gêner le test.
        foreach (var s in Object.FindObjectsByType<MonsterSpawner>(FindObjectsSortMode.None)) Object.Destroy(s.gameObject);
        foreach (var m in Object.FindObjectsByType<Monster>(FindObjectsSortMode.None)) Object.Destroy(m.gameObject);
        yield return null;
        yield return null;
    }

    private static IEnumerator WaitForScene(string path)
    {
        float t = Time.realtimeSinceStartup;
        while ((SceneManager.GetActiveScene().path != path || !SceneManager.GetActiveScene().isLoaded)
               && Time.realtimeSinceStartup - t < 15f)
            yield return null;
        yield return null;
    }

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    /// <summary>Fait apparaître un monstre devant (distance > 0) ou derrière (distance < 0) la tête, immobile.</summary>
    private static Monster SpawnFrozenMonster(string prefabName, Transform head, float distance)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<Monster>($"Assets/Asset/Prefab/Monsters/{prefabName}.prefab");
        Assert.IsNotNull(prefab, "Prefab introuvable : " + prefabName);
        Monster m = Object.Instantiate(prefab, head.position + head.forward * distance, Quaternion.identity);
        m.enabled = false; // il ne bouge pas (TakeDamage marche quand même)
        Physics.SyncTransforms();
        return m;
    }

    private static void Teleport(Vector3 position)
    {
        var p = Object.FindFirstObjectByType<ClimbingLocomotion>();
        var cc = p.GetComponent<CharacterController>();
        cc.enabled = false;
        p.transform.position = position;
        cc.enabled = true;
    }
}
