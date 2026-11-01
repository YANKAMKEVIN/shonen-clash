using NUnit.Framework;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    public class MatchModelTests
    {
        const float Dt = MatchModel.FixedStep;

        static MatchModel NewMatch(float round = 90f) =>
            new MatchModel(
                new FighterModel(new FighterStats(), "A", new Planar(0f, -3f)),
                new FighterModel(new FighterStats(), "B", new Planar(0f, 3f)),
                round);

        [Test]
        public void Intro_ignores_intents_then_fighting_starts()
        {
            var m = NewMatch();
            var forward = new FighterIntent { MoveY = 1f };
            m.Tick(forward, forward, Dt);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Intro));
            Assert.That(m.A.Position.Z, Is.EqualTo(-3f).Within(1e-4f), "personne ne bouge pendant l'intro");
            for (float t = 0f; t < m.IntroSeconds + Dt; t += Dt) m.Tick(forward, forward, Dt);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Fighting));
            m.Tick(forward, forward, Dt);
            Assert.That(m.A.Position.Z, Is.GreaterThan(-3f));
            Assert.That(m.B.Position.Z, Is.LessThan(3f));
        }

        [Test]
        public void Fighters_face_each_other()
        {
            var m = NewMatch();
            m.Tick(FighterIntent.None, FighterIntent.None, Dt);
            Assert.That(m.A.Facing.Z, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(m.B.Facing.Z, Is.EqualTo(-1f).Within(1e-4f));
        }

        [Test]
        public void Attacker_mashing_kills_passive_opponent()
        {
            var m = NewMatch();
            var mash = new FighterIntent { MoveY = 1f, AttackPressed = true };
            float t = 0f;
            while (m.Phase != MatchPhase.Finished && t < 60f) { m.Tick(mash, FighterIntent.None, Dt); t += Dt; }
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m.Winner, Is.EqualTo(0));
            Assert.That(m.IsDraw, Is.False);
            Assert.That(m.B.IsAlive, Is.False);
            Assert.That(t, Is.LessThan(30f), "un adversaire passif tombe en moins de 30 s");
        }

        [Test]
        public void Timer_end_gives_win_to_higher_hp_ratio()
        {
            var m = NewMatch(5f);
            m.B.ReceiveHit(100f, new Planar(0f, 1f), 0f);
            float t = 0f;
            while (m.Phase != MatchPhase.Finished && t < 20f) { m.Tick(FighterIntent.None, FighterIntent.None, Dt); t += Dt; }
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m.TimeLeft, Is.EqualTo(0f));
            Assert.That(m.Winner, Is.EqualTo(0));
        }

        [Test]
        public void Timer_end_with_equal_hp_is_a_draw()
        {
            var m = NewMatch(3f);
            float t = 0f;
            while (m.Phase != MatchPhase.Finished && t < 20f) { m.Tick(FighterIntent.None, FighterIntent.None, Dt); t += Dt; }
            Assert.That(m.IsDraw, Is.True);
            Assert.That(m.Winner, Is.EqualTo(-1));
        }

        [Test]
        public void Capsules_never_overlap_with_auto_integrate()
        {
            var m = NewMatch();
            var forward = new FighterIntent { MoveY = 1f };
            float minDist = m.A.Stats.Radius + m.B.Stats.Radius;
            for (float t = 0f; t < 5f; t += Dt)
            {
                m.Tick(forward, forward, Dt);
                Assert.That(Planar.Distance(m.A.Position, m.B.Position), Is.GreaterThanOrEqualTo(minDist - 1e-3f));
            }
        }
    }
}
