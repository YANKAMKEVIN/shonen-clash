using System;

namespace ShonenClash.Game.Audio
{
    /// <summary>Forme d'onde de base d'un oscillateur.</summary>
    public enum Wave
    {
        Sine,
        Square,
        Saw,
        Triangle,
    }

    /// <summary>
    /// Enveloppe ADSR. Attaque linéaire ; décroissance et relâchement suivent une courbe en puissance
    /// (<c>(1-x)^Power</c>) qui se rapproche d'une décroissance exponentielle, plus naturelle à l'oreille.
    /// Le relâchement occupe les dernières <see cref="Release"/> secondes de la note.
    /// </summary>
    public readonly struct Adsr
    {
        public readonly float Attack;
        public readonly float Decay;
        public readonly float Sustain;
        public readonly float Release;
        public readonly int Power;

        public Adsr(float attack, float decay, float sustain, float release, int power = 2)
        {
            Attack = attack;
            Decay = decay;
            Sustain = sustain;
            Release = release;
            Power = power < 1 ? 1 : power;
        }

        /// <summary>Enveloppe percussive : attaque très courte puis décroissance jusqu'à zéro.</summary>
        public static Adsr Percussive(float decay, float attack = 0.001f, int power = 2)
        {
            return new Adsr(attack, decay, 0f, 0.003f, power);
        }

        /// <summary>Niveau (0–1) à l'instant <paramref name="t"/> d'une note de durée <paramref name="duration"/>.</summary>
        public float Evaluate(float t, float duration)
        {
            float level;
            if (t < Attack)
            {
                level = Attack > 0f ? t / Attack : 1f;
            }
            else if (t < Attack + Decay)
            {
                float x = 1f - (t - Attack) / Decay;
                level = Sustain + (1f - Sustain) * Pow(x);
            }
            else
            {
                level = Sustain;
            }

            float relStart = duration - Release;
            if (Release > 0f && t > relStart)
            {
                float x = 1f - (t - relStart) / Release;
                if (x < 0f) x = 0f;
                level *= Pow(x);
            }

            return level;
        }

        private float Pow(float x)
        {
            switch (Power)
            {
                case 1: return x;
                case 2: return x * x;
                case 3: return x * x * x;
                default:
                    float r = x;
                    for (int i = 1; i < Power; i++) r *= x;
                    return r;
            }
        }
    }

    /// <summary>
    /// Boîte à outils de synthèse sonore : tout est C# pur (aucune dépendance à UnityEngine), donc exécutable
    /// sur un thread de fond et testable hors Unity. Les buffers sont des <c>float[]</c> mono à 44,1 kHz,
    /// les fonctions <c>Add*</c> additionnent dans le buffer (mélange de couches).
    /// Déterministe : tout le hasard vient d'un générateur xorshift seedé fourni par l'appelant.
    /// </summary>
    public static class SfxSynth
    {
        public const int SampleRate = 44100;
        private const float TwoPi = 6.2831853f;

        // ------------------------------------------------------------------ buffers

        /// <summary>Alloue un buffer silencieux de la durée donnée.</summary>
        public static float[] Alloc(float seconds)
        {
            return new float[Math.Max(1, (int)(seconds * SampleRate))];
        }

        // ------------------------------------------------------------------ hasard déterministe

        /// <summary>Générateur xorshift32 : état à passer par <c>ref</c>, jamais 0.</summary>
        public static uint NextRandom(ref uint state)
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>Flottant uniforme dans [0, 1).</summary>
        public static float Random01(ref uint state)
        {
            return (NextRandom(ref state) >> 8) * (1f / 16777216f);
        }

        /// <summary>Flottant uniforme dans [min, max).</summary>
        public static float Range(ref uint state, float min, float max)
        {
            return min + (max - min) * Random01(ref state);
        }

        /// <summary>Convertit une graine quelconque en état xorshift valide (non nul).</summary>
        public static uint Seed(int seed)
        {
            uint s = (uint)seed * 2654435761u + 0x9E3779B9u;
            return s == 0 ? 0x1234567u : s;
        }

        // ------------------------------------------------------------------ oscillateurs

