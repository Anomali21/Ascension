using UnityEngine;

/// <summary>
/// FABRIQUE LES TEXTURES DES EFFETS PAR CODE (pas besoin d'images au départ).
///
/// Convention (lue par le shader Climbing/DamageOverlay) :
///   R = luminosité, G = ordre d'apparition (0 = d'abord, 1 = en dernier), A = transparence.
///
/// Les formes sont dessinées avec des "distances" : pour chaque pixel on calcule à quelle distance
/// il est d'une forme (doigt = segment épais, paume = cercle). Distance 0 = dedans.
/// </summary>
public static class DamageTextures
{
    // ------------------------------------------------------------------
    //  Mains noires qui entrent par les bords
    // ------------------------------------------------------------------

    public static Texture2D Hands(int width, int height, int seed)
    {
        var rng = new System.Random(seed);
        float aspect = (float)width / height; // pour que les doigts ne soient pas étirés

        // Chaque main : point d'entrée sur un bord (uv) + direction vers le centre + taille.
        var hands = new[]
        {
            NewHand(0f, 0.30f, 15f, 1.00f, rng),   // bord gauche, en bas
            NewHand(0f, 0.75f, -20f, 0.85f, rng),  // bord gauche, en haut
            NewHand(1f, 0.35f, 170f, 0.95f, rng),  // bord droit, en bas
            NewHand(1f, 0.80f, 200f, 0.80f, rng),  // bord droit, en haut
            NewHand(0.25f, 0f, 75f, 0.90f, rng),   // bas, à gauche
            NewHand(0.78f, 0f, 105f, 0.85f, rng),  // bas, à droite
        };

        var px = new Color[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            var p = new Vector2((x + 0.5f) / width * aspect, (y + 0.5f) / height);
            float bestAlpha = 0f, order = 1f;
            foreach (Hand h in hands)
            {
                float d = h.Distance(p, aspect);
                float a = 1f - Smooth(0f, 0.012f, d);
                if (a > bestAlpha)
                {
                    bestAlpha = a;
                    // Ordre d'apparition = distance au bord le long de la main : le bout des doigts arrive en dernier.
                    order = Mathf.Clamp01(Vector2.Dot(p - h.edge, h.dir) / h.length);
                }
            }
            // Un léger voile sombre près des bords, même entre les mains.
            float edge = Mathf.Min(Mathf.Min(p.x, aspect - p.x) / aspect, Mathf.Min(p.y, 1f - p.y));
            float veil = (1f - Smooth(0f, 0.12f, edge)) * 0.55f;
            if (veil > bestAlpha) { bestAlpha = veil; order = Mathf.Clamp01(edge / 0.12f) * 0.3f; }

            px[y * width + x] = new Color(0.15f + 0.1f * (1f - bestAlpha), order, 0f, bestAlpha);
        }
        return Make(px, width, height, "Mains (générées)");
    }

    private class Hand
    {
        public Vector2 edge, dir, palm;
        public float length, palmRadius;
        public Vector2[] fingerStart, fingerEnd, fingerMid;
        public float[] fingerWidth;

        public float Distance(Vector2 p, float aspect)
        {
            float d = (p - palm).magnitude - palmRadius;
            for (int i = 0; i < fingerStart.Length; i++)
            {
                // Doigt en 2 segments (phalanges), un peu courbé, qui s'affine vers la griffe.
                d = Mathf.Min(d, Capsule(p, fingerStart[i], fingerMid[i], fingerWidth[i]));
                d = Mathf.Min(d, Capsule(p, fingerMid[i], fingerEnd[i], fingerWidth[i] * 0.55f));
            }
            return d;
        }
    }

    private static Hand NewHand(float u, float v, float angleDeg, float size, System.Random rng)
    {
        float aspect = 16f / 9f;
        var h = new Hand();
        h.edge = new Vector2(u * aspect, v);
        float a = angleDeg * Mathf.Deg2Rad;
        h.dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 side = new Vector2(-h.dir.y, h.dir.x);

        h.palmRadius = 0.1f * size;
        h.palm = h.edge + h.dir * (0.09f * size);       // la paume dépasse un peu du bord
        int fingers = 5;
        h.fingerStart = new Vector2[fingers]; h.fingerMid = new Vector2[fingers];
        h.fingerEnd = new Vector2[fingers]; h.fingerWidth = new float[fingers];
        h.length = 0f;
        for (int i = 0; i < fingers; i++)
        {
            bool thumb = i == 0;
            float spread = Mathf.Lerp(-1.1f, 0.45f, i / (fingers - 1f)) + (float)(rng.NextDouble() - 0.5) * 0.15f;
            Vector2 fdir = (h.dir * Mathf.Cos(spread) + side * Mathf.Sin(spread)).normalized;
            float len = (thumb ? 0.12f : 0.2f + (float)rng.NextDouble() * 0.09f) * size; // longs doigts maigres
            Vector2 start = h.palm + fdir * h.palmRadius * 0.7f;
            // Courbure : le milieu du doigt est décalé sur le côté.
            float bend = ((float)rng.NextDouble() - 0.5f) * 0.25f;
            Vector2 bentDir = (fdir + side * bend).normalized;
            h.fingerStart[i] = start;
            h.fingerMid[i] = start + fdir * len * 0.55f;
            h.fingerEnd[i] = h.fingerMid[i] + bentDir * len * 0.45f;
            h.fingerWidth[i] = (thumb ? 0.026f : 0.019f) * size;
            h.length = Mathf.Max(h.length, Vector2.Dot(h.fingerEnd[i] - h.edge, h.dir));
        }
        return h;
    }

