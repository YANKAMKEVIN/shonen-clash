using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    /// <summary>Saisie (ATK + GARDE) : passe la garde, projette au sol, perd contre un coup, se casse contre une saisie.</summary>
    public class GrabTests
    {
        const float Dt = MatchModel.FixedStep;
        static readonly FighterIntent GrabPress = new FighterIntent { AttackPressed = true, AttackHeld = true, GuardHeld = true };

        static MatchModel NewMatch(float distance = 1.3f) =>
            new MatchModel(
                new FighterModel(new FighterStats(), "A", new Planar(0f, 0f)),
                new FighterModel(new FighterStats(), "B", new Planar(0f, distance)), 60f) { IntroSeconds = 0f };

        static List<MatchEvent> Run(MatchModel m, System.Func<int, FighterIntent> a, System.Func<int, FighterIntent> b, int ticks)
        {
            var events = new List<MatchEvent>();
            for (int t = 0; t < ticks; t++)
            {
                m.Tick(a(t), b(t), Dt);
                events.AddRange(m.Events);
            }
            return events;
        }

        static int Count(List<MatchEvent> ev, MatchEventType type) => ev.FindAll(e => e.Type == type).Count;

        [Test]
        public void Grab_goes_through_guard_and_knocks_down()
        {
            var m = NewMatch();
            var ev = Run(m, t => t == 3 ? GrabPress : new FighterIntent { GuardHeld = t < 3 }, _ => new FighterIntent { GuardHeld = true }, 20);
            Assert.That(Count(ev, MatchEventType.Grab), Is.EqualTo(1));
            Assert.That(Count(ev, MatchEventType.Hit), Is.EqualTo(1), "la projection est un coup reçu, pas bloqué");
            Assert.That(Count(ev, MatchEventType.Blocked), Is.Zero);
            Assert.That(m.B.Hp, Is.EqualTo(m.B.Stats.MaxHp - m.A.Stats.GrabDamage).Within(1e-3f));
            Assert.That(m.B.State, Is.EqualTo(FighterState.Knockdown), "projeté : relevée normale ou rapide");
            Assert.That(m.A.GrabsLanded, Is.EqualTo(1));
        }

        [Test]
        public void Attack_without_guard_is_still_a_light_attack()
        {
            var m = NewMatch();
            Run(m, t => new FighterIntent { AttackPressed = t == 2 }, _ => FighterIntent.None, 3);
            Assert.That(m.A.State, Is.EqualTo(FighterState.Attack));
        }

        [Test]
        public void Whiffed_grab_is_punishable()
        {
            var m = NewMatch(4f);
            var ev = Run(m, t => t == 2 ? GrabPress : FighterIntent.None, _ => FighterIntent.None, 20);
            Assert.That(Count(ev, MatchEventType.GrabMissed), Is.EqualTo(1));
            Assert.That(m.A.State, Is.EqualTo(FighterState.Grab), "encore en récupération 0,3 s après");
            Run(m, _ => FighterIntent.None, _ => FighterIntent.None, 30);
            Assert.That(m.A.State, Is.EqualTo(FighterState.Neutral));
        }

        [Test]
        public void Strike_on_the_same_tick_beats_the_grab()
        {
            // Coup léger : startup 0,12 s ; saisie : 0,10 s. B frappe 1 tick avant que A ne saisisse.
            var probe = NewMatch();
            int hitTick = -1, grabTick = -1;
            for (int t = 0; t < 30; t++)
            {
                probe.Tick(t == 2 ? GrabPress : FighterIntent.None, FighterIntent.None, Dt);
                if (probe.A.GrabWindowOpened) grabTick = t;
            }
            var probe2 = NewMatch();
            for (int t = 0; t < 30 && hitTick < 0; t++)
            {
                probe2.Tick(FighterIntent.None, new FighterIntent { AttackPressed = t == 2 }, Dt);
                if (probe2.B.HitWindowOpened) hitTick = t;
            }
            int offset = hitTick - grabTick; // décaler l'appui de B pour que les deux fenêtres s'ouvrent ensemble
            var m = NewMatch();
            var ev = Run(m, t => t == 6 ? GrabPress : FighterIntent.None, t => new FighterIntent { AttackPressed = t == 6 - offset }, 30);
            Assert.That(Count(ev, MatchEventType.Grab), Is.Zero, $"offset {offset} grab {grabTick} hit {hitTick} : " + string.Join(", ", ev.ConvertAll(e => e.ToString())));
            Assert.That(m.A.HitsTaken, Is.EqualTo(1));
        }

        [Test]
        public void Simultaneous_grabs_break_and_push_both_back()
        {
            var m = NewMatch();
            var ev = Run(m, t => t == 2 ? GrabPress : FighterIntent.None, t => t == 2 ? GrabPress : FighterIntent.None, 20);
            Assert.That(Count(ev, MatchEventType.GrabClash), Is.EqualTo(1));
            Assert.That(m.A.Hp, Is.EqualTo(m.A.Stats.MaxHp));
            Assert.That(m.B.Hp, Is.EqualTo(m.B.Stats.MaxHp));
            Assert.That(m.Distance, Is.GreaterThan(1.3f), "repoussés");
        }

        [Test]
        public void Hitstun_and_knocked_down_opponents_cannot_be_grabbed()
        {
            var m = NewMatch();
            m.B.ReceiveHit(10f, new Planar(0f, 1f), 0f);
            Assert.That(m.B.CanBeGrabbed, Is.False, "pas de saisie sur un combo en cours");
            var k = NewMatch();
            k.B.ReceiveHit(new HitInfo { Damage = 10f, Knockdown = true }, new Planar(0f, 1f));
            Assert.That(k.B.CanBeGrabbed, Is.False, "au sol : invulnérable");
        }

        [Test]
        public void Holding_attack_after_a_grab_does_not_fire_a_heavy()
        {
            var m = NewMatch(4f);
            var ev = Run(m, t => t >= 2 ? (t == 2 ? GrabPress : new FighterIntent { AttackHeld = true }) : FighterIntent.None, _ => FighterIntent.None, 90);
            Assert.That(Count(ev, MatchEventType.HeavyStarted), Is.Zero);
        }

        [Test]
        public void Grab_exchanges_do_not_depend_on_the_slot()
        {
            // A saisit B qui garde ; même scène en miroir : mêmes PV.
            var m1 = NewMatch();
            Run(m1, t => t == 3 ? GrabPress : FighterIntent.None, _ => new FighterIntent { GuardHeld = true }, 30);
            var m2 = new MatchModel(
                new FighterModel(new FighterStats(), "B", new Planar(0f, 1.3f)),
                new FighterModel(new FighterStats(), "A", new Planar(0f, 0f)), 60f) { IntroSeconds = 0f };
            Run(m2, _ => new FighterIntent { GuardHeld = true }, t => t == 3 ? GrabPress : FighterIntent.None, 30);
            Assert.That(m2.A.Hp, Is.EqualTo(m1.B.Hp));
            Assert.That(m2.B.Hp, Is.EqualTo(m1.A.Hp));
        }
    }
}
