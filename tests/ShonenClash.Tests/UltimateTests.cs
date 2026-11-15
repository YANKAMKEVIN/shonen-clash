using NUnit.Framework;
using ShonenClash.Core;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class UltimateTests
    {
        static readonly FighterIntent Ult = new FighterIntent { UltimatePressed = true };

        static MatchModel Setup(TechniqueDef ult, float distance, out FighterModel a, out FighterModel b)
        {
            a = Fighter(0f, 0f);
            b = Fighter(0f, distance);
            a.Ultimate = ult;
            a.SetUltimateGauge(3f);
            return Fighting(a, b);
        }

        static void RunUntilCinematic(MatchModel m, FighterIntent ib, float maxSeconds = 2f)
        {
            for (int i = 0; i < Ticks(maxSeconds) && !m.CinematicActive; i++) m.Tick(FighterIntent.None, ib, Dt);
        }

        [Test]
        public void Ultimate_requires_a_full_gauge_and_empties_it()
        {
            var f = Fighter(0f, 0f);
            f.Ultimate = UltimateRush();
            f.SetUltimateGauge(2.9f);
            f.Tick(Ult, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
            Advance(f, FighterIntent.None, 0.5f);
            f.SetUltimateGauge(3f);
            f.Tick(Ult, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Ultimate));
            Assert.That(f.Phase, Is.EqualTo(AttackPhase.Startup));
            Assert.That(f.UltimateGauge, Is.EqualTo(0f));
        }

        [Test]
        public void Ultimate_hit_freezes_both_fighters_and_timer_then_applies_damage_at_the_end()
        {
            var def = UltimateRush(damage: 300f);
            var m = Setup(def, 2f, out var a, out var b);
            m.Tick(Ult, FighterIntent.None, Dt);
            Assert.That(m.Events.Count > 0 && m.Events[0].Type == MatchEventType.UltimateStarted, Is.True);
            RunUntilCinematic(m, FighterIntent.None);
            Assert.That(m.CinematicActive, Is.True);
            Assert.That(m.CinematicOwner, Is.EqualTo(0));
            Assert.That(m.CinematicVictim, Is.EqualTo(1));
            Assert.That(m.CinematicTechniqueId, Is.EqualTo(def.Id));
            Assert.That(a.State, Is.EqualTo(FighterState.Ultimate));
            Assert.That(a.InCinematic && b.InCinematic, Is.True);

            float timeLeft = m.TimeLeft;
            Planar bPos = b.Position;
            var events = Run(m, FighterIntent.None, new FighterIntent { MoveY = 1f, AttackPressed = true }, 3f);
            Assert.That(m.CinematicActive, Is.True);
            Assert.That(m.CinematicProgress, Is.GreaterThan(0.8f).And.LessThan(1f));
            Assert.That(m.TimeLeft, Is.EqualTo(timeLeft), "le timer est gelé");
            Assert.That(b.Position.Z, Is.EqualTo(bPos.Z).Within(1e-5f), "la victime est gelée");
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp), "dégâts appliqués à la fin seulement");

            Run(m, FighterIntent.None, FighterIntent.None, 0.6f, events);
            Assert.That(m.CinematicActive, Is.False);
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp - 300f).Within(1e-3f));
            Assert.That(b.State, Is.EqualTo(FighterState.Knockdown));
            Assert.That(a.UltimatesLanded, Is.EqualTo(1));
            Assert.That(a.UltimateGauge, Is.EqualTo(0f), "l'ultime ne recharge pas la jauge de son lanceur");
            Assert.That(First(events, MatchEventType.CinematicEnded).Amount, Is.EqualTo(300f).Within(1e-3f));
        }

        [Test]
        public void Ultimate_never_kills_a_fighter_at_full_hp()
        {
            var m = Setup(UltimateRush(damage: 5000f), 2f, out _, out var b);
            m.Tick(Ult, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 5f);
            Assert.That(b.IsAlive, Is.True);
            Assert.That(b.Hp, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void Ultimate_can_finish_a_damaged_fighter()
        {
            var m = Setup(UltimateRush(damage: 5000f), 2f, out _, out var b);
            b.SetHp(900f);
            m.Tick(Ult, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 5f);
            Assert.That(b.IsAlive, Is.False);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m.Winner, Is.EqualTo(0));
        }

        /// <summary>Nombre de ticks entre l'appui sur l'ultime (inclus) et le démarrage de la cinématique.</summary>
        static int TicksUntilCinematic(TechniqueDef def, float distance)
        {
            var dry = Setup(def, distance, out _, out _);
            dry.Tick(Ult, FighterIntent.None, Dt);
            int n = 1;
            while (!dry.CinematicActive && n < Ticks(3f)) { dry.Tick(FighterIntent.None, FighterIntent.None, Dt); n++; }
            Assert.That(dry.CinematicActive, Is.True, "scénario : l'ultime doit toucher");
            return n;
        }

        [Test]
        public void Ultimate_connecting_on_the_time_up_tick_deals_no_damage_once_the_round_is_decided()
        {
            var def = UltimateRush(damage: 5000f);
            int k = TicksUntilCinematic(def, 2f);

            // Le chrono atteint 0 exactement sur le tick où la cinématique démarre.
            var a = Fighter(0f, 0f);
            var b = Fighter(0f, 2f);
            a.Ultimate = def;
            a.SetUltimateGauge(3f);
            var m = Fighting(a, b, round: (k - 0.5f) * Dt);
            a.SetHp(500f);
            b.SetHp(900f); // B mène aux PV : il gagne au temps.

            var events = Run(m, Ult, FighterIntent.None, Dt);
            for (int i = 1; i < k; i++) { m.Tick(FighterIntent.None, FighterIntent.None, Dt); events.AddRange(m.Events); }
            Assert.That(m.TimeLeft, Is.EqualTo(0f), "scénario : chrono écoulé sur ce tick");
            Assert.That(Count(events, MatchEventType.CinematicStarted), Is.EqualTo(1), "scénario : cinématique démarrée sur ce tick");
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished), "le gong décide la manche");
            Assert.That(m.Winner, Is.EqualTo(1));

            Run(m, FighterIntent.None, FighterIntent.None, 5f, events);
            Assert.That(m.CinematicActive, Is.False, "la cinématique se termine quand même");
            Assert.That(b.IsAlive, Is.True, "l'ultime ne compte plus après le gong");
            Assert.That(b.Hp, Is.EqualTo(900f));
            Assert.That(b.InCinematic, Is.False);
            Assert.That(a.InCinematic, Is.False);
            Assert.That(m.Winner, Is.EqualTo(1), "le résultat au temps ne change pas");
            Assert.That(m.WonByKo, Is.False);
            Assert.That(Count(events, MatchEventType.RoundFinished), Is.EqualTo(1));
            Assert.That(Count(events, MatchEventType.Killed), Is.EqualTo(0));
        }

        [Test]
        public void Ultimate_startup_is_punishable_and_the_gauge_is_lost()
        {
            var m = Setup(UltimateRush(), 2f, out var a, out var b);
            m.Tick(Ult, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 0.1f);
            Assert.That(a.State, Is.EqualTo(FighterState.Ultimate));
            CombatResolver.Deliver(b, a, new HitInfo { Damage = 50f, Knockback = 2f }, -Forward, true, null);
            Assert.That(a.State, Is.EqualTo(FighterState.Hitstun));
            var events = Run(m, FighterIntent.None, FighterIntent.None, 1.5f);
            Assert.That(Count(events, MatchEventType.CinematicStarted), Is.EqualTo(0));
            Assert.That(a.UltimateGauge, Is.LessThan(1f));
        }

        [Test]
        public void Ultimate_out_of_range_misses_and_leaves_the_caster_in_recovery()
        {
            var m = Setup(UltimateRush(range: 6f), 12f, out var a, out var b);
            var events = Run(m, Ult, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 0.65f, events);
            Assert.That(Count(events, MatchEventType.UltimateMissed), Is.EqualTo(1));
            Assert.That(m.CinematicActive, Is.False);
            Assert.That(a.State, Is.EqualTo(FighterState.Ultimate));
            Assert.That(a.Phase, Is.EqualTo(AttackPhase.Recovery));
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp));
        }

        [Test]
        public void Projectile_ultimate_ignores_guard_and_starts_the_cinematic_on_contact()
        {
            var m = Setup(UltimateProjectile(), 8f, out var a, out var b);
            var guard = new FighterIntent { GuardHeld = true };
            var events = Run(m, Ult, guard, Dt);
            RunUntilCinematic(m, guard, 3f);
            Assert.That(m.CinematicActive, Is.True, "imblocable");
            Assert.That(b.State, Is.EqualTo(FighterState.Hitstun));
            Run(m, FighterIntent.None, guard, 4f, events);
            Assert.That(b.Hp, Is.EqualTo(b.Stats.MaxHp - 340f).Within(1e-3f));
            Assert.That(a.UltimatesLanded, Is.EqualTo(1));
        }
    }
}
