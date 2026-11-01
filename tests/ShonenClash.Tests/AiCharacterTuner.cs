using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Calcule la table <c>AiCharacterTuning</c> (multiplicateurs de style par personnage) par descente de coordonnées,
    /// pour rapprocher de 50 % les taux de victoire Normal contre Normal. Test « Explicit » : à relancer après chaque
    /// modification des fiches du roster ou du code de décision, puis recopier la table imprimée.
    /// </summary>
    [Explicit("Réglage automatique de AiCharacterTuning")]
    public class AiCharacterTuner
    {
        const int Params = 5;
        static readonly string[] Names = { "MeleeEngage", "TechniqueChance", "HeavyChance", "RestScale", "DashIn" };

        static void Apply(AiStyle s, CharacterData c, double[] m)
        {
            AiStyle b = AiStyle.For(c.Archetype);
            s.MeleeEngage = Clamp01(b.MeleeEngage * m[0]);
            s.TechniqueChance = Clamp01(b.TechniqueChance * m[1]);
            s.HeavyChance = Clamp01(b.HeavyChance * m[2]);
            s.RestScale = (float)(b.RestScale * m[3]);
            s.DashIn = Clamp01(b.DashIn * m[4]);
        }

        static float Clamp01(double v) => (float)(v < 0 ? 0 : v > 1 ? 1 : v);

        static double Score(Dictionary<string, double[]> p, int sets, int seed, out string detail, out double meanDur)
        {
            var roster = Roster.Playable;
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
                        var aiA = new ArchetypeAi(ca, AiLevel.Normal, s * 2 + 1);
                        var aiB = new ArchetypeAi(cb, AiLevel.Normal, s * 2 + 2);
                        Apply(aiA.Style, ca, p[ca.Id]);
                        Apply(aiB.Style, cb, p[cb.Id]);
                        var r = MatchSimulator.Run(ca, aiA, cb, aiB, SetRules.Versus, s, 400f);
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
                    double over = Math.Max(0, Math.Abs(r - 0.5) - 0.15);
                    pairPenalty += over * over;
                }
            score += 0.25 * pairPenalty / 4.0;
            if (meanDur > 62) score += (meanDur - 62) * (meanDur - 62) * 0.0004;
            detail = sb.ToString();
            return score;
        }

        [Test]
        public void Tune()
        {
            var roster = Roster.Playable;
            var p = new Dictionary<string, double[]>();
            foreach (var c in roster) p[c.Id] = new double[] { 1, 1, 1, 1, 1 };
            double best = Score(p, 24, 31337, out string detail, out double dur);
            TestContext.Out.WriteLine($"départ score {best:0.0000} dur {dur:0.0} | {detail}");
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (var c in roster)
                    for (int q = 0; q < Params; q++)
                        foreach (double f in new[] { 0.75, 1.33 })
                        {
                            double old = p[c.Id][q];
                            double nv = Math.Min(2.5, Math.Max(0.35, old * f));
                            if (Math.Abs(nv - old) < 1e-6) continue;
                            p[c.Id][q] = nv;
                            double sc = Score(p, 24, 31337, out string d2, out double dur2);
                            if (sc < best - 1e-5)
                            {
                                best = sc; dur = dur2; detail = d2;
                                TestContext.Out.WriteLine($"pass {pass} {c.Id}.{Names[q]} {old:0.00}->{nv:0.00} score {best:0.0000} dur {dur:0.0} | {detail}");
                            }
                            else p[c.Id][q] = old;
                        }
            }
            var sb = new StringBuilder();
            foreach (var c in roster)
            {
                var m = p[c.Id];
                if (Math.Abs(m[0] - 1) + Math.Abs(m[1] - 1) + Math.Abs(m[2] - 1) + Math.Abs(m[3] - 1) + Math.Abs(m[4] - 1) < 0.01) continue;
                sb.AppendLine(FormattableString.Invariant($"                {{ \"{c.Id}\", new[] {{ {m[0]:0.00}f, {m[1]:0.00}f, {m[2]:0.00}f, {m[3]:0.00}f, {m[4]:0.00}f }} }},"));
            }
            TestContext.Out.WriteLine(sb.ToString());
        }
    }
}
