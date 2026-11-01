using System;
using ShonenClash.Core;
using ShonenClash.Core.Ai;
using ShonenClash.Core.Modes;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Modes
{
    /// <summary>
    /// Pont du mode Entraînement (arène du Noyau) : pas de chrono (masqué), PV infinis des deux côtés (remis au maximum
    /// 2 s après le dernier coup reçu, ou sous la moitié), énergie infinie et jauge d'ultime pleine pour le joueur, contrôles
    /// tactiles toujours visibles. Panneau dépliable en haut : comportement du mannequin (immobile, garde, garde parfaite,
    /// attaque toutes les N s, IA Facile / Normal / Difficile), intervalle, remise en place. Affiche les dégâts du dernier
    /// coup et du combo (événements <see cref="MatchEvent"/>). On quitte par la pause.
    /// </summary>
    public sealed class TrainingBridge : ModeBridge
    {
        const float RefillDelay = 2f;
        const float RefillBelow = 0.5f;
        static readonly string[] BehaviorLabels = { "IMMOBILE", "GARDE", "GARDE PARFAITE", "ATTAQUE", "IA FACILE", "IA NORMAL", "IA DIFFICILE" };
        static readonly float[] Intervals = { 1f, 2f, 3f, 4f };

        TrainingDummyBrain _brain;
        Planar _spawnA, _spawnB;
        readonly float[] _lastHp = new float[2];
        readonly float[] _refillTimer = new float[2];

        // Interface
        UiButton _toggle;
        GameObject _panel;
        readonly UiButton[] _behaviorButtons = new UiButton[BehaviorLabels.Length];
        Text _lastHitText, _comboText;
        string _lastHitLine = "Dernier coup : -";
        string _lastComboLine = "Dernier combo : -";
        int _shownLiveHits = -1;
        float _shownLiveDamage = -1f;

        protected override string QuitTitle => "QUITTER L'ENTRAÎNEMENT ?";
        protected override string QuitBody => "Retour au menu.";

        protected override void OnInit()
        {
            // Manche sans fin : chrono masqué, et un K.O. accidentel relance simplement une manche (positions remises).
            SetRules rules = Match.Set != null ? Match.Set.Rules : null;
            if (rules != null)
            {
                rules.RoundsToWin = 100000;
                rules.MaxRounds = 100000;
                rules.RoundOverSeconds = 1f;
            }
            HideHudTimer();
            if (Match.Hud != null) Match.Hud.SetControlsVisible(true);

            _spawnA = Match.P1.Model.Position;
            _spawnB = Match.P2.Model.Position;
            _brain = new TrainingDummyBrain(DummyBehavior.Idle, ModeSession.TrainingInterval);
            _brain.SetOpponentStats(Match.P1.Model.Stats);
            ApplyBehavior(ModeSession.TrainingBehavior);

            Match.BeforeTick += OnBeforeTick;
            Match.AfterTick += OnAfterTick;
            for (int i = 0; i < 2; i++) _lastHp[i] = Match.Get(i).Model.Hp;

            BuildPanel();
            BuildReadout();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Match == null) return;
            Match.BeforeTick -= OnBeforeTick;
            Match.AfterTick -= OnAfterTick;
        }

        void HideHudTimer()
        {
            if (Match.Hud == null) return;
            Transform timer = Match.Hud.transform.Find("Top/Timer");
            if (timer != null) timer.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ simulation

        void OnBeforeTick()
        {
            // Filet de sécurité : jamais sous la moitié des PV avant un tick (un K.O. reste possible sur un très gros coup).
            for (int i = 0; i < 2; i++)
            {
                FighterModel f = Match.Get(i).Model;
                if (f.IsAlive && f.Hp < f.Stats.MaxHp * RefillBelow) Refill(i);
            }
        }

        void OnAfterTick()
        {
            FighterModel hero = Match.P1.Model;
            if (hero.Energy < hero.Stats.EnergyMax) hero.SetEnergy(hero.Stats.EnergyMax);
            if (!hero.InCinematic && hero.UltimateGauge < FighterModel.UltimateBarsMax) hero.SetUltimateGauge(FighterModel.UltimateBarsMax);

            for (int i = 0; i < 2; i++)
            {
                FighterModel f = Match.Get(i).Model;
                if (f.Hp < _lastHp[i] - 1e-3f) _refillTimer[i] = RefillDelay;
                else if (_refillTimer[i] > 0f)
                {
                    _refillTimer[i] -= MatchModel.FixedStep;
                    if (_refillTimer[i] <= 0f && f.IsAlive && f.ComboHitsTaken == 0) Refill(i);
                }
                _lastHp[i] = f.Hp;
            }
        }

        void Refill(int slot)
        {
            FighterModel f = Match.Get(slot).Model;
            f.SetHp(f.Stats.MaxHp);
            _lastHp[slot] = f.Hp;
            _refillTimer[slot] = 0f;
        }

        protected override void OnEvent(in MatchEvent e)
        {
            switch (e.Type)
            {
                case MatchEventType.Hit when e.Fighter == 0:
                    _lastHitLine = "Dernier coup : " + Mathf.RoundToInt(e.Amount) + " dégâts";
                    break;
                case MatchEventType.Blocked when e.Fighter == 0:
                    _lastHitLine = "Dernier coup : " + Mathf.RoundToInt(e.Amount) + " (gardé)";
                    break;
                case MatchEventType.PerfectGuard when e.Fighter == 0:
                    _lastHitLine = "Dernier coup : paré (garde parfaite)";
                    break;
                case MatchEventType.CinematicEnded when e.Fighter == 0:
                    _lastHitLine = "Ultime : " + Mathf.RoundToInt(e.Amount) + " dégâts";
                    break;
                case MatchEventType.ComboEnded when e.Fighter == 0:
                    _lastComboLine = "Dernier combo : " + e.Hits + (e.Hits > 1 ? " coups" : " coup") + "  -  " + Mathf.RoundToInt(e.Amount)
                                     + " dégâts  -  rang " + RankText(e.Rank);
                    break;
                case MatchEventType.RoundStarted:
                    // K.O. accidentel : la nouvelle manche remet tout en place.
                    for (int i = 0; i < 2; i++) { _lastHp[i] = Match.Get(i).Model.Hp; _refillTimer[i] = 0f; }
                    break;
            }
        }

        static string RankText(ComboRank r) => r == ComboRank.None ? "-" : r.ToString();

        protected override void OnFinished(MatchOutcomeSummary outcome)
        {
            // Ne devrait pas arriver (manches sans fin) : on relance une séance propre.
            ShowAfterDelay(() => ModeSession.StartTraining(ModeSession.TrainingCharacterId, ModeSession.TrainingDummyId), 1f);
        }

        protected override void OnQuitConfirmed() => ModeSession.ReturnToMenu();

        // ------------------------------------------------------------------ mannequin

        void ApplyBehavior(DummyBehavior b)
        {
            ModeSession.TrainingBehavior = b;
            FighterController dummy = Match.P2;
            if (TrainingDummyBrain.IsAiBehavior(b))
            {
                IIntentSource ai = null;
                try { ai = GameBootstrap.AiFactory != null ? GameBootstrap.AiFactory(dummy.Data, TrainingDummyBrain.AiLevelOf(b), Environment.TickCount) : null; }
                catch (Exception ex) { Debug.LogException(ex); }
                if (ai == null) ai = new SimpleAi(TrainingDummyBrain.AiLevelOf(b), Environment.TickCount);
                if (ai is IMatchAware aware && Match.Model != null) aware.Attach(Match.Model, 1);
                dummy.Source = ai;
                _brain.Behavior = DummyBehavior.Idle;
            }
            else
            {
                _brain.Behavior = b;
                dummy.Source = _brain;
            }
            RefreshBehaviorButtons();
        }

        void SetInterval(int index)
        {
            float v = Intervals[Mathf.Clamp(index, 0, Intervals.Length - 1)];
            ModeSession.TrainingInterval = v;
            _brain.AttackInterval = v;
        }

        /// <summary>Replace les deux combattants à leur point de départ (corps physiques compris).</summary>
        void ResetPositions()
        {
            Teleport(Match.P1, _spawnA);
            Teleport(Match.P2, _spawnB);
            Refill(0);
            Refill(1);
            AudioDirector.Sfx(SfxId.UiConfirm, 0.8f, 0f);
        }

        static void Teleport(FighterController fc, Planar p)
        {
            if (fc == null || fc.Model == null) return;
            fc.Model.SetPosition(p);
            var cc = fc.GetComponent<CharacterController>();
            bool was = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            fc.transform.position = new Vector3(p.X, fc.transform.position.y, p.Z);
            if (cc != null) cc.enabled = was;
        }

        // ------------------------------------------------------------------ panneau dépliable

        void BuildPanel()
        {
            _toggle = UiKit.Button(Overlay, "Toggle", string.Empty, new Color(0.08f, 0.10f, 0.22f, 0.9f), TogglePanel, 28);
            _toggle.SetAccent(UiKit.Cyan);
            RectTransform t = _toggle.Rect;
            t.anchorMin = new Vector2(0.5f, 1f); t.anchorMax = new Vector2(0.5f, 1f); t.pivot = new Vector2(0.5f, 1f);
            t.anchoredPosition = new Vector2(0f, -212f); t.sizeDelta = new Vector2(560f, 76f);

            Image box = UiKit.Panel9(Overlay, "DummyPanel", new Color(0.05f, 0.06f, 0.14f, 0.94f), true, UiKit.Cyan);
            box.raycastTarget = true;
            _panel = box.gameObject;
            RectTransform b = box.rectTransform;
            b.anchorMin = new Vector2(0.5f, 1f); b.anchorMax = new Vector2(0.5f, 1f); b.pivot = new Vector2(0.5f, 1f);
            b.anchoredPosition = new Vector2(0f, -296f); b.sizeDelta = new Vector2(1240f, 470f);

            float y = 20f;
            BehaviorRow(b, "COMPORTEMENT", 0, 4, ref y);
            BehaviorRow(b, "IA", 4, 3, ref y);

            RectTransform row = UiKit.TopRow(b, "Interval", 0f, 1f, y, UiKit.MinTouch);
            Caption(row, "INTERVALLE");
            int selected = Array.IndexOf(Intervals, ModeSession.TrainingInterval);
            UiChoice choice = UiKit.Choice(row, "Choice", new[] { "1 S", "2 S", "3 S", "4 S" }, selected < 0 ? 1 : selected, SetInterval, 30);
            Fit(choice.Rect, 0.24f, 0.97f);
            y += UiKit.MinTouch + 12f;

            RectTransform actions = UiKit.TopRow(b, "Actions", 0f, 1f, y, UiKit.MinTouch);
            UiButton reset = UiKit.Button(actions, "Reset", "REPLACER LES COMBATTANTS", UiKit.Neutral, ResetPositions, 30);
            Fit(reset.Rect, 0.03f, 0.62f);
            UiButton close = UiKit.Button(actions, "Close", "FERMER", UiKit.Accent, TogglePanel, 30);
            Fit(close.Rect, 0.65f, 0.97f);

            _panel.SetActive(false);
            RefreshBehaviorButtons();
        }

        void BehaviorRow(RectTransform box, string caption, int first, int count, ref float y)
        {
            RectTransform row = UiKit.TopRow(box, "Row_" + caption, 0f, 1f, y, UiKit.MinTouch);
            Caption(row, caption);
            float x0 = 0.24f, x1 = 0.97f, step = (x1 - x0) / 4f;   // 4 colonnes alignées sur les deux lignes
            for (int i = 0; i < count; i++)
            {
                int index = first + i;
                UiButton btn = UiKit.Button(row, "B" + index, BehaviorLabels[index], new Color(0.13f, 0.15f, 0.28f, 1f),
                    () => ApplyBehavior((DummyBehavior)index), 24);
                RectTransform r = btn.Rect;
                r.anchorMin = new Vector2(x0 + step * i, 0f); r.anchorMax = new Vector2(x0 + step * (i + 1), 1f);
                r.offsetMin = new Vector2(5f, 0f); r.offsetMax = new Vector2(-5f, 0f);
                _behaviorButtons[index] = btn;
            }
            y += UiKit.MinTouch + 12f;
        }

        static void Caption(RectTransform row, string text)
        {
            Text t = UiKit.Label(row, "Caption", text, 26, TextAnchor.MiddleLeft, UiKit.TextDim, FontStyle.Bold);
            t.rectTransform.anchorMin = new Vector2(0f, 0f); t.rectTransform.anchorMax = new Vector2(0.24f, 1f);
            t.rectTransform.offsetMin = new Vector2(30f, 0f); t.rectTransform.offsetMax = Vector2.zero;
        }

        static void Fit(RectTransform r, float xMin, float xMax)
        {
            r.anchorMin = new Vector2(xMin, 0f); r.anchorMax = new Vector2(xMax, 1f);
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        void TogglePanel()
        {
            if (_panel == null) return;
            _panel.SetActive(!_panel.activeSelf);
            RefreshBehaviorButtons();
        }

        void RefreshBehaviorButtons()
        {
            int current = (int)ModeSession.TrainingBehavior;
            for (int i = 0; i < _behaviorButtons.Length; i++)
                if (_behaviorButtons[i] != null) _behaviorButtons[i].SetSelected(i == current);
            if (_toggle != null)
            {
                bool open = _panel != null && _panel.activeSelf;
                _toggle.SetText("MANNEQUIN : " + BehaviorLabels[current] + (open ? "   ▲" : "   ▼"));
            }
        }

        // ------------------------------------------------------------------ dégâts affichés

        void BuildReadout()
        {
            Image bg = UiKit.Panel9(Overlay, "Damage", new Color(0.03f, 0.04f, 0.10f, 0.72f), true, UiKit.Gold);
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0f, 0.5f); rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(24f, 170f); rt.sizeDelta = new Vector2(640f, 120f);
            _lastHitText = UiKit.Label(rt, "LastHit", _lastHitLine, 30, TextAnchor.UpperLeft, UiKit.Gold, FontStyle.Bold);
            _lastHitText.rectTransform.offsetMin = new Vector2(22f, 10f); _lastHitText.rectTransform.offsetMax = new Vector2(-16f, -12f);
            _comboText = UiKit.Label(rt, "Combo", _lastComboLine, 26, TextAnchor.LowerLeft, UiKit.TextMain);
            _comboText.rectTransform.offsetMin = new Vector2(22f, 14f); _comboText.rectTransform.offsetMax = new Vector2(-16f, -12f);
        }

        protected override void Update()
        {
            base.Update();
            if (_lastHitText == null || Match == null || Match.P1 == null) return;
            if (!ReferenceEquals(_lastHitText.text, _lastHitLine)) _lastHitText.text = _lastHitLine;

            // Combo en cours : compteur en direct ; sinon le dernier combo terminé.
            FighterModel hero = Match.P1.Model;
            if (hero.ComboCount >= 2)
            {
                if (hero.ComboCount != _shownLiveHits || Mathf.Abs(hero.ComboDamage - _shownLiveDamage) > 0.5f)
                {
                    _shownLiveHits = hero.ComboCount;
                    _shownLiveDamage = hero.ComboDamage;
                    _comboText.text = "Combo : " + hero.ComboCount + " coups  -  " + Mathf.RoundToInt(hero.ComboDamage) + " dégâts";
                }
            }
            else
            {
                _shownLiveHits = -1;
                _shownLiveDamage = -1f;
                if (!ReferenceEquals(_comboText.text, _lastComboLine)) _comboText.text = _lastComboLine;
            }
        }
    }
}
