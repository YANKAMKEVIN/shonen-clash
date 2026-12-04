using System;
using System.IO;
using ShonenClash.Game.Flow;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace ShonenClash.EditorTools
{
    /// <summary>
    /// Identité visuelle générée par code (aucun asset importé à la main) : icône d'application et écran de démarrage.
    /// <see cref="GenerateIcons"/> dessine l'icône 1024×1024 (fond violet nuit, étoile du Noyau au centre, quatre éclats
    /// aux couleurs des univers, lettres « SC »), l'enregistre en PNG sous <see cref="Folder"/> avec ses versions réduites,
    /// configure l'importeur puis l'assigne aux réglages du joueur (défaut, Android adaptatif, iOS).
    /// Idempotent : rien n'est redessiné si les PNG existent, sauf avec l'argument <c>-shonen-force-icons</c>
    /// ou le menu « Régénérer l'icône ».
    /// </summary>
    public static class Branding
    {
        public const string Folder = "Assets/ShonenClash/Branding";
        public const string Icon1024 = Folder + "/icon-1024.png";
        public const string Icon512 = Folder + "/icon-512.png";
        public const string Icon192 = Folder + "/icon-192.png";
        public const string Icon48 = Folder + "/icon-48.png";
        public const string AdaptiveBackground = Folder + "/icon-adaptive-bg-432.png";
        public const string AdaptiveForeground = Folder + "/icon-adaptive-fg-432.png";
        const string ForceArg = "-shonen-force-icons";

        // Couleurs de la marque (cf. concept-v1, section 8.1 : une couleur d'énergie par univers).
        static readonly Color NightTop = new Color(0.12f, 0.07f, 0.28f);
        static readonly Color NightBottom = new Color(0.03f, 0.02f, 0.09f);
        static readonly Color NightFlat = new Color(0.09f, 0.04f, 0.20f);     // fond uni de l'icône adaptative
        static readonly Color StarLight = new Color(0.80f, 0.66f, 1.00f);
        static readonly Color StarGlow = new Color(0.62f, 0.38f, 1.00f);
        static readonly Color Yellow = new Color(1.00f, 0.84f, 0.22f);        // ambre du Souffle
        static readonly Color Green = new Color(0.30f, 0.86f, 0.42f);         // vert de l'Encre
        static readonly Color Blue = new Color(0.26f, 0.60f, 1.00f);          // spirituel bleu
        static readonly Color Orange = new Color(1.00f, 0.36f, 0.16f);        // corail de la Marée

        [MenuItem("Shonen Clash/Régénérer l'icône")]
        public static void RegenerateIcons() { GenerateIcons(true); }

        /// <summary>Génère (si nécessaire), importe et assigne l'icône et l'écran de démarrage. Appelé par <c>BuildScript.Setup</c>.</summary>
        public static void GenerateIcons() { GenerateIcons(HasArg(ForceArg)); }

        static void GenerateIcons(bool force)
        {
            Directory.CreateDirectory(Folder);
            string[] all = { Icon1024, Icon512, Icon192, Icon48, AdaptiveBackground, AdaptiveForeground };
            bool missing = false;
            foreach (string p in all) if (!File.Exists(p)) missing = true;

            if (force || missing)
            {
                Draw();
                Debug.Log("[ShonenClash] Icône générée dans " + Folder);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string p in all) ConfigureImporter(p);

            var t1024 = Load(Icon1024);
            var t512 = Load(Icon512);
            var t192 = Load(Icon192);
            var t48 = Load(Icon48);
            var bg = Load(AdaptiveBackground);
            var fg = Load(AdaptiveForeground);
            if (t1024 == null || t512 == null || t192 == null || t48 == null || bg == null || fg == null)
            {
                Debug.LogError("[ShonenClash] Icône : import des PNG incomplet, réglages du joueur inchangés");
                return;
            }

            AssignDefault(t1024);
            AssignAndroid(t1024, t512, t192, t48, bg, fg);
            AssignIos(t1024, t512, t192, t48);
            ConfigureSplash();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ affectation aux réglages du joueur

        static void AssignDefault(Texture2D full)
        {
            // Icône par défaut (toutes plateformes sans icônes propres).
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
        }

        static void AssignAndroid(Texture2D t1024, Texture2D t512, Texture2D t192, Texture2D t48, Texture2D bg, Texture2D fg)
        {
            // Unity 6 ne propose plus que l'icône adaptative (Legacy et Round sont obsolètes ; minSdk 26 = adaptative partout) :
            // fond uni + premier plan = étoile (zone sûre centrale respectée). Toute autre famille éventuelle reçoit l'icône complète.
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                bool adaptive = kind == AndroidPlatformIconKind.Adaptive || (icons.Length > 0 && icons[0].GetTextures().Length >= 2);
                foreach (PlatformIcon icon in icons)
                {
                    if (adaptive) FillLayers(icon, bg, fg);
                    else FillAll(icon, Pick(icon.width, t48, t192, t512, t1024));
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        static void AssignIos(Texture2D t1024, Texture2D t512, Texture2D t192, Texture2D t48)
        {
            // Toutes les familles d'icônes iOS prises en charge (App, Réglages, Notifications, Spotlight, Marketing).
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.iOS))
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.iOS, kind);
                foreach (PlatformIcon icon in icons) FillAll(icon, Pick(icon.width, t48, t192, t512, t1024));
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.iOS, kind, icons);
            }
        }

        /// <summary>Icône adaptative : couche 0 = fond, couche 1 = premier plan.</summary>
        static void FillLayers(PlatformIcon icon, Texture2D bg, Texture2D fg)
        {
            Texture2D[] cur = icon.GetTextures();
            int n = Mathf.Max(2, cur != null ? cur.Length : 0);
            for (int i = 0; i < n; i++) icon.SetTexture(i == 0 ? bg : (i == 1 ? fg : null), i);
        }

        static void FillAll(PlatformIcon icon, Texture2D tex)
        {
            Texture2D[] cur = icon.GetTextures();
            int n = Mathf.Max(1, cur != null ? cur.Length : 0);
            for (int i = 0; i < n; i++) icon.SetTexture(tex, i);
        }

        /// <summary>Plus petite version générée au moins aussi grande que la case demandée (sinon la 1024).</summary>
        static Texture2D Pick(int size, Texture2D t48, Texture2D t192, Texture2D t512, Texture2D t1024)
        {
            if (size <= 48) return t48;
            if (size <= 192) return t192;
            if (size <= 512) return t512;
            return t1024;
        }

        // ------------------------------------------------------------------ écran de démarrage

        static void ConfigureSplash()
        {
            // Logo Unity : désactivé si la licence le permet (Unity 6 le permet aussi en Personal). On relit la valeur
            // pour savoir si le réglage a été accepté ; sinon on garde le logo, sur fond violet nuit, en version claire.
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            if (PlayerSettings.SplashScreen.showUnityLogo)
            {
                PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
                Debug.LogWarning("[ShonenClash] Le logo Unity ne peut pas être désactivé avec cette licence : conservé (fond violet nuit, style clair)");
            }
            PlayerSettings.SplashScreen.backgroundColor = new Color(NightFlat.r * 0.9f, NightFlat.g * 0.8f, NightFlat.b * 0.9f);
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Icon512);
            if (sprite != null)
                PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, sprite) };
            else
                Debug.LogWarning("[ShonenClash] Écran de démarrage : sprite de l'icône introuvable (" + Icon512 + ")");
        }

        // ------------------------------------------------------------------ importation

        static Texture2D Load(string path) { return AssetDatabase.LoadAssetAtPath<Texture2D>(path); }

        static void ConfigureImporter(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool ok = imp.textureType == TextureImporterType.Sprite
                      && imp.spriteImportMode == SpriteImportMode.Single
                      && !imp.mipmapEnabled
                      && imp.textureCompression == TextureImporterCompression.Uncompressed
                      && !imp.isReadable
                      && imp.alphaIsTransparency
                      && imp.npotScale == TextureImporterNPOTScale.None
                      && imp.maxTextureSize >= 1024;
            if (ok) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100f;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.isReadable = false;
            imp.alphaIsTransparency = true;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.filterMode = FilterMode.Bilinear;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
        }

        // ------------------------------------------------------------------ dessin

        static void Draw()
        {
            // Icône complète 1024 : opaque (l'App Store refuse la transparence).
            Color[] full = PaintFull(1024);
            Save(Icon1024, full, 1024);
            Save(Icon512, Downscale(full, 1024, 512), 512);
            Save(Icon192, Downscale(full, 1024, 192), 192);
            Save(Icon48, Downscale(full, 1024, 48), 48);

            // Icône adaptative 432×432 : fond uni, premier plan = étoile seule, dans la zone sûre (66 % centraux).
            var bgBuf = new Color[432 * 432];
            for (int i = 0; i < bgBuf.Length; i++) bgBuf[i] = new Color(NightFlat.r, NightFlat.g, NightFlat.b, 1f);
            Save(AdaptiveBackground, bgBuf, 432);
            var fgBuf = new Color[432 * 432];   // transparent
            PaintStar(fgBuf, 432, 216f, 216f, 112f, 136f);
            Save(AdaptiveForeground, fgBuf, 432);
        }

        static Color[] PaintFull(int s)
        {
            var buf = new Color[s * s];
            // Fond : dégradé vertical violet nuit + lueur centrale derrière l'étoile.
            float cx = s * 0.5f, cy = s * 0.585f;
            for (int y = 0; y < s; y++)
            {
                float t = y / (float)(s - 1);   // 0 = bas
                Color row = Color.Lerp(NightBottom, NightTop, Mathf.SmoothStep(0f, 1f, t));
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f - cx) / s, dy = (y + 0.5f - cy) / s;
                    float r2 = dx * dx + dy * dy;
                    float glow = Mathf.Exp(-r2 / 0.045f) * 0.55f;
                    Color c = row + new Color(0.34f, 0.16f, 0.62f, 0f) * glow;
                    // Vignette légère vers les bords.
                    float v = 1f - Mathf.Clamp01((r2 - 0.12f) * 1.1f) * 0.45f;
                    buf[y * s + x] = new Color(c.r * v, c.g * v, c.b * v, 1f);
                }
            }

            // Quatre éclats colorés aux coins (axe orienté vers le centre).
            float m = s * 0.155f;
            Shard(buf, s, m, s - m, Yellow, s);
            Shard(buf, s, s - m, s - m, Green, s);
            Shard(buf, s, m, m + s * 0.03f, Blue, s);
            Shard(buf, s, s - m, m + s * 0.03f, Orange, s);

            // Étoile du Noyau.
            PaintStar(buf, s, cx, cy, s * 0.30f, 0f);

            // Lettres « SC » en bas, blanches, avec une légère lueur.
            PaintLetters(buf, s);
            return buf;
        }

        /// <summary>Éclat en losange allongé vers le centre de l'icône, avec cœur clair et lueur de la couleur de l'univers.</summary>
        static void Shard(Color[] buf, int s, float px, float py, Color col, int size)
        {
            float k = size / 1024f;
            Vector2 axis = (new Vector2(size * 0.5f, size * 0.55f) - new Vector2(px, py)).normalized;
            Vector2 perp = new Vector2(-axis.y, axis.x);
            float L = 105f * k, W = 40f * k;
            int r = Mathf.CeilToInt(L * 2.6f);
            int x0 = Mathf.Max(0, (int)px - r), x1 = Mathf.Min(s - 1, (int)px + r);
            int y0 = Mathf.Max(0, (int)py - r), y1 = Mathf.Min(s - 1, (int)py + r);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 d = new Vector2(x + 0.5f - px, y + 0.5f - py);
                    float a = Vector2.Dot(d, axis), b = Vector2.Dot(d, perp);
                    float f = Mathf.Abs(a) / L + Mathf.Abs(b) / W;   // 1 sur le contour du losange
                    int i = y * s + x;
                    float g = Mathf.Exp(-Mathf.Max(0f, f - 1f) * 2.6f) * 0.42f;   // lueur continue (aussi sous l'éclat : pas de liseré sombre)
                    if (g > 0.004f) Over(ref buf[i], col, g);
                    if (f <= 1.05f)
                    {
                        float edge = Mathf.Clamp01((1f - f) * 14f);
                        Color body = Color.Lerp(col, Color.white, Mathf.Clamp01(1f - f * 1.15f) * 0.75f);
                        Over(ref buf[i], body, edge);
                    }
                }
            }
        }

        /// <summary>
        /// Étoile du Noyau : lueur large, étoile à quatre branches violet clair au cœur blanc, petite étoile
        /// diagonale en filigrane. <paramref name="glowCut"/> &gt; 0 coupe la lueur à ce rayon (icône adaptative,
        /// calque transparent) ; 0 = lueur libre.
        /// </summary>
        static void PaintStar(Color[] buf, int s, float cx, float cy, float R, float glowCut)
        {
            int reach = Mathf.CeilToInt(glowCut > 0f ? glowCut : R * 2.4f);
            int x0 = Mathf.Max(0, (int)cx - reach), x1 = Mathf.Min(s - 1, (int)cx + reach);
            int y0 = Mathf.Max(0, (int)cy - reach), y1 = Mathf.Min(s - 1, (int)cy + reach);
            float soft = Mathf.Clamp(5f / R, 0.012f, 0.1f);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float nx = dx / R, ny = dy / R;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);   // rayon en unités d'étoile
                    int i = y * s + x;

                    // Lueur émissive (large, puis serrée).
                    float cut = 1f;
                    if (glowCut > 0f) cut = 1f - Mathf.SmoothStep(glowCut * 0.55f, glowCut, Mathf.Sqrt(dx * dx + dy * dy));
                    float glow = (Mathf.Exp(-(r * r) / 0.55f) * 0.50f + Mathf.Exp(-(r * r) / 2.4f) * 0.22f) * cut;
                    if (glow > 0.003f) Over(ref buf[i], StarGlow, glow);

                    // Petite étoile diagonale (pivotée de 45°), plus discrète.
                    float rx = (nx + ny) * 0.7071f * 1.25f, ry = (ny - nx) * 0.7071f * 1.25f;
                    float cd = BrandStar.Coverage(rx, ry, soft * 1.6f) * 0.40f;
                    if (cd > 0.003f) Over(ref buf[i], Color.Lerp(StarLight, Color.white, 0.2f), cd);

                    // Étoile principale : violet clair, cœur blanc émissif.
                    float cov = BrandStar.Coverage(nx, ny, soft);
                    if (cov > 0.003f)
                    {
                        float core = Mathf.Exp(-(r * r) / 0.09f);
                        Color body = Color.Lerp(StarLight, new Color(1f, 0.97f, 1f), Mathf.Clamp01(core * 1.1f));
                        Over(ref buf[i], body, cov);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ lettres « SC » (traits vectoriels)

        static void PaintLetters(Color[] buf, int s)
        {
            float k = s / 1024f;
            float t = 34f * k;                 // épaisseur du trait
            float H = 178f * k;                // hauteur des lettres
            float cy = s * 0.125f;             // centre vertical
            float rS = (H - t) / 4f;           // rayon des deux boucles du S
            float rC = (H - t) / 2f;           // rayon du C
            float cxS = s * 0.5f - 105f * k;
            float cxC = s * 0.5f + 78f * k;

            int x0 = Mathf.Max(0, (int)(cxS - rS * 1.6f - t)), x1 = Mathf.Min(s - 1, (int)(cxC + rC + t * 2f));
            int y0 = Mathf.Max(0, (int)(cy - H)), y1 = Mathf.Min(s - 1, (int)(cy + H));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    // S : boucle haute (de 30° à 270° en sens trigonométrique) + boucle basse (de 90° à -150° en sens horaire).
                    // Les boucles sont légèrement étirées en largeur (facteur 1,22) pour équilibrer avec le C.
                    float d = float.MaxValue;
                    Vector2 q = new Vector2((p.x - cxS) / 1.22f, p.y - cy);
                    d = Mathf.Min(d, ArcDistance(q, new Vector2(0f, rS), rS, 30f, 270f));
                    d = Mathf.Min(d, ArcDistance(q, new Vector2(0f, -rS), rS, -150f, 90f));
                    // C : anneau ouvert à droite (de 42° à 318°).
                    d = Mathf.Min(d, ArcDistance(p - new Vector2(cxC, cy), Vector2.zero, rC, 42f, 318f));

                    float edge = Mathf.Clamp01(t * 0.5f - d + 0.5f);   // couverture antialiasée du trait
                    float halo = Mathf.Exp(-Mathf.Max(0f, d - t * 0.5f) / (10f * k)) * 0.22f;
                    int i = y * s + x;
                    if (halo > 0.004f) Over(ref buf[i], StarLight, halo);
                    if (edge > 0.003f) Over(ref buf[i], Color.white, edge);
                }
            }
        }

        /// <summary>Distance d'un point à la ligne centrale d'un arc de cercle (angles en degrés, sens trigonométrique de a0 à a1, bouts arrondis).</summary>
        static float ArcDistance(Vector2 p, Vector2 center, float radius, float a0, float a1)
        {
            Vector2 v = p - center;
            float ang = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;       // -180..180
            while (ang < a0) ang += 360f;
            bool inside = ang <= a1;                                // a0 <= ang <= a1 une fois ramené dans [a0, a0+360)
            Vector2 e0 = center + new Vector2(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad)) * radius;
            Vector2 e1 = center + new Vector2(Mathf.Cos(a1 * Mathf.Deg2Rad), Mathf.Sin(a1 * Mathf.Deg2Rad)) * radius;
            float caps = Mathf.Min((p - e0).magnitude, (p - e1).magnitude);
            if (!inside) return caps;
            return Mathf.Min(caps, Mathf.Abs(v.magnitude - radius));
        }

        // ------------------------------------------------------------------ utilitaires pixels

        /// <summary>Compose <paramref name="src"/> (alpha <paramref name="a"/>) au-dessus du pixel (non prémultiplié).</summary>
        static void Over(ref Color dst, Color src, float a)
        {
            a = Mathf.Clamp01(a);
            float outA = a + dst.a * (1f - a);
            if (outA <= 1e-5f) return;
            float wd = dst.a * (1f - a);
            dst.r = (src.r * a + dst.r * wd) / outA;
            dst.g = (src.g * a + dst.g * wd) / outA;
            dst.b = (src.b * a + dst.b * wd) / outA;
            dst.a = outA;
        }

        /// <summary>Réduction par moyenne de surface (opaque) : assez de sous-échantillons pour des bords propres.</summary>
        static Color[] Downscale(Color[] src, int sw, int dw)
        {
            var dst = new Color[dw * dw];
            float ratio = sw / (float)dw;
            int n = Mathf.Max(2, Mathf.CeilToInt(ratio));
            for (int y = 0; y < dw; y++)
            {
                for (int x = 0; x < dw; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int j = 0; j < n; j++)
                    {
                        int sy = Mathf.Min(sw - 1, (int)((y + (j + 0.5f) / n) * ratio));
                        for (int i = 0; i < n; i++)
                        {
                            int sx = Mathf.Min(sw - 1, (int)((x + (i + 0.5f) / n) * ratio));
                            Color c = src[sy * sw + sx];
                            r += c.r; g += c.g; b += c.b;
                        }
                    }
                    float inv = 1f / (n * n);
                    dst[y * dw + x] = new Color(r * inv, g * inv, b * inv, 1f);
                }
            }
            return dst;
        }

        static void Save(string path, Color[] px, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            tex.SetPixels(px);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }
    }
}
