using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Équilibrage par niveau : à niveau égal (Facile contre Facile, Difficile contre Difficile) chaque personnage gagne entre 40 et
    /// 60 % de ses sets, aucune paire ne dépasse 72/28, un set dure 45 à 80 s ; la hiérarchie Facile &lt; Normal &lt; Difficile tient
    /// pour un même personnage ; Facile reste facile pour un humain. 100 sets par paire, graine fixe (déterministe).
    /// Réglages : <c>Core/Ai/AiLevelTuning.cs</c> (outil <c>AiLevelTuner</c>, rapport <c>AiLevelReport</c>).
    /// </summary>
    public class AiLevelBalanceTests
    {
        /// <summary>Graine de base et nombre de sets par paire des lots d'équilibrage par niveau.</summary>
        const int Seed = AiLevelReport.Seed;
        const int SetsPerPair = 100;

        static readonly Dictionary<AiLevel, BatchReport> Batches = new Dictionary<AiLevel, BatchReport>();

        static BatchReport Batch(AiLevel level)
        {
            if (!Batches.TryGetValue(level, out BatchReport b))
            {
                b = MatchSimulator.RunBatch(Roster.Playable, new[] { level }, SetsPerPair, SetRules.Versus, Seed, 400f);
                Batches[level] = b;
            }
            return b;
        }

        static void AssertLevelIsBalanced(AiLevel level)
        {
            BatchReport report = Batch(level);
            var outside = new List<string>();
            foreach (var c in Roster.Playable)
            {
                double w = report.WinRate(c.Id, level);
                if (w < 0.40 || w > 0.60) outside.Add($"{c.Id} {w * 100:0}%");
            }
            Assert.That(outside, Is.Empty, $"{level} contre {level} : taux globaux hors de 40-60 % : " + string.Join(", ", outside));

            var bad = new List<string>();
            var roster = Roster.Playable;
            for (int i = 0; i < roster.Count; i++)
                for (int j = i + 1; j < roster.Count; j++)
                {
                    double w = report.WinRate(roster[i].Id, roster[j].Id, level);
                    if (w > 0.72 || w < 0.28) bad.Add($"{roster[i].Id} vs {roster[j].Id} {w * 100:0}%");
                }
            Assert.That(bad, Is.Empty, $"{level} contre {level} : paires au-delà de 72/28 : " + string.Join(", ", bad));

            double avg = report.AverageDuration(level);
            Assert.That(avg, Is.InRange(45.0, 80.0), $"{level} : durée moyenne {avg:0.0} s");
        }

        [Test]
        public void Hard_vs_hard_every_character_wins_40_to_60_percent_and_no_pair_beyond_72_28()
        {
            AssertLevelIsBalanced(AiLevel.Hard);
        }

        [Test]
        public void Easy_vs_easy_every_character_wins_40_to_60_percent_and_no_pair_beyond_72_28()
        {
            AssertLevelIsBalanced(AiLevel.Easy);
        }

        [Test]
        public void Normal_vs_normal_set_duration_stays_between_45_and_80_seconds()
        {
            double avg = Batch(AiLevel.Normal).AverageDuration(AiLevel.Normal);
            Assert.That(avg, Is.InRange(45.0, 80.0), $"durée moyenne {avg:0.0} s");
        }

        [Test]
        public void Levels_stay_ordered_for_every_character()
        {
            var bad = new List<string>();
            foreach (var c in Roster.Playable)
            {
                int normalOverEasy = AiKit.Duel(c, AiLevel.Normal, AiLevel.Easy, 20, 900);
                int hardOverNormal = AiKit.Duel(c, AiLevel.Hard, AiLevel.Normal, 20, 900);
                if (normalOverEasy < 18) bad.Add($"{c.Id} : Normal bat Facile {normalOverEasy}/20");
                if (hardOverNormal < 15) bad.Add($"{c.Id} : Difficile bat Normal {hardOverNormal}/20");
            }
            Assert.That(bad, Is.Empty, string.Join(" ; ", bad));
        }

        [Test]
        public void Easy_stays_easy_for_a_human()
        {
            foreach (var c in Roster.Playable)
            {
                AiLevelSettings easy = AiLevelSettings.For(AiLevel.Easy, c);
                AiLevelSettings normal = AiLevelSettings.For(AiLevel.Normal, c);
                Assert.That(easy.ReactionMin, Is.GreaterThanOrEqualTo(0.35f), $"{c.Id} : réaction minimale (≥ 350 ms)");
                Assert.That(easy.PerfectGuard, Is.EqualTo(0f), $"{c.Id} : pas de garde parfaite voulue");
                Assert.That(easy.ChainRestMin, Is.GreaterThanOrEqualTo(normal.ChainRestMin * 1.5f), $"{c.Id} : pauses entre enchaînements plus longues qu'en Normal");
                Assert.That(easy.DecisionMin, Is.GreaterThanOrEqualTo(normal.DecisionMax), $"{c.Id} : décide moins souvent qu'en Normal");
                Assert.That(easy.Punish, Is.LessThanOrEqualTo(0.3f), $"{c.Id} : punit rarement");
                Assert.That(easy.GuardSkill, Is.LessThan(normal.GuardSkill), $"{c.Id} : garde moins qu'en Normal");
            }
        }

        [Test]
        public void Easy_attacks_at_most_60_percent_as_often_as_normal()
        {
            double easy = AiKit.AttackRate(AiLevel.Easy, 6, 5000);
            double normal = AiKit.AttackRate(AiLevel.Normal, 6, 5000);
            Assert.That(easy / normal, Is.LessThanOrEqualTo(0.60), $"Facile {easy:0.00}/s contre Normal {normal:0.00}/s");
            Assert.That(AiKit.AttackRate(AiLevel.Hard, 6, 5000), Is.GreaterThan(normal), "Difficile attaque plus que Normal");
        }

        [Test]
        public void Handicap_damage_scale_is_exposed_but_neutral_by_default()
        {
            foreach (AiLevel level in new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard })
            {
                Assert.That(AiLevelSettings.For(level).HandicapDamageScale, Is.EqualTo(1f));
                foreach (var c in Roster.All) Assert.That(AiLevelSettings.For(level, c).HandicapDamageScale, Is.EqualTo(1f));
            }
        }

        [Test]
        public void Normal_has_no_level_tuning()
        {
            var neutral = new AiTweak().Values;
            foreach (Archetype a in new[] { Archetype.Polyvalent, Archetype.Rapide, Archetype.Lourd, Archetype.Zoneur, Archetype.Technique })
                Assert.That(AiLevelTuning.For(AiLevel.Normal, a).Values, Is.EqualTo(neutral), $"Normal / {a} : la référence ne se règle pas");
            foreach (var c in Roster.All)
                Assert.That(AiLevelTuning.For(AiLevel.Normal, c.Id).Values, Is.EqualTo(neutral), $"Normal / {c.Id}");
        }

        [Test]
        public void Level_tuning_only_touches_behaviour_levers()
        {
            // Aucun levier n'agit sur la réaction, les erreurs volontaires ni les dégâts : seule la liste de comportements est réglable.
            Assert.That(AiTweak.Names, Does.Not.Contain("ReactionMin"));
            Assert.That(AiTweak.Names, Does.Not.Contain("Mistake"));
            Assert.That(AiTweak.Names, Does.Not.Contain("Damage"));
            foreach (var c in Roster.Playable)
            {
                var baseEasy = AiLevelSettings.For(AiLevel.Easy);
                var easy = AiLevelSettings.For(AiLevel.Easy, c);
                Assert.That(easy.ReactionMin, Is.EqualTo(baseEasy.ReactionMin));
                Assert.That(easy.ReactionMax, Is.EqualTo(baseEasy.ReactionMax));
                Assert.That(easy.Mistake, Is.EqualTo(baseEasy.Mistake));
                var baseHard = AiLevelSettings.For(AiLevel.Hard);
                var hard = AiLevelSettings.For(AiLevel.Hard, c);
                Assert.That(hard.ReactionMin, Is.EqualTo(baseHard.ReactionMin));
                Assert.That(hard.ReactionMax, Is.EqualTo(baseHard.ReactionMax));
                Assert.That(hard.Mistake, Is.EqualTo(baseHard.Mistake));
            }
        }
    }
}
