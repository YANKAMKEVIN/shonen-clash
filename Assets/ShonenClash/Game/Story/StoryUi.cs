using System;
using ShonenClash.Core;
using ShonenClash.Core.Story;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// Petite boîte à outils uGUI du mode histoire, en « pages noires » de manga (convention des chapitres dramatiques) :
    /// fond d'encre, cases d'encre cernées d'un filet de papier, accents rouge et jaune de la palette
    /// (<see cref="MangaPalette"/>), boutons en cases à bord d'encre avec libellé lisible (<see cref="MangaPalette.TextOn(Rgb)"/>).
    /// Indépendante de la coquille du menu. Référence 1920 × 1080 (<see cref="MenuShell.ReferenceResolution"/>), paysage.
    /// </summary>
    static class StoryUi
    {
        public static readonly Color Background = MangaTheme.Ink;
        public static readonly Color Panel = MangaTheme.ToColor(MangaPalette.Tone(0.93));
        public static readonly Color PanelLight = MangaTheme.ToColor(MangaPalette.Tone(0.86));
        public static readonly Color Accent = MangaTheme.Red;
        public static readonly Color AccentDim = MangaTheme.ToColor(MangaPalette.Tone(0.72));
        public static readonly Color Gold = MangaTheme.Yellow;
        public static readonly Color Success = MangaTheme.Yellow;
        public static readonly Color Danger = MangaTheme.Red;
        public static readonly Color Locked = MangaTheme.ToColor(MangaPalette.Tone(0.62));
        public static readonly Color TextDim = MangaTheme.PaperSoft;
        public static readonly Color Dim = new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.7f);

        public static Font Font => MenuShell.DefaultFont;

        static Sprite _white, _circle;

        /// <summary>Sprite blanc (nécessaire au mode Filled des barres).</summary>
        public static Sprite White => _white ??= Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);

        /// <summary>Disque antialiasé (portraits, pastilles).</summary>
        public static Sprite Circle => _circle ??= MakeCircle(128);

        // ---------- Construction ----------

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Étire sur tout le parent, avec des marges (gauche, haut, droite, bas).</summary>
        public static RectTransform Stretch(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Place à une ancre (pivot = ancre, comme le HUD).</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>
        /// Image unie ; une case (fond plus clair que l'encre, assez grande) reçoit un filet de papier : la case de manga sur
        /// la page noire.
        /// </summary>
        public static Image Image(Transform parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rt = Place(Rect(parent, name), anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (size.x >= 120f && size.y >= 40f && color.a > 0.5f && MangaTheme.RoleOf(color) == MangaRole.Ink && color.r > MangaTheme.Ink.r + 0.01f)
            {
                var rule = rt.gameObject.AddComponent<Outline>();
                rule.effectColor = MangaTheme.Paper;
                rule.effectDistance = new Vector2(3f, -3f);
            }
            return img;
        }

        public static Image FullImage(Transform parent, string name, Color color)
        {
            RectTransform rt = Stretch(Rect(parent, name));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Text(Transform parent, string name, string text, int size, TextAnchor align,
                                Vector2 anchor, Vector2 pos, Vector2 box, bool wrap = false)
        {
            RectTransform rt = Place(Rect(parent, name), anchor, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = align;
            t.text = text;
            t.color = Color.white;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        /// <summary>Bouton plein avec libellé centré ; joue <see cref="SfxId.UiTap"/> au clic.</summary>
        public static Button Button(Transform parent, string name, string label, int fontSize, Vector2 anchor, Vector2 pos,
                                    Vector2 size, Color color, Action onClick)
        {
            Image img = Image(parent, name, color, anchor, pos, size);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = colors;
            b.onClick.AddListener(() =>
            {
                AudioDirector.Sfx(SfxId.UiTap, 0.8f, 0f);
                onClick?.Invoke();
            });
            // Case de manga : rouge ou jaune selon le rôle de la couleur, bord d'encre ; les cases sombres (cartes de chapitre,
            // onglets au repos) restent des cases noires de la page noire, cernées du filet papier, pour que leurs textes clairs
            // gardent leur contraste.
            MangaRole role = MangaTheme.RoleOf(color);
            bool dark = role == MangaRole.Ink || (role == MangaRole.Paper && MangaPalette.Contrast(MangaTheme.ToRgb(color), MangaPalette.Ink) < MangaPalette.BodyContrast);
            Text t;
            if (dark)
            {
                img.color = color;
                t = Text(img.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size);
                t.fontStyle = FontStyle.Bold;
                t.color = MangaTheme.Paper;
            }
            else
            {
                img.sprite = MangaTheme.Frame; img.type = UnityEngine.UI.Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.25f;
                img.color = MangaTheme.Fill(role);
                Outline ruleOld = img.GetComponent<Outline>();
                if (ruleOld != null) UnityEngine.Object.Destroy(ruleOld);
                t = Text(img.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size);
                t.fontStyle = FontStyle.Bold;
                t.color = MangaTheme.TextOn(role);
            }
            Shadow labelShadow = t.GetComponent<Shadow>();
            if (labelShadow != null) labelShadow.enabled = false;
            UiKit.Display(t, FontStyle.Bold);
            return b;
        }

        public static void SetLabel(Button button, string label)
        {
            Text t = button.GetComponentInChildren<Text>();
            if (t != null) t.text = label;
        }

        /// <summary>Barre horizontale remplie de gauche à droite ; renvoie l'image de remplissage.</summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, float fill)
        {
            Image bg = Image(parent, name + "_fond", MangaTheme.Paper, anchor, pos, size);
            bg.sprite = MangaTheme.FrameThin; bg.type = UnityEngine.UI.Image.Type.Sliced;
            Image f = Image(bg.transform, name, color, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(6f, 6f));
            f.sprite = White;
            f.type = UnityEngine.UI.Image.Type.Filled;
            f.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            f.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            f.fillAmount = Mathf.Clamp01(fill);
            f.raycastTarget = false;
            return f;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                GameObject child = t.GetChild(i).gameObject;
                child.SetActive(false); // la destruction est différée à la fin de la frame
                UnityEngine.Object.Destroy(child);
            }
        }

        /// <summary>Canvas plein écran en surimpression (ordre de tri donné), mis à l'échelle comme le HUD.</summary>
        public static Canvas OverlayCanvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = MenuShell.ReferenceResolution;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>Crée un EventSystem (Input System) dans la scène courante s'il n'y en a aucun.</summary>
        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        // ---------- Couleurs et libellés ----------

        public static Color ToColor(RgbColor c, float a = 1f) => new Color(c.R, c.G, c.B, a);

        /// <summary>Couleur de pastille d'un locuteur : couleur d'énergie du roster, sinon une teinte dédiée.</summary>
        public static Color SpeakerColor(string speakerId) => OnBlackPage(SpeakerHue(speakerId));

        static Color SpeakerHue(string speakerId)
        {
            switch (speakerId)
            {
                case StorySpeakers.Noyau: return new Color(0.82f, 0.62f, 1f);
                case StorySpeakers.Narrator: return new Color(0.6f, 0.6f, 0.66f);
                case StorySpeakers.Soldier: return new Color(0.75f, 0.55f, 0.35f);
            }
            return Roster.TryGet(speakerId, out CharacterData data) ? ToColor(data.EnergyColor) : new Color(0.7f, 0.7f, 0.75f);
        }

        /// <summary>Couleur du cadre et du nom selon l'émotion de la réplique.</summary>
        public static Color EmotionColor(DialogueEmotion emotion) => OnBlackPage(EmotionHue(emotion));

        static Color EmotionHue(DialogueEmotion emotion)
        {
            switch (emotion)
            {
                case DialogueEmotion.Anger: return new Color(1f, 0.3f, 0.25f);
                case DialogueEmotion.Joy: return new Color(1f, 0.85f, 0.3f);
                case DialogueEmotion.Surprise: return new Color(0.35f, 0.9f, 1f);
                case DialogueEmotion.Determination: return new Color(1f, 0.55f, 0.15f);
                case DialogueEmotion.Pain: return new Color(0.7f, 0.45f, 0.95f);
                default: return new Color(0.85f, 0.85f, 0.92f);
            }
        }

        /// <summary>
        /// Couleur d'un monde ramenée à la page noire : rouge, jaune ou papier (les teintes d'origine, violet, cyan, ne sont
        /// pas dans la palette de la planche).
        /// </summary>
        public static Color UniverseColor(StoryUniverse universe) => OnBlackPage(UniverseHue(universe));

        /// <summary>Couleur quelconque ramenée à la palette, lisible sur la page noire (l'encre devient papier).</summary>
        public static Color OnBlackPage(Color c)
        {
            MangaRole role = MangaTheme.RoleOf(c);
            return role == MangaRole.Ink || role == MangaRole.Tone ? MangaTheme.Paper : MangaTheme.Fill(role);
        }

        static Color UniverseHue(StoryUniverse universe)
        {
            switch (universe)
            {
                case StoryUniverse.Ambre: return ToColor(Roster.UniverseColor(Universe.Ambre));
                case StoryUniverse.Lanternes: return ToColor(Roster.UniverseColor(Universe.Lanternes));
                case StoryUniverse.Cloches: return ToColor(Roster.UniverseColor(Universe.Cloches));
                case StoryUniverse.Marees: return ToColor(Roster.UniverseColor(Universe.Marees));
                default: return ToColor(Roster.UniverseColor(Universe.Original));
            }
        }

        public static string UniverseName(StoryUniverse universe)
        {
            switch (universe)
            {
                case StoryUniverse.Ambre: return "Cimes d'Ambre";
                case StoryUniverse.Lanternes: return "Val des Lanternes";
                case StoryUniverse.Cloches: return "Cité des Cloches";
                case StoryUniverse.Marees: return "Archipel des Marées";
                default: return "Le Noyau";
            }
        }

        public static string KindLabel(TechniqueDef def)
        {
            if (def == null) return "";
            switch (def.Kind)
            {
                case TechniqueKind.Projectile: return "Projectile";
                case TechniqueKind.Zone: return "Zone";
                default: return def.Teleport ? "Téléportation" : "Ruée";
            }
        }

        /// <summary>Initiale d'un nom pour la pastille de portrait.</summary>
        public static string Initial(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            foreach (char c in name)
                if (char.IsLetter(c)) return char.ToUpperInvariant(c).ToString();
            return name.Substring(0, 1);
        }

        static Sprite MakeCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f - 1f, c = size * 0.5f - 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
