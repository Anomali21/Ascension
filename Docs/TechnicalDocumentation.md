# Technical Documentation — Ascension (VR Climbing Game)

Unity **6000.0.42f1** · Universal Render Pipeline · Meta XR SDK (OpenXR) · target: **Meta Quest** (tested with Quest Pro over Link) · desktop fallback mode (mouse + keyboard).

Product name: **Ascension** (`PlayerSettings.productName`) — used as the desktop window title and for the built executable (`Ascension.exe`). The Unity project folder itself is still named `My project`.

> All source code is documented with XML doc comments (`///`). This document gives the big picture: architecture, data flow, conventions, editor tooling and known limitations. For member-level details, read the code or let your IDE show the XML docs.

---

## 1. Project layout

| Folder | Content |
|---|---|
| `Assets/Script/Climbing/` | Core climbing: hands, holds, locomotion, stamina, hand model, world-space UVs, checkpoints, desktop simulator |
| `Assets/Script/Items/` | Inventory, item base class and concrete items, world pickups, inventory UI |
| `Assets/Script/Monsters/` | Monster base class, flying and tentacle monsters, training dummy, spawners and zones |
| `Assets/Script/Campaign/` | Procedural campaign: chunk prefabs, chunk library, generator |
| `Assets/Script/Player/` | Player health, respawn menu, head lamp, damage screen effects |
| `Assets/Script/Menu/` | Main menu, cross-scene session data, menu input helper |
| `Assets/Script/Debug/` | `DebugPad` floor triggers used in the test arena |
| `Assets/Script/Editor/` | Editor-only generators (scenes, map kit, textures, hold meshes, campaign chunks) |
| `Assets/Tests/Editor/` | NUnit tests (EditMode; `GameplayTests` enters Play mode itself) |
| `Assets/Asset/Prefab/` | Hold prefab, items, monsters, campaign chunks, **MapKit** building blocks |
| `Assets/Asset/Climbing/` | Map materials (`Map/`), generated textures (`Map/Textures/`), hold meshes and material (`Holds/`) |
| `Assets/Resources/` | Materials loaded at runtime (`M_Hand`, `M_PickupGlow`) — kept here so they are always included in builds |
| `Assets/Scenes/` | `MainMenu` (build index 0), `Campaign`, `ClimbingTower`, `TestArena`, `ClimbingTest` |
| `Docs/` | This document and French guides (campaign chunks, Blender tips, automated tests) |

---

## 2. Player rig

The rig root carries `ClimbingLocomotion`, `PlayerInventory`, `InventoryDisplay`, `PlayerHealth`, `DesktopClimbSimulator`.
Under `TrackingSpace`: `CenterEyeAnchor` (camera / head), `LeftHandAnchor`, `RightHandAnchor` (each with `ClimbHand`).

Components added automatically at runtime:
- `HandStamina` and `HandVisual` on each hand (by `ClimbHand.Awake`);
- the head lamp (`HeadLamp`, on every scene load);
- world-space UV meshes for textured map cubes (`WorldUV`, on every scene load).

### 2.1 Locomotion — `ClimbingLocomotion`
Two states:
- **Attached** (at least one hand grabbing): the rig is moved so that the grabbing hand stays on its anchor point; a spring-pendulum adds swing. Pulling the hand down raises the body.
- **Free**: gravity, momentum inherited from the release ("launch"), thumbstick walking, ledge mantling (`TryMantle`: on the last release, if the head is ≥ 0.1 m above the hand, look down from 0.7 m above the hand at 0.35 / 0.53 / 0.79 m onto the platform for a walkable top with room for the body; works from the edge itself or from a hold up to ~0.7 m below it; the body then glides there in 0.25 s, `IsMantling`).
- **Snap turn** (right stick, 45° per flick, `snapTurnAngle`): the rig rotates around the head on the ground, or around the grabbing hand while climbing (the grip is kept). Disabled while the right-hand item menu is open. Lets players turn around without physically turning (Link cable, small play area).

Public hooks used by items: `AddImpulse`, `SetVelocity`, `StartSlowFall`, `Respawn`, `SetRespawnPoint` (used by `Checkpoint`).

