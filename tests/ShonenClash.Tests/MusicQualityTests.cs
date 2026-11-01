using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ShonenClash.Game.Audio;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Mesures objectives de la musique procédurale (Game/Audio/Music*.cs, C# pur compilé hors Unity). Tests « Explicit » : ils ne tournent que
    /// sur demande (<c>dotnet test --filter "FullyQualifiedName~MusicQuality"</c>). Variable d'environnement <c>MUSIC_WAV_DIR</c> : exporte aussi
    /// les WAV (boucles répétées deux fois, jingles une fois, versions « _intense » avec la couche d'intensité) pour l'écoute.
    /// </summary>
    [TestFixture, Explicit("Mesures de la musique (niveaux, boucles, structure, temps de génération)")]
    public sealed class MusicQualityTests
    {
        private const float PeakLimit = 0.5012f;

        private sealed class Measure
        {
            public string Id;
            public MusicData Data;
            public double Peak, RmsBaseDb, RmsSumDb, Dc, SeamRatio, CpuMin;
            public int Overs;
        }

        private static List<Measure> measures;

        private static List<Measure> All()
        {
            if (measures != null) return measures;
            measures = new List<Measure>();
            foreach (string id in MusicThemes.Ids)
            {
                MusicSynth.Render(MusicThemes.Get(id)); // échauffement
                double cpu = double.MaxValue;
                MusicData d = null;
                for (int i = 0; i < 5; i++)
                {
                    d = MusicSynth.Render(MusicThemes.Get(id));
                    cpu = Math.Min(cpu, d.CpuMs);
                }

                float[] b = d.Base;
                int n = b.Length / 2;
                double sqB = 0, sqS = 0, sum = 0;
                float pk = 0;
                int overs = 0;
                for (int i = 0; i < b.Length; i++)
                {
                    float v = b[i];
                    float w = d.Drive != null ? v + d.Drive[i] : v;
                    sqB += v * v;
                    sqS += w * w;
                    sum += v;
                    pk = Math.Max(pk, Math.Abs(w));
                    if (Math.Abs(w) > PeakLimit * 1.001f) overs++;
                }

                // Saut à la jonction de boucle, comparé au 99,9e centile des écarts entre échantillons voisins.
                var diffs = new List<float>(n);
                for (int i = 1; i < n; i++) diffs.Add(Math.Max(Math.Abs(b[2 * i] - b[2 * i - 2]), Math.Abs(b[2 * i + 1] - b[2 * i - 1])));
                diffs.Sort();
                float p999 = diffs[(int)(diffs.Count * 0.999)];
                float seam = Math.Max(Math.Abs(b[0] - b[2 * (n - 1)]), Math.Abs(b[1] - b[2 * (n - 1) + 1]));

                measures.Add(new Measure
                {
                    Id = id,
                    Data = d,
                    Peak = pk,
                    RmsBaseDb = 20 * Math.Log10(Math.Sqrt(sqB / b.Length)),
                    RmsSumDb = 20 * Math.Log10(Math.Sqrt(sqS / b.Length)),
                    Dc = sum / b.Length,
                    SeamRatio = seam / Math.Max(1e-9f, p999),
                    CpuMin = cpu,
                    Overs = overs
                });
            }
            return measures;
        }

        [Test]
        public void Rapport_des_mesures()
        {
            TestContext.Out.WriteLine($"{"thème",-13} {"BPM",4} {"durée",6} {"cpu ms",7} {"pic dBFS",9} {"rms base",9} {"rms+int.",9} {"continu",9} {"jonction",9}");
            foreach (Measure m in All())
            {
                TestContext.Out.WriteLine($"{m.Id,-13} {m.Data.Bpm,4:F0} {m.Data.Seconds,5:F1}s {m.CpuMin,7:F1} {20 * Math.Log10(m.Peak),9:F2} {m.RmsBaseDb,9:F1} {m.RmsSumDb,9:F1} {m.Dc,9:F5} {m.SeamRatio,9:F2}");
            }
            string dir = Environment.GetEnvironmentVariable("MUSIC_WAV_DIR");
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            foreach (Measure m in All())
            {
                int repeat = m.Data.Loop ? 2 : 1;
                WriteWav(Path.Combine(dir, m.Id + ".wav"), m.Data.Base, null, repeat);
                if (m.Data.Drive != null) WriteWav(Path.Combine(dir, m.Id + "_intense.wav"), m.Data.Base, m.Data.Drive, repeat);
            }
            TestContext.Out.WriteLine("WAV exportés dans " + dir);
        }

        [Test]
        public void Pic_de_la_somme_a_moins_6_dBFS_sans_depassement()
        {
            foreach (Measure m in All())
            {
                Assert.That(20 * Math.Log10(m.Peak), Is.EqualTo(-6.0).Within(0.05), m.Id + " : pic");
                Assert.That(m.Overs, Is.EqualTo(0), m.Id + " : échantillons au-dessus de la cible (saturation)");
            }
        }

        [Test]
        public void Niveau_efficace_des_themes_a_moins_de_2_dB()
        {
            List<Measure> loops = All().Where(m => m.Data.Loop).ToList();
            double mean = loops.Average(m => m.RmsBaseDb);
            foreach (Measure m in All())
            {
                Assert.That(Math.Abs(m.RmsBaseDb - mean), Is.LessThanOrEqualTo(2.0), m.Id + " : RMS base " + m.RmsBaseDb.ToString("F1") + " dB, moyenne des boucles " + mean.ToString("F1"));
            }
        }

        [Test]
        public void Pas_de_composante_continue_ni_de_clic_de_boucle()
        {
            foreach (Measure m in All())
            {
                Assert.That(Math.Abs(m.Dc), Is.LessThan(0.001), m.Id + " : composante continue");
                if (m.Data.Loop) Assert.That(m.SeamRatio, Is.LessThan(1.0), m.Id + " : saut à la jonction de la boucle");
            }
        }

        [Test]
        public void Boucles_de_20_s_au_plus_et_generation_rapide()
        {
            foreach (Measure m in All())
            {
                if (m.Data.Loop) Assert.That(m.Data.Seconds, Is.LessThanOrEqualTo(20.0), m.Id + " : durée de la boucle");
                // Cible : 60 ms sur Mac au repos ; la limite du test est plus large car la machine est souvent chargée.
                Assert.That(m.CpuMin, Is.LessThan(150.0), m.Id + " : temps de génération (ms, un cœur)");
            }
        }

        [Test]
        public void Rendu_deterministe()
        {
            foreach (string id in MusicThemes.Ids)
            {
                MusicData a = MusicSynth.Render(MusicThemes.Get(id));
                MusicData b = MusicSynth.Render(MusicThemes.Get(id));
                Assert.That(a.Base.SequenceEqual(b.Base), Is.True, id);
                if (a.Drive != null) Assert.That(a.Drive.SequenceEqual(b.Drive), Is.True, id + " (intensité)");
            }
        }

        [Test]
        public void Structure_des_partitions()
        {
            // Notations écrites en constantes « Nt… » dans MusicThemes : jetons valides, mesures entières.
            foreach (FieldInfo f in typeof(MusicThemes).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (!f.IsLiteral || !f.Name.StartsWith("Nt")) continue;
                Assert.That(MusicScore.Check((string)f.GetRawConstantValue(), MusicScales.Major), Is.Null, f.Name);
            }
            Assert.That(MusicScore.Check(MusicScore.Leitmotif, MusicScales.Major), Is.Null);
            Assert.That(MusicScore.Beats(MusicScore.Leitmotif), Is.EqualTo(16f).Within(0.001f), "le leitmotif dure 4 mesures");

            foreach (string id in MusicThemes.Ids)
            {
                MusicMotif m = MusicThemes.Get(id);
                Assert.That(m.Chords.Length, Is.EqualTo(m.Bars), id + " : un accord par mesure");
                foreach (MusicSection s in m.Sections)
                {
                    foreach (string p in new[] { s.Bass, s.Drums?.Kick, s.Drums?.Snare, s.Drums?.Hat, s.Drums?.Perc, s.Drive?.Kick, s.Drive?.Snare, s.Drive?.Hat, s.Drive?.Perc })
                    {
                        if (string.IsNullOrEmpty(p)) continue;
                        Assert.That(p.Length, Is.EqualTo(16 * m.Bars), id + " : un motif doit couvrir exactement les " + m.Bars + " mesures");
                    }
                }
                foreach (MusicLine l in m.Lines)
                {
                    float end = l.Notes.Max(n => n.Beat + n.Beats);
                    Assert.That(end, Is.LessThanOrEqualTo(m.Bars * 4f + 0.01f), id + " : une ligne dépasse la fin du morceau");
                }
            }
        }

        private static void WriteWav(string path, float[] a, float[] b, int repeat)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int frames = a.Length / 2 * repeat;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + frames * 4);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(22050); w.Write(22050 * 4); w.Write((short)4); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(frames * 4);
                for (int r = 0; r < repeat; r++)
                {
                    for (int i = 0; i < a.Length; i++)
                    {
                        float v = b != null ? a[i] + b[i] : a[i];
                        w.Write((short)(Math.Max(-1f, Math.Min(1f, v)) * 32767));
                    }
                }
            }
        }
    }
}
