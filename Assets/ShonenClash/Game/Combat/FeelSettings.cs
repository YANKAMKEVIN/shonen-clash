using System;
using System.Reflection;
using UnityEngine;

namespace ShonenClash.Game.Combat
{
    /// <summary>
    /// Réglages du « ressenti » du combat (hit-stop, caméra, bannières, VFX, retours tactiles), regroupés ici pour être
    /// ajustés sans chercher dans le code. Tout est purement visuel : rien ici ne touche la simulation du noyau.
    ///
    /// Interrupteurs :
    /// - <see cref="Enabled"/> : coupe tout le ressenti ajouté (mesures stables : l'autotest peut le couper, le mode endurance
    ///   le coupe automatiquement via <see cref="RefreshFromEnvironment"/>) ;
    /// - <see cref="ReducedMotion"/> : copié de <c>GameSession.ReducedMotion</c> s'il existe (lu par réflexion, une fois par
    ///   combat) ; garde le hit-stop et les flashs mais supprime secousses, ralentis, travellings et défilements.
    /// Les valeurs sont des champs statiques modifiables à chaud (débogage) ; leurs valeurs par défaut sont la référence.
    /// </summary>
    public static class FeelSettings
    {
        /// <summary>Interrupteur général (vrai par défaut).</summary>
        public static bool Enabled = true;
        /// <summary>Mouvements réduits (option d'accessibilité).</summary>
        public static bool ReducedMotion;

        static bool _soak;

        /// <summary>Vrai si le ressenti est actif (interrupteur et hors mode endurance).</summary>
        public static bool Active => Enabled && !_soak;
        /// <summary>Vrai si les effets de mouvement (secousses, ralenti, travellings) sont permis.</summary>
        public static bool MotionAllowed => Active && !ReducedMotion;

        // ------------------------------------------------------------------ hit-stop (gel du rendu, secondes réelles)

        /// <summary>Gel minimal d'un coup touché (coup léger faible).</summary>
        public static float HitStopMin = 0.04f;
        /// <summary>Gel maximal (coup lourd très puissant, ultime, K.O.).</summary>
        public static float HitStopMax = 0.09f;
        /// <summary>Dégâts donnant le gel minimal / maximal (interpolation linéaire entre les deux).</summary>
        public static float HitStopDamageLow = 20f, HitStopDamageHigh = 140f;
        /// <summary>Plancher pour un coup lourd ou une technique.</summary>
        public static float HitStopHeavy = 0.07f;
        /// <summary>Coup bloqué (garde simple).</summary>
        public static float HitStopBlocked = 0.04f;
        /// <summary>Garde parfaite, garde brisée.</summary>
        public static float HitStopPerfectGuard = 0.08f, HitStopGuardBreak = 0.09f;

        // ------------------------------------------------------------------ ralenti de K.O. (rendu seulement)

        public static float KoSlowScale = 0.3f;
        public static float KoSlowSeconds = 0.8f;
        /// <summary>Retour progressif à la vitesse normale après le ralenti.</summary>
        public static float KoSlowRecover = 0.15f;
        /// <summary>Vitesse de rattrapage du retard visuel (1/s) une fois le gel ou le ralenti terminé.</summary>
        public static float VisualCatchUp = 22f;

        // ------------------------------------------------------------------ caméra

        /// <summary>Décalage maximal de la secousse (mètres) et roulis maximal (degrés) à « trauma » = 1.</summary>
        public static float ShakeMaxOffset = 0.24f, ShakeMaxRoll = 2.2f;
        /// <summary>Fréquence du bruit de secousse (Hz) et amortissement exponentiel du trauma (1/s).</summary>
        public static float ShakeFrequency = 24f, ShakeDamping = 6f;
        /// <summary>Trauma par point de dégât, bornes d'un coup.</summary>
        public static float ShakePerDamage = 0.0035f, ShakeMinHit = 0.08f, ShakeMaxHit = 0.6f;
        public static float ShakeBlocked = 0.05f, ShakePerfectGuard = 0.15f, ShakeGuardBreak = 0.4f;
        public static float ShakeUltimateImpact = 0.95f, ShakeZone = 0.3f;
        /// <summary>Trauma entretenu par seconde pendant la charge d'un ultime (le sol tremble).</summary>
        public static float ShakeUltimateCharge = 1.4f;
        /// <summary>Zoom de K.O. : facteur de champ de vision visé, durée d'entrée, de maintien, de sortie.</summary>
        public static float KoZoomFov = 0.82f, KoZoomIn = 0.2f, KoZoomHold = 0.8f, KoZoomOut = 0.5f;
        /// <summary>Champ de vision du plan d'intro et du plan de victoire.</summary>
        public static float IntroFov = 46f, VictoryFov = 50f;
        /// <summary>Plan de victoire : rayon, hauteur, vitesse angulaire (degrés/s), délai après la fin du set.</summary>
        public static float VictoryRadius = 4.2f, VictoryHeight = 1.7f, VictoryOrbitSpeed = 16f, VictoryDelay = 0.7f;

