using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Ui
{
    /// <summary>
    /// Briques d'interface uGUI construites par code (HUD, écrans de résultat). Tous les sprites partagent une seule
    /// texture générée (disque + bloc blanc) pour que uGUI regroupe les images en peu de draw calls.
    /// Les textes utilisent la police intégrée LegacyRuntime.ttf.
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

        /// <summary>Barre à remplissage horizontal (fond sombre + remplissage). Renvoie l'image de remplissage.</summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, bool fillFromRight, float border = 3f)
        {
            Image bg = Image(parent, name + "_Bg", new Color(0f, 0f, 0f, 0.62f), anchor, pos, size);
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
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
                sh.effectDistance = new Vector2(3f, -3f);
            }
            return t;
        }

        /// <summary>Bouton uGUI (fond coloré + libellé) ; le clic joue le son d'interface.</summary>
        public static Button Button(Transform parent, string name, string label, int fontSize, Vector2 anchor, Vector2 pos, Vector2 size, Color color,
            UnityEngine.Events.UnityAction onClick, Sprite sprite = null)
        {
            Image img = Image(parent, name, color, anchor, pos, size, sprite);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            b.colors = colors;
            b.onClick.AddListener(() => Audio.AudioDirector.Sfx(Audio.SfxId.UiTap, 0.8f, 0f));
            if (onClick != null) b.onClick.AddListener(onClick);
            Text(img.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, null, true);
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
    }
}
