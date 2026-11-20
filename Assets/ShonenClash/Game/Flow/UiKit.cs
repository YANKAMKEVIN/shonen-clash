using System;
using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Game.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Boîte à outils uGUI du menu (style anime : cadres à coins taillés, typographie à l'impact), entièrement par code :
    /// aucun sprite importé, tous les sprites sont générés une fois. Les tailles sont données en unités du Canvas
    /// (référence 1920×1080) ; toute zone tactile fait au moins <see cref="MinTouch"/> (96 px, environ 9–11 mm sur un
    /// téléphone de 6 pouces).
    /// </summary>
    public static class UiKit
    {
        /// <summary>Hauteur tactile minimale (px du Canvas de référence).</summary>
        public const float MinTouch = 96f;

        // ------------------------------------------------------------------ palette

        public static readonly Color Ink = new Color(0.04f, 0.05f, 0.10f, 1f);
        public static readonly Color Panel = new Color(0.08f, 0.09f, 0.17f, 0.94f);
        public static readonly Color PanelLight = new Color(0.15f, 0.17f, 0.29f, 0.96f);
        public static readonly Color Accent = new Color(0.97f, 0.36f, 0.14f, 1f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 1f);
        public static readonly Color Cyan = new Color(0.25f, 0.85f, 1f, 1f);
        public static readonly Color Good = new Color(0.25f, 0.78f, 0.38f, 1f);
        public static readonly Color Danger = new Color(0.86f, 0.17f, 0.22f, 1f);
        public static readonly Color Neutral = new Color(0.22f, 0.25f, 0.40f, 1f);
        public static readonly Color TextMain = Color.white;
        public static readonly Color TextDim = new Color(0.72f, 0.77f, 0.90f, 1f);
        static readonly Color Invisible = new Color(1f, 1f, 1f, 0.01f);   // zone cliquable sans rendu visible

        public static Font Font => MenuShell.DefaultFont;

        /// <summary>
        /// Passe un texte en police d'affichage (<see cref="MenuShell.DisplayFont"/>) : titres, bandeaux, gros chiffres.
        /// La police a déjà son caractère : le style redevient normal. Si elle manque, le texte garde la police sobre avec
        /// <paramref name="fallbackStyle"/> (l'ancien rendu).
        /// </summary>
        public static void Display(Text t, FontStyle fallbackStyle = FontStyle.BoldAndItalic)
        {
            if (t == null) return;
            if (MenuShell.HasDisplayFont)
            {
                t.font = MenuShell.DisplayFont;
                t.fontStyle = FontStyle.Normal;
            }
            else t.fontStyle = fallbackStyle;
        }

        public static Color ToColor(RgbColor c) => new Color(c.R, c.G, c.B, 1f);

        // ------------------------------------------------------------------ sprites procéduraux

        static Sprite _cutFill, _cutRing, _circle, _soft;

        /// <summary>Rectangle à coins taillés (haut gauche et bas droit larges, les deux autres petits), 9-slice.</summary>
        public static Sprite CutFill => _cutFill != null ? _cutFill : (_cutFill = MakeCut(false));
        /// <summary>Contour seul du même rectangle (9-slice), à superposer à <see cref="CutFill"/>.</summary>
        public static Sprite CutRing => _cutRing != null ? _cutRing : (_cutRing = MakeCut(true));
        /// <summary>Disque plein antialiasé.</summary>
        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeCircle(128, false));
        /// <summary>Halo doux (alpha décroissant du centre vers le bord).</summary>
        public static Sprite Soft => _soft != null ? _soft : (_soft = MakeCircle(128, true));

        const int CutSize = 48;
        const float CutBig = 14f, CutSmall = 4f, RingWidth = 3.5f, CutBorder = 18f;

        static Sprite MakeCut(bool ring)
        {
            int s = CutSize;
            var px = new Color32[s * s];
            const float s2 = 1.41421356f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = Mathf.Min(Mathf.Min(fx, s - fx), Mathf.Min(fy, s - fy));
                    d = Mathf.Min(d, (fx + (s - fy) - CutBig) / s2);          // haut gauche
                    d = Mathf.Min(d, ((s - fx) + fy - CutBig) / s2);          // bas droit
                    d = Mathf.Min(d, ((s - fx) + (s - fy) - CutSmall) / s2);  // haut droit
                    d = Mathf.Min(d, (fx + fy - CutSmall) / s2);              // bas gauche
                    float a = Mathf.Clamp01(d + 0.5f);
                    if (ring) a *= 1f - Mathf.Clamp01(d - RingWidth + 0.5f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = ring ? "UiCutRing" : "UiCutFill" };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(CutBorder, CutBorder, CutBorder, CutBorder));
        }

        static Sprite MakeCircle(int size, bool soft)
        {
            var px = new Color32[size * size];
            float r = size * 0.5f - 1f, c = size * 0.5f - 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = soft ? Mathf.Pow(Mathf.Clamp01(1f - dist / (size * 0.5f)), 2f) : Mathf.Clamp01(r - dist + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = soft ? "UiSoft" : "UiCircle" };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // ------------------------------------------------------------------ rectangles

        public static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Rectangle qui remplit son parent (marges optionnelles : gauche, bas, droite, haut).</summary>
        public static RectTransform Stretch(Transform parent, string name, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Rectangle ancré sur une fraction du parent (anchorMin/Max en 0–1) avec des marges en pixels.</summary>
        public static RectTransform Anchored(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Rectangle de taille fixe, ancre = pivot (comme le HUD) ; <paramref name="pos"/> relatif à l'ancre.</summary>
        public static RectTransform Place(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Ligne d'une pile verticale tirée du haut : fraction horizontale 0–1 du parent, y = décalage depuis le haut.</summary>
        public static RectTransform TopRow(Transform parent, string name, float xMin, float xMax, float yFromTop, float height)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = new Vector2(xMin, 1f); rt.anchorMax = new Vector2(xMax, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, -(yFromTop + height)); rt.offsetMax = new Vector2(0f, -yFromTop);
            return rt;
        }

        // ------------------------------------------------------------------ images et textes

        public static Image Fill(Transform parent, string name, Color color, bool raycast = false)
        {
            RectTransform rt = Stretch(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>Panneau à coins taillés, avec contour optionnel (enfant « Border »).</summary>
        public static Image Panel9(Transform parent, string name, Color fill, bool border = true, Color? borderColor = null)
        {
            RectTransform rt = NewRect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = CutFill; img.type = Image.Type.Sliced; img.color = fill;
            img.raycastTarget = false;
            if (border)
            {
                var b = Fill(rt, "Border", borderColor ?? Color.Lerp(fill, Color.white, 0.35f));
                b.sprite = CutRing; b.type = Image.Type.Sliced;
            }
            return img;
        }

        public static Image Disc(Transform parent, string name, Color color, float size)
        {
            RectTransform rt = NewRect(parent, name);
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Circle; img.color = color; img.raycastTarget = false;
            return img;
        }

        /// <summary>Texte standard (ombre portée), qui remplit son parent. Ne bloque pas les touches.</summary>
        public static Text Label(Transform parent, string name, string text, int size, TextAnchor align = TextAnchor.MiddleCenter, Color? color = null, FontStyle style = FontStyle.Normal)
        {
            RectTransform rt = Stretch(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.text = text;
            t.color = color ?? TextMain;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        /// <summary>Titre à l'impact : police d'affichage (gras italique en repli), contour sombre épais et ombre portée.</summary>
        public static Text Title(Transform parent, string name, string text, int size, Color? color = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Text t = Label(parent, name, text, size, align, color ?? TextMain, FontStyle.BoldAndItalic);
            Display(t);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            Shadow old = t.GetComponent<Shadow>();
            if (old != null) UnityEngine.Object.Destroy(old);
            var outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.02f, 0.08f, 0.95f);
            outline.effectDistance = new Vector2(Mathf.Max(3f, size * 0.035f), -Mathf.Max(3f, size * 0.035f));
            var drop = t.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.55f);
            drop.effectDistance = new Vector2(size * 0.05f, -size * 0.07f);
            return t;
        }

        // ------------------------------------------------------------------ widgets

        /// <summary>Bouton animé à coins taillés. La taille et la position sont à régler sur <see cref="UiButton.Rect"/>.</summary>
        public static UiButton Button(Transform parent, string name, string text, Color color, Action onClick, int fontSize = 40, SfxId sfx = SfxId.UiTap)
        {
            RectTransform rt = NewRect(parent, name);
            var fill = rt.gameObject.AddComponent<Image>();
            fill.sprite = CutFill; fill.type = Image.Type.Sliced;
            var border = Fill(rt, "Border", Color.white);
            border.sprite = CutRing; border.type = Image.Type.Sliced;
            Text label = Label(rt, "Label", text, fontSize, TextAnchor.MiddleCenter, TextMain, FontStyle.BoldAndItalic);
            label.rectTransform.offsetMin = new Vector2(12f, 4f); label.rectTransform.offsetMax = new Vector2(-12f, -4f);
            var b = rt.gameObject.AddComponent<UiButton>();
            b.Init(fill, border, label, color, onClick, sfx);
            return b;
        }

        /// <summary>Interrupteur Oui/Non sur une ligne (libellé à gauche). Hauteur conseillée : 96.</summary>
        public static UiToggle Toggle(Transform parent, string name, string label, bool value, Action<bool> onChanged)
        {
            UiButton row = Button(parent, name, string.Empty, PanelLight, null, 36);
            Text l = Label(row.transform, "Caption", label, 36, TextAnchor.MiddleLeft, TextMain, FontStyle.Bold);
            l.rectTransform.offsetMin = new Vector2(28f, 0f); l.rectTransform.offsetMax = new Vector2(-260f, 0f);
            RectTransform sw = Place(row.transform, "Switch", new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(190f, 60f));
            var swImg = sw.gameObject.AddComponent<Image>();
            swImg.sprite = CutFill; swImg.type = Image.Type.Sliced; swImg.raycastTarget = false;
            Text swText = Label(sw, "State", "OUI", 32, TextAnchor.MiddleCenter, TextMain, FontStyle.Bold);
            var t = row.gameObject.AddComponent<UiToggle>();
            t.Init(row, swImg, swText, value, onChanged);
            return t;
        }

        /// <summary>Curseur sur une ligne (libellé à gauche, valeur à droite). Hauteur conseillée : 96.</summary>
        public static UiSlider Slider(Transform parent, string name, string label, float min, float max, float value, bool wholeNumbers, Func<float, string> format, Action<float> onChanged, Action onReleased = null)
        {
            Image bg = Panel9(parent, name, PanelLight);
            RectTransform row = bg.rectTransform;
            Text cap = Label(row, "Caption", label, 34, TextAnchor.MiddleLeft, TextMain, FontStyle.Bold);
            cap.rectTransform.anchorMin = new Vector2(0f, 0f); cap.rectTransform.anchorMax = new Vector2(0.32f, 1f);
            cap.rectTransform.offsetMin = new Vector2(28f, 0f); cap.rectTransform.offsetMax = Vector2.zero;
            Text val = Label(row, "Value", string.Empty, 34, TextAnchor.MiddleRight, Gold, FontStyle.Bold);
            val.rectTransform.anchorMin = new Vector2(0.84f, 0f); val.rectTransform.anchorMax = new Vector2(1f, 1f);
            val.rectTransform.offsetMin = Vector2.zero; val.rectTransform.offsetMax = new Vector2(-24f, 0f);

            // Zone du curseur : toute la hauteur de la ligne reste tactile.
            RectTransform zone = Anchored(row, "Slider", new Vector2(0.34f, 0f), new Vector2(0.83f, 1f));
            var hit = zone.gameObject.AddComponent<Image>();
            hit.color = Invisible;
            RectTransform track = Anchored(zone, "Track", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), 30f, -11f, 30f, -11f);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = CutFill; trackImg.type = Image.Type.Sliced; trackImg.color = new Color(0.02f, 0.03f, 0.08f, 0.9f); trackImg.raycastTarget = false;
            RectTransform fillArea = Anchored(zone, "FillArea", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), 30f, -11f, 30f, -11f);
            RectTransform fill = NewRect(fillArea, "Fill");
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.sizeDelta = Vector2.zero;
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = CutFill; fillImg.type = Image.Type.Sliced; fillImg.color = Accent; fillImg.raycastTarget = false;
            RectTransform handleArea = Stretch(zone, "HandleArea", 30f, 0f, 30f, 0f);
            RectTransform handle = NewRect(handleArea, "Handle");
            handle.sizeDelta = new Vector2(46f, 72f);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = CutFill; handleImg.type = Image.Type.Sliced; handleImg.color = Color.white;
            var ring = Fill(handle, "Border", Gold);
            ring.sprite = CutRing; ring.type = Image.Type.Sliced;

            var s = zone.gameObject.AddComponent<Slider>();
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = handleImg;
            s.transition = Selectable.Transition.None;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = max; s.wholeNumbers = wholeNumbers;
            var u = zone.gameObject.AddComponent<UiSlider>();
            u.Init(s, val, format, onChanged, onReleased);
            u.Row = row;
            u.SetValue(value, false);
            return u;
        }

        /// <summary>Choix exclusif (segments). Chaque segment fait au moins 96 de haut : hauteur conseillée 96.</summary>
        public static UiChoice Choice(Transform parent, string name, string[] labels, int selected, Action<int> onChanged, int fontSize = 30, Color? color = null)
        {
            RectTransform root = NewRect(parent, name);
            var c = root.gameObject.AddComponent<UiChoice>();
            c.Init(labels, selected, onChanged, fontSize, color ?? Neutral);
            return c;
        }

        /// <summary>Liste verticale défilante au doigt. Ajouter les lignes avec <see cref="UiList.AddItem"/>.</summary>
        public static UiList ScrollList(Transform parent, string name, float spacing = 14f, float padding = 6f)
        {
            RectTransform root = Stretch(parent, name);
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = Invisible;
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = Stretch(root, "Viewport");
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = NewRect(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero; content.offsetMax = Vector2.zero;
            var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 60f;
            scroll.decelerationRate = 0.135f;
            return new UiList { Scroll = scroll, Content = content };
        }

        /// <summary>Message bref en bas de l'écran (disparaît seul).</summary>
        public static void Toast(Transform parent, string text, float seconds = 2.2f)
        {
            Image bg = Panel9(parent, "Toast", new Color(0.05f, 0.06f, 0.14f, 0.96f), true, Gold);
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 90f); rt.sizeDelta = new Vector2(900f, 100f);
            Label(rt, "Text", text, 36, TextAnchor.MiddleCenter, TextMain, FontStyle.Bold);
            var t = rt.gameObject.AddComponent<UiToast>();
            t.Init(bg, seconds);
        }
    }

    // ---------------------------------------------------------------------- composants

    /// <summary>
    /// Bouton à coins taillés : léger rebond au toucher, état sélectionné (cadre doré), état grisé, son d'interface.
    /// Le clic est déclenché au relâchement sur le bouton (pas pendant un défilement).
    /// </summary>
    public sealed class UiButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Action OnClick;
        public SfxId Sfx = SfxId.UiTap;
        public bool PlaySound = true;

        Image _fill, _border;
        Text _label;
        RectTransform _rt;
        Color _base, _accent;
        bool _hasAccent, _selected, _interactable = true, _pressed;
        float _scale = 1f;

        public RectTransform Rect => _rt;
        public Text Label => _label;
        public bool Selected => _selected;
        public bool Interactable => _interactable;

        internal void Init(Image fill, Image border, Text label, Color color, Action onClick, SfxId sfx)
        {
            _fill = fill; _border = border; _label = label; _base = color; OnClick = onClick; Sfx = sfx;
            _rt = (RectTransform)transform;
            Refresh();
        }

        public void SetText(string text) { if (_label != null) _label.text = text; }
        public void SetBaseColor(Color c) { _base = c; Refresh(); }
        /// <summary>Couleur du cadre quand le bouton n'est pas sélectionné (par défaut : teinte du fond éclaircie).</summary>
        public void SetAccent(Color c) { _accent = c; _hasAccent = true; Refresh(); }
        public void SetSelected(bool selected) { if (_selected == selected) return; _selected = selected; Refresh(); }
        public void SetInteractable(bool interactable) { if (_interactable == interactable) return; _interactable = interactable; _pressed = false; Refresh(); }

        void Refresh()
        {
            if (_fill == null) return;
            if (!_interactable)
            {
                _fill.color = new Color(0.16f, 0.17f, 0.22f, 0.9f);
                _border.color = new Color(0.4f, 0.42f, 0.5f, 0.8f);
                if (_label != null) _label.color = new Color(1f, 1f, 1f, 0.4f);
                return;
            }
            _fill.color = _selected ? Color.Lerp(_base, Color.white, 0.16f) : _base;
            _border.color = _selected ? UiKit.Gold : _hasAccent ? _accent : Color.Lerp(_base, Color.white, 0.55f);
            if (_label != null) _label.color = UiKit.TextMain;
        }

        public void OnPointerDown(PointerEventData e) { if (_interactable) _pressed = true; }
        public void OnPointerUp(PointerEventData e) { _pressed = false; }
        public void OnPointerExit(PointerEventData e) { _pressed = false; }

        public void OnPointerClick(PointerEventData e)
        {
            if (!_interactable) return;
            if (PlaySound) AudioDirector.Sfx(Sfx, 0.9f, 0f);
            OnClick?.Invoke();
        }

        void OnDisable() { _pressed = false; _scale = 1f; if (_rt != null) _rt.localScale = Vector3.one; }

        void Update()
        {
            float target = !_interactable ? 1f : _pressed ? 0.94f : _selected ? 1.025f : 1f;
            if (Mathf.Abs(_scale - target) < 0.0005f)
            {
                if (_scale != target) { _scale = target; _rt.localScale = new Vector3(_scale, _scale, 1f); }
                return;
            }
            _scale += (target - _scale) * Mathf.Min(1f, Time.unscaledDeltaTime * 18f);
            _rt.localScale = new Vector3(_scale, _scale, 1f);
        }
    }

    /// <summary>Interrupteur Oui/Non (créé par <see cref="UiKit.Toggle"/>).</summary>
    public sealed class UiToggle : MonoBehaviour
    {
        public Action<bool> OnChanged;
        UiButton _row;
        Image _switch;
        Text _state;
        bool _value;

        public bool Value => _value;
        public RectTransform Rect => _row.Rect;

        internal void Init(UiButton row, Image sw, Text state, bool value, Action<bool> onChanged)
        {
            _row = row; _switch = sw; _state = state; _value = value; OnChanged = onChanged;
            row.OnClick = Flip;
            Apply();
        }

        void Flip()
        {
            _value = !_value;
            Apply();
            OnChanged?.Invoke(_value);
        }

        /// <summary>Change la valeur ; <paramref name="notify"/> déclenche <see cref="OnChanged"/>.</summary>
        public void SetValue(bool value, bool notify = false)
        {
            if (_value == value) return;
            _value = value;
            Apply();
            if (notify) OnChanged?.Invoke(_value);
        }

        void Apply()
        {
            _switch.color = _value ? UiKit.Good : new Color(0.3f, 0.32f, 0.42f, 1f);
            _state.text = _value ? "OUI" : "NON";
        }
    }

    /// <summary>Curseur (créé par <see cref="UiKit.Slider"/>) : onChanged à chaque valeur, onReleased au relâchement.</summary>
    public sealed class UiSlider : MonoBehaviour, IPointerUpHandler
    {
        public RectTransform Row;
        Slider _slider;
        Text _valueText;
        Func<float, string> _format;
        Action<float> _onChanged;
        Action _onReleased;
        bool _silent;

        public float Value => _slider.value;

        internal void Init(Slider slider, Text valueText, Func<float, string> format, Action<float> onChanged, Action onReleased)
        {
            _slider = slider; _valueText = valueText; _format = format; _onChanged = onChanged; _onReleased = onReleased;
            _slider.onValueChanged.AddListener(OnValue);
        }

        void OnValue(float v)
        {
            if (_format != null) _valueText.text = _format(v);
            if (!_silent) _onChanged?.Invoke(v);
        }

        public void SetValue(float v, bool notify)
        {
            _silent = !notify;
            _slider.value = v;
            _silent = false;
            if (_format != null) _valueText.text = _format(_slider.value);
        }

        public void OnPointerUp(PointerEventData e) { _onReleased?.Invoke(); }
    }

    /// <summary>Choix exclusif en segments (créé par <see cref="UiKit.Choice"/>).</summary>
    public sealed class UiChoice : MonoBehaviour
    {
        public Action<int> OnChanged;
        UiButton[] _buttons;
        int _value;

        public int Value => _value;
        public RectTransform Rect => (RectTransform)transform;

        internal void Init(string[] labels, int selected, Action<int> onChanged, int fontSize, Color color)
        {
            OnChanged = onChanged;
            _value = Mathf.Clamp(selected, 0, labels.Length - 1);
            _buttons = new UiButton[labels.Length];
            float step = 1f / labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                UiButton b = UiKit.Button(transform, "Seg" + i, labels[i], color, () => Select(index, true), fontSize);
                b.Rect.anchorMin = new Vector2(i * step, 0f); b.Rect.anchorMax = new Vector2((i + 1) * step, 1f);
                b.Rect.offsetMin = new Vector2(i == 0 ? 0f : 5f, 0f); b.Rect.offsetMax = new Vector2(i == labels.Length - 1 ? 0f : -5f, 0f);
                b.SetSelected(i == _value);
                _buttons[i] = b;
            }
        }

        void Select(int index, bool notify)
        {
            if (index == _value) return;
            _value = index;
            for (int i = 0; i < _buttons.Length; i++) _buttons[i].SetSelected(i == _value);
            if (notify) OnChanged?.Invoke(_value);
        }

        public void SetValue(int index, bool notify = false) { Select(Mathf.Clamp(index, 0, _buttons.Length - 1), notify); }
    }

    /// <summary>Liste verticale défilante (créée par <see cref="UiKit.ScrollList"/>).</summary>
    public sealed class UiList
    {
        public ScrollRect Scroll;
        public RectTransform Content;

        /// <summary>Ajoute une ligne de hauteur fixe ; le contenu de la ligne se construit dans le rectangle renvoyé.</summary>
        public RectTransform AddItem(string name, float height)
        {
            RectTransform rt = UiKit.NewRect(Content, name);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height; le.preferredHeight = height;
            return rt;
        }

        public void ScrollToTop() { Scroll.verticalNormalizedPosition = 1f; }
    }

    /// <summary>Message temporaire : se fond puis se détruit.</summary>
    public sealed class UiToast : MonoBehaviour
    {
        Image _bg;
        CanvasGroup _group;
        float _left;

        internal void Init(Image bg, float seconds)
        {
            _bg = bg; _left = seconds;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
        }

        void Update()
        {
            _left -= Time.unscaledDeltaTime;
            if (_left < 0.4f) _group.alpha = Mathf.Max(0f, _left / 0.4f);
            if (_left <= 0f) Destroy(gameObject);
        }
    }

    // ---------------------------------------------------------------------- fenêtres modales

    /// <summary>Bouton d'une fenêtre modale. Un clic ferme la fenêtre puis appelle <see cref="OnClick"/>.</summary>
    public readonly struct UiModalButton
    {
        public readonly string Text;
        public readonly Color Color;
        public readonly Action OnClick;
        public UiModalButton(string text, Color color, Action onClick) { Text = text; Color = color; OnClick = onClick; }
    }

    /// <summary>Fenêtres modales empilables (confirmation, résumé). Le bouton Retour ferme la plus haute.</summary>
    public static class UiModal
    {
        static readonly List<GameObject> Open = new List<GameObject>();

        public static bool HasOpen
        {
            get
            {
                for (int i = Open.Count - 1; i >= 0; i--) if (Open[i] == null) Open.RemoveAt(i);
                return Open.Count > 0;
            }
        }

        /// <summary>À appeler quand la scène change (les objets sont détruits).</summary>
        public static void Reset() { Open.Clear(); }

        public static void CloseTop()
        {
            if (!HasOpen) return;
            GameObject go = Open[Open.Count - 1];
            Open.RemoveAt(Open.Count - 1);
            UnityEngine.Object.Destroy(go);
        }

        public static GameObject Show(RectTransform parent, string title, string body, Color titleColor, params UiModalButton[] buttons)
        {
            var dim = UiKit.Fill(parent, "Modal", new Color(0f, 0f, 0f, 0.74f), true);
            dim.transform.SetAsLastSibling();
            int lines = 1;
            for (int i = 0; i < body.Length; i++) if (body[i] == '\n') lines++;
            float height = 150f + lines * 54f + 150f;
            RectTransform box = UiKit.Place(dim.transform, "Box", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, height));
            var boxImg = box.gameObject.AddComponent<Image>();
            boxImg.sprite = UiKit.CutFill; boxImg.type = Image.Type.Sliced; boxImg.color = UiKit.Panel;
            var ring = UiKit.Fill(box, "Border", titleColor);
            ring.sprite = UiKit.CutRing; ring.type = Image.Type.Sliced;

            Text t = UiKit.Title(box, "Title", title, 64, titleColor, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = new Vector2(0f, 1f); t.rectTransform.anchorMax = new Vector2(1f, 1f);
            t.rectTransform.pivot = new Vector2(0.5f, 1f);
            t.rectTransform.offsetMin = new Vector2(30f, -140f); t.rectTransform.offsetMax = new Vector2(-30f, -20f);

            Text b = UiKit.Label(box, "Body", body, 38, TextAnchor.UpperCenter, UiKit.TextMain);
            b.rectTransform.offsetMin = new Vector2(50f, 150f); b.rectTransform.offsetMax = new Vector2(-50f, -145f);

            int n = Mathf.Max(1, buttons.Length);
            for (int i = 0; i < buttons.Length; i++)
            {
                UiModalButton def = buttons[i];
                GameObject captured = dim.gameObject;
                UiButton btn = UiKit.Button(box, "Btn" + i, def.Text, def.Color, () =>
                {
                    Open.Remove(captured);
                    UnityEngine.Object.Destroy(captured);
                    def.OnClick?.Invoke();
                }, 38, i == 0 && n > 1 ? SfxId.UiBack : SfxId.UiConfirm);
                float step = 1f / n;
                btn.Rect.anchorMin = new Vector2(i * step, 0f); btn.Rect.anchorMax = new Vector2((i + 1) * step, 0f);
                btn.Rect.pivot = new Vector2(0.5f, 0f);
                btn.Rect.offsetMin = new Vector2(i == 0 ? 40f : 12f, 30f); btn.Rect.offsetMax = new Vector2(i == n - 1 ? -40f : -12f, 130f);
            }
            Open.Add(dim.gameObject);
            return dim.gameObject;
        }
    }
}
