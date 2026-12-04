using System;

namespace ShonenClash.Game.Theme
{
    /// <summary>Couleur sRGB 8 bits, sans dépendance au moteur (testée hors Unity).</summary>
    public readonly struct Rgb : IEquatable<Rgb>
    {
        public readonly byte R, G, B;

        public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }

        /// <summary>Lit « #RRGGBB » ou « RRGGBB ».</summary>
        public static Rgb FromHex(string hex)
        {
            if (hex == null) throw new ArgumentNullException(nameof(hex));
            string h = hex.StartsWith("#", StringComparison.Ordinal) ? hex.Substring(1) : hex;
            if (h.Length != 6) throw new FormatException("Couleur attendue au format #RRGGBB : " + hex);
            return new Rgb(Convert.ToByte(h.Substring(0, 2), 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16));
        }

        public string Hex => "#" + R.ToString("X2") + G.ToString("X2") + B.ToString("X2");

        /// <summary>Luminance relative WCAG 2.1 (0 = noir, 1 = blanc).</summary>
        public double Luminance => 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);

        static double Linear(byte c)
        {
            double s = c / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        /// <summary>Mélange linéaire en sRGB (t = 0 : this, t = 1 : other), arrondi à l'octet.</summary>
        public Rgb Mix(Rgb other, double t)
        {
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return new Rgb(Lerp(R, other.R, t), Lerp(G, other.G, t), Lerp(B, other.B, t));
        }

        static byte Lerp(byte a, byte b, double t) => (byte)Math.Round(a + (b - a) * t);

        public bool Equals(Rgb o) => R == o.R && G == o.G && B == o.B;
        public override bool Equals(object obj) => obj is Rgb o && Equals(o);
        public override int GetHashCode() => (R << 16) | (G << 8) | B;
        public override string ToString() => Hex;
    }

    /// <summary>Rôle d'une surface de l'interface : décide de sa couleur et de celle du texte posé dessus.</summary>
    public enum MangaRole
    {
        /// <summary>Papier blanc (cases, boutons ordinaires).</summary>
        Paper,
        /// <summary>Encre (cases dramatiques, bandeaux).</summary>
        Ink,
        /// <summary>Action principale, danger, combattant de gauche.</summary>
        Red,
        /// <summary>Sélection, récompense, combattant de droite.</summary>
        Yellow,
        /// <summary>Trame claire (désactivé, fonds secondaires).</summary>
        Tone,
    }

    /// <summary>
    /// Palette « planche de manga » de Shonen Clash : papier, encre et deux couleurs d'accent, rien d'autre. Les gris sont
    /// des trames (mélange d'encre sur le papier), pas des teintes nouvelles. Chaque combattant n'a qu'une couleur : rouge à
    /// gauche, jaune à droite. Règles de lisibilité (WCAG 2.1) : texte courant à 4,5:1 minimum, gros titres à 3:1.
    /// C# pur (aucune dépendance à Unity) : vérifié par <c>MangaThemeTests</c>.
    /// </summary>
    public static class MangaPalette
    {
        public static readonly Rgb Paper = Rgb.FromHex("#FFFFFF");
        public static readonly Rgb Ink = Rgb.FromHex("#111111");
        public static readonly Rgb Red = Rgb.FromHex("#F23D3D");
        public static readonly Rgb Yellow = Rgb.FromHex("#FFD400");

        /// <summary>Les quatre couleurs de la direction artistique, dans l'ordre papier, encre, rouge, jaune.</summary>
        public static readonly Rgb[] Colors = { Paper, Ink, Red, Yellow };

        /// <summary>Trame très claire (fonds secondaires, papier vieilli) : 8 % d'encre.</summary>
        public static readonly Rgb ToneLight = Tone(0.08);
        /// <summary>Trame moyenne (désactivé, pistes des barres) : 30 % d'encre.</summary>
        public static readonly Rgb ToneMid = Tone(0.30);
        /// <summary>Encre diluée pour le texte secondaire sur papier : 70 % d'encre.</summary>
        public static readonly Rgb InkSoft = Tone(0.70);
        /// <summary>Papier gris pour le texte secondaire sur encre : 25 % d'encre.</summary>
        public static readonly Rgb PaperSoft = Tone(0.25);

        /// <summary>Seuil WCAG du texte courant.</summary>
        public const double BodyContrast = 4.5;
        /// <summary>Seuil WCAG des gros titres (taille de police à partir de <see cref="LargeTextPx"/>).</summary>
        public const double LargeContrast = 3.0;
        /// <summary>Taille (px du canvas 1920×1080) à partir de laquelle un texte compte comme gros titre.</summary>
        public const int LargeTextPx = 48;

        /// <summary>Gris de trame : <paramref name="inkCoverage"/> = part d'encre (0 = papier, 1 = encre).</summary>
        public static Rgb Tone(double inkCoverage) => Paper.Mix(Ink, inkCoverage);

        /// <summary>Rapport de contraste WCAG 2.1 entre deux couleurs (1 à 21).</summary>
        public static double Contrast(Rgb a, Rgb b)
        {
            double la = a.Luminance, lb = b.Luminance;
            double hi = Math.Max(la, lb), lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }

        /// <summary>Couleur d'un rôle de surface.</summary>
        public static Rgb Fill(MangaRole role)
        {
            switch (role)
            {
                case MangaRole.Ink: return Ink;
                case MangaRole.Red: return Red;
                case MangaRole.Yellow: return Yellow;
                case MangaRole.Tone: return ToneLight;
                default: return Paper;
            }
        }

        /// <summary>Texte lisible sur une surface : encre ou papier, celui qui contraste le plus.</summary>
        public static Rgb TextOn(Rgb fill) => Contrast(Ink, fill) >= Contrast(Paper, fill) ? Ink : Paper;

        /// <summary>Texte lisible sur un rôle de surface.</summary>
        public static Rgb TextOn(MangaRole role) => TextOn(Fill(role));

        /// <summary>Texte secondaire (plus discret) sur une surface, toujours au-dessus du seuil du texte courant.</summary>
        public static Rgb SoftTextOn(Rgb fill)
        {
            Rgb soft = TextOn(fill).Equals(Ink) ? InkSoft : PaperSoft;
            // Sur un aplat moyen (le rouge), le gris adouci tomberait sous le seuil : on garde alors l'encre pleine.
            return Contrast(soft, fill) >= BodyContrast ? soft : TextOn(fill);
        }

        /// <summary>Couleur unique d'un combattant selon son côté de l'écran (0 = gauche, 1 = droite).</summary>
        public static Rgb FighterColor(int side) => side == 0 ? Red : Yellow;

        /// <summary>
        /// Rôle le plus proche d'une couleur quelconque (héritée des anciens écrans) : rouges et oranges = action, jaunes et
        /// verts = sélection, très sombres = encre, le reste = papier. Permet de garder les appels existants
        /// (<c>UiKit.Button(…, couleur, …)</c>) tout en ne dessinant que les quatre couleurs de la palette.
        /// </summary>
        public static MangaRole RoleOf(double r, double g, double b)
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            double sat = max <= 0 ? 0 : (max - min) / max;
            if (max < 0.16) return MangaRole.Ink;
            if (sat < 0.45) return MangaRole.Paper;
            double hue = Hue(r, g, b, max, min);
            if (hue < 35 || hue >= 330) return MangaRole.Red;
            if (hue < 160) return MangaRole.Yellow;
            return MangaRole.Paper;
        }

        static double Hue(double r, double g, double b, double max, double min)
        {
            double d = max - min;
            if (d <= 0) return 0;
            double h;
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            return h < 0 ? h + 360 : h;
        }
    }
}
