# Tests automatiques

Ils vérifient en quelques secondes que les fonctionnalités marchent toujours. **Lance-les avant chaque commit**, ou après une grosse modification.

## Lancer les tests

1. **Window > General > Test Runner**
2. Onglet **EditMode**, puis **Run All**
   - Coche verte = OK. Croix rouge = cassé : clique sur le test pour lire le message (en français).
   - Les tests « en jeu » lancent le Play mode tout seuls. N'y touche pas pendant ce temps (environ 1 minute).
3. Enregistre ta scène avant : le Test Runner peut te le demander.

## Ce qui est testé (`Assets/Tests/Editor/`)

| Fichier | Rapide ? | Vérifie |
|---|---|---|
| `CampaignTests.cs` | oui | Chaque bout de map (Entree, Sortie, sol). Génération sur 20 graines : Départ en premier, Arrivée en dernier, raccords exacts, pas de chevauchement. Même graine = même map. Repos tous les X bouts. |
| `ProjectSetupTests.cs` | oui | Scènes présentes et dans les Build Settings (MainMenu en 1er). Entrées du menu valides. Marteau en 1er objet de départ. Objets à tester à gauche et à droite dans la tour. |
| `GameplayTests.cs` | ~1 min | **En jeu** : le marteau tue le monstre volant et le monstre à tentacules, mais pas un monstre derrière soi. Départ avec le marteau seul, puis ramassage des 5 objets. Chaque entrée du menu charge sa scène. La campagne place le joueur au départ. Mort → menu → « Menu principal ». |

## Ajouter un test

Copie un test existant dans le bon fichier :

```csharp
[Test]                       // test rapide (pas de Play mode)
public void MonTest()
{
    Assert.AreEqual(attendu, obtenu, "Message si ça casse");
}

[UnityTest]                  // test en jeu (dans GameplayTests)
public IEnumerator MonTestEnJeu()
{
    yield return Load("Assets/Scenes/ClimbingTower.unity");  // charge la scène (les monstres sont retirés)
    // ... agir ...
    yield return Wait(0.5f);                                  // laisser le jeu tourner
    Assert.IsTrue(condition, "Message si ça casse");
}
```

Bonne habitude : **quand tu corriges un bug, ajoute un test qui l'aurait détecté**. Il ne reviendra plus en douce.
