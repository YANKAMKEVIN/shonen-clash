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

        /// <summary>Défaites d'affilée sur le même combat à partir desquelles on propose « Facile pour ce combat ».</summary>
        public const int DefeatsBeforeEasyOffer = 3;

        /// <summary>
        /// Faut-il proposer « Facile pour ce combat » ? Oui après <see cref="DefeatsBeforeEasyOffer"/> défaites d'affilée
        /// (puis toutes les 3 défaites si le joueur a refusé), sauf si le combat est déjà en Facile.
        /// </summary>
        public static bool ShouldOfferEasy(int consecutiveDefeats, StoryDifficulty effective)
        {
            if (effective == StoryDifficulty.Easy || consecutiveDefeats < DefeatsBeforeEasyOffer) return false;
            return consecutiveDefeats % DefeatsBeforeEasyOffer == 0;
        }

        /// <summary>Texte de la proposition.</summary>
        public static string EasyOfferText(int consecutiveDefeats) =>
            consecutiveDefeats + " défaites de suite. Passer ce combat en FACILE ? (seulement ce combat)";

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
