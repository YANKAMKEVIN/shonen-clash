using NUnit.Framework;
using ShonenClash.Core;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class TechniqueTests
    {
        static readonly FighterIntent T1 = new FighterIntent { Technique1Pressed = true };

        [Test]
        public void Technique_needs_enough_energy_and_consumes_its_cost()
        {
            var f = Fighter(0f, 0f);
            f.SetTechnique(0, Projectile(cost: 25f));
            f.SetEnergy(10f);
            f.Tick(T1, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
            Assert.That(f.View.TechniqueReady(0), Is.False);

            Advance(f, FighterIntent.None, 0.5f); // l'appui mémorisé a expiré
            f.SetEnergy(50f);
            Assert.That(f.View.TechniqueReady(0), Is.True);
            f.Tick(T1, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Technique));
            Assert.That(f.ActiveTechniqueSlot, Is.EqualTo(0));
            Assert.That(f.Energy, Is.EqualTo(25f).Within(0.1f));
            Assert.That(f.TechniquesUsed, Is.EqualTo(1));
        }

        [Test]
        public void Empty_slot_does_nothing_and_slots_are_replaceable()
        {
            var f = Fighter(0f, 0f);
            f.SetEnergy(100f);
            f.Tick(new FighterIntent { Technique3Pressed = true }, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
            Advance(f, FighterIntent.None, 0.5f);
            f.SetTechnique(2, Zone());
            f.Tick(new FighterIntent { Technique3Pressed = true }, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Technique));
            Assert.That(f.ActiveTechnique.Id, Is.EqualTo("test_zone"));
        }

        [Test]
        public void Technique_cost_factor_reduces_cost()
        {
            var f = Fighter(0f, 0f, new FighterStats { TechniqueCostFactor = 0.8f });
            f.SetTechnique(0, Projectile(cost: 25f));
            f.SetEnergy(50f);
            f.Tick(T1, Forward, Dt);
            Assert.That(f.Energy, Is.EqualTo(30f).Within(0.1f));
        }

        [Test]
        public void Technique_cancels_light_attack_recovery()
        {
            var f = Fighter(0f, 0f);
            f.SetTechnique(0, Projectile());
            f.SetEnergy(100f);
            f.Tick(new FighterIntent { AttackPressed = true }, Forward, Dt);
            while (f.Phase != AttackPhase.Recovery) f.Tick(FighterIntent.None, Forward, Dt);
            f.Tick(T1, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Technique));
        }

        [Test]
        public void Projectile_spawns_travels_and_hits()
        {
            var a = Fighter(0f, -5f);
            var b = Fighter(0f, 5f);
            var def = Projectile();
            a.SetTechnique(0, def);
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            var events = Run(m, T1, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 0.25f, events);
            Assert.That(Count(events, MatchEventType.ProjectileSpawned), Is.EqualTo(1));
            Assert.That(m.Projectiles.Count, Is.EqualTo(1));
            var p = m.Projectiles[0];
            Assert.That(p.Owner, Is.EqualTo(0));
            Assert.That(p.Position.Z, Is.GreaterThan(-5f));
            float z0 = p.Position.Z;
            m.Tick(FighterIntent.None, FighterIntent.None, Dt);
            Assert.That(p.Position.Z - z0, Is.EqualTo(def.Speed * Dt).Within(1e-3f));

            Run(m, FighterIntent.None, FighterIntent.None, 1f, events);
            var destroyed = First(events, MatchEventType.ProjectileDestroyed);
            Assert.That(destroyed.Reason, Is.EqualTo(ProjectileEndReason.HitFighter));
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp - def.Damage).Within(1e-3f));
            Assert.That(Count(events, MatchEventType.Hit), Is.EqualTo(1));
            Assert.That(m.Projectiles.Count, Is.EqualTo(0));
        }

        [Test]
        public void Projectile_is_blocked_by_guard_with_chip_damage()
        {
            var a = Fighter(0f, -5f);
            var b = Fighter(0f, 5f);
            var def = Projectile();
            a.SetTechnique(0, def);
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            var guard = new FighterIntent { GuardHeld = true };
            var events = Run(m, T1, guard, Dt);
            Run(m, FighterIntent.None, guard, 1.5f, events);
            Assert.That(First(events, MatchEventType.ProjectileDestroyed).Reason, Is.EqualTo(ProjectileEndReason.Blocked));
            Assert.That(Count(events, MatchEventType.Blocked), Is.EqualTo(1));
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp - def.Damage * b.Stats.GuardDamageFactor).Within(1e-3f));
            Assert.That(a.State, Is.Not.EqualTo(FighterState.Hitstun), "pas de recul du tireur, même loin");
        }

        [Test]
        public void Projectile_is_destroyed_at_max_range()
        {
            var a = Fighter(0f, -5f);
            var b = Fighter(0f, 5f);
            a.SetTechnique(0, Projectile(range: 4f));
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            var events = Run(m, T1, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 1.5f, events);
            Assert.That(First(events, MatchEventType.ProjectileDestroyed).Reason, Is.EqualTo(ProjectileEndReason.OutOfRange));
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp));
        }

        [Test]
        public void Projectile_that_misses_is_destroyed_at_arena_edge()
        {
            var a = Fighter(0f, -5f);
            var b = Fighter(0f, 5f);
            a.SetTechnique(0, Projectile(range: 40f));
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            Assert.That(m.ArenaHalfSize, Is.EqualTo(12f));
            var strafe = new FighterIntent { MoveX = 1f };
            var events = Run(m, T1, strafe, Dt);
            Run(m, FighterIntent.None, strafe, 2.5f, events);
            var destroyed = First(events, MatchEventType.ProjectileDestroyed);
            Assert.That(destroyed.Reason, Is.EqualTo(ProjectileEndReason.OutOfArena));
            Assert.That(System.Math.Max(System.Math.Abs(destroyed.Position.X), System.Math.Abs(destroyed.Position.Z)), Is.GreaterThan(12f));
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp), "le latéral esquive le tir");
        }

        [Test]
        public void Opposing_projectiles_clash_and_cancel()
        {
            var a = Fighter(0f, -5f);
            var b = Fighter(0f, 5f);
            a.SetTechnique(0, Projectile());
            a.SetEnergy(100f);
            b.SetTechnique(0, Projectile());
            b.SetEnergy(100f);
            var m = Fighting(a, b);
            var events = Run(m, T1, T1, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 1.5f, events);
            Assert.That(Count(events, MatchEventType.ProjectileSpawned), Is.EqualTo(2));
            Assert.That(Count(events, MatchEventType.ProjectileDestroyed), Is.EqualTo(2));
            foreach (var e in events)
                if (e.Type == MatchEventType.ProjectileDestroyed) Assert.That(e.Reason, Is.EqualTo(ProjectileEndReason.Clashed));
            Assert.That(a.Hp, Is.EqualTo(a.Stats.MaxHp));
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp));
        }

        [Test]
        public void Zone_hits_inside_radius_only_after_its_delay()
        {
            var a = Fighter(0f, 0f);
            var b = Fighter(0f, 2.5f);
            var def = Zone(radius: 3.2f, delay: 0.35f);
            a.SetTechnique(0, def);
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            var events = Run(m, T1, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 0.25f, events);
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp), "rien avant la fin du délai");
            Run(m, FighterIntent.None, FighterIntent.None, 0.2f, events);
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp - def.Damage).Within(1e-3f));
            var zone = First(events, MatchEventType.ZoneTriggered);
            Assert.That(zone.Amount, Is.EqualTo(def.Range));
        }

        [Test]
        public void Zone_misses_outside_radius()
        {
            var a = Fighter(0f, 0f);
            var b = Fighter(0f, 5f);
            a.SetTechnique(0, Zone(radius: 3.2f));
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            var events = Run(m, T1, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 1f, events);
            Assert.That(Count(events, MatchEventType.ZoneTriggered), Is.EqualTo(1));
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp));
        }

        [Test]
        public void Rush_closes_distance_then_strikes()
        {
            var a = Fighter(0f, -4f);
            var b = Fighter(0f, 4f);
            var def = Rush(range: 9f);
            a.SetTechnique(0, def);
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            var events = Run(m, T1, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 0.6f, events);
            Assert.That(Count(events, MatchEventType.RushStarted), Is.EqualTo(1));
            Assert.That(a.Position.Z, Is.GreaterThan(1f), "la ruée a avancé");
            Assert.That(b.Hp, Is.LessThan(b.Stats.MaxHp));
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp - def.Damage).Within(1e-3f));
        }

        [Test]
        public void Teleport_rush_moves_instantly_and_flags_the_teleport()
        {
            var a = Fighter(0f, -3.5f);
            var b = Fighter(0f, 3.5f);
            a.SetTechnique(0, Rush(range: 9f, teleport: true));
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            m.Tick(T1, FighterIntent.None, Dt);
            Assert.That(a.TeleportedThisTick, Is.True);
            Assert.That(a.Position.Z, Is.EqualTo(3.5f - a.Stats.AttackReach * 0.6f).Within(0.05f));
            m.Tick(FighterIntent.None, FighterIntent.None, Dt);
            Assert.That(a.TeleportedThisTick, Is.False, "le drapeau ne vaut que pour un tick");
            Run(m, FighterIntent.None, FighterIntent.None, 0.6f);
            Assert.That(b.Hp, Is.LessThan(b.Stats.MaxHp));
        }

        [Test]
        public void Rush_out_of_range_misses()
        {
            var a = Fighter(0f, -10f);
            var b = Fighter(0f, 10f);
            a.SetTechnique(0, Rush(range: 5f));
            a.SetEnergy(100f);
            var m = Fighting(a, b);
            Run(m, T1, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 1f);
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp));
            Assert.That(a.Position.Z, Is.LessThan(-4.5f), "la ruée est bornée par sa portée");
        }
    }
}
