using System;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;

namespace ShonenClash.Game.Audio
{
    /// <summary>Résultat de la phase de calcul (thread de fond) : échantillons de chaque effet et mesures de coût.</summary>
    public sealed class SfxData
    {
        /// <summary>Échantillons mono 44,1 kHz, indexés par <c>(int)SfxId</c>.</summary>
        public float[][] Samples;

        /// <summary>Temps réel écoulé pour tout calculer (ms).</summary>
        public double WallMs;

        /// <summary>Somme des temps de calcul de chaque effet (ms) : coût CPU sur un seul cœur.</summary>
        public double CpuMs;

        /// <summary>Durée totale d'audio généré (secondes).</summary>
        public double AudioSeconds;
    }

    /// <summary>
    /// Banque d'effets : un <see cref="AudioClip"/> par <see cref="SfxId"/>, générés une seule fois au lancement.
    /// Calcul des échantillons (<see cref="GenerateData"/>) sans API Unity, donc possible en tâche de fond ;
    /// création des clips (<see cref="CreateClip"/>) obligatoirement sur le thread principal.
    /// </summary>
    public sealed class SfxBank
    {
        /// <summary>Nombre d'effets de la banque.</summary>
        public static readonly int Count = Enum.GetValues(typeof(SfxId)).Length;

        private readonly AudioClip[] clips = new AudioClip[Count];

        /// <summary>Clip de l'effet, ou null s'il n'est pas encore créé.</summary>
        public AudioClip Get(SfxId id)
        {
            return clips[(int)id];
        }

        public void Set(SfxId id, AudioClip clip)
        {
            clips[(int)id] = clip;
        }

        /// <summary>Calcule tous les effets (thread de fond autorisé). <paramref name="parallel"/> répartit les effets sur plusieurs cœurs.</summary>
        public static SfxData GenerateData(bool parallel = true)
        {
            var data = new SfxData { Samples = new float[Count][] };
            var cpuTicks = new long[Count];
            var wall = Stopwatch.StartNew();

            Action<int> work = i =>
            {
                long t0 = Stopwatch.GetTimestamp();
                data.Samples[i] = SfxRecipes.Build((SfxId)i);
                cpuTicks[i] = Stopwatch.GetTimestamp() - t0;
            };

            if (parallel)
            {
                Parallel.For(0, Count, i => work(i));
            }
            else
            {
                for (int i = 0; i < Count; i++) work(i);
            }

            wall.Stop();
            data.WallMs = wall.Elapsed.TotalMilliseconds;
            long total = 0;
            long samples = 0;
            for (int i = 0; i < Count; i++)
            {
                total += cpuTicks[i];
                samples += data.Samples[i].Length;
            }
            data.CpuMs = total * 1000.0 / Stopwatch.Frequency;
            data.AudioSeconds = samples / (double)SfxSynth.SampleRate;
            return data;
        }

        /// <summary>Version asynchrone : le calcul tourne dans le pool de threads, le résultat est consommé sur le thread principal.</summary>
        public static Task<SfxData> GenerateDataAsync(bool parallel = true)
        {
            return Task.Run(() => GenerateData(parallel));
        }

        /// <summary>Crée l'AudioClip d'un effet (thread principal uniquement).</summary>
        public static AudioClip CreateClip(SfxId id, float[] samples)
        {
            var clip = AudioClip.Create("sfx_" + id, samples.Length, 1, SfxSynth.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Génération complète synchrone (tests, outils). Bloque le thread appelant ; préférer <see cref="AudioDirector"/>.</summary>
        public static SfxBank GenerateBlocking()
        {
            SfxData data = GenerateData(true);
            var bank = new SfxBank();
            for (int i = 0; i < Count; i++) bank.clips[i] = CreateClip((SfxId)i, data.Samples[i]);
            return bank;
        }
    }
}
