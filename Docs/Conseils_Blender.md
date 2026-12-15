# Conseils Blender pour le jeu d'escalade (ambiance sombre, VR Quest + PC)

Ce document va avec le code déjà en place : chaque partie dit **où brancher** ton modèle dans Unity.

---

## 0. Les 5 règles à retenir

1. **Échelle** : 1 unité Blender = 1 mètre (Scene Properties > Units > Metric, Unit Scale 1.0). Une main humaine ≈ 0,19 m, une prise ≈ 0,15–0,3 m.
2. **Appliquer les transformations** avant l'export : `Ctrl + A > All Transforms`. Sinon tu auras des tailles ×100 ou des rotations de 90° dans Unity.
3. **L'origine (le pivot)** est le point qui bouge dans Unity. Place-la avec `Object > Set Origin`. Pour les monstres : au **centre du corps**.
4. **Budget Quest** : la VR doit tourner à 72–90 images/seconde. Vise **5 000 à 15 000 triangles** par monstre, **1 matériau** si possible, des textures de **1024** (2048 maximum pour un objet important).
5. **Un fichier `.blend` par objet**, rangé dans `Assets/Asset/...`. Unity lit les `.blend` directement si Blender est installé, mais l'export **FBX** est plus fiable (surtout si tu travailles avec d'autres personnes).

---

## 1. Exporter proprement vers Unity (FBX)

`File > Export > FBX` avec :

| Réglage | Valeur |
|---|---|
| Limit to | **Selected Objects** (n'exporte que ce que tu as sélectionné) |
| Object Types | Armature + Mesh (pas les caméras ni les lumières) |
| Apply Scalings | **FBX Units Scale** |
| Forward / Up | **-Z Forward**, **Y Up** |
| Apply Transform | ✅ (la case marquée « experimental », elle marche bien pour des modèles simples) |
| Armature > Add Leaf Bones | ❌ (sinon des os en trop apparaissent) |
| Bake Animation | ✅, avec **NLA Strips** ou **All Actions** (chaque Action devient un clip) |

Dans Unity, sur le fichier FBX :
- onglet **Rig** : `Generic` (monstres) ;
- onglet **Animation** : découpe et nomme tes clips, coche **Loop Time** pour les cycles (idle, ramper, voler) ;
- onglet **Materials** : `Extract Materials`, puis passe-les en **URP/Lit**.

**Nomme les choses** : `TentacleMonster_Body`, `Tentacle_03_Bone_05`, `Wing_L`… Le code en a besoin (voir plus bas).

---

## 2. Le monstre à tentacules

Où ça va : prefab `Assets/Asset/Prefab/Monsters/TentacleMonster.prefab`. Supprime les sphères `Corps`, `Bosse` et `Oeil` et mets ton modèle **en enfant** de la racine. Garde la `SphereCollider` de la racine : c'est elle que le marteau touche.
Le code oriente la racine ainsi : **axe Y = la surface sur laquelle il est collé**, **axe Z = vers l'avant**. Exporte donc ton monstre « debout » sur le sol, la face vers -Y de Blender (ce qui devient +Z dans Unity avec les réglages ci-dessus).

### Modélisation
- **Sculpte d'abord** (Sculpt Mode, avec le remaillage `Voxel Remesh` : `Ctrl + R`). Les brosses utiles : *Clay Strips* pour les masses, *Crease* pour les plis et la peau ridée, *Inflate* pour les pustules, *Snake Hook* pour tirer des excroissances.
- Ensuite la **retopologie** (un maillage léger par-dessus le sculpt) : modificateur `Shrinkwrap` + modélisation à la main, ou *Instant Meshes* (gratuit), ou *Quad Remesher* (payant, très bon).
- **Tentacules** : une `Curve` (Bézier) avec `Geometry > Bevel` (épaisseur) et une **Taper Curve** (pointe fine), puis `Object > Convert > Mesh`. Ajoute des ventouses avec un modificateur `Array` + `Curve`.

### Détails (baking)
- **Bake** des détails du sculpt vers le modèle léger : `Render Properties > Bake > Normal` (*Selected to Active*, règle *Extrusion* / la cage). Fais aussi un bake d'**Ambient Occlusion** : ça assombrit les creux, parfait pour une ambiance sombre.
- **Yeux lumineux** : un matériau avec **Emission** rouge. Dans Unity, coche *Emission* sur le matériau URP et mets une couleur HDR (intensité 2–4). Pense à garder la petite lumière `LueurYeux` du prefab.
- **Aspect visqueux** : *Roughness* basse (0,15–0,3) et une *roughness map* avec des zones plus brillantes. *Subsurface* légère pour la chair (dans Unity, une couleur un peu rougeâtre dans les creux suffit).

### Tentacules : 2 options
1. **Garder les tentacules du code** (`LineRenderer`, déjà animées : pas, ondulation, fouet). Tu fais juste un **matériau** (texture de peau qui se répète dans la longueur) et tu le mets dans `Tentacle Material`. C'est le plus simple, et elles s'accrochent vraiment aux murs.
2. **Tentacules modélisées avec des os** : une chaîne de **8 à 12 os par tentacule** (`Shift + A > Armature`, puis `E` pour extruder), avec le skinning `Ctrl + P > With Automatic Weights`. Dans Blender, la contrainte **Spline IK** aide à animer. Nomme les os `Tentacle_0_00`, `Tentacle_0_01`… Je pourrai adapter `TentacleMonster.cs` pour qu'il plie ces os vers les points d'accroche (comme les LineRenderer aujourd'hui).

### Animations utiles (le corps seulement)
`Idle` (respiration, pulsation), `Crawl` (ondulation du corps), `Windup` (il se gonfle avant de fouetter), `Hit` (recul), `Death`.
Pour qu'une boucle soit parfaite : même pose à la première et à la dernière image, et un modificateur **Cycles** dans le *Graph Editor*. Avec des **Shape Keys** (exemple : bouche qui s'ouvre), Unity reçoit des *Blend Shapes* qu'on peut piloter par code.

---

## 3. Le monstre volant

Prefab `FlyingMonster.prefab`. Le code fait **déjà battre les ailes** : il tourne les objets mis dans le champ `Wings`, autour de leur **axe Z local**.
- Modélise chaque aile comme un objet séparé, avec son **origine à l'épaule** (`Set Origin > Origin to 3D Cursor`, en plaçant le curseur sur l'articulation).
- Ou bien fais un vrai cycle d'animation de battement (0,4–0,6 s, en boucle), et vide le champ `Wings`.
- Membrane d'aile : une texture avec des veines et un peu de transparence. **Attention**, la transparence coûte cher sur Quest : préfère un mode *Alpha Clipping*.

