# Campagne : créer des bouts de map

La campagne est **générée au lancement** en enchaînant des *bouts de map* (prefabs) que tu conçois à la main :

```
Depart  →  Normal  →  Normal  →  Normal  →  Repos  →  Normal  →  ...  →  Arrivee
```

- La **difficulté monte** au fil de la partie (de 1 à 5) : un bout ne sort que si sa plage de difficulté correspond.
- Un bout **Repos** (checkpoint + objets) est inséré tous les X bouts.
- **Même graine = même campagne.** Le menu en tire une nouvelle à chaque « Campagne ». « Recommencer au début » garde la même.

## Les fichiers

| Quoi | Où |
|---|---|
| Scène du menu (lancée en premier) | `Assets/Scenes/MainMenu.unity` |
| Scène de la campagne | `Assets/Scenes/Campaign.unity` (objet `CampaignGenerator`) |
| Tes bouts de map (prefabs) | `Assets/Asset/Prefab/Chunks/` |
| La liste des bouts utilisables | `Assets/Asset/Campaign/ChunkLibrary.asset` |
| Scripts | `Assets/Script/Campaign/` (`MapChunk`, `ChunkLibrary`, `CampaignGenerator`) et `Assets/Script/Menu/` |

## Créer un bout de map pas à pas

1. Menu **Campagne > Nouveau bout de map (modèle)**.
   Un prefab `Chunk_Nouveau` est créé, ajouté à la bibliothèque et ouvert. Il contient déjà un mur, des prises, un plateau, une `Entree` et une `Sortie`.
2. **Renomme-le** (ex : `Chunk_Cheminee`) dans le dossier `Chunks`.
3. **Construis ton passage** : murs, prises (`ClimbHold_Rock`), rebords, objets, monstres... Tout doit être **enfant** de la racine du prefab.
4. Place les deux repères (sélectionne la racine pour voir les flèches dans la Scene view) :
   - **Entree** (sphère verte) : là où le joueur **arrive, au sol**.
     ⚠️ Ne mets **pas de sol** sous l'Entree : c'est le bout précédent qui le fournit. La seule exception est le bout **Depart**.
   - **Sortie** (sphère rouge) : là où le **bout suivant commence**, posée sur **ton** sol.
     Ton sol doit continuer **au moins 1,5 m devant la Sortie** : le mur du bout suivant commence là. Le rectangle rouge montre cette zone.
   - La **flèche** (axe Z bleu) indique le sens de la marche, face au mur.
     Tourne la Sortie de **90° autour de Y** pour faire un **virage**. Ne la penche jamais (pas de rotation X ou Z).
5. Sur le composant **MapChunk** (racine du prefab), règle :
   - **Type** : `Depart` / `Normal` / `Repos` / `Arrivee`
   - **Difficulty Min / Max** : de 1 (facile) à 5 (très dur), le bout ne sort que dans cette plage
   - **Weight** : fréquence (2 = sort deux fois plus souvent)
6. Clique **Vérifier ce bout** dans l'Inspector : il signale une Entree ou une Sortie manquante, l'absence de sol sous la Sortie, etc.
7. Ouvre `Campaign.unity` puis fais **clic droit sur le composant CampaignGenerator > Aperçu (nouvelle graine)**.
   Tu vois une campagne générée **sans lancer le jeu**. Recommence pour d'autres graines, puis **Effacer l'aperçu**.

> Tu as fait un bout par copier-coller (Ctrl+D) ou à la main ? Lance **Campagne > Ranger tous les bouts dans la bibliothèque** : il ajoute tous les prefabs qui ont un `MapChunk`.

## Le repère conseillé (comme les exemples)

```
          vue de côté                         Sortie ●→   (sur le plateau, 1,5 m avant son bord)
                                   ┌──────────────────────┐  plateau (sol de la Sortie)
                                   │ mur                  
                         prises  o │                      
                                o  │                      
   Entree ●→  .........  1,5 m  ...│  ← face du mur à z = 1,5
   (sol du bout précédent)
```

- L'Entree est en (0, 0, 0) et regarde vers +Z.
- La face du mur est à **z = 1,5**.
- Le plateau du haut commence derrière le mur.
- La Sortie est sur le plateau, avec du sol jusqu'à 1,5 m devant elle.

## Bouts d'exemple fournis

| Prefab | Type | Difficulté | Idée |
|---|---|---|---|
| `Chunk_Depart` | Depart | | Grand sol, le joueur apparaît sur l'Entree |
| `Chunk_Mur_Facile` | Normal | 1-2 | 8 m, beaucoup de prises, 1 rebord |
| `Chunk_Mur_Zigzag` | Normal | 2-4 | 10 m, prises espacées, 2 rebords |
| `Chunk_Mur_Trou` | Normal | 3-5 | Zone sans prise : piton, barre ou double saut (pitons à ramasser au pied) |
| `Chunk_Virage_Droite` / `_Gauche` | Normal | 1-5 | La suite repart à 90° |
| `Chunk_Repos` | Repos | | Checkpoint + Jet + Double saut |
| `Chunk_Arrivee` | Arrivee | | Checkpoint + drapeau |

Pour les régénérer, lance **Campagne > Créer les bouts d'exemple**. ⚠️ Cela écrase les prefabs de même nom : copie-les avant si tu les as modifiés.

## Réglages du générateur (objet `CampaignGenerator`)

- **Normal Chunk Count** : nombre de bouts d'escalade (longueur de la campagne).
- **Rest Every** : un Repos tous les X bouts (0 = jamais).
- **Difficulty Start / End** : difficulté du premier et du dernier bout.
- **Avoid Repeat** : jamais deux fois de suite le même bout.
- **Use Session Seed** : décoché, c'est toujours la graine `Seed` qui sert. Pratique pour tester une map précise.

## Bon à savoir

- **Chevauchements** : si un bout rentre dans une partie déjà posée (ex : trop de virages du même côté), le générateur essaie un autre bout. Plus tu as de bouts variés, mieux c'est.
- **Monstres** : tu peux mettre une zone (`MonsterZone`) et un `MonsterSpawner` dans un bout, comme dans `ClimbingMapBuilder`.
- **Checkpoints** : n'importe quel bout peut en contenir un (composant `Checkpoint` + BoxCollider), pas seulement les Repos.
- **Taille** : garde la silhouette verte (1,8 m) en tête. Les prises sont espacées de 0,45 à 0,6 m en hauteur dans les exemples.
- **Menu principal** : les entrées (texte, scène à charger) se modifient dans l'Inspector de l'objet `MainMenu` de la scène `MainMenu`. Pour ajouter une scène au jeu compilé, lance **Jeu > Mettre à jour les Build Settings** (et ajoute-la dans `GameScenesBuilder.GameScenes`).
