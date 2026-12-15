using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates every campaign chunk as an enclosed indoor room (menu <c>Campagne &gt; Reconstruire tous les bouts de map</c>).
/// </summary>
/// <remarks>
/// <para>
/// Each chunk is a closed room (floor, walls, ceiling), so other parts of the level are never visible.
/// Rooms are deliberately spacious and well lit (high ceilings, wide doors) so players prone to claustrophobia
/// stay comfortable; only one chunk (<c>Chunk_Couloir_Puits</c>) has a narrow passage, and it opens onto a large shaft.
/// Chunks are saved in <see cref="CampaignEditorTools.ChunksFolder"/> and the library is refreshed, so the campaign
/// generator uses them and <c>CampaignTests.Chunk_IsValid</c> validates each of them.
/// </para>
/// <para><b>Frame and junction conventions</b>:</para>
/// <list type="bullet">
/// <item><description>Entree at (0,0,0), facing +Z. The room starts with a door wall at z = 1.5 whose opening is at most
/// <see cref="PassageWidth"/> x <see cref="PassageHeight"/>.</description></item>
/// <item><description>The exit is an end wall with a standard opening (<see cref="PassageWidth"/> x <see cref="PassageHeight"/>)
/// followed by a <see cref="TunnelLength"/> tunnel. The Sortie stands at the end-wall plane, so the next chunk's door wall
/// starts exactly at the end of the tunnel and seals the junction.</description></item>
/// <item><description>Hold paths have ONE hold per step (alternating left/right of a wandering line); the step sets the
/// difficulty (0.65 m easy to 0.95 m hard).</description></item>
/// </list>
/// Re-running the menu overwrites these chunks (manual edits to them are lost). Other chunks in the folder are untouched.
/// </remarks>
public static class InteriorChunksBuilder
{
    private const string MapKit = "Assets/Asset/Prefab/MapKit/";
    private const string MatFolder = "Assets/Asset/Climbing/Map/";
    private const string HoldPrefabPath = "Assets/Asset/Prefab/ClimbHold_Rock.prefab";
    private const string HoldMatPath = "Assets/Asset/Climbing/Holds/M_Hold.mat";
    private const string ItemsFolder = "Assets/Asset/Prefab/Items/";
    private const string MonsterFolder = "Assets/Asset/Prefab/Monsters/";
    private const float InsectRespawnDelay = 25f; // seconds before a killed insect reappears in its room

    private const float DoorZ = 1.5f; // door wall front face (end of the previous chunk's tunnel)
    private const float T = 0.3f;     // thickness of walls, floors and ceilings

    /// <summary>Width of the standard exit passage (metres).</summary>
    public const float PassageWidth = 3.5f;
    /// <summary>Height of the standard exit passage (metres).</summary>
    public const float PassageHeight = 3.5f;
    /// <summary>Length of the exit tunnel (metres): the next chunk starts at its end.</summary>
    public const float TunnelLength = 1.5f;

    private static Material shellMat, climbMat, floorMat, ledgeMat, flagMat, barMat;

    // Menu wrapper: warns that the generated chunks will be overwritten.
    [MenuItem("Campagne/Reconstruire tous les bouts de map", priority = 1)]
    private static void BuildAllMenu()
    {
        if (EditorUtility.DisplayDialog("Reconstruire les bouts",
                "Tous les bouts générés (Départ, Murs, Virages, Salles, Tube...) vont être recréés.\n" +
                "Les modifications faites à la main dans CES bouts seront perdues.\n" +
                "Tes propres bouts (ex. Chunk_Nouveau) ne sont pas touchés.", "Reconstruire", "Annuler"))
            BuildAll();
    }

    /// <summary>Builds (or rebuilds) every generated chunk, then refreshes the chunk library.</summary>
    public static void BuildAll()
    {
        LoadMaterials();

        BuildStart();
        BuildFinish();
        BuildRest();
        BuildRestRoom();

        BuildEasyWall();
        BuildZigzagWall();
        BuildGapWall();
        BuildTurn(1);
        BuildTurn(-1);
        BuildHighHall();
        BuildCorridorShaft();
        BuildAtrium();
        BuildBarTube();

        BuildLongChimney();
        BuildWideShaft();
        BuildGreatWall();
        BuildLongBarTube();
        BuildPillarOverVoid();

        CampaignEditorTools.RefreshLibrary();
        Debug.Log("[Campagne] Bouts de map reconstruits.");
    }

    /// <summary>Builds an editable template chunk (a small climbing room) at the given asset path.</summary>
    /// <returns>The saved prefab asset.</returns>
    public static GameObject BuildTemplate(string path)
    {
        LoadMaterials();
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        var c = new Chunk(name, MapChunk.ChunkType.Normal, 1, 5, 1f, 7);
        ClimbRoom(c, hw: 4f, wallZ: 5f, top: 6f, exitZ: 8f, ceil: 10f);
        // Hold-free band (2.8 to 4.3 m): shows how to leave room for the thrown bar.
        c.Holds(-2.5f, 2.5f, 0.9f, 5.7f, 5f, 0.75f, 0.6f, 2.8f, 4.3f);
        c.CeilingLamp(new Vector3(0f, 10f, 3.5f));
        c.Sortie(new Vector3(0f, 6f, 8f), 0f);
        return c.Save(path);
    }

    // ------------------------------------------------------------------
    //  Long climbing chunks (22 to 26 m, end of the campaign)
    // ------------------------------------------------------------------

    /// <summary>24 m chimney (2.4 x 2.4 m inside) with a spiral of widely spaced holds, like the test tower's tunnel.</summary>
    private static void BuildLongChimney()
    {
        var c = new Chunk("Chunk_Cheminee_Longue", MapChunk.ChunkType.Normal, 4, 5, 1f, 601);
        LongShaft(c, half: 1.2f, top: 24f, step: 0.8f, rowsPerWall: 2, gapFrom: 12f, gapTo: 13.8f, ledges: new[] { 8f, 17.5f });
        c.Save();
    }

    /// <summary>26 m wide shaft (4 x 4 m inside): spiral of holds 0.95 m apart, an insect inside.</summary>
    private static void BuildWideShaft()
    {
        var c = new Chunk("Chunk_Puits_Large", MapChunk.ChunkType.Normal, 4, 5, 1f, 602);
        LongShaft(c, half: 2f, top: 26f, step: 0.95f, rowsPerWall: 2, gapFrom: 14f, gapTo: 16f, ledges: new[] { 9f, 20f });
        c.Monsters(new Vector3(-2f, 2f, 5.3f), new Vector3(2f, 26f, 9.3f), ("Insecte", new Vector3(0f, 14f, 7.3f), 1f));
        c.Save();
    }

