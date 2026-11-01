using System.Diagnostics;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Outils de QA d'équilibrage (tests « Explicit » : ne tournent que sur demande).
    /// Exemple : <c>dotnet test --filter "FullyQualifiedName~AiBalanceReport" -v n</c>
    /// </summary>
    [Explicit("Rapport d'équilibrage : lancer à la demande")]
    public class AiBalanceReport
    {
        [Test]
        public void Print_balance_report_all_levels()
        {
            var sw = Stopwatch.StartNew();
            var report = MatchSimulator.RunBatch(Roster.Playable, new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard },
                30, SetRules.Versus, 12345, 400f);
            TestContext.Out.WriteLine(report.Summary());
            TestContext.Out.WriteLine($"({report.Results.Count} sets en {sw.Elapsed.TotalSeconds:0.0} s)");
        }

        [Test]
        public void Print_balance_report_normal()
        {
            var sw = Stopwatch.StartNew();
            var report = MatchSimulator.RunBatch(Roster.Playable, new[] { AiLevel.Normal }, 20, SetRules.Versus, 777, 400f);
            TestContext.Out.WriteLine(report.Summary());
            TestContext.Out.WriteLine($"({report.Results.Count} sets en {sw.Elapsed.TotalSeconds:0.0} s)");
        }

        [Test]
        public void Print_character_stats()
        {
            var report = MatchSimulator.RunBatch(Roster.Playable, new[] { AiLevel.Normal }, 20, SetRules.Versus, 99, 400f);
            foreach (var c in Roster.Playable)
            {
                int n = 0; double hits = 0, blk = 0, tech = 0, proj = 0, heavy = 0, sub = 0, pg = 0, ult = 0, ultL = 0, dmg = 0, dur = 0, combo = 0, taken = 0;
                foreach (var r in report.Results)
                {
                    SimSideStats s, o;
                    if (r.IdA == c.Id) { s = r.A; o = r.B; }
                    else if (r.IdB == c.Id) { s = r.B; o = r.A; }
                    else continue;
                    n++; hits += s.Hits; blk += s.Blocked; tech += s.Techniques; proj += s.Projectiles; heavy += s.Heavies; sub += s.Substitutions;
                    pg += s.PerfectGuards; ult += s.Ultimates; ultL += s.UltimatesLanded; dmg += s.Damage; dur += r.Duration; combo += s.MaxCombo; taken += o.Damage;
                }
                TestContext.Out.WriteLine($"{c.Id,-8} win {report.WinRate(c.Id) * 100,3:0}% dps {dmg / dur,5:0.0} dmgTaken/s {taken / dur,5:0.0} hits/set {hits / n,5:0.0} blocked {blk / n,4:0.0} tech {tech / n,4:0.0} proj {proj / n,4:0.0} heavy {heavy / n,4:0.0} sub {sub / n,4:0.0} PG {pg / n,4:0.0} ulti {ult / n,3:0.0}/{ultL / n,3:0.0} combo {combo / n,3:0.0} dur {dur / n,5:0.0}");
            }
        }

        [Test]
        public void Print_matrix()
        {
            var report = MatchSimulator.RunBatch(Roster.Playable, new[] { AiLevel.Normal }, 100, SetRules.Versus, 4242, 400f);
            var sb = new System.Text.StringBuilder("          ");
            foreach (var c in Roster.Playable) sb.Append($"{c.Id.Substring(0, System.Math.Min(5, c.Id.Length)),6}");
            sb.AppendLine("   total  dur");
            foreach (var r in Roster.Playable)
            {
                sb.Append($"{r.Id,-10}");
                foreach (var c in Roster.Playable)
                    sb.Append(r == c ? "     -" : $"{report.WinRate(r.Id, c.Id) * 100,6:0}");
                sb.AppendLine($"  {report.WinRate(r.Id) * 100,5:0}");
            }
            sb.AppendLine($"durée moyenne {report.AverageDuration():0.0} s");
            TestContext.Out.WriteLine(sb.ToString());
        }

        [Test]
        public void Print_level_duels()
        {
            var sb = new System.Text.StringBuilder();
            var pairs = new[] { (AiLevel.Hard, AiLevel.Easy), (AiLevel.Hard, AiLevel.Normal), (AiLevel.Normal, AiLevel.Easy) };
            foreach (var (hi, lo) in pairs)
            {
                sb.Append($"{hi} vs {lo} :");
                foreach (var c in Roster.Playable)
                {
                    int w = 0, n = 20;
                    for (int k = 0; k < n; k++)
                    {
                        bool swap = (k & 1) == 1;
                        var r = swap ? MatchSimulator.Run(c, lo, c, hi, SetRules.Versus, 900 + k, 400f)
                                     : MatchSimulator.Run(c, hi, c, lo, SetRules.Versus, 900 + k, 400f);
                        if (r.Winner == (swap ? 1 : 0)) w++;
                    }
                    sb.Append($" {c.Id}:{w}/{n}");
                }
                sb.AppendLine();
            }
            TestContext.Out.WriteLine(sb.ToString());
        }

        [Test]
        public void Print_sample_matches()
        {
            foreach (var id in new[] { "goku", "vegeta", "gaara", "naruto", "kevin" })
            {
                var a = Roster.Get(id);
                var b = Roster.Get("kevin");
                var r = MatchSimulator.Run(a, AiLevel.Normal, b, AiLevel.Normal, SetRules.Versus, 5, 400f);
                TestContext.Out.WriteLine(
                    $"{r.IdA} vs {r.IdB} : gagnant {r.WinnerId} manches {r.RoundsA}-{r.RoundsB} durée {r.Duration:0.0}s " +
                    $"A[hits {r.A.Hits} bloq {r.A.Blocked} tech {r.A.Techniques} proj {r.A.Projectiles} lourd {r.A.Heavies} sub {r.A.Substitutions} PG {r.A.PerfectGuards} ulti {r.A.Ultimates}/{r.A.UltimatesLanded} combo {r.A.MaxCombo}] " +
                    $"B[hits {r.B.Hits} bloq {r.B.Blocked} tech {r.B.Techniques} proj {r.B.Projectiles} lourd {r.B.Heavies} sub {r.B.Substitutions} PG {r.B.PerfectGuards} ulti {r.B.Ultimates}/{r.B.UltimatesLanded} combo {r.B.MaxCombo}]");
            }
        }
    }
}
