using NUnit.Framework;
using ShonenClash.Core;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class SubstitutionAndComboTests
    {
        static readonly FighterIntent Sub = new FighterIntent { SubstitutePressed = true };

        [Test]
        public void Substitution_in_hitstun_teleports_behind_the_attacker_with_invulnerability()
        {
            var a = Fighter(0f, 0f);
            var b = Fighter(0f, 2f);
            var m = Fighting(a, b);
            b.SetEnergy(50f);
            CombatResolver.Deliver(a, b, new HitInfo { Damage = 30f, Knockback = 0f }, Forward, true, null);
            Assert.That(b.State, Is.EqualTo(FighterState.Hitstun));
            float energy = b.Energy;

            var events = Run(m, FighterIntent.None, Sub, Dt);
            Assert.That(b.State, Is.EqualTo(FighterState.Substitute));
            Assert.That(b.TeleportedThisTick, Is.True);
            Assert.That(b.Position.Z, Is.LessThan(a.Position.Z), "derrière l'attaquant");
            Assert.That(Planar.Distance(a.Position, b.Position), Is.EqualTo(b.Stats.SubstituteBehindDistance).Within(0.05f));
            Assert.That(b.Energy, Is.EqualTo(energy - b.Stats.SubstituteEnergyCost).Within(0.01f));
            Assert.That(b.IsInvulnerable, Is.True);
            Assert.That(b.ReceiveHit(50f, Forward, 0f), Is.EqualTo(HitOutcome.Miss));
            Assert.That(Count(events, MatchEventType.Substitution), Is.EqualTo(1));

            Run(m, FighterIntent.None, FighterIntent.None, b.Stats.SubstituteInvulnerableSeconds + Dt);
            Assert.That(b.State, Is.EqualTo(FighterState.Neutral));
            Assert.That(b.IsInvulnerable, Is.False);
            Assert.That(b.Facing.Z, Is.GreaterThan(0.9f), "regarde de nouveau l'adversaire");
        }

        [Test]
        public void Substitution_needs_energy_and_a_hitstun()
        {
            var a = Fighter(0f, 0f);
            var b = Fighter(0f, 2f);
            var m = Fighting(a, b);
            b.SetEnergy(10f);
            CombatResolver.Deliver(a, b, new HitInfo { Damage = 30f }, Forward, true, null);
            m.Tick(FighterIntent.None, Sub, Dt);
            Assert.That(b.State, Is.EqualTo(FighterState.Hitstun), "pas assez d'énergie");

            Run(m, FighterIntent.None, FighterIntent.None, 1f);
            b.SetEnergy(100f);
            m.Tick(FighterIntent.None, Sub, Dt);
            Assert.That(b.State, Is.EqualTo(FighterState.Neutral), "hors hitstun, rien");
            Assert.That(b.Energy, Is.GreaterThan(99f));
        }

        [Test]
        public void Technique_archetype_substitutes_for_less_energy()
        {
            var tech = Roster.StatsFor(Archetype.Technique);
            var poly = Roster.StatsFor(Archetype.Polyvalent);
            Assert.That(tech.SubstituteEnergyCost, Is.LessThan(poly.SubstituteEnergyCost));
        }

        [Test]
        public void Combo_damage_decreases_with_each_hit()
        {
            var d = Fighter(0f, 0f);
            float[] expected = { 100f, 93f, 86f, 79f };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.That(d.ReceiveHit(new HitInfo { Damage = 100f }, Forward), Is.EqualTo(HitOutcome.Hit));
                Assert.That(d.LastHitDamage, Is.EqualTo(expected[i]).Within(1e-3f));
                Assert.That(d.LastHitComboIndex, Is.EqualTo(i + 1));
            }
            Assert.That(d.ComboScale(50), Is.EqualTo(d.Stats.ComboMinScale));
        }

        [Test]
        public void Combo_is_cut_by_a_forced_knockdown_at_the_threshold()
        {
            var d = Fighter(0f, 0f, new FighterStats { MaxHp = 100000f });
            for (int i = 1; i < d.Stats.ComboCutoffHits; i++)
            {
                d.ReceiveHit(new HitInfo { Damage = 10f }, Forward);
                Assert.That(d.State, Is.EqualTo(FighterState.Hitstun));
            }
            d.ReceiveHit(new HitInfo { Damage = 10f }, Forward);
            Assert.That(d.State, Is.EqualTo(FighterState.Knockdown), "coupure anti-boucle");
            Assert.That(d.ComboHitsTaken, Is.EqualTo(0));
            Assert.That(d.ReceiveHit(new HitInfo { Damage = 10f }, Forward), Is.EqualTo(HitOutcome.Miss));
        }

        [Test]
        public void Light_chain_on_passive_opponent_counts_as_one_combo_with_a_rank()
        {
            var a = Fighter(0f, 0f);
            var b = Fighter(0f, 1.6f);
            var m = Fighting(a, b);
            var tap = new FighterIntent { AttackPressed = true };
            var events = new System.Collections.Generic.List<MatchEvent>();
            for (int i = 0; i < Ticks(2f); i++)
            {
                bool press = i % 9 == 0 && i < Ticks(0.8f);
                m.Tick(press ? tap : FighterIntent.None, FighterIntent.None, Dt);
                events.AddRange(m.Events);
                if (i == Ticks(0.6f)) Assert.That(a.ComboCount, Is.GreaterThanOrEqualTo(2), "combo en cours visible");
            }
            Assert.That(a.ComboCount, Is.EqualTo(0), "le combo se clôt quand la victime récupère");
            Assert.That(a.LastComboHits, Is.EqualTo(3));
            Assert.That(a.BestComboHits, Is.EqualTo(3));
            Assert.That(a.LastComboRank, Is.EqualTo(ComboRanks.Evaluate(3, a.LastComboDamage)));
            Assert.That(a.LastComboRank, Is.GreaterThanOrEqualTo(ComboRank.D));
            var ended = First(events, MatchEventType.ComboEnded);
            Assert.That(ended.Hits, Is.EqualTo(3));
            Assert.That(ended.Fighter, Is.EqualTo(0));
            float raw = a.Stats.LightChain[0].Damage + a.Stats.LightChain[1].Damage + a.Stats.LightChain[2].Damage;
            Assert.That(a.LastComboDamage, Is.LessThan(raw), "dégressivité appliquée");
        }

        [Test]
        public void Combo_rank_thresholds_go_from_D_to_S()
        {
            Assert.That(ComboRanks.Evaluate(1, 500f), Is.EqualTo(ComboRank.None));
            Assert.That(ComboRanks.Evaluate(2, 50f), Is.EqualTo(ComboRank.D));
            Assert.That(ComboRanks.Evaluate(3, 100f), Is.EqualTo(ComboRank.C));
            Assert.That(ComboRanks.Evaluate(5, 250f), Is.EqualTo(ComboRank.B));
            Assert.That(ComboRanks.Evaluate(6, 300f), Is.EqualTo(ComboRank.A));
            Assert.That(ComboRanks.Evaluate(6, 550f), Is.EqualTo(ComboRank.S));
        }
    }
}
