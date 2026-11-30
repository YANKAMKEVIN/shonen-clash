using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Story;

namespace ShonenClash.Tests
{
    /// <summary>Esquive parfaite (GDD 3.6) : dash latéral au bon timing contre une attaque.</summary>
    public class PerfectDodgeTests
    {
        const float Dt = MatchModel.FixedStep;

        static MatchModel NewMatch(float distance = 2f)
        {
            var m = new MatchModel(
                new FighterModel(new FighterStats(), "A", new Planar(0f, 0f)),
                new FighterModel(new FighterStats(), "B", new Planar(0f, distance)), 60f) { IntroSeconds = 0f };
            return m;
        }

        /// <summary>Joue : B frappe au tick 5 (ou lourd), A dashe au tick <paramref name="dashTick"/> dans la direction donnée.</summary>
        static List<MatchEvent> Run(MatchModel m, int dashTick, float moveX, float moveY, bool heavy = false, int ticks = 60)
        {
            var events = new List<MatchEvent>();
            for (int t = 0; t < ticks; t++)
            {
                var a = new FighterIntent();
                if (t == dashTick) { a.MoveX = moveX; a.MoveY = moveY; a.DashPressed = true; }
                var b = new FighterIntent { AttackPressed = t == 5, AttackHeld = heavy && t >= 5 && t < 30 };
                m.Tick(a, b, Dt);
                events.AddRange(m.Events);
            }
            return events;
        }

        static int FirstTick(MatchModel m, MatchEventType type, int dashTick, float mx, float my, bool heavy = false)
        {
            for (int t = 0; t < 60; t++)
            {
                var a = new FighterIntent();
                if (t == dashTick) { a.MoveX = mx; a.MoveY = my; a.DashPressed = true; }
                var b = new FighterIntent { AttackPressed = t == 5, AttackHeld = heavy && t >= 5 && t < 30 };
                m.Tick(a, b, Dt);
                foreach (var e in m.Events) if (e.Type == type) return t;
            }
            return -1;
        }

        static int HitTick() => FirstTick(NewMatch(), MatchEventType.Hit, -1, 0f, 0f);

        static int Count(List<MatchEvent> events, MatchEventType type)
        {
            int n = 0;
            foreach (var e in events) if (e.Type == type) n++;
            return n;
        }

        [Test]
        public void Lateral_dash_just_before_the_hit_dodges_it_and_staggers_the_attacker()
        {
            int hit = HitTick();
            Assert.That(hit, Is.GreaterThan(5));
            var m = NewMatch();
            float energyBefore = m.A.Energy;
            int dodgeTick = FirstTick(m, MatchEventType.PerfectDodge, hit - 2, 1f, 0f);
            Assert.That(dodgeTick, Is.EqualTo(hit), "le coup est esquivé au tick où il aurait touché");
            Assert.That(m.A.Hp, Is.EqualTo(m.A.Stats.MaxHp), "aucun dégât");
            Assert.That(m.A.PerfectDodges, Is.EqualTo(1));
            Assert.That(m.A.Energy, Is.GreaterThan(energyBefore), "l'esquive rend de l'énergie");
            Assert.That(m.B.State, Is.EqualTo(FighterState.Hitstun), "l'attaquant est déséquilibré : contre-attaque gratuite");
            Assert.That(m.B.HitsLanded, Is.Zero);
        }

        [Test]
        public void Dodge_event_names_attacker_and_dodger()
        {
            int hit = HitTick();
            var events = Run(NewMatch(), hit - 1, -1f, 0f);
            MatchEvent e = events.Find(x => x.Type == MatchEventType.PerfectDodge);
            Assert.That(e.Type, Is.EqualTo(MatchEventType.PerfectDodge));
            Assert.That(e.Fighter, Is.EqualTo(1), "attaquant");
            Assert.That(e.Target, Is.EqualTo(0), "celui qui esquive");
            Assert.That(Count(events, MatchEventType.Hit), Is.Zero);
        }

        [Test]
        public void Forward_dash_or_late_dash_does_not_dodge()
        {
            int hit = HitTick();
            var forward = Run(NewMatch(), hit - 2, 0f, 1f);
            Assert.That(Count(forward, MatchEventType.PerfectDodge), Is.Zero, "un dash vers la cible n'esquive pas");
            Assert.That(Count(forward, MatchEventType.Hit), Is.GreaterThan(0));

            // Dash latéral lancé trop tôt : la fenêtre (0,12 s) est passée quand le coup arrive (heavy : startup long).
            int heavyHit = FirstTick(NewMatch(), MatchEventType.Hit, -1, 0f, 0f, heavy: true);
            var m = NewMatch(1.4f);
            var early = Run(m, heavyHit - 14, 1f, 0f, heavy: true);
            Assert.That(Count(early, MatchEventType.PerfectDodge), Is.Zero, "trop tôt : pas d'esquive parfaite");
        }