        // ------------------------------------------------------------------ bannières

        /// <summary>« Slam » : échelle de départ, durée de l'écrasement, amplitude (px) et durée de la secousse.</summary>
        public static float SlamScale = 1.4f, SlamSeconds = 0.13f, SlamShakePixels = 26f, SlamShakeSeconds = 0.3f;
        /// <summary>Défilement des bandes diagonales et des traits de vitesse (unités de texture par seconde).</summary>
        public static float StripeScroll = 0.6f, SpeedLineScroll = 3.4f;

        // ------------------------------------------------------------------ VFX

        /// <summary>Aura liée à l'énergie : seuil (ratio 0..1) sous lequel elle est éteinte, intensité au seuil et au plein.</summary>
        public static float AuraEnergyThreshold = 0.35f, AuraEnergyMin = 0.22f, AuraEnergyMax = 0.8f;
        /// <summary>Pulsation supplémentaire quand l'énergie est pleine.</summary>
        public static float AuraFullPulse = 0.18f;
        /// <summary>Anneau de charge d'ultime : période de pulsation (s), rayon de départ et d'arrivée (m).</summary>
        public static float ChargeRingPeriod = 0.36f, ChargeRingFrom = 0.6f, ChargeRingTo = 2.6f;
        /// <summary>Traits de vitesse des ruées : traits émis par seconde.</summary>
        public static float StreakRate = 45f;
        /// <summary>Éclats de garde brisée et de garde parfaite.</summary>
        public static int GuardBreakShards = 14, PerfectGuardShards = 6;

        // ------------------------------------------------------------------ retours tactiles

        /// <summary>Pulsation d'un bouton qui devient disponible : durée, échelle maximale ; idem pour l'ultime.</summary>
        public static float ButtonPulseSeconds = 0.35f, ButtonPulseScale = 1.18f;
        public static float UltiPulseSeconds = 0.55f, UltiPulseScale = 1.28f;
        /// <summary>Clignotement du bouton ATK pendant la fenêtre d'enchaînement : fréquence (Hz) et opacité maximale du halo.</summary>
        public static float ChainBlinkHz = 7f, ChainBlinkAlpha = 0.45f;

        // ------------------------------------------------------------------ calculs

        /// <summary>Durée du hit-stop d'un coup touché selon ses dégâts.</summary>
        public static float HitStopFor(float damage, bool heavy)
        {
            float t = Mathf.InverseLerp(HitStopDamageLow, HitStopDamageHigh, damage);
            float s = Mathf.Lerp(HitStopMin, HitStopMax, t);
            if (heavy && s < HitStopHeavy) s = HitStopHeavy;
            return Mathf.Min(s, HitStopMax);
        }

        /// <summary>Trauma de caméra d'un coup touché selon ses dégâts.</summary>
        public static float ShakeFor(float damage, bool heavy)
        {
            float s = Mathf.Clamp(damage * ShakePerDamage, ShakeMinHit, ShakeMaxHit);
            return heavy ? Mathf.Max(s, 0.25f) : s;
        }

        /// <summary>
        /// Relit l'environnement au début d'un combat : mode endurance (<c>-shonen-autotest-soak</c> ou session en cours)
        /// et option <c>GameSession.ReducedMotion</c> si ce champ (ou cette propriété) booléen existe.
        /// </summary>
        public static void RefreshFromEnvironment()
        {
            _soak = HasArg("-shonen-autotest-soak") || SoakSession.Current != null;
            ReducedMotion = ReadReducedMotion();
        }

        static bool HasArg(string name)
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++) if (args[i] == name) return true;
            }
            catch (Exception) { }
            return false;
        }

        static bool ReadReducedMotion()
        {
            try
            {
                Type t = typeof(Flow.GameSession);
                const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
                FieldInfo f = t.GetField("ReducedMotion", flags);
                if (f != null && f.FieldType == typeof(bool)) return (bool)f.GetValue(null);
                PropertyInfo p = t.GetProperty("ReducedMotion", flags);
                if (p != null && p.PropertyType == typeof(bool) && p.CanRead) return (bool)p.GetValue(null);
            }
            catch (Exception) { }
            return false;
        }
    }
}
