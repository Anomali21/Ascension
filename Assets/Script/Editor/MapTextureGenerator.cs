using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Procedural wall and floor textures (menu Ascension > Generate the wall and floor textures).
/// </summary>
/// <remarks>
/// <para>Computes (no external image needed) two seamlessly tiling 512 x 512 textures, each with its normal map:</para>
/// <list type="bullet">
/// <item>Tex_Roche: cracked rock, applied to M_Map_Mur and M_Map_Tunnel.</item>
/// <item>Tex_Dalles: stone slabs, applied to M_Map_Sol.</item>
/// </list>
/// <para>The PNGs are written to Assets/Asset/Climbing/Map/Textures/ and can be replaced with custom images.
/// On-screen size is controlled by the material's tiling (0.4 = one repetition every 2.5 m), which works because
/// WorldUV rewrites cube UVs in metres when the game starts.</para>
/// </remarks>
public static class MapTextureGenerator
{
    private const string MatFolder = "Assets/Asset/Climbing/Map/";
    private const string TexFolder = MatFolder + "Textures/";
    private const int Size = 512;

    /// <summary>Generates both texture sets (albedo + normal map), imports them and assigns them to the map materials.</summary>
    [MenuItem("Ascension/Generate the wall and floor textures")]
    public static void Generate()
    {
        if (!AssetDatabase.IsValidFolder(TexFolder.TrimEnd('/')))
            AssetDatabase.CreateFolder(MatFolder.TrimEnd('/'), "Textures");

        float[] rockH = RockHeight(out Color[] rockC);
        WriteTexture("Tex_Roche", rockC, rockH, 6f);
        float[] slabH = SlabHeight(out Color[] slabC);
        WriteTexture("Tex_Dalles", slabC, slabH, 5f);
        AssetDatabase.Refresh();

        var rock = Load("Tex_Roche"); var rockN = Load("Tex_Roche_Normal");
        var slab = Load("Tex_Dalles"); var slabN = Load("Tex_Dalles_Normal");
        Apply("M_Map_Mur", rock, rockN, new Color(0.95f, 0.93f, 0.92f), 0.4f, 0.15f);
        Apply("M_Map_Tunnel", rock, rockN, new Color(0.85f, 0.8f, 0.76f), 0.4f, 0.15f);
        Apply("M_Map_Sol", slab, slabN, Color.white, 0.5f, 0.25f);
        AssetDatabase.SaveAssets();
        Debug.Log("[Textures] Wall and floor textures generated.");
    }

    // ------------------------------------------------------------------
    //  Rock: fractal noise + cracks (Worley cells)
    // ------------------------------------------------------------------

