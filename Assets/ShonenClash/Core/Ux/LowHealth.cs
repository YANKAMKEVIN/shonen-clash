namespace ShonenClash.Core.Ux
{
    /// <summary>
    /// Signal de PV critiques du HUD (calculs purs, testés hors Unity) : seuil avec hystérésis, rythme du battement de cœur
    /// (plus rapide quand la vie baisse), forme du battement et opacité du voile rouge des bords de l'écran.
    /// </summary>
    public static class LowHealth
    {
        /// <summary>Part des PV sous laquelle l'alerte se déclenche.</summary>
        public const float EnterRatio = 0.25f;
        /// <summary>Part des PV au-dessus de laquelle l'alerte s'arrête (plus haute que l'entrée : pas de clignotement au seuil).</summary>
        public const float ExitRatio = 0.30f;
        /// <summary>Période du battement au seuil et à l'agonie (secondes).</summary>
        public const float SlowBeat = 1.0f, FastBeat = 0.55f;
        /// <summary>Opacité du voile rouge : plancher au seuil, plancher à l'agonie, supplément au sommet d'un battement.</summary>
        public const float VeilAtThreshold = 0.20f, VeilAtDeath = 0.42f, VeilBeat = 0.22f;

        /// <summary>Vrai si l'alerte doit être affichée ; un combattant à 0 PV (K.O.) ne la déclenche pas.</summary>
        public static bool IsCritical(bool wasCritical, float hpRatio)
        {
            if (hpRatio <= 0f) return false;
            return hpRatio < (wasCritical ? ExitRatio : EnterRatio);
        }

        /// <summary>Gravité de 0 (au seuil) à 1 (plus de PV).</summary>
        public static float Severity(float hpRatio)
        {
            float k = 1f - hpRatio / EnterRatio;
            return k < 0f ? 0f : k > 1f ? 1f : k;
        }

        /// <summary>Durée d'un battement de cœur pour cette part de PV.</summary>
        public static float BeatPeriod(float hpRatio) => SlowBeat + (FastBeat - SlowBeat) * Severity(hpRatio);

        /// <summary>
        /// Forme d'un battement sur une période (<paramref name="phase"/> de 0 à 1) : un coup fort puis un écho plus faible,
        /// chacun retombant à 0. Valeur de 0 à 1.
        /// </summary>
        public static float BeatShape(float phase)
        {
            phase -= (float)System.Math.Floor(phase);
            float first = phase < 0.22f ? 1f - phase / 0.22f : 0f;
            float second = phase >= 0.28f && phase < 0.52f ? 0.6f * (1f - (phase - 0.28f) / 0.24f) : 0f;
            return first > second ? first : second;
        }

        /// <summary>Opacité du voile rouge ; <paramref name="beat"/> = <see cref="BeatShape"/> (0 en mouvements réduits).</summary>
        public static float VeilAlpha(float hpRatio, float beat)
        {
            float floor = VeilAtThreshold + (VeilAtDeath - VeilAtThreshold) * Severity(hpRatio);
            float b = beat < 0f ? 0f : beat > 1f ? 1f : beat;
            return floor + VeilBeat * b;
        }
    }
}
