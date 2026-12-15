using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates "interior" campaign chunks (menu <c>Campagne &gt; Créer les bouts intérieurs</c>).
/// </summary>
/// <remarks>
/// <para>
/// Produces indoor rooms that alternate narrow passages (doors, low corridors) with large, airy volumes
/// (halls, shafts, atrium) so the player never feels claustrophobic. Every chunk is saved in
/// <see cref="CampaignEditorTools.ChunksFolder"/> and the chunk library is refreshed, so the campaign
/// generator picks them up automatically and <c>CampaignTests.Chunk_IsValid</c> validates each of them.
/// </para>
/// <para><b>Chunk frame conventions</b> (shared with <see cref="CampaignEditorTools"/>):</para>
/// <list type="bullet">
/// <item><description>Entree at (0,0,0), facing +Z. The previous chunk provides the floor up to z = 1.5 m,
/// so each room starts with a door wall at z = 1.5.</description></item>
/// <item><description>The Sortie stands on this chunk's floor, with floor continuing 1.5 m in front of it
/// (the next chunk's wall or door starts there). The side of the exit is left open.</description></item>
/// <item><description>Ceilings stop 2 m before that edge: the player must be able to climb the next chunk's wall
/// from the exit gallery without hitting this chunk's ceiling.</description></item>
/// <item><description>Every non-rest room climbs (exit higher than entry) and nothing is built behind the entry or
/// below the entry floor, which keeps the generator's bounding-box overlap test happy.</description></item>
/// </list>
/// Lighting uses the MapKit lamps (no shadows), because the campaign uses the dark ambience.
/// </remarks>
public static class InteriorChunksBuilder
{
    private const string MapKit = "Assets/Asset/Prefab/MapKit/";
    private const string MatFolder = "Assets/Asset/Climbing/Map/";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";
    private const string ItemsFolder = "Assets/Asset/Prefab/Items/";
    private const float DoorZ = 1.5f;       // door wall front face (end of the previous chunk's floor)
    private const float Thick = 0.3f;       // thickness of walls, floors and ceilings

    private static Material shellMat, climbMat, floorMat, ledgeMat;

    /// <summary>Builds (or rebuilds) all interior chunks, then refreshes the chunk library.</summary>
    [MenuItem("Campagne/Créer les bouts intérieurs")]
    public static void BuildAll()
    {
        shellMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Tunnel.mat");
        climbMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Mur.mat");
        floorMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Sol.mat");
        ledgeMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Rebord.mat");

        BuildHighHall();
        BuildCorridorShaft();
        BuildAtrium();
        BuildRestRoom();

        CampaignEditorTools.RefreshLibrary();
        Debug.Log("[Campagne] Bouts intérieurs créés.");
    }

    // ------------------------------------------------------------------
    //  Chunks
    // ------------------------------------------------------------------