    // Returns the rock height field (0..1) and fills the matching albedo colours.
    // Cracks follow domain-warped Worley cell borders; height and colour are darkened along them.
    private static float[] RockHeight(out Color[] col)
    {
        var h = new float[Size * Size];
        col = new Color[Size * Size];
        var dark = new Color(0.2f, 0.19f, 0.18f);
        var light = new Color(0.5f, 0.47f, 0.43f);
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float u = (float)x / Size, v = (float)y / Size;
            float n = Mathf.Clamp01((Fbm(u, v, 2, 7, 1) - 0.5f) * 1.8f + 0.5f);
            float cracks = Worley(u + (Fbm(u, v, 4, 3, 31) - 0.5f) * 0.08f, v + (Fbm(u, v, 4, 3, 37) - 0.5f) * 0.08f, 5, 11, out float cellRand);
            float crackMask = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cracks / 0.03f));
            float speck = Fbm(u, v, 64, 2, 5);
            float height = n * 0.7f + cellRand * 0.15f;
            height *= Mathf.Lerp(0.55f, 1f, crackMask);
            h[y * Size + x] = height;

            Color c = Color.Lerp(dark, light, Mathf.Clamp01(n * 1.1f - 0.05f + (cellRand - 0.5f) * 0.25f));
            c *= Mathf.Lerp(0.5f, 1f, crackMask) * Mathf.Lerp(0.85f, 1.1f, speck);
            c.a = 1f;
            col[y * Size + x] = c;
        }
        return h;
    }

    // ------------------------------------------------------------------
    //  Slabs: 4 staggered rows of slabs with dark grout joints
    // ------------------------------------------------------------------

    // Returns the slab height field (bevelled stones, grout at 0) and fills the matching albedo colours.
    private static float[] SlabHeight(out Color[] col)
    {
        var h = new float[Size * Size];
        col = new Color[Size * Size];
        const int rows = 4, cols = 4;
        var baseCol = new Color(0.34f, 0.32f, 0.3f);
        var grout = new Color(0.08f, 0.075f, 0.07f);
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float u = (float)x / Size, v = (float)y / Size;
            // Slightly irregular joints (small noise-based domain warp).
            float wu = u + (Fbm(u, v, 8, 3, 9) - 0.5f) * 0.012f;
            float wv = v + (Fbm(u, v, 8, 3, 13) - 0.5f) * 0.012f;
            float fy = wv * rows;
            int row = Mathf.FloorToInt(fy);
            float fx = wu * cols + (row % 2) * 0.5f;
            int colIdx = Mathf.FloorToInt(fx);
            float lx = fx - colIdx, ly = fy - row;
            float edge = Mathf.Min(Mathf.Min(lx, 1f - lx) / cols, Mathf.Min(ly, 1f - ly) / rows); // Distance to the nearest joint (in UV units).
            // Per-stone random value; indices are wrapped so stones cut by the texture border match across the seam.
            float stoneRand = Hash(((colIdx % cols) + cols) % cols, ((row % rows) + rows) % rows, 3);

            float n = Fbm(u, v, 6, 5, 21);
            float bevel = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - 0.004f) / 0.012f));
            h[y * Size + x] = bevel * (0.6f + n * 0.3f + stoneRand * 0.1f);

            Color stone = baseCol * Mathf.Lerp(0.75f, 1.2f, stoneRand) * Mathf.Lerp(0.8f, 1.15f, n);
            stone.r *= Mathf.Lerp(0.95f, 1.05f, Hash(colIdx, row, 7));
            Color c = Color.Lerp(grout, stone, bevel);
            c.a = 1f;
            col[y * Size + x] = c;
        }
        return h;
    }

    // ------------------------------------------------------------------
    //  Tileable noise functions (integer periods -> no visible seam)
    // ------------------------------------------------------------------

    // Integer hash of a lattice point, returned as a float in [0, 1].
    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }

    // Smoothstep-interpolated value noise on a lattice of `period` cells per UV unit, wrapped so it tiles.
    private static float ValueNoise(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        int W(int a) => ((a % period) + period) % period;
        float a00 = Hash(W(x0), W(y0), seed), a10 = Hash(W(x0 + 1), W(y0), seed);
        float a01 = Hash(W(x0), W(y0 + 1), seed), a11 = Hash(W(x0 + 1), W(y0 + 1), seed);
        return Mathf.Lerp(Mathf.Lerp(a00, a10, fx), Mathf.Lerp(a01, a11, fx), fy);
    }

    // Fractal Brownian motion: sum of value-noise octaves (period doubles, amplitude halves), normalised to [0, 1].
    private static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += ValueNoise(u, v, period << i, seed + i * 17) * amp;
            norm += amp; amp *= 0.5f;
        }
        return sum / norm;
    }

    /// <summary>
    /// Tileable Worley (cellular) noise returning the scaled F2 - F1 distance, which is small near cell borders (= cracks).
    /// </summary>
    /// <param name="u">U coordinate (0..1).</param>
    /// <param name="v">V coordinate (0..1).</param>
    /// <param name="period">Number of cells per UV unit (the pattern repeats with this period).</param>
    /// <param name="seed">Random seed.</param>
    /// <param name="cellRand">Random value of the nearest cell, in [0, 1].</param>
    /// <returns>(F2 - F1) / period * 4.</returns>
    private static float Worley(float u, float v, int period, int seed, out float cellRand)
    {
        float x = u * period, y = v * period;
        int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
        float f1 = 9f, f2 = 9f; cellRand = 0f;
        // Scan the 3x3 neighbouring cells; feature points are hashed from wrapped cell indices so the pattern tiles.
        for (int j = -1; j <= 1; j++)
        for (int i = -1; i <= 1; i++)
        {
            int gx = cx + i, gy = cy + j;
            int wx = ((gx % period) + period) % period, wy = ((gy % period) + period) % period;
            float px = gx + Hash(wx, wy, seed), py = gy + Hash(wx, wy, seed + 1);
            float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
            if (d < f1) { f2 = f1; f1 = d; cellRand = Hash(wx, wy, seed + 2); }
            else if (d < f2) f2 = d;
        }
        return (f2 - f1) / period * 4f;
    }

    // ------------------------------------------------------------------

    // Writes <name>.png (albedo) and <name>_Normal.png (normal map derived from the height field by central differences,
    // with wrap-around sampling so it tiles; `bump` scales the slope), then configures the importers (normal map type,
    // repeat wrap mode, anisotropic filtering).
    private static void WriteTexture(string name, Color[] color, float[] height, float bump)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        tex.SetPixels(color);
        File.WriteAllBytes(TexFolder + name + ".png", tex.EncodeToPNG());

        var normal = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float H(int a, int b) => height[((b + Size) % Size) * Size + ((a + Size) % Size)];
            float dx = (H(x + 1, y) - H(x - 1, y)) * bump;
            float dy = (H(x, y + 1) - H(x, y - 1)) * bump;
            Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
            normal[y * Size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
        }
        tex.SetPixels(normal);
        File.WriteAllBytes(TexFolder + name + "_Normal.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(TexFolder + name + ".png");
        AssetDatabase.ImportAsset(TexFolder + name + "_Normal.png");
        var imp = (TextureImporter)AssetImporter.GetAtPath(TexFolder + name + "_Normal.png");
        imp.textureType = TextureImporterType.NormalMap;
        imp.SaveAndReimport();
        foreach (string p in new[] { name, name + "_Normal" })
        {
            var i = (TextureImporter)AssetImporter.GetAtPath(TexFolder + p + ".png");
            i.wrapMode = TextureWrapMode.Repeat;
            i.anisoLevel = 4;
            i.SaveAndReimport();
        }
    }

    // Loads a generated texture by name from the texture folder.
    private static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + name + ".png");

    // Assigns albedo, tint, normal map, tiling and smoothness to a URP Lit material, creating it if needed.
    private static void Apply(string matName, Texture2D albedo, Texture2D normal, Color tint, float tiling, float smooth)
    {
        string path = MatFolder + matName + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetTexture("_BaseMap", albedo);
        m.SetColor("_BaseColor", tint);
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
    }
}
