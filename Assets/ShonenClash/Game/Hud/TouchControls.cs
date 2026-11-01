using ShonenClash.Core;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace ShonenClash.Game.Ui
{
    /// <summary>
    /// Contrôles tactiles (GDD 3.2, paysage) : stick flottant à gauche ; à droite ATK (gros), DASH, GARDE, T1 T2 T3
    /// (icône = initiale de la technique + coût, grisés si l'énergie manque), ULTI (anneau de progression, s'allume plein).
    /// Chaque bouton émule un contrôle de la manette virtuelle (chemins de <see cref="PlayerIntentSource"/>).
    /// Taille et écartement × <c>HudController.ButtonScale</c>. Mise à jour sans allocation : les couleurs ne changent
    /// qu'au changement d'état.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        static readonly Color AtkColor = new Color(0.95f, 0.3f, 0.2f, 0.78f);
        static readonly Color DashColor = new Color(0.25f, 0.6f, 1f, 0.75f);
        static readonly Color GuardColor = new Color(0.3f, 0.9f, 0.9f, 0.75f);
        static readonly Color Disabled = new Color(0.35f, 0.35f, 0.4f, 0.45f);
        static readonly Color UltiIdle = new Color(0.25f, 0.22f, 0.15f, 0.7f);
        static readonly Color UltiReady = new Color(1f, 0.82f, 0.2f, 0.95f);

        sealed class TechButton
        {
            public Image Image;
            public Text Letter;
            public Text Cost;
            public TechniqueDef Shown;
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

        public static TouchControls Build(RectTransform parent, FighterController fighter, float scale)
        {
            var root = HudKit.Stretch(parent, "Touch");
            var tc = root.gameObject.AddComponent<TouchControls>();
            tc._fighter = fighter;
            tc._energy = fighter != null ? fighter.UiColor : Color.white;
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
            // --- Stick flottant : zone gauche de l'écran ---------------------------
            var zone = HudKit.Rect(root, "StickZone", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            zone.anchorMin = Vector2.zero;
            zone.anchorMax = new Vector2(0.42f, 0.78f);
            zone.offsetMin = Vector2.zero;
            zone.offsetMax = Vector2.zero;
            var hit = zone.gameObject.AddComponent<Image>();
            hit.sprite = HudKit.White;
            // Transparente mais rendue (sans cullTransparentMesh) : le GraphicRaycaster ignore les graphiques non dessinés.
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;

            Vector2 rest = new Vector2(250f, 230f) * s;
            Image baseImg = HudKit.Image(zone, "StickBase", new Color(1f, 1f, 1f, 0.22f), Vector2.zero, rest, new Vector2(260f, 260f) * s, HudKit.Ring, new Vector2(0.5f, 0.5f));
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

            // --- Boutons (coin bas droite), positions = centre relatif au coin -----
            Vector2 br = new Vector2(1f, 0f);
            MakeButton(root, "ATK", "ATK", PlayerIntentSource.AttackPath, new Vector2(-330f, 320f) * s, 230f * s, AtkColor, 46);
            MakeButton(root, "DASH", "DASH", PlayerIntentSource.DashPath, new Vector2(-300f, 110f) * s, 160f * s, DashColor, 34);
            MakeButton(root, "GARDE", "GARDE", PlayerIntentSource.GuardPath, new Vector2(-490f, 110f) * s, 160f * s, GuardColor, 32);
            _tech[0] = MakeTech(root, 0, PlayerIntentSource.Technique1Path, new Vector2(-380f, 540f) * s, 140f * s);
            _tech[1] = MakeTech(root, 1, PlayerIntentSource.Technique2Path, new Vector2(-170f, 480f) * s, 140f * s);
            _tech[2] = MakeTech(root, 2, PlayerIntentSource.Technique3Path, new Vector2(-110f, 300f) * s, 140f * s);

            float ulti = 150f * s;
            _ultiBg = HudKit.Image(root, "ULTI", UltiIdle, br, new Vector2(-110f, 110f) * s, new Vector2(ulti, ulti), HudKit.Circle, new Vector2(0.5f, 0.5f));
            _ultiBg.raycastTarget = true;
            _ultiFill = HudKit.Image(_ultiBg.transform, "Gauge", UltiReady, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ulti, ulti), HudKit.Ring);
            _ultiFill.type = Image.Type.Filled;
            _ultiFill.fillMethod = Image.FillMethod.Radial360;
            _ultiFill.fillOrigin = (int)Image.Origin360.Top;
            _ultiFill.fillClockwise = true;
            _ultiFill.fillAmount = 0f;
            _ultiLabel = HudKit.Text(_ultiBg.transform, "Label", "ULTI", Mathf.RoundToInt(34 * s), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ulti, ulti), new Color(1f, 1f, 1f, 0.55f), true);
            var ub = _ultiBg.gameObject.AddComponent<OnScreenButton>();
            ub.controlPath = PlayerIntentSource.UltimatePath;
        }

        Image MakeButton(RectTransform root, string name, string label, string path, Vector2 center, float size, Color color, int font)
        {
            Image img = HudKit.Image(root, name, color, new Vector2(1f, 0f), center, new Vector2(size, size), HudKit.Circle, new Vector2(0.5f, 0.5f));
            img.raycastTarget = true;
            HudKit.Image(img.transform, "Rim", new Color(1f, 1f, 1f, 0.35f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), HudKit.Ring);
            float s = size / 160f;
            HudKit.Text(img.transform, "Label", label, Mathf.RoundToInt(font * Mathf.Clamp(s, 0.7f, 1.4f)), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), null, true);
            var b = img.gameObject.AddComponent<OnScreenButton>();
            b.controlPath = path;
            return img;
        }

        TechButton MakeTech(RectTransform root, int slot, string path, Vector2 center, float size)
        {
            var t = new TechButton();
            t.Image = HudKit.Image(root, "T" + (slot + 1), Disabled, new Vector2(1f, 0f), center, new Vector2(size, size), HudKit.Circle, new Vector2(0.5f, 0.5f));
            t.Image.raycastTarget = true;
            HudKit.Image(t.Image.transform, "Rim", new Color(1f, 1f, 1f, 0.3f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), HudKit.Ring);
            float k = size / 140f;
            t.Letter = HudKit.Text(t.Image.transform, "Letter", "T" + (slot + 1), Mathf.RoundToInt(48 * k), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f * k), new Vector2(size, size), null, true);
            t.Cost = HudKit.Text(t.Image.transform, "Cost", "", Mathf.RoundToInt(24 * k), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -34f * k), new Vector2(size, 30f * k), new Color(1f, 1f, 1f, 0.85f), true);
            var b = t.Image.gameObject.AddComponent<OnScreenButton>();
            b.controlPath = path;
            return t;
        }

        void LateUpdate()
        {
            if (_fighter == null) return;
            for (int i = 0; i < _tech.Length; i++) RefreshTech(_tech[i], i);
            RefreshUlti();
        }

        void RefreshTech(TechButton t, int slot)
        {
            TechniqueDef def = _fighter.GetTechnique(slot);
            if (!t.Bound || def != t.Shown)
            {
                t.Bound = true;
                t.Shown = def;
                t.Affordable = -1;
                if (def == null)
                {
                    t.Letter.text = "—";
                    t.Cost.text = string.Empty;
                }
                else
                {
                    string n = string.IsNullOrEmpty(def.DisplayName) ? def.Id : def.DisplayName;
                    t.Letter.text = string.IsNullOrEmpty(n) ? "T" : char.ToUpperInvariant(n[0]).ToString();
                    t.Cost.text = HudKit.Number(Mathf.RoundToInt(_fighter.TechniqueCost(slot)));
                }
            }
            int affordable = def != null && _fighter.TechniqueAffordable(slot) ? 1 : 0;
            if (affordable == t.Affordable) return;
            t.Affordable = affordable;
            t.Image.color = affordable == 1 ? new Color(_energy.r, _energy.g, _energy.b, 0.8f) : Disabled;
            t.Letter.color = affordable == 1 ? Color.white : new Color(1f, 1f, 1f, 0.4f);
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
}
