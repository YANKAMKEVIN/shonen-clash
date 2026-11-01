using System.Linq;
using System.Text;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Rapport d'équilibrage par niveau (Explicit) : taux de victoire de chaque personnage contre des adversaires du même niveau
    /// (100 sets par paire, graine fixe), durées, paires extrêmes, hiérarchie des niveaux et fréquence d'attaque.
    /// <c>dotnet test --filter "FullyQualifiedName~AiLevelReport" --logger "console;verbosity=detailed"</c>
    /// </summary>
    [Explicit("Rapport d'équilibrage par niveau : lancer à la demande")]
    public class AiLevelReport
    {
        public const int Seed = 4242;

        [TestCase(AiLevel.Easy)]
        [TestCase(AiLevel.Normal)]
        [TestCase(AiLevel.Hard)]
        public void Print_level_balance(AiLevel level)
        {
            int seed = int.TryParse(System.Environment.GetEnvironmentVariable("AI_REPORT_SEED"), out int envSeed) ? envSeed : Seed;
            var report = MatchSimulator.RunBatch(Roster.Playable, new[] { level }, 100, SetRules.Versus, seed, 400f);
            var sb = new StringBuilder();
            sb.Append($"{level,-7}");
            foreach (var c in Roster.Playable) sb.Append($" {c.Id}:{report.WinRate(c.Id, level) * 100:0}");
            sb.Append($" | durée {report.AverageDuration(level):0.0} s");
            double worst = 0; string worstPair = "";
            var roster = Roster.Playable;
            for (int i = 0; i < roster.Count; i++)
                for (int j = i + 1; j < roster.Count; j++)
                {
                    double w = report.WinRate(roster[i].Id, roster[j].Id, level);
                    double m = System.Math.Max(w, 1 - w);
                    if (m > worst) { worst = m; worstPair = (w > 0.5 ? roster[i].Id + ">" + roster[j].Id : roster[j].Id + ">" + roster[i].Id); }
                }
            sb.Append($" | pire paire {worstPair} {worst * 100:0}%");
            TestContext.Out.WriteLine(sb.ToString());
        }

        [TestCase(AiLevel.Easy)]
        [TestCase(AiLevel.Normal)]
        [TestCase(AiLevel.Hard)]
        public void Print_character_stats(AiLevel level)
        {
            var report = MatchSimulator.RunBatch(Roster.Playable, new[] { level }, 20, SetRules.Versus, 99, 400f);
            foreach (var c in Roster.Playable)
            {
                int n = 0; double hits = 0, blk = 0, tech = 0, proj = 0, heavy = 0, sub = 0, pg = 0, ult = 0, dmg = 0, dur = 0, taken = 0;
                foreach (var r in report.Results)
                {
                    SimSideStats s, o;
                    if (r.IdA == c.Id) { s = r.A; o = r.B; }
                    else if (r.IdB == c.Id) { s = r.B; o = r.A; }
                    else continue;
                    n++; hits += s.Hits; blk += s.Blocked; tech += s.Techniques; proj += s.Projectiles; heavy += s.Heavies; sub += s.Substitutions;
                    pg += s.PerfectGuards; ult += s.Ultimates; dmg += s.Damage; dur += r.Duration; taken += o.Damage;
                }
                TestContext.Out.WriteLine($"{level,-6} {c.Id,-8} win {report.WinRate(c.Id) * 100,3:0}% dps {dmg / dur,5:0.0} taken/s {taken / dur,5:0.0} hits {hits / n,5:0.0} blocked {blk / n,4:0.0} tech {tech / n,4:0.0} proj {proj / n,4:0.0} heavy {heavy / n,4:0.0} sub {sub / n,4:0.0} PG {pg / n,4:0.0} ulti {ult / n,3:0.0} dur {dur / n,5:0.0}");
            }
        }

        [TestCase(AiLevel.Easy)]
        [TestCase(AiLevel.Hard)]
        public void Print_duration_profile(AiLevel level)
        {
            var report = MatchSimulator.RunBatch(Roster.Playable, new[] { level }, 20, SetRules.Versus, 99, 400f);
            var ds = new System.Collections.Generic.List<double>();
            double rounds = 0;
            foreach (var r in report.Results) { ds.Add(r.Duration); rounds += r.RoundsPlayed; }
            ds.Sort();
            TestContext.Out.WriteLine($"{level} durée p10 {ds[ds.Count / 10]:0} p50 {ds[ds.Count / 2]:0} p90 {ds[ds.Count * 9 / 10]:0} max {ds[ds.Count - 1]:0} | manches/set {rounds / ds.Count:0.00} | durée/manche {ds.Sum() / rounds:0.0}");
            foreach (var c in Roster.Playable)
            {
                double dur = 0, n = 0, rds = 0;
                foreach (var r in report.Results)
                    if (r.IdA == c.Id || r.IdB == c.Id) { dur += r.Duration; n++; rds += r.RoundsPlayed; }
                TestContext.Out.WriteLine($"   {c.Id,-8} durée {dur / n:0.0} s, {rds / n:0.00} manches/set");
            }
        }

        [Test]
        public void Print_hierarchy_and_attack_rates()
        {
            var sb = new StringBuilder();
            foreach (var (hi, lo) in new[] { (AiLevel.Normal, AiLevel.Easy), (AiLevel.Hard, AiLevel.Normal) })
            {
                sb.Append($"{hi} bat {lo} (20 sets) :");
                foreach (var c in Roster.Playable) sb.Append($" {c.Id}:{AiKit.Duel(c, hi, lo, 20, 900)}");
                sb.AppendLine();
            }
            double e = AiKit.AttackRate(AiLevel.Easy, 6, 5000), n = AiKit.AttackRate(AiLevel.Normal, 6, 5000), h = AiKit.AttackRate(AiLevel.Hard, 6, 5000);
            sb.AppendLine($"Attaques/s : Facile {e:0.000}, Normal {n:0.000}, Difficile {h:0.000} ; Facile/Normal = {e / n * 100:0}%");
            TestContext.Out.WriteLine(sb.ToString());
        }
    }
}
