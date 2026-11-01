using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Résultat du rendu d'un morceau (thread de fond) : échantillons stéréo entrelacés à 22,05 kHz prêts pour
    /// <c>AudioClip.SetData</c>, et mesures de coût et de niveau.
    /// </summary>
    public sealed class MusicData
    {
        public string Id;
        public bool Loop;
        public int SampleRate;
        public float Bpm;

        /// <summary>Couche de base (toujours audible), stéréo entrelacée.</summary>
        public float[] Base;

        /// <summary>Couche d'intensité (percussions ajoutées quand le combat chauffe), stéréo entrelacée, même longueur que la base ; null si absente.</summary>
        public float[] Drive;

        /// <summary>Durée du morceau en secondes (boucle exacte, ou jingle avec sa queue).</summary>
        public float Seconds;

        /// <summary>Pic de la somme base + couche d'intensité (−6 dBFS).</summary>
        public float Peak;

        /// <summary>Niveau efficace (RMS) de la couche de base en dBFS.</summary>
        public float RmsDb;

        /// <summary>Réduction maximale appliquée par le limiteur transparent (dB, positif).</summary>
        public float LimiterDb;

        /// <summary>Temps de calcul sur un seul cœur (ms).</summary>
        public double CpuMs;

        /// <summary>Nombre de frames (un échantillon par canal).</summary>
        public int Frames => Base.Length / 2;
    }

    /// <summary>
    /// Synthèse de musique procédurale : à partir d'un <see cref="MusicMotif"/> (accords, basse, nappe, percussions, lignes mélodiques écrites),
    /// génère une boucle stéréo sans clic (les résonances qui dépassent la fin sont repliées sur le début : fondu enchaîné naturel) ou un jingle.
    /// C# pur, déterministe (aucun hasard non seedé), exécutable sur un thread de fond. Tout est synthétisé directement à 22,05 kHz.
    /// Les mesures identiques (nappe, basse, percussions) ne sont synthétisées qu'une fois puis recopiées.
    /// <para>
    /// Mixage : chaque couche (lead, nappe, basse, batterie, couche d'intensité) est rendue à part, normalisée à son niveau de référence
    /// (<see cref="LeadDb"/>, <see cref="PadDb"/>, <see cref="BassDb"/>, <see cref="DrumDb"/>, <see cref="DriveDb"/>, pic de la couche) puis sommée ;
    /// la somme passe dans un limiteur à anticipation (sans distorsion) et sort avec un pic de −6 dBFS.
    /// </para>
    /// </summary>
    public static class MusicSynth
    {
        /// <summary>Fréquence d'échantillonnage des clips produits.</summary>
        public const int OutputRate = 22050;

        /// <summary>Pic cible de la somme (−6 dBFS).</summary>
        public const float PeakTarget = 0.5012f;

        // Niveaux de référence des couches (dB, pic de la couche avant sommation).
        public const float LeadDb = -8f;
        public const float PadDb = -14f;
        public const float BassDb = -10f;
        public const float DrumDb = -9f;
        public const float DriveDb = -11f;

        /// <summary>Niveau efficace visé pour la couche de base (dBFS) : le limiteur peut monter le gain jusqu'à <see cref="MaxBoostDb"/> pour s'en approcher.</summary>
        public const float TargetRmsDb = -19.5f;

        /// <summary>Écart minimal entre le niveau de référence d'une couche et son niveau efficace (dB) : plafonne les couches très tenues.</summary>
        public const float MinCrestDb = 10.5f;

        /// <summary>Gain maximal poussé dans le limiteur pour rapprocher le niveau efficace de la cible (dB).</summary>
        public const float MaxBoostDb = 4.5f;

#if MUSIC_PROFILE
        public static class Profile
        {
            public static readonly Dictionary<string, double> Totals = new Dictionary<string, double>();
            public static void Add(string name, double ms)
            {
                Totals.TryGetValue(name, out double v);
                Totals[name] = v + ms;
            }
        }
#endif

        /// <summary>Rend un morceau complet. Thread de fond autorisé.</summary>
        public static MusicData Render(MusicMotif motif)
        {
            long t0 = Stopwatch.GetTimestamp();
            MusicData data = new Renderer(motif).Run();
            data.CpuMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            return data;
        }

        /// <summary>Fréquence en Hz d'une note MIDI (69 = la 440).</summary>
        public static float Hz(float midi)
        {
            return 440f * MathF.Pow(2f, (midi - 69f) / 12f);
        }

        private static int Mod(int a, int n)
        {
            int r = a % n;
            return r < 0 ? r + n : r;
        }

        private static int FloorDiv(int a, int n)
        {
            return a >= 0 ? a / n : -((-a + n - 1) / n);
        }

        private static float DbToLin(float db)
        {
            return MathF.Pow(10f, db / 20f);
        }

        // ================================================================== briques de synthèse (22,05 kHz)

        private static class Dsp
        {
            private const int R = OutputRate;
            private const float TwoPi = 6.2831853f;

            public static float[] Alloc(float seconds)
            {
                return new float[Math.Max(1, (int)(seconds * R))];
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static float PolyBlep(float t, float dt)
            {
                if (t < dt)
                {
                    t /= dt;
                    return t + t - t * t - 1f;
                }
                if (t > 1f - dt)
                {
                    t = (t - 1f) / dt;
                    return t * t + t + t + 1f;
                }
                return 0f;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static float Osc(Wave w, float ph, float dt, float duty)
            {
                switch (w)
                {
                    case Wave.Square:
                    {
                        float s = ph < duty ? 1f : -1f;
                        s += PolyBlep(ph, dt);
                        float p2 = ph + 1f - duty;
                        if (p2 >= 1f) p2 -= 1f;
                        return s - PolyBlep(p2, dt);
                    }
                    case Wave.Saw:
                        return 2f * ph - 1f - PolyBlep(ph, dt);
                    case Wave.Triangle:
                        return 4f * MathF.Abs(ph - 0.5f) - 1f;
                    default:
                        return MathF.Sin(TwoPi * ph);
                }
            }

            /// <summary>
            /// Une note : un oscillateur (ou deux désaccordés de ±<paramref name="detune"/>), glissando exponentiel de f0 à f1 (0 = aucun),
            /// vibrato dont la profondeur monte après <paramref name="vibDelay"/> secondes, attaque en glissando (<paramref name="scoopCents"/>
            /// en dessous de la hauteur, remontés en <paramref name="scoopSec"/>). La fréquence et l'enveloppe sont recalculées tous les
            /// 4 échantillons (assez fin : le vibrato dure 200 ms par cycle et l'attaque la plus courte 22 échantillons).
            /// </summary>
            public static void Tone(float[] d, Wave wave, float f0, float f1, float start, float dur, float gain, Adsr env,
                float duty = 0.5f, float detune = 0f, float vibHz = 0f, float vibDepth = 0f, float vibDelay = 0f,
                float scoopCents = 0f, float scoopSec = 0f)
            {
                int first = (int)(start * R);
                int count = (int)(dur * R);
                if (first >= d.Length || count <= 0) return;
                if (first < 0) first = 0;
                if (first + count > d.Length) count = d.Length - first;

                const int Chunk = 4;
                float inv = 1f / R;
                float chunkRatio = f1 > 0f && f1 != f0 ? (float)Math.Pow(f1 / f0, (double)Chunk / count) : 1f;
                float freq = f0;
                bool two = detune > 0f;
                float r0 = two ? 1f - detune : 1f;
                float r1 = 1f + detune;
                float g = two ? gain * 0.7071f : gain;
                float ph0 = 0f;
                float ph1 = 0.37f;

                bool vib = vibDepth > 0f && vibHz > 0f;
                float vw = TwoPi * vibHz * inv * Chunk;
                float vcw = MathF.Cos(vw);
                float vsw = MathF.Sin(vw);
                float vc = 1f;
                float vs = 0f;
                int vibStart = (int)(vibDelay * R);
                int vibFull = vibStart + (int)(0.35f * R);
                float vibRamp = 1f / (0.35f * R);

                int scoopN = scoopSec > 0f ? (int)(scoopSec * R) : 0;

                float e = env.Evaluate(0f, dur);
                for (int i = 0; i < count; i += Chunk)
                {
                    float f = freq;
                    if (vib)
                    {
                        float ns = vs * vcw + vc * vsw;
                        vc = vc * vcw - vs * vsw;
                        vs = ns;
                        float amt = i < vibStart ? 0f : i < vibFull ? (i - vibStart) * vibRamp : 1f;
                        f *= 1f + vibDepth * amt * vs;
                    }
                    if (i < scoopN)
                    {
                        float x = 1f - i / (float)scoopN;
                        f *= MathF.Pow(2f, -scoopCents / 1200f * x * x);
                    }
                    float dt0 = f * r0 * inv;
                    float dt1 = f * r1 * inv;

                    float eNext = env.Evaluate((i + Chunk) * inv, dur);
                    float de = (eNext - e) * (1f / Chunk);
                    int end = Math.Min(count, i + Chunk);
                    for (int k = i; k < end; k++)
                    {
                        float s = Osc(wave, ph0, dt0, duty);
                        ph0 += dt0;
                        if (ph0 >= 1f) ph0 -= 1f;
                        if (two)
                        {
                            s += Osc(wave, ph1, dt1, duty);
                            ph1 += dt1;
                            if (ph1 >= 1f) ph1 -= 1f;
                        }
                        d[first + k] += s * g * e;
                        e += de;
                    }
                    e = eNext;
                    freq *= chunkRatio;
                }
            }

            /// <summary>Bruit blanc filtré (passe-bas et passe-haut à un pôle, coupures glissantes).</summary>
            public static void Noise(float[] d, uint seed, float start, float dur, float gain, Adsr env,
                float lpStart = 0f, float lpEnd = 0f, float hpStart = 0f, float hpEnd = 0f)
            {
                int first = (int)(start * R);
                int count = (int)(dur * R);
                if (first >= d.Length || count <= 0) return;
                if (first < 0) first = 0;
                if (first + count > d.Length) count = d.Length - first;

                uint rng = seed == 0 ? 1u : seed;
                bool useLp = lpStart > 0f;
                bool useHp = hpStart > 0f;
                float lpState = 0f;
                float hpState = 0f;
                float lpA = 1f;
                float hpA = 0f;
                float inv = 1f / R;
                float maxFc = R * 0.45f;
                float e = env.Evaluate(0f, dur);
                float eNext = env.Evaluate(4 * inv, dur);
                float de = (eNext - e) * 0.25f;

                for (int i = 0; i < count; i++)
                {
                    if ((i & 15) == 0)
                    {
                        float x = i / (float)count;
                        if (useLp)
                        {
                            float fc = Math.Min(maxFc, lpStart * (float)Math.Pow(lpEnd / lpStart, x));
                            lpA = 1f - (float)Math.Exp(-TwoPi * fc * inv);
                        }
                        if (useHp)
                        {
                            float fc = Math.Min(maxFc, hpStart * (float)Math.Pow(hpEnd / hpStart, x));
                            hpA = 1f - (float)Math.Exp(-TwoPi * fc * inv);
                        }
                    }

                    float n = (SfxSynth.NextRandom(ref rng) >> 8) * (1f / 8388608f) - 1f;
                    if (useLp)
                    {
                        lpState += lpA * (n - lpState);
                        n = lpState;
                    }
                    if (useHp)
                    {
                        hpState += hpA * (n - hpState);
                        n -= hpState;
                    }
                    d[first + i] += n * gain * e;
                    e += de;
                    if ((i & 3) == 3)
                    {
                        e = eNext;
                        eNext = env.Evaluate((i + 5) * inv, dur);
                        de = (eNext - e) * 0.25f;
                    }
                }
            }

            /// <summary>Cloche : partiels inharmoniques à décroissance exponentielle (oscillateurs en rotation, sans sinus par échantillon).</summary>
            public static void Bell(float[] d, float baseFreq, float[] ratios, float[] amps, float start, float dur, float gain, float decay)
            {
                int first = (int)(start * R);
                int count = (int)(dur * R);
                if (first >= d.Length || count <= 0) return;
                if (first < 0) first = 0;
                if (first + count > d.Length) count = d.Length - first;

                const int attack = 22;
                int fade = Math.Min(count / 4, R / 10);      // fondu de fin : pas de coupure sèche si la cloche résonne encore
                for (int p = 0; p < ratios.Length; p++)
                {
                    float freq = baseFreq * ratios[p];
                    if (freq >= R * 0.45f) continue;
                    float amp = (amps != null ? amps[p] : 1f / (1f + p)) * gain;
                    float tau = decay / (1f + 0.45f * p);
                    float mul = (float)Math.Exp(-1.0 / (tau * R));
                    float w = TwoPi * freq / R;
                    float cw = MathF.Cos(w);
                    float sw = MathF.Sin(w);
                    float c = 1f;
                    float s = 0f;
                    float env = 1f;
                    for (int i = 0; i < count; i++)
                    {
                        float a = i < attack ? i / (float)attack : 1f;
                        if (i >= count - fade) a *= (count - i) / (float)fade;
                        d[first + i] += s * amp * env * a;
                        float ns = s * cw + c * sw;
                        c = c * cw - s * sw;
                        s = ns;
                        env *= mul;
                        if (env < 0.002f) break;
                    }
                }
            }

            public static void LowPass(float[] buf, float cutoff)
            {
                float a = 1f - (float)Math.Exp(-TwoPi * cutoff / R);
                float y = 0f;
                for (int i = 0; i < buf.Length; i++)
                {
                    y += a * (buf[i] - y);
                    buf[i] = y;
                }
            }

            /// <summary>Passe-bas à coupure automatisée : <paramref name="curve"/> = paires (seconde, Hz), interpolation exponentielle.</summary>
            public static void LowPassCurve(float[] buf, float[] curve)
            {
                int np = curve.Length / 2;
                int seg = 0;
                float y = 0f;
                float a = 1f;
                for (int i = 0; i < buf.Length; i++)
                {
                    if ((i & 31) == 0)
                    {
                        float t = i / (float)R;
                        while (seg + 1 < np && t >= curve[2 * (seg + 1)]) seg++;
                        float fc;
                        if (seg + 1 >= np || t <= curve[2 * seg])
                        {
                            fc = curve[2 * seg + 1];
                        }
                        else
                        {
                            float t0 = curve[2 * seg];
                            float t1 = curve[2 * (seg + 1)];
                            float x = (t - t0) / (t1 - t0);
                            fc = curve[2 * seg + 1] * (float)Math.Pow(curve[2 * (seg + 1) + 1] / curve[2 * seg + 1], x);
                        }
                        a = 1f - (float)Math.Exp(-TwoPi * fc / R);
                    }
                    y += a * (buf[i] - y);
                    buf[i] = y;
                }
            }

            /// <summary>Écho à rétroaction, avec adoucissement des répétitions (<paramref name="damp"/> : 1 = aucun filtrage).</summary>
            public static void Echo(float[] buf, int delay, float gain, float damp)
            {
                float lp = 0f;
                for (int i = delay; i < buf.Length; i++)
                {
                    lp += damp * (buf[i - delay] - lp);
                    buf[i] += gain * lp;
                }
            }

            public static void FadeIn(float[] buf, float seconds)
            {
                int n = Math.Min(buf.Length, Math.Max(1, (int)(seconds * R)));
                for (int i = 0; i < n; i++) buf[i] *= i / (float)n;
            }

            public static void FadeOut(float[] buf, float seconds)
            {
                int n = Math.Min(buf.Length, Math.Max(1, (int)(seconds * R)));
                for (int i = 0; i < n; i++) buf[buf.Length - 1 - i] *= i / (float)n;
            }

            private static readonly int[] CombMsL = { 297, 371, 411, 437 };
            private static readonly int[] CombMsR = { 315, 353, 399, 451 };

            /// <summary>
            /// Petite réverbération (quatre filtres en peigne de 30 à 45 ms avec adoucissement des aigus dans la boucle de rétroaction),
            /// différente à gauche et à droite : un « délai court + filtrage » qui élargit la nappe sans la noyer.
            /// </summary>
            public static void Reverb(float[] l, float[] r, int length, float wet)
            {
                if (wet <= 0f) return;
                Comb(l, length, CombMsL, wet);
                Comb(r, length, CombMsR, wet);
            }

            private static void Comb(float[] x, int length, int[] tenthsOfMs, float wet)
            {
                int d0 = tenthsOfMs[0] * R / 10000, d1 = tenthsOfMs[1] * R / 10000, d2 = tenthsOfMs[2] * R / 10000, d3 = tenthsOfMs[3] * R / 10000;
                float[] r0 = new float[d0], r1 = new float[d1], r2 = new float[d2], r3 = new float[d3];
                int i0 = 0, i1 = 0, i2 = 0, i3 = 0;
                float f0 = 0f, f1 = 0f, f2 = 0f, f3 = 0f;
                const float fb = 0.66f;
                const float damp = 0.45f;
                const float keep = 1f - damp;
                float k = wet * 0.25f;
                for (int i = 0; i < length; i++)
                {
                    float xi = x[i];
                    float o0 = r0[i0], o1 = r1[i1], o2 = r2[i2], o3 = r3[i3];
                    f0 = o0 * keep + f0 * damp;
                    f1 = o1 * keep + f1 * damp;
                    f2 = o2 * keep + f2 * damp;
                    f3 = o3 * keep + f3 * damp;
                    r0[i0] = xi + f0 * fb;
                    r1[i1] = xi + f1 * fb;
                    r2[i2] = xi + f2 * fb;
                    r3[i3] = xi + f3 * fb;
                    if (++i0 == d0) i0 = 0;
                    if (++i1 == d1) i1 = 0;
                    if (++i2 == d2) i2 = 0;
                    if (++i3 == d3) i3 = 0;
                    x[i] = xi + (o0 + o1 + o2 + o3) * k;
                }
            }
        }

        // ================================================================== rendu d'un morceau

        private sealed class Renderer
        {
            private const int R = OutputRate;

            // Panoramique des couches
            private const float BassPan = 0f;
            private const float PadPan = 0.55f;
            private static readonly float[] DrumPan = { 0f, 0.1f, 0.4f, -0.35f };
            private static readonly float[] DrumMix = { 1f, 0.8f, 0.55f, 0.8f };

            private readonly MusicMotif m;
            private readonly float spb;
            private readonly float stepLen;
            private readonly float barLen;
            private readonly int loopSamples;
            private readonly int totalSamples;
            private readonly int outLen;
            private readonly bool hasDrive;

            // Couche en cours de rendu (stéréo, avec la queue) et sommes finales
            private readonly float[] stemL, stemR;
            private readonly float[] baseL, baseR;
            private readonly float[] driveL, driveR;

            private readonly Dictionary<string, float[]> cache = new Dictionary<string, float[]>();
            private readonly StringBuilder sb = new StringBuilder(160);
            private readonly int[] bassMidi = new int[16];
            private readonly int[] bassLows;
            private double dcBaseL, dcBaseR, dcDriveL, dcDriveR;   // composantes continues cumulées des sommes

            public Renderer(MusicMotif motif)
            {
                m = motif;
                spb = 60f / m.Bpm;
                stepLen = spb * 0.25f;
                barLen = spb * 4f;
                loopSamples = (int)Math.Round(m.Bars * barLen * R);
                float tail = m.Loop ? 2.0f : m.JingleTail;
                totalSamples = loopSamples + (int)(tail * R);
                outLen = m.Loop ? loopSamples : totalSamples;

                bassLows = ComputeBassLows();
                stemL = new float[totalSamples];
                stemR = new float[totalSamples];
                baseL = new float[outLen];
                baseR = new float[outLen];
                for (int i = 0; i < m.Sections.Length; i++)
                {
                    if (m.Sections[i].Drive != null) hasDrive = true;
                }
                if (hasDrive)
                {
                    driveL = new float[outLen];
                    driveR = new float[outLen];
                }
            }

            // ------------------------------------------------------------------ déroulé

            public MusicData Run()
            {
#if MUSIC_PROFILE
                long t = Stopwatch.GetTimestamp();
                void Lap(string name)
                {
                    long n = Stopwatch.GetTimestamp();
                    Profile.Add(name, (n - t) * 1000.0 / Stopwatch.Frequency);
                    t = n;
                }
#endif
                // Basse
                ClearStem();
                for (int b = 0; b < m.Bars; b++) RenderBass(b);
                FinishStem(BassDb + m.BassTrimDb, baseL, baseR, ref dcBaseL, ref dcBaseR);
#if MUSIC_PROFILE
                Lap("basse");
#endif

                // Nappe
                ClearStem();
                for (int b = 0; b < m.Bars; b++) RenderPad(b);
#if MUSIC_PROFILE
                Lap("nappe");
#endif
                Dsp.Reverb(stemL, stemR, totalSamples, SectionAt(0).PadReverb);
                FinishStem(PadDb + m.PadTrimDb, baseL, baseR, ref dcBaseL, ref dcBaseR);
#if MUSIC_PROFILE
                Lap("reverb");
#endif

                // Lead : lignes écrites
                ClearStem();
                if (m.Lines != null)
                {
                    for (int i = 0; i < m.Lines.Length; i++) RenderLine(m.Lines[i]);
                }
                FinishStem(LeadDb + m.LeadTrimDb, baseL, baseR, ref dcBaseL, ref dcBaseR);
#if MUSIC_PROFILE
                Lap("lead");
#endif

                // Batterie
                ClearStem();
                for (int b = 0; b < m.Bars; b++) RenderDrums(b, false);
                FinishStem(DrumDb + m.DrumTrimDb, baseL, baseR, ref dcBaseL, ref dcBaseR);
#if MUSIC_PROFILE
                Lap("batterie");
#endif

                // Couche d'intensité
                if (hasDrive)
                {
                    ClearStem();
                    for (int b = 0; b < m.Bars; b++) RenderDrums(b, true);
                    FinishStem(DriveDb + m.DrumTrimDb, driveL, driveR, ref dcDriveL, ref dcDriveR);
                }
#if MUSIC_PROFILE
                Lap("intensité");
#endif

                MusicData data = Master();
#if MUSIC_PROFILE
                Lap("master");
#endif
                return data;
            }

            private MusicSection SectionAt(int bar)
            {
                int total = 0;
                for (int i = 0; i < m.Sections.Length; i++) total += m.Sections[i].Bars;
                int pos = bar % total;
                int acc = 0;
                for (int i = 0; i < m.Sections.Length; i++)
                {
                    acc += m.Sections[i].Bars;
                    if (pos < acc) return m.Sections[i];
                }
                return m.Sections[0];
            }

            private Chord ChordAt(int bar)
            {
                return m.Chords[Mod(bar, m.Chords.Length)];
            }

            private int RootPc(int bar)
            {
                return Mod(m.KeyRoot + ChordAt(bar).Root, 12);
            }

            /// <summary>Instant d'une double-croche dans la mesure, avec le swing sur les contretemps de croche.</summary>
            private float TimeOf(int step)
            {
                float t = step * stepLen;
                if ((step & 3) == 2) t += m.Swing * 2f * stepLen;
                return t;
            }

            private string Slice(string pattern, int bar)
            {
                int off = (bar * 16) % pattern.Length;
                sb.Length = 0;
                for (int i = 0; i < 16; i++) sb.Append(pattern[(off + i) % pattern.Length]);
                return sb.ToString();
            }

            private static string K(float v)
            {
                return ((int)(v * 1000f)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            // ------------------------------------------------------------------ couches

            private void ClearStem()
            {
                Array.Clear(stemL, 0, stemL.Length);
                Array.Clear(stemR, 0, stemR.Length);
            }

            /// <summary>Replie la queue (boucle), normalise le pic de la couche à son niveau de référence, puis l'ajoute à la somme.</summary>
            private void FinishStem(float levelDb, float[] dstL, float[] dstR, ref double dcL, ref double dcR)
            {
                if (m.Loop)
                {
                    int tail = Math.Min(totalSamples - loopSamples, loopSamples);
                    for (int i = 0; i < tail; i++)
                    {
                        stemL[i] += stemL[loopSamples + i];
                        stemR[i] += stemR[loopSamples + i];
                    }
                }

                float peak = 0f;
                double sq = 0;
                for (int i = 0; i < outLen; i++)
                {
                    float l = stemL[i];
                    float r = stemR[i];
                    sq += l * l + r * r;
                    float a = l < 0f ? -l : l;
                    float b = r < 0f ? -r : r;
                    if (a > peak) peak = a;
                    if (b > peak) peak = b;
                }
                if (peak < 1e-6f) return;

                float g = DbToLin(levelDb) / peak;

                // Une couche très tenue (basse sinus, nappe) a un pic proche de son niveau efficace : elle écraserait les autres.
                // Son niveau efficace est donc plafonné à « niveau de référence - MinCrestDb ».
                float rms = (float)Math.Sqrt(sq / (2.0 * outLen));
                float gRms = DbToLin(levelDb - MinCrestDb) / Math.Max(1e-9f, rms);
                if (gRms < g) g = gRms;
#if MUSIC_PROFILE
                Profile.Add("rms[" + levelDb.ToString("F0") + "]", 20.0 * Math.Log10(rms * g + 1e-9));
#endif
                double sumL = 0, sumR = 0;
                for (int i = 0; i < outLen; i++)
                {
                    float l = stemL[i] * g;
                    float r = stemR[i] * g;
                    dstL[i] += l;
                    dstR[i] += r;
                    sumL += l;
                    sumR += r;
                }
                dcL += sumL / outLen;
                dcR += sumR / outLen;
            }

            private static void Pan(float pan, out float gl, out float gr)
            {
                float a = (pan + 1f) * 0.7853982f;   // puissance constante
                gl = MathF.Cos(a);
                gr = MathF.Sin(a);
            }

            /// <summary>Ajoute une couche mono dans la couche en cours à partir de l'instant <paramref name="start"/> (secondes).</summary>
            private void MixInto(float[] src, float pan, float gain, float start)
            {
                Pan(pan, out float gl, out float gr);
                gl *= gain;
                gr *= gain;
                int first = (int)(start * R);
                int n = Math.Min(src.Length, totalSamples - first);
                for (int i = 0; i < n; i++)
                {
                    float s = src[i];
                    stemL[first + i] += s * gl;
                    stemR[first + i] += s * gr;
                }
            }

            // ------------------------------------------------------------------ basse

            /// <summary>Décalage en demi-tons, depuis la fondamentale (de hauteur <paramref name="pc"/>), de la note située <paramref name="steps"/> crans de la gamme au-dessus.</summary>
            private int ScaleOffset(int pc, int steps)
            {
                int[] sc = m.Scale;
                int rel = Mod(pc - m.KeyRoot, 12);
                int idx = 0;
                for (int i = 0; i < sc.Length; i++)
                {
                    if (sc[i] <= rel) idx = i;
                }
                int pos = idx + steps;
                int oct = FloorDiv(pos, sc.Length);
                int d = pos - oct * sc.Length;
                return sc[d] + 12 * oct - sc[idx];
            }

            private const int BassMin = 38;
            private const int BassMax = 56;

            /// <summary>Fondamentale de la basse de chaque mesure : l'octave (entre ré 2 et sol# 3) la plus proche de la mesure précédente, pour une ligne qui marche au lieu de sauter.</summary>
            private int[] ComputeBassLows()
            {
                int[] lows = new int[m.Bars];
                int prev = 46;
                for (int b = 0; b < m.Bars; b++)
                {
                    int pc = RootPc(b);
                    int best = -1;
                    for (int cand = BassMin; cand <= BassMax; cand++)
                    {
                        if (cand % 12 != pc) continue;
                        if (best < 0 || Math.Abs(cand - prev) < Math.Abs(best - prev)) best = cand;
                    }
                    lows[b] = best;
                    prev = best;
                }
                return lows;
            }

            private void RenderBass(int bar)
            {
                MusicSection sec = SectionAt(bar);
                if (string.IsNullOrEmpty(sec.Bass)) return;
                string pat = Slice(sec.Bass, bar);
                Chord chord = ChordAt(bar);
                int pc = RootPc(bar);
                int low = bassLows[bar % bassLows.Length];
                int nextPc = RootPc(bar + 1);
                int nextLow = bassLows[(bar + 1) % bassLows.Length];

                // Hauteur de chaque départ de note.
                sb.Length = 0;
                sb.Append('B').Append((int)sec.BassVoice).Append('|').Append(K(sec.BassCutoff)).Append('|');
                for (int i = 0; i < 16; i++)
                {
                    char c = pat[i];
                    int midi = -1;
                    switch (c)
                    {
                        case '1': midi = low; break;
                        case '3': midi = low + chord.Third; break;
                        case '5': midi = low + 7; break;
                        case '7': midi = low + chord.Seventh; break;
                        case '8': midi = low + 12; break;
                        case '2': midi = low + ScaleOffset(pc, 1); break;
                        case '4': midi = low + ScaleOffset(pc, 3); break;
                        case '6': midi = low + ScaleOffset(pc, 5); break;
                        case '<':
                        case '>':
                        {
                            int cand = nextLow + ScaleOffset(nextPc, c == '<' ? -1 : 1);
                            while (cand - low > 6) cand -= 12;
                            while (low - cand > 6) cand += 12;
                            midi = cand;
                            break;
                        }
                    }
                    bassMidi[i] = midi;
                    if (midi >= 0)
                    {
                        int len = 1;
                        while (i + len < 16 && pat[i + len] == '-') len++;
                        sb.Append(i).Append(',').Append(midi).Append(',').Append(len).Append(';');
                    }
                }
                string key = sb.ToString();

                if (!cache.TryGetValue(key, out float[] buf))
                {
                    buf = Dsp.Alloc(barLen + 0.5f);
                    Wave wave = sec.BassVoice == BassVoice.Square ? Wave.Square : sec.BassVoice == BassVoice.Sine ? Wave.Sine : Wave.Saw;
                    Adsr env = sec.BassVoice == BassVoice.Sine ? new Adsr(0.01f, 0.2f, 0.9f, 0.1f) : new Adsr(0.006f, 0.18f, 0.55f, 0.05f);
                    for (int i = 0; i < 16; i++)
                    {
                        if (bassMidi[i] < 0) continue;
                        int len = 1;
                        while (i + len < 16 && pat[i + len] == '-') len++;
                        float dur = Math.Max(0.07f, len * stepLen * 0.94f);
                        float f = Hz(bassMidi[i]);
                        Dsp.Tone(buf, wave, f, f, TimeOf(i), dur, 0.55f, env, 0.45f);
                    }
                    if (sec.BassCutoff > 0f)
                    {
                        Dsp.LowPass(buf, sec.BassCutoff);
                        Dsp.LowPass(buf, sec.BassCutoff);
                    }
                    cache[key] = buf;
                }
                MixInto(buf, BassPan, sec.BassGain, bar * barLen);
            }

            // ------------------------------------------------------------------ nappe

            private void RenderPad(int bar)
            {
                MusicSection sec = SectionAt(bar);
                if (sec.Pad == PadStyle.None) return;
                Chord chord = ChordAt(bar);
                int pc = RootPc(bar);
                string key = "P" + (int)sec.Pad + "|" + (int)sec.PadVoice + "|" + K(sec.PadAttack) + "|" + K(sec.PadCutoff)
                             + "|" + sec.PadLow + "|" + pc + "|" + (int)chord.Kind + "|" + K(m.Swing);

                if (!cache.TryGetValue(key + "L", out float[] left))
                {
                    float tail = sec.Pad == PadStyle.Sustain ? sec.PadAttack + 0.15f : 0.4f;
                    left = Dsp.Alloc(barLen + tail);
                    float[] right = Dsp.Alloc(barLen + tail);
                    Wave wave = sec.PadVoice == PadVoice.Saw ? Wave.Saw : sec.PadVoice == PadVoice.Sine ? Wave.Sine
                              : sec.PadVoice == PadVoice.Square ? Wave.Square : Wave.Triangle;
                    int[] iv = chord.Intervals;
                    int rootMidi = sec.PadLow + Mod(pc - sec.PadLow, 12);
                    int voices = Math.Min(iv.Length, 4);

                    for (int v = 0; v < voices; v++)
                    {
                        float f = Hz(rootMidi + iv[v]) * (1f + (v % 2 == 0 ? -0.0015f : 0.0015f));
                        float[] dst = v % 2 == 0 ? left : right;
                        if (sec.Pad == PadStyle.Sustain)
                        {
                            // Dure un peu plus que la mesure : le relâchement de cet accord recouvre l'attaque du suivant.
                            float dur = barLen + sec.PadAttack;
                            Dsp.Tone(dst, wave, f, f, 0f, dur, 0.22f, new Adsr(sec.PadAttack, 0.3f, 0.9f, sec.PadAttack, 1), 0.5f);
                        }
                        else
                        {
                            var env = new Adsr(0.004f, 0.07f, 0.35f, 0.05f);
                            Dsp.Tone(dst, wave, f, f, TimeOf(4), 0.17f, 0.22f, env, 0.5f);
                            Dsp.Tone(dst, wave, f, f, TimeOf(12), 0.17f, 0.22f, env, 0.5f);
                        }
                    }

                    if (sec.PadCutoff > 0f)
                    {
                        Dsp.LowPass(left, sec.PadCutoff);
                        Dsp.LowPass(right, sec.PadCutoff);
                    }
                    cache[key + "L"] = left;
                    cache[key + "R"] = right;
                }
                float t0 = bar * barLen;
                MixInto(left, -PadPan, sec.PadGain, t0);
                MixInto(cache[key + "R"], PadPan, sec.PadGain, t0);
            }

            // ------------------------------------------------------------------ lead

            private void RenderLine(MusicLine line)
            {
                if (line.Notes == null || line.Notes.Length == 0) return;
                float[] buf = new float[totalSamples];
                for (int i = 0; i < line.Notes.Length; i++)
                {
                    JingleNote n = line.Notes[i];
                    float beat = n.Beat;
                    float frac = beat - (float)Math.Floor(beat);
                    if (m.Swing > 0f && Math.Abs(frac - 0.5f) < 0.01f) beat += m.Swing * 0.5f;
                    LeadNote(buf, line.Voice, m.KeyRoot + n.Semitones, beat * spb, n.Beats * spb * line.Length, line.Vibrato);
                }

                if (line.CutoffCurve != null && line.CutoffCurve.Length >= 2)
                {
                    float[] curve = new float[line.CutoffCurve.Length];
                    for (int i = 0; i < curve.Length; i += 2)
                    {
                        curve[i] = line.CutoffCurve[i] * spb;
                        curve[i + 1] = line.CutoffCurve[i + 1];
                    }
                    Dsp.LowPassCurve(buf, curve);
                }
                else if (line.Cutoff > 0f)
                {
                    Dsp.LowPass(buf, line.Cutoff);
                }
                if (line.EchoBeats > 0f && line.EchoGain > 0f) Dsp.Echo(buf, (int)(line.EchoBeats * spb * R), line.EchoGain, 0.45f);

                MixInto(buf, line.Pan, line.Gain, 0f);
            }

            private static readonly float[] BellRatios = { 1f, 2.76f, 5.4f };
            private static readonly float[] BellAmps = { 1f, 0.5f, 0.25f };

            /// <summary>Joue une note du lead. Vibrato tardif et discret, attaque et relâchement propres à chaque timbre.</summary>
            private static void LeadNote(float[] buf, LeadVoice voice, int midi, float start, float dur, float vib)
            {
                float f = Hz(midi);
                switch (voice)
                {
                    case LeadVoice.Sine:
                        Dsp.Tone(buf, Wave.Sine, f, f, start, dur, 0.5f, new Adsr(0.025f, 0.12f, 0.8f, 0.14f), 0.5f, 0f, 5.2f, 0.0035f * vib, 0.28f);
                        break;
                    case LeadVoice.Triangle:
                        Dsp.Tone(buf, Wave.Triangle, f, f, start, dur, 0.5f, new Adsr(0.02f, 0.12f, 0.8f, 0.12f), 0.5f, 0f, 5.2f, 0.0035f * vib, 0.28f);
                        break;
                    case LeadVoice.Flute:
                    {
                        var env = new Adsr(0.07f, 0.1f, 0.8f, 0.09f);
                        Dsp.Tone(buf, Wave.Sine, f, f, start, dur, 0.5f, env, 0.5f, 0f, 5.3f, 0.005f * vib, 0.22f, 35f, 0.05f);
                        Dsp.Tone(buf, Wave.Triangle, f * 2f, f * 2f, start, dur, 0.07f, env, 0.5f, 0f, 5.3f, 0.005f * vib, 0.22f);
                        uint seed = SfxSynth.Seed(midi * 31 + (int)(start * 1000f));
                        Dsp.Noise(buf, seed, start, Math.Min(dur, 0.14f), 0.1f, new Adsr(0.015f, 0.12f, 0f, 0.01f, 2), 3200f, 4200f, 1400f, 1400f);
                        break;
                    }
                    case LeadVoice.Accordion:
                        Dsp.Tone(buf, Wave.Square, f, f, start, dur, 0.4f, new Adsr(0.03f, 0.08f, 0.85f, 0.06f), 0.5f, 0.003f, 5.6f, 0.0035f * vib, 0.12f);
                        break;
                    case LeadVoice.Synth:
                        Dsp.Tone(buf, Wave.Saw, f, f, start, dur, 0.34f, new Adsr(0.012f, 0.2f, 0.5f, 0.1f), 0.5f, 0.004f, 5f, 0.002f * vib, 0.3f);
                        break;
                    case LeadVoice.Pluck:
                        Dsp.Tone(buf, Wave.Square, f, f, start, dur, 0.34f, new Adsr(0.002f, 0.14f, 0.2f, 0.04f), 0.27f);
                        break;
                    case LeadVoice.Bell:
                        Dsp.Bell(buf, f, BellRatios, BellAmps, start, Math.Min(1.9f, Math.Max(dur, 1.4f)), 0.45f, 0.9f);
                        break;
                    case LeadVoice.Brass:
                        Dsp.Tone(buf, Wave.Saw, f, f, start, dur, 0.38f, new Adsr(0.04f, 0.1f, 0.85f, 0.1f), 0.5f, 0.004f, 5.2f, 0.004f * vib, 0.28f, 40f, 0.07f);
                        break;
                }
            }

            // ------------------------------------------------------------------ percussions

            private void RenderDrums(int bar, bool drive)
            {
                MusicSection sec = SectionAt(bar);
                DrumPattern pat = drive ? sec.Drive : sec.Drums;
                if (pat == null) return;
                float t0 = bar * barLen;
                for (int v = 0; v < 4; v++)
                {
                    string p = v == 0 ? pat.Kick : v == 1 ? pat.Snare : v == 2 ? pat.Hat : pat.Perc;
                    if (string.IsNullOrEmpty(p)) continue;
                    string slice = Slice(p, bar);
                    if (slice.IndexOf('x') < 0 && slice.IndexOf('X') < 0 && slice.IndexOf('o') < 0) continue;
                    string key = "D" + (int)pat.Kit + "|" + v + "|" + slice + "|" + K(sec.DrumGain) + "|" + K(m.Swing);
                    if (!cache.TryGetValue(key, out float[] buf))
                    {
                        float tail = pat.Kit == DrumKit.Solemn ? 2.2f : slice.IndexOf('X') >= 0 && v == 2 ? 1.4f : 0.6f;
                        buf = Dsp.Alloc(barLen + tail);
                        for (int i = 0; i < 16; i++)
                        {
                            char c = slice[i];
                            float vel = c == 'X' ? 1.25f : c == 'x' ? 1f : c == 'o' ? 0.5f : 0f;
                            if (vel <= 0f) continue;
                            DrumHit(buf, pat.Kit, v, TimeOf(i), vel * sec.DrumGain, SfxSynth.Seed(v * 1000 + i + 7), c == 'X');
                        }
                        cache[key] = buf;
                    }
                    MixInto(buf, DrumPan[v], DrumMix[v], t0);
                }
            }

            /// <summary>Une frappe. Voix : 0 grosse caisse, 1 caisse claire, 2 charley (ou cymbale), 3 percussion.</summary>
            private static void DrumHit(float[] b, DrumKit kit, int voice, float t, float vel, uint seed, bool accent)
            {
                // Crash : bruit clair qui s'éteint en un peu plus d'une seconde (accent sur la voix 2 de tous les kits sauf Solemn).
                if (voice == 2 && accent && kit != DrumKit.Solemn)
                {
                    Dsp.Noise(b, seed, t, 1.2f, 0.32f * vel, new Adsr(0.004f, 0.9f, 0f, 0.05f, 3), 11000f, 9000f, 3500f, 4500f);
                    return;
                }

                switch (kit)
                {
                    case DrumKit.Taiko:
                        switch (voice)
                        {
                            case 0:
                                Dsp.Tone(b, Wave.Sine, 110f, 52f, t, 0.42f, 1.1f * vel, Adsr.Percussive(0.38f));
                                Dsp.Tone(b, Wave.Triangle, 220f, 100f, t, 0.14f, 0.3f * vel, Adsr.Percussive(0.12f));
                                Dsp.Noise(b, seed, t, 0.03f, 0.3f * vel, Adsr.Percussive(0.025f), 1200f, 600f);
                                break;
                            case 1:
                                Dsp.Tone(b, Wave.Sine, 210f, 130f, t, 0.2f, 0.7f * vel, Adsr.Percussive(0.18f));
                                Dsp.Noise(b, seed, t, 0.06f, 0.3f * vel, Adsr.Percussive(0.05f), 3200f, 2200f);
                                break;
                            case 2:
                                Dsp.Noise(b, seed, t, 0.08f, 0.3f * vel, new Adsr(0.02f, 0.05f, 0f, 0.005f), 9500f, 9500f, 5000f, 5000f);
                                break;
                            default:
                                Dsp.Tone(b, Wave.Sine, 130f, 75f, t, 0.32f, 0.9f * vel, Adsr.Percussive(0.3f));
                                Dsp.Noise(b, seed, t, 0.025f, 0.2f * vel, Adsr.Percussive(0.02f), 1500f, 800f);
                                break;
                        }
                        break;

                    case DrumKit.Wood:
                        switch (voice)
                        {
                            case 0:
                                Dsp.Tone(b, Wave.Sine, 85f, 58f, t, 0.3f, 0.8f * vel, Adsr.Percussive(0.28f));
                                break;
                            case 1:
                                Dsp.Tone(b, Wave.Triangle, 1050f, 900f, t, 0.08f, 0.6f * vel, Adsr.Percussive(0.065f));
                                Dsp.Noise(b, seed, t, 0.012f, 0.25f * vel, Adsr.Percussive(0.01f), 0f, 0f, 3000f, 3000f);
                                break;
                            case 2:
                                Dsp.Noise(b, seed, t, 0.025f, 0.25f * vel, Adsr.Percussive(0.02f), 0f, 0f, 6500f, 6500f);
                                break;
                            default:
                                Dsp.Tone(b, Wave.Triangle, 600f, 500f, t, 0.11f, 0.6f * vel, Adsr.Percussive(0.09f));
                                Dsp.Tone(b, Wave.Sine, 920f, 800f, t, 0.06f, 0.2f * vel, Adsr.Percussive(0.05f));
                                break;
                        }
                        break;

                    case DrumKit.Solemn:
                        switch (voice)
                        {
                            case 0:
                                Dsp.Tone(b, Wave.Sine, 70f, 42f, t, 0.9f, 1.1f * vel, Adsr.Percussive(0.8f));
                                Dsp.Noise(b, seed, t, 0.05f, 0.25f * vel, Adsr.Percussive(0.04f), 400f, 250f);
                                break;
                            case 1:
                                Dsp.Bell(b, 880f, BellRatios, null, t, 1.4f, 0.25f * vel, 0.9f);
                                break;
                            case 2:
                                // Cymbale douce : bruit clair à attaque lente (la cymbale « s'ouvre »), longue résonance.
                                Dsp.Noise(b, seed, t, 1.8f, 0.2f * vel, new Adsr(0.12f, 1.4f, 0f, 0.2f, 2), 9000f, 7000f, 3800f, 4200f);
                                break;
                            default:
                                Dsp.Bell(b, 440f, BellRatios, null, t, 1.5f, 0.3f * vel, 1f);
                                break;
                        }
                        break;

                    default: // Electro
                        switch (voice)
                        {
                            case 0:
                                Dsp.Tone(b, Wave.Sine, 150f, 48f, t, 0.24f, 1.0f * vel, Adsr.Percussive(0.2f));
                                Dsp.Noise(b, seed, t, 0.012f, 0.35f * vel, Adsr.Percussive(0.01f), 3000f, 1500f);
                                break;
                            case 1:
                                Dsp.Noise(b, seed, t, 0.16f, 0.6f * vel, Adsr.Percussive(0.14f), 9000f, 7000f, 1800f, 1200f);
                                Dsp.Tone(b, Wave.Triangle, 210f, 160f, t, 0.1f, 0.35f * vel, Adsr.Percussive(0.09f));
                                break;
                            case 2:
                                Dsp.Noise(b, seed, t, 0.045f, 0.35f * vel, Adsr.Percussive(0.035f), 0f, 0f, 7000f, 7000f);
                                break;
                            default:
                                Dsp.Tone(b, Wave.Sine, 200f, 110f, t, 0.24f, 0.7f * vel, Adsr.Percussive(0.22f));
                                break;
                        }
                        break;
                }
            }

            // ------------------------------------------------------------------ master

            private MusicData Master()
            {
                int n = outLen;
                float mbl = (float)dcBaseL, mbr = (float)dcBaseR, mdl = (float)dcDriveL, mdr = (float)dcDriveR;

                // Passe 1 : pic de la somme et niveau efficace de la base, composante continue retirée.
                float peak0 = 0f;
                double sq = 0;
                for (int i = 0; i < n; i++)
                {
                    float bl = baseL[i] - mbl;
                    float br = baseR[i] - mbr;
                    sq += bl * bl + br * br;
                    float sl = bl, sr = br;
                    if (hasDrive)
                    {
                        sl += driveL[i] - mdl;
                        sr += driveR[i] - mdr;
                    }
                    if (sl < 0f) sl = -sl;
                    if (sr < 0f) sr = -sr;
                    if (sl > peak0) peak0 = sl;
                    if (sr > peak0) peak0 = sr;
                }
                if (peak0 < 1e-6f) peak0 = 1e-6f;
                float rms0 = Math.Max(1e-6f, (float)Math.Sqrt(sq / (2.0 * n)));

                // Gain d'entrée : au moins celui qui amène le pic de la somme à la cible, au plus 4,5 dB de plus pour rapprocher le niveau efficace de la cible.
                float gPeak = PeakTarget / peak0;
                float gRms = DbToLin(TargetRmsDb) / rms0;
                float g = Math.Min(Math.Max(gRms, gPeak), gPeak * DbToLin(MaxBoostDb));
                float[] gain = LimiterGain(g, out float maxReduction);

                // Passe 2 : pic après limiteur, pour une correction finale de quelques millièmes.
                float pk = 0f;
                for (int i = 0; i < n; i++)
                {
                    float k = g * gain[i];
                    float sl = (baseL[i] - mbl) * k;
                    float sr = (baseR[i] - mbr) * k;
                    if (hasDrive)
                    {
                        sl += (driveL[i] - mdl) * k;
                        sr += (driveR[i] - mdr) * k;
                    }
                    if (sl < 0f) sl = -sl;
                    if (sr < 0f) sr = -sr;
                    if (sl > pk) pk = sl;
                    if (sr > pk) pk = sr;
                }
                float c = pk > 1e-6f ? PeakTarget / pk : 1f;

                // Passe 3 : sortie entrelacée (avec les fondus d'un jingle).
                float[] outBase = new float[n * 2];
                float[] outDrive = hasDrive ? new float[n * 2] : null;
                int fi = m.Loop ? 0 : (int)(0.002f * R);
                int fo = m.Loop ? 0 : (int)(0.4f * R);
                double sqOut = 0;
                for (int i = 0; i < n; i++)
                {
                    float k = g * gain[i] * c;
                    if (fi > 0 && i < fi) k *= i / (float)fi;
                    if (fo > 0 && i >= n - fo) k *= (n - 1 - i) / (float)fo;
                    float l = (baseL[i] - mbl) * k;
                    float r = (baseR[i] - mbr) * k;
                    outBase[2 * i] = l;
                    outBase[2 * i + 1] = r;
                    sqOut += l * l + r * r;
                    if (hasDrive)
                    {
                        outDrive[2 * i] = (driveL[i] - mdl) * k;
                        outDrive[2 * i + 1] = (driveR[i] - mdr) * k;
                    }
                }

                float rmsDb = 20f * MathF.Log10(Math.Max(1e-6f, (float)Math.Sqrt(sqOut / (2.0 * n))));
                return new MusicData
                {
                    Id = m.Id,
                    Loop = m.Loop,
                    SampleRate = R,
                    Bpm = m.Bpm,
                    Base = outBase,
                    Drive = outDrive,
                    Seconds = n / (float)R,
                    Peak = PeakTarget,
                    RmsDb = rmsDb,
                    LimiterDb = -20f * MathF.Log10(Math.Max(1e-3f, maxReduction))
                };
            }

            /// <summary>
            /// Limiteur à anticipation (sans distorsion : seul le gain varie, lentement) calculé sur la somme base + intensité multipliée par
            /// <paramref name="g"/>. Le calcul se fait par blocs de 16 échantillons (assez fin : l'anticipation est de 5 ms), puis le gain est
            /// interpolé ; la boucle est traitée circulairement. Renvoie un gain par échantillon.
            /// </summary>
            private float[] LimiterGain(float g, out float minGain)
            {
                int n = outLen;
                const int Bk = 16;
                const int W = 7;                              // anticipation en blocs : 5 ms
                int E = m.Loop ? 4096 : 256;                  // marge de chaque côté (échantillons, multiple de Bk)
                int nb = (n + 2 * E + Bk - 1) / Bk;
                float[] need = new float[nb];
                for (int j = 0; j < nb; j++)
                {
                    float p = 0f;
                    for (int s = 0; s < Bk; s++)
                    {
                        int k = j * Bk + s - E;
                        if (m.Loop)
                        {
                            k %= n;
                            if (k < 0) k += n;
                        }
                        else if (k < 0 || k >= n) continue;
                        float a = baseL[k];
                        float b = baseR[k];
                        if (hasDrive)
                        {
                            a += driveL[k];
                            b += driveR[k];
                        }
                        if (a < 0f) a = -a;
                        if (b < 0f) b = -b;
                        if (a > p) p = a;
                        if (b > p) p = b;
                    }
                    p *= g;
                    need[j] = p > PeakTarget ? PeakTarget / p : 1f;
                }

                // Minimum glissant sur [j - W, j + W], relâchement lent (60 ms), moyenne glissante : le gain atteint son minimum au pic sans le dépasser.
                float[] mn = new float[nb];
                for (int j = 0; j < nb; j++)
                {
                    float v = 1f;
                    int lo = Math.Max(0, j - W);
                    int hi = Math.Min(nb - 1, j + W);
                    for (int q = lo; q <= hi; q++)
                    {
                        if (need[q] < v) v = need[q];
                    }
                    mn[j] = v;
                }
                float rel = 1f - (float)Math.Exp(-1.0 / (0.06 * R / Bk));
                float prev = 1f;
                for (int j = 0; j < nb; j++)
                {
                    float r = prev + (1f - prev) * rel;
                    prev = Math.Min(mn[j], r);
                    mn[j] = prev;
                }
                float[] gb = new float[nb];
                for (int j = 0; j < nb; j++)
                {
                    int lo = Math.Max(0, j - W);
                    int hi = Math.Min(nb - 1, j + W);
                    float sum = 0f;
                    for (int q = lo; q <= hi; q++) sum += mn[q];
                    gb[j] = sum / (hi - lo + 1);
                }

                // Gain par échantillon : interpolation linéaire entre les centres des blocs.
                float[] gain = new float[n];
                minGain = 1f;
                float half = (Bk - 1) * 0.5f;
                for (int i = 0; i < n; i++)
                {
                    float u = (i + E - half) / Bk;
                    int j0 = (int)u;
                    float fr = u - j0;
                    float v = gb[j0] + (gb[j0 + 1] - gb[j0]) * fr;
                    gain[i] = v;
                    if (v < minGain) minGain = v;
                }
                return gain;
            }
        }
    }
}
