using ShonenClash.Core.Progression;

namespace ShonenClash.Core.Modes
{
    /// <summary>
    /// Effet de la difficulté d'histoire (option du joueur) sur les adversaires : multiplie les facteurs de PV et de dégâts
    /// déjà prévus par le chapitre. Facile ×0,8 PV / ×0,7 dégâts, Normal ×1, Difficile ×1,15 PV / ×1,2 dégâts.
    /// </summary>
    public static class StoryDifficultyRules
    {
        public static float HpFactor(StoryDifficulty d)
        {
            switch (d)
            {
                case StoryDifficulty.Easy: return 0.8f;
                case StoryDifficulty.Hard: return 1.15f;
                default: return 1f;
            }
        }

        public static float DamageFactor(StoryDifficulty d)
        {
            switch (d)
            {
                case StoryDifficulty.Easy: return 0.7f;
                case StoryDifficulty.Hard: return 1.2f;
                default: return 1f;
            }
        }

        /// <summary>Applique la difficulté aux facteurs du combat (PV et dégâts de l'adversaire).</summary>
        public static void Apply(StoryDifficulty d, ref float opponentHpFactor, ref float opponentDamageFactor)
        {
            opponentHpFactor *= HpFactor(d);
            opponentDamageFactor *= DamageFactor(d);
        }

        /// <summary>Libellé affiché dans les options.</summary>
        public static string Label(StoryDifficulty d)
        {
            switch (d)
            {
                case StoryDifficulty.Easy: return "FACILE";
                case StoryDifficulty.Hard: return "DIFFICILE";
                default: return "NORMAL";
            }
        }
    }
}
