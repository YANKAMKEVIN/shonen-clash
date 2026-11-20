using System;

namespace ShonenClash.Core.Ux
{
    /// <summary>
    /// Mise en scène de l'écran de résultat (calculs purs, testés hors Unity) : le titre tombe, les lignes se déroulent
    /// une à une, les compteurs montent, le rang de combo est tamponné, puis les boutons s'activent après un délai pour
    /// qu'un appui en cours ne relance pas un combat par accident. Tous les temps sont en secondes depuis l'affichage.
    /// </summary>
    public static class ResultTimeline
    {
        /// <summary>Chute du titre : échelle de départ et durée.</summary>
        public const float TitleFromScale = 1.7f, TitleSeconds = 0.16f;
        /// <summary>Lignes : début de la première, écart entre deux lignes, durée du fondu, glissement (px).</summary>
        public const float FirstLine = 0.30f, LineStep = 0.16f, LineFade = 0.18f, LineSlidePixels = 60f;
        /// <summary>Durée de la montée d'un compteur à partir du début de sa ligne.</summary>
        public const float CountSeconds = 0.35f;
        /// <summary>Tampon du rang : échelle de départ et durée de l'écrasement.</summary>
        public const float StampFromScale = 2.4f, StampSeconds = 0.12f;
        /// <summary>Délai entre la fin de la mise en scène (ou l'affichage, sans mise en scène) et l'activation des boutons.</summary>
        public const float ButtonsDelay = 0.6f;

        /// <summary>Échelle du titre : accélère de <see cref="TitleFromScale"/> à 1 (comme les bandeaux de manche).</summary>
        public static float TitleScale(float t)
        {
            if (t <= 0f) return TitleFromScale;
            if (t >= TitleSeconds) return 1f;
            float u = t / TitleSeconds;
            return TitleFromScale + (1f - TitleFromScale) * u * u;
        }

        /// <summary>Début de la ligne <paramref name="line"/> (0 = première).</summary>
        public static float LineStart(int line) => FirstLine + (line < 0 ? 0 : line) * LineStep;

        /// <summary>Opacité d'une ligne (0 avant son début, 1 après son fondu).</summary>
        public static float LineAlpha(int line, float t) => Clamp01((t - LineStart(line)) / LineFade);

        /// <summary>Décalage horizontal d'une ligne (px) : elle arrive en glissant et s'arrête à 0.</summary>
        public static float LineOffset(int line, float t)
        {
            float k = 1f - LineAlpha(line, t);
            return LineSlidePixels * k * k;
        }

        /// <summary>Compteur qui monte de 0 à <paramref name="target"/> ; <paramref name="sinceLineStart"/> = temps depuis le début de sa ligne.</summary>
        public static int Count(int target, float sinceLineStart)
        {
            if (target <= 0 || sinceLineStart <= 0f) return 0;
            if (sinceLineStart >= CountSeconds) return target;
            return (int)Math.Floor(target * (double)(sinceLineStart / CountSeconds));
        }

        /// <summary>Instant du tampon du rang : quand le compteur de sa ligne a fini de monter.</summary>
        public static float StampTime(int line) => LineStart(line) + CountSeconds;

        /// <summary>Échelle du tampon ; 0 tant qu'il n'est pas posé (à masquer).</summary>
        public static float StampScale(int line, float t)
        {
            float since = t - StampTime(line);
            if (since < 0f) return 0f;
            if (since >= StampSeconds) return 1f;
            float u = since / StampSeconds;
            return StampFromScale + (1f - StampFromScale) * u * u;
        }

        /// <summary>Fin de la mise en scène pour <paramref name="lineCount"/> lignes (compteurs et tampon compris).</summary>
        public static float RevealEnd(int lineCount)
        {
            int last = lineCount > 0 ? lineCount - 1 : 0;
            return LineStart(last) + CountSeconds + StampSeconds;
        }

        /// <summary>Vrai quand les boutons peuvent réagir ; <paramref name="staged"/> faux = tout est affiché d'un coup.</summary>
        public static bool ButtonsEnabled(float t, int lineCount, bool staged)
        {
            return t >= (staged ? RevealEnd(lineCount) : 0f) + ButtonsDelay;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
