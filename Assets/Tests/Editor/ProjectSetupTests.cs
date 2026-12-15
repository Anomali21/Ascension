using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tests RAPIDES (EditMode) de la configuration : scènes, Build Settings, menu, objets de départ.
/// Les scènes sont ouvertes en plus de la tienne puis refermées (rien n'est modifié).
/// </summary>
public class ProjectSetupTests
{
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

    /// <summary>Ouvre une scène EN PLUS de la tienne, lance le test, puis la referme.</summary>
    private static void WithScene(string path, System.Action<Scene> test)
    {
        var already = SceneManager.GetSceneByPath(path);
        bool opened = !already.isLoaded;
        var scene = opened ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : already;
        try { test(scene); }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}
