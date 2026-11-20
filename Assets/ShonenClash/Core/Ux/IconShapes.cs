using System;

namespace ShonenClash.Core.Ux
{
    /// <summary>Pictogrammes des boutons de combat.</summary>
    public enum ActionIcon
    {
        /// <summary>Poing (attaque).</summary>
        Fist,
        /// <summary>Éclair (dash).</summary>
        Bolt,
        /// <summary>Bouclier (garde).</summary>
        Shield,
        /// <summary>Étoile à quatre branches du Noyau (ultime).</summary>
        Star,
        /// <summary>Boule d'énergie et sa traînée (technique de type projectile).</summary>
        Projectile,
        /// <summary>Onde concentrique (technique de zone).</summary>
        Zone,
        /// <summary>Double chevron (technique de ruée).</summary>
        Rush,
    }

    /// <summary>
    /// Pictogrammes dessinés par code (aucune image importée, comme les autres sprites du jeu) : chaque forme est une
    /// fonction de couverture en coordonnées normalisées (x vers la droite, y vers le haut, de -1 à 1), tramée avec
    /// suréchantillonnage. C# pur : le HUD n'a plus qu'à copier le masque dans une texture, et les tests vérifient les formes.
    /// </summary>
    public static class IconShapes
    {
        public static readonly int Count = Enum.GetValues(typeof(ActionIcon)).Length;

        /// <summary>Pictogramme d'une technique selon son type.</summary>
        public static ActionIcon ForTechnique(TechniqueKind kind)
        {
            switch (kind)
            {
                case TechniqueKind.Zone: return ActionIcon.Zone;
                case TechniqueKind.Rush: return ActionIcon.Rush;
                default: return ActionIcon.Projectile;
            }
        }

        /// <summary>
        /// Masque alpha (0 à 255) de <paramref name="size"/> × <paramref name="size"/> pixels, ligne 0 en bas (convention
        /// des textures Unity). Suréchantillonné 4 × 4 ; une marge transparente d'un pixel entoure toujours la forme.
        /// </summary>
        public static byte[] Rasterize(ActionIcon icon, int size)
        {
            if (size < 8) throw new ArgumentOutOfRangeException(nameof(size));
            const int ss = 4;
            var mask = new byte[size * size];
            float half = size * 0.5f;
            float scale = 1f / (half - 2f);   // la forme tient dans [-1, 1], à deux pixels du bord
            for (int y = 1; y < size - 1; y++)
            {
                for (int x = 1; x < size - 1; x++)
                {
                    float sum = 0f;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float nx = (x + (sx + 0.5f) / ss - half) * scale;
                            float ny = (y + (sy + 0.5f) / ss - half) * scale;
                            sum += Coverage(icon, nx, ny);
                        }
                    float a = sum / (ss * ss);
                    mask[y * size + x] = (byte)(a <= 0f ? 0 : a >= 1f ? 255 : (int)(a * 255f + 0.5f));
                }
            }
            return mask;
        }

        /// <summary>Couverture d'un point (0 = dehors, 1 = plein ; valeurs intermédiaires = aplat plus léger à l'intérieur d'un contour).</summary>
        public static float Coverage(ActionIcon icon, float x, float y)
        {
            if (x < -1f || x > 1f || y < -1f || y > 1f) return 0f;
            switch (icon)
            {
                case ActionIcon.Fist: return Fist(x, y);
                case ActionIcon.Bolt: return Bolt(x, y);
                case ActionIcon.Shield: return Shield(x, y);
                case ActionIcon.Star: return Star(x, y);
                case ActionIcon.Projectile: return Projectile(x, y);
                case ActionIcon.Zone: return Zone(x, y);
                case ActionIcon.Rush: return Rush(x, y);
                default: return 0f;
            }
        }

        // ------------------------------------------------------------------ formes

        /// <summary>
        /// Poing fermé vu de face : quatre phalanges courtes et arrondies séparées par de fines rainures, bloc de la main
        /// dessous, pouce replié en travers et détaché par une rainure.
        /// </summary>
        static float Fist(float x, float y)
        {
            const float tx0 = -0.46f, ty0 = -0.20f, tx1 = 0.42f, ty1 = -0.10f;
            if (Capsule(x, y, tx0, ty0, tx1, ty1, 0.19f)) return 1f;                 // pouce
            bool knuckles = false;
            for (int i = 0; i < 4; i++)
            {
                float cx = -0.51f + i * 0.34f;
                float top = i == 1 || i == 2 ? 0.66f : 0.57f;                       // majeur et annulaire un peu plus hauts
                if (Capsule(x, y, cx, 0.05f, cx, top - 0.14f, 0.14f)) knuckles = true;
            }
            bool block = RoundBox(x, y, 0f, -0.32f, 0.66f, 0.50f, 0.22f);
            if (!knuckles && !block) return 0f;
            float thumbAxis = ty0 + (ty1 - ty0) * ((x - tx0) / (tx1 - tx0));         // hauteur de l'axe du pouce à cet x
            bool aroundThumb = Capsule(x, y, tx0, ty0, tx1, ty1, 0.26f);
            if (aroundThumb && (y > thumbAxis || x > 0.12f)) return 0f;              // rainure au-dessus du pouce et autour de son bout
            if (y > thumbAxis)
            {
                // Rainures entre les doigts, jusqu'au pouce.
                for (int i = 0; i < 3; i++) if (Math.Abs(x - (-0.34f + i * 0.34f)) < 0.032f) return 0f;
            }
            return 1f;
        }

