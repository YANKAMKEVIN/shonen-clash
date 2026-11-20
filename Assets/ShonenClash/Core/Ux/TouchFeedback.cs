using System;

namespace ShonenClash.Core.Ux
{
    /// <summary>
    /// Retour au toucher des boutons de combat (calculs purs, testés hors Unity) : échelle d'un bouton enfoncé et
    /// secousse horizontale d'un bouton refusé (technique ou ultime indisponible).
    /// </summary>
    public static class TouchFeedback
    {
        /// <summary>Échelle d'un bouton tant que le doigt est posé.</summary>
        public const float PressedScale = 0.92f;
        /// <summary>Vitesse de suivi de l'échelle (1/s) : l'enfoncement est atteint en deux ou trois images.</summary>
        public const float FollowRate = 32f;
        /// <summary>Vibration d'un appui pris en compte (ms).</summary>
        public const int PressHapticMs = 10;
        /// <summary>Secousse d'un appui refusé : durée (s), amplitude (px du canvas de référence), allers-retours.</summary>
        public const float DeniedSeconds = 0.24f;
        public const float DeniedPixels = 12f;
        public const float DeniedCycles = 3f;

        /// <summary>Fait avancer l'échelle affichée vers sa cible (enfoncé ou relâché), sans jamais la dépasser.</summary>
        public static float StepScale(float current, bool pressed, float dt)
        {
            float target = pressed ? PressedScale : 1f;
            if (dt <= 0f) return current;
            float k = dt * FollowRate;
            if (k >= 1f) return target;
            float next = current + (target - current) * k;
            return Math.Abs(next - target) < 0.001f ? target : next;
        }

        /// <summary>
        /// Décalage horizontal (px) d'un bouton refusé, <paramref name="elapsed"/> secondes après l'appui : sinusoïde amortie
        /// qui part de 0, et vaut exactement 0 hors de la secousse.
        /// </summary>
        public static float DeniedOffset(float elapsed)
        {
            if (elapsed <= 0f || elapsed >= DeniedSeconds) return 0f;
            float k = elapsed / DeniedSeconds;
            float damp = (1f - k) * (1f - k);
            return (float)Math.Sin(k * DeniedCycles * 2.0 * Math.PI) * DeniedPixels * damp;
        }
    }
}