        /// <summary>
        /// Ajoute une note : oscillateur <paramref name="wave"/> dont la fréquence glisse (exponentiellement)
        /// de <paramref name="freqStart"/> à <paramref name="freqEnd"/> sur la durée de la note.
        /// <paramref name="vibratoHz"/>/<paramref name="vibratoDepth"/> : vibrato (profondeur en fraction de la fréquence).
        /// </summary>
        public static void AddTone(float[] dst, Wave wave, float freqStart, float freqEnd, float start, float duration,
            float gain, Adsr env, float duty = 0.5f, float vibratoHz = 0f, float vibratoDepth = 0f)
        {
            int first = (int)(start * SampleRate);
            int count = (int)(duration * SampleRate);
            if (first >= dst.Length || count <= 0) return;
            if (first < 0) first = 0;
            if (first + count > dst.Length) count = dst.Length - first;

            float ratio = (float)Math.Pow(freqEnd / freqStart, 1.0 / Math.Max(1, count));
            float freq = freqStart;
            float phase = 0f;
            float inv = 1f / SampleRate;
            float vibPhase = 0f;
            float vibInc = vibratoHz * inv;

            for (int i = 0; i < count; i++)
            {
                float f = freq;
                if (vibratoDepth != 0f)
                {
                    f *= 1f + vibratoDepth * MathF.Sin(TwoPi * vibPhase);
                    vibPhase += vibInc;
                    if (vibPhase >= 1f) vibPhase -= 1f;
                }

                float dt = f * inv;
                float s;
                switch (wave)
                {
                    case Wave.Square:
                        s = phase < duty ? 1f : -1f;
                        s += PolyBlep(phase, dt);
                        float p2 = phase + 1f - duty;
                        if (p2 >= 1f) p2 -= 1f;
                        s -= PolyBlep(p2, dt);
                        break;
                    case Wave.Saw:
                        s = 2f * phase - 1f - PolyBlep(phase, dt);
                        break;
                    case Wave.Triangle:
                        s = 4f * MathF.Abs(phase - 0.5f) - 1f;
                        break;
                    default:
                        s = MathF.Sin(TwoPi * phase);
                        break;
                }

                dst[first + i] += s * gain * env.Evaluate(i * inv, duration);

                phase += dt;
                if (phase >= 1f) phase -= 1f;
                freq *= ratio;
            }
        }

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

        /// <summary>
        /// Ajoute un timbre métallique/cloche : somme de sinus inharmoniques (<paramref name="ratios"/> × fréquence de base),
        /// chacun avec sa décroissance exponentielle (<paramref name="decay"/> en secondes pour le fondamental,
        /// les partiels aigus s'éteignent plus vite). <paramref name="amps"/> peut être null (amplitudes décroissantes).
        /// </summary>
        public static void AddBell(float[] dst, float baseFreq, float[] ratios, float[] amps, float start, float duration,
            float gain, float decay)
        {
            int first = (int)(start * SampleRate);
            int count = (int)(duration * SampleRate);
            if (first >= dst.Length || count <= 0) return;
            if (first < 0) first = 0;
            if (first + count > dst.Length) count = dst.Length - first;

            const int attackSamples = 44; // ~1 ms, évite le clic de départ
            for (int p = 0; p < ratios.Length; p++)
            {
                float freq = baseFreq * ratios[p];
                if (freq >= SampleRate * 0.45f) continue;
                float amp = (amps != null ? amps[p] : 1f / (1f + p)) * gain;
                float tau = decay / (1f + 0.45f * p);
                float mul = (float)Math.Exp(-1.0 / (tau * SampleRate));
                float env = 1f;
                float phase = 0f;
                float inc = freq / SampleRate;
                for (int i = 0; i < count; i++)
                {
                    float a = i < attackSamples ? i / (float)attackSamples : 1f;
                    dst[first + i] += MathF.Sin(TwoPi * phase) * amp * env * a;
                    phase += inc;
                    if (phase >= 1f) phase -= 1f;
                    env *= mul;
                    if (env < 0.0005f) break;
                }
            }
        }

        // ------------------------------------------------------------------ bruit filtré

        /// <summary>
        /// Ajoute du bruit blanc filtré. Passe-bas à un pôle dont la coupure glisse de <paramref name="lpStart"/> à
        /// <paramref name="lpEnd"/> (Hz, 0 = désactivé) et passe-haut à un pôle de <paramref name="hpStart"/> à <paramref name="hpEnd"/>
        /// (0 = désactivé). Les deux ensemble donnent un passe-bande.
        /// </summary>
        public static void AddNoise(float[] dst, uint seed, float start, float duration, float gain, Adsr env,
            float lpStart = 0f, float lpEnd = 0f, float hpStart = 0f, float hpEnd = 0f)
        {
            int first = (int)(start * SampleRate);
            int count = (int)(duration * SampleRate);
            if (first >= dst.Length || count <= 0) return;
            if (first < 0) first = 0;
            if (first + count > dst.Length) count = dst.Length - first;

            uint rng = seed == 0 ? 1u : seed;
            bool useLp = lpStart > 0f;
            bool useHp = hpStart > 0f;
            float lpState = 0f;
            float hpState = 0f;
            float lpA = 1f;
            float hpA = 0f;
            float inv = 1f / SampleRate;

            for (int i = 0; i < count; i++)
            {
                // Les coefficients (exp, pow) ne sont recalculés que tous les 16 échantillons.
                if ((i & 15) == 0)
                {
                    float x = i / (float)count;
                    if (useLp)
                    {
                        float fc = lpStart * (float)Math.Pow(lpEnd / lpStart, x);
                        lpA = 1f - (float)Math.Exp(-TwoPi * fc * inv);
                    }
                    if (useHp)
                    {
                        float fc = hpStart * (float)Math.Pow(hpEnd / hpStart, x);
                        hpA = 1f - (float)Math.Exp(-TwoPi * fc * inv);
                    }
                }

                float n = (NextRandom(ref rng) >> 8) * (1f / 8388608f) - 1f; // [-1, 1)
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

                dst[first + i] += n * gain * env.Evaluate(i * inv, duration);
            }
        }

