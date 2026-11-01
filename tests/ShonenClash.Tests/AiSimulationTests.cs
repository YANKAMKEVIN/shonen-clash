using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>Simulateur de sets, simulations en lot et équilibrage de l'IA en Normal contre Normal.</summary>
    public class AiSimulationTests
    {
        /// <summary>Graine de base des sets d'équilibrage (fixe : le test est déterministe).</summary>
        const int BalanceSeed = 20261101;
        const int SetsPerPair = 10;

        static BatchReport _normal;

        [OneTimeSetUp]
        public void RunNormalBatch()
        {
            _normal = MatchSimulator.RunBatch(Roster.Playable, new[] { AiLevel.Normal }, SetsPerPair, SetRules.Versus, BalanceSeed, 400f);
        }

        // ---------------------------------------------------------------------------------------------
        // MatchSimulator.Run
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Run_returns_a_consistent_result()
        {
            var a = Roster.Get("goku");
            var b = Roster.Get("vegeta");
            SimResult r = MatchSimulator.Run(a, AiLevel.Normal, b, AiLevel.Normal, SetRules.Versus, 5, 400f);
            Assert.That(r.IdA, Is.EqualTo("goku"));
            Assert.That(r.IdB, Is.EqualTo("vegeta"));
            Assert.That(r.TimedOut, Is.False);
            Assert.That(r.Winner, Is.AnyOf(0, 1), "un set versus a toujours un vainqueur à ces niveaux");
            Assert.That(Math.Max(r.RoundsA, r.RoundsB), Is.EqualTo(SetRules.Versus.RoundsToWin));
            Assert.That(r.RoundsPlayed, Is.EqualTo(r.RoundsA + r.RoundsB).Or.GreaterThan(r.RoundsA + r.RoundsB));
            Assert.That(r.Duration, Is.GreaterThan(5f));
            Assert.That(r.HpA, Is.InRange(0f, a.Stats.MaxHp));
            Assert.That(r.HpB, Is.InRange(0f, b.Stats.MaxHp));
            Assert.That(r.A.Hits + r.B.Hits, Is.GreaterThan(0));
            Assert.That(r.A.Damage + r.B.Damage, Is.GreaterThan(0f));
            Assert.That(r.WinnerId, Is.EqualTo(r.Winner == 0 ? "goku" : "vegeta"));
        }

        [Test]
        public void Run_reports_techniques_ultimates_and_combos()
        {
            int tech = 0, ult = 0, combo = 0;
            for (int s = 0; s < 6; s++)
            {
                SimResult r = MatchSimulator.Run(Roster.Get("naruto"), AiLevel.Hard, Roster.Get("kevin"), AiLevel.Hard, SetRules.Versus, s, 400f);
                tech += r.A.Techniques + r.B.Techniques;
                ult += r.A.Ultimates + r.B.Ultimates;
                combo = Math.Max(combo, Math.Max(r.A.MaxCombo, r.B.MaxCombo));
            }
            Assert.That(tech, Is.GreaterThan(5));
            Assert.That(ult, Is.GreaterThan(0));
            Assert.That(combo, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void Run_stops_at_the_time_limit()
        {
            SimResult r = MatchSimulator.Run(Roster.Get("kevin"), AiLevel.Normal, Roster.Get("goku"), AiLevel.Normal, SetRules.Versus, 1, 6f);
            Assert.That(r.TimedOut, Is.True);
            Assert.That(r.Winner, Is.EqualTo(-1));
            Assert.That(r.Duration, Is.EqualTo(6f).Within(0.05f));
        }

        [Test]
        public void Run_accepts_custom_sources_and_defaults_to_normal_ai()
        {
            // Sources nulles : deux IA Normal graînées par `seed`.
            SimResult r = MatchSimulator.Run(Roster.Get("kevin"), null, Roster.Get("zoro"), null, null, 3, 400f);
            Assert.That(r.LevelA, Is.EqualTo(AiLevel.Normal));
            Assert.That(r.Duration, Is.GreaterThan(0f));
            // SimpleAi (repli) contre ArchetypeAi.
            SimResult mixed = MatchSimulator.Run(Roster.Get("kevin"), new SimpleAi(AiLevel.Normal, 1), Roster.Get("zoro"),
                new ArchetypeAi(Roster.Get("zoro"), AiLevel.Hard, 2), SetRules.Story, 3, 400f);
            Assert.That(mixed.RoundsA + mixed.RoundsB, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Run_supports_story_rules_and_bosses()
        {
            SimResult r = MatchSimulator.Run(Roster.Get("kevin"), AiLevel.Normal, Roster.Get("gardien_noyau"), AiLevel.Hard, SetRules.Story, 4, 400f);
            Assert.That(r.RoundsA + r.RoundsB, Is.GreaterThanOrEqualTo(1));
            Assert.That(r.Winner, Is.AnyOf(0, 1));
        }

        // ---------------------------------------------------------------------------------------------
        // RunBatch et synthèse
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void RunBatch_plays_every_pair_at_every_level()
        {
            var three = new[] { Roster.Get("kevin"), Roster.Get("goku"), Roster.Get("gaara") };
            BatchReport report = MatchSimulator.RunBatch(three, new[] { AiLevel.Easy, AiLevel.Hard }, 4, SetRules.Versus, 1, 400f);
            Assert.That(report.Results.Count, Is.EqualTo(3 * 4 * 2), "3 paires x 4 sets x 2 niveaux");
            Assert.That(report.Count(AiLevel.Easy), Is.EqualTo(12));
            Assert.That(report.Count(AiLevel.Hard), Is.EqualTo(12));
            var sides = new HashSet<string>();
            foreach (var r in report.Results) sides.Add(r.IdA + ">" + r.IdB);
            Assert.That(sides.Count, Is.EqualTo(6), "côtés alternés : chaque paire joue dans les deux sens");
        }

        [Test]
        public void RunBatch_can_include_mirror_matches()
        {
            var two = new[] { Roster.Get("kevin"), Roster.Get("goku") };
            var withMirror = MatchSimulator.RunBatch(two, new[] { AiLevel.Normal }, 2, SetRules.Versus, 1, 400f, includeMirror: true);
            Assert.That(withMirror.Results.Count, Is.EqualTo(3 * 2));
        }

        [Test]
        public void Summary_lists_win_rates_durations_and_unbalanced_matchups()
        {
            string text = _normal.Summary();
            foreach (var c in Roster.Playable) Assert.That(text, Does.Contain(c.Id));
            Assert.That(text, Does.Contain("%"));
            Assert.That(text, Does.Contain("durée moyenne"));
            Assert.That(text, Does.Contain("Normal"));
            Assert.That(text, Does.Contain("70 %"));
        }

        [Test]
        public void WinRate_is_a_proper_ratio()
        {
            foreach (var c in Roster.Playable)
            {
                double w = _normal.WinRate(c.Id);
                Assert.That(w, Is.InRange(0.0, 1.0));
            }
            double sum = 0;
            foreach (var c in Roster.Playable) sum += _normal.WinRate(c.Id);
            Assert.That(sum / Roster.Playable.Count, Is.EqualTo(0.5).Within(0.02), "chaque set a un vainqueur et un perdant");
        }

        [Test]
        public void UnbalancedMatchups_flags_lopsided_pairs()
        {
            var report = new BatchReport();
            for (int i = 0; i < 10; i++)
                report.Add(new SimResult { IdA = "x", IdB = "y", Winner = i < 9 ? 0 : 1, LevelA = AiLevel.Normal, LevelB = AiLevel.Normal });
            var lines = report.UnbalancedMatchups(0.7);
            Assert.That(lines.Count, Is.EqualTo(1));
            Assert.That(lines[0], Does.Contain("x bat y"));
            Assert.That(report.UnbalancedMatchups(0.95), Is.Empty);
        }

        // ---------------------------------------------------------------------------------------------
        // Équilibrage Normal contre Normal
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Normal_vs_normal_sets_last_between_45_and_75_seconds_on_average()
        {
            double avg = _normal.AverageDuration(AiLevel.Normal);
            Assert.That(avg, Is.InRange(45.0, 75.0), $"durée moyenne {avg:0.0} s");
            // Et aucun personnage ne joue des sets interminables en moyenne.
            foreach (var c in Roster.Playable)
            {
                double sum = 0; int n = 0;
                foreach (var r in _normal.Results)
                    if (r.IdA == c.Id || r.IdB == c.Id) { sum += r.Duration; n++; }
                Assert.That(sum / n, Is.LessThan(110.0), $"{c.Id} : durée moyenne {sum / n:0.0} s");
            }
        }

        [Test]
        public void Normal_vs_normal_sets_are_decided_by_ko_not_by_the_clock()
        {
            int ko = 0;
            foreach (var r in _normal.Results) if (r.AnyKo) ko++;
            Assert.That(ko / (double)_normal.Results.Count, Is.GreaterThan(0.9));
            foreach (var r in _normal.Results) Assert.That(r.TimedOut, Is.False);
        }

        /// <summary>
        /// Critère : aucun matchup Normal contre Normal au-delà de 70/30. Dépistage sur 10 sets par paire (celui du lot partagé) ;
        /// une paire en dehors de 25-75 % est confirmée sur 90 sets de plus (100 au total) et ne compte que si elle dépasse
        /// 72/28 (tolérance statistique de 2 points : l'écart type d'un taux sur 100 sets est de 5 points).
        /// </summary>
        [Test]
        public void Normal_vs_normal_no_matchup_beyond_70_30()
        {
            var bad = new List<string>();
            var roster = Roster.Playable;
            for (int i = 0; i < roster.Count; i++)
                for (int j = i + 1; j < roster.Count; j++)
                {
                    string a = roster[i].Id, b = roster[j].Id;
                    double screen = _normal.WinRate(a, b, AiLevel.Normal);
                    if (screen <= 0.75 && screen >= 0.25) continue;
                    int wins = (int)Math.Round(screen * SetsPerPair);
                    int extra = 90;
                    for (int k = 0; k < extra; k++)
                    {
                        bool swap = (k & 1) == 1;
                        int seed = BalanceSeed + 500000 + (i * 31 + j) * 1009 + k * 7919;
                        SimResult r = swap
                            ? MatchSimulator.Run(roster[j], AiLevel.Normal, roster[i], AiLevel.Normal, SetRules.Versus, seed, 400f)
                            : MatchSimulator.Run(roster[i], AiLevel.Normal, roster[j], AiLevel.Normal, SetRules.Versus, seed, 400f);
                        if (r.WinnerId == a) wins++;
                    }
                    double rate = wins / (double)(SetsPerPair + extra);
                    if (rate > 0.72 || rate < 0.28) bad.Add($"{a} vs {b} : {rate * 100:0}% sur {SetsPerPair + extra} sets");
                }
            Assert.That(bad, Is.Empty, "matchups confirmés au-delà de 72/28 : " + string.Join(", ", bad));
        }

        [Test]
        public void Normal_vs_normal_each_character_wins_between_40_and_60_percent_overall()
        {
            // 40 sets par paire : un personnage joue 320 sets, l'écart type de son taux est d'environ 3 points (objectif 42-58 %).
            BatchReport big = MatchSimulator.RunBatch(Roster.Playable, new[] { AiLevel.Normal }, 40, SetRules.Versus, BalanceSeed + 900000, 400f);
            var outside = new List<string>();
            foreach (var c in Roster.Playable)
            {
                double w = big.WinRate(c.Id, AiLevel.Normal);
                if (w < 0.40 || w > 0.60) outside.Add($"{c.Id} {w * 100:0}%");
            }
            Assert.That(outside, Is.Empty, "taux globaux hors de 40-60 % : " + string.Join(", ", outside));
            Assert.That(big.AverageDuration(AiLevel.Normal), Is.InRange(45.0, 75.0));
        }

        [Test]
        public void Hard_ai_never_wins_more_than_80_percent_overall()
        {
            BatchReport hard = MatchSimulator.RunBatch(Roster.Playable, new[] { AiLevel.Hard }, 16, SetRules.Versus, BalanceSeed + 700000, 400f);
            foreach (var c in Roster.Playable)
                Assert.That(hard.WinRate(c.Id, AiLevel.Hard), Is.LessThanOrEqualTo(0.80), $"{c.Id} en Difficile");
        }

        [Test]
        public void Easy_always_loses_to_normal_for_every_character()
        {
            foreach (var c in Roster.Playable)
            {
                var easy = AiKit.Play(c, AiLevel.Easy, c, AiLevel.Normal, 20, 1300);
                Assert.That(easy.Wins, Is.EqualTo(0), $"{c.Id} : Facile gagne {easy.Wins}/20 contre Normal");
            }
        }

        [Test]
        public void Zoneurs_fire_at_least_eight_techniques_per_round()
        {
            foreach (var id in new[] { "gaara", "byakuya" })
            {
                int techniques = 0, rounds = 0;
                foreach (var vs in new[] { "kevin", "goku", "vegeta", "naruto", "zoro" })
                {
                    var t = AiKit.Play(Roster.Get(id), AiLevel.Normal, Roster.Get(vs), AiLevel.Normal, 6, 1500);
                    techniques += t.Techniques;
                    rounds += t.Rounds;
                }
                Assert.That(techniques / (double)rounds, Is.GreaterThanOrEqualTo(8.0), $"{id} : techniques par manche");
            }
        }

        [Test]
        public void Archetype_identities_stay_readable_in_the_roster_data()
        {
            double maxOtherHp = 0, minLourdHp = double.MaxValue, maxOtherSpeed = 0, minRapideSpeed = double.MaxValue;
            double maxOtherRegen = 0, minZoneurRegen = double.MaxValue, minOtherCost = double.MaxValue, maxTechCost = 0;
            double maxZoneurMelee = 0, minOtherMelee = double.MaxValue;
            foreach (var c in Roster.Playable)
            {
                var st = c.Stats;
                double melee = 0;
                foreach (var step in st.LightChain) melee += step.Damage;
                switch (c.Archetype)
                {
                    case Archetype.Lourd: minLourdHp = Math.Min(minLourdHp, st.MaxHp); break;
                    default: maxOtherHp = Math.Max(maxOtherHp, st.MaxHp); break;
                }
                if (c.Archetype == Archetype.Rapide) minRapideSpeed = Math.Min(minRapideSpeed, st.MoveSpeed); else maxOtherSpeed = Math.Max(maxOtherSpeed, st.MoveSpeed);
                if (c.Archetype == Archetype.Zoneur) { minZoneurRegen = Math.Min(minZoneurRegen, st.EnergyRegenPerSecond); maxZoneurMelee = Math.Max(maxZoneurMelee, melee); }
                else { maxOtherRegen = Math.Max(maxOtherRegen, st.EnergyRegenPerSecond); minOtherMelee = Math.Min(minOtherMelee, melee); }
                if (c.Archetype == Archetype.Technique) maxTechCost = Math.Max(maxTechCost, st.TechniqueCostFactor); else minOtherCost = Math.Min(minOtherCost, st.TechniqueCostFactor);
            }
            Assert.That(minLourdHp, Is.GreaterThan(maxOtherHp), "Lourd : le plus de PV");
            Assert.That(minRapideSpeed, Is.GreaterThan(maxOtherSpeed), "Rapide : le plus rapide");
            Assert.That(minZoneurRegen, Is.GreaterThan(maxOtherRegen), "Zoneur : énergie abondante");
            Assert.That(maxZoneurMelee, Is.LessThan(minOtherMelee), "Zoneur : mêlée plus faible que les autres");
            Assert.That(maxTechCost, Is.LessThan(minOtherCost), "Technique : coûts réduits");
        }

        [Test]
        public void Normal_vs_normal_every_character_wins_and_loses_sometimes()
        {
            foreach (var c in Roster.Playable)
            {
                double w = _normal.WinRate(c.Id, AiLevel.Normal);
                Assert.That(w, Is.InRange(0.05, 0.85), $"{c.Id} : {w * 100:0}% de victoires");
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Robustesse : aucune exception
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Two_hundred_random_matches_never_throw()
        {
            var rng = new Random(424242);
            var all = Roster.All;
            var levels = new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard };
            var rules = new[] { SetRules.Versus, SetRules.Story, new SetRules { RoundsToWin = 3, RoundSeconds = 30f, MaxRounds = 5 } };
            int finished = 0;
            for (int k = 0; k < 200; k++)
            {
                var a = all[rng.Next(all.Count)];
                var b = all[rng.Next(all.Count)];
                SimResult r = null;
                Assert.DoesNotThrow(() => r = MatchSimulator.Run(a, levels[rng.Next(3)], b, levels[rng.Next(3)], rules[rng.Next(rules.Length)],
                    rng.Next(1, 100000), 300f), $"match {k} : {a.Id} vs {b.Id}");
                Assert.That(r.Duration, Is.GreaterThan(0f));
                Assert.That(float.IsNaN(r.HpA) || float.IsNaN(r.HpB), Is.False);
                if (!r.TimedOut) finished++;
            }
            Assert.That(finished, Is.GreaterThan(190), "presque tous les sets se terminent");
        }
    }
}
