using System;

namespace ShonenClash.Game.Theme
{
    /// <summary>
    /// Encrage d'une image rendue (RGBA 8 bits, ligne du bas en premier comme Unity) en planche de manga : le fond
    /// d'incrustation devient transparent, la silhouette reçoit un contour d'encre, les arêtes fortes deviennent des traits, les
    /// ombres un aplat, les demi-teintes une trame à 45°, les lumières du papier. Deux couleurs seulement en sortie :
    /// <see cref="MangaPalette.Ink"/> et <see cref="MangaPalette.Paper"/>. C# pur, testé hors Unity (<c>MangaInkerTests</c>).
    /// </summary>
    public static class MangaInker
    {
        /// <summary>Taille d'une cellule de trame (px).</summary>
        public const int ToneCell = 7;
        /// <summary>Épaisseur du contour extérieur (px).</summary>
        public const int OutlinePx = 3;

        /// <summary>Encre <paramref name="rgba"/> (largeur × hauteur × 4 octets) ; <paramref name="key"/> = couleur du fond à retirer.</summary>
        public static byte[] Ink(byte[] rgba, int width, int height, Rgb key)
        {
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            if (width <= 0 || height <= 0 || rgba.Length != width * height * 4) throw new ArgumentException("taille d'image incohérente");
            int n = width * height;
            var mask = new bool[n];
            var lum = new float[n];
            float lo = 1f, hi = 0f;
            var hist = new int[256];
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                int r = rgba[i * 4], g = rgba[i * 4 + 1], b = rgba[i * 4 + 2];
                bool bg = Math.Abs(r - key.R) + Math.Abs(g - key.G) + Math.Abs(b - key.B) < 120 || (key.G > 200 && g > r + 70 && g > b + 70);
                mask[i] = !bg;
                if (bg) continue;
                float l = (0.299f * r + 0.587f * g + 0.114f * b) / 255f;
                lum[i] = l;
                hist[(int)(l * 255f)]++;
                count++;
            }
            // Étirement du contraste entre les centiles 4 et 96 de la silhouette.
            if (count > 0)
            {
                int acc = 0;
                lo = 0f; hi = 1f;
                bool loSet = false;
                for (int v = 0; v < 256; v++)
                {
                    acc += hist[v];
                    if (!loSet && acc >= count * 0.04f) { lo = v / 255f; loSet = true; }
                    if (acc >= count * 0.96f) { hi = v / 255f; break; }
                }
                if (hi - lo < 0.05f) { lo = 0f; hi = 1f; }
            }

            bool[] grown = Dilate(mask, width, height, OutlinePx, true);     // silhouette élargie (contour extérieur)
            bool[] border = Dilate(mask, width, height, 1, false);           // pixels proches du fond (bord intérieur)
            var outRgba = new byte[n * 4];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    bool ink;
                    bool opaque = mask[i];
                    if (!mask[i])
                    {
                        // Contour extérieur : pixel de fond à moins de OutlinePx d'un pixel de la silhouette.
                        ink = grown[i];
                        opaque = ink;
                    }
                    else if (border[i]) ink = true;   // bord intérieur
                    else
                    {
                        float t = Clamp01((lum[i] - lo) / (hi - lo));
                        float edge = Sobel(lum, mask, width, height, x, y);
                        if (edge > 0.55f) ink = true;
                        else if (t < 0.20f) ink = true;
                        else if (t < 0.45f) ink = Dot(x, y, 0.40f);
                        else if (t < 0.68f) ink = Dot(x, y, 0.22f);
                        else ink = false;
                    }
                    Rgb c = ink ? MangaPalette.Ink : MangaPalette.Paper;
                    outRgba[i * 4] = c.R; outRgba[i * 4 + 1] = c.G; outRgba[i * 4 + 2] = c.B;
                    outRgba[i * 4 + 3] = opaque ? (byte)255 : (byte)0;
                }
            return outRgba;
        }

        /// <summary>
        /// Vrai là où un pixel de valeur <paramref name="want"/> se trouve dans le carré de rayon <paramref name="radius"/>
        /// (deux passes séparables, hors image = fond).
        /// </summary>
        static bool[] Dilate(bool[] mask, int w, int h, int radius, bool want)
        {
            var rows = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool hit = false;
                    for (int dx = -radius; dx <= radius && !hit; dx++)
                    {
                        int xx = x + dx;
                        hit = xx < 0 || xx >= w ? !want : mask[y * w + xx] == want;
                    }
                    rows[y * w + x] = hit;
                }
            var result = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool hit = false;
                    for (int dy = -radius; dy <= radius && !hit; dy++)
                    {
                        int yy = y + dy;
                        hit = yy < 0 || yy >= h ? !want : rows[yy * w + x];
                    }
                    result[y * w + x] = hit;
                }
            return result;
        }

        static float Sobel(float[] lum, bool[] mask, int w, int h, int x, int y)
        {
            if (x < 1 || y < 1 || x >= w - 1 || y >= h - 1) return 0f;
            float L(int xx, int yy) { int j = yy * w + xx; return mask[j] ? lum[j] : lum[y * w + x]; }
            float gx = -L(x - 1, y - 1) - 2f * L(x - 1, y) - L(x - 1, y + 1) + L(x + 1, y - 1) + 2f * L(x + 1, y) + L(x + 1, y + 1);
            float gy = -L(x - 1, y - 1) - 2f * L(x, y - 1) - L(x + 1, y - 1) + L(x - 1, y + 1) + 2f * L(x, y + 1) + L(x + 1, y + 1);
            return (float)Math.Sqrt(gx * gx + gy * gy);
        }

        /// <summary>Point de trame à 45° : vrai si (x, y) tombe dans le point de rayon <paramref name="radius"/> (fraction de cellule).</summary>
        /// <summary>
        /// Boîte englobante des pixels opaques (coordonnées de l'image, lignes dans l'ordre des données) : sert à placer la
        /// silhouette encrée dans sa case. Faux si l'image est entièrement transparente.
        /// </summary>
        public static bool OpaqueBounds(byte[] rgba, int width, int height, out int xMin, out int yMin, out int xMax, out int yMax)
        {
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            if (width <= 0 || height <= 0 || rgba.Length != width * height * 4) throw new ArgumentException("taille incohérente");
            xMin = width; yMin = height; xMax = -1; yMax = -1;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (rgba[(y * width + x) * 4 + 3] == 0) continue;
                    if (x < xMin) xMin = x;
                    if (x > xMax) xMax = x;
                    if (y < yMin) yMin = y;
                    if (y > yMax) yMax = y;
                }
            return xMax >= 0;
        }

        public static bool Dot(int x, int y, float radius)
        {
            const float k = 0.70710678f;
            float u = (x + y) * k / ToneCell, v = (x - y) * k / ToneCell;
            float fu = u - (float)Math.Floor(u) - 0.5f, fv = v - (float)Math.Floor(v) - 0.5f;
            return fu * fu + fv * fv < radius * radius;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