    /// <summary>Door (3 x 3 m) into a 12 m wide, 12 m high hall; a 9 m climbing wall leads to the exit gallery.</summary>
    private static void BuildHighHall()
    {
        var c = new Chunk("Chunk_Salle_Haute", MapChunk.ChunkType.Normal, 1, 3, 1f, 101);
        const float hw = 6f, wallZ = 11f, top = 9f, exitZ = 13.5f, endZ = exitZ + 1.5f, ceil = 12f;

        c.Floor(-hw, hw, DoorZ, wallZ, 0f);
        c.DoorWall(hw, ceil, 3f, 3f);
        c.SideWalls(hw, DoorZ, endZ, 0f, ceil);
        c.Ceiling(-hw, hw, DoorZ, exitZ - 0.5f, ceil);

        // Climbing block: its front face is the wall, its top is the exit gallery.
        c.Box("Bloc_Escalade", new Vector3(0f, top / 2f, (wallZ + endZ) / 2f), new Vector3(2f * hw, top, endZ - wallZ), climbMat);
        c.Holds(-4.5f, 4.5f, 0.8f, top - 0.3f, wallZ, 0.45f, 0.5f);
        c.Ledge(new Vector3(-3f, 4.5f, wallZ - 0.3f), 2.4f);

        c.CeilingLamp(new Vector3(-3f, ceil, 5f));
        c.CeilingLamp(new Vector3(3f, ceil, 8f));
        c.WallLamp(new Vector3(-hw, top + 0.2f, 12.5f), -90f);
        c.WallLamp(new Vector3(hw, 3f, 4f), 90f);

        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>Low door and narrow corridor (2.5 m wide, 2.6 m high) opening into a tall shaft with an 8 m wall.</summary>
    private static void BuildCorridorShaft()
    {
        var c = new Chunk("Chunk_Couloir_Puits", MapChunk.ChunkType.Normal, 2, 5, 1f, 202);
        const float cw = 1.25f, corrEnd = 8f, low = 2.6f;
        const float hw = 4.5f, wallZ = 12f, top = 8f, exitZ = 13.5f, endZ = exitZ + 1.5f, ceil = 12f;

        // Corridor.
        c.Floor(-cw, cw, DoorZ, corrEnd, 0f);
        c.DoorWall(hw, low + 1f, 2f, 2.4f);
        c.SideWalls(cw, DoorZ, corrEnd, 0f, low);
        c.Ceiling(-cw, cw, DoorZ, corrEnd, low);
        c.WallLamp(new Vector3(cw, 0.2f, 4.8f), 90f);

        // Shaft: the corridor opens in the middle of its back wall.
        c.Floor(-hw, hw, corrEnd, wallZ, 0f);
        c.Box("Mur_Puits_G", new Vector3(-(hw + cw) / 2f, ceil / 2f, corrEnd + Thick / 2f), new Vector3(hw - cw, ceil, Thick), shellMat);
        c.Box("Mur_Puits_D", new Vector3((hw + cw) / 2f, ceil / 2f, corrEnd + Thick / 2f), new Vector3(hw - cw, ceil, Thick), shellMat);
        c.Box("Linteau_Puits", new Vector3(0f, (low + ceil) / 2f, corrEnd + Thick / 2f), new Vector3(2f * cw, ceil - low, Thick), shellMat);
        c.SideWalls(hw, corrEnd, endZ, 0f, ceil);
        c.Ceiling(-hw, hw, corrEnd, exitZ - 0.5f, ceil);

        c.Box("Bloc_Escalade", new Vector3(0f, top / 2f, (wallZ + endZ) / 2f), new Vector3(2f * hw, top, endZ - wallZ), climbMat);
        c.Holds(-3f, 3f, 0.8f, top - 0.3f, wallZ, 0.55f, 0.8f);
        c.Ledge(new Vector3(2f, 4f, wallZ - 0.3f), 2f);

        c.CeilingLamp(new Vector3(0f, ceil, 10f));
        c.WallLamp(new Vector3(-hw, top + 1.4f, 13.5f), -90f);

        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>Wide portal into a 16 m wide, 17 m high atrium: two stepped walls with a mezzanine in between.</summary>
    private static void BuildAtrium()
    {
        var c = new Chunk("Chunk_Atrium", MapChunk.ChunkType.Normal, 3, 5, 0.8f, 303);
        const float hw = 8f, wall1Z = 7f, mezz = 6f, wall2Z = 12f, top = 13f, exitZ = 17.5f, endZ = exitZ + 1.5f, ceil = 17f;

        c.Floor(-hw, hw, DoorZ, wall1Z, 0f);
        c.DoorWall(hw, ceil, 4f, 4f);
        c.SideWalls(hw, DoorZ, endZ, 0f, ceil);
        c.Ceiling(-hw, hw, DoorZ, exitZ - 0.5f, ceil);

        // Tier 1: wall up to the mezzanine.
        c.Box("Gradin_1", new Vector3(0f, mezz / 2f, (wall1Z + wall2Z) / 2f), new Vector3(2f * hw, mezz, wall2Z - wall1Z), climbMat);
        c.Holds(-5f, 5f, 0.8f, mezz - 0.3f, wall1Z, 0.5f, 0.6f);
        // Tier 2: from the mezzanine up to the exit gallery (harder: sparser holds).
        c.Box("Gradin_2", new Vector3(0f, top / 2f, (wall2Z + endZ) / 2f), new Vector3(2f * hw, top, endZ - wall2Z), climbMat);
        c.Holds(-5f, 5f, mezz + 0.8f, top - 0.3f, wall2Z, 0.6f, 1f);
        c.Ledge(new Vector3(4f, mezz + 3.5f, wall2Z - 0.3f), 2f);

        c.Pickup("Piton", new Vector3(-5f, mezz + 0.6f, 9.5f), 2);
        c.CeilingLamp(new Vector3(-4f, ceil, 5f));
        c.CeilingLamp(new Vector3(4f, ceil, 10f));
        c.WallLamp(new Vector3(-hw, mezz + 0.2f, 9.5f), -90f);
        c.WallLamp(new Vector3(hw, top + 0.4f, 16f), 90f);

        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>Indoor rest room: checkpoint, two item pickups and lanterns; flat, exit on the far side.</summary>
    private static void BuildRestRoom()
    {
        var c = new Chunk("Chunk_Salle_Repos_Interieure", MapChunk.ChunkType.Repos, 1, 5, 1f, 404);
        const float hw = 5f, exitZ = 8.5f, endZ = exitZ + 1.5f, ceil = 5f;

        c.Floor(-hw, hw, DoorZ, endZ, 0f);
        c.DoorWall(hw, ceil, 3f, 3f);
        c.SideWalls(hw, DoorZ, endZ, 0f, ceil);
        c.Ceiling(-hw, hw, DoorZ, exitZ - 0.5f, ceil);

        c.Checkpoint(new Vector3(0f, 0f, 5f));
        c.Pickup("Jet", new Vector3(-3.5f, 0.6f, 4f), 1);
        c.Pickup("DoubleSaut", new Vector3(3.5f, 0.6f, 4f), 1);
        c.Prefab("Lanterne_Sol", new Vector3(-4f, 0f, 7f), 0f);
        c.Prefab("Lanterne_Sol", new Vector3(4f, 0f, 7f), 0f);
        c.CeilingLamp(new Vector3(0f, ceil, 4.5f));

        c.Sortie(new Vector3(0f, 0f, exitZ), 0f);
        c.Save();
    }

    // ------------------------------------------------------------------
    //  Builder
    // ------------------------------------------------------------------

    /// <summary>Builds one chunk in memory, then saves it as a prefab in the chunks folder.</summary>
    private class Chunk
    {
        private readonly GameObject root;
        private readonly MapChunk chunk;
        private readonly System.Random rng;
        private readonly string name;

        public Chunk(string name, MapChunk.ChunkType type, int dMin, int dMax, float weight, int seed)
        {
            this.name = name;
            rng = new System.Random(seed);
            root = new GameObject(name);
            chunk = root.AddComponent<MapChunk>();
            var entree = new GameObject("Entree").transform;
            entree.SetParent(root.transform, false);

            var so = new SerializedObject(chunk);
            so.FindProperty("type").enumValueIndex = (int)type;
            so.FindProperty("entree").objectReferenceValue = entree;
            so.FindProperty("difficultyMin").intValue = dMin;
            so.FindProperty("difficultyMax").intValue = dMax;
            so.FindProperty("weight").floatValue = weight;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public GameObject Box(string n, Vector3 center, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = n;
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = center;
            g.transform.localScale = size;
            if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        /// <summary>Floor slab whose top surface is at <paramref name="y"/>.</summary>
        public void Floor(float x0, float x1, float z0, float z1, float y) =>
            Box("Sol", new Vector3((x0 + x1) / 2f, y - Thick / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, Thick, z1 - z0), floorMat);

        /// <summary>Ceiling slab whose bottom surface is at <paramref name="y"/>.</summary>
        public void Ceiling(float x0, float x1, float z0, float z1, float y) =>
            Box("Plafond", new Vector3((x0 + x1) / 2f, y + Thick / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, Thick, z1 - z0), shellMat);

        /// <summary>Left and right walls (inner faces at x = ±halfWidth) from z0 to z1.</summary>
        public void SideWalls(float halfWidth, float z0, float z1, float y0, float y1)
        {
            foreach (int s in new[] { -1, 1 })
                Box(s < 0 ? "Mur_G" : "Mur_D", new Vector3(s * (halfWidth + Thick / 2f), (y0 + y1) / 2f, (z0 + z1) / 2f),
                    new Vector3(Thick, y1 - y0, z1 - z0), shellMat);
        }

        /// <summary>Entrance wall at z = 1.5 with a centered door opening (doorWidth x doorHeight).</summary>
        public void DoorWall(float halfWidth, float height, float doorWidth, float doorHeight)
        {
            float side = halfWidth - doorWidth / 2f;
            float z = DoorZ + Thick / 2f;
            Box("Porte_G", new Vector3(-(halfWidth + doorWidth / 2f) / 2f, height / 2f, z), new Vector3(side, height, Thick), shellMat);
            Box("Porte_D", new Vector3((halfWidth + doorWidth / 2f) / 2f, height / 2f, z), new Vector3(side, height, Thick), shellMat);
            Box("Linteau", new Vector3(0f, (doorHeight + height) / 2f, z), new Vector3(doorWidth, height - doorHeight, Thick), shellMat);
        }

        /// <summary>Zigzag line of hold pairs on a wall facing -Z (front face at <paramref name="faceZ"/>).</summary>
        public void Holds(float xMin, float xMax, float yFrom, float yTo, float faceZ, float rowStep, float wander)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoldPrefabPath);
            if (prefab == null) return;
            var parent = new GameObject("Prises").transform;
            parent.SetParent(root.transform, false);
            float x = (xMin + xMax) / 2f;
            for (float y = yFrom; y < yTo; y += rowStep)
            {
                x = Mathf.Clamp(x + R(-wander, wander), xMin + 0.4f, xMax - 0.4f);
                Hold(prefab, parent, new Vector3(x - 0.35f, y, faceZ - 0.08f));
                Hold(prefab, parent, new Vector3(x + 0.35f, y + rowStep * 0.4f, faceZ - 0.08f));
            }
        }

        private void Hold(GameObject prefab, Transform parent, Vector3 pos)
        {
            var h = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            h.transform.localPosition = pos;
        }

        /// <summary>Flat rest ledge sticking out of a wall.</summary>
        public void Ledge(Vector3 center, float width) => Box("Rebord", center, new Vector3(width, 0.2f, 0.6f), ledgeMat);

        /// <summary>MapKit prefab instance at a local position with a yaw (degrees).</summary>
        public GameObject Prefab(string kitName, Vector3 pos, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapKit + kitName + ".prefab");
            if (prefab == null) { Debug.LogWarning("MapKit manquant : " + kitName); return null; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        /// <summary>Hanging lamp; <paramref name="attach"/> is the point on the ceiling.</summary>
        public void CeilingLamp(Vector3 attach) => Prefab("Lampe_Plafond", attach, 0f);

        /// <summary>
        /// Wall lamp on a side wall. <paramref name="facePoint"/> is on the wall surface at the lamp's base height
        /// (the bulb is ~1.95 m above it); <paramref name="yaw"/> turns the lamp's back (+Z) into the wall.
        /// </summary>
        public void WallLamp(Vector3 facePoint, float yaw) => Prefab("Lampe_Murale", facePoint, yaw);

        public void Checkpoint(Vector3 floorPos) => Prefab("Checkpoint", floorPos, 0f);

        public void Pickup(string itemName, Vector3 pos, int amount)
        {
            var item = AssetDatabase.LoadAssetAtPath<Item>(ItemsFolder + "Item_" + itemName + ".prefab");
            if (item == null) { Debug.LogWarning("Objet introuvable : Item_" + itemName); return; }
            var g = new GameObject("Ramasser_" + itemName);
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = pos;
            var so = new SerializedObject(g.AddComponent<ItemPickup>());
            so.FindProperty("itemPrefab").objectReferenceValue = item;
            so.FindProperty("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public void Sortie(Vector3 pos, float yaw)
        {
            var t = new GameObject("Sortie").transform;
            t.SetParent(root.transform, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var so = new SerializedObject(chunk);
            so.FindProperty("sortie").objectReferenceValue = t;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public void Save()
        {
            PrefabUtility.SaveAsPrefabAsset(root, CampaignEditorTools.ChunksFolder + "/" + name + ".prefab");
            Object.DestroyImmediate(root);
        }

        private float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
