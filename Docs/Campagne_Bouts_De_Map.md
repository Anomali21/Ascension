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
   Un prefab `Chunk_Nouveau` est créé, ajouté à la bibliothèque et ouvert **dans la vue Scene** (l'onglet Game reste vide en mode prefab, c'est normal).
   C'est une **salle fermée** : porte d'entrée, sol, murs, plafond, un bloc d'escalade avec des prises, et le **tunnel de sortie** au-dessus du bloc.
2. **Renomme-le** (ex : `Chunk_Cheminee`) dans le dossier `Chunks`.
3. **Construis ton passage** : murs, prises (`ClimbHold_Rock`), rebords, objets, monstres... Tout doit être **enfant** de la racine du prefab.
   - Les prefabs du **kit** (`Assets/Asset/Prefab/MapKit/`) aident : murs, sols, piliers, lampes, checkpoint, `Zone_Sombre`.
   - **Déplace une prise et relâche** : elle se recolle toute seule au décor le plus proche (Alt+H pour recoller une sélection).
4. **Garde la salle fermée** pour qu'on ne voie jamais le reste du niveau :
   - La **porte d'entrée** est dans un mur à z = 1,5 ; son ouverture ne doit pas dépasser **3,5 m x 3,5 m**.
   - Ne perce pas les murs ni le plafond (pas de fenêtre vers l'extérieur).
   - La sortie passe par le **tunnel standard** (3,5 x 3,5 m, 1,5 m de long) : garde l'objet `Sortie_Tunnel` tel quel et déplace-le **avec** la `Sortie`.
5. Les deux repères (sélectionne la racine pour voir les flèches dans la Scene view) :
   - **Entree** (sphère verte) : là où le joueur **arrive, au sol**, en (0, 0, 0). Le sol sous l'Entree vient du tunnel du bout précédent (sauf pour le **Depart**).
   - **Sortie** (sphère rouge) : au **début du tunnel de sortie**, posée sur **ton** sol. Le tunnel fournit le sol 1,5 m devant elle ; la porte du bout suivant commence au bout du tunnel.
   - La **flèche** (axe Z bleu) indique le sens de la marche.
     Tourne la Sortie (et son tunnel) de **90° autour de Y** pour faire un **virage**. Ne la penche jamais (pas de rotation X ou Z).
6. Sur le composant **MapChunk** (racine du prefab), règle :
   - **Type** : `Depart` / `Normal` / `Repos` / `Arrivee`
   - **Difficulty Min / Max** : de 1 (facile) à 5 (très dur), le bout ne sort que dans cette plage
   - **Weight** : fréquence (2 = sort deux fois plus souvent)
7. Clique **Vérifier ce bout** dans l'Inspector : il signale une Entree ou une Sortie manquante, l'absence de sol sous la Sortie, etc.
8. Ouvre `Campaign.unity` puis fais **clic droit sur le composant CampaignGenerator > Aperçu (nouvelle graine)**.
   Tu vois une campagne générée **sans lancer le jeu**. Recommence pour d'autres graines, puis **Effacer l'aperçu**.

> Tu as fait un bout par copier-coller (Ctrl+D) ou à la main ? Lance **Campagne > Ranger tous les bouts dans la bibliothèque** : il ajoute tous les prefabs qui ont un `MapChunk`.

## Le repère conseillé (comme les bouts fournis)

```
   vue de côté                                         plafond
   ┌──────────────────────────────────────────────────────────┐
   │                                       Sortie ●→ ┌────────┤ tunnel 1,5 m
   │                                  galerie ───────┘        │ → bout suivant
   │                         prises o ┌──────────────────────┐
   │                                o │  bloc d'escalade     │
   porte                            o │                      │
   Entree ●→   sol de la salle   ...  │  ← face du mur       │
   └──────────────────────────────────┴──────────────────────┘
   z = 1,5 (mur de la porte)
```

- L'Entree est en (0, 0, 0) et regarde vers +Z ; le mur de la porte est à **z = 1,5**.
- Le haut du bloc est la **galerie** ; la Sortie est au fond de la galerie, à l'entrée du tunnel.
- **Ancien bout ouvert** (mur juste devant l'Entree, pas de murs autour) : sélectionne son prefab dans le dossier Project puis **Campagne > Fermer les anciens bouts sélectionnés**. Le contenu recule de 3 m et une salle fermée (sol, porte, murs, plafond, tunnel de sortie) est construite autour.
- **Laisse au moins 3 m libres devant l'Entree** (sol de la salle, puis la porte en z = 1,5) : le tunnel du bout précédent débouche là. Un mur collé à l'Entree bloquerait le joueur ; le générateur refuse alors le bout (message « rejeté … la sortie donne contre … » dans la Console).
- **Trous pour la barre** : laisse une bande sans prises de 1,5 à 2 m de haut sur le mur (au-dessus d'un rebord, c'est idéal) ; le joueur y plante la barre pour passer. Les bouts fournis en ont presque tous.
- Pour le confort (claustrophobie) : salles **larges**, plafond **à environ 4 m au-dessus** du point le plus haut où l'on marche, bien éclairées. Les passages étroits restent rares et courts.

## Bouts fournis

| Prefab | Type | Difficulté | Idée |
|---|---|---|---|
| `Chunk_Depart` | Depart | | Salle de départ fermée, le joueur apparaît sur l'Entree |
| `Chunk_Mur_Facile` | Normal | 1-2 | Mur de 8 m, prise tous les 0,65 m, 1 rebord |
| `Chunk_Mur_Zigzag` | Normal | 2-4 | Mur de 10 m, chemin sinueux (0,8 m), 2 rebords |
| `Chunk_Mur_Trou` | Normal | 3-5 | Zone sans prise : piton, barre ou double saut (pitons à ramasser au pied) |
| `Chunk_Virage_Droite` / `_Gauche` | Normal | 1-5 | Mur de 6 m, la sortie part sur le côté (90°) |
| `Chunk_Salle_Haute` | Normal | 1-3 | Grande salle de 12 m de large, mur de 9 m |
| `Chunk_Couloir_Puits` | Normal | 2-5 | Le seul couloir étroit, court, qui s'ouvre sur un grand puits |
| `Chunk_Atrium` | Normal | 3-5 | Très grande salle, deux étages avec une mezzanine (piton) |
| `Chunk_Tube_Barres` | Normal | 2-5 | Tube vertical traversé de barres qu'on escalade (une tous les 0,75 m) |
| `Chunk_Cheminee_Longue` | Normal | 4-5 | Cheminée de 24 m (2,4 m de large), prises en spirale tous les 0,8 m, 2 petits rebords d'angle, zone sans prise |
| `Chunk_Puits_Large` | Normal | 4-5 | Puits de 26 m (4 m de large), prises en spirale tous les 0,95 m, un insecte dedans |
| `Chunk_Grande_Paroi` | Normal | 4-5 | Paroi de 26 m, prises tous les 1 m, 2 zones sans prise, 2 petits rebords, **le** monstre à tentacules |
| `Chunk_Tube_Long` | Normal | 4-5 | Tube à barres de 22 m (une barre tous les 0,9 m), sans barres au milieu |
| `Chunk_Pilier_Vide` | Normal | 4-5 | Pilier de 22 m au milieu d'une grande salle, puis une passerelle de 1 m de large au-dessus du vide |
| `Chunk_Repos` / `Chunk_Salle_Repos_Interieure` | Repos | | Checkpoint + Piton + Double saut |
| `Chunk_Arrivee` | Arrivee | | Checkpoint + drapeau |

Pour les régénérer, lance **Campagne > Reconstruire tous les bouts de map**. ⚠️ Cela écrase ces prefabs (tes propres bouts, comme `Chunk_Nouveau`, ne sont pas touchés) : copie-les avant si tu les as modifiés.

## Réglages du générateur (objet `CampaignGenerator`)

- **Normal Chunk Count** : **0 = chaque bout d'escalade de la bibliothèque une seule fois** (réglage de la campagne : on traverse tout, du plus facile au plus dur, puis on arrive au drapeau). Un nombre > 0 tire ce nombre de bouts, sans jamais reprendre deux fois le même.
- **Rest Every** : un Repos tous les X bouts (0 = jamais).
- **Difficulty Start / End** : difficulté du premier et du dernier bout.
- **Avoid Repeat** : jamais deux fois de suite le même bout.
- **Use Session Seed** : décoché, c'est toujours la graine `Seed` qui sert. Pratique pour tester une map précise.

## Bon à savoir

- **Chevauchements et sorties bouchées** : si un bout rentre dans une partie déjà posée (ex : trop de virages du même côté), ou si la sortie du bout précédent donne contre un de ses murs, le générateur essaie un autre bout. Plus tu as de bouts variés, mieux c'est.
- **Monstres** : mets une zone (`MonsterZone`, boîte trigger qui couvre la salle) et un `MonsterSpawner` par monstre (FlyingMonster = insecte, TentacleMonster). `Respawn Delay` négatif = il ne revient pas une fois tué ; `Spawn Chance` < 1 = monstre rare (ex. 0,3 ≈ une partie sur trois). Les bouts fournis : un insecte dans les murs moyens/durs (il revient 25 s après avoir été tué), et un seul monstre à tentacules dans toute la campagne (sur le rebord du haut de la Grande paroi). Pas de monstres dans le départ, les salles de repos et les passages étroits.
- **Checkpoints** : n'importe quel bout peut en contenir un (composant `Checkpoint` + BoxCollider), pas seulement les Repos.
- **Taille** : garde la silhouette verte (1,8 m) en tête. Dans les bouts fournis, il y a UNE prise tous les 0,65 m (facile) à 0,95 m (dur), en alternant gauche et droite.
- **Menu principal** : les entrées (texte, scène à charger) se modifient dans l'Inspector de l'objet `MainMenu` de la scène `MainMenu`. Pour ajouter une scène au jeu compilé, lance **Jeu > Mettre à jour les Build Settings** (et ajoute-la dans `GameScenesBuilder.GameScenes`).
