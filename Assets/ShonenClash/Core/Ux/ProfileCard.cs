using System;
using ShonenClash.Core.Progression;

namespace ShonenClash.Core.Ux
{
    /// <summary>
    /// Carte du profil de l'accueil (calculs et textes purs, testés hors Unity) : remplissage de la barre d'XP, texte d'XP,
    /// taux de victoire, et courbe de l'animation de remplissage au retour d'un combat.
    /// </summary>
    public static class ProfileCard
    {
        /// <summary>Durée du remplissage animé de la barre (secondes).</summary>
        public const float FillSeconds = 0.9f;

        /// <summary>Part du niveau en cours déjà acquise (0 à 1) ; 1 au niveau maximal ou quand le plafond du chapitre bloque.</summary>
        public static float XpRatio(int level, int currentXp, int xpToNext)
        {
            if (level >= XpCurve.MaxLevel || xpToNext <= 0) return 1f;
            if (currentXp <= 0) return 0f;
            return currentXp >= xpToNext ? 1f : currentXp / (float)xpToNext;
        }

        public static float XpRatio(PlayerProfile p) => p == null ? 0f : XpRatio(p.Level, p.CurrentXp, p.XpToNextLevel);

        /// <summary>Texte à côté de la barre : « 120 / 400 XP », ou « NIVEAU MAXIMAL ».</summary>
        public static string XpText(int level, int currentXp, int xpToNext)
        {
            if (level >= XpCurve.MaxLevel || xpToNext <= 0) return "NIVEAU MAXIMAL";
            return Math.Max(0, currentXp) + " / " + xpToNext + " XP";
        }

        /// <summary>Taux de victoire arrondi à l'entier (0 sans combat).</summary>
        public static int WinRatePercent(int played, int won)
        {
            if (played <= 0 || won <= 0) return 0;
            if (won >= played) return 100;
            return (int)Math.Round(won * 100.0 / played, MidpointRounding.AwayFromZero);
        }

        /// <summary>Ligne discrète sous la barre : « 42 combats  ·  58 % de victoires ».</summary>
        public static string RecordText(int played, int won)
        {
            if (played <= 0) return "Aucun combat joué";
            return played + (played == 1 ? " combat" : " combats") + "  ·  " + WinRatePercent(played, won) + " % de victoires";
        }

        /// <summary>
        /// Remplissage affiché pendant l'animation, de <paramref name="from"/> vers <paramref name="to"/> : départ vif puis
        /// ralentissement, sans jamais dépasser la cible.
        /// </summary>
        public static float AnimatedRatio(float from, float to, float elapsed)
        {
            if (elapsed <= 0f) return from;
            if (elapsed >= FillSeconds) return to;
            float k = 1f - elapsed / FillSeconds;
            return to + (from - to) * k * k * k;
        }

        /// <summary>
        /// Remplissage de départ de l'animation : le dernier affiché, ou 0 si le niveau a changé depuis (la barre repart
        /// du début du nouveau niveau). <paramref name="shownLevel"/> négatif = jamais affichée : pas d'animation.
        /// </summary>
        public static float StartRatio(int shownLevel, float shownRatio, int level, float ratio)
        {
            if (shownLevel < 0) return ratio;
            if (shownLevel != level) return 0f;
            return shownRatio;
        }
    }
}