    // ------------------------------------------------------------------
    //  Sang qui coule du haut
    // ------------------------------------------------------------------

    public static Texture2D Blood(int width, int height, int seed)
    {
        var rng = new System.Random(seed);
        int drips = 9;
        var x0 = new float[drips]; var len = new float[drips]; var w = new float[drips]; var wob = new float[drips];
        for (int i = 0; i < drips; i++)
        {
            // Plus de coulures sur les côtés qu'au centre (on garde la vue dégagée).
            float r = (float)rng.NextDouble();
            x0[i] = r < 0.5f ? r * 0.6f : 1f - (r - 0.5f) * 0.6f;
            len[i] = 0.25f + (float)rng.NextDouble() * 0.6f;
            w[i] = 0.003f + (float)rng.NextDouble() * 0.006f;
            wob[i] = (float)rng.NextDouble() * 10f;
        }
        // Taches le long du bord du haut.
        int blobs = 14;
        var bx = new float[blobs]; var br = new float[blobs];
        for (int i = 0; i < blobs; i++) { bx[i] = (float)rng.NextDouble(); br[i] = 0.02f + (float)rng.NextDouble() * 0.05f; }

        var px = new Color[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float u = (x + 0.5f) / width, v = (y + 0.5f) / height * 1.08f; // un peu plus bas : le haut est rogné par la marge
            float down = 1f - v; // 0 en haut de l'écran
            float d = 1f;
            float shade = 1f;
            for (int i = 0; i < drips; i++)
            {
                if (down > len[i] + 0.04f) continue;
                float t = Mathf.Clamp01(down / len[i]);
                float cx = x0[i] + Mathf.Sin(down * 25f + wob[i]) * 0.004f;   // petite ondulation
                float width_i = w[i] * Mathf.Lerp(1.3f, 0.6f, t);              // plus fin en bas
                float dd = Mathf.Abs(u - cx) - width_i;
                if (down > len[i]) dd = Mathf.Max(dd, down - len[i]);
                // Grosse goutte au bout de la coulure.
                float drop = new Vector2(u - cx, (down - len[i]) * 0.7f).magnitude - w[i] * 1.8f;
                dd = Mathf.Min(dd, drop);
                if (dd < d) { d = dd; shade = 0.75f + 0.25f * (1f - Mathf.Abs(u - cx) / (width_i + 0.0001f)); }
            }
            for (int i = 0; i < blobs; i++)
            {
                float dd = new Vector2(u - bx[i], down * 1.5f).magnitude - br[i];
                if (dd < d) { d = dd; shade = 0.8f; }
            }
            float a = 1f - Smooth(0f, 0.006f, d);
            // Ordre d'apparition = de haut en bas : le sang "coule".
            px[y * width + x] = new Color(Mathf.Clamp01(shade), Mathf.Clamp01(down / 0.9f), 0f, a);
        }
        return Make(px, width, height, "Sang (généré)");
    }

    // ------------------------------------------------------------------
    //  Vignette (bords sombres / rouges)
    // ------------------------------------------------------------------

    public static Texture2D Vignette(int size)
    {
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 p = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f) * 2f;
            float a = Smooth(0.45f, 1.25f, p.magnitude);
            px[y * size + x] = new Color(1f, 1f - a, 0f, a);
        }
        return Make(px, size, size, "Vignette (générée)");
    }

    // ------------------------------------------------------------------

    /// <summary>
    /// Transition douce de 0 (x &lt;= edge0) à 1 (x &gt;= edge1), comme "smoothstep" dans les shaders.
    /// Attention : Mathf.SmoothStep de Unity fait autre chose (il interpole ENTRE deux valeurs) !
    /// </summary>
    private static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(ba.sqrMagnitude, 1e-6f));
        return (pa - ba * h).magnitude - r;
    }

    private static Texture2D Make(Color[] px, int w, int h, string name)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true) // "linear" : G garde sa valeur exacte
        {
            name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }
}
