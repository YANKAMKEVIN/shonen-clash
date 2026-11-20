using ShonenClash.Core;
using ShonenClash.Core.Ux;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace ShonenClash.Game.Ui
{
    /// <summary>
    /// Contrôles tactiles (GDD 3.2, paysage) : stick flottant à gauche ; à droite ATK (gros), DASH, GARDE, T1 T2 T3
    /// (libellé court de la technique effective + coût, grisés si l'énergie manque ; la lame libérée du héros affiche
    /// « Libérer » puis « Onde » en forme libérée), ULTI (anneau de progression, s'allume plein).
    /// Chaque bouton émule un contrôle de la manette virtuelle (chemins de <see cref="PlayerIntentSource"/>).
    /// Taille et écartement × <c>HudController.ButtonScale</c> ; <c>HudController.ButtonsOnLeft</c> donne l'image miroir
    /// (boutons à gauche, stick à droite, <see cref="TouchLayout"/>). Mise à jour sans allocation : les couleurs ne changent
    /// qu'au changement d'état.
    /// Retour au toucher (<see cref="TouchFeedback"/>) : un bouton enfoncé rétrécit et son liseré s'éclaircit, avec un tic de
    /// vibration ; une technique ou un ultime indisponible répond par une petite secousse et un son sourd.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        static readonly Color AtkColor = new Color(0.95f, 0.3f, 0.2f, 0.78f);
        static readonly Color DashColor = new Color(0.25f, 0.6f, 1f, 0.75f);
        static readonly Color GuardColor = new Color(0.3f, 0.9f, 0.9f, 0.75f);
        static readonly Color Disabled = new Color(0.35f, 0.35f, 0.4f, 0.45f);
        static readonly Color UltiIdle = new Color(0.25f, 0.22f, 0.15f, 0.7f);
        static readonly Color UltiReady = new Color(1f, 0.82f, 0.2f, 0.95f);
        static readonly Color RimPressed = new Color(1f, 1f, 1f, 0.95f);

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
            public Text Letter;            // libellé court de la technique (initiale ou mot)
            public int LetterSize;         // taille de police d'une initiale
            public Text Cost;
            public TechniqueDef Shown;
            public Image Glow;             // halo de disponibilité (ressenti)
            public float Pulse;            // temps restant de la pulsation
            public int Affordable = -1;    // -1 inconnu, 0 non, 1 oui
            public bool Bound;
        }

        FighterController _fighter;
        readonly TechButton[] _tech = new TechButton[3];
        Image _ultiBg, _ultiFill;
        Text _ultiLabel;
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
            Image baseImg = HudKit.Image(zone, "StickBase", new Color(1f, 1f, 1f, 0.22f), new Vector2(TouchLayout.StickAnchorX(_left), 0f), rest, new Vector2(260f, 260f) * s, HudKit.Ring, new Vector2(0.5f, 0.5f));
            Image fill = HudKit.Image(baseImg.transform, "StickFill", new Color(1f, 1f, 1f, 0.08f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250f, 250f) * s, HudKit.Circle);
            Image knob = HudKit.Image(baseImg.transform, "StickKnob", new Color(1f, 1f, 1f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f) * s, HudKit.Circle);
            _ = fill;
            var stick = zone.gameObject.AddComponent<FloatingStick>();
            stick.Zone = zone;
            stick.Base = (RectTransform)baseImg.transform;
            stick.Knob = (RectTransform)knob.transform;
            stick.Range = 100f * s;
            stick.SetRest(rest);
            stick.controlPath = PlayerIntentSource.StickPath;

            // --- Boutons (coin bas droit, ou bas gauche pour gaucher), positions = centre relatif au coin -----
            Vector2 br = Corner;
            _atk = MakeButton(root, "ATK", "ATK", PlayerIntentSource.AttackPath, At(-330f, 320f, s), 230f * s, AtkColor, 46);
            _atkGlow = MakeGlow(_atk.transform, 230f * s);
            MakeButton(root, "DASH", "DASH", PlayerIntentSource.DashPath, At(-300f, 110f, s), 160f * s, DashColor, 34);
            MakeButton(root, "GARDE", "GARDE", PlayerIntentSource.GuardPath, At(-490f, 110f, s), 160f * s, GuardColor, 32);
            _tech[0] = MakeTech(root, 0, PlayerIntentSource.Technique1Path, At(-380f, 540f, s), 140f * s);
            _tech[1] = MakeTech(root, 1, PlayerIntentSource.Technique2Path, At(-170f, 480f, s), 140f * s);
            _tech[2] = MakeTech(root, 2, PlayerIntentSource.Technique3Path, At(-110f, 300f, s), 140f * s);

            float ulti = 150f * s;
            _ultiBg = HudKit.Image(root, "ULTI", UltiIdle, br, At(-110f, 110f, s), new Vector2(ulti, ulti), HudKit.Circle, new Vector2(0.5f, 0.5f));
            _ultiBg.raycastTarget = true;
            _ultiFill = HudKit.Image(_ultiBg.transform, "Gauge", UltiReady, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ulti, ulti), HudKit.Ring);
            _ultiFill.type = Image.Type.Filled;
            _ultiFill.fillMethod = Image.FillMethod.Radial360;
            _ultiFill.fillOrigin = (int)Image.Origin360.Top;
            _ultiFill.fillClockwise = true;
            _ultiFill.fillAmount = 0f;
            _ultiLabel = HudKit.Text(_ultiBg.transform, "Label", "ULTI", Mathf.RoundToInt(34 * s), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ulti, ulti), new Color(1f, 1f, 1f, 0.55f), true);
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

        Image MakeButton(RectTransform root, string name, string label, string path, Vector2 center, float size, Color color, int font)
        {
            Image img = HudKit.Image(root, name, color, Corner, center, new Vector2(size, size), HudKit.Circle, new Vector2(0.5f, 0.5f));
            img.raycastTarget = true;
            Image rim = HudKit.Image(img.transform, "Rim", new Color(1f, 1f, 1f, 0.35f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), HudKit.Ring);
            float s = size / 160f;
            HudKit.Text(img.transform, "Label", label, Mathf.RoundToInt(font * Mathf.Clamp(s, 0.7f, 1.4f)), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), null, true);
            var b = img.gameObject.AddComponent<OnScreenButton>();
            b.controlPath = path;
            AddPad(img, rim);
            return img;
        }

        TechButton MakeTech(RectTransform root, int slot, string path, Vector2 center, float size)
        {
            var t = new TechButton();
            t.Image = HudKit.Image(root, "T" + (slot + 1), Disabled, Corner, center, new Vector2(size, size), HudKit.Circle, new Vector2(0.5f, 0.5f));
            t.Image.raycastTarget = true;
            Image rim = HudKit.Image(t.Image.transform, "Rim", new Color(1f, 1f, 1f, 0.3f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), HudKit.Ring);
            float k = size / 140f;
            t.LetterSize = Mathf.RoundToInt(48 * k);
            t.Letter = HudKit.Text(t.Image.transform, "Letter", "T" + (slot + 1), t.LetterSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f * k), new Vector2(size, size), null, true);
            t.Cost = HudKit.Text(t.Image.transform, "Cost", "", Mathf.RoundToInt(24 * k), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -34f * k), new Vector2(size, 30f * k), new Color(1f, 1f, 1f, 0.85f), true);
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
            Image g = HudKit.Image(button, "Glow", Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size) * 1.14f, HudKit.Ring);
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
            // Technique effective (FighterController.GetTechnique) : la lame libérée du héros passe de « Libérer » (45) à
            // « Onde » (35) pendant la forme libérée, et inversement. Texte reconstruit seulement quand la technique change.
            TechniqueDef def = _fighter.GetTechnique(slot);
            if (!t.Bound || def != t.Shown)
            {
                bool swapped = t.Bound && t.Shown != null && def != null && t.Shown.Id == def.Id;
                t.Bound = true;
                t.Shown = def;
                t.Affordable = -1;
                if (def == null)
                {
                    t.Letter.text = "—";
                    t.Letter.fontSize = t.LetterSize;
                    t.Cost.text = string.Empty;
                }
                else
                {
                    string label = ShortLabel(def);
                    t.Letter.text = label;
                    // Une initiale garde sa grande taille ; un mot est réduit pour tenir dans le bouton.
                    t.Letter.fontSize = label.Length <= 2 ? t.LetterSize : Mathf.RoundToInt(t.LetterSize * (label.Length <= 5 ? 0.6f : 0.5f));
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
            // L'onde de la forme libérée prend le bleu spirituel de la lame.
            Color tint = def != null && def.Id == HeroTechniques.ReleasedBlade && _fighter.IsReleased
                ? Visual.CharacterLook.HeroForms.SpiritBlue : _energy;
            t.Image.color = affordable == 1 ? new Color(tint.r, tint.g, tint.b, 0.8f) : Disabled;
            t.Letter.color = affordable == 1 ? Color.white : new Color(1f, 1f, 1f, 0.4f);
        }

        /// <summary>
        /// Libellé court d'une technique (au plus ~9 caractères) : noms choisis pour les techniques du héros, sinon premier mot du
        /// nom affiché, abrégé s'il est trop long. Appelé seulement quand la technique d'un bouton change.
        /// </summary>
        static string ShortLabel(TechniqueDef def)
        {
            if (ReferenceEquals(def, HeroTechniques.BladeRelease)) return "Libérer";
            switch (def.Id)
            {
                case HeroTechniques.ReleasedBlade: return "Onde";
                case HeroTechniques.CoreShot: return "Tir";
                case HeroTechniques.CoreStrike: return "Frappe";
                case HeroTechniques.KiTeleport: return "Téléport";
                case HeroTechniques.KiAura: return "Aura";
                case HeroTechniques.NinjaClones: return "Clones";
                case HeroTechniques.FruitAbility: return "Fruit";
            }
            string n = string.IsNullOrEmpty(def.DisplayName) ? def.Id : def.DisplayName;
            if (string.IsNullOrEmpty(n)) return "T";
            int space = n.IndexOf(' ');
            if (space > 0) n = n.Substring(0, space);
            return n.Length > 9 ? n.Substring(0, 8) + "." : n;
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
                _ultiLabel.color = ready == 1 ? Color.white : new Color(1f, 1f, 1f, 0.55f);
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