### 2.2 Hands — `ClimbHand`
Per frame:
1. Read the grip (Touch middle-finger trigger, or hand-tracking pinch, or `simulatedGrip`/`debugGrip`) with hysteresis.
2. **Pickup**: on grip press, `ItemPickup.TryPickupWith(this)` is tried first. If an item is collected, the hand is locked (`pickupLock`) until the grip is released so it does not also grab the floor.
3. **Target search** (`OverlapSphere`): `ClimbHold` first, then flat surfaces (slope < `maxFlatSurfaceAngle`).
   A hand that **holds an item** (`HoldsItem`) skips the search: it can neither highlight nor grab holds.
4. Grab / release. The anchor is stored in the held object's local space, so moving holds work.

### 2.3 Stamina — `HandStamina`
Drains while grabbing (faster on one hand), regenerates otherwise; at 0 the hand releases and cannot re-grab before `regrabThreshold`. API: `Tick`, `Damage`, `Restore`, `Refill`, `Value`, `IsExhausted`. Its fallback sphere visual is disabled whenever a `HandVisual` exists.

### 2.4 Hand model — `HandVisual`
Procedural box-built hand (palm, 4 three-segment fingers, thumb), mirrored for the left hand.
- **Poses** (blended): relaxed → half-closed when a hold is in reach → fist when gripping or holding an item.
- **Stamina tint**: skin colour blends to red as stamina drops; blinks dark red when exhausted (MaterialPropertyBlock, no material copies).
- **Held item**: the item equipped in this hand is shown in the fist (its `PreviewModel`, else a coloured cube), unless the item draws itself (`Item.HasOwnHeldModel`, e.g. the hammer).
- **Frame**: modelled in a "hand frame" (fingers +Z, palm −Y) and mapped to the controller anchor, which follows the OVR convention (+Z forward along the controller, +Y up; measured on Quest Pro): fingers forward, thumb on top. Held items stick out of the top of the fist (anchor +Y, tilted 20° forward). Use `positionOffset` / `rotationOffset` to fine-tune in the headset.

---

## 3. Holds — `ClimbHold`
Tag component (+ trigger collider) recognised by `ClimbHand`. Features: hover/grab highlight colours, `StaminaDrainMultiplier`.

**Random look** (`randomLook`, on by default in `ClimbHold_Rock.prefab`):
- `Awake`: picks one of the 6 generated meshes (`Prise_Bloc`, `Reglette`, `Bac`, `Pincette`, `Plat`, `Double`) and a light-red tint (3 close shades, glossy smoothness 0.88, faint glow 0.06) so holds read clearly and shine under the headlamp.
- `Start` (after campaign chunks are positioned): finds the nearest surface (6 axis raycasts) and orients the hold so its back (+Z) lies against it, with a random roll.
- Glow: the `M_Hold` material has emission enabled at asset level (required so the shader variant is not stripped from Quest builds); emission increases on hover/grab.

The grab collider is unchanged by the random look, so gameplay is not affected.

---

## 4. Items and inventory

### 4.1 Model
- `Item` (abstract): id, display name, colour, icon, charges (−1 = infinite), cooldown, `TryUse → OnUse`, virtual `PreviewModel`, `HasOwnHeldModel`, `Status`.
- Concrete items: `HammerItem` (melee, animated held model; every monster hit spawns an `ImpactBurst`: short flash + stretched sparks, built in code with `Resources/M_ImpactSpark` + `Tex_SoftDot`), `GrappleBarItem` + `ThrownBar` (throwable bar that becomes a hold; throwing empties the hand so it can climb, and pressing use with an EMPTY hand — `Item.OnEmptyHandUse` — recalls the bar into that hand), `PitonItem` (places a hold on a wall; the hand is emptied afterwards so it can grab the piton), `DoubleJumpItem`. (The former `JetItem` slow-fall item was removed from the game.)
- VR aiming: `PlayerInventory.AimDirection` uses the controller anchor forward directly (`aimOffsetEuler` = 0, OVR anchor convention). Runtime holds (planted piton, thrown bar) are added with `ClimbHold.AddFixed` (no random look: a random-look hold re-orients itself against the nearest wall in Start and recolors itself). `ThrownBar.StickAt` also syncs the interpolated Rigidbody, otherwise a bar stuck at point-blank range was dragged back to its spawn point. Placement raycasts (piton, bar stuck at point-blank) use `Item.RaycastFromHand`, which starts 0.35 m behind the hand: a VR controller pushed into a wall would otherwise make the ray start inside the collider and hit a face deep inside the wall. `Item.IsInHand` lets an item leave the fist while staying equipped: the thrown bar is hidden from the hand (open hand) until it returns.
- `IDamageable`: implemented by monsters, hit by hammer / thrown bar.

