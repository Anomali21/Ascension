# Ascension — jeu d'escalade en VR

**Ascension** est un jeu d'escalade en réalité virtuelle, sombre et oppressant, développé avec Unity pour le **Meta Quest**. Le joueur grimpe à mains nues dans une tour souterraine faiblement éclairée par sa lampe frontale. Il gère l'endurance de ses mains, utilise des objets (piton, barre, marteau, double saut) et affronte des monstres pour atteindre le drapeau d'arrivée.

Un mode **PC (clavier + souris)** permet de jouer et de tester sans casque.

## Fonctionnalités

- **Escalade physique** : on attrape les prises avec la gâchette de préhension. Le corps suit les mains, et on se hisse sur les rebords et plateformes.
- **Endurance des mains** : chaque main se fatigue quand elle tient une prise. Il faut alterner et se reposer.
- **Objets** : piton à planter dans le mur, barre à lancer qui devient une prise, marteau pour frapper les monstres, double saut. On les choisit dans un menu d'inventaire propre à chaque main.
- **Monstres** : insectes volants et monstre à tentacules collé aux parois, qui réapparaissent dans leur salle.
- **Campagne procédurale** : le niveau est généré à chaque partie en enchaînant des « bouts de map » faits à la main. La difficulté monte progressivement et des salles de repos avec checkpoint sont insérées régulièrement. Une même graine donne la même campagne.
- **Ambiance** : zones sombres, lampe frontale, effets visuels quand le joueur prend des dégâts, menu de réapparition aux checkpoints.

## Scènes

| Scène | Rôle |
|---|---|
| `MainMenu` | Menu principal (première scène du build) |
| `Campaign` | Campagne générée procéduralement |
| `ClimbingTower` | Tour d'escalade fixe |
| `TestArena` | Arène de test des objets et des monstres |
| `ClimbingTest` | Scène de test de l'escalade |

## Technique

- Unity **6000.0.42f1**, Universal Render Pipeline
- Meta XR SDK / OpenXR, cible Meta Quest (testé sur Quest Pro via Link)
- Mode bureau de secours (souris + clavier) via `DesktopClimbSimulator`
- Outils éditeur pour générer les scènes, le kit de map, les textures, les prises et les bouts de campagne
- Tests NUnit dans `Assets/Tests/Editor/`

## Documentation

- [Documentation technique](Docs/TechnicalDocumentation.md) : architecture, flux de données, outils éditeur, limites connues
- [Créer des bouts de map pour la campagne](Docs/Campagne_Bouts_De_Map.md)
- [Conseils Blender](Docs/Conseils_Blender.md) : modèles et animations pour le jeu
- [Tests automatiques](Docs/Tests_Automatiques.md)

## Lancer le projet

1. Ouvrir le dossier avec Unity Hub, en Unity **6000.0.42f1**.
2. Ouvrir `Assets/Scenes/MainMenu.unity` et lancer Play.
3. Sans casque, le jeu passe automatiquement en mode PC. Avec un Quest branché (Link), il démarre en VR.
