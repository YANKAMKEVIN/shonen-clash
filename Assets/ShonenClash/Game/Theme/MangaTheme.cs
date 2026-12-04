using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Theme
{
    /// <summary>
    /// Identité visuelle « planche de manga » côté Unity : couleurs de <see cref="MangaPalette"/>, police de titre
    /// (Reggae One), sprites dessinés par code (case à bord d'encre, bulle d'onomatopée, trames, traits de vitesse et de
    /// concentration) et petites briques partagées par le menu, le mode histoire et le HUD. Tous les sprites sont générés une
    /// seule fois et mis en cache ; aucune allocation par image.
    /// </summary>
    public static class MangaTheme
    {
        // ------------------------------------------------------------------ couleurs

        public static Color ToColor(Rgb c, float a = 1f) => new Color(c.R / 255f, c.G / 255f, c.B / 255f, a);
        public static Rgb ToRgb(Color c) => new Rgb((byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f));

        public static readonly Color Paper = ToColor(MangaPalette.Paper);
        public static readonly Color Ink = ToColor(MangaPalette.Ink);
        public static readonly Color Red = ToColor(MangaPalette.Red);
        public static readonly Color Yellow = ToColor(MangaPalette.Yellow);
        public static readonly Color ToneLight = ToColor(MangaPalette.ToneLight);
        public static readonly Color ToneMid = ToColor(MangaPalette.ToneMid);
        public static readonly Color InkSoft = ToColor(MangaPalette.InkSoft);
        public static readonly Color PaperSoft = ToColor(MangaPalette.PaperSoft);

        public static Color Fill(MangaRole role) => ToColor(MangaPalette.Fill(role));
        public static Color TextOn(MangaRole role) => ToColor(MangaPalette.TextOn(role));
        public static MangaRole RoleOf(Color c) => MangaPalette.RoleOf(c.r, c.g, c.b);
        /// <summary>Couleur unique d'un combattant selon son côté (0 = gauche, rouge ; 1 = droite, jaune).</summary>
        public static Color FighterColor(int side) => ToColor(MangaPalette.FighterColor(side));

        // ------------------------------------------------------------------ police

        /// <summary>Police de titre (Reggae One, OFL) ; police sobre si elle manque.</summary>
        public static Font Display => MenuShell.DisplayFont;

        // ------------------------------------------------------------------ sprites

        static Sprite _frame, _frameThin, _burst, _caption, _solid;
        static Texture2D _halftone;
        static Texture2D[] _focus;

        /// <summary>
        /// Case de manga : intérieur blanc, bord d'encre épais (9-slice). La couleur de l'Image teinte l'intérieur ; le bord,
        /// noir, reste noir. Épaisseur réglable par <see cref="Image.pixelsPerUnitMultiplier"/>.
        /// </summary>
        public static Sprite Frame => _frame != null ? _frame : (_frame = MakeFrame(64, 9f, 20, "MangaFrame"));
        /// <summary>Même case avec un trait plus fin (cases secondaires, lignes de liste).</summary>
        public static Sprite FrameThin => _frameThin != null ? _frameThin : (_frameThin = MakeFrame(64, 5f, 14, "MangaFrameThin"));
        /// <summary>Encadré de récitatif : rectangle blanc à trait fin et coins nets (texte narratif).</summary>
        public static Sprite Caption => _caption != null ? _caption : (_caption = MakeFrame(32, 3f, 8, "MangaCaption"));
        /// <summary>Rectangle plein (ombres franches, aplats).</summary>
        public static Sprite Solid => _solid != null ? _solid : (_solid = MakeSolid());
        /// <summary>Bulle d'onomatopée en étoile (16 pointes irrégulières), intérieur blanc et bord d'encre.</summary>
        public static Sprite Burst => _burst != null ? _burst : (_burst = MakeBurst(256, 16, 9f, 7));

        /// <summary>Trame de points répétable (RawImage + uvRect), points d'encre sur fond transparent.</summary>
        public static Texture2D Halftone => _halftone != null ? _halftone : (_halftone = MakeHalftone(32, 0.34f));

        static Texture2D _ramp;
        /// <summary>
        /// Dégradé de trame : bande répétable en largeur dont les points grossissent du haut (rien) vers le bas (presque
        /// plein). À étirer en hauteur sur une bande, répéter en largeur avec uvRect.
        /// </summary>
        public static Texture2D HalftoneRamp => _ramp != null ? _ramp : (_ramp = MakeRamp(16, 12));

        /// <summary>
        /// Traits de concentration (lignes qui convergent vers le centre), trois tirages différents : les alterner à
        /// environ 8 images par seconde donne le frémissement des planches animées.
        /// </summary>
        public static Texture2D FocusLines(int variant)
        {
            if (_focus == null) _focus = new Texture2D[3];
            int i = ((variant % 3) + 3) % 3;
            if (_focus[i] == null) _focus[i] = MakeFocusLines(512, 150, 1291 + i * 7919);
            return _focus[i];
        }

        static Sprite MakeFrame(int size, float ink, int border, string name)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = Mathf.Min(Mathf.Min(fx, size - fx), Mathf.Min(fy, size - fy));   // distance au bord
                    float edge = Mathf.Clamp01(d + 0.5f);                                     // antialias extérieur
                    float inkMix = 1f - Mathf.Clamp01(d - ink + 0.5f);                          // 1 dans le trait
                    byte v = (byte)Mathf.RoundToInt(Mathf.Lerp(255f, 0f, inkMix));
                    px[y * size + x] = new Color32(v, v, v, (byte)(edge * 255f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        static Sprite MakeSolid()
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false) { name = "MangaSolid", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[64];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(2, 2, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Étoile irrégulière : rayon alterné pointe / creux avec un léger tirage, bord d'encre de <paramref name="ink"/> px.</summary>
        static Sprite MakeBurst(int size, int points, float ink, int seed)
        {
            var rng = new System.Random(seed);
            int n = points * 2;
            var radius = new float[n];
            for (int i = 0; i < n; i++)
            {
                bool tip = i % 2 == 0;
                radius[i] = tip ? 0.96f - (float)rng.NextDouble() * 0.10f : 0.74f + (float)rng.NextDouble() * 0.06f;
            }
            float half = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f);
                    if (a < 0f) a += 1f;
                    float seg = a * n;
                    int i0 = (int)seg % n, i1 = (i0 + 1) % n;
                    float t = seg - Mathf.Floor(seg);
                    float edgeR = Mathf.Lerp(radius[i0], radius[i1], t);
                    // Distance (en px) au bord de l'étoile, approchée le long du rayon.
                    float d = (edgeR - r) * half;
                    float alpha = Mathf.Clamp01(d + 0.5f);
                    float inkMix = 1f - Mathf.Clamp01(d - ink + 0.5f);
                    byte v = (byte)Mathf.RoundToInt(Mathf.Lerp(255f, 0f, inkMix));
                    px[y * size + x] = new Color32(v, v, v, (byte)(alpha * 255f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "MangaBurst", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Trame à 45° : un point au centre de la cellule et un quart dans chaque coin (raccord parfait en répétition).</summary>
        static Texture2D MakeHalftone(int size, float dotRadius)
        {
            var px = new Color32[size * size];
            float rr = dotRadius * size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = Dist(fx, fy, size * 0.5f, size * 0.5f);
                    d = Mathf.Min(d, Mathf.Min(Mathf.Min(Dist(fx, fy, 0, 0), Dist(fx, fy, size, 0)), Mathf.Min(Dist(fx, fy, 0, size), Dist(fx, fy, size, size))));
                    float a = Mathf.Clamp01(rr - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "MangaHalftone", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D MakeRamp(int cell, int rows)
        {
            int w = cell * 2, h = cell * rows;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int row = y / cell;                                   // 0 = bas de la texture (points pleins)
                    float r = Mathf.Lerp(0.62f, 0.04f, row / (float)(rows - 1)) * cell;
                    // Décalage d'une demi-cellule une rangée sur deux (trame en quinconce).
                    float ox = (row % 2 == 0) ? 0f : cell * 0.5f;
                    float cx = Mathf.Repeat(x + 0.5f - ox, cell) - cell * 0.5f;
                    float cy = (y % cell) + 0.5f - cell * 0.5f;
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(cx * cx + cy * cy) + 0.5f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "MangaHalftoneRamp", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static float Dist(float ax, float ay, float bx, float by) => Mathf.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

        /// <summary>Traits de concentration : coins pleins de fines lignes effilées vers le centre, centre vide.</summary>
        static Texture2D MakeFocusLines(int size, int lines, int seed)
        {
            var rng = new System.Random(seed);
            var angle = new float[lines];
            var width = new float[lines];
            var inner = new float[lines];
            for (int i = 0; i < lines; i++)
            {
                angle[i] = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                width[i] = 0.004f + (float)rng.NextDouble() * 0.018f;      // demi-largeur angulaire à l'extérieur (radians)
                inner[i] = 0.42f + (float)rng.NextDouble() * 0.38f;        // rayon où le trait s'éteint
            }
            // Seaux angulaires : chaque pixel ne teste que les traits proches de son angle (quelques-uns au lieu de tous).
            const int buckets = 256;
            const float reach = 0.03f;                                     // > demi-largeur maximale
            var lists = new System.Collections.Generic.List<int>[buckets];
            for (int b = 0; b < buckets; b++) lists[b] = new System.Collections.Generic.List<int>(4);
            float twoPi = Mathf.PI * 2f;
            for (int i = 0; i < lines; i++)
            {
                int b0 = Mathf.FloorToInt((angle[i] - reach) / twoPi * buckets), b1 = Mathf.FloorToInt((angle[i] + reach) / twoPi * buckets);
                for (int b = b0; b <= b1; b++) lists[((b % buckets) + buckets) % buckets].Add(i);
            }
            var px = new byte[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r < 0.38f) continue;
                    float a = Mathf.Atan2(dy, dx);
                    if (a < 0f) a += twoPi;
                    float best = 0f;
                    var near = lists[Mathf.Min(buckets - 1, (int)(a / twoPi * buckets))];
                    for (int k = 0; k < near.Count; k++)
                    {
                        int i = near[k];
                        float da = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, angle[i] * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                        float t = Mathf.InverseLerp(inner[i], 1.25f, r);       // 0 = pointe, 1 = base
                        if (t <= 0f) continue;
                        float w = width[i] * t;
                        float cov = Mathf.Clamp01((w - da) * r * half + 0.5f);
                        if (cov > best) best = cov;
                    }
                    px[y * size + x] = (byte)(best * 255f);
                }
            var tex = new Texture2D(size, size, TextureFormat.Alpha8, false) { name = "MangaFocusLines", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixelData(px, 0);
            tex.Apply(false, true);
            return tex;
        }

        // ------------------------------------------------------------------ briques

        /// <summary>Case de manga (Image 9-slice) : intérieur <paramref name="fill"/>, bord d'encre. Ne bloque pas les touches.</summary>
        public static Image FrameImage(Transform parent, string name, Color fill, bool thin = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = thin ? FrameThin : Frame;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Ombre franche d'encre décalée sous un rectangle (aplat noir, sans flou), placée juste derrière lui.</summary>
        public static Image HardShadow(RectTransform target, Vector2 offset)
        {
            var go = new GameObject(target.name + "_Shadow", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(target.parent, false);
            rt.SetSiblingIndex(target.GetSiblingIndex());
            rt.anchorMin = target.anchorMin; rt.anchorMax = target.anchorMax; rt.pivot = target.pivot;
            rt.sizeDelta = target.sizeDelta; rt.anchoredPosition = target.anchoredPosition + offset;
            rt.localRotation = target.localRotation;
            var img = go.AddComponent<Image>();
            img.sprite = Solid; img.color = Ink; img.raycastTarget = false;
            return img;
        }

        /// <summary>Trame de points sur toute la surface du parent (<paramref name="cell"/> = taille d'une cellule en px du canvas).</summary>
        public static RawImage ToneFill(Transform parent, string name, Color color, float cell, Vector2 approxSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var raw = go.AddComponent<RawImage>();
            raw.texture = Halftone; raw.color = color; raw.raycastTarget = false;
            raw.uvRect = new Rect(0f, 0f, Mathf.Max(1f, approxSize.x / cell), Mathf.Max(1f, approxSize.y / cell));
            return raw;
        }

        /// <summary>
        /// Lettrage d'onomatopée : police de titre, contour épais et ombre franche décalée. <paramref name="outline"/> est
        /// la couleur du contour (encre sur du texte clair, papier sur du texte encré).
        /// </summary>
        public static Text Sfx(Transform parent, string name, string text, int size, Color fill, Color outline, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.font = Display;
            t.fontSize = size;
            t.alignment = align;
            t.text = text;
            t.color = fill;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            float w = Mathf.Max(3f, size * 0.05f);
            var o = go.AddComponent<Outline>();
            o.effectColor = outline;
            o.effectDistance = new Vector2(w, -w);
            o.useGraphicAlpha = true;
            var s = go.AddComponent<Shadow>();
            s.effectColor = Ink;
            s.effectDistance = new Vector2(w * 1.6f, -w * 2f);
            return t;
        }

        /// <summary>Inclinaison légère d'une case (degrés, sens trigonométrique).</summary>
        public static void Tilt(RectTransform rt, float degrees) { rt.localRotation = Quaternion.Euler(0f, 0f, degrees); }

        /// <summary>Inclinaison stable tirée d'un nom (−1,2°, 0 ou +1,2°) : chaque bouton garde la sienne d'un lancement à l'autre.</summary>
        public static float TiltFor(string name)
        {
            int h = 17;
            if (name != null) for (int i = 0; i < name.Length; i++) h = h * 31 + name[i];
            int k = ((h % 3) + 3) % 3;
            return (k - 1) * 1.2f;
        }
    }
}
