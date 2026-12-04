using UnityEngine;

namespace ShonenClash.Game.Art
{
    /// <summary>Motifs de sol générés par code (aucune texture importée).</summary>
    public enum GroundPattern
    {
        /// <summary>Dalles carrées avec joints (pierre claire, Cité des Cloches).</summary>
        Tiles,
        /// <summary>Dalles sombres aux joints lumineux (noyau).</summary>
        Crystal,
        /// <summary>Sable rippé (désert).</summary>
        Sand,
        /// <summary>Herbe tachetée (forêt).</summary>
        Grass,
        /// <summary>Pierre brute aux fissures (cellules de Worley).</summary>
        Stone,
        /// <summary>Planches de bois (pont de navire).</summary>
        Planks,
        /// <summary>Eau à vaguelettes (mer du navire), à faire défiler.</summary>
        Water
    }

    /// <summary>
    /// Générateur de textures tuilables (bruit de valeur, cellules de Worley), déterministe : même graine, même image.
    /// Une texture 256 x 256 se génère en quelques dizaines de ms ; à créer au chargement de l'arène, pas en plein combat.
    /// </summary>
    public static class ProceduralTextures
    {
        /// <summary>
        /// Crée une texture tuilable. <paramref name="a"/> est la teinte de base, <paramref name="b"/> la teinte secondaire
        /// (variation, joints lumineux, écume…). <paramref name="size"/> doit rester raisonnable (128 à 256).
        /// </summary>
        public static Texture2D Create(GroundPattern pattern, Color a, Color b, int size = 256, int seed = 1)
        {
            size = Mathf.Clamp(size, 16, 1024);
            var pixels = new Color32[size * size];
            uint s = unchecked((uint)(seed * 2654435761L));
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    Color c;
                    switch (pattern)
                    {
                        case GroundPattern.Tiles: c = Tiles(u, v, a, b, s, false); break;
                        case GroundPattern.Crystal: c = Tiles(u, v, a, b, s, true); break;
                        case GroundPattern.Sand: c = Sand(u, v, a, b, s); break;
                        case GroundPattern.Grass: c = Grass(u, v, x, y, a, b, s); break;
                        case GroundPattern.Stone: c = Stone(u, v, a, b, s); break;
                        case GroundPattern.Planks: c = Planks(u, v, a, b, s); break;
                        default: c = Water(u, v, a, b, s); break;
                    }
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "Proc_" + pattern,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 2
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        // ------------------------------------------------------------------ Bruits tuilables

        static uint Hash(int x, int y, uint seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + seed * 2246822519u + 3266489917u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        static float Rand(int x, int y, uint seed) { return (Hash(x, y, seed) & 0xFFFFFF) / 16777216f; }

        /// <summary>Équivalent GLSL de smoothstep(e0, e1, x) (e0 peut être supérieur à e1 pour inverser).</summary>
        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static int Wrap(int i, int period) { int m = i % period; return m < 0 ? m + period : m; }

        /// <summary>Bruit de valeur lissé, périodique : (x, y) en unités de cellules, `period` cellules par tuile.</summary>
        static float Noise(float x, float y, int period, uint seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = Wrap(x0, period), xb = Wrap(x0 + 1, period);
            int ya = Wrap(y0, period), yb = Wrap(y0 + 1, period);
            float n00 = Rand(xa, ya, seed), n10 = Rand(xb, ya, seed);
            float n01 = Rand(xa, yb, seed), n11 = Rand(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, fx), Mathf.Lerp(n01, n11, fx), fy);
        }

        /// <summary>Bruit fractal tuilable (u, v dans [0,1)), `freq` cellules par tuile à la première octave.</summary>
        static float Fbm(float u, float v, int freq, int octaves, uint seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Noise(u * freq, v * freq, freq, seed + (uint)o * 101u);
                norm += amp;
                amp *= 0.5f;
                freq *= 2;
            }
            return sum / norm;
        }