        static readonly float[] BoltX = { 0.22f, -0.52f, -0.06f, -0.28f, 0.52f, 0.04f, 0.42f };
        static readonly float[] BoltY = { 0.92f, -0.02f, -0.02f, -0.92f, 0.16f, 0.16f, 0.92f };

        /// <summary>Éclair : un zigzag plein, pointe en bas.</summary>
        static float Bolt(float x, float y) => InPolygon(x, y, BoltX, BoltY) ? 1f : 0f;

        /// <summary>Bouclier : écu à sommet plat et pointe en bas ; contour plein, intérieur en aplat léger, bande centrale.</summary>
        static float Shield(float x, float y)
        {
            float d = ShieldInset(x, y);
            if (d < 0f) return 0f;
            if (d < 0.15f) return 1f;                           // contour
            if (Math.Abs(x) < 0.07f && y < 0.56f) return 1f;    // bande verticale
            return 0.38f;
        }

        /// <summary>Distance approchée au bord de l'écu (positive à l'intérieur).</summary>
        static float ShieldInset(float x, float y)
        {
            const float top = 0.80f, width = 0.70f, shoulder = 0.05f, tip = -0.90f;
            if (y > top || y < tip) return -1f;
            float w = y >= shoulder ? width : width * (float)Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow((shoulder - y) / (shoulder - tip), 2.0)));
            float side = w - Math.Abs(x);
            return Math.Min(side, top - y);
        }

        /// <summary>Étoile à quatre branches du Noyau : <c>|x|^p + |y|^p ≤ 1</c> (même courbe que l'icône du jeu).</summary>
        static float Star(float x, float y)
        {
            const double p = 0.55;
            return Math.Pow(Math.Abs(x), p) + Math.Pow(Math.Abs(y), p) <= 1.0 ? 1f : 0f;
        }

        /// <summary>Projectile : boule à droite, trois traits de vitesse qui s'effilent vers la gauche.</summary>
        static float Projectile(float x, float y)
        {
            float bx = x - 0.40f;
            if (bx * bx + y * y <= 0.46f * 0.46f) return 1f;
            for (int i = -1; i <= 1; i++)
            {
                float cy = i * 0.34f;
                float start = i == 0 ? -0.92f : -0.66f;
                float end = i == 0 ? -0.16f : 0.02f;
                if (x < start || x > end) continue;
                float k = (x - start) / (end - start);          // 0 = queue, 1 = près de la boule
                if (Math.Abs(y - cy) <= 0.03f + 0.07f * k) return 1f;
            }
            return 0f;
        }

        /// <summary>Zone : noyau plein et deux ondes concentriques, la plus grande plus légère.</summary>
        static float Zone(float x, float y)
        {
            float r = (float)Math.Sqrt(x * x + y * y);
            if (r <= 0.24f) return 1f;
            if (r >= 0.46f && r <= 0.60f) return 1f;
            if (r >= 0.82f && r <= 0.94f) return 0.6f;
            return 0f;
        }

        /// <summary>Ruée : deux chevrons pleins pointant vers la droite.</summary>
        static float Rush(float x, float y)
        {
            return Chevron(x + 0.36f, y) || Chevron(x - 0.36f, y) ? 1f : 0f;
        }

        /// <summary>Chevron « > » centré : bras d'épaisseur constante, hauteur totale 1,6.</summary>
        static bool Chevron(float x, float y)
        {
            float ay = Math.Abs(y);
            if (ay > 0.80f) return false;
            float edge = 0.30f - ay * 0.62f;        // bord droit du bras à cette hauteur
            return x <= edge && x >= edge - 0.34f;
        }

        // ------------------------------------------------------------------ primitives

        static bool Capsule(float x, float y, float ax, float ay, float bx, float by, float radius)
        {
            float dx = bx - ax, dy = by - ay;
            float len2 = dx * dx + dy * dy;
            float t = len2 > 0f ? ((x - ax) * dx + (y - ay) * dy) / len2 : 0f;
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            float px = ax + dx * t - x, py = ay + dy * t - y;
            return px * px + py * py <= radius * radius;
        }

        static bool RoundBox(float x, float y, float cx, float cy, float halfW, float halfH, float radius)
        {
            float qx = Math.Abs(x - cx) - (halfW - radius), qy = Math.Abs(y - cy) - (halfH - radius);
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            float outside = (float)Math.Sqrt(ox * ox + oy * oy);
            float inside = Math.Min(Math.Max(qx, qy), 0f);
            return outside + inside <= radius;
        }

        static bool InPolygon(float x, float y, float[] px, float[] py)
        {
            bool inside = false;
            for (int i = 0, j = px.Length - 1; i < px.Length; j = i++)
            {
                if ((py[i] > y) != (py[j] > y) && x < (px[j] - px[i]) * (y - py[i]) / (py[j] - py[i]) + px[i]) inside = !inside;
            }
            return inside;
        }
    }
}
