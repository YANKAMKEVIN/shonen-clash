using ShonenClash.Core;
using ShonenClash.Core.Ux;
using ShonenClash.Game.Combat;
using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Ui
{
    /// <summary>
    /// Bloc d'un combattant en haut de l'écran : pastille de portrait + nom, barre de PV (avec traînée de dégâts),
    /// pastilles de manches gagnées, énergie, jauge d'ultime en 3 crans (s'allume pleine), jauge de garde discrète,
    /// compteur de combo + rang sur le côté, et l'état des formes du héros : pastilles « É » (forme libérée) et « A » (buff
    /// d'aura) près du nom avec un anneau de temps restant, barres de temps restant sous le portrait (secondes affichées),
    /// liseré violet clair du portrait en forme finale. Le côté (gauche / droite) est celui de la mise en page, pas forcément celui du slot :
    /// <see cref="SetSide"/> reconstruit le bloc de l'autre côté (miroir PvP, voir <c>HudController.SetLocalSlot</c>).
    /// <see cref="SetScale"/> rétrécit le bloc depuis son coin d'écran quand la largeur disponible est faible (4:3).
    /// PV critiques (<see cref="LowHealth"/>) : la barre vire au rouge et bat au rythme d'un cœur.
    /// Aucune allocation par frame.
    /// </summary>
    public sealed class FighterPanel
    {
        // Planche manga : encre et papier, une seule couleur par combattant (rouge à gauche, jaune à droite, voir MangaPalette).
        static readonly Color EnergyColor = MangaTheme.Ink;
        static readonly Color UltiOff = MangaTheme.ToneMid;
        static readonly Color UltiOn = MangaTheme.Yellow;
        static readonly Color PipOff = new Color(1f, 1f, 1f, 0.9f);
        static readonly Color RimNormal = new Color(0f, 0f, 0f, 0f);
        static readonly Color HpCritical = MangaTheme.Red;

        /// <summary>Indicateur d'une forme temporaire : pastille près du nom (lettre + anneau) et barre sous le portrait.</summary>
        sealed class FormIndicator
        {
            public RectTransform Badge;
            public Image BadgeRing;
            public Image Bar;
            public RectTransform BarRoot;
            public Text Seconds;
            public bool Shown;
            public int SecondsShown = -1;
        }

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
        bool _critical;
        Color _hpColor = Color.white;
        Color _pipOn = MangaTheme.Yellow;

        // Formes du héros : forme libérée (index 0, « É »), buff d'aura (index 1, « A »), liseré de forme finale.
        readonly FormIndicator[] _forms = new FormIndicator[2];
        Image _portraitRim;
        float _nameWidth;
        int _finalShown = -1;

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
            _finalShown = -1;
            _critical = false;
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
            Color ui = MangaTheme.FighterColor(_fighter != null ? _fighter.Slot : (_right ? 1 : 0));
            _pipOn = ui;
            string name = _fighter != null ? _fighter.DisplayName : "?";

            // Portrait : case de manga à la couleur du combattant, initiale lettrée, légère inclinaison.
            Image portrait = HudKit.Image(Root, "Portrait", ui, anchor, new Vector2(30f * sx, -26f), new Vector2(92f, 92f), MangaTheme.Frame);
            portrait.type = Image.Type.Sliced; portrait.pixelsPerUnitMultiplier = 1.6f;
            MangaTheme.Tilt(portrait.rectTransform, _right ? 3f : -3f);
            MangaTheme.HardShadow(portrait.rectTransform, new Vector2(6f * sx, -6f));
            _portraitRim = HudKit.Image(portrait.transform, "Rim", RimNormal, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(108f, 108f), HudKit.Ring);
            string initial = string.IsNullOrEmpty(name) ? "?" : char.ToUpperInvariant(name[0]).ToString();
            Text init = HudKit.Text(portrait.transform, "Initial", initial, 60, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(92f, 92f), MangaTheme.Ink, false);
            HudKit.Display(init, FontStyle.Bold);

            float x0 = 138f * sx;
            // PV : traînée claire derrière le remplissage.
            _hp = HudKit.Bar(Root, "HP", anchor, new Vector2(x0, -30f), new Vector2(680f, 36f), ui, !_right);
            _hpColor = ui;
            _hpTrail = HudKit.Image(_hp.transform.parent, "HP_Trail", MangaTheme.ToneMid, new Vector2(0.5f, 0.5f), Vector2.zero, ((RectTransform)_hp.transform).sizeDelta);
            _hpTrail.type = Image.Type.Filled;
            _hpTrail.fillMethod = Image.FillMethod.Horizontal;
            _hpTrail.fillOrigin = _hp.fillOrigin;
            _hpTrail.transform.SetSiblingIndex(1);   // au-dessus de la piste de papier, sous le remplissage
            // Trame sur la barre de PV : la couleur du combattant devient une couleur imprimée.
            RawImage hpTone = MangaTheme.ToneFill(_hp.transform, "Tone", new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.22f), 10f, ((RectTransform)_hp.transform).sizeDelta);
            hpTone.rectTransform.anchorMax = new Vector2(1f, 0.45f);

            TextAnchor align = _right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            Text nameText = HudKit.Text(Root, "Name", name.ToUpperInvariant(), 30, align, anchor, new Vector2(x0, -72f), new Vector2(420f, 36f), null, true);
            HudKit.Display(nameText, FontStyle.Bold);
            _nameWidth = Mathf.Clamp(nameText.preferredWidth, 40f, 380f);

            // Manches gagnées : pastilles au bout de la barre.
            _pips = new Image[roundsToWin];
            for (int i = 0; i < roundsToWin; i++)
            {
                float px = (138f + 680f - 14f - i * 34f) * sx;
                _pips[i] = HudKit.Image(Root, "Pip" + i, PipOff, anchor, new Vector2(px, -72f), new Vector2(38f, 38f), MangaTheme.Burst, new Vector2(0.5f, 1f));
            }

            _energy = HudKit.Bar(Root, "Energy", anchor, new Vector2(x0, -114f), new Vector2(420f, 16f), EnergyColor, !_right, 2f);
            _guardBg = HudKit.Image(Root, "Guard_Bg", new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.7f), anchor, new Vector2((138f + 440f) * sx, -118f), new Vector2(150f, 8f));
            _guard = HudKit.Image(_guardBg.transform, "Guard", MangaTheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(146f, 4f));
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
            HudKit.Text(Root, "UltiLabel", "ULTIME", 20, align, anchor, new Vector2((138f + 3 * 128f + 6f) * sx, -136f), new Vector2(120f, 22f), MangaTheme.Paper, true);

            // Formes du héros (cachées tant qu'elles sont inactives).
            _forms[0] = BuildForm(anchor, sx, "Released", "É", MangaTheme.Paper);
            _forms[1] = BuildForm(anchor, sx, "Aura", "A", MangaTheme.Yellow);

            // Combo : sur le côté, à mi-hauteur.
            Vector2 side = _right ? new Vector2(1f, 0.5f) : new Vector2(0f, 0.5f);
            _comboCount = HudKit.Text(parent, _right ? "ComboB" : "ComboA", "", 64, _right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                side, new Vector2(60f * sx, 190f), new Vector2(520f, 80f), MangaTheme.Paper, true);
            _comboRank = HudKit.Text(parent, _right ? "RankB" : "RankA", "", 96, _right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                side, new Vector2(60f * sx, 100f), new Vector2(200f, 110f), UltiOn, true);
            HudKit.Display(_comboCount, FontStyle.Bold);
            HudKit.Display(_comboRank, FontStyle.Bold);
            _comboCount.canvasRenderer.SetAlpha(0f);
            _comboRank.canvasRenderer.SetAlpha(0f);
            ApplyScale();
        }

        /// <summary>Pastille (cercle coloré + lettre + anneau de temps restant) et barre de temps sous le portrait d'une forme.</summary>
        FormIndicator BuildForm(Vector2 anchor, float sx, string id, string letter, Color color)
        {
            var f = new FormIndicator();
            Image badge = HudKit.Image(Root, "Form" + id, new Color(color.r * 0.35f, color.g * 0.35f, color.b * 0.35f, 0.92f), anchor,
                Vector2.zero, new Vector2(36f, 36f), HudKit.Circle, new Vector2(0.5f, 0.5f));
            f.Badge = badge.rectTransform;
            f.BadgeRing = HudKit.Image(badge.transform, "Ring", color, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f), HudKit.Ring);
            f.BadgeRing.type = Image.Type.Filled;
            f.BadgeRing.fillMethod = Image.FillMethod.Radial360;
            f.BadgeRing.fillOrigin = (int)Image.Origin360.Top;
            f.BadgeRing.fillClockwise = false;
            HudKit.Text(badge.transform, "Letter", letter, 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(36f, 36f), Color.white, true);

            // Barre sous le portrait (largeur du portrait), secondes restantes par-dessus.
            f.Bar = HudKit.Bar(Root, "FormBar" + id, anchor, Vector2.zero, new Vector2(92f, 18f), color, !_right, 2f);
            f.BarRoot = (RectTransform)f.Bar.transform.parent;
            f.Seconds = HudKit.Text(f.BarRoot, "Seconds", "", 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(92f, 18f), Color.white, true);
            f.Badge.gameObject.SetActive(false);
            f.BarRoot.gameObject.SetActive(false);
            return f;
        }

        /// <summary>
        /// Range les indicateurs actifs (une fois par apparition / disparition) : pastilles à la suite du nom, barres empilées sous
        /// le portrait, dans l'ordre forme libérée puis aura.
        /// </summary>
        void LayoutForms()
        {
            float sx = _right ? -1f : 1f;
            int n = 0;
            for (int i = 0; i < _forms.Length; i++)
            {
                FormIndicator f = _forms[i];
                if (f == null || !f.Shown) continue;
                f.Badge.anchoredPosition = new Vector2((138f + _nameWidth + 30f + n * 46f) * sx, -90f);
                f.BarRoot.anchoredPosition = new Vector2(30f * sx, -126f - n * 22f);
                n++;
            }
        }

        void UpdateForms()
        {
            bool relayout = false;
            relayout |= UpdateForm(_forms[0], _fighter.IsReleased, _fighter.ReleasedRatio, _fighter.ReleasedTimeLeft);
            relayout |= UpdateForm(_forms[1], _fighter.AuraActive, _fighter.AuraRatio, _fighter.AuraTimeLeft);
            if (relayout) LayoutForms();

            // Forme finale : liseré du portrait violet clair, légèrement pulsé (couleur du CanvasRenderer, sans reconstruction).
            int final = _fighter.HasFinalForm ? 1 : 0;
            if (final != _finalShown)
            {
                _finalShown = final;
                _portraitRim.color = final == 1 ? Visual.CharacterLook.HeroForms.FinalAura : RimNormal;
                _portraitRim.canvasRenderer.SetColor(Color.white);
            }
            if (final == 1)
            {
                float p = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 3f);
                _portraitRim.canvasRenderer.SetColor(new Color(p, p, p, 1f));
            }
        }

        /// <summary>Met à jour un indicateur ; renvoie vrai s'il vient d'apparaître ou de disparaître (mise en page à refaire).</summary>
        static bool UpdateForm(FormIndicator f, bool active, float ratio, float secondsLeft)
        {
            if (f == null) return false;
            bool changed = active != f.Shown;
            if (changed)
            {
                f.Shown = active;
                f.Badge.gameObject.SetActive(active);
                f.BarRoot.gameObject.SetActive(active);
                f.SecondsShown = -1;
            }
            if (!active) return changed;
            f.BadgeRing.fillAmount = ratio;
            f.Bar.fillAmount = ratio;
            int secs = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft));
            if (secs != f.SecondsShown)
            {
                f.SecondsShown = secs;
                f.Seconds.text = HudKit.Number(secs);
            }
            return changed;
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

            // PV critiques : barre rouge (changement de couleur une seule fois), battement par la couleur du CanvasRenderer.
            bool critical = LowHealth.IsCritical(_critical, hp);
            if (critical != _critical)
            {
                _critical = critical;
                _hp.color = critical ? (_hpColor == HpCritical ? MangaTheme.Yellow : HpCritical) : _hpColor;
                _hp.canvasRenderer.SetColor(Color.white);
            }
            if (critical && FeelSettings.MotionAllowed)
            {
                float p = 0.62f + 0.38f * LowHealth.BeatShape(Time.unscaledTime / LowHealth.BeatPeriod(hp));
                _hp.canvasRenderer.SetColor(new Color(p, p, p, 1f));   // sombre au repos, vif à chaque battement
            }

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

            UpdateForms();

            if (wins != _wins)
            {
                _wins = wins;
                for (int i = 0; i < _pips.Length; i++) _pips[i].color = i < wins ? _pipOn : PipOff;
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
