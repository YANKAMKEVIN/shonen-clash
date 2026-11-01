using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Réglage de <see cref="AiLevelTuning"/> (ajustements par niveau et archétype) par descente de coordonnées sur des
    /// simulations en lot (Explicit : lancer à la main, plusieurs minutes). Ne modifie que la table en mémoire : recopier les
    /// valeurs imprimées dans <c>AiLevelTuning</c>. Variables d'environnement : <c>AI_TUNE_OUT</c> (fichier de journal).
    /// <c>dotnet test --filter "FullyQualifiedName~AiLevelTuner"</c>
    /// </summary>
    [Explicit("Réglage automatique de AiLevelTuning")]
    public class AiLevelTuner
    {
        static readonly Archetype[] Kinds = { Archetype.Polyvalent, Archetype.Rapide, Archetype.Lourd, Archetype.Zoneur, Archetype.Technique };

        static void Log(string line)
        {
            TestContext.Out.WriteLine(line);
            string path = Environment.GetEnvironmentVariable("AI_TUNE_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, line + "\n");
        }

        /// <summary>Taux de victoire par personnage et par paire, durée moyenne, pour un niveau contre lui-même.</summary>
        sealed class Eval
        {
            public readonly Dictionary<string, double> Rate = new Dictionary<string, double>();
            public readonly Dictionary<string, double> CharDuration = new Dictionary<string, double>();
            public double Worst, Duration, PairExcess;
            public int[] NormalOverEasy, HardOverNormal;
            public double AttackRatio;
        }

        /// <summary>Graines supplémentaires cumulées à la graine principale (mode « polish »).</summary>
        static int[] ExtraSeeds = new int[0];
        static double PairHinge = double.TryParse(Environment.GetEnvironmentVariable("AI_TUNE_PAIR"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ph) ? ph : 0.17;

        static Eval Measure(AiLevel level, int sets, int seed, bool hierarchy)
        {
            var roster = Roster.Playable;
            int n = roster.Count;
            var jobs = new List<(int i, int j, int k, int seed)>();
            var seeds = new List<int> { seed };
            seeds.AddRange(ExtraSeeds);
            foreach (int sd in seeds)
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                        for (int k = 0; k < sets; k++) jobs.Add((i, j, k, sd));
            var winner = new int[jobs.Count];
            var dur = new float[jobs.Count];
            Parallel.For(0, jobs.Count, idx =>
            {
                var (i, j, k, sd) = jobs[idx];
                int s = sd + (i * 31 + j) * 1009 + k * 7919 + (int)level * 13 + (int)level;   // même formule que MatchSimulator.RunBatch
                SimResult r = (k & 1) == 0
                    ? MatchSimulator.Run(roster[i], level, roster[j], level, SetRules.Versus, s, 400f)
                    : MatchSimulator.Run(roster[j], level, roster[i], level, SetRules.Versus, s, 400f);
                winner[idx] = r.WinnerId == roster[i].Id ? 0 : r.WinnerId == roster[j].Id ? 1 : -1;
                dur[idx] = r.Duration;
            });
            var ev = new Eval();
            var wins = new double[n];
            var cnt = new double[n];
            var pairWins = new double[n, n];
            var pairCnt = new double[n, n];
            double d = 0;
            var cdur = new double[n];
            for (int idx = 0; idx < jobs.Count; idx++)
            {
                var (i, j, _, _) = jobs[idx];
                cnt[i]++; cnt[j]++; pairCnt[i, j]++;
                cdur[i] += dur[idx]; cdur[j] += dur[idx];
                if (winner[idx] == 0) { wins[i]++; pairWins[i, j]++; } else if (winner[idx] == 1) wins[j]++;
                d += dur[idx];
            }
            for (int i = 0; i < n; i++) { ev.Rate[roster[i].Id] = wins[i] / cnt[i]; ev.CharDuration[roster[i].Id] = cdur[i] / cnt[i]; }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    {
                    double dp = Math.Abs(pairWins[i, j] / pairCnt[i, j] - 0.5);
                    ev.Worst = Math.Max(ev.Worst, dp + 0.5);
                    ev.PairExcess += Math.Pow(Math.Max(0, dp - PairHinge), 2);
                }
            ev.Duration = d / jobs.Count;
            if (hierarchy)
            {
                var hi = level == AiLevel.Hard ? AiLevel.Hard : AiLevel.Normal;
                var lo = level == AiLevel.Hard ? AiLevel.Normal : AiLevel.Easy;
                var res = new int[n];
                Parallel.For(0, n, i => res[i] = AiKit.Duel(roster[i], hi, lo, 20, 900));
                if (level == AiLevel.Hard) ev.HardOverNormal = res; else ev.NormalOverEasy = res;
                if (level == AiLevel.Easy)
                    ev.AttackRatio = AiKit.AttackRate(AiLevel.Easy, 6, 5000) / AiKit.AttackRate(AiLevel.Normal, 6, 5000);
            }
            return ev;
        }

        static double Score(AiLevel level, Eval ev)
        {
            double sc = 0;
            foreach (var kv in ev.Rate)
            {
                double dv = kv.Value - 0.5;
                sc += 8 * dv * dv + 60 * Math.Pow(Math.Max(0, Math.Abs(dv) - 0.06), 2);
            }
            sc += 15 * Math.Pow(Math.Max(0, ev.Worst - 0.62), 2) + 250 * ev.PairExcess;
            foreach (var kv in ev.CharDuration) if (kv.Value > 90) sc += 0.01 * Math.Pow(kv.Value - 90, 2);
            if (ev.Duration < 52) sc += 0.01 * Math.Pow(52 - ev.Duration, 2);
            if (ev.Duration > 72) sc += 0.01 * Math.Pow(ev.Duration - 72, 2);
            if (ev.HardOverNormal != null) foreach (int w in ev.HardOverNormal) sc += 0.02 * Math.Pow(Math.Max(0, 17 - w), 2);
            if (ev.NormalOverEasy != null) foreach (int w in ev.NormalOverEasy) sc += 0.02 * Math.Pow(Math.Max(0, 19 - w), 2);
            if (level == AiLevel.Easy && ev.AttackRatio > 0.54) sc += 200 * Math.Pow(ev.AttackRatio - 0.54, 2);
            return sc;
        }

        static string Describe(Eval ev)
        {
            var sb = new StringBuilder();
            foreach (var kv in ev.Rate) sb.Append($"{kv.Key.Substring(0, 2)}:{kv.Value * 100:0} ");
            sb.Append($"| pire {ev.Worst * 100:0} dur {ev.Duration:0.0}");
            if (ev.HardOverNormal != null) sb.Append(" | H>N " + string.Join(",", ev.HardOverNormal));
            if (ev.NormalOverEasy != null) sb.Append(" | N>E " + string.Join(",", ev.NormalOverEasy) + $" atk {ev.AttackRatio * 100:0}%");
            return sb.ToString();
        }

        static AiLevel LevelFromEnv(AiLevel fallback)
        {
            string v = Environment.GetEnvironmentVariable("AI_TUNE_LEVEL");
            return v != null && Enum.TryParse(v, out AiLevel l) ? l : fallback;
        }

        /// <summary>
        /// Essai à la main : <c>AI_PROBE="Easy;Zoneur;RangeShift=-1.5,Retreat=0.3"</c> (niveau ; archétype ou id de personnage ; levier=valeur,…)
        /// puis mesure 40 sets par paire. Plusieurs essais séparés par « / ».
        /// </summary>
        [Test]
        public void Probe()
        {
            string spec = Environment.GetEnvironmentVariable("AI_PROBE");
            if (string.IsNullOrEmpty(spec)) { Assert.Ignore("AI_PROBE non défini"); return; }
            foreach (string one in spec.Split('/'))
            {
                string[] parts = one.Split(';');
                Enum.TryParse(parts[0], out AiLevel level);
                AiTweak tw = Enum.TryParse(parts[1], out Archetype kind) ? AiLevelTuning.For(level, kind) : AiLevelTuning.For(level, parts[1]);
                float[] saved = tw.Values;
                float[] v = tw.Values;
                foreach (string kv in parts[2].Split(','))
                {
                    if (kv.Length == 0) continue;
                    string[] p = kv.Split('=');
                    v[Array.IndexOf(AiTweak.Names, p[0])] = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
                }
                tw.Values = v;
                var ev = Measure(level, 40, 3333, true);
                Log($"PROBE {one} -> score {Score(level, ev):0.000} | {Describe(ev)}");
                tw.Values = saved;
            }
        }

        [TestCase(AiLevel.Hard)]
        [TestCase(AiLevel.Easy)]
        public void Tune(AiLevel level)
        {
            level = LevelFromEnv(level);
            string stage = Environment.GetEnvironmentVariable("AI_TUNE_STAGE");
            bool polish = stage == "polish";
            bool characterStage = stage == "char";
            if (polish) ExtraSeeds = Environment.GetEnvironmentVariable("AI_TUNE_NOEXTRA") == "1" ? new int[0] : new[] { 777777 };
            int[] setsPerPass = polish ? (Environment.GetEnvironmentVariable("AI_TUNE_PASSES") == "1" ? new[] { 100 } : new[] { 80, 80 }) : characterStage ? new[] { 24, 40 } : new[] { 20, 32, 48 };
            double[][] steps = { new[] { 0.6, 1.6 }, new[] { 0.8, 1.25 }, new[] { 0.9, 1.1 }, new[] { 0.92, 1.08 } };
            double[] rangeSteps = { 1.2, 0.6, 0.3, 0.2 };
            // Leviers exclus : ceux qui rendraient Facile moins facile à lire (garde parfaite) ou dont la valeur est sans effet.
            var skip = new HashSet<string> { "PerfectGuard" };
            if (level == AiLevel.Easy) skip.Add("UltimateWait"); else skip.Add("UltimateRate");
            if (Environment.GetEnvironmentVariable("AI_TUNE_SKIP") is string extra)
                foreach (var s in extra.Split(',')) skip.Add(s);
            string only = Environment.GetEnvironmentVariable("AI_TUNE_ONLY");
            if ((characterStage || polish) && only == null)
                only = "TechniqueUse,Aggression,MeleeEngage,TechniqueChance,RestScale,Substitute,Cancel,Dodge,Punish,GuardSkill,DashIn,HeavyChance,DashAway,Retreat,StallLimit,ChainRest,RangeShift";

            // Unités réglées : les cinq archétypes, ou les neuf personnages (étape « char »).
            var units = new List<(string label, AiTweak tweak, bool zoneur)>();
            if (characterStage || polish)
                foreach (var c in Roster.Playable) units.Add((c.Id, AiLevelTuning.For(level, c.Id), c.Archetype == Archetype.Zoneur));
            if (!characterStage)
                foreach (var k in Kinds) units.Add((k.ToString(), AiLevelTuning.For(level, k), k == Archetype.Zoneur));

            double bestScore = 0;
            Eval best = null;
            for (int pass = 0; pass < setsPerPass.Length; pass++)
            {
                int seed = polish ? AiLevelReport.Seed : 1111 + pass * 7777;
                best = Measure(level, setsPerPass[pass], seed, true);
                bestScore = Score(level, best);
                Log($"-- {level} passe {pass} ({setsPerPass[pass]} sets/paire) départ {bestScore:0.0000} | {Describe(best)}");
                int stepIndex = polish ? (Environment.GetEnvironmentVariable("AI_TUNE_PASSES") == "1" ? 3 : pass + 1) : characterStage ? pass + 1 : pass;
                foreach (var unit in units)
                {
                    var tw = unit.tweak;
                    for (int q = 0; q < AiTweak.Names.Length; q++)
                    {
                        string name = AiTweak.Names[q];
                        if (skip.Contains(name)) continue;
                        if (only != null && Array.IndexOf(only.Split(','), name) < 0) continue;
                        bool isRange = name == "RangeShift";
                        if (isRange && !unit.zoneur) continue;
                        double[] cand = isRange ? new[] { -rangeSteps[stepIndex], rangeSteps[stepIndex] } : steps[stepIndex];
                        foreach (double f in cand)
                        {
                            float[] v = tw.Values;
                            float old = v[q];
                            float nv = isRange ? old + (float)f : (float)Math.Min(4.0, Math.Max(0.0, old * f));
                            if (Math.Abs(nv - old) < 1e-4) continue;
                            v[q] = nv;
                            tw.Values = v;
                            var ev = Measure(level, setsPerPass[pass], seed, true);
                            double sc = Score(level, ev);
                            if (sc < bestScore - 1e-4)
                            {
                                bestScore = sc; best = ev;
                                // Recherche linéaire : on continue dans le même sens tant que le score baisse.
                                for (int more = 0; more < 5; more++)
                                {
                                    float cur = v[q];
                                    float nxt = isRange ? cur + (float)f : (float)Math.Min(4.0, Math.Max(0.0, cur * f));
                                    if (Math.Abs(nxt - cur) < 1e-4) break;
                                    v[q] = nxt;
                                    tw.Values = v;
                                    var ev2 = Measure(level, setsPerPass[pass], seed, true);
                                    double sc2 = Score(level, ev2);
                                    if (sc2 < bestScore - 1e-4) { bestScore = sc2; best = ev2; sc = sc2; ev = ev2; }
                                    else { v[q] = cur; tw.Values = v; break; }
                                }
                                Log($"{level} {unit.label}.{name} {old:0.###}->{v[q]:0.###} score {sc:0.0000} | {Describe(ev)}");
                                break;
                            }
                            v[q] = old;
                            tw.Values = v;
                        }
                    }
                }
            }
            var final = Measure(level, 100, 424242, true);
            Log($"{level} validation 100 sets/paire (autre graine) score {Score(level, final):0.0000} | {Describe(final)}");
            var sbo = new StringBuilder();
            foreach (var unit in units)
            {
                var def = new AiTweak().Values;
                var v = unit.tweak.Values;
                var parts = new List<string>();
                for (int q = 0; q < v.Length; q++)
                    if (Math.Abs(v[q] - def[q]) > 1e-4) parts.Add($"{AiTweak.Names[q]} = {v[q].ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}f");
                if (parts.Count == 0) continue;
                string key = System.Linq.Enumerable.Any(Roster.Playable, c => c.Id == unit.label) ? $"\"{unit.label}\"" : $"Archetype.{unit.label}";
                sbo.AppendLine($"Set(AiLevel.{level}, {key}, new AiTweak {{ {string.Join(", ", parts)} }});");
            }
            Log(sbo.ToString());
        }
    }
}
