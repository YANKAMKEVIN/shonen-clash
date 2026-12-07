using ShonenClash.Core;
using ShonenClash.Core.Ux;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Combat;
using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace ShonenClash.Game.Ui
{
    /// <summary>
    /// Contrôles tactiles (GDD 3.2, paysage) : stick flottant à gauche ; à droite ATK (gros), DASH, GARDE, T1 T2 T3
    /// (pictogramme du type de la technique effective + coût, grisés si l'énergie manque ; la lame libérée du héros change
    /// de teinte et pulse en forme libérée), ULTI (anneau de progression, s'allume plein).
    /// Les boutons portent des pictogrammes dessinés par code (<see cref="HudKit.Icon"/>) : poing, éclair, bouclier, étoile,
    /// et boule, onde ou chevrons selon que la technique est un projectile, une zone ou une ruée.
    /// Chaque bouton émule un contrôle de la manette virtuelle (chemins de <see cref="PlayerIntentSource"/>).
    /// Taille et écartement × <c>HudController.ButtonScale</c> ; <c>HudController.ButtonsOnLeft</c> donne l'image miroir
    /// (boutons à gauche, stick à droite, <see cref="TouchLayout"/>). Mise à jour sans allocation : les couleurs ne changent
    /// qu'au changement d'état.
    /// Retour au toucher (<see cref="TouchFeedback"/>) : un bouton enfoncé rétrécit et son liseré s'éclaircit, avec un tic de
    /// vibration ; une technique ou un ultime indisponible répond par une petite secousse et un son sourd.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        // Bulles d'onomatopée de la planche manga : papier et encre, rouge pour l'attaque et l'ultime prêt, jaune à l'appui.
        static readonly Color AtkColor = new Color(MangaTheme.Red.r, MangaTheme.Red.g, MangaTheme.Red.b, 0.94f);
        static readonly Color DashColor = new Color(1f, 1f, 1f, 0.9f);
        static readonly Color GuardColor = new Color(1f, 1f, 1f, 0.9f);
        static readonly Color Disabled = new Color(MangaTheme.ToneMid.r, MangaTheme.ToneMid.g, MangaTheme.ToneMid.b, 0.72f);
        static readonly Color UltiIdle = new Color(1f, 1f, 1f, 0.82f);
        static readonly Color UltiReady = MangaTheme.Red;
        static readonly Color RimPressed = MangaTheme.Yellow;
        static readonly Color RimRest = new Color(MangaTheme.Yellow.r, MangaTheme.Yellow.g, MangaTheme.Yellow.b, 0f);
        static readonly Color IconOn = MangaTheme.Ink;
        static readonly Color IconOff = new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.45f);

        /// <summary>État de toucher d'un bouton : appui en cours, échelle affichée, secousse de refus.</summary>
        sealed class Pad
        {
            public RectTransform Rect;
            public Image Rim;
            public Color RimRest;
            public TouchPress Press;
            public int DownsSeen;
            public bool Lit;
            public float PressScale = 1f;
            public float PulseScale = 1f;
            public float ScaleShown = 1f;
            public float ShakeLeft;
            public Vector2 Home;
            public int TechSlot = -1;      // 0..2 : bouton de technique
            public bool IsUlti;
        }

        sealed class TechButton
        {
            public Image Image;
            public Image Icon;             // pictogramme du type de la technique (projectile, zone, ruée)
            public Text Cost;
            public TechniqueDef Shown;
            public Image Glow;             // halo de disponibilité (ressenti)
            public float Pulse;            // temps restant de la pulsation
            public int Affordable = -1;    // -1 inconnu, 0 non, 1 oui
            public bool Bound;
        }

        FighterController _fighter;
        readonly TechButton[] _tech = new TechButton[3];
        Image _ultiBg, _ultiFill, _ultiIcon;
        int _ultiReady = -1;
        float _ultiShown = -1f;
        Color _energy = Color.white;

        // Retours tactiles (FeelSettings) : pulsation des boutons qui deviennent disponibles, halo ATK en fenêtre d'enchaînement.
        Image _atk, _atkGlow, _ultiGlow;
        float _ultiPulse;
        float _atkGlowShown = -1f;
        readonly System.Collections.Generic.List<Pad> _pads = new System.Collections.Generic.List<Pad>(7);
        readonly Pad[] _techPads = new Pad[3];
        Pad _ultiPad;
        bool _left;                    // disposition pour gaucher : boutons à gauche, stick à droite

        /// <summary>Coin d'écran de la grappe de boutons et position d'un bouton depuis ce coin (référence : droitier).</summary>
        Vector2 Corner => new Vector2(TouchLayout.ButtonAnchorX(_left), 0f);
        Vector2 At(float x, float y, float s) => new Vector2(TouchLayout.ButtonX(x, _left), y) * s;

        public static TouchControls Build(RectTransform parent, FighterController fighter, float scale, bool buttonsOnLeft = false)
        {
            var root = HudKit.Stretch(parent, "Touch");
            var tc = root.gameObject.AddComponent<TouchControls>();
            tc._fighter = fighter;
            tc._energy = fighter != null ? fighter.UiColor : Color.white;
            tc._left = buttonsOnLeft;
            tc.Create(root, Mathf.Clamp(scale, 0.6f, 1.4f));   // au-delà de 1,4 le bouton T1 monterait sur le bloc de PV
            return tc;
        }

        public void SetFighter(FighterController fighter)
        {
            _fighter = fighter;
            _energy = fighter != null ? fighter.UiColor : Color.white;
            for (int i = 0; i < _tech.Length; i++) { _tech[i].Shown = null; _tech[i].Bound = false; _tech[i].Affordable = -1; }
            _ultiReady = -1;
        }

        void Create(RectTransform root, float s)
        {
            // --- Stick flottant : zone gauche de l'écran (droite en disposition pour gaucher) ---
            var zone = HudKit.Rect(root, "StickZone", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            zone.anchorMin = new Vector2(TouchLayout.StickZoneMinX(_left), 0f);
            zone.anchorMax = new Vector2(TouchLayout.StickZoneMaxX(_left), TouchLayout.StickZoneHeight);
            zone.offsetMin = Vector2.zero;
            zone.offsetMax = Vector2.zero;
            var hit = zone.gameObject.AddComponent<Image>();
            hit.sprite = HudKit.White;
            // Transparente mais rendue (sans cullTransparentMesh) : le GraphicRaycaster ignore les graphiques non dessinés.
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;

            Vector2 rest = new Vector2(TouchLayout.StickRestX(250f, _left), 230f) * s;
            Image baseImg = HudKit.Image(zone, "StickBase", new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.55f), new Vector2(TouchLayout.StickAnchorX(_left), 0f), rest, new Vector2(260f, 260f) * s, HudKit.Ring, new Vector2(0.5f, 0.5f));
            Image fill = HudKit.Image(baseImg.transform, "StickFill", new Color(1f, 1f, 1f, 0.16f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250f, 250f) * s, HudKit.Circle);
            MangaTheme.ToneFill(fill.transform, "Tone", new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.35f), 16f, new Vector2(250f, 250f) * s);
            Image knob = HudKit.Image(baseImg.transform, "StickKnob", new Color(1f, 1f, 1f, 0.92f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f) * s, HudKit.Circle);
            HudKit.Image(knob.transform, "Ink", MangaTheme.Ink, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f) * s, HudKit.Ring);
            var stick = zone.gameObject.AddComponent<FloatingStick>();
            stick.Zone = zone;
            stick.Base = (RectTransform)baseImg.transform;
            stick.Knob = (RectTransform)knob.transform;
            stick.Range = 100f * s;
            stick.SetRest(rest);
            stick.controlPath = PlayerIntentSource.StickPath;

            // --- Boutons (coin bas droit, ou bas gauche pour gaucher), positions = centre relatif au coin -----
            Vector2 br = Corner;
            _atk = MakeButton(root, "ATK", ActionIcon.Fist, PlayerIntentSource.AttackPath, At(-330f, 320f, s), 230f * s, AtkColor);
            _atkGlow = MakeGlow(_atk.transform, 230f * s);
            MakeButton(root, "DASH", ActionIcon.Bolt, PlayerIntentSource.DashPath, At(-300f, 110f, s), 160f * s, DashColor);
            MakeButton(root, "GARDE", ActionIcon.Shield, PlayerIntentSource.GuardPath, At(-490f, 110f, s), 160f * s, GuardColor);
            _tech[0] = MakeTech(root, 0, PlayerIntentSource.Technique1Path, At(-380f, 540f, s), 140f * s);
            _tech[1] = MakeTech(root, 1, PlayerIntentSource.Technique2Path, At(-170f, 480f, s), 140f * s);
            _tech[2] = MakeTech(root, 2, PlayerIntentSource.Technique3Path, At(-110f, 300f, s), 140f * s);

            float ulti = 150f * s;
            _ultiBg = HudKit.Image(root, "ULTI", UltiIdle, br, At(-110f, 110f, s), new Vector2(ulti, ulti) * 1.12f, MangaTheme.Burst, new Vector2(0.5f, 0.5f));
            _ultiBg.raycastTarget = true;
            _ultiFill = HudKit.Image(_ultiBg.transform, "Gauge", UltiReady, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ulti, ulti), HudKit.Ring);
            _ultiFill.type = Image.Type.Filled;
            _ultiFill.fillMethod = Image.FillMethod.Radial360;
            _ultiFill.fillOrigin = (int)Image.Origin360.Top;
            _ultiFill.fillClockwise = true;
            _ultiFill.fillAmount = 0f;
            _ultiIcon = HudKit.Image(_ultiBg.transform, "Icon", IconOff, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ulti, ulti) * 0.5f, HudKit.Icon(ActionIcon.Star));
            _ultiGlow = MakeGlow(_ultiBg.transform, ulti);
            var ub = _ultiBg.gameObject.AddComponent<OnScreenButton>();
            ub.controlPath = PlayerIntentSource.UltimatePath;
            // Le liseré de l'ultime est son anneau de jauge : pas d'éclaircissement, seulement l'enfoncement.
            _ultiPad = AddPad(_ultiBg, null);
            _ultiPad.IsUlti = true;
        }

        /// <summary>Enregistre un bouton pour le retour au toucher (à appeler une fois le bouton placé).</summary>
        Pad AddPad(Image button, Image rim)
        {
            var pad = new Pad
            {
                Rect = button.rectTransform,
                Rim = rim,
                RimRest = rim != null ? rim.color : Color.white,
                Press = button.gameObject.AddComponent<TouchPress>(),
                Home = button.rectTransform.anchoredPosition,
            };
            _pads.Add(pad);
            return pad;
        }

        Image MakeButton(RectTransform root, string name, ActionIcon icon, string path, Vector2 center, float size, Color color)
        {
            // Bulle d'onomatopée un peu plus grande que l'ancienne pastille : les pointes débordent, la zone tactile reste la même.
            Image img = HudKit.Image(root, name, color, Corner, center, new Vector2(size, size) * 1.12f, MangaTheme.Burst, new Vector2(0.5f, 0.5f));
            img.raycastTarget = true;
            Image rim = HudKit.Image(img.transform, "Rim", RimRest, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size) * 1.12f, MangaTheme.Burst);
            HudKit.Image(img.transform, "Icon", IconOn, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size) * 0.5f, HudKit.Icon(icon));
            var b = img.gameObject.AddComponent<OnScreenButton>();
            b.controlPath = path;
            AddPad(img, rim);
            return img;
        }

        TechButton MakeTech(RectTransform root, int slot, string path, Vector2 center, float size)
        {
            var t = new TechButton();
            t.Image = HudKit.Image(root, "T" + (slot + 1), Disabled, Corner, center, new Vector2(size, size) * 1.12f, MangaTheme.Burst, new Vector2(0.5f, 0.5f));
            t.Image.raycastTarget = true;
            Image rim = HudKit.Image(t.Image.transform, "Rim", RimRest, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size) * 1.12f, MangaTheme.Burst);
            float k = size / 140f;
            t.Icon = HudKit.Image(t.Image.transform, "Icon", IconOn, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f * k), new Vector2(62f, 62f) * k, HudKit.Icon(ActionIcon.Projectile));
            t.Icon.enabled = false;        // affiché quand une technique est liée (RefreshTech)
            t.Cost = HudKit.Text(t.Image.transform, "Cost", "", Mathf.RoundToInt(26 * k), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -34f * k), new Vector2(size, 30f * k), MangaTheme.Ink, false);
            t.Cost.fontStyle = FontStyle.Bold;
            var b = t.Image.gameObject.AddComponent<OnScreenButton>();
            b.controlPath = path;
            t.Glow = MakeGlow(t.Image.transform, size);
            _techPads[slot] = AddPad(t.Image, rim);
            _techPads[slot].TechSlot = slot;
            return t;
        }

        /// <summary>Halo blanc (anneau) autour d'un bouton, invisible au repos : son alpha s'anime sans reconstruire le canvas.</summary>
        static Image MakeGlow(Transform button, float size)
        {
            Image g = HudKit.Image(button, "Glow", MangaTheme.Yellow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size) * 1.14f, HudKit.Ring);
            g.canvasRenderer.SetAlpha(0f);
            return g;
        }

        void LateUpdate()
        {
            if (_fighter == null) return;
            for (int i = 0; i < _tech.Length; i++) RefreshTech(_tech[i], i);
            RefreshUlti();
            UpdateFeedback(Time.unscaledDeltaTime);
        }

        /// <summary>Pulsations (échelle + halo) et clignotement du halo ATK pendant la fenêtre d'enchaînement.</summary>
        void UpdateFeedback(float dt)
        {
            bool active = FeelSettings.Active;
            for (int i = 0; i < _tech.Length; i++)
            {
                TechButton t = _tech[i];
                if (t.Pulse <= 0f) continue;
                t.Pulse = active ? t.Pulse - dt : 0f;
                _techPads[i].PulseScale = Pulse(t.Glow, t.Pulse, FeelSettings.ButtonPulseSeconds, FeelSettings.ButtonPulseScale);
            }
            if (_ultiPulse > 0f)
            {
                _ultiPulse = active ? _ultiPulse - dt : 0f;
                _ultiPad.PulseScale = Pulse(_ultiGlow, _ultiPulse, FeelSettings.UltiPulseSeconds, FeelSettings.UltiPulseScale);
            }
            for (int i = 0; i < _pads.Count; i++) UpdatePad(_pads[i], dt);

            float glow = 0f;
            if (active && _fighter.ComboChainOpen)
                glow = FeelSettings.ChainBlinkAlpha * (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * FeelSettings.ChainBlinkHz));
            if (Mathf.Abs(glow - _atkGlowShown) > 0.01f)
            {
                _atkGlowShown = glow;
                _atkGlow.canvasRenderer.SetAlpha(glow);
            }
        }

        /// <summary>Règle le halo d'une pulsation et renvoie l'échelle correspondante (appliquée par <see cref="UpdatePad"/>).</summary>
        static float Pulse(Image glow, float left, float total, float maxScale)
        {
            float k = total > 0f ? Mathf.Clamp01(1f - left / total) : 1f;
            float s = left > 0f && FeelSettings.MotionAllowed ? 1f + (maxScale - 1f) * Mathf.Sin(k * Mathf.PI) : 1f;
            if (glow != null) glow.canvasRenderer.SetAlpha(left > 0f ? (1f - k) * 0.9f : 0f);
            return s;
        }

        /// <summary>
        /// Retour au toucher d'un bouton : nouvel appui (tic de vibration, ou refus si la technique ou l'ultime est indisponible),
        /// enfoncement, liseré éclairci, secousse de refus. N'écrit dans le canvas que lorsqu'une valeur change.
        /// </summary>
        void UpdatePad(Pad p, float dt)
        {
            if (p.Press.Downs != p.DownsSeen)
            {
                p.DownsSeen = p.Press.Downs;
                if (IsDenied(p))
                {
                    p.ShakeLeft = TouchFeedback.DeniedSeconds;
                    AudioDirector.Sfx(SfxId.UiDenied, 0.7f, 0f);
                }
                else Haptics.Tap(TouchFeedback.PressHapticMs);
            }

            bool pressed = p.Press.Pressed;
            if (pressed != p.Lit)
            {
                p.Lit = pressed;
                if (p.Rim != null) p.Rim.color = pressed ? RimPressed : p.RimRest;
            }

            p.PressScale = TouchFeedback.StepScale(p.PressScale, pressed, dt);
            float scale = p.PressScale * p.PulseScale;
            if (scale != p.ScaleShown)
            {
                p.ScaleShown = scale;
                p.Rect.localScale = new Vector3(scale, scale, 1f);
            }

            if (p.ShakeLeft > 0f)
            {
                p.ShakeLeft -= dt;
                float x = p.ShakeLeft > 0f && FeelSettings.MotionAllowed ? TouchFeedback.DeniedOffset(TouchFeedback.DeniedSeconds - p.ShakeLeft) : 0f;
                p.Rect.anchoredPosition = new Vector2(p.Home.x + x, p.Home.y);
            }
        }

        /// <summary>Vrai si l'appui ne déclenchera rien : énergie insuffisante pour la technique, jauge d'ultime incomplète.</summary>
        bool IsDenied(Pad p)
        {
            if (p.IsUlti) return _ultiReady == 0;
            return p.TechSlot >= 0 && _tech[p.TechSlot].Affordable == 0;
        }

        void RefreshTech(TechButton t, int slot)
        {
            // Technique effective (FighterController.GetTechnique) : la lame libérée du héros passe de la libération (45) à
            // l'onde (35) pendant la forme libérée, et inversement. Pictogramme et coût refaits seulement quand la technique change.
            TechniqueDef def = _fighter.GetTechnique(slot);
            if (!t.Bound || def != t.Shown)
            {
                bool swapped = t.Bound && t.Shown != null && def != null && t.Shown.Id == def.Id;
                t.Bound = true;
                t.Shown = def;
                t.Affordable = -1;
                t.Icon.enabled = def != null;
                if (def == null) t.Cost.text = "-";
                else
                {
                    t.Icon.sprite = HudKit.Icon(IconShapes.ForTechnique(def.Kind));
                    t.Cost.text = HudKit.Number(Mathf.RoundToInt(_fighter.TechniqueCost(slot)));
                }
                // Changement de forme (même emplacement, autre technique) : pulsation pour attirer l'œil.
                if (swapped && FeelSettings.Active) t.Pulse = FeelSettings.ButtonPulseSeconds;
            }
            int affordable = def != null && _fighter.TechniqueAffordable(slot) ? 1 : 0;
            if (affordable == t.Affordable) return;
            // Devient disponible (et non au premier affichage) : pulsation.
            if (affordable == 1 && t.Affordable == 0 && FeelSettings.Active) t.Pulse = FeelSettings.ButtonPulseSeconds;
            t.Affordable = affordable;
            // Planche manga : technique disponible = bulle de papier, sinon trame grise ; l'onde de la forme libérée en jaune.
            bool released = def != null && def.Id == HeroTechniques.ReleasedBlade && _fighter.IsReleased;
            t.Image.color = affordable == 1 ? (released ? MangaTheme.Yellow : new Color(1f, 1f, 1f, 0.92f)) : Disabled;
            t.Icon.color = affordable == 1 ? IconOn : IconOff;
        }

        void RefreshUlti()
        {
            float gauge = Mathf.Clamp01(_fighter.UltimateGauge / FighterModel.UltimateBarsMax);
            if (Mathf.Abs(gauge - _ultiShown) > 0.004f)
            {
                _ultiShown = gauge;
                _ultiFill.fillAmount = gauge;
            }
            int ready = _fighter.UltimateReady ? 1 : 0;
            if (ready != _ultiReady)
            {
                if (ready == 1 && _ultiReady == 0 && FeelSettings.Active) _ultiPulse = FeelSettings.UltiPulseSeconds;
                _ultiReady = ready;
                _ultiBg.color = ready == 1 ? UltiReady : UltiIdle;
                _ultiIcon.color = ready == 1 ? IconOn : IconOff;
            }
            if (ready == 1)
            {
                // Pulsation sans reconstruction du canvas (couleur du CanvasRenderer).
                float p = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 8f);
                _ultiBg.canvasRenderer.SetColor(new Color(p, p, p, 1f));
            }
            else _ultiBg.canvasRenderer.SetColor(Color.white);
        }
    }

    /// <summary>
    /// Suit l'appui d'un doigt sur un bouton de combat, à côté de l'<c>OnScreenButton</c> du même objet (les deux reçoivent
    /// les événements de pointeur). Lu chaque frame par <see cref="TouchControls"/>, qui anime le bouton.
    /// </summary>
    public sealed class TouchPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        /// <summary>Vrai tant qu'un doigt est posé sur le bouton.</summary>
        public bool Pressed { get; private set; }
        /// <summary>Nombre d'appuis reçus depuis la création (un changement = un nouvel appui).</summary>
        public int Downs { get; private set; }

        public void OnPointerDown(PointerEventData e) { Pressed = true; Downs++; }
        public void OnPointerUp(PointerEventData e) { Pressed = false; }
        void OnDisable() { Pressed = false; }
    }
}
