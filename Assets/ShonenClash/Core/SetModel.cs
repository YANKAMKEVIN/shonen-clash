using System;
using System.Collections.Generic;

namespace ShonenClash.Core
{
    /// <summary>Règles d'un set de manches.</summary>
    public sealed class SetRules
    {
        /// <summary>Manches à gagner pour remporter le set (versus : 2, histoire : 1).</summary>
        public int RoundsToWin = 2;
        public float RoundSeconds = 90f;
        public float SuddenDeathSeconds = 15f;
        /// <summary>Pause entre la fin d'une manche et la suivante (bannière, ralenti côté Unity).</summary>
        public float RoundOverSeconds = 2.5f;
        /// <summary>Plafond de manches (les manches nulles ne rapportent rien) ; au-delà, le set est nul.</summary>
        public int MaxRounds = 5;
        /// <summary>La jauge d'ultime est conservée d'une manche à l'autre.</summary>
        public bool CarryUltimate = true;

        /// <summary>Versus : 2 manches gagnantes de 90 s, mort subite de 15 s.</summary>
        public static SetRules Versus => new SetRules();

        /// <summary>Histoire : 1 manche de 90 s, mort subite de 15 s ; une manche nulle se rejoue.</summary>
        public static SetRules Story => new SetRules { RoundsToWin = 1, MaxRounds = 3 };
    }

    public enum SetPhase
    {
        /// <summary>Une manche est en cours (voir <see cref="SetModel.Match"/>.Phase pour intro / combat / mort subite).</summary>
        Round,
        /// <summary>Manche terminée, pause avant la suivante.</summary>
        RoundOver,
        /// <summary>Set terminé : <see cref="SetModel.SetWinner"/> est connu.</summary>
        Finished,
    }

    /// <summary>Résultat d'une manche terminée.</summary>
    public readonly struct RoundResult
    {
        public readonly int Round;
        /// <summary>0 = A, 1 = B, -1 = nulle.</summary>
        public readonly int Winner;
        public readonly bool IsDraw;
        public readonly bool ByKo;
        public readonly bool SuddenDeath;
        public readonly float HpRatioA;
        public readonly float HpRatioB;
        public readonly float Elapsed;

        public RoundResult(int round, int winner, bool isDraw, bool byKo, bool suddenDeath, float hpA, float hpB, float elapsed)
        {
            Round = round; Winner = winner; IsDraw = isDraw; ByKo = byKo; SuddenDeath = suddenDeath;
            HpRatioA = hpA; HpRatioB = hpB; Elapsed = elapsed;
        }
    }

    /// <summary>
    /// Set de manches au-dessus d'un unique <see cref="MatchModel"/> réutilisé (les références Unity restent valides).
    /// Unity appelle <see cref="Tick"/> au lieu de <c>Match.Tick</c> et lit <see cref="Match"/> pour le combat.
    /// </summary>
    public sealed class SetModel
    {
        public MatchModel Match { get; }
        public SetRules Rules { get; }
        public SetPhase Phase { get; private set; } = SetPhase.Round;
        /// <summary>Numéro de la manche en cours (1, 2, 3…).</summary>
        public int Round { get; private set; } = 1;
        public int WinsA { get; private set; }
        public int WinsB { get; private set; }
        /// <summary>0 = A, 1 = B, -1 = pas encore / set nul.</summary>
        public int SetWinner { get; private set; } = -1;
        public bool IsSetDraw { get; private set; }
        public bool IsFinished => Phase == SetPhase.Finished;
        /// <summary>Temps restant de la pause entre manches.</summary>
        public float RoundOverTimeLeft { get; private set; }
        public IReadOnlyList<RoundResult> Results => _results;
        /// <summary>Événements du dernier tick (ceux du match + RoundStarted / SetFinished).</summary>
        public IReadOnlyList<MatchEvent> Events => Match.Events;

        readonly List<RoundResult> _results = new List<RoundResult>();

        public SetModel(FighterModel a, FighterModel b, SetRules rules = null)
        {
            Rules = rules ?? SetRules.Versus;
            if (Rules.RoundsToWin < 1) throw new ArgumentException("RoundsToWin doit valoir au moins 1");
            Match = new MatchModel(a, b, Rules.RoundSeconds) { SuddenDeathSeconds = Rules.SuddenDeathSeconds };
        }

        public int Wins(int slot) => slot == 0 ? WinsA : WinsB;

        public void Tick(in FighterIntent intentA, in FighterIntent intentB, float dt)
        {
            switch (Phase)
            {
                case SetPhase.Round:
                    Match.Tick(intentA, intentB, dt);
                    if (Match.Phase == MatchPhase.Finished) OnRoundFinished();
                    break;

                case SetPhase.RoundOver:
                    // Le match fini continue de simuler (reculs, chutes) sans intentions.
                    Match.Tick(FighterIntent.None, FighterIntent.None, dt);
                    RoundOverTimeLeft -= dt;
                    if (RoundOverTimeLeft <= 0f) StartNextRound();
                    break;

                case SetPhase.Finished:
                    Match.Tick(FighterIntent.None, FighterIntent.None, dt);
                    break;
            }
        }

        void OnRoundFinished()
        {
            int winner = Match.IsDraw ? -1 : Match.Winner;
            _results.Add(new RoundResult(Round, winner, Match.IsDraw, Match.WonByKo, Match.WentToSuddenDeath,
                Match.A.View.HpRatio, Match.B.View.HpRatio, Match.Elapsed));
            if (winner == 0) WinsA++;
            else if (winner == 1) WinsB++;

            if (WinsA >= Rules.RoundsToWin || WinsB >= Rules.RoundsToWin)
                FinishSet(WinsA >= Rules.RoundsToWin ? 0 : 1, false);
            else if (Round >= Rules.MaxRounds)
                FinishSet(WinsA == WinsB ? -1 : WinsA > WinsB ? 0 : 1, WinsA == WinsB);
            else
            {
                Phase = SetPhase.RoundOver;
                RoundOverTimeLeft = Rules.RoundOverSeconds;
            }
        }

        void FinishSet(int winner, bool draw)
        {
            Phase = SetPhase.Finished;
            SetWinner = winner;
            IsSetDraw = draw;
            Match.AddEvent(new MatchEvent
            {
                Type = MatchEventType.SetFinished, Fighter = winner, Target = winner >= 0 ? 1 - winner : -1, Slot = -1,
            });
        }

        void StartNextRound()
        {
            Round++;
            Match.ResetRound(Rules.CarryUltimate);
            Phase = SetPhase.Round;
            Match.AddEvent(new MatchEvent { Type = MatchEventType.RoundStarted, Fighter = -1, Target = -1, Amount = Round, Slot = -1 });
        }
    }
}