    /// <summary>26 m wall in a huge hall: holds 1 m apart, two hold-free bands, two small ledges, and THE tentacle monster.</summary>
    private static void BuildGreatWall()
    {
        var c = new Chunk("Chunk_Grande_Paroi", MapChunk.ChunkType.Normal, 4, 5, 1f, 603);
        const float hw = 5f, wallZ = 6f, top = 26f, exitZ = 9f, ceil = 30f;
        ClimbRoom(c, hw, wallZ, top, exitZ, ceil);
        c.Holds(-3f, 3f, 0.9f, top - 0.3f, wallZ, 1f, 1.2f, 9f, 11f);
        c.Holds(-3f, 3f, 11f, top - 0.3f, wallZ, 1f, 1.2f, 18f, 20f); // second band higher up
        c.Ledge(new Vector3(-2f, 6.5f, wallZ - 0.3f), 1.6f);
        c.Ledge(new Vector3(2.5f, 15f, wallZ - 0.3f), 1.6f);
        c.Checkpoint(new Vector3(0f, 0f, 3.2f));
        // The campaign's single tentacle monster lurks on the upper ledge; one insect patrols the wall.
        c.Monsters(new Vector3(-hw, 0f, DoorZ), new Vector3(hw, top + 1f, wallZ),
                   ("Insecte", new Vector3(0f, 12f, 3.5f), 1f), ("Tentacule", new Vector3(2.5f, 15.4f, wallZ - 0.4f), 1f));
        c.CeilingLamp(new Vector3(0f, ceil, 3.5f));
        for (int i = 0; i < 4; i++)
        {
            int s = i % 2 == 0 ? -1 : 1;
            c.WallLamp(new Vector3(s * hw, 3f + i * 6f, 4f), s * 90f);
        }
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>22 m bar tube: bars 0.9 m apart and a bar-free band in the middle.</summary>
    private static void BuildLongBarTube() => BuildBarTube("Chunk_Tube_Long", 4, 5, 604, 22f, 0.9f, 11.5f, 13.5f);

    /// <summary>
    /// 22 m free-standing pillar in a big hall; from its top, a 1 m wide footbridge over the void leads to the exit.
    /// </summary>
    private static void BuildPillarOverVoid()
    {
        var c = new Chunk("Chunk_Pilier_Vide", MapChunk.ChunkType.Normal, 4, 5, 1f, 605);
        const float hw = 6f, pillarFront = 7f, pillarBack = 10f, blocFront = 12f, exitZ = 14.5f, top = 22f, ceil = 26f;
        c.Floor(-hw, hw, DoorZ, blocFront, 0f);
        c.DoorWall(hw, ceil, 3f, 3f);
        c.SideWalls(hw, DoorZ, exitZ, 0f, ceil);
        c.Ceiling(-hw - T, hw + T, DoorZ, exitZ + T, ceil);

        c.Box("Pilier", new Vector3(0f, top / 2f, (pillarFront + pillarBack) / 2f), new Vector3(3f, top, pillarBack - pillarFront), climbMat);
        c.Holds(-1.1f, 1.1f, 0.9f, top - 0.3f, pillarFront, 0.9f, 0.5f, 11f, 12.8f);
        c.Box("Rebord", new Vector3(0f, 8f, pillarFront - 0.3f), new Vector3(2.6f, 0.2f, 0.6f), ledgeMat);
        c.Box("Rebord", new Vector3(0f, 16f, pillarFront - 0.3f), new Vector3(2.6f, 0.2f, 0.6f), ledgeMat);

        // Footbridge from the pillar top to the exit block (smooth, not climbable), then the exit tunnel.
        c.Box("Passerelle", new Vector3(0f, top - 0.1f, (pillarBack + blocFront) / 2f), new Vector3(1f, 0.2f, blocFront - pillarBack), ledgeMat);
        c.Box("Bloc_Sortie", new Vector3(0f, top / 2f, (blocFront + exitZ) / 2f), new Vector3(2f * hw, top, exitZ - blocFront), shellMat);
        c.ExitTunnel(new Vector3(0f, top, exitZ), 0f, -hw - T, hw + T, 0f, ceil - top + T);

        c.Checkpoint(new Vector3(0f, 0f, 3.5f));
        c.Monsters(new Vector3(-hw, 0f, DoorZ), new Vector3(hw, top + 1f, blocFront), ("Insecte", new Vector3(3f, 12f, 5f), 1f));
        c.CeilingLamp(new Vector3(0f, ceil, 5f));
        c.CeilingLamp(new Vector3(0f, ceil, 12f));
        c.WallLamp(new Vector3(-hw, 6f, 8.5f), -90f);
        c.WallLamp(new Vector3(hw, 14f, 8.5f), 90f);
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>
    /// Long vertical shaft: an entry hall (6 m wide, 4 m high) whose back wall has a doorway into a square shaft
    /// (inner half-size <paramref name="half"/>) climbed on a spiral of holds (the path moves to the next wall every
    /// <paramref name="rowsPerWall"/> rows). At the top, the shaft opens into a wider gallery with the exit tunnel.
    /// </summary>
    private static void LongShaft(Chunk c, float half, float top, float step, int rowsPerWall, float gapFrom, float gapTo, float[] ledges)
    {
        const float hallHW = 3f, hallEnd = 5f, hallH = 4f, doorW = 1.6f, doorH = 2.6f;
        float upHW = Mathf.Max(half, PassageWidth / 2f + 0.75f);  // gallery half-width at the top
        float frontZ = hallEnd + T, cz = frontZ + half, backZ = cz + half, exitZ = backZ + 2.5f, ceil = top + 4f;

        // Entry hall + doorway into the shaft.
        c.Floor(-hallHW, hallHW, DoorZ, hallEnd, 0f);
        c.Floor(-half, half, hallEnd, backZ, 0f);
        c.DoorWall(hallHW, hallH, 3f, 3f);
        c.SideWalls(hallHW, DoorZ, hallEnd, 0f, hallH);
        c.Ceiling(-hallHW - T, hallHW + T, DoorZ, hallEnd + T, hallH);
        float sideW = hallHW + T - doorW / 2f;
        c.Box("Fond_Hall_G", new Vector3(-(doorW / 2f + sideW / 2f), hallH / 2f, hallEnd + T / 2f), new Vector3(sideW, hallH, T), shellMat);
        c.Box("Fond_Hall_D", new Vector3(doorW / 2f + sideW / 2f, hallH / 2f, hallEnd + T / 2f), new Vector3(sideW, hallH, T), shellMat);
        c.Box("Fond_Hall_Linteau", new Vector3(0f, (doorH + hallH) / 2f, hallEnd + T / 2f), new Vector3(doorW, hallH - doorH, T), shellMat);

        // Shaft walls (the back face is the exit block), front wall above the hall.
        c.SideWalls(half, frontZ, backZ, 0f, top);
        c.Box("Puits_Avant", new Vector3(0f, (hallH + top) / 2f, hallEnd + T / 2f), new Vector3(2f * half + 2f * T, top - hallH, T), shellMat);
        c.Box("Bloc_Sortie", new Vector3(0f, top / 2f, (backZ + exitZ) / 2f), new Vector3(2f * upHW, top, exitZ - backZ), climbMat);

        // Gallery at the top: floor strips beside the shaft opening, walls, ceiling, exit tunnel.
        if (upHW > half + T)
            foreach (int s in new[] { -1, 1 })
            {
                float x0 = half + T, w = upHW - x0;
                c.Box("Galerie_Sol", new Vector3(s * (x0 + w / 2f), top - T / 2f, (hallEnd + T + backZ) / 2f), new Vector3(w, T, backZ - hallEnd - T), floorMat);
            }
        c.SideWalls(upHW, hallEnd, exitZ, top, ceil);
        c.Box("Galerie_Avant", new Vector3(0f, (top + ceil) / 2f, hallEnd + T / 2f), new Vector3(2f * upHW + 2f * T, ceil - top, T), shellMat);
        c.Ceiling(-upHW - T, upHW + T, hallEnd, exitZ + T, ceil);
        c.ExitTunnel(new Vector3(0f, top, exitZ), 0f, -upHW - T, upHW + T, 0f, ceil - top + T);

        // Spiral of holds: back -> right -> front -> left, one hold per row; nothing in the hold-free band.
        int row = 0;
        float lateral = Mathf.Min(0.6f, half - 0.4f), face = half - 0.08f;
        for (float y = 1f; y < top - 0.3f; y += step, row++)
        {
            if (y > gapFrom && y < gapTo) continue;
            int wall = (row / rowsPerWall) % 4;
            if (wall == 2 && y < hallH + 0.4f) wall = 0; // no holds around the doorway
            float a = c.Rand(-lateral, lateral);
            switch (wall)
            {
                case 0: c.HoldAt(new Vector3(a, y, cz + face)); break;
                case 1: c.HoldAt(new Vector3(face, y, cz + a)); break;
                case 2: c.HoldAt(new Vector3(a, y, cz - face)); break;
                default: c.HoldAt(new Vector3(-face, y, cz + a)); break;
            }
        }
        // Corner ledges to catch a breath (alternating corners).
        for (int i = 0; i < ledges.Length; i++)
        {
            float sx = i % 2 == 0 ? -1f : 1f, sz = i % 2 == 0 ? 1f : -1f;
            c.Box("Rebord_Coin", new Vector3(sx * (half - 0.3f), ledges[i], cz + sz * (half - 0.3f)), new Vector3(0.6f, 0.15f, 0.6f), ledgeMat);
        }

        c.Checkpoint(new Vector3(0f, 0f, 3.2f));
        c.CeilingLamp(new Vector3(0f, hallH, 3.2f));
        for (int i = 0; 2f + i * 6f < top; i++)
        {
            int s = i % 2 == 0 ? -1 : 1;
            c.WallLamp(new Vector3(s * half, 2f + i * 6f, cz), s * 90f);
        }
        c.CeilingLamp(new Vector3(0f, ceil, (backZ + exitZ) / 2f));
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
    }

    // ------------------------------------------------------------------
    //  Converting old open chunks
    // ------------------------------------------------------------------

    private const float LegacyShift = 3f;    // how far the old content is pushed back from the Entree (m)
    private const float LegacyMinHalfWidth = 3f;

    [MenuItem("Campagne/Fermer les anciens bouts sélectionnés (salle + tunnel)", priority = 3)]
    private static void EncloseSelectedMenu()
    {
        int done = 0;
        foreach (Object o in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(o);
            if (path.EndsWith(".prefab") && EncloseLegacyChunk(path)) done++;
        }
        EditorUtility.DisplayDialog("Fermer les anciens bouts",
            done > 0 ? done + " bout(s) transformé(s) en salle fermée." : "Sélectionne un ou plusieurs prefabs de bouts ouverts (ancien modèle) dans le dossier Project.", "OK");
    }

    /// <summary>
    /// Turns an old OPEN chunk (climbing wall right in front of the Entree, no floor / walls / exit) into a closed room
    /// that follows the current conventions:
    /// <list type="number">
    /// <item>everything except the Entree is pushed <see cref="LegacyShift"/> m forward, so the previous chunk's tunnel
    ///   opens onto a floor instead of a wall;</item>
    /// <item>a floor, a door wall at z = 1.5, side walls and a ceiling (about 4 m above the exit) are added around
    ///   the content, wide enough for its solid parts;</item>
    /// <item>the Sortie moves to the far end of the content, at its height, where an end wall + standard exit tunnel is built.</item>
    /// </list>
    /// Chunks that already have an exit tunnel are left untouched.
    /// </summary>
    /// <param name="path">Prefab asset path.</param>
    /// <returns>True if the chunk was converted.</returns>
    public static bool EncloseLegacyChunk(string path)
    {
        LoadMaterials();
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var mc = contents.GetComponent<MapChunk>();
            if (mc == null || mc.Entree == null || mc.Sortie == null || contents.transform.Find("Sortie_Tunnel") != null)
            {
                Debug.LogWarning("[Campagne] " + path + " : pas un ancien bout ouvert (ou déjà fermé), ignoré.");
                return false;
            }

            // 1. Push the content back (the Entree stays at the origin).
            foreach (Transform child in contents.transform)
                if (child != mc.Entree) child.localPosition += Vector3.forward * LegacyShift;

            // 2. Room size from the solid colliders of the content (chunk-local space).
            Bounds b = new Bounds(Vector3.forward * (DoorZ + 1f), Vector3.zero);
            foreach (Collider col in contents.GetComponentsInChildren<Collider>())
            {
                if (col.isTrigger) continue;
                Bounds wb = col.bounds;
                for (int i = 0; i < 8; i++)
                    b.Encapsulate(contents.transform.InverseTransformPoint(wb.center + Vector3.Scale(wb.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            }
            float hw = Mathf.Max(LegacyMinHalfWidth, Mathf.Ceil(Mathf.Max(-b.min.x, b.max.x) * 2f) / 2f);
            Vector3 sortie = mc.Sortie.localPosition;
            float top = sortie.y;
            float exitZ = Mathf.Max(b.max.z, sortie.z);
            float ceil = Mathf.Max(top + 4f, b.max.y + 2f);

            // 3. Shell: floor, door, side walls, ceiling, end wall + exit tunnel, one lamp.
            var c = new Chunk(contents);
            c.Floor(-hw, hw, DoorZ, exitZ, 0f);
            c.DoorWall(hw, ceil, 3f, 3f);
            c.SideWalls(hw, DoorZ, exitZ, 0f, ceil);
            c.Ceiling(-hw - T, hw + T, DoorZ, exitZ + T, ceil);
            c.ExitTunnel(new Vector3(sortie.x, top, exitZ), 0f, -hw - T - sortie.x, hw + T - sortie.x, -top, ceil - top + T);
            c.CeilingLamp(new Vector3(0f, ceil, (DoorZ + exitZ) / 2f));
            mc.Sortie.localPosition = new Vector3(sortie.x, top, exitZ);
            mc.Sortie.localRotation = Quaternion.identity;

            PrefabUtility.SaveAsPrefabAsset(contents, path);
            Debug.Log($"[Campagne] {path} fermé : salle {2f * hw:0.#} m de large, sortie à {top:0.#} m, plafond {ceil:0.#} m.");
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void LoadMaterials()
    {
        shellMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Tunnel.mat");
        climbMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Mur.mat");
        floorMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Sol.mat");
        ledgeMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Rebord.mat");
        flagMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "M_Map_Drapeau.mat");
        barMat = AssetDatabase.LoadAssetAtPath<Material>(HoldMatPath);
    }

    // ------------------------------------------------------------------
    //  Shared room layouts
    // ------------------------------------------------------------------

    /// <summary>
    /// Standard climbing room: entry door, floor up to the climbing block, side walls, ceiling, a solid block whose
    /// front face (z = <paramref name="wallZ"/>) is the climbing wall and whose top is the exit gallery, then the exit tunnel.
    /// </summary>
    private static void ClimbRoom(Chunk c, float hw, float wallZ, float top, float exitZ, float ceil, float doorW = 3f, float doorH = 3f)
    {
        c.Floor(-hw, hw, DoorZ, wallZ, 0f);
        c.DoorWall(hw, ceil, doorW, doorH);
        c.SideWalls(hw, DoorZ, exitZ, 0f, ceil);
        c.Ceiling(-hw - T, hw + T, DoorZ, exitZ + T, ceil);
        c.Box("Bloc_Escalade", new Vector3(0f, top / 2f, (wallZ + exitZ) / 2f), new Vector3(2f * hw, top, exitZ - wallZ), climbMat);
        c.ExitTunnel(new Vector3(0f, top, exitZ), 0f, -hw - T, hw + T, 0f, ceil - top + T);
    }

    /// <summary>Flat room (door, floor, walls, ceiling) with the exit tunnel in the far wall.</summary>
    private static void FlatRoom(Chunk c, float hw, float exitZ, float ceil, float doorW = 3f, float doorH = 3f)
    {
        c.Floor(-hw, hw, DoorZ, exitZ, 0f);
        c.DoorWall(hw, ceil, doorW, doorH);
        c.SideWalls(hw, DoorZ, exitZ, 0f, ceil);
        c.Ceiling(-hw - T, hw + T, DoorZ, exitZ + T, ceil);
        c.ExitTunnel(new Vector3(0f, 0f, exitZ), 0f, -hw - T, hw + T, 0f, ceil + T);
    }

    // ------------------------------------------------------------------
    //  Start, finish and rest chunks
    // ------------------------------------------------------------------

    /// <summary>Spawn hall: 10 x 9 m room around the spawn point, exit in the front wall.</summary>
    private static void BuildStart()
    {
        var c = new Chunk("Chunk_Depart", MapChunk.ChunkType.Depart, 1, 5, 1f, 1);
        const float hw = 5f, back = -4f, exitZ = 5f, ceil = 5f;
        c.Floor(-hw, hw, back, exitZ, 0f);
        c.Box("Mur_Fond", new Vector3(0f, ceil / 2f, back - T / 2f), new Vector3(2f * hw + 2f * T, ceil, T), shellMat);
        c.SideWalls(hw, back, exitZ, 0f, ceil);
        c.Ceiling(-hw - T, hw + T, back - T, exitZ + T, ceil);
        c.ExitTunnel(new Vector3(0f, 0f, exitZ), 0f, -hw - T, hw + T, 0f, ceil + T);
        c.CeilingLamp(new Vector3(0f, ceil, 0.5f));
        c.Prefab("Lanterne_Sol", new Vector3(-4f, 0f, 4f), 0f);
        c.Prefab("Lanterne_Sol", new Vector3(4f, 0f, 4f), 0f);
        c.Sortie(new Vector3(0f, 0f, exitZ), 0f);
        c.Save();
    }

    /// <summary>Finish room: checkpoint and flag, closed at the far end (no exit).</summary>
    private static void BuildFinish()
    {
        var c = new Chunk("Chunk_Arrivee", MapChunk.ChunkType.Arrivee, 1, 5, 1f, 8);
        const float hw = 4f, endZ = 9f, ceil = 5f;
        c.Floor(-hw, hw, DoorZ, endZ, 0f);
        c.DoorWall(hw, ceil, 3f, 3f);
        c.SideWalls(hw, DoorZ, endZ, 0f, ceil);
        c.Box("Mur_Fond", new Vector3(0f, ceil / 2f, endZ + T / 2f), new Vector3(2f * hw + 2f * T, ceil, T), shellMat);
        c.Ceiling(-hw - T, hw + T, DoorZ, endZ + T, ceil);
        c.Checkpoint(new Vector3(0f, 0f, 5f));
        c.Box("Mat", new Vector3(0f, 1.5f, 7.5f), new Vector3(0.1f, 3f, 0.1f), climbMat);
        c.Box("Drapeau", new Vector3(0.5f, 2.6f, 7.5f), new Vector3(1f, 0.6f, 0.05f), flagMat);
        c.CeilingLamp(new Vector3(0f, ceil, 5f));
        c.Prefab("Lanterne_Sol", new Vector3(-3f, 0f, 8f), 0f);
        c.Prefab("Lanterne_Sol", new Vector3(3f, 0f, 8f), 0f);
        c.Save();
    }

    /// <summary>Small rest room: checkpoint plus piton and double-jump pickups.</summary>
    private static void BuildRest()
    {
        var c = new Chunk("Chunk_Repos", MapChunk.ChunkType.Repos, 1, 5, 1f, 7);
        const float hw = 4f, exitZ = 7f, ceil = 4.5f;
        FlatRoom(c, hw, exitZ, ceil);
        c.Checkpoint(new Vector3(0f, 0f, 4.2f));
        c.Pickup("Piton", new Vector3(-2.5f, 0.6f, 4.2f), 2);
        c.Pickup("DoubleSaut", new Vector3(2.5f, 0.6f, 4.2f), 1);
        c.CeilingLamp(new Vector3(0f, ceil, 4.2f));
        c.Sortie(new Vector3(0f, 0f, exitZ), 0f);
        c.Save();
    }

    /// <summary>Larger indoor rest room: checkpoint, two pickups and lanterns.</summary>
    private static void BuildRestRoom()
    {
        var c = new Chunk("Chunk_Salle_Repos_Interieure", MapChunk.ChunkType.Repos, 1, 5, 1f, 404);
        const float hw = 5f, exitZ = 9f, ceil = 5f;
        FlatRoom(c, hw, exitZ, ceil);
        c.Checkpoint(new Vector3(0f, 0f, 5f));
        c.Pickup("Piton", new Vector3(-3.5f, 0.6f, 4f), 2);
        c.Pickup("DoubleSaut", new Vector3(3.5f, 0.6f, 4f), 1);
        c.Prefab("Lanterne_Sol", new Vector3(-4f, 0f, 7.5f), 0f);
        c.Prefab("Lanterne_Sol", new Vector3(4f, 0f, 7.5f), 0f);
        c.CeilingLamp(new Vector3(0f, ceil, 4.5f));
        c.Sortie(new Vector3(0f, 0f, exitZ), 0f);
        c.Save();
    }

    // ------------------------------------------------------------------
    //  Climbing chunks
    // ------------------------------------------------------------------

    /// <summary>Easy 8 m wall with a resting ledge and a short hold-free band (4.7 to 6.2 m) for the bar.</summary>
    private static void BuildEasyWall()
    {
        var c = new Chunk("Chunk_Mur_Facile", MapChunk.ChunkType.Normal, 1, 2, 1f, 2);
        const float hw = 4.5f, wallZ = 5f, top = 8f, exitZ = 8f, ceil = 12f;
        ClimbRoom(c, hw, wallZ, top, exitZ, ceil);
        // Short hold-free band above the ledge: a first, easy use of the bar (or a piton).
        c.Holds(-2.5f, 2.5f, 0.9f, top - 0.3f, wallZ, 0.65f, 0.5f, 4.7f, 6.2f);
        c.Pickup("DoubleSaut", new Vector3(-3.5f, 0.6f, 2.8f), 1);
        c.Pickup("Piton", new Vector3(3.5f, 0.6f, 2.8f), 2);
        c.Ledge(new Vector3(-2.2f, 4f, wallZ - 0.3f), 2f);
        c.CeilingLamp(new Vector3(0f, ceil, 3.5f));
        c.WallLamp(new Vector3(hw, top + 0.2f, 6.5f), 90f);
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>10 m wall with a wide, wandering path and two ledges.</summary>
    private static void BuildZigzagWall()
    {
        var c = new Chunk("Chunk_Mur_Zigzag", MapChunk.ChunkType.Normal, 2, 4, 1f, 3);
        const float hw = 4.5f, wallZ = 5f, top = 10f, exitZ = 8f, ceil = 14f;
        ClimbRoom(c, hw, wallZ, top, exitZ, ceil);
        // Hold-free band above the first ledge: throw the bar (or use a piton) to get past it.
        c.Holds(-3f, 3f, 0.9f, top - 0.3f, wallZ, 0.8f, 1.1f, 4.4f, 6.3f);
        c.Pickup("DoubleSaut", new Vector3(2.2f, 4.1f, wallZ - 0.3f), 1);
        c.Pickup("Piton", new Vector3(-3.5f, 0.6f, 2.8f), 2);
        c.Ledge(new Vector3(2.2f, 3.5f, wallZ - 0.3f), 2f);
        c.Ledge(new Vector3(-2.2f, 7f, wallZ - 0.3f), 2f);
        c.Monsters(new Vector3(-hw, 0f, DoorZ), new Vector3(hw, top + 1f, wallZ), ("Insecte", new Vector3(0f, 6f, 3f), 1f));
        c.CeilingLamp(new Vector3(-2f, ceil, 3.5f));
        c.WallLamp(new Vector3(-hw, 5f, 3.5f), -90f);
        c.WallLamp(new Vector3(hw, top + 0.2f, 6.5f), 90f);
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>10 m wall with a hold-free band (3.8 to 6.6 m): cross it with a piton, the bar or a double jump.</summary>
    private static void BuildGapWall()
    {
        var c = new Chunk("Chunk_Mur_Trou", MapChunk.ChunkType.Normal, 3, 5, 1f, 6);
        const float hw = 4.5f, wallZ = 5f, top = 10f, exitZ = 8f, ceil = 14f;
        ClimbRoom(c, hw, wallZ, top, exitZ, ceil);
        c.Holds(-2.5f, 2.5f, 0.9f, top - 0.3f, wallZ, 0.85f, 0.8f, 3.8f, 6.6f);
        c.Pickup("DoubleSaut", new Vector3(-3f, 0.6f, 3f), 1);
        c.Ledge(new Vector3(0f, 3.4f, wallZ - 0.3f), 2f);
        c.Pickup("Piton", new Vector3(2f, 0.6f, 3f), 3);
        c.Monsters(new Vector3(-hw, 0f, DoorZ), new Vector3(hw, top + 1f, wallZ), ("Insecte", new Vector3(0f, 7f, 3f), 1f));
        c.CeilingLamp(new Vector3(0f, ceil, 3.5f));
        c.WallLamp(new Vector3(-hw, 6f, 4f), -90f);
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>6 m wall whose gallery turns: the exit tunnel leaves through the side wall (side = +1 right, -1 left).</summary>
    private static void BuildTurn(int side)
    {
        string n = side > 0 ? "Chunk_Virage_Droite" : "Chunk_Virage_Gauche";
        var c = new Chunk(n, MapChunk.ChunkType.Normal, 1, 5, 0.6f, 4 + side);
        const float hw = 4f, wallZ = 4.5f, top = 6f, backZ = 10f, exitZ = 7.25f, ceil = 10f;

        c.Floor(-hw, hw, DoorZ, wallZ, 0f);
        c.DoorWall(hw, ceil, 3f, 3f);
        // Plain wall on the opposite side; the turn side is closed by the exit end wall.
        c.Box("Mur_Cote", new Vector3(-side * (hw + T / 2f), ceil / 2f, (DoorZ + backZ) / 2f), new Vector3(T, ceil, backZ - DoorZ), shellMat);
        c.Box("Mur_Fond", new Vector3(0f, ceil / 2f, backZ + T / 2f), new Vector3(2f * hw + 2f * T, ceil, T), shellMat);
        c.Ceiling(-hw - T, hw + T, DoorZ, backZ + T, ceil);
        c.Box("Bloc_Escalade", new Vector3(0f, top / 2f, (wallZ + backZ) / 2f), new Vector3(2f * hw, top, backZ - wallZ), climbMat);
        // Hold-free band (2.6 to 4.1 m): throw the bar from the floor to bridge it.
        c.Holds(-2.5f, 2.5f, 0.9f, top - 0.3f, wallZ, 0.75f, 0.6f, 2.6f, 4.1f);
        c.Pickup("Piton", new Vector3(-side * 2.5f, top + 0.6f, 8.5f), 2);

        // Exit frame: local +X runs along world -Z (right turn) or +Z (left turn).
        float zMin = DoorZ, zMax = backZ + T;
        float exMin = side > 0 ? exitZ - zMax : zMin - exitZ;
        float exMax = side > 0 ? exitZ - zMin : zMax - exitZ;
        Vector3 exit = new Vector3(side * hw, top, exitZ);
        c.ExitTunnel(exit, side * 90f, exMin, exMax, -top, ceil - top + T);

        c.CeilingLamp(new Vector3(0f, ceil, 3f));
        c.WallLamp(new Vector3(-side * hw, top + 0.2f, 7.25f), -side * 90f);
        c.Sortie(exit, side * 90f);
        c.Save();
    }

    /// <summary>Door into a 12 m wide, 13 m high hall; a 9 m climbing wall leads to the exit gallery.</summary>
    private static void BuildHighHall()
    {
        var c = new Chunk("Chunk_Salle_Haute", MapChunk.ChunkType.Normal, 1, 3, 1f, 101);
        const float hw = 6f, wallZ = 11f, top = 9f, exitZ = 13.5f, ceil = 13f;
        ClimbRoom(c, hw, wallZ, top, exitZ, ceil);
        // Hold-free band above the ledge: bar or piton needed.
        c.Holds(-4.5f, 4.5f, 0.9f, top - 0.3f, wallZ, 0.8f, 0.9f, 5.2f, 7.0f);
        c.Pickup("Piton", new Vector3(-5f, 0.6f, 4f), 2);
        c.Pickup("DoubleSaut", new Vector3(5f, 0.6f, 4f), 1);
        c.Ledge(new Vector3(-3f, 4.5f, wallZ - 0.3f), 2.4f);
        // One insect (the single tentacle monster lives in Chunk_Grande_Paroi).
        c.Monsters(new Vector3(-hw, 0f, DoorZ), new Vector3(hw, top + 1f, wallZ),
                   ("Insecte", new Vector3(2f, 6f, 6f), 1f));
        c.CeilingLamp(new Vector3(-3f, ceil, 5f));
        c.CeilingLamp(new Vector3(3f, ceil, 8f));
        c.WallLamp(new Vector3(-hw, top + 0.2f, 12.25f), -90f);
        c.WallLamp(new Vector3(hw, 3f, 4f), 90f);
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>The one narrow passage of the campaign: a short low corridor (2.5 x 2.6 m) opening into a large, tall shaft.</summary>
    private static void BuildCorridorShaft()
    {
        var c = new Chunk("Chunk_Couloir_Puits", MapChunk.ChunkType.Normal, 2, 5, 1f, 202);
        const float cw = 1.25f, corrEnd = 6.5f, low = 2.6f;
        const float hw = 5f, wallZ = 11f, top = 8f, exitZ = 13.5f, ceil = 12.5f;

        // Corridor (its door wall is wide and tall enough to seal the previous chunk's tunnel).
        c.Floor(-cw, cw, DoorZ, corrEnd, 0f);
        c.DoorWall(hw, PassageHeight + 0.6f, 2f, 2.4f);
        c.SideWalls(cw, DoorZ, corrEnd, 0f, low);
        c.Ceiling(-cw - T, cw + T, DoorZ, corrEnd, low);
        c.WallLamp(new Vector3(cw, 0.2f, 4f), 90f);

        // Shaft: the corridor opens in the middle of its back wall.
        c.Floor(-hw, hw, corrEnd, wallZ, 0f);
        c.Box("Mur_Puits_G", new Vector3(-(hw + T + cw) / 2f, ceil / 2f, corrEnd + T / 2f), new Vector3(hw + T - cw, ceil, T), shellMat);
        c.Box("Mur_Puits_D", new Vector3((hw + T + cw) / 2f, ceil / 2f, corrEnd + T / 2f), new Vector3(hw + T - cw, ceil, T), shellMat);
        c.Box("Linteau_Puits", new Vector3(0f, (low + ceil) / 2f, corrEnd + T / 2f), new Vector3(2f * cw, ceil - low, T), shellMat);
        c.SideWalls(hw, corrEnd, exitZ, 0f, ceil);
        c.Ceiling(-hw - T, hw + T, corrEnd, exitZ + T, ceil);
        c.Box("Bloc_Escalade", new Vector3(0f, top / 2f, (wallZ + exitZ) / 2f), new Vector3(2f * hw, top, exitZ - wallZ), climbMat);
        c.ExitTunnel(new Vector3(0f, top, exitZ), 0f, -hw - T, hw + T, 0f, ceil - top + T);

        // Hold-free band above the ledge: bar or piton needed.
        c.Holds(-3f, 3f, 0.9f, top - 0.3f, wallZ, 0.85f, 0.9f, 4.8f, 6.6f);
        c.Pickup("DoubleSaut", new Vector3(4f, 0.6f, 9f), 1);
        c.Ledge(new Vector3(2f, 4f, wallZ - 0.3f), 2f);
        // Shaft only (the narrow corridor stays monster-free).
        c.Monsters(new Vector3(-hw, 0f, corrEnd + T), new Vector3(hw, top + 1f, wallZ), ("Insecte", new Vector3(0f, 5f, 8.5f), 1f));
        c.CeilingLamp(new Vector3(0f, ceil, 9f));
        c.WallLamp(new Vector3(-hw, top + 0.2f, 12.25f), -90f);
        c.WallLamp(new Vector3(hw, 2f, 8.5f), 90f);
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>16 m wide, 17 m high atrium: two stepped walls with a mezzanine (and a piton) in between.</summary>
    private static void BuildAtrium()
    {
        var c = new Chunk("Chunk_Atrium", MapChunk.ChunkType.Normal, 3, 5, 0.8f, 303);
        const float hw = 8f, wall1Z = 7f, mezz = 6f, wall2Z = 12f, top = 13f, exitZ = 17.5f, ceil = 17f;

        c.Floor(-hw, hw, DoorZ, wall1Z, 0f);
        c.DoorWall(hw, ceil, 3f, 3f);
        c.SideWalls(hw, DoorZ, exitZ, 0f, ceil);
        c.Ceiling(-hw - T, hw + T, DoorZ, exitZ + T, ceil);

        c.Box("Gradin_1", new Vector3(0f, mezz / 2f, (wall1Z + wall2Z) / 2f), new Vector3(2f * hw, mezz, wall2Z - wall1Z), climbMat);
        c.Holds(-5f, 5f, 0.9f, mezz - 0.3f, wall1Z, 0.75f, 0.8f);
        c.Box("Gradin_2", new Vector3(0f, top / 2f, (wall2Z + exitZ) / 2f), new Vector3(2f * hw, top, exitZ - wall2Z), climbMat);
        // Tier 2: sparser holds and a hold-free band above the ledge (bar or piton).
        c.Holds(-5f, 5f, mezz + 0.9f, top - 0.3f, wall2Z, 0.95f, 1.1f, 9.8f, 11.7f);
        c.Ledge(new Vector3(4f, mezz + 3.5f, wall2Z - 0.3f), 2f);
        c.ExitTunnel(new Vector3(0f, top, exitZ), 0f, -hw - T, hw + T, 0f, ceil - top + T);

        c.Pickup("Piton", new Vector3(-5f, mezz + 0.6f, 9.5f), 2);
        c.Pickup("DoubleSaut", new Vector3(5f, mezz + 0.6f, 9.5f), 1);
        // Upper tier only: one insect.
        c.Monsters(new Vector3(-hw, mezz, wall1Z), new Vector3(hw, top + 1f, wall2Z),
                   ("Insecte", new Vector3(-2f, mezz + 4f, 9.5f), 1f));
        c.CeilingLamp(new Vector3(-4f, ceil, 5f));
        c.CeilingLamp(new Vector3(4f, ceil, 10f));
        c.WallLamp(new Vector3(-hw, mezz + 0.2f, 9.5f), -90f);
        c.WallLamp(new Vector3(hw, top + 0.4f, 16f), 90f);
        c.Sortie(new Vector3(0f, top, exitZ), 0f);
        c.Save();
    }

    /// <summary>
    /// Vertical tube (5 m wide, octagonal) crossed by horizontal bars, side to side, spiralling upwards:
    /// the player climbs the bars to a landing at the top and leaves through the back wall.
    /// </summary>
    private static void BuildBarTube() => BuildBarTube("Chunk_Tube_Barres", 2, 5, 505, 10f, 0.75f, -1f, -1f);

    /// <summary>
    /// Octagonal tube climbed on cross bars (a quarter turn per bar). <paramref name="top"/> = landing height,
    /// <paramref name="spacing"/> = vertical distance between bars; bars between <paramref name="gapFrom"/> and
    /// <paramref name="gapTo"/> are left out (cross that band with the thrown bar or a piton).
    /// </summary>
    private static void BuildBarTube(string chunkName, int dMin, int dMax, int seed, float top, float spacing, float gapFrom, float gapTo)
    {
        var c = new Chunk(chunkName, MapChunk.ChunkType.Normal, dMin, dMax, 1f, seed);
        const float h = 2.5f;                 // inner half-size of the tube
        float height = top + PassageHeight + 0.5f;
        const float chamfer = 0.6f;           // corner cut (keeps the flat back face wider than the exit passage)
        float cz = DoorZ + T + h;             // tube centre (z)
        float backZ = cz + h;                 // inner face of the back wall

        c.Floor(-h, h, DoorZ, backZ, 0f);
        c.DoorWall(h, height, 2.4f, 3f);
        c.SideWalls(h, DoorZ, backZ, 0f, height);
        c.Box("Mur_Fond", new Vector3(0f, top / 2f, backZ + T / 2f), new Vector3(2f * h + 2f * T, top, T), shellMat);
        c.Ceiling(-h - T, h + T, DoorZ, backZ + T, height);

        // Corner cuts (45 degrees): inner face on the line |x| + |z - cz| = 2h - chamfer.
        float dist = (2f * h - chamfer) / Mathf.Sqrt(2f);
        foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                Vector3 diag = new Vector3(sx, 0f, sz).normalized;
                var g = c.Box("Pan_Coupe", new Vector3(0f, height / 2f, cz) + diag * (dist + T / 2f),
                              new Vector3(chamfer * Mathf.Sqrt(2f), height, T), shellMat);
                g.transform.localRotation = Quaternion.LookRotation(diag);
            }

        // Bars: one every `spacing` m, rotating a quarter turn each time (front, right, back, left of the centre).
        const float offset = 0.75f;
        int k = 0;
        for (float y = 1.2f; y < top - 0.4f; y += spacing, k++)
        {
            if (y > gapFrom && y < gapTo) continue; // bar-free band
            switch (k % 4)
            {
                case 0: c.Bar(new Vector3(0f, y, cz - offset), true, 2f * h + 0.3f, barMat); break;
                case 1: c.Bar(new Vector3(offset, y, cz), false, 2f * h + 0.3f, barMat); break;
                case 2: c.Bar(new Vector3(0f, y, cz + offset), true, 2f * h + 0.3f, barMat); break;
                default: c.Bar(new Vector3(-offset, y, cz), false, 2f * h + 0.3f, barMat); break;
            }
        }

        // Landing against the back wall, then the exit tunnel through it.
        c.Box("Palier", new Vector3(0f, top - 0.15f, (cz + 1f + backZ) / 2f), new Vector3(2f * h, 0.3f, backZ - cz - 1f), ledgeMat);
        c.ExitTunnel(new Vector3(0f, top, backZ), 0f, -h - T, h + T, 0f, height - top + T);

        for (int i = 0; i * 3.5f < top - 1f; i++)
        {
            int s = i % 2 == 0 ? -1 : 1;
            c.WallLamp(new Vector3(s * h, i * 3.5f, cz), s * 90f);
        }
        c.CeilingLamp(new Vector3(0f, height, cz));
        c.Sortie(new Vector3(0f, top, backZ), 0f);
        c.Save();
    }

    // ------------------------------------------------------------------
    //  Builder
    // ------------------------------------------------------------------

    /// <summary>Builds one chunk in memory, then saves it as a prefab.</summary>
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

        /// <summary>Wraps an EXISTING chunk root (e.g. opened with <c>PrefabUtility.LoadPrefabContents</c>) to add parts to it.</summary>
        public Chunk(GameObject existingRoot)
        {
            root = existingRoot;
            chunk = existingRoot.GetComponent<MapChunk>();
            name = existingRoot.name;
            rng = new System.Random(name.GetHashCode());
        }

        /// <summary>Cube primitive with the given local centre, size and material (parented to the chunk root by default).</summary>
        public GameObject Box(string n, Vector3 center, Vector3 size, Material mat, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = n;
            g.transform.SetParent(parent != null ? parent : root.transform, false);
            g.transform.localPosition = center;
            g.transform.localScale = size;
            if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        /// <summary>Floor slab whose top surface is at <paramref name="y"/>.</summary>
        public void Floor(float x0, float x1, float z0, float z1, float y) =>
            Box("Sol", new Vector3((x0 + x1) / 2f, y - T / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, T, z1 - z0), floorMat);

        /// <summary>Ceiling slab whose bottom surface is at <paramref name="y"/>.</summary>
        public void Ceiling(float x0, float x1, float z0, float z1, float y) =>
            Box("Plafond", new Vector3((x0 + x1) / 2f, y + T / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, T, z1 - z0), shellMat);

        /// <summary>Left and right walls (inner faces at x = ±halfWidth) from z0 to z1.</summary>
        public void SideWalls(float halfWidth, float z0, float z1, float y0, float y1)
        {
            foreach (int s in new[] { -1, 1 })
                Box(s < 0 ? "Mur_G" : "Mur_D", new Vector3(s * (halfWidth + T / 2f), (y0 + y1) / 2f, (z0 + z1) / 2f),
                    new Vector3(T, y1 - y0, z1 - z0), shellMat);
        }

        /// <summary>Entrance wall at z = 1.5 (covering the side-wall corners) with a centred door opening.</summary>
        public void DoorWall(float halfWidth, float height, float doorWidth, float doorHeight)
        {
            float outer = halfWidth + T;
            float side = outer - doorWidth / 2f;
            float z = DoorZ + T / 2f;
            Box("Porte_G", new Vector3(-(outer + doorWidth / 2f) / 2f, height / 2f, z), new Vector3(side, height, T), shellMat);
            Box("Porte_D", new Vector3((outer + doorWidth / 2f) / 2f, height / 2f, z), new Vector3(side, height, T), shellMat);
            Box("Linteau", new Vector3(0f, (doorHeight + height) / 2f, z), new Vector3(doorWidth, height - doorHeight, T), shellMat);
        }

        /// <summary>
        /// End wall with the standard passage, plus the exit tunnel (floor, walls, ceiling), built in the exit's frame.
        /// The end wall covers local x in [<paramref name="xMin"/>, <paramref name="xMax"/>] and local y in
        /// [<paramref name="yMin"/>, <paramref name="yMax"/>] (relative to the exit floor).
        /// </summary>
        public void ExitTunnel(Vector3 exitPos, float yaw, float xMin, float xMax, float yMin, float yMax)
        {
            var t = new GameObject("Sortie_Tunnel").transform;
            t.SetParent(root.transform, false);
            t.localPosition = exitPos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float w = PassageWidth / 2f, ht = PassageHeight, len = TunnelLength;

            // End wall around the opening (z in [0, T]).
            Box("Fin_G", new Vector3((xMin - w) / 2f, (yMin + yMax) / 2f, T / 2f), new Vector3(-w - xMin, yMax - yMin, T), shellMat, t);
            Box("Fin_D", new Vector3((xMax + w) / 2f, (yMin + yMax) / 2f, T / 2f), new Vector3(xMax - w, yMax - yMin, T), shellMat, t);
            Box("Fin_Haut", new Vector3(0f, (ht + yMax) / 2f, T / 2f), new Vector3(2f * w, yMax - ht, T), shellMat, t);
            if (yMin < -0.01f)
                Box("Fin_Bas", new Vector3(0f, yMin / 2f, T / 2f), new Vector3(2f * w, -yMin, T), shellMat, t);

            // Tunnel (from the end wall to the next chunk).
            Box("Tunnel_Sol", new Vector3(0f, -T / 2f, len / 2f), new Vector3(2f * w + 2f * T, T, len), floorMat, t);
            Box("Tunnel_G", new Vector3(-w - T / 2f, ht / 2f, (T + len) / 2f), new Vector3(T, ht, len - T), shellMat, t);
            Box("Tunnel_D", new Vector3(w + T / 2f, ht / 2f, (T + len) / 2f), new Vector3(T, ht, len - T), shellMat, t);
            Box("Tunnel_Plafond", new Vector3(0f, ht + T / 2f, (T + len) / 2f), new Vector3(2f * w + 2f * T, T, len - T), shellMat, t);
        }

        /// <summary>
        /// Hold path on a wall facing -Z (front face at <paramref name="faceZ"/>): one hold every <paramref name="step"/> metres,
        /// alternating left/right of a line that drifts by up to <paramref name="wander"/> per step.
        /// Holds between <paramref name="gapFrom"/> and <paramref name="gapTo"/> are skipped.
        /// </summary>
        public void Holds(float xMin, float xMax, float yFrom, float yTo, float faceZ, float step, float wander,
                          float gapFrom = -1f, float gapTo = -1f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoldPrefabPath);
            if (prefab == null) return;
            var parent = new GameObject("Prises").transform;
            parent.SetParent(root.transform, false);
            float x = (xMin + xMax) / 2f;
            int side = 0;
            for (float y = yFrom; y < yTo; y += step)
            {
                // The line keeps drifting inside the gap so the layout above it stays consistent.
                x = Mathf.Clamp(x + R(-wander, wander), xMin + 0.5f, xMax - 0.5f);
                side ^= 1;
                if (y > gapFrom && y < gapTo) continue;
                var h = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                h.transform.localPosition = new Vector3(x + (side == 0 ? -0.4f : 0.4f), y + R(-0.08f, 0.08f), faceZ - 0.08f);
            }
        }

        /// <summary>
        /// Horizontal climbable bar (cylinder, trigger collider, <see cref="ClimbHold"/> without random look)
        /// along X (<paramref name="alongX"/>) or Z. The hand anchors wherever it grabs the bar.
        /// </summary>
        public void Bar(Vector3 center, bool alongX, float length, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = "Barre";
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = center;
            g.transform.localRotation = alongX ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
            g.transform.localScale = new Vector3(0.07f, length / 2f, 0.07f);
            g.GetComponent<Collider>().isTrigger = true;
            if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
            var so = new SerializedObject(g.AddComponent<ClimbHold>());
            so.FindProperty("randomLook").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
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

        /// <summary>MapKit checkpoint at a floor position.</summary>
        public void Checkpoint(Vector3 floorPos) => Prefab("Checkpoint", floorPos, 0f);

        /// <summary>World pickup for the item prefab "Item_<paramref name="itemName"/>".</summary>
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

        /// <summary>
        /// Monsters for this room: a <see cref="MonsterZone"/> trigger box (monsters stay in it and only hunt while the
        /// player is inside) plus one spawner per monster. Insects respawn 25 s after being killed; tentacle monsters do not.
        /// </summary>
        /// <param name="zoneMin">Zone box minimum corner (chunk local).</param>
        /// <param name="zoneMax">Zone box maximum corner (chunk local).</param>
        /// <param name="spawns">Each spawn: monster ("Insecte" = flying, "Tentacule"), local position, chance (0..1).</param>
        public void Monsters(Vector3 zoneMin, Vector3 zoneMax, params (string kind, Vector3 pos, float chance)[] spawns)
        {
            var zone = new GameObject("Zone_Monstres");
            zone.transform.SetParent(root.transform, false);
            zone.transform.localPosition = (zoneMin + zoneMax) / 2f;
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = zoneMax - zoneMin;
            zone.AddComponent<MonsterZone>();

            foreach (var (kind, pos, chance) in spawns)
            {
                string path = MonsterFolder + (kind == "Tentacule" ? "TentacleMonster" : "FlyingMonster") + ".prefab";
                var monster = AssetDatabase.LoadAssetAtPath<Monster>(path);
                if (monster == null) { Debug.LogWarning("Monstre introuvable : " + path); continue; }
                var g = new GameObject("Monstre_" + kind);
                g.transform.SetParent(zone.transform.parent, false);
                g.transform.localPosition = pos;
                var so = new SerializedObject(g.AddComponent<MonsterSpawner>());
                so.FindProperty("monsterPrefab").objectReferenceValue = monster;
                so.FindProperty("count").intValue = 1;
                so.FindProperty("radius").floatValue = 0.3f;        // stays clear of the walls
                // Insects come back 25 s after being killed (keeps rooms lively); tentacle monsters are gone for good.
                so.FindProperty("respawnDelay").floatValue = kind == "Tentacule" ? -1f : InsectRespawnDelay;
                so.FindProperty("spawnChance").floatValue = chance;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>Exit point ("Sortie") where the next chunk is attached.</summary>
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

        /// <summary>Saves the chunk as a prefab (default: chunks folder, named after the chunk) and destroys the temporary object.</summary>
        public GameObject Save(string path = null)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path ?? CampaignEditorTools.ChunksFolder + "/" + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        /// <summary>Seeded random value in [min, max] (same chunk seed = same layout).</summary>
        public float Rand(float min, float max) => R(min, max);

        private Transform extraHolds; // parent of the holds placed one by one with HoldAt

        /// <summary>
        /// One hold at a local position just in front of a wall face; the hold turns its back to the nearest wall by
        /// itself at runtime (random look), so the same call works on any wall orientation.
        /// </summary>
        public void HoldAt(Vector3 pos)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoldPrefabPath);
            if (prefab == null) return;
            if (extraHolds == null)
            {
                extraHolds = new GameObject("Prises").transform;
                extraHolds.SetParent(root.transform, false);
            }
            var h = (GameObject)PrefabUtility.InstantiatePrefab(prefab, extraHolds);
            h.transform.localPosition = pos;
        }
    }
}
