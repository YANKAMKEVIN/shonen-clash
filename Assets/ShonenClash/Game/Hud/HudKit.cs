using ShonenClash.Core.Ux;
using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Ui
{
    /// <summary>
    /// Briques d'interface uGUI construites par code (HUD, écrans de résultat). Tous les sprites partagent une seule
    /// texture générée (disque + bloc blanc) pour que uGUI regroupe les images en peu de draw calls.
    /// Les textes courants utilisent la police intégrée LegacyRuntime.ttf ; les bandeaux, les titres et le chrono passent
    /// en police d'affichage par <see cref="Display"/>.
    /// </summary>
    public static class HudKit
    {
        static Texture2D _atlas;
        static Sprite _white, _circle, _ring;
        static Font _font;

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        /// <summary>
        /// Passe un texte du HUD en police d'affichage (bandeaux, titres, chrono) ; sans elle, garde la police sobre avec
        /// <paramref name="fallbackStyle"/>. Même règle que le menu (<see cref="Flow.UiKit.Display"/>).
        /// </summary>
        public static void Display(Text t, FontStyle fallbackStyle = FontStyle.BoldAndItalic) => Flow.UiKit.Display(t, fallbackStyle);

        /// <summary>Sprite blanc plein (barres, fonds). Nécessaire pour le mode Filled des Image.</summary>
        public static Sprite White { get { EnsureAtlas(); return _white; } }
        /// <summary>Disque blanc antialiasé (boutons, pastilles, remplissage radial).</summary>
        public static Sprite Circle { get { EnsureAtlas(); return _circle; } }
        /// <summary>Anneau blanc (contour des boutons, base du stick).</summary>
        public static Sprite Ring { get { EnsureAtlas(); return _ring; } }

        static void EnsureAtlas()
        {
            if (_atlas != null) return;
            const int S = 128;
            _atlas = new Texture2D(S * 2 + 16, S, TextureFormat.RGBA32, false) { name = "HudAtlas", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[_atlas.width * _atlas.height];
            float r = S * 0.5f - 1f, c = S * 0.5f - 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float disc = Mathf.Clamp01(r - d + 0.5f);
                    float ring = Mathf.Clamp01(r - d + 0.5f) * Mathf.Clamp01(d - (r - 9f) + 0.5f);
                    px[y * _atlas.width + x] = new Color32(255, 255, 255, (byte)(disc * 255f));
                    px[y * _atlas.width + S + x] = new Color32(255, 255, 255, (byte)(ring * 255f));
                }
            for (int y = 0; y < S; y++)
                for (int x = S * 2; x < S * 2 + 16; x++) px[y * _atlas.width + x] = new Color32(255, 255, 255, 255);
            _atlas.SetPixels32(px);
            _atlas.Apply(false, true);
            _circle = Sprite.Create(_atlas, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            _ring = Sprite.Create(_atlas, new Rect(S, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            _white = Sprite.Create(_atlas, new Rect(S * 2 + 4, 4, 8, 8), new Vector2(0.5f, 0.5f), 100f);
        }

        const int IconSize = 128;
        static Texture2D _iconTex;
        static Sprite[] _icons;

        /// <summary>
        /// Pictogramme blanc d'un bouton de combat (poing, éclair, bouclier, étoile, types de technique), à teinter par
        /// Image.color. Les formes viennent de <see cref="IconShapes"/> ; tous les pictogrammes partagent une texture
        /// générée une fois (un seul draw call pour les sept).
        /// </summary>
        public static Sprite Icon(ActionIcon icon)
        {
            if (_icons == null || _iconTex == null)
            {
                int n = IconShapes.Count;
                _iconTex = new Texture2D(IconSize * n, IconSize, TextureFormat.RGBA32, false)
                    { name = "HudIcons", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[IconSize * n * IconSize];
                for (int i = 0; i < n; i++)
                {
                    byte[] mask = IconShapes.Rasterize((ActionIcon)i, IconSize);
                    for (int y = 0; y < IconSize; y++)
                        for (int x = 0; x < IconSize; x++)
                            px[y * IconSize * n + i * IconSize + x] = new Color32(255, 255, 255, mask[y * IconSize + x]);
                }
                _iconTex.SetPixels32(px);
                _iconTex.Apply(false, true);
                _icons = new Sprite[n];
                for (int i = 0; i < n; i++)
                    _icons[i] = Sprite.Create(_iconTex, new Rect(i * IconSize, 0, IconSize, IconSize), new Vector2(0.5f, 0.5f), 100f);
            }
            return _icons[(int)icon];
        }

        static Sprite _vignette;
        /// <summary>
        /// Voile des bords de l'écran : blanc, transparent au centre, opaque dans les coins (à teinter et à étirer en plein
        /// écran). Petite texture lissée par le filtrage bilinéaire.
        /// </summary>
        public static Sprite Vignette
        {
            get
            {
                if (_vignette != null) return _vignette;
                const int s = 64;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "HudVignette", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float nx = (x + 0.5f) / s * 2f - 1f, ny = (y + 0.5f) / s * 2f - 1f;
                        // Distance au centre : 0,62 = début du voile, 1,25 = plein (les coins sont à 1,41).
                        float d = Mathf.Sqrt(nx * nx + ny * ny);
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.25f, d));
                        px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _vignette = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
                return _vignette;
            }
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size, Sprite sprite = null, Vector2? pivot = null)
        {
            RectTransform rt = Rect(parent, name, anchor, pos, size, pivot);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : White;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image StretchImage(Transform parent, string name, Color color)
        {
            RectTransform rt = Stretch(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Barre à remplissage horizontal à l'encre de manga : cadre d'encre, piste de papier, remplissage coloré. Renvoie
        /// l'image de remplissage.
        /// </summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, bool fillFromRight, float border = 3f)
        {
            Image bg = Image(parent, name + "_Bg", MangaTheme.Ink, anchor, pos, size);
            Image(bg.transform, name + "_Track", new Color(1f, 1f, 1f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(border * 2f, border * 2f));
            Image fill = Image(bg.transform, name, color, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(border * 2f, border * 2f));
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = fillFromRight ? (int)UnityEngine.UI.Image.OriginHorizontal.Right : (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            return fill;
        }

        public static Text Text(Transform parent, string name, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box,
            Color? color = null, bool bold = false, bool shadow = true)
        {
            RectTransform rt = Rect(parent, name, anchor, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = align;
            t.text = text;
            t.color = color ?? Color.white;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (shadow)
            {
                // Lettrage de manga sur l'image du combat : texte détouré (lisible sur n'importe quel décor) ; un texte d'encre
                // est détouré de papier, sinon le contour se fondrait dans les lettres.
                float w = Mathf.Clamp(size * 0.06f, 2f, 5f);
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = MangaTheme.RoleOf(t.color) == MangaRole.Ink ? MangaTheme.Paper : MangaTheme.Ink;
                o.effectDistance = new Vector2(w, -w);
            }
            return t;
        }

        /// <summary>
        /// Bouton en case de manga (bord d'encre, ombre franche, face papier / rouge / jaune selon le rôle de
        /// <paramref name="color"/>, libellé à l'encre en police de titre) ; le clic joue le son d'interface.
        /// <paramref name="sprite"/> remplace la case (bouton pause rond par exemple).
        /// </summary>
        public static Button Button(Transform parent, string name, string label, int fontSize, Vector2 anchor, Vector2 pos, Vector2 size, Color color,
            UnityEngine.Events.UnityAction onClick, Sprite sprite = null)
        {
            MangaRole role = MangaTheme.RoleOf(color);
            if (role == MangaRole.Ink || role == MangaRole.Tone) role = MangaRole.Paper;
            Image img = Image(parent, name, MangaTheme.Fill(role), anchor, pos, size, sprite != null ? sprite : MangaTheme.Frame);
            if (sprite == null)
            {
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.25f;
                MangaTheme.HardShadow(img.rectTransform, new Vector2(8f, -8f));
            }
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = colors;
            b.onClick.AddListener(() => Audio.AudioDirector.Sfx(Audio.SfxId.UiTap, 0.8f, 0f));
            if (onClick != null) b.onClick.AddListener(onClick);
            Text t = Text(img.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, MangaTheme.TextOn(role), false);
            Display(t, FontStyle.Bold);
            return b;
        }

        // ------------------------------------------------------------------ textes pré-construits (zéro allocation par frame)

        static string[] _numbers;
        /// <summary>Entier → texte, mis en cache de 0 à 299 (au-delà : allocation).</summary>
        public static string Number(int n)
        {
            if (_numbers == null)
            {
                _numbers = new string[300];
                for (int i = 0; i < _numbers.Length; i++) _numbers[i] = i.ToString();
            }
            return n >= 0 && n < _numbers.Length ? _numbers[n] : n.ToString();
        }

        // ------------------------------------------------------------------ bannières anime (cadres taillés, bandes, traits)

        const int CutSize = 64;
        const int CutBorder = 24;
        const float CutCorner = 20f;
        const float CutRingWidth = 5f;
        static Texture2D _cutTex, _stripeTex, _speedTex;
        static Sprite _cutFill, _cutRing;

        /// <summary>
        /// Bandeau à coins taillés (en biais en haut à gauche et en bas à droite), sprite 9-slice plein : à utiliser avec
        /// <c>Image.Type.Sliced</c>. Partage sa texture avec <see cref="CutBandRing"/> (les deux se regroupent en un draw call).
        /// </summary>
        public static Sprite CutBand { get { EnsureCut(); return _cutFill; } }
        /// <summary>Contour du bandeau taillé (cadre), même découpe que <see cref="CutBand"/>.</summary>
        public static Sprite CutBandRing { get { EnsureCut(); return _cutRing; } }

        /// <summary>Bandes diagonales blanches répétables (RawImage + uvRect qui défile).</summary>
        public static Texture2D Stripes
        {
            get
            {
                if (_stripeTex == null) _stripeTex = MakeStripes();
                return _stripeTex;
            }
        }

        /// <summary>Traits de vitesse horizontaux répétables (RawImage + uvRect qui défile), tête claire et queue estompée.</summary>
        public static Texture2D SpeedLines
        {
            get
            {
                if (_speedTex == null) _speedTex = MakeSpeedLines();
                return _speedTex;
            }
        }

        static void EnsureCut()
        {
            if (_cutTex != null) return;
            const int s = CutSize;
            _cutTex = new Texture2D(s * 2, s, TextureFormat.RGBA32, false)
                { name = "HudCutBand", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[s * 2 * s];
            const float inv = 0.70710678f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = Mathf.Min(Mathf.Min(fx, fy), Mathf.Min(s - fx, s - fy));
                    d = Mathf.Min(d, (fx + (s - fy) - CutCorner) * inv);   // coin haut gauche
                    d = Mathf.Min(d, ((s - fx) + fy - CutCorner) * inv);   // coin bas droit
                    float fill = Mathf.Clamp01(d);
                    float ring = fill * (1f - Mathf.Clamp01(d - CutRingWidth));
                    px[y * s * 2 + x] = new Color32(255, 255, 255, (byte)(fill * 255f));
                    px[y * s * 2 + s + x] = new Color32(255, 255, 255, (byte)(ring * 255f));
                }
            }
            _cutTex.SetPixels32(px);
            _cutTex.Apply(false, true);
            var border = new Vector4(CutBorder, CutBorder, CutBorder, CutBorder);
            _cutFill = Sprite.Create(_cutTex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _cutRing = Sprite.Create(_cutTex, new Rect(s, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static Texture2D MakeStripes()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                { name = "HudStripes", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // Une bande sur deux, à 45°, bords adoucis d'un pixel ; période = s/2 (raccord parfait en répétition).
                    float u = ((x + y) % (s / 2) + 0.5f) / (s / 2f);
                    float a = Mathf.Clamp01((0.5f - Mathf.Abs(u - 0.5f) - 0.25f) * (s / 2f) + 0.5f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D MakeSpeedLines()
        {
            const int w = 256, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { name = "HudSpeedLines", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var alpha = new float[w * h];
            var rng = new System.Random(1977);
            for (int n = 0; n < 26; n++)
            {
                int y = rng.Next(0, h);
                int x0 = rng.Next(0, w);
                int len = rng.Next(40, 200);
                float peak = 0.45f + (float)rng.NextDouble() * 0.55f;
                bool thick = rng.NextDouble() < 0.35;
                for (int i = 0; i < len; i++)
                {
                    int x = (x0 + i) % w;
                    float k = (float)i / len;                  // 0 = queue, 1 = tête
                    float a = peak * k * k;
                    alpha[y * w + x] = Mathf.Max(alpha[y * w + x], a);
                    if (thick) alpha[((y + 1) % h) * w + x] = Mathf.Max(alpha[((y + 1) % h) * w + x], a * 0.6f);
                }
            }
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(alpha[i] * 255f));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Image en bandeau taillé (9-slice) ; <paramref name="ring"/> = contour seul.</summary>
        public static Image CutImage(Transform parent, string name, Color color, Vector2 pos, Vector2 size, bool ring = false)
        {
            Image img = Image(parent, name, color, new Vector2(0.5f, 0.5f), pos, size, ring ? CutBandRing : CutBand, new Vector2(0.5f, 0.5f));
            img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        /// <summary>RawImage centrée avec une texture répétée (bandes, traits de vitesse).</summary>
        public static RawImage Tiled(Transform parent, string name, Texture texture, Color color, Vector2 pos, Vector2 size, Vector2 tiles)
        {
            RectTransform rt = Rect(parent, name, new Vector2(0.5f, 0.5f), pos, size, new Vector2(0.5f, 0.5f));
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = texture;
            raw.color = color;
            raw.uvRect = new UnityEngine.Rect(0f, 0f, tiles.x, tiles.y);
            raw.raycastTarget = false;
            return raw;
        }
    }
}
