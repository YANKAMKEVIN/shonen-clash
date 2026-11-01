using NUnit.Framework;
using ShonenClash.Core;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class EnergyAndUltimateGaugeTests
    {
        static HitOutcome Hit(FighterModel a, FighterModel d, float damage) =>
            CombatResolver.Deliver(a, d, new HitInfo { Damage = damage }, Forward, true, null);

        [Test]
        public void Energy_starts_at_start_value_and_regenerates_slowly_at_rest()
        {
            var f = Fighter(0f, 0f);
            Assert.That(f.Energy, Is.EqualTo(f.Stats.EnergyStart));
            Advance(f, FighterIntent.None, 2f);
            Assert.That(f.Energy, Is.EqualTo(f.Stats.EnergyStart + 2f * f.Stats.EnergyRegenPerSecond).Within(0.05f));
        }

        [Test]
        public void No_energy_regen_while_attacking()
        {
            var f = Fighter(0f, 0f);
            float before = f.Energy;
            f.Tick(new FighterIntent { AttackPressed = true }, Forward, Dt);
            Advance(f, FighterIntent.None, 0.3f);
            Assert.That(f.State, Is.EqualTo(FighterState.Attack));
            Assert.That(f.Energy, Is.EqualTo(before).Within(0.05f));
        }

        [Test]
        public void Landing_and_taking_hits_gives_energy()
        {
            var a = Fighter(0f, 0f);
            var d = Fighter(0f, 1.5f);
            Assert.That(Hit(a, d, 100f), Is.EqualTo(HitOutcome.Hit));
            Assert.That(a.Energy, Is.EqualTo(a.Stats.EnergyStart + a.Stats.EnergyOnHitDealt).Within(1e-3f));
            Assert.That(d.Energy, Is.EqualTo(d.Stats.EnergyStart + d.Stats.EnergyOnHitTaken).Within(1e-3f));
        }

        [Test]
        public void Energy_is_capped_at_max()
        {
            var f = Fighter(0f, 0f);
            f.SetEnergy(99f);
            Advance(f, FighterIntent.None, 3f);
            Assert.That(f.Energy, Is.EqualTo(f.Stats.EnergyMax));
            f.SetEnergy(500f);
            Assert.That(f.Energy, Is.EqualTo(f.Stats.EnergyMax));
        }

        [Test]
        public void Ultimate_gauge_fills_from_damage_dealt_and_taken()
        {
            var a = Fighter(0f, 0f);
            var d = Fighter(0f, 1.5f);
            Hit(a, d, 100f);
            Assert.That(a.UltimateGauge, Is.EqualTo(100f * a.Stats.UltimatePerDamageDealt).Within(1e-4f));
            Assert.That(d.UltimateGauge, Is.EqualTo(100f * d.Stats.UltimatePerDamageTaken).Within(1e-4f));
        }

        [Test]
        public void Last_stand_boosts_ultimate_gain_by_25_percent_under_quarter_hp()
        {
            var a = Fighter(0f, 0f);
            var d = Fighter(0f, 1.5f);
            d.SetHp(200f); // 20 % des PV
            Hit(a, d, 100f);
            float expected = 100f * d.Stats.UltimatePerDamageTaken * 1.25f;
            Assert.That(d.UltimateGauge, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(a.UltimateGauge, Is.EqualTo(100f * a.Stats.UltimatePerDamageDealt).Within(1e-4f), "l'attaquant à PV pleins n'a pas de bonus");
        }

        [Test]
        public void Ultimate_gauge_caps_at_three_bars_and_ready_needs_an_equipped_ultimate()
        {
            var a = Fighter(0f, 0f);
            // Un défenseur neuf à chaque coup : pas de dégressivité ni de projection.
            for (int i = 0; i < 40; i++) Hit(a, Fighter(0f, 1.5f), 100f);
            Assert.That(a.UltimateGauge, Is.EqualTo(FighterModel.UltimateBarsMax));
            Assert.That(a.UltimateBars, Is.EqualTo(3));
            Assert.That(a.CanUseUltimate, Is.False, "aucun ultime équipé");
            a.Ultimate = UltimateRush();
            Assert.That(a.CanUseUltimate, Is.True);
            Assert.That(a.View.UltimateReady, Is.True);
        }
    }
}
