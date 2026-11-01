using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Modes
{
    public enum ArcadeRunState
    {
        /// <summary>Tournée en cours (combat <see cref="ArcadeRun.CurrentIndex"/> à jouer ou à rejouer).</summary>
        InProgress,
        /// <summary>Défaite avec un « continue » encore disponible : <see cref="ArcadeRun.UseContinue"/> ou <see cref="ArcadeRun.Abandon"/>.</summary>
        AwaitingContinue,
        /// <summary>Les 8 combats sont gagnés.</summary>
        Cleared,
        /// <summary>Défaite sans « continue » restant.</summary>
        GameOver,
        /// <summary>Le joueur a quitté la tournée.</summary>
        Abandoned,
    }

    /// <summary>Résultat d'un combat joué dans la tournée (une ligne par tentative).</summary>
    public readonly struct ArcadeFightResult
    {
        public ArcadeFight Fight { get; }
        public bool Won { get; }
        public ArcadeFightScore Score { get; }
        public float Seconds { get; }

        public ArcadeFightResult(ArcadeFight fight, bool won, ArcadeFightScore score, float seconds)
        {
            Fight = fight;
            Won = won;
            Score = score;
            Seconds = seconds;
        }
    }

    /// <summary>
    /// État d'une tournée Arcade : combat courant, PV conservés d'un combat à l'autre (+30 % de soin après chaque victoire),
    /// un « continue » (recommence le combat perdu avec les PV qu'on avait au début de ce combat), score et temps cumulés.
    /// C# pur, sans Unity : le pont de l'arène y reporte chaque fin de combat.
    /// </summary>
    public sealed class ArcadeRun
    {
        public const int StartingContinues = 1;
        /// <summary>Soin entre deux combats, en part des PV max.</summary>
        public const float HealBetweenFights = 0.30f;
        /// <summary>Durée du chrono d'un combat Arcade (1 manche gagnante).</summary>
        public const float RoundSeconds = 60f;

        readonly List<ArcadeFight> _fights;
        readonly List<ArcadeFightResult> _results = new List<ArcadeFightResult>();

        public string CharacterId { get; }
        public int Seed { get; }
        public IReadOnlyList<ArcadeFight> Fights => _fights;
        public IReadOnlyList<ArcadeFightResult> Results => _results;
        public ArcadeRunState State { get; private set; } = ArcadeRunState.InProgress;
        public int CurrentIndex { get; private set; }
        /// <summary>Combat à jouer (null quand la tournée est finie).</summary>
        public ArcadeFight Current => CurrentIndex >= 0 && CurrentIndex < _fights.Count && !IsOver ? _fights[CurrentIndex] : null;
        /// <summary>Combat suivant le combat courant (null s'il n'y en a pas).</summary>
        public ArcadeFight Next => CurrentIndex + 1 < _fights.Count ? _fights[CurrentIndex + 1] : null;
        /// <summary>PV (part des PV max) avec lesquels commence le combat courant.</summary>
        public float StartHpRatio { get; private set; } = 1f;
        public int ContinuesLeft { get; private set; } = StartingContinues;
        public int ContinuesUsed { get; private set; }
        public int TotalScore { get; private set; }
        /// <summary>Temps de combat cumulé (tentatives perdues comprises), en secondes.</summary>
        public float TotalSeconds { get; private set; }
        public int Wins { get; private set; }

        public bool IsOver => State == ArcadeRunState.Cleared || State == ArcadeRunState.GameOver || State == ArcadeRunState.Abandoned;

        public ArcadeRun(string characterId, IReadOnlyList<ArcadeFight> fights, int seed = 0)
        {
            if (fights == null || fights.Count == 0) throw new ArgumentException("Tournée vide", nameof(fights));
            CharacterId = characterId;
            Seed = seed;
            _fights = new List<ArcadeFight>(fights);
        }

        /// <summary>Nouvelle tournée tirée avec <see cref="ArcadeLadder.Build"/>.</summary>
        public static ArcadeRun Create(string characterId, IReadOnlyList<string> candidates, IReadOnlyList<string> arenaIds, int seed,
            string bossArenaId = ArcadeLadder.DefaultBossArena)
        {
            return new ArcadeRun(characterId, ArcadeLadder.Build(characterId, candidates, arenaIds, seed, bossArenaId), seed);
        }

        /// <summary>PV après le soin d'entre-combats (plafonnés à 1).</summary>
        public static float Heal(float hpRatio, float amount)
        {
            if (float.IsNaN(hpRatio) || hpRatio < 0f) hpRatio = 0f;
            float v = hpRatio + amount;
            return v > 1f ? 1f : v;
        }

        /// <summary>Victoire au combat courant : score du combat, soin, combat suivant (ou tournée terminée).</summary>
        public ArcadeFightScore RecordVictory(float hpRatioEnd, float elapsedSeconds, int comboGrade, float roundSeconds = RoundSeconds)
        {
            ArcadeFight fight = RequireFight(ArcadeRunState.InProgress);
            ArcadeFightScore score = ArcadeScore.Compute(hpRatioEnd, fight.Level, elapsedSeconds, roundSeconds, comboGrade);
            float seconds = Positive(elapsedSeconds);
            _results.Add(new ArcadeFightResult(fight, true, score, seconds));
            TotalScore += score.Total;
            TotalSeconds += seconds;
            Wins++;
            CurrentIndex++;
            StartHpRatio = Heal(hpRatioEnd, HealBetweenFights);
            if (CurrentIndex >= _fights.Count) State = ArcadeRunState.Cleared;
            return score;
        }

        /// <summary>
        /// Défaite (ou égalité) au combat courant. Renvoie vrai si un « continue » est disponible
        /// (état <see cref="ArcadeRunState.AwaitingContinue"/>), faux si la tournée est perdue.
        /// </summary>
        public bool RecordDefeat(float elapsedSeconds)
        {
            ArcadeFight fight = RequireFight(ArcadeRunState.InProgress);
            float seconds = Positive(elapsedSeconds);
            _results.Add(new ArcadeFightResult(fight, false, default, seconds));
            TotalSeconds += seconds;
            State = ContinuesLeft > 0 ? ArcadeRunState.AwaitingContinue : ArcadeRunState.GameOver;
            return State == ArcadeRunState.AwaitingContinue;
        }

        /// <summary>Utilise le « continue » : le combat perdu recommence avec les mêmes PV de départ.</summary>
        public bool UseContinue()
        {
            if (State != ArcadeRunState.AwaitingContinue || ContinuesLeft <= 0) return false;
            ContinuesLeft--;
            ContinuesUsed++;
            State = ArcadeRunState.InProgress;
            return true;
        }

        /// <summary>Quitte la tournée (pause ou refus du « continue »). Sans effet si elle est déjà finie.</summary>
        public void Abandon()
        {
            if (IsOver) return;
            State = ArcadeRunState.Abandoned;
        }

        /// <summary>Refuse le « continue » proposé : la tournée est perdue (le score compte).</summary>
        public void DeclineContinue()
        {
            if (State == ArcadeRunState.AwaitingContinue) State = ArcadeRunState.GameOver;
        }

        /// <summary>Le score doit-il être proposé au record ? Oui sauf abandon en cours de combat.</summary>
        public bool CountsForRecord => State == ArcadeRunState.Cleared || State == ArcadeRunState.GameOver;

        ArcadeFight RequireFight(ArcadeRunState expected)
        {
            if (State != expected) throw new InvalidOperationException($"Tournée dans l'état {State}, attendu {expected}");
            return _fights[CurrentIndex];
        }

        static float Positive(float v) => float.IsNaN(v) || v < 0f ? 0f : v;
    }
}
