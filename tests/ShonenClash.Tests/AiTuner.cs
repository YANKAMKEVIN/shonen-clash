using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>Outil de réglage des styles par descente de coordonnées (Explicit : lancé à la main).</summary>
    [Explicit("Réglage automatique des AiStyle")]
    public class AiTuner
    {
        static readonly Archetype[] Kinds = { Archetype.Polyvalent, Archetype.Rapide, Archetype.Lourd, Archetype.Zoneur, Archetype.Technique };
        static readonly string[] Names = { "MeleeEngage", "TechniqueChance", "HeavyChance", "RestScale", "RetreatAfterChain", "DashAwayAfterChain", "DashIn", "RangeMin", "CancelChance", "SubstituteBias", "Feint" };

        static double[][] Defaults()
        {
            var d = new double[Kinds.Length][];
            for (int k = 0; k < Kinds.Length; k++)
            {
                var s = AiStyle.For(Kinds[k]);
                d[k] = new double[] { s.MeleeEngage, s.TechniqueChance, s.HeavyChance, s.RestScale, s.RetreatAfterChain, s.DashAwayAfterChain, s.DashIn, s.RangeMin, s.CancelChance, s.SubstituteBias, s.Feint };
            }
            return d;
        }

        static void Apply(AiStyle s, double[] v)
        {
            s.MeleeEngage = (float)v[0]; s.TechniqueChance = (float)v[1]; s.HeavyChance = (float)v[2];
            s.RestScale = (float)v[3]; s.RetreatAfterChain = (float)v[4]; s.DashAwayAfterChain = (float)v[5]; s.DashIn = (float)v[6]; s.RangeMin = (float)v[7]; s.CancelChance = (float)v[8]; s.SubstituteBias = (float)v[9]; s.Feint = (float)v[10];
        }

        static Dictionary<string, List<int>> Run(double[][] p, AiLevel level, int sets, int seed, out double meanDur)
        {
            var wins = new Dictionary<string, List<int>>();
            foreach (var c in Roster.Playable) wins[c.Id] = new List<int>();
            double dur = 0; int n = 0;
            var roster = Roster.Playable;
            for (int i = 0; i < roster.Count; i++)
                for (int j = i + 1; j < roster.Count; j++)
                    for (int k = 0; k < sets; k++)
                    {
                        int s = seed + (i * 31 + j) * 1009 + k * 7919;
                        var a = roster[i]; var b = roster[j];
                        bool swap = (k & 1) == 1;
                        var ca = swap ? b : a; var cb = swap ? a : b;
                        var aiA = new ArchetypeAi(ca, level, s * 2 + 1);
                        var aiB = new ArchetypeAi(cb, level, s * 2 + 2);
                        Apply(aiA.Style, p[Array.IndexOf(Kinds, ca.Archetype)]);
                        Apply(aiB.Style, p[Array.IndexOf(Kinds, cb.Archetype)]);
                        var r = MatchSimulator.Run(ca, aiA, cb, aiB, SetRules.Versus, s, 400f);
                        dur += r.Duration; n++;
                        string w = r.WinnerId;
                        wins[a.Id].Add(w == a.Id ? 1 : 0);
                        wins[b.Id].Add(w == b.Id ? 1 : 0);
                    }
            meanDur = dur / n;
            return wins;
        }

        static readonly AiLevel[] Levels = { AiLevel.Normal, AiLevel.Hard, AiLevel.Easy };
        static readonly double[] Weights = { 1.0, 0.6, 0.3 };

        static double Score(double[][] p, int sets, int seed, out double meanDur, out string detail)
        {
            double total = 0;
            meanDur = 0;
            var sb = new StringBuilder();
            for (int l = 0; l < Levels.Length; l++)
            {
                var wins = Run(p, Levels[l], sets, seed, out double dur);
                if (l == 0) meanDur = dur;
                double sc = 0;
                sb.Append(Levels[l].ToString().Substring(0, 1) + "[");
                foreach (var kv in wins)
                {
                    double r = 0; foreach (int x in kv.Value) r += x; r /= kv.Value.Count;
                    sc += (r - 0.5) * (r - 0.5);
                    sb.Append($"{kv.Key.Substring(0, 2)}:{r * 100:0} ");
                }
                sb.Append("] ");
                if (l == 0 && dur > 60) sc += (dur - 60) * (dur - 60) * 0.0004;
                total += sc * Weights[l];
            }
            detail = sb.ToString();
            return total;
        }

        [Test]
        public void Tune()
        {
            var p = Defaults();
            double best = Score(p, 12, 1111, out double dur, out string detail);
            TestContext.Out.WriteLine($"départ score {best:0.0000} dur {dur:0.0} | {detail}");
            for (int pass = 0; pass < 3; pass++)
            {
                for (int k = 0; k < Kinds.Length; k++)
                    for (int q = 0; q < Names.Length; q++)
                        foreach (double f in new[] { 0.7, 1.4 })
                        {
                            double old = p[k][q];
                            if ((q == 7 || q == 10) && old < 0.01) continue;
                            double nv = Math.Min(q == 3 ? 3.0 : q == 7 ? 7.0 : q == 9 ? 2.0 : 1.0, Math.Max(q == 3 ? 0.2 : q == 7 ? 2.0 : 0.02, old * f));
                            if (Math.Abs(nv - old) < 1e-6) continue;
                            p[k][q] = nv;
                            double sc = Score(p, 12, 1111, out double d2, out string det2);
                            if (sc < best - 1e-5) { best = sc; dur = d2; detail = det2; TestContext.Out.WriteLine($"pass {pass} {Kinds[k]}.{Names[q]} {old:0.00}->{nv:0.00} score {best:0.0000} dur {dur:0.0} | {detail}"); }
                            else p[k][q] = old;
                        }
            }
            var sbo = new StringBuilder();
            for (int k = 0; k < Kinds.Length; k++)
            {
                sbo.Append($"{Kinds[k]}: ");
                for (int q = 0; q < Names.Length; q++) sbo.Append($"{Names[q]}={p[k][q]:0.00} ");
                sbo.AppendLine();
            }
            TestContext.Out.WriteLine(sbo.ToString());
        }
    }
}
