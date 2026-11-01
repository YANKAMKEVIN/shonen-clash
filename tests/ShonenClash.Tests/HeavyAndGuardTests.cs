using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class HeavyAndGuardTests
    {
        static readonly FighterIntent Guard = new FighterIntent { GuardHeld = true };

        [Test]
        public void Holding_attack_triggers_heavy_after_the_light_strike()
        {
            var f = Fighter(0f, 0f);
            var states = new List<FighterState>();
            int windows = 0;
            f.Tick(new FighterIntent { AttackPressed = true, AttackHeld = true }, Forward, Dt);
            states.Add(f.State);
            for (int i = 0; i < Ticks(1.2f); i++)
            {
                f.Tick(new FighterIntent { AttackHeld = true }, Forward, Dt);
                if (f.HitWindowOpened) windows++;
                if (states[states.Count - 1] != f.State) states.Add(f.State);
            }
            Assert.That(states, Is.EqualTo(new[] { FighterState.Attack, FighterState.HeavyAttack, FighterState.Neutral }));
            Assert.That(windows, Is.EqualTo(2), "un coup léger puis le coup lourd");
        }

        [Test]
        public void Heavy_triggers_from_neutral_when_held_without_prior_light()
        {
            var f = Fighter(0f, 0f);
            // Maintien sans front montant (appui commencé pendant un hitstun oublié, par exemple).
            Advance(f, new FighterIntent { AttackHeld = true }, 0.25f + Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.HeavyAttack));
            Assert.That(f.Phase, Is.EqualTo(AttackPhase.Startup));
        }

        [Test]
        public void Short_tap_never_triggers_heavy()
        {
            var f = Fighter(0f, 0f);
            f.Tick(new FighterIntent { AttackPressed = true, AttackHeld = true }, Forward, Dt);
            Advance(f, new FighterIntent { AttackHeld = true }, 0.1f);
            for (int i = 0; i < Ticks(1f); i++)
            {
                f.Tick(FighterIntent.None, Forward, Dt);
                Assert.That(f.State, Is.Not.EqualTo(FighterState.HeavyAttack));
            }
        }

        [Test]
        public void Heavy_hit_knocks_down_with_invulnerability_then_gets_up_after_delay()
        {
            var d = Fighter(0f, 0f);
            var outcome = d.ReceiveHit(HitInfo.FromStep(d.Stats.HeavyAttack), Forward);
            Assert.That(outcome, Is.EqualTo(HitOutcome.Hit));
            Assert.That(d.State, Is.EqualTo(FighterState.Knockdown));
            Assert.That(d.ReceiveHit(50f, Forward, 1f), Is.EqualTo(HitOutcome.Miss), "pas de coup au sol");
            Advance(d, FighterIntent.None, d.Stats.KnockdownSeconds - 0.1f);
            Assert.That(d.State, Is.EqualTo(FighterState.Knockdown));
            Advance(d, FighterIntent.None, 0.1f + Dt);
            Assert.That(d.State, Is.EqualTo(FighterState.Neutral));
            Assert.That(d.IsInvulnerable, Is.True, "brève invulnérabilité à la relevée");
            Advance(d, FighterIntent.None, d.Stats.GetUpInvulnerableSeconds + Dt);
            Assert.That(d.IsInvulnerable, Is.False);
        }

        [Test]
        public void Quick_rise_with_dash_costs_energy_and_shortens_knockdown()
        {
            var d = Fighter(0f, 0f);
            d.SetEnergy(50f);
            d.ReceiveHit(HitInfo.FromStep(d.Stats.HeavyAttack), Forward);
            float energyAfterHit = d.Energy;
            Advance(d, FighterIntent.None, d.Stats.QuickRiseMinSeconds + Dt);
            d.Tick(new FighterIntent { DashPressed = true }, Forward, Dt);
            Assert.That(d.State, Is.EqualTo(FighterState.Neutral));
            Assert.That(d.Energy, Is.EqualTo(energyAfterHit - d.Stats.QuickRiseEnergyCost).Within(1e-3f));
        }

        [Test]
        public void Heavy_partially_pierces_guard_and_fills_the_guard_gauge()
        {
            var f = Fighter(0f, 0f);
            Advance(f, Guard, 0.3f);
            AttackStep heavy = f.Stats.HeavyAttack;
            var outcome = f.ReceiveHit(HitInfo.FromStep(heavy), -Forward);
            Assert.That(outcome, Is.EqualTo(HitOutcome.Blocked));
            float factor = f.Stats.GuardDamageFactor + (1f - f.Stats.GuardDamageFactor) * heavy.GuardPierce;
            Assert.That(f.Hp, Is.EqualTo(f.Stats.MaxHp - heavy.Damage * factor).Within(1e-3f));
            Assert.That(f.Hp, Is.LessThan(f.Stats.MaxHp - heavy.Damage * f.Stats.GuardDamageFactor), "plus de dégâts qu'un coup bloqué normal");
            Assert.That(f.GuardGauge, Is.EqualTo((heavy.Damage + heavy.GuardFill) * f.Stats.GuardFillPerDamage).Within(1e-3f));
            Assert.That(f.State, Is.EqualTo(FighterState.Guard), "le coup lourd ne projette pas à travers la garde");
        }

        [Test]
        public void Full_guard_gauge_breaks_guard_and_stuns_for_one_and_a_half_seconds()
        {
            var f = Fighter(0f, 0f);
            Advance(f, Guard, 0.3f);
            Assert.That(f.ReceiveHit(100f, -Forward, 1f), Is.EqualTo(HitOutcome.Blocked));
            Assert.That(f.ReceiveHit(100f, -Forward, 1f), Is.EqualTo(HitOutcome.GuardBroken));
            Assert.That(f.State, Is.EqualTo(FighterState.GuardBroken));
            Assert.That(f.GuardBreaksSuffered, Is.EqualTo(1));
            Advance(f, Guard, f.Stats.GuardBreakStunSeconds - 0.05f);
            Assert.That(f.State, Is.EqualTo(FighterState.GuardBroken), "la garde maintenue ne sort pas de l'étourdissement");
            Assert.That(f.ReceiveHit(50f, -Forward, 1f), Is.EqualTo(HitOutcome.Hit), "étourdi = vulnérable");
        }

        [Test]
        public void Guard_broken_stun_ends_after_its_duration()
        {
            var f = Fighter(0f, 0f);
            Advance(f, Guard, 0.3f);
            f.ReceiveHit(100f, -Forward, 0f);
            f.ReceiveHit(100f, -Forward, 0f);
            Advance(f, FighterIntent.None, f.Stats.GuardBreakStunSeconds + 2 * Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
        }

        [Test]
        public void Guard_gauge_regenerates_only_outside_guard()
        {
            var f = Fighter(0f, 0f);
            Advance(f, Guard, 0.3f);
            f.ReceiveHit(100f, -Forward, 0f);
            float afterBlock = f.GuardGauge;
            Assert.That(afterBlock, Is.EqualTo(60f).Within(1e-3f));
            Advance(f, Guard, 1f);
            Assert.That(f.GuardGauge, Is.EqualTo(afterBlock).Within(1e-3f), "pas de régénération en bloquant");
            Advance(f, FighterIntent.None, 1f);
            Assert.That(f.GuardGauge, Is.EqualTo(afterBlock - f.Stats.GuardGaugeRegenPerSecond).Within(0.5f));
        }

        [Test]
        public void Perfect_guard_negates_damage_and_gives_energy()
        {
            var f = Fighter(0f, 0f);
            f.Tick(Guard, Forward, Dt); // front montant de la garde
            float energy = f.Energy;
            var outcome = f.ReceiveHit(100f, -Forward, 3f);
            Assert.That(outcome, Is.EqualTo(HitOutcome.PerfectGuard));
            Assert.That(f.Hp, Is.EqualTo(f.Stats.MaxHp));
            Assert.That(f.GuardGauge, Is.EqualTo(0f));
            Assert.That(f.Energy, Is.EqualTo(energy + f.Stats.EnergyOnPerfectGuard).Within(1e-3f));
            Assert.That(f.PerfectGuards, Is.EqualTo(1));
        }

        [Test]
        public void Perfect_guard_window_expires_after_about_120_ms()
        {
            var f = Fighter(0f, 0f);
            f.Tick(Guard, Forward, Dt);
            Advance(f, Guard, 0.1f); // 6 ticks après l'appui : encore dans la fenêtre
            Assert.That(f.ReceiveHit(10f, -Forward, 0f), Is.EqualTo(HitOutcome.PerfectGuard));

            var g = Fighter(0f, 0f);
            g.Tick(Guard, Forward, Dt);
            Advance(g, Guard, 0.15f);
            Assert.That(g.ReceiveHit(10f, -Forward, 0f), Is.EqualTo(HitOutcome.Blocked));
        }

        [Test]
        public void Perfect_guard_pushes_back_and_staggers_the_melee_attacker()
        {
            var a = Fighter(0f, 0f);
            var d = Fighter(0f, 1.5f);
            d.Tick(Guard, -Forward, Dt);
            var outcome = CombatResolver.Deliver(a, d, new HitInfo { Damage = 50f, Knockback = 3f }, Forward, true, null);
            Assert.That(outcome, Is.EqualTo(HitOutcome.PerfectGuard));
            Assert.That(a.State, Is.EqualTo(FighterState.Hitstun));
            a.Tick(FighterIntent.None, Forward, Dt);
            Assert.That(a.Velocity.Z, Is.LessThan(-1f), "l'attaquant recule");
            Assert.That(a.HitsLanded, Is.EqualTo(0));
        }
    }
}
