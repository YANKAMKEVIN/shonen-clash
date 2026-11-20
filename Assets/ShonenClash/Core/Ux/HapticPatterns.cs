namespace ShonenClash.Core.Ux
{
    /// <summary>Événements qui font vibrer le téléphone du joueur local.</summary>
    public enum HapticEvent
    {
        /// <summary>Appui pris en compte sur un bouton de combat.</summary>
        ButtonTap,
        LightHitDealt,
        HeavyHitDealt,
        LightHitTaken,
        HeavyHitTaken,
        /// <summary>Le joueur local est mis K.O.</summary>
        KoTaken,
        GuardBroken,
        /// <summary>Coup d'un ultime (donné ou reçu).</summary>
        UltimateHit,
        /// <summary>Impact final de la cinématique d'ultime, subi par le joueur local.</summary>
        UltimateImpact,
        AuraBuff,
        FormReleased,
    }

    /// <summary>Une impulsion : durée en millisecondes et amplitude de 1 (à peine sensible) à 255 (pleine puissance).</summary>
    public readonly struct HapticPulse
    {
        public readonly int Milliseconds;
        public readonly int Amplitude;
        public HapticPulse(int milliseconds, int amplitude) { Milliseconds = milliseconds; Amplitude = amplitude; }
    }

    /// <summary>
    /// Table des vibrations (données pures, testées hors Unity). Les durées sont celles d'origine ; l'amplitude les gradue :
    /// un coup donné est plus doux qu'un coup reçu, un coup léger plus doux qu'un coup lourd, le K.O. et l'ultime à fond.
    /// La main distingue ainsi ce qui se passe, comme sur une manette.
    /// </summary>
    public static class HapticPatterns
    {
        public const int MaxAmplitude = 255;

        public static HapticPulse For(HapticEvent e)
        {
            switch (e)
            {
                case HapticEvent.ButtonTap: return new HapticPulse(10, 60);
                case HapticEvent.LightHitDealt: return new HapticPulse(18, 70);
                case HapticEvent.HeavyHitDealt: return new HapticPulse(30, 130);
                case HapticEvent.LightHitTaken: return new HapticPulse(30, 150);
                case HapticEvent.HeavyHitTaken: return new HapticPulse(45, 210);
                case HapticEvent.KoTaken: return new HapticPulse(80, 255);
                case HapticEvent.GuardBroken: return new HapticPulse(60, 230);
                case HapticEvent.UltimateHit: return new HapticPulse(120, 255);
                case HapticEvent.UltimateImpact: return new HapticPulse(90, 255);
                case HapticEvent.AuraBuff: return new HapticPulse(25, 90);
                case HapticEvent.FormReleased: return new HapticPulse(50, 140);
                default: return new HapticPulse(30, 150);
            }
        }

        /// <summary>Événements joués à la suite par le bouton TESTER des options : du plus doux au plus fort.</summary>
        static readonly HapticEvent[] TestSequence = { HapticEvent.LightHitDealt, HapticEvent.HeavyHitTaken, HapticEvent.UltimateHit };
        /// <summary>Silence entre deux impulsions du test (ms).</summary>
        public const int TestGapMs = 220;

        /// <summary>
        /// Séquence du test au format des formes d'onde Android : durées (ms) et amplitudes en parallèle, une amplitude 0
        /// étant un silence. Trois impulsions croissantes séparées par <see cref="TestGapMs"/>.
        /// </summary>
        public static void TestWaveform(out long[] timings, out int[] amplitudes)
        {
            int n = TestSequence.Length * 2 - 1;
            timings = new long[n];
            amplitudes = new int[n];
            for (int i = 0; i < TestSequence.Length; i++)
            {
                HapticPulse p = For(TestSequence[i]);
                timings[i * 2] = p.Milliseconds;
                amplitudes[i * 2] = p.Amplitude;
                if (i * 2 + 1 < n) { timings[i * 2 + 1] = TestGapMs; amplitudes[i * 2 + 1] = 0; }
            }
        }
    }
}
