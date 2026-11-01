using NUnit.Framework;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    public class CombatResolverTests
    {
        const float Dt = MatchModel.FixedStep;

        static FighterModel ArmAttack(Planar pos, Planar facing)
        {
            var f = new FighterModel(new FighterStats(), "A", pos);
            f.Tick(new FighterIntent { AttackPressed = true }, facing, Dt);
            float startup = f.Stats.LightChain[0].Startup;
            // Avance jusqu'au tick où la fenêtre active s'ouvre.
            for (int i = 0; i < 60 && !f.HitWindowOpened; i++) f.Tick(FighterIntent.None, facing, Dt);
            Assert.That(f.HitWindowOpened, Is.True, "la fenêtre active doit s'ouvrir");
            return f;
        }

        [Test]
        public void Hit_lands_within_reach_and_cone()
        {
            var a = ArmAttack(Planar.Zero, new Planar(0f, 1f));
            var d = new FighterModel(new FighterStats(), "D", new Planar(0f, 1.5f));
            var outcome = CombatResolver.TryHit(a, d);
            Assert.That(outcome, Is.EqualTo(HitOutcome.Hit));
            Assert.That(d.Hp, Is.EqualTo(d.Stats.MaxHp - a.Stats.LightChain[0].Damage).Within(1e-3f));
            Assert.That(a.HitsLanded, Is.EqualTo(1));
            Assert.That(a.DamageDealt, Is.EqualTo(a.Stats.LightChain[0].Damage).Within(1e-3f));
        }

        [Test]
        public void Miss_beyond_reach()
        {
            var a = ArmAttack(Planar.Zero, new Planar(0f, 1f));
            var d = new FighterModel(new FighterStats(), "D", new Planar(0f, a.Stats.AttackReach + 0.5f));
            Assert.That(CombatResolver.TryHit(a, d), Is.EqualTo(HitOutcome.Miss));
            Assert.That(d.Hp, Is.EqualTo(d.Stats.MaxHp));
        }

        [Test]
        public void Miss_outside_cone()
        {
            var a = ArmAttack(Planar.Zero, new Planar(0f, 1f));
            var d = new FighterModel(new FighterStats(), "D", new Planar(0f, -1.5f)); // derrière
            Assert.That(CombatResolver.TryHit(a, d), Is.EqualTo(HitOutcome.Miss));
        }

        [Test]
        public void No_hit_when_window_closed()
        {
            var a = new FighterModel(new FighterStats(), "A", Planar.Zero);
            var d = new FighterModel(new FighterStats(), "D", new Planar(0f, 1f));
            Assert.That(CombatResolver.TryHit(a, d), Is.EqualTo(HitOutcome.Miss));
        }
    }
}