        // ------------------------------------------------------------------ mélange et traitements

        /// <summary>Ajoute <paramref name="src"/> dans <paramref name="dst"/> (décalage et gain au choix).</summary>
        public static void Mix(float[] dst, float[] src, float gain = 1f, float start = 0f)
        {
            int first = (int)(start * SampleRate);
            int n = Math.Min(src.Length, dst.Length - first);
            for (int i = 0; i < n; i++) dst[first + i] += src[i] * gain;
        }

        /// <summary>Passe-bas à un pôle appliqué au buffer entier.</summary>
        public static void LowPass(float[] buf, float cutoff)
        {
            float a = 1f - (float)Math.Exp(-TwoPi * cutoff / SampleRate);
            float y = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                y += a * (buf[i] - y);
                buf[i] = y;
            }
        }

        /// <summary>Passe-haut à un pôle appliqué au buffer entier.</summary>
        public static void HighPass(float[] buf, float cutoff)
        {
            float a = 1f - (float)Math.Exp(-TwoPi * cutoff / SampleRate);
            float y = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                y += a * (buf[i] - y);
                buf[i] -= y;
            }
        }

        /// <summary>Distorsion douce (saturation de type tanh, approximation rationnelle). Plus <c>drive</c> est grand, plus ça sature.</summary>
        public static void SoftClip(float[] buf, float drive)
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float x = buf[i] * drive;
                if (x > 3f) x = 1f;
                else if (x < -3f) x = -1f;
                else x = x * (27f + x * x) / (27f + 9f * x * x);
                buf[i] = x;
            }
        }

        /// <summary>
        /// Écho à rétroaction (donne de l'espace aux gongs et explosions) : chaque répétition est atténuée par
        /// <paramref name="gain"/> (&lt; 1). La queue reste dans la longueur du buffer.
        /// </summary>
        public static void Echo(float[] buf, float delay, float gain)
        {
            int d = Math.Max(1, (int)(delay * SampleRate));
            for (int i = d; i < buf.Length; i++)
            {
                // Lecture de la sortie déjà mélangée : la rétroaction se propage naturellement.
                buf[i] += buf[i - d] * gain;
            }
        }

        /// <summary>Fondu de sortie linéaire sur les dernières secondes (évite le clic de fin).</summary>
        public static void FadeOut(float[] buf, float seconds)
        {
            int n = Math.Min(buf.Length, Math.Max(1, (int)(seconds * SampleRate)));
            for (int i = 0; i < n; i++)
            {
                buf[buf.Length - 1 - i] *= i / (float)n;
            }
        }

        /// <summary>Fondu d'entrée très court (évite le clic de début).</summary>
        public static void FadeIn(float[] buf, float seconds)
        {
            int n = Math.Min(buf.Length, Math.Max(1, (int)(seconds * SampleRate)));
            for (int i = 0; i < n; i++) buf[i] *= i / (float)n;
        }

        /// <summary>Normalise le pic à <paramref name="peak"/> (0–1) et retire la composante continue.</summary>
        public static void Normalize(float[] buf, float peak)
        {
            double sum = 0;
            for (int i = 0; i < buf.Length; i++) sum += buf[i];
            float mean = (float)(sum / buf.Length);

            float max = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                buf[i] -= mean;
                float a = buf[i] < 0f ? -buf[i] : buf[i];
                if (a > max) max = a;
            }
            if (max < 1e-6f) return;

            float k = peak / max;
            for (int i = 0; i < buf.Length; i++) buf[i] *= k;
        }

        /// <summary>Finition standard : fondus d'entrée/sortie courts puis normalisation au pic voulu.</summary>
        public static float[] Finish(float[] buf, float peak)
        {
            Normalize(buf, peak);
            FadeIn(buf, 0.0006f);
            FadeOut(buf, 0.008f);
            return buf;
        }
    }
}
