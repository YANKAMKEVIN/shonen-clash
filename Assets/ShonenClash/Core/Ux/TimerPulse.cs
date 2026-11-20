namespace ShonenClash.Core.Ux
{
    /// <summary>
    /// Urgence de fin de manche (calculs purs, testés hors Unity) : dans les dix dernières secondes, le chrono rebondit à
    /// chaque seconde et un court bandeau annonce « 10 SECONDES », pour que l'urgence se voie même son coupé.
    /// </summary>
    public static class TimerPulse
    {
        /// <summary>Nombre de secondes restantes à partir duquel le chrono bat.</summary>
        public const int UrgentSeconds = 10;
        /// <summary>Rebond : échelle au moment du tic et durée du retour à 1.</summary>
        public const float BounceScale = 1.28f, BounceSeconds = 0.26f;
        /// <summary>Texte et durée du bandeau d'annonce.</summary>
        public const string AnnounceText = "10 SECONDES";
        public const float AnnounceSeconds = 0.8f;

        /// <summary>Vrai tant que la manche est en cours et qu'il reste de 1 à <see cref="UrgentSeconds"/> secondes.</summary>
        public static bool IsUrgent(int secondsLeft, bool live) => live && secondsLeft > 0 && secondsLeft <= UrgentSeconds;

        /// <summary>Vrai quand l'affichage vient de perdre une seconde en zone d'urgence : tic sonore et rebond.</summary>
        public static bool ShouldBeat(int previousSeconds, int secondsLeft, bool live)
        {
            return previousSeconds >= 0 && secondsLeft < previousSeconds && IsUrgent(secondsLeft, live);
        }

        /// <summary>Vrai une seule fois par manche : au passage de 11 à 10 secondes.</summary>
        public static bool ShouldAnnounce(int previousSeconds, int secondsLeft, bool live)
        {
            return live && secondsLeft == UrgentSeconds && previousSeconds > UrgentSeconds;
        }

        /// <summary>Échelle du chiffre <paramref name="sinceBeat"/> secondes après un tic : part de <see cref="BounceScale"/> et retombe vite à 1.</summary>
        public static float Scale(float sinceBeat)
        {
            if (sinceBeat < 0f || sinceBeat >= BounceSeconds) return 1f;
            float k = 1f - sinceBeat / BounceSeconds;
            return 1f + (BounceScale - 1f) * k * k;
        }
    }
}