        /// <summary>Cellules de Worley tuilables : renvoie (F1, F2) et l'identifiant aléatoire de la cellule la plus proche.</summary>
        static void Worley(float u, float v, int cells, uint seed, out float f1, out float f2, out float id)
        {
            float px = u * cells, py = v * cells;
            int cx = Mathf.FloorToInt(px), cy = Mathf.FloorToInt(py);
            f1 = 9f; f2 = 9f; id = 0f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int gx = cx + i, gy = cy + j;
                    int wx = Wrap(gx, cells), wy = Wrap(gy, cells);
                    float fx = gx + Rand(wx, wy, seed);
                    float fy = gy + Rand(wx, wy, seed + 17u);
                    float dx = fx - px, dy = fy - py;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < f1) { f2 = f1; f1 = d; id = Rand(wx, wy, seed + 53u); }
                    else if (d < f2) f2 = d;
                }
        }

        // ------------------------------------------------------------------ Motifs

        static Color Tiles(float u, float v, Color a, Color b, uint seed, bool glowingGrout)
        {
            const int N = 4;
            float tu = u * N, tv = v * N;
            int ix = Mathf.FloorToInt(tu), iy = Mathf.FloorToInt(tv);
            float lu = tu - ix, lv = tv - iy;
            float edge = Mathf.Min(Mathf.Min(lu, 1f - lu), Mathf.Min(lv, 1f - lv));
            float rnd = Rand(ix, iy, seed);
            Color tile = Color.Lerp(a, b, rnd * (glowingGrout ? 0.25f : 0.45f));
            float speck = Fbm(u, v, 32, 3, seed + 7u);
            tile *= 0.94f + 0.12f * speck;
            // Biseau léger : arête haute / gauche plus claire, basse / droite plus sombre.
            float bevel = Mathf.Clamp01((0.12f - edge) / 0.12f);
            float lit = (lu < 0.5f ? 1f : -1f) * 0.5f + (lv > 0.5f ? 1f : -1f) * 0.5f;
            tile *= 1f + bevel * lit * 0.06f;
            float grout = Smooth(0.045f, 0.03f, edge);
            Color groutColor = glowingGrout ? Color.Lerp(b, Color.white, 0.25f) : a * 0.45f;
            return Color.Lerp(tile, groutColor, grout);
        }

        static Color Sand(float u, float v, Color a, Color b, uint seed)
        {
            float n = Fbm(u, v, 4, 4, seed);
            float warp = Fbm(u, v, 6, 3, seed + 3u);
            // 8 ondulations par tuile, déformées par le bruit (entier => tuilable).
            float ripple = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (8f * u + 6f * v + 2.2f * warp));
            Color c = Color.Lerp(a, b, n * 0.8f);
            c *= 0.93f + 0.1f * ripple;
            float grain = Rand(Mathf.FloorToInt(u * 256f), Mathf.FloorToInt(v * 256f), seed + 9u);
            c *= 0.96f + 0.08f * grain;
            return c;
        }

        static Color Grass(float u, float v, int px, int py, Color a, Color b, uint seed)
        {
            float n = Fbm(u, v, 8, 4, seed);
            Color c = Color.Lerp(a, b, Mathf.Clamp01((n - 0.25f) * 1.6f));
            float fine = Fbm(u, v, 48, 2, seed + 5u);
            float tuft = Mathf.Clamp01((fine - 0.62f) * 6f);
            c = Color.Lerp(c, b * 1.15f, tuft * 0.5f);
            float dark = Mathf.Clamp01((0.32f - n) * 3f);
            c = Color.Lerp(c, a * 0.7f, dark * 0.5f);
            float speck = Rand(px, py, seed + 11u);
            return c * (0.94f + 0.12f * speck);
        }

        static Color Stone(float u, float v, Color a, Color b, uint seed)
        {
            Worley(u, v, 6, seed, out float f1, out float f2, out float id);
            Color slab = Color.Lerp(a, b, id * 0.7f);
            float n = Fbm(u, v, 16, 3, seed + 2u);
            slab *= 0.9f + 0.2f * n;
            float edge = f2 - f1;
            float crack = Smooth(0.09f, 0.03f, edge);
            return Color.Lerp(slab, a * 0.35f, crack);
        }

        static Color Planks(float u, float v, Color a, Color b, uint seed)
        {
            const int P = 6; // planches par tuile
            float pv = v * P;
            int j = Mathf.FloorToInt(pv);
            float lv = pv - j;
            // Deux planches bout à bout par tuile, avec un joint décalé par rangée.
            float off = Rand(j, 0, seed);
            float su = u * 2f + off;
            int seg = Mathf.FloorToInt(su);
            float lu = su - seg;
            float shade = Rand(j, Wrap(seg, 2), seed + 4u);
            Color c = Color.Lerp(a, b, shade * 0.75f);
            // Veinage : bruit très étiré le long de la planche (fréquence entière => tuilable).
            float grain = Noise(u * 3f, v * P * 10f, 3, seed + 6u);
            float grain2 = Noise(u * 6f, v * P * 22f, 6, seed + 8u);
            c *= 0.88f + 0.16f * (grain * 0.6f + grain2 * 0.4f);
            float gap = Mathf.Max(Smooth(0.06f, 0.02f, lv), Smooth(0.94f, 0.98f, lv));
            float joint = Smooth(0.02f, 0.006f, lu) + Smooth(0.98f, 0.994f, lu);
            return Color.Lerp(c, a * 0.35f, Mathf.Clamp01(Mathf.Max(gap, joint)));
        }

        static Color Water(float u, float v, Color a, Color b, uint seed)
        {
            float warp = Fbm(u, v, 4, 3, seed);
            float w1 = Mathf.Sin(2f * Mathf.PI * (3f * u + 2f * v + 1.6f * warp));
            float w2 = Mathf.Sin(2f * Mathf.PI * (-2f * u + 5f * v + 2.1f * warp));
            float w = 0.5f + 0.25f * w1 + 0.25f * w2;
            Color c = Color.Lerp(a, b, w);
            float foam = Mathf.Clamp01((w - 0.82f) * 7f);
            return Color.Lerp(c, Color.white, foam * 0.55f);
        }
    }
}