---

## 4. Les effets d'écran (mains noires, sang)

Où ça va : composant `PlayerDamageEffects` du joueur, champs **Hands Texture** et **Blood Textures** (plusieurs variantes possibles).
Format attendu (PNG avec transparence) :
- **Rouge** = luminosité (noir = 0, pour les mains) ;
- **Vert** = **ordre d'apparition** (0 = apparaît en premier, 1 = en dernier). C'est ce qui fait « ramper » les mains depuis le bord et « couler » le sang ;
- **Alpha** = la forme.

Si tu ne veux pas t'embêter avec le vert : laisse-le à 0, l'image apparaîtra d'un coup en fondu (ça marche aussi).

### Mains noires
1. Modélise ou sculpte une main **maigre aux longs doigts** (pars d'une main de base, allonge les phalanges, ajoute des griffes). Fais 3 ou 4 poses différentes.
2. Caméra **orthographique** de face, `Render > Film > Transparent` ✅, matériau **Emission noir**. Avec le moteur *Workbench*, c'est instantané.
3. Mets les mains en place dans un cadre 16:9 : elles entrent par les bords gauche, droit et bas, avec les paumes coupées par le bord de l'image.
4. **Canal vert** : dans le *Compositor*, combine un dégradé (du bord de l'écran vers le centre) avec le nœud **Combine Color**. Mode RGB : R = image, G = dégradé, A = alpha de l'image.
5. Alternative 2D : dessine-les en **Grease Pencil** dans Blender (rapide et très expressif).

### Sang qui coule
- Simple : **Grease Pencil** ou *Texture Paint* sur un plan, rendu de face, fond transparent.
- Réaliste : simulation de fluide **Mantaflow** (Liquid) avec une forte viscosité qui coule sur une vitre, rendue de face.
- **Canal vert** = dégradé vertical (0 en haut, 1 en bas), multiplié par la forme : le sang « coule » du haut vers le bas.
- Garde le **centre de l'image vide** : le joueur doit continuer à voir.

### Réglages d'import dans Unity (important !)
Sur chaque PNG : **sRGB (Color Texture) ❌** (le vert est une donnée, pas une couleur), **Alpha Is Transparency ✅**, **Wrap Mode : Clamp**, *Max Size* 1024.

---

## 5. Ambiance sombre : ce qui marche bien

L'ambiance est déjà réglée dans Unity par le menu **Escalade > Appliquer l'ambiance sombre** : brume, nuit, lune faible et **lampe frontale**. Côté modèles :

- **Lisibilité avant tout** : dans le noir, le joueur doit repérer les **prises** de loin. Fais-les plus claires ou plus chaudes que la roche, ou avec une légère **émission** (champignons luminescents, cristaux, runes). C'est ce qui guide le chemin.
- **Roche** : couleur sombre mais *roughness* variée (zones mouillées brillantes qui accrochent la lampe frontale). Les textures CC0 gratuites de **Poly Haven** et **ambientCG** sont parfaites.
- **Bake d'Ambient Occlusion** sur les murs et le tunnel : profondeur gratuite à l'exécution.
- **Kit modulaire** : des morceaux de mur sur une grille de 2 m ou 4 m (mur droit, coin, rebord, section de tunnel de 4 m de haut). Active l'aimantation par incrément (`Shift + Tab`) dans Blender et place l'origine dans un coin. Tu pourras alors reconstruire la tour et l'arène avec ces pièces à la place des cubes.
- **Prises** : sculpte un pack de **10 à 20 variantes** (une chaque soir, 15 minutes chacune). Dans Unity, fais une *Prefab Variant* de `ClimbHold_Rock` par modèle. Garde un collider **simple** (sphère ou *Mesh convexe*).
- **Détails qui font peur** : traces de griffes sur les murs, toiles, ossements sur les rebords, coulures sur la roche, chaînes qui pendent dans le tunnel. Fais-les en **decals** ou en plans avec *Alpha Clip*, peu coûteux.
- **Silhouettes** : en VR, une forme bien reconnaissable dans la brume fait plus peur qu'un détail invisible. Travaille les silhouettes des monstres (tentacules qui dépassent, ailes déchirées).

---

## 6. Outils et ressources

| Outil | Gratuit ? | Pour quoi |
|---|---|---|
| **Node Wrangler** (inclus, à activer) | ✅ | `Ctrl + Shift + T` : charge une texture PBR complète d'un coup |
| **LoopTools** (inclus) | ✅ | Arrondir, relaxer des boucles d'arêtes |
| **Bool Tool** (inclus) | ✅ | Creuser rapidement (trous, grottes) |
| **Rigify** (inclus) | ✅ | Rig humain complet (pour des mains de référence) |
| **Instant Meshes** | ✅ | Retopologie automatique |
| **Texel Density Checker** | ✅ | Même netteté de texture sur tous les objets |
| **Quad Remesher** | 💰 | La meilleure retopologie automatique |
| **Poly Haven / ambientCG** | ✅ (CC0) | Textures de roche, métal, os |
| **Krita / GIMP** | ✅ | Retoucher les mains et le sang, combiner les canaux |

---

## 7. Checklist avant d'exporter un modèle

- [ ] Échelle vérifiée (un cube de 1 m à côté pour comparer)
- [ ] `Ctrl + A > All Transforms`
- [ ] Origine au bon endroit (centre du corps, épaule de l'aile, coin d'un module)
- [ ] Nombre de triangles raisonnable (affiche *Statistics* dans *Overlays*)
- [ ] Normales dans le bon sens (`Face Orientation` : tout bleu)
- [ ] UV dépliées sans chevauchement (pour le bake)
- [ ] Noms propres pour les objets, os et animations
- [ ] Export FBX avec les réglages de la section 1
- [ ] Dans Unity : matériau en URP/Lit, émission réglée, collider simple, test **dans le casque**
