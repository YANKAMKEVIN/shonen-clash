using ShonenClash.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Ui
{
    /// <summary>
    /// Bloc d'un combattant en haut de l'écran : pastille de portrait + nom, barre de PV (avec traînée de dégâts),
    /// pastilles de manches gagnées, énergie, jauge d'ultime en 3 crans (s'allume pleine), jauge de garde discrète,
    /// compteur de combo + rang sur le côté. Le côté (gauche / droite) est celui de la mise en page, pas forcément celui du slot :
    /// <see cref="SetSide"/> reconstruit le bloc de l'autre côté (miroir PvP, voir <c>HudController.SetLocalSlot</c>).
    /// <see cref="SetScale"/> rétrécit le bloc depuis son coin d'écran quand la largeur disponible est faible (4:3).
    /// Aucune allocation par frame.
    /// </summary>
    public sealed class FighterPanel
    {
        static readonly Color EnergyColor = new Color(0.35f, 0.85f, 1f);
        static readonly Color UltiOff = new Color(0.55f, 0.45f, 0.2f);
        static readonly Color UltiOn = new Color(1f, 0.82f, 0.2f);
        static readonly Color PipOff = new Color(0f, 0f, 0f, 0.55f);
        static readonly Color PipOn = new Color(1f, 0.8f, 0.2f);

        static string[] _comboTexts;

        /// <summary>Largeur utile du bloc depuis le bord de l'écran (portrait + barre de PV), en unités du canvas de référence.</summary>
        public const float ContentWidth = 830f;

        readonly FighterController _fighter;
        readonly RectTransform _parent;
        readonly int _roundsToWin;
        bool _right;
        float _scale = 1f;
        Image _hp, _hpTrail, _energy, _guard, _guardBg;
        readonly Image[] _ulti = new Image[3];
        Image[] _pips;
        Text _comboCount, _comboRank;
        float _trail = 1f;
        int _wins = -1;
        int _comboShown = -1;
        ComboRank _rankShown = (ComboRank)(-1);
        float _comboHold;
        bool _ultiFull;
        float _guardAlpha = -1f;

        public RectTransform Root { get; private set; }
        /// <summary>Vrai si le bloc est dessiné au bord droit de l'écran.</summary>
        public bool OnRight => _right;

        public FighterPanel(RectTransform parent, FighterController fighter, bool right, int roundsToWin)
        {
            _fighter = fighter;
            _parent = parent;
            _roundsToWin = Mathf.Clamp(roundsToWin, 1, 5);
            _right = right;
            if (_comboTexts == null)
            {
                _comboTexts = new string[100];
                for (int i = 0; i < _comboTexts.Length; i++) _comboTexts[i] = i + " COUPS";
            }
            Build(parent, _roundsToWin);
        }

        /// <summary>Place le bloc au bord gauche ou droit (reconstruit si le côté change ; sans effet sinon).</summary>
        public void SetSide(bool right)
        {
            if (right == _right && Root != null) return;
            int index = Root != null ? Root.GetSiblingIndex() : 0;
            if (Root != null) Object.Destroy(Root.gameObject);
            if (_comboCount != null) Object.Destroy(_comboCount.gameObject);
            if (_comboRank != null) Object.Destroy(_comboRank.gameObject);
            _right = right;
            // Les caches d'affichage repartent de zéro : le prochain Update réécrit tout.
            _trail = _fighter != null ? _fighter.HpRatio : 1f;
            _wins = -1;
            _comboShown = -1;
            _rankShown = (ComboRank)(-1);
            _comboHold = 0f;
            _ultiFull = false;
            _guardAlpha = -1f;
            Build(_parent, _roundsToWin);
            Root.SetSiblingIndex(index);
        }

        /// <summary>Échelle du bloc depuis son coin d'écran (1 = taille de référence).</summary>
        public void SetScale(float scale)
        {
            _scale = Mathf.Clamp(scale, 0.5f, 1f);
            ApplyScale();
        }

        void ApplyScale()
        {
            var v = new Vector3(_scale, _scale, 1f);
            if (Root != null) Root.localScale = v;
            if (_comboCount != null) _comboCount.rectTransform.localScale = v;
            if (_comboRank != null) _comboRank.rectTransform.localScale = v;
        }

        void Build(RectTransform parent, int roundsToWin)
        {
            Vector2 anchor = _right ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            float sx = _right ? -1f : 1f;
            Root = HudKit.Rect(parent, _right ? "PanelB" : "PanelA", anchor, Vector2.zero, new Vector2(900f, 200f));
            Color ui = _fighter != null ? _fighter.UiColor : Color.white;
            string name = _fighter != null ? _fighter.DisplayName : "?";

            // Portrait : pastille de couleur + initiale.
            Image portrait = HudKit.Image(Root, "Portrait", ui, anchor, new Vector2(30f * sx, -26f), new Vector2(92f, 92f), HudKit.Circle);
            HudKit.Image(portrait.transform, "Rim", new Color(0f, 0f, 0f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f), HudKit.Ring);
            string initial = string.IsNullOrEmpty(name) ? "?" : char.ToUpperInvariant(name[0]).ToString();
            HudKit.Text(portrait.transform, "Initial", initial, 52, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f), null, true);

            float x0 = 138f * sx;
            // PV : traînée claire derrière le remplissage.
            _hp = HudKit.Bar(Root, "HP", anchor, new Vector2(x0, -30f), new Vector2(680f, 36f), ui, !_right);
            _hpTrail = HudKit.Image(_hp.transform.parent, "HP_Trail", new Color(1f, 0.95f, 0.85f, 0.85f), new Vector2(0.5f, 0.5f), Vector2.zero, ((RectTransform)_hp.transform).sizeDelta);
            _hpTrail.type = Image.Type.Filled;
            _hpTrail.fillMethod = Image.FillMethod.Horizontal;
            _hpTrail.fillOrigin = _hp.fillOrigin;
            _hpTrail.transform.SetSiblingIndex(0);

            TextAnchor align = _right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            HudKit.Text(Root, "Name", name, 30, align, anchor, new Vector2(x0, -72f), new Vector2(420f, 36f), null, true);

            // Manches gagnées : pastilles au bout de la barre.
            _pips = new Image[roundsToWin];
            for (int i = 0; i < roundsToWin; i++)
            {
                float px = (138f + 680f - 14f - i * 34f) * sx;
                _pips[i] = HudKit.Image(Root, "Pip" + i, PipOff, anchor, new Vector2(px, -76f), new Vector2(26f, 26f), HudKit.Circle, new Vector2(0.5f, 1f));
            }

            _energy = HudKit.Bar(Root, "Energy", anchor, new Vector2(x0, -114f), new Vector2(420f, 16f), EnergyColor, !_right, 2f);
            _guardBg = HudKit.Image(Root, "Guard_Bg", new Color(0f, 0f, 0f, 0.5f), anchor, new Vector2((138f + 440f) * sx, -118f), new Vector2(150f, 8f));
            _guard = HudKit.Image(_guardBg.transform, "Guard", new Color(0.75f, 0.9f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(146f, 4f));
            _guard.type = Image.Type.Filled;
            _guard.fillMethod = Image.FillMethod.Horizontal;
            _guard.fillOrigin = _right ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
            _guard.fillAmount = 0f;

            for (int i = 0; i < 3; i++)
            {
                float ux = (138f + i * 128f) * sx;
                _ulti[i] = HudKit.Bar(Root, "Ulti" + i, anchor, new Vector2(ux, -140f), new Vector2(120f, 14f), UltiOff, !_right, 2f);
                _ulti[i].fillAmount = 0f;
            }
            HudKit.Text(Root, "UltiLabel", "ULTIME", 20, align, anchor, new Vector2((138f + 3 * 128f + 6f) * sx, -136f), new Vector2(120f, 22f), new Color(1f, 0.9f, 0.6f, 0.8f), true);

            // Combo : sur le côté, à mi-hauteur.
            Vector2 side = _right ? new Vector2(1f, 0.5f) : new Vector2(0f, 0.5f);
            _comboCount = HudKit.Text(parent, _right ? "ComboB" : "ComboA", "", 64, _right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                side, new Vector2(60f * sx, 190f), new Vector2(520f, 80f), new Color(1f, 0.95f, 0.8f), true);
            _comboRank = HudKit.Text(parent, _right ? "RankB" : "RankA", "", 96, _right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                side, new Vector2(60f * sx, 100f), new Vector2(200f, 110f), UltiOn, true);
            _comboCount.canvasRenderer.SetAlpha(0f);
            _comboRank.canvasRenderer.SetAlpha(0f);
            ApplyScale();
        }

        /// <summary>Fin de combo : affiche le total et le rang pendant un moment.</summary>
        public void ShowComboResult(int hits, ComboRank rank)
        {
            if (hits < 2) return;
            SetCombo(hits, rank);
            _comboHold = 1.4f;
        }

        public void Update(float unscaledDt, int wins)
        {
            if (_fighter == null) return;
            float hp = _fighter.HpRatio;
            _hp.fillAmount = hp;
            if (hp > _trail) _trail = hp;
            else if (_trail > hp) _trail = Mathf.MoveTowards(_trail, hp, unscaledDt * (_trail - hp > 0.2f ? 0.6f : 0.35f));
            _hpTrail.fillAmount = _trail;
            _energy.fillAmount = _fighter.EnergyRatio;

            // Ultime : 3 crans ; tous dorés et pulsants quand la jauge est pleine.
            float g = _fighter.UltimateGauge;
            for (int i = 0; i < 3; i++) _ulti[i].fillAmount = Mathf.Clamp01(g - i);
            bool full = _fighter.UltimateReady;
            if (full != _ultiFull)
            {
                _ultiFull = full;
                for (int i = 0; i < 3; i++)
                {
                    _ulti[i].color = full ? UltiOn : UltiOff;
                    _ulti[i].canvasRenderer.SetColor(Color.white);
                }
            }
            if (full)
            {
                float p = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 9f);
                for (int i = 0; i < 3; i++) _ulti[i].canvasRenderer.SetColor(new Color(p, p, p, 1f));
            }

            // Garde : n'apparaît que lorsqu'elle se remplit.
            float guard = _fighter.GuardRatio;
            _guard.fillAmount = guard;
            float ga = guard > 0.01f ? 1f : 0f;
            if (ga != _guardAlpha)
            {
                _guardAlpha = ga;
                _guardBg.canvasRenderer.SetAlpha(ga);
                _guard.canvasRenderer.SetAlpha(ga);
            }

            if (wins != _wins)
            {
                _wins = wins;
                for (int i = 0; i < _pips.Length; i++) _pips[i].color = i < wins ? PipOn : PipOff;
            }

            // Combo en cours (compteur de l'attaquant), sinon résultat affiché un moment puis fondu.
            int count = _fighter.ComboCount;
            if (count >= 2)
            {
                SetCombo(count, _fighter.ComboRank);
                _comboHold = 0.6f;
            }
            else if (_comboHold > 0f)
            {
                _comboHold -= unscaledDt;
                float a = Mathf.Clamp01(_comboHold / 0.3f);
                _comboCount.canvasRenderer.SetAlpha(a);
                _comboRank.canvasRenderer.SetAlpha(a);
            }
        }

        void SetCombo(int hits, ComboRank rank)
        {
            if (hits != _comboShown)
            {
                _comboShown = hits;
                _comboCount.text = hits < _comboTexts.Length ? _comboTexts[hits] : _comboTexts[_comboTexts.Length - 1];
            }
            if (rank != _rankShown)
            {
                _rankShown = rank;
                _comboRank.text = RankText(rank);
                _comboRank.color = RankColor(rank);
            }
            _comboCount.canvasRenderer.SetAlpha(1f);
            _comboRank.canvasRenderer.SetAlpha(rank == ComboRank.None ? 0f : 1f);
        }

        public static string RankText(ComboRank r)
        {
            switch (r)
            {
                case ComboRank.D: return "D";
                case ComboRank.C: return "C";
                case ComboRank.B: return "B";
                case ComboRank.A: return "A";
                case ComboRank.S: return "S";
                default: return string.Empty;
            }
        }

        public static Color RankColor(ComboRank r)
        {
            switch (r)
            {
                case ComboRank.S: return new Color(1f, 0.85f, 0.2f);
                case ComboRank.A: return new Color(1f, 0.45f, 0.3f);
                case ComboRank.B: return new Color(0.6f, 0.5f, 1f);
                case ComboRank.C: return new Color(0.4f, 0.85f, 1f);
                default: return new Color(0.85f, 0.85f, 0.85f);
            }
        }
    }
}
