using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Propose des multiplicateurs de données (PV, dégâts de chaîne, dégâts des techniques et de l'ultime) par personnage pour
    /// rapprocher de 50 % les taux de victoire Normal contre Normal. Test « Explicit » : il MODIFIE les fiches partagées du
    /// roster pendant l'exécution (à lancer seul, avec un filtre) ; recopier ensuite les valeurs imprimées dans Roster.cs.
    /// </summary>
    [Explicit("Réglage des données du roster")]
    public class AiRosterTuner
    {
        sealed class Baseline
        {
            public float Hp;
            public float[] Chain;
            public float Heavy;
            public float T1, T2, Ult;
        }

        static readonly Dictionary<string, Baseline> Base = new Dictionary<string, Baseline>();

        static void Capture()
        {
            foreach (var c in Roster.Playable)
                Base[c.Id] = new Baseline
                {
                    Hp = c.Stats.MaxHp,
                    Chain = Array.ConvertAll(c.Stats.LightChain, a => a.Damage),
                    Heavy = c.Stats.HeavyAttack.Damage,
                    T1 = c.Technique1.Damage, T2 = c.Technique2.Damage, Ult = c.Ultimate.Damage,
                };
        }

        static void Apply(CharacterData c, double[] m)
        {
            Baseline b = Base[c.Id];
            c.Stats.MaxHp = (float)Math.Round(b.Hp * m[0] / 10.0) * 10f;
            for (int i = 0; i < b.Chain.Length; i++) c.Stats.LightChain[i].Damage = (float)(b.Chain[i] * m[1]);
            var h = c.Stats.HeavyAttack; h.Damage = (float)(b.Heavy * m[1]); c.Stats.HeavyAttack = h;
            c.Technique1.Damage = (float)Math.Round(b.T1 * m[2] / 5.0) * 5f;
            c.Technique2.Damage = (float)Math.Round(b.T2 * m[3] / 5.0) * 5f;
            c.Ultimate.Damage = (float)Math.Round(b.Ult * m[4] / 10.0) * 10f;
        }

        static double Score(Dictionary<string, double[]> p, int sets, int seed, out string detail, out double meanDur)
        {
            var roster = Roster.Playable;
            foreach (var c in roster) Apply(c, p[c.Id]);
            var wins = new Dictionary<string, int>();
            var games = new Dictionary<string, int>();
            var pairWins = new int[roster.Count, roster.Count];
            foreach (var c in roster) { wins[c.Id] = 0; games[c.Id] = 0; }
            double dur = 0; int n = 0;
            for (int i = 0; i < roster.Count; i++)
                for (int j = i + 1; j < roster.Count; j++)
                    for (int k = 0; k < sets; k++)
                    {
                        int s = seed + (i * 31 + j) * 1009 + k * 7919;
                        bool swap = (k & 1) == 1;
                        var ca = swap ? roster[j] : roster[i];
                        var cb = swap ? roster[i] : roster[j];
                        var r = MatchSimulator.Run(ca, AiLevel.Normal, cb, AiLevel.Normal, SetRules.Versus, s, 400f);
                        games[ca.Id]++; games[cb.Id]++;
                        if (r.WinnerId != null)
                        {
                            wins[r.WinnerId]++;
                            if (r.WinnerId == roster[i].Id) pairWins[i, j]++;
                        }
                        dur += r.Duration; n++;
                    }
            meanDur = dur / n;
            double score = 0;
            var sb = new StringBuilder();
            for (int i = 0; i < roster.Count; i++)
            {
                double w = (double)wins[roster[i].Id] / games[roster[i].Id];
                score += (w - 0.5) * (w - 0.5);
                sb.Append($"{roster[i].Id.Substring(0, 2)}:{w * 100:0} ");
            }
            double pairPenalty = 0;
            for (int i = 0; i < roster.Count; i++)
                for (int j = i + 1; j < roster.Count; j++)
                {
                    double r = (double)pairWins[i, j] / sets;
                    double over = Math.Max(0, Math.Abs(r - 0.5) - 0.14);
                    pairPenalty += over * over;
                }
            score += 0.6 * pairPenalty;
            if (meanDur > 70) score += (meanDur - 70) * (meanDur - 70) * 0.002;
            detail = sb.ToString();
            return score;
        }

        [Test]
        public void Tune()
        {
            Capture();
            var roster = Roster.Playable;
            var p = new Dictionary<string, double[]>();
            foreach (var c in roster) p[c.Id] = new double[] { 1, 1, 1, 1, 1 };
            string[] names = { "PV", "chaîne", "T1", "T2", "ulti" };
            // Identités : les Lourd gardent leurs PV (les plus hauts), les PV et la chaîne des autres bougent de ±5 % au plus.
            double[] lo = { 0.95, 0.95, 0.75, 0.75, 0.9 };
            double[] hi = { 1.05, 1.05, 1.4, 1.4, 1.1 };
            double best = Score(p, 100, 31415, out string detail, out double dur);
            TestContext.Out.WriteLine($"départ score {best:0.0000} dur {dur:0.0} | {detail}");
            for (int pass = 0; pass < 1; pass++)
            {
                foreach (var c in roster)
                    for (int q = 0; q < 5; q++)
                        foreach (double f in new[] { 0.95, 1.05 })
                        {
                            double old = p[c.Id][q];
                            double nv = Math.Min(hi[q], Math.Max(lo[q], old * f));
                            if (q == 0 && c.Archetype == Archetype.Lourd) continue;
                            if (c.Id == Roster.Kevin) continue;   // le héros (PV 1000, techniques) est équilibré par l'histoire : référence fixe
                            if (Math.Abs(nv - old) < 1e-6) continue;
                            p[c.Id][q] = nv;
                            double sc = Score(p, 100, 31415, out string d2, out double dur2);
                            if (sc < best - 1e-5)
                            {
                                best = sc; dur = dur2; detail = d2;
                                TestContext.Out.WriteLine($"pass {pass} {c.Id}.{names[q]} {old:0.00}->{nv:0.00} score {best:0.0000} dur {dur:0.0} | {detail}");
                            }
                            else p[c.Id][q] = old;
                        }
            }
            Score(p, 1, 1, out _, out _);
            var sb = new StringBuilder();
            foreach (var c in roster)
            {
                sb.AppendLine(FormattableString.Invariant(
                    $"{c.Id}: PV {c.Stats.MaxHp:0} chaîne x{p[c.Id][1]:0.00} ({string.Join("/", Array.ConvertAll(c.Stats.LightChain, a => a.Damage.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)))}) lourd {c.Stats.HeavyAttack.Damage:0} T1 {c.Technique1.Damage:0} T2 {c.Technique2.Damage:0} ulti {c.Ultimate.Damage:0}"));
            }
            TestContext.Out.WriteLine(sb.ToString());
        }
    }
}
