using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fast EditMode tests for the project configuration: scenes, Build Settings, main menu and starting items.
/// </summary>
/// <remarks>
/// Scenes are opened additively next to the one currently open, then closed again; nothing is modified or saved.
/// </remarks>
public class ProjectSetupTests
{
    /// <summary>Verifies every game scene exists and is enabled in the Build Settings, with the main menu as the first (startup) scene.</summary>
    [Test]
    public void GameScenes_ExistAndAreInBuildSettings_MainMenuFirst()
    {
        var build = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
        Assert.IsNotEmpty(build);
        Assert.AreEqual(GameSession.MainMenuScene, build[0], "Le menu principal doit être la 1re scène (lancée au démarrage).");
        foreach (var path in GameScenesBuilder.GameScenes)
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), "Scène manquante : " + path);
            CollectionAssert.Contains(build, path, "Scène absente des Build Settings : " + path);
        }
    }

    /// <summary>Verifies the main menu has entries and every "load scene" entry points to an existing scene asset.</summary>
    [Test]
    public void MainMenu_EveryEntryPointsToAnExistingScene()
    {
        WithScene(GameSession.MainMenuScene, scene =>
        {
            var menu = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MainMenu>()).FirstOrDefault();
            Assert.IsNotNull(menu, "Pas de MainMenu dans la scène du menu.");
            var entries = new SerializedObject(menu).FindProperty("entries");
            Assert.Greater(entries.arraySize, 0);
            for (int i = 0; i < entries.arraySize; i++)
            {
                var e = entries.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("action").enumValueIndex != (int)MainMenu.Action.LoadScene) continue;
                string path = e.FindPropertyRelative("scenePath").stringValue;
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(path),
                    $"L'entrée « {e.FindPropertyRelative("label").stringValue} » vise une scène introuvable : {path}");
            }
        });
    }

    /// <summary>Verifies the scene's player inventory has starting items and that the hammer is the first one.</summary>
    /// <param name="path">Asset path of the scene to check.</param>
    [TestCase("Assets/Scenes/ClimbingTower.unity")]
    [TestCase(GameSession.CampaignScene)]
    public void Scene_StartsWithHammerFirst(string path)
    {
        WithScene(path, scene =>
        {
            var inv = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerInventory>()).FirstOrDefault();
            Assert.IsNotNull(inv, "Pas de PlayerInventory.");
            var items = new SerializedObject(inv).FindProperty("startingItems");
            Assert.Greater(items.arraySize, 0, "Aucun objet de départ.");
            Assert.IsInstanceOf<HammerItem>(items.GetArrayElementAtIndex(0).objectReferenceValue,
                "Le marteau doit être le 1er objet de départ.");
        });
    }

    /// <summary>Verifies the ClimbingTower scene has an "Objets_A_Tester" group with pickups on both sides (x &lt; 0 and x &gt; 0) of the start.</summary>
    [Test]
    public void ClimbingTower_HasTestItemsLeftAndRight()
    {
        WithScene("Assets/Scenes/ClimbingTower.unity", scene =>
        {
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Objets_A_Tester");
            Assert.IsNotNull(root, "Pas de groupe Objets_A_Tester (menu Escalade > Placer les objets à tester).");
            var pickups = root.GetComponentsInChildren<ItemPickup>();
            Assert.IsTrue(pickups.Any(p => p.transform.position.x < 0f), "Aucun objet à gauche.");
            Assert.IsTrue(pickups.Any(p => p.transform.position.x > 0f), "Aucun objet à droite.");
        });
    }

    /// <summary>
    /// Opens a scene additively (alongside the current one), runs the test on it, then closes it again.
    /// If the scene is already loaded, it is used as-is and left open.
    /// </summary>
    /// <param name="path">Asset path of the scene.</param>
    /// <param name="test">Assertions to run against the scene.</param>
    private static void WithScene(string path, System.Action<Scene> test)
    {
        var already = SceneManager.GetSceneByPath(path);
        bool opened = !already.isLoaded;
        var scene = opened ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : already;
        try { test(scene); }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}