### 4.2 `PlayerInventory`
Each hand holds **one item or nothing**.
- VR: A/X opens the menu next to that hand, stick to navigate, A/X again to equip; index trigger uses the item of that hand.
- Desktop: wheel / 1–9 / 0 selects the right-hand item, E uses it, TAB shows the bar.
- `Equip(hand, item)` returns `false` and refuses when the hand is currently gripping a hold.
- Players start **empty-handed** (`equipFirstItem = false`) so both hands can climb.
- Campaign starting items: hammer + recallable bar (`CampaignEditorTools.BuildCampaignScene`). Several chunks have hold-free bands that need the bar (or a piton), and pickups on the left/right of the rooms.

### 4.3 World pickups — `ItemPickup`
- The visual (model → icon sprite → coloured cube) is **laid on the ground** below the pickup point, on a pulsing unlit disc of the item colour (`Resources/M_PickupGlow`).
- Collected only when a hand **presses grip** within `pickupRadius` of the ground point (no more walk-through pickup). Optional respawn.

---

## 5. Monsters
- `Monster` (base, `IDamageable`): health, hit flash, knockback, perception (`HasTarget`: view range, line of sight, memory), confinement to a `MonsterZone`, `HitPlayer` → `PlayerHealth.TakeHit`.
- `FlyingMonster`: Idle → Chase/orbit → Windup → Dive → Retreat state machine.
- `TentacleMonster`: crawls on any surface (26-direction raycasts), procedural Bezier tentacles (LineRenderer) that step, anchor and whip the nearest hand/head. Visual: small dark cube body, long tentacles (`tentacleReach` 2.1 m, anchors spread away from the body).
- `MonsterSpawner` keeps N monsters alive (`respawnDelay` < 0 = no respawn); `spawnChance` (0..1, rolled once at start) makes rare spawners. `TrainingDummy` counts hits. Tentacle monster: 3 HP (3 hammer hits); flying monster ("insect"): 1 HP (dies in one hit).
- Campaign chunks with monsters (`Chunk.Monsters`: one `MonsterZone` per room + one spawner per monster; insects respawn 25 s after being killed, tentacle monsters never): Couloir_Puits (shaft only), Salle_Haute, Atrium (upper tier), Pilier_Vide = 1 insect; Grande_Paroi = 1 insect + the campaign's SINGLE tentacle monster (upper ledge). Start, rest, easy, turn and tube chunks stay monster-free.

## 6. Player health and feedback
- `PlayerHealth`: hits drain hand stamina; lethal hits/falls → death → `RespawnMenu` (world-space TextMesh menu). Events: `Hit`, `Died`, `Respawned`.
- `PlayerDamageEffects` + `DamageTextures` + `DamageOverlay.shader`: stereo screen overlays (blood, flash, fade) with procedurally generated textures.

## 7. Campaign
- `MapChunk`: prefab root with type (Depart / Normal / Repos / Arrivee), `Entree`/`Sortie` anchors, difficulty range, weight.
- `ChunkLibrary` (ScriptableObject) lists chunk prefabs.
- `CampaignGenerator` (execution order −100): seeded chain Depart → Normal… (rest every N) → Arrivee (finish flag); `normalChunkCount` = 0 (campaign setting) uses EVERY Normal chunk exactly once, otherwise N chunks without repeats; each slot picks among the unused chunks that fit the ramped difficulty (closest difficulty if none fits), weighted draws, overlap rejection, junction check (`PassageClear`: a body-sized capsule swept from 0.6 m before the previous Sortie to 3 m past the new Entree must not touch either chunk; blocked candidates are always rejected), then calls `WorldUV.Apply` on each spawned chunk.
- Chunk frame convention: entry at (0,0,0), facing +Z; door wall at z = 1.5 m with an opening of at most 3.5 x 3.5 m. Every chunk is an **enclosed room**; it exits through an end wall with a standard 3.5 x 3.5 m passage and a 1.5 m tunnel (`Sortie_Tunnel`), and the Sortie sits at the tunnel start, so the next chunk's door wall seals the junction (automated check: 1224 views in 6 generated campaigns, no view of the outside).
- All provided chunks are built by `InteriorChunksBuilder` (start, finish, 2 rest rooms, easy wall, right turn, high hall, corridor + shaft, atrium, plus 4 long 22–26 m chunks at difficulty 4–5: `Chunk_Cheminee_Longue` (`LongShaft`: entry hall + square shaft with a spiral of single holds + top gallery), `Chunk_Grande_Paroi`, `Chunk_Tube_Long` (parameterized `BuildBarTube`), `Chunk_Pilier_Vide` (free pillar + 1 m footbridge); each has a checkpoint at its base). Rooms are spacious and lit (about 4 m of headroom above walkable areas); `Chunk_Couloir_Puits` holds the only narrow passage. Hold paths: ONE hold per step (0.65 m easy to 0.95 m hard), alternating left/right. `Chunk_Tube_Barres`: 5 m octagonal tube with trigger-capsule bars (`ClimbHold`, random look off) every 0.75 m, rotating a quarter turn each step; the hand anchors wherever it grabs the bar. Hold-free bands for the bar in every climbing chunk except the tube (and in the `NewChunk` template). 60-seed generation check: no overlaps, no blocked junction. Chunks that looked too alike were removed (zigzag/gap walls, short bar tube, wide shaft, left turn) so the campaign does not feel repetitive.