        [Test]
        public void Window_can_be_disabled_by_data()
        {
            int hit = HitTick();
            var m = NewMatch();
            m.A.Stats.PerfectDodgeWindow = 0f;
            var events = Run(m, hit - 2, 1f, 0f);
            Assert.That(Count(events, MatchEventType.PerfectDodge), Is.Zero);
        }

        [Test]
        public void Dodged_projectile_passes_through_without_hitting_later()
        {
            var shooter = Roster.Get("sora");
            var a = new FighterModel(new FighterStats(), "A", new Planar(0f, 0f));
            var b = shooter.CreateFighter(new Planar(0f, 8f));
            var m = new MatchModel(a, b, 60f) { IntroSeconds = 0f };
            b.SetEnergy(100f);
            // Tick où le tir toucherait sans esquive.
            var probeA = new FighterModel(new FighterStats(), "A", new Planar(0f, 0f));
            var probeB = shooter.CreateFighter(new Planar(0f, 8f));
            probeB.SetEnergy(100f);
            var probe = new MatchModel(probeA, probeB, 60f) { IntroSeconds = 0f };
            int hit = -1;
            for (int t = 0; t < 120 && hit < 0; t++)
            {
                probe.Tick(FighterIntent.None, new FighterIntent { Technique1Pressed = t == 2 }, Dt);
                foreach (var e in probe.Events) if (e.Type == MatchEventType.Hit && e.Target == 0) hit = t;
            }
            Assert.That(hit, Is.GreaterThan(2), "le tir touche sans esquive");

            var events = new List<MatchEvent>();
            for (int t = 0; t < 180; t++)
            {
                var ia = new FighterIntent { MoveX = t == hit - 1 ? 1f : 0f, DashPressed = t == hit - 1 };
                m.Tick(ia, new FighterIntent { Technique1Pressed = t == 2 }, Dt);
                events.AddRange(m.Events);
            }
            Assert.That(Count(events, MatchEventType.PerfectDodge), Is.EqualTo(1));
            Assert.That(a.Hp, Is.EqualTo(a.Stats.MaxHp), "le tir esquivé ne touche plus");
            Assert.That(b.State, Is.Not.EqualTo(FighterState.Hitstun), "un tireur à distance n'est pas déséquilibré");
        }

        [Test]
        public void Ultimate_is_not_dodged()
        {
            var ilan = Roster.Get("ilan");
            var a = new FighterModel(new FighterStats(), "A", new Planar(0f, 0f));
            var b = ilan.CreateFighter(new Planar(0f, 2f));
            var m = new MatchModel(a, b, 60f) { IntroSeconds = 0f };
            b.SetUltimateGauge(FighterModel.UltimateBarsMax);
            bool cinematic = false;
            for (int t = 0; t < 60; t++)
            {
                // Le défenseur dashe latéralement en boucle : il est souvent dans sa fenêtre d'esquive.
                var ia = new FighterIntent { MoveX = 1f, DashPressed = t % 4 == 0 };
                m.Tick(ia, new FighterIntent { UltimatePressed = t == 1 }, Dt);
                foreach (var e in m.Events)
                {
                    if (e.Type == MatchEventType.CinematicStarted) cinematic = true;
                    Assert.That(e.Type, Is.Not.EqualTo(MatchEventType.PerfectDodge));
                }
            }
            Assert.That(cinematic || b.UltimatesLanded == 0, Is.True);
        }

        [Test]
        public void Tutorial_counts_perfect_dodges_and_the_dummy_uses_readable_heavies()
        {
            var steps = new[]
            {
                new TutorialStep("Dash latéral juste avant l'impact.", TutorialCondition.PerfectDodge(1), "Esquive parfaite !", dummyAttacks: true),
            };
            var eval = new TutorialEvaluator(steps, 0, 0f);
            var view = new FighterModel(new FighterStats(), "A", Planar.Zero).View;
            eval.Tick(null, view, Dt);
            Assert.That(eval.DummyShouldUseHeavy, Is.True);
            var events = new List<MatchEvent> { new MatchEvent { Type = MatchEventType.PerfectDodge, Fighter = 1, Target = 0 } };
            eval.Tick(events, view, Dt);
            Assert.That(eval.Completed, Is.True);
            Assert.That(TutorialEvaluator.FormatProgress(TutorialCondition.PerfectDodge(2), 1f), Is.EqualTo("1/2"));
        }
    }
}
