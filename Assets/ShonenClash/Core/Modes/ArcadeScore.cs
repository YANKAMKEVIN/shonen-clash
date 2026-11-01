using System;

namespace ShonenClash.Core.Modes
{
    /// <summary>Détail du score d'un combat Arcade gagné.</summary>
    public readonly struct ArcadeFightScore
    {
        /// <summary>Points de PV restants (déjà multipliés par le niveau d'IA).</summary>
        public int HpPoints { get; }
        /// <summary>Multiplicateur du niveau d'IA appliqué aux PV restants.</summary>
        public float LevelMultiplier { get; }
        /// <summary>Bonus des secondes restantes au chrono.</summary>
        public int TimeBonus { get; }
        /// <summary>Bonus du meilleur rang de combo.</summary>
        public int RankBonus { get; }
        public int Total => HpPoints + TimeBonus + RankBonus;

        public ArcadeFightScore(int hpPoints, float levelMultiplier, int timeBonus, int rankBonus)
        {
            HpPoints = hpPoints;
            LevelMultiplier = levelMultiplier;
            TimeBonus = timeBonus;
            RankBonus = rankBonus;
        }
    }

    /// <summary>
    /// Score Arcade d'un combat gagné : PV restants × multiplicateur du niveau d'IA + bonus de temps + bonus de rang.
    /// <list type="bullet">
    /// <item>PV : <see cref="HpPointsAtFull"/> points à PV pleins, au prorata des PV restants, × 1 / 1,5 / 2 (Facile / Normal / Difficile).</item>
    /// <item>Temps : <see cref="PointsPerSecondLeft"/> points par seconde restante au chrono de la manche.</item>
    /// <item>Rang : meilleur combo D 0, C 250, B 500, A 1000, S 2000.</item>
    /// </list>
    /// Un combat perdu ne rapporte rien.
    /// </summary>
    public static class ArcadeScore
    {
        public const int HpPointsAtFull = 5000;
        public const int PointsPerSecondLeft = 50;
        static readonly int[] RankBonuses = { 0, 250, 500, 1000, 2000 };

        public static float LevelMultiplier(AiLevel level)
        {
            switch (level)
            {
                case AiLevel.Easy: return 1f;
                case AiLevel.Hard: return 2f;
                default: return 1.5f;
            }
        }

        /// <summary>Bonus du rang de combo, note 0 (D) à 4 (S) comme <c>MatchOutcomeSummary.P1ComboGrade</c>.</summary>
        public static int RankBonus(int comboGrade)
        {
            if (comboGrade < 0) comboGrade = 0;
            if (comboGrade >= RankBonuses.Length) comboGrade = RankBonuses.Length - 1;
            return RankBonuses[comboGrade];
        }

        /// <summary>
        /// Score d'une victoire. <paramref name="hpRatioEnd"/> : PV restants (0 à 1) ; <paramref name="elapsedSeconds"/> : durée du
        /// combat ; <paramref name="roundSeconds"/> : durée du chrono ; <paramref name="comboGrade"/> : 0 (D) à 4 (S).
        /// </summary>
        public static ArcadeFightScore Compute(float hpRatioEnd, AiLevel level, float elapsedSeconds, float roundSeconds, int comboGrade)
        {
            float hp = Clamp01(hpRatioEnd);
            float mult = LevelMultiplier(level);
            int hpPoints = (int)Math.Round(hp * HpPointsAtFull * mult, MidpointRounding.AwayFromZero);
            float left = roundSeconds - (float.IsNaN(elapsedSeconds) ? roundSeconds : elapsedSeconds);
            int secondsLeft = left > 0f ? (int)Math.Floor(left) : 0;
            return new ArcadeFightScore(hpPoints, mult, secondsLeft * PointsPerSecondLeft, RankBonus(comboGrade));
        }

        static float Clamp01(float v) => float.IsNaN(v) ? 0f : v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