## 8. Rendering & ambience
- **Head lamp** (`HeadLamp`): warm spot (ForcePixel, hard shadows) + short-range aura under `CenterEyeAnchor`, added to every scene with a player; an existing scene lamp is kept. URP additional-lights-per-object limit raised to 8.
- **Textures** (`MapTextureGenerator`): procedural seamless 512² rock (walls/tunnels) and stone slabs (floors) + normal maps. Floors use `M_Map_Sol`; ledges (`M_Map_Rebord`) are intentionally untextured to stand out.
- **World UVs** (`WorldUV`): at runtime, built-in cubes with a textured `M_Map_*` material get a mesh whose UVs are in metres (cached per scale), so textures keep a constant size. The Scene view still shows stretched textures in edit mode; this is expected.
- **Ambience presets** (`AmbienceSettings`): `Bright` is the default look of every game scene (ambient 0.32, light fog 0.012, directional light 0.9, light-grey background); `Dark` (near-black fog, dim ambient, weak cold moon) is reserved for specific areas.
- **Dark areas** (`DarkZone`, MapKit prefab `Zone_Sombre`): box trigger volume; while the main camera is inside one, the ambience fades (1.5 s) to `Dark`, and fades back to the scene ambience on exit. Works in scenes and inside campaign chunk prefabs. The headlamp stays on everywhere.

---

## 9. Editor tools (menus)

| Menu | Tool | Output |
|---|---|---|
| Ascension > Create the building kit | `MapKitBuilder` | `Assets/Asset/Prefab/MapKit/`: Bloc_1m, Mur_2x3, Sol_4x4, Pilier, Rebord_2m, Escalier, Mur_Escalade_2x3, Lampe_Murale, Lampe_Plafond, Lanterne_Sol, Checkpoint, Zone_Sombre. **Pivots on the ground**, walls face −Z, lights have no shadows |
| Ascension > Generate the wall and floor textures | `MapTextureGenerator` | `Tex_Roche`, `Tex_Dalles` (+ `_Normal`), applied to `M_Map_Mur`, `M_Map_Tunnel`, `M_Map_Sol` |
| Ascension > Create the hold shapes | `HoldShapesBuilder` | 6 hold meshes + `M_Hold` in `Assets/Asset/Climbing/Holds/`, wired into `ClimbHold_Rock.prefab` |
| Ascension > Holds: auto-snap to the scenery / Coller les prises sélectionnées au décor (Alt+H) | `HoldSnapper` | A hold moved in the Scene view (scene or prefab mode) is snapped on mouse release: back on the nearest solid collider within 1.5 m, facing away from it (undoable) |
| Ascension > Apply the bright ambience / sombre | `DarkAmbiance` | Applies the `Bright` / `Dark` preset + headlamp to the open scene |
| Ascension > Build the test map (tower) | `ClimbingMapBuilder` | `ClimbingTower` map (sections A–F, seed 42) |
| Ascension > Build the training area | `TestArenaBuilder` | `TestArena` with numbered test zones and DebugPads |
| Campaign > New map chunk (template) | `CampaignEditorTools.NewChunk` | Template chunk opened in prefab mode; the Scene view is focused and framed on it (prefab mode is never drawn in the Game view) |
| Campaign > Rebuild all map chunks | `InteriorChunksBuilder` | Rebuilds every provided chunk (confirmation dialog; user chunks untouched) + library refresh. `CampaignEditorTools.CreateExampleChunks` delegates to it |
| Campaign > Enclose the selected legacy chunks | `InteriorChunksBuilder.EncloseLegacyChunk` | Converts old OPEN chunks (wall right at the Entree): content pushed 3 m forward, floor + door wall + side walls + ceiling (exit height + 4 m) added, Sortie moved to the far end with the standard end wall + tunnel. Skips chunks that already have a `Sortie_Tunnel` |
| Campaign > Add all chunks… / Create the Campaign scene | `CampaignEditorTools` | Library refresh, Campaign scene; custom `MapChunk` inspector with validation |
| Game > … | `GameScenesBuilder` | MainMenu scene and Build Settings order |
| Ascension > Recording > Start - stop recording the player view (F9) / Open the Recordings folder | `PlayerViewRecorder` | In Play mode, records the player view to `Recordings/Player_<date>.mp4` (1080p, 30 fps, Unity Recorder). A `PlayerViewCaptureCamera` (mono, non-XR) copies the head pose in `Application.onBeforeRender`, stabilises rotation (0.12 s) and removes roll, and renders into a RenderTexture; works in VR and PC mode. IMGUI overlays are not captured |

