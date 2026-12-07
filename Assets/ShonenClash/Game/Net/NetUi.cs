using ShonenClash.Game.Flow;
using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ShonenClash.Game.Net
{
    /// <summary>
    /// Petits constructeurs uGUI du duel local, en « page noire » de manga comme le mode histoire : fond d'encre, accents
    /// rouge et jaune, boutons en cases à bord d'encre avec libellé lisible (<see cref="MangaPalette"/>).
    /// </summary>
    internal static class NetUi
    {
        public static readonly Color Panel = new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.97f);
        public static readonly Color Card = MangaTheme.Paper;
        public static readonly Color Accent = MangaTheme.Red;
        public static readonly Color Blue = MangaTheme.Paper;
        public static readonly Color Green = MangaTheme.Yellow;
        public static readonly Color Neutral = MangaTheme.Paper;
        public static readonly Color Muted = MangaTheme.PaperSoft;

        static Sprite _white;
        public static Sprite White => _white != null ? _white : _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = Rect(parent, name, anchor, pos, size).gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = color;
            return img;
        }

        public static Text Text(Transform parent, string name, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var t = Rect(parent, name, anchor, pos, box).gameObject.AddComponent<Text>();
            t.font = MenuShell.DefaultFont;
            t.fontSize = size;
            t.alignment = align;
            t.text = text;
            t.color = Color.white;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        public static Button Button(Transform parent, string name, string label, int fontSize, Vector2 anchor, Vector2 pos, Vector2 size,
            Color color, UnityAction onClick)
        {
            Image img = Image(parent, name, color, anchor, pos, size);
            var b = img.gameObject.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 1f, 1f, 0.92f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.5f);
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(onClick);
            // Case de manga : face selon le rôle de la couleur (papier, rouge, jaune), bord d'encre, libellé lisible.
            MangaRole role = MangaTheme.RoleOf(color);
            if (role == MangaRole.Ink || role == MangaRole.Tone) role = MangaRole.Paper;
            img.sprite = MangaTheme.Frame; img.type = UnityEngine.UI.Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.25f;
            img.color = MangaTheme.Fill(role);
            Text t = Text(img.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(16f, 8f));
            t.fontStyle = FontStyle.Bold;
            t.color = MangaTheme.TextOn(role);
            Object.Destroy(t.GetComponent<Shadow>());
            return b;
        }

        public static Text LabelOf(Button b) => b.GetComponentInChildren<Text>(true);

        public static InputField Input(Transform parent, string name, string placeholder, int fontSize, Vector2 anchor, Vector2 pos, Vector2 size, int characterLimit)
        {
            Image bg = Image(parent, name, new Color(1f, 1f, 1f, 0.14f), anchor, pos, size);
            var field = bg.gameObject.AddComponent<InputField>();

            RectTransform textArea = Stretch(bg.transform, "Text Area");
            textArea.offsetMin = new Vector2(20f, 6f);
            textArea.offsetMax = new Vector2(-20f, -6f);

            Text text = Text(textArea, "Text", string.Empty, fontSize, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Fill(text.rectTransform);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Object.Destroy(text.GetComponent<Shadow>());

            Text ph = Text(textArea, "Placeholder", placeholder, fontSize, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Fill(ph.rectTransform);
            ph.fontStyle = FontStyle.Italic;
            ph.color = new Color(1f, 1f, 1f, 0.4f);
            Object.Destroy(ph.GetComponent<Shadow>());

            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = characterLimit;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        public static void Fill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        public static Color ToColor(Core.RgbColor c, float alpha = 1f) => new Color(c.R, c.G, c.B, alpha);
    }
}
