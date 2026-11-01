using NUnit.Framework;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    public class SimpleAiTests
    {
        const float Dt = MatchModel.FixedStep;

        static (MatchModel match, float seconds) RunAiMatch(AiLevel a, AiLevel b, int seed, float maxSeconds = 120f)
        {
            var m = new MatchModel(
                new FighterModel(new FighterStats(), "A", new Planar(0f, -3f)),
                new FighterModel(new FighterStats(), "B", new Planar(0f, 3f)));
            var aiA = new SimpleAi(a, seed);
            var aiB = new SimpleAi(b, seed + 1);
            float t = 0f;
            while (m.Phase != MatchPhase.Finished && t < maxSeconds)
            {
                var ia = aiA.Sample(m.A.View, m.B.View, Dt);
                var ib = aiB.Sample(m.B.View, m.A.View, Dt);
                m.Tick(ia, ib, Dt);
                t += Dt;
            }
            return (m, t);
        }

        [Test]
        public void Two_ais_finish_a_round_and_both_land_hits()
        {
            var (m, t) = RunAiMatch(AiLevel.Normal, AiLevel.Normal, 42);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m.A.HitsLanded, Is.GreaterThan(0));
            Assert.That(m.B.HitsLanded, Is.GreaterThan(0));
            Assert.That(t, Is.LessThanOrEqualTo(90f + m.IntroSeconds + Dt));
        }

        [Test]
        public void Same_seed_gives_same_match()
        {
            var (m1, _) = RunAiMatch(AiLevel.Hard, AiLevel.Easy, 7);
            var (m2, _) = RunAiMatch(AiLevel.Hard, AiLevel.Easy, 7);
            Assert.That(m2.Winner, Is.EqualTo(m1.Winner));
            Assert.That(m2.A.Hp, Is.EqualTo(m1.A.Hp));
            Assert.That(m2.B.Hp, Is.EqualTo(m1.B.Hp));
            Assert.That(m2.Elapsed, Is.EqualTo(m1.Elapsed));
        }

        [Test]
        public void Hard_beats_easy_most_of_the_time()
        {
            int hardWins = 0, rounds = 12;
            for (int s = 0; s < rounds; s++)
            {
                var (m, _) = RunAiMatch(AiLevel.Hard, AiLevel.Easy, 100 + s * 13);
                if (m.Winner == 0) hardWins++;
            }
            Assert.That(hardWins, Is.GreaterThanOrEqualTo(rounds * 2 / 3), $"Hard gagne {hardWins}/{rounds}");
        }

        [Test]
        public void Ai_guards_sometimes()
        {
            var (m, _) = RunAiMatch(AiLevel.Hard, AiLevel.Normal, 3);
            Assert.That(m.A.HitsBlocked + m.B.HitsBlocked, Is.GreaterThan(0), "au moins un coup bloqué dans le round");
        }
    }
}
