using System;

namespace ShonenClash.Core.Progression
{
    /// <summary>Rang de combo affiché en fin de combat (GDD 3.3), du plus faible au meilleur.</summary>
    public enum ComboGrade { D = 0, C = 1, B = 2, A = 3, S = 4 }

    /// <summary>Résumé d'un combat d'histoire, tel que le fournit la couche Unity à la fin du combat.</summary>
    public readonly struct BattleResult
    {
        public bool Won { get; }
        public ComboGrade Grade { get; }
        /// <summary>Fraction de PV restants du héros, de 0 à 1 (ignorée en cas de défaite).</summary>
        public float HpFraction { get; }
        public AiLevel AiLevel { get; }
        /// <summary>Plus long combo du combat (nombre de touches).</summary>
        public int MaxCombo { get; }

        public BattleResult(bool won, ComboGrade grade, float hpFraction, AiLevel aiLevel, int maxCombo = 0)
        {
            Won = won;
            Grade = grade;
            HpFraction = hpFraction;
            AiLevel = aiLevel;
            MaxCombo = maxCombo;
        }
    }

    /// <summary>Détail de l'XP d'un combat, pour l'écran de résultat.</summary>
    public readonly struct XpBreakdown
    {
        public int Base { get; }
        public int RankBonus { get; }
        public int HpBonus { get; }
        /// <summary>Ajustement du niveau d'IA : négatif en facile, positif en difficile.</summary>
        public int AiAdjustment { get; }
        public int FirstVictoryBonus { get; }
        public int Total { get; }

        public XpBreakdown(int baseXp, int rankBonus, int hpBonus, int aiAdjustment, int firstVictoryBonus)
        {
            Base = baseXp;
            RankBonus = rankBonus;
            HpBonus = hpBonus;
            AiAdjustment = aiAdjustment;
            FirstVictoryBonus = firstVictoryBonus;
            Total = Math.Max(0, baseXp + rankBonus + hpBonus + aiAdjustment + firstVictoryBonus);
        }
    }

    /// <summary>XP d'un combat : victoire/défaite, rang de combo, PV restants, niveau d'IA, bonus de première victoire.</summary>
    public static class XpRewards
    {
        public const int VictoryBase = 100;
        public const int DefeatBase = 25;
        public const int FirstVictoryBonusXp = 50;
        /// <summary>Bonus maximal de PV restants, en pourcentage de la base (atteint à 100 % de PV).</summary>
        public const int MaxHpBonusPercent = 25;

        /// <summary>Pourcentage de la base selon le rang de combo (100 = aucun bonus).</summary>
        public static int RankPercent(ComboGrade grade)
        {
            switch (grade)
            {
                case ComboGrade.C: return 110;
                case ComboGrade.B: return 125;
                case ComboGrade.A: return 145;
                case ComboGrade.S: return 170;
                default: return 100;
            }
        }

        /// <summary>Pourcentage selon le niveau d'IA : une IA plus forte rapporte plus.</summary>
        public static int AiPercent(AiLevel level)
        {
            switch (level)
            {
                case AiLevel.Easy: return 80;
                case AiLevel.Hard: return 130;
                default: return 100;
            }
        }

        /// <summary>
        /// Calcule l'XP d'un combat. Défaite : petite XP de consolation, ajustée par l'IA, sans rang ni bonus.
        /// Victoire : base, plus rang et PV restants, multiplié par l'IA, plus bonus de première victoire d'un nœud.
        /// </summary>
        public static XpBreakdown Compute(BattleResult result, bool isFirstVictory)
        {
            if (!result.Won)
            {
                int adjustment = DefeatBase * AiPercent(result.AiLevel) / 100 - DefeatBase;
                return new XpBreakdown(DefeatBase, 0, 0, adjustment, 0);
            }

            int rankBonus = VictoryBase * (RankPercent(result.Grade) - 100) / 100;
            float hp = result.HpFraction;
            if (float.IsNaN(hp) || hp < 0f) hp = 0f;
            if (hp > 1f) hp = 1f;
            int hpPercent = (int)(hp * 100f + 0.5f);
            int hpBonus = VictoryBase * (hpPercent * MaxHpBonusPercent / 100) / 100;

            int subtotal = VictoryBase + rankBonus + hpBonus;
            int aiAdjustment = subtotal * AiPercent(result.AiLevel) / 100 - subtotal;
            return new XpBreakdown(VictoryBase, rankBonus, hpBonus, aiAdjustment, isFirstVictory ? FirstVictoryBonusXp : 0);
        }
    }
}
