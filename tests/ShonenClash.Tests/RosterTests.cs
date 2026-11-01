using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class RosterTests
    {
        [Test]
        public void Roster_has_the_nine_playable_ids_and_two_bosses()
        {
            var ids = new List<string>();
            foreach (var c in Roster.Playable) ids.Add(c.Id);
            Assert.That(ids, Is.EqualTo(new[] { "kevin", "goku", "vegeta", "naruto", "gaara", "ichigo", "byakuya", "luffy", "zoro" }));
            Assert.That(Roster.Bosses.Count, Is.EqualTo(2));
            Assert.That(Roster.Get("gardien_noyau").IsBoss, Is.True);
            Assert.That(Roster.Get("ombre_noyau").IsBoss, Is.True);
            Assert.That(Roster.All.Count, Is.EqualTo(11));
            Assert.That(Roster.TryGet("inconnu", out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => Roster.Get("inconnu"));
        }

        [Test]
        public void Every_character_is_valid_with_unique_ids_and_positive_costs()
        {
            var charIds = new HashSet<string>();
            var techIds = new HashSet<string>();
            foreach (var c in Roster.All)
            {
                Assert.That(charIds.Add(c.Id), Is.True, $"id en double : {c.Id}");
                var errors = c.Validate();
                Assert.That(errors, Is.Empty, string.Join(" ; ", errors));
                foreach (var t in new[] { c.Technique1, c.Technique2, c.Ultimate })
                {
                    Assert.That(techIds.Add(t.Id), Is.True, $"technique en double : {t.Id}");
                    Assert.That(Roster.FindTechnique(t.Id), Is.SameAs(t));
                    if (!t.IsUltimate) Assert.That(t.EnergyCost, Is.GreaterThan(0f).And.LessThanOrEqualTo(c.Stats.EnergyMax));
                    Assert.That(t.Damage, Is.LessThan(c.Stats.MaxHp));
                }
                Assert.That(c.Technique3, Is.Null, "3e emplacement vide au départ");
                Assert.That(c.Ultimate.Id, Is.EqualTo(c.Id + "_ulti"));
                if (c.Id != Roster.Kevin)
                {
                    Assert.That(c.Technique1.Id, Is.EqualTo(c.Id + "_t1"));
                    Assert.That(c.Technique2.Id, Is.EqualTo(c.Id + "_t2"));
                }
            }
            Assert.That(Roster.Techniques.Count, Is.EqualTo(techIds.Count));
        }

        [Test]
        public void Hero_kevin_starts_with_core_shot_and_core_strike()
        {
            var k = Roster.Get(Roster.Kevin);
            Assert.That(k.DisplayName, Is.EqualTo("Kevin Hoshino"));
            Assert.That(k.Universe, Is.EqualTo(Universe.Original));
            Assert.That(k.Technique1.Id, Is.EqualTo("noyau_tir"));
            Assert.That(k.Technique1.Kind, Is.EqualTo(TechniqueKind.Projectile));
            Assert.That(k.Technique2.Id, Is.EqualTo("noyau_frappe"));
            Assert.That(k.Technique2.Kind, Is.EqualTo(TechniqueKind.Rush));
            Assert.That(k.Ultimate.Id, Is.EqualTo("kevin_ulti"));
        }

        [Test]
        public void Universes_and_archetypes_match_the_gdd()
        {
            Assert.That(Roster.Get("goku").Archetype, Is.EqualTo(Archetype.Rapide));
            Assert.That(Roster.Get("ichigo").Archetype, Is.EqualTo(Archetype.Rapide));
            Assert.That(Roster.Get("vegeta").Archetype, Is.EqualTo(Archetype.Lourd));
            Assert.That(Roster.Get("luffy").Archetype, Is.EqualTo(Archetype.Lourd));
            Assert.That(Roster.Get("gaara").Archetype, Is.EqualTo(Archetype.Zoneur));
            Assert.That(Roster.Get("byakuya").Archetype, Is.EqualTo(Archetype.Zoneur));
            Assert.That(Roster.Get("naruto").Archetype, Is.EqualTo(Archetype.Technique));
            Assert.That(Roster.Get("zoro").Archetype, Is.EqualTo(Archetype.Technique));
            Assert.That(Roster.Get("luffy").Universe, Is.EqualTo(Universe.OnePiece));
            Assert.That(Roster.Get("byakuya").Universe, Is.EqualTo(Universe.Bleach));
            Assert.That(Roster.Get("gaara").Universe, Is.EqualTo(Universe.Naruto));
            Assert.That(Roster.Get("vegeta").Universe, Is.EqualTo(Universe.DragonBall));
        }

        [Test]
        public void Archetypes_have_distinct_balance()
        {
            var rapide = Roster.StatsFor(Archetype.Rapide);
            var lourd = Roster.StatsFor(Archetype.Lourd);
            var zoneur = Roster.StatsFor(Archetype.Zoneur);
            var tech = Roster.StatsFor(Archetype.Technique);
            var poly = Roster.StatsFor(Archetype.Polyvalent);
            Assert.That(rapide.MoveSpeed, Is.GreaterThan(poly.MoveSpeed));
            Assert.That(rapide.DashStaminaCost, Is.LessThan(lourd.DashStaminaCost));
            Assert.That(lourd.MaxHp, Is.GreaterThan(poly.MaxHp));
            Assert.That(lourd.LightChain[0].Damage, Is.GreaterThan(poly.LightChain[0].Damage));
            Assert.That(lourd.GuardFillPerDamage, Is.LessThan(poly.GuardFillPerDamage), "garde solide");
            Assert.That(zoneur.LightChain[0].Damage, Is.LessThan(poly.LightChain[0].Damage), "corps à corps faible");
            Assert.That(zoneur.EnergyRegenPerSecond, Is.GreaterThan(poly.EnergyRegenPerSecond));
            Assert.That(tech.TechniqueCostFactor, Is.LessThan(1f));
            Assert.That(tech.SubstituteEnergyCost, Is.LessThan(poly.SubstituteEnergyCost));
        }

        [Test]
        public void Bosses_have_two_phases_and_reach_phase_two_under_half_hp()
        {
            var data = Roster.Get(Roster.GardienNoyau);
            Assert.That(data.BossPhases, Is.EqualTo(2));
            Assert.That(data.PhaseTwoHpRatio, Is.EqualTo(0.5f));
            var boss = data.CreateFighter(new Planar(0f, 3f));
            var hero = Roster.Get(Roster.Kevin).CreateFighter(new Planar(0f, -3f));
            var m = Fighting(hero, boss);
            boss.ReceiveHit(new HitInfo { Damage = boss.Stats.MaxHp * 0.45f }, new Planar(0f, 1f));
            Assert.That(boss.PhaseTwoReached, Is.False);
            boss.ReceiveHit(new HitInfo { Damage = boss.Stats.MaxHp * 0.1f }, new Planar(0f, 1f));
            Assert.That(boss.PhaseTwoReached, Is.True);
            Assert.That(boss.View.PhaseTwoReached, Is.True);
            Assert.That(m.Events, Is.Not.Null);

            var goku = Roster.Get(Roster.Goku).CreateFighter(Planar.Zero);
            goku.SetHp(10f);
            Assert.That(goku.PhaseTwoReached, Is.False, "un perso normal n'a pas de phase 2");
        }

        [Test]
        public void CreateFighter_clones_stats_and_equips_replaceable_techniques()
        {
            var data = Roster.Get(Roster.Kevin);
            var f = data.CreateFighter(Planar.Zero);
            Assert.That(f.CharacterId, Is.EqualTo("kevin"));
            Assert.That(f.Name, Is.EqualTo("Kevin Hoshino"));
            Assert.That(f.Stats, Is.Not.SameAs(data.Stats));
            Assert.That(f.Stats.LightChain, Is.Not.SameAs(data.Stats.LightChain));
            f.Stats.MaxHp = 1f;
            Assert.That(data.Stats.MaxHp, Is.EqualTo(1000f), "la fiche partagée est intacte");
            Assert.That(f.Equipped.Length, Is.EqualTo(3));
            Assert.That(f.Equipped[0].Id, Is.EqualTo("noyau_tir"));
            Assert.That(f.Equipped[2], Is.Null);
            f.SetTechnique(2, Roster.FindTechnique("goku_t1"));
            Assert.That(f.Equipped[2].Id, Is.EqualTo("goku_t1"));
            Assert.That(f.Ultimate.Id, Is.EqualTo("kevin_ulti"));
        }

        static MatchModel RunRosterMatch(string idA, string idB, AiLevel la, AiLevel lb, int seed, float maxSeconds = 200f)
        {
            var m = new MatchModel(Roster.Get(idA).CreateFighter(new Planar(0f, -3f)), Roster.Get(idB).CreateFighter(new Planar(0f, 3f)));
            var aiA = new SimpleAi(la, seed);
            var aiB = new SimpleAi(lb, seed + 1);
            float t = 0f;
            while (m.Phase != MatchPhase.Finished && t < maxSeconds)
            {
                var ia = aiA.Sample(m.A.View, m.B.View, Dt);
                var ib = aiB.Sample(m.B.View, m.A.View, Dt);
                m.Tick(ia, ib, Dt);
                t += Dt;
            }
            return m;
        }

        [Test]
        public void Roster_ai_matches_finish_use_techniques_and_are_deterministic()
        {
            var m1 = RunRosterMatch("goku", "vegeta", AiLevel.Normal, AiLevel.Normal, 5);
            var m2 = RunRosterMatch("goku", "vegeta", AiLevel.Normal, AiLevel.Normal, 5);
            Assert.That(m1.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m1.A.TechniquesUsed + m1.B.TechniquesUsed, Is.GreaterThan(0));
            Assert.That(m2.A.Hp, Is.EqualTo(m1.A.Hp));
            Assert.That(m2.B.Hp, Is.EqualTo(m1.B.Hp));
            Assert.That(m2.Elapsed, Is.EqualTo(m1.Elapsed));
        }

        [Test]
        public void Every_playable_character_fights_a_full_round_without_errors()
        {
            int techniques = 0, ultimates = 0;
            for (int i = 0; i < Roster.Playable.Count; i++)
            {
                string a = Roster.Playable[i].Id, b = Roster.Playable[(i + 4) % Roster.Playable.Count].Id;
                var m = RunRosterMatch(a, b, AiLevel.Hard, AiLevel.Normal, 31 + i);
                Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished), $"{a} contre {b}");
                techniques += m.A.TechniquesUsed + m.B.TechniquesUsed;
                ultimates += m.A.UltimatesLanded + m.B.UltimatesLanded;
            }
            Assert.That(techniques, Is.GreaterThan(9));
            TestContext.WriteLine($"techniques {techniques}, ultimes réussis {ultimates}");
        }
    }
}