All generators are re-runnable: they overwrite their own assets, and scene instances follow prefab updates.

---

## 10. Testing
NUnit tests (23 cases at the time of writing; `Chunk_IsValid` runs once per library chunk) in `Assets/Tests/Editor` (Window > General > Test Runner > EditMode > Run All):
- `CampaignTests`: library completeness, difficulty coverage, chunk validity, generation (structure, joints, no overlap, determinism, rest insertion).
- `GameplayTests`: enters Play mode once; hammer kills / front-only hits, pickup, main menu navigation, campaign spawn, death menu.
- `ProjectSetupTests`: build settings order, menu targets, starting items, test items in ClimbingTower.

Manual VR checks recommended after changes to hands/locomotion (see `Docs/Tests_Automatiques.md`).

---

## 11. How-to

**Add an item**: subclass `Item`, implement `OnUse(ItemUseContext)`, optionally override `PreviewModel` (shown on the ground and in the fist) and `HasOwnHeldModel`. Create a prefab in `Assets/Asset/Prefab/Items/`, then place an `ItemPickup` referencing it or add it to `PlayerInventory.startingItems`.

**Build a map by hand**: drag MapKit prefabs into a scene (pivots on the floor), use `Mur_Escalade_2x3` or `ClimbHold_Rock` for climbable parts, `Checkpoint` for respawns, and the lamps to light the way. Use materials whose name starts with `M_Map_` to benefit from world-space UVs.

**Add a campaign chunk**: Campagne menu → new chunk template, build it respecting the chunk frame, validate with the inspector button, then refresh the library.

**Add a hold shape**: add a `Save("Prise_X", b => b.Frustum(...))` entry in `HoldShapesBuilder` and re-run the menu.

---

## 12. Known limitations / technical debt
- `TentacleMonster` / `FlyingMonster` call `RaycastAll` / `GetComponentsInChildren` every frame (GC allocations); a falling tentacle monster is not clamped to its zone. `TentacleMonster.Awake` forces `lethalHits = true`, overriding the Inspector.
- `GrappleBarItem` with finite charges consumes a charge on both throw and recall.
- `ThrownBar.OnCollisionEnter` is likely dead code (kinematic body).
- `PlayerInventory.Changed` has no subscribers (UI polls each frame).
- `CampaignGenerator`: first chunk bounds may be computed before `Physics.SyncTransforms`; rejected chunks stay in `prefabOf`.
- `MainMenu.Choose` / `RespawnMenu.Choose` do not validate the index.
- `DebugPad.Teleport` assumes a `CharacterController`.
- `TestArenaBuilder.ShowLabels` constant triggers warning CS0162.
- `DesktopClimbSimulator` (Auto mode) picks PC mode when no headset is active one frame after start (e.g. headset not worn yet); it switches back to VR as soon as `XRSettings.isDeviceActive` becomes true (re-enabling `OVRManager`, which reads the controllers).
- In desktop mode, ground pickups may be out of reach of the simulated hands.
