using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Modes
{
    /// <summary>
    /// Mode Entraînement : avantage à la frame après un coup touché ou gardé. Mesuré en observant le match tick par tick :
    /// après le dernier coup (Hit, Blocked, PerfectGuard), on compte les ticks jusqu'à ce que l'attaquant puis le défenseur
    /// redeviennent libres d'agir ; avantage = fin d'étourdissement du défenseur − fin de récupération de l'attaquant.
    /// Positif : l'attaquant agit le premier (« +3 ») ; négatif : il est punissable (« -5 »).
    /// Un nouveau coup avant la fin de la mesure la relance (enchaînement : on mesure le dernier coup).
    /// </summary>
    public sealed class FrameAdvantageMeter
    {
        int _attacker = -1;
        int _ticks;
        int _attackerFree = -1, _defenderFree = -1;
        MatchEventType _kind;

        /// <summary>Dernier avantage mesuré en ticks (1/60 s), null avant la première mesure.</summary>
        public int? LastAdvantage { get; private set; }
        /// <summary>Type du coup mesuré (Hit, Blocked ou PerfectGuard).</summary>
        public MatchEventType LastKind { get; private set; }
        /// <summary>Vrai pendant le tick où une nouvelle mesure vient d'aboutir.</summary>
        public bool JustMeasured { get; private set; }
        /// <summary>Plafond de la mesure (une projection au sol ne se mesure pas en frames) : au-delà, pas de valeur.</summary>
        public int MaxTicks { get; set; } = 120;

        /// <summary>« +3 », « -5 », « ±0 » ; vide sans mesure.</summary>
        public string Label => LastAdvantage.HasValue ? Format(LastAdvantage.Value) : "";

        public static string Format(int advantage) => advantage > 0 ? "+" + advantage : advantage < 0 ? advantage.ToString() : "±0";

        /// <summary>Libre d'agir : neutre, garde ou déplacement (les états où une nouvelle action peut partir).</summary>
        public static bool IsFree(FighterState s) => s == FighterState.Neutral || s == FighterState.Guard;

        public void Reset()
        {
            _attacker = -1;
            LastAdvantage = null;
            JustMeasured = false;
        }

        /// <summary>À appeler après chaque MatchModel.Tick.</summary>
        public void Observe(MatchModel match)
        {
            JustMeasured = false;
            IReadOnlyList<MatchEvent> events = match.Events;
            for (int i = 0; i < events.Count; i++)
            {
                MatchEvent e = events[i];
                if ((e.Type == MatchEventType.Hit || e.Type == MatchEventType.Blocked || e.Type == MatchEventType.PerfectGuard)
                    && e.Fighter >= 0 && e.Target >= 0)
                {
                    _attacker = e.Fighter;
                    _kind = e.Type;
                    _ticks = 0;
                    _attackerFree = _defenderFree = -1;
                }
            }
            if (_attacker < 0) return;

            _ticks++;
            FighterModel atk = match.Get(_attacker), def = match.Get(1 - _attacker);
            if (_attackerFree < 0 && IsFree(atk.State)) _attackerFree = _ticks;
            if (_defenderFree < 0 && IsFree(def.State)) _defenderFree = _ticks;
            if (_attackerFree >= 0 && _defenderFree >= 0)
            {
                LastAdvantage = _defenderFree - _attackerFree;
                LastKind = _kind;
                JustMeasured = true;
                _attacker = -1;
            }
            else if (_ticks > MaxTicks || !atk.IsAlive || !def.IsAlive) _attacker = -1;
        }
    }

    /// <summary>File des derniers boutons appuyés (affichage des entrées en entraînement), le plus récent en tête.</summary>
    public sealed class InputHistory
    {
        readonly List<string> _entries = new List<string>();
        bool _guardPrev;
        bool _chargePrev;
        float _holdTime;
        bool _heavyShown;

        public InputHistory(int capacity = 8) { Capacity = Math.Max(1, capacity); }

        public int Capacity { get; }
        /// <summary>Derniers appuis, le plus récent d'abord (« ATK », « LOURD », « DASH →  », « GARDE », « T1 »…).</summary>
        public IReadOnlyList<string> Entries => _entries;

        public void Clear()
        {
            _entries.Clear();
            _guardPrev = false;
            _chargePrev = false;
            _holdTime = 0f;
            _heavyShown = false;
        }

        /// <summary>Enregistre l'intention du tick (celle donnée au combattant du joueur).</summary>
        public void Record(in FighterIntent i, float dt, float heavyHoldSeconds = 0.25f)
        {
            if (i.AttackPressed && i.GuardHeld) Push("SAISIE");
            else if (i.AttackPressed) Push("ATK");
            if (i.AttackHeld)
            {
                _holdTime += dt;
                if (!_heavyShown && _holdTime >= heavyHoldSeconds - 1e-4f) { _heavyShown = true; Push("LOURD"); }
            }
            else { _holdTime = 0f; _heavyShown = false; }
            if (i.DashPressed) Push("DASH" + Arrow(i.MoveX, i.MoveY));
            if (i.GuardHeld && !_guardPrev && !i.AttackPressed) Push("GARDE");
            _guardPrev = i.GuardHeld;
            if (i.Technique1Pressed) Push("T1");
            if (i.Technique2Pressed) Push("T2");
            if (i.Technique3Pressed) Push("T3");
            if (i.UltimatePressed) Push("ULTI");
            if (i.SubstitutePressed) Push("SUBST");
            if (i.ChargeHeld && !_chargePrev) Push(Ux.CommandSheet.ChargeButton);
            _chargePrev = i.ChargeHeld;
        }

        void Push(string s)
        {
            _entries.Insert(0, s);
            if (_entries.Count > Capacity) _entries.RemoveAt(_entries.Count - 1);
        }

        /// <summary>Flèche de direction dans le repère du lock (↑ = vers la cible), vide au neutre.</summary>
        public static string Arrow(float x, float y)
        {
            if (x * x + y * y < 0.04f) return "";
            double a = Math.Atan2(x, y) * 180.0 / Math.PI; // 0 = vers la cible, 90 = à droite
            string[] arrows = { " ↑", " ↗", " →", " ↘", " ↓", " ↙", " ←", " ↖" };
            int k = (int)Math.Round(((a % 360) + 360) % 360 / 45.0) % 8;
            return arrows[k];
        }
    }
}
