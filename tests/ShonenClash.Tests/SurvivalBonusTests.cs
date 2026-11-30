using NUnit.Framework;
using ShonenClash.Core.Modes;

namespace ShonenClash.Tests
{
    /// <summary>Survie : choix d'un bonus entre deux adversaires (mode optionnel, désactivé par défaut).</summary>
    public class SurvivalBonusTests
    {
        static readonly string[] Pool = { "goku", "naruto", "ichigo", "luffy" };
        static readonly string[] Arenas = { "plaine" };

        [Test]
        public void Default_keeps_the_automatic_heal()
        {
            var run = new SurvivalRun("goku", Pool, Arenas, 5);
            run.RecordVictory(0.5f, 300f);
            Assert.That(run.PendingChoice, Is.False);
            Assert.That(run.HpRatio, Is.EqualTo(0.65f).Within(1e-5f));
        }

        [Test]
        public void Choice_mode_offers_two_distinct_bonuses_and_applies_the_pick()
        {
            var run = new SurvivalRun("goku", Pool, Arenas, 5, bonusChoice: true);
            run.RecordVictory(0.5f, 300f);
            Assert.That(run.PendingChoice, Is.True);
            Assert.That(run.HpRatio, Is.EqualTo(0.5f), "pas de soin automatique");
            Assert.That(run.Offer.Length, Is.EqualTo(2));
            Assert.That(run.Offer[0], Is.Not.EqualTo(run.Offer[1]));

            SurvivalBonus notOffered = (SurvivalBonus)(3 - (int)run.Offer[0] - (int)run.Offer[1]);
            Assert.That(run.ChooseBonus(notOffered), Is.False, "seulement un bonus proposé");
            Assert.That(run.ChooseBonus(run.Offer[0]), Is.True);
            Assert.That(run.PendingChoice, Is.False);
            Assert.That(run.ChooseBonus(SurvivalBonus.Heal), Is.False, "un seul choix par victoire");
        }

        [Test]
        public void Each_bonus_has_its_effect()
        {
            Assert.That(Apply(SurvivalBonus.Heal, 0.5f, out var r1), Is.True);
            Assert.That(r1.HpRatio, Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(Apply(SurvivalBonus.FullEnergy, 0.5f, out var r2), Is.True);
            Assert.That(r2.ConsumeFullEnergy(), Is.True);
            Assert.That(r2.ConsumeFullEnergy(), Is.False, "une seule fois");
            Assert.That(Apply(SurvivalBonus.DamageUp, 0.5f, out var r3), Is.True);
            Assert.That(r3.PlayerDamageFactor, Is.EqualTo(1.1f).Within(1e-5f));
        }

        /// <summary>Cherche une graine qui propose le bonus voulu et l'applique.</summary>
        static bool Apply(SurvivalBonus bonus, float hp, out SurvivalRun run)
        {
            for (int seed = 0; seed < 50; seed++)
            {
                run = new SurvivalRun("goku", Pool, Arenas, seed, true);
                run.RecordVictory(hp, 100f);
                if (System.Array.IndexOf(run.Offer, bonus) >= 0) return run.ChooseBonus(bonus);
            }
            run = null;
            return false;
        }

        [Test]
        public void Never_offers_heal_at_full_hp_and_damage_is_capped()
        {
            var run = new SurvivalRun("goku", Pool, Arenas, 9, true);
            for (int i = 0; i < 30; i++)
            {
                run.RecordVictory(1f, 50f);
                CollectionAssert.DoesNotContain(run.Offer, SurvivalBonus.Heal);
                run.ChooseBonus(System.Array.IndexOf(run.Offer, SurvivalBonus.DamageUp) >= 0 ? SurvivalBonus.DamageUp : run.Offer[0]);
            }
            Assert.That(run.PlayerDamageFactor, Is.EqualTo(SurvivalRun.MaxPlayerDamageFactor).Within(1e-4f));
            run.RecordVictory(1f, 50f);
            CollectionAssert.DoesNotContain(run.Offer, SurvivalBonus.DamageUp);
            Assert.That(run.Offer.Length, Is.EqualTo(1), "il ne reste que l'énergie");
        }

        [Test]
        public void Offers_are_stable_for_a_seed()
        {
            var a = new SurvivalRun("goku", Pool, Arenas, 3, true);
            var b = new SurvivalRun("goku", Pool, Arenas, 3, true);
            a.RecordVictory(0.4f, 10f);
            b.RecordVictory(0.4f, 10f);
            CollectionAssert.AreEqual(a.Offer, b.Offer);
            Assert.That(SurvivalRun.Label(SurvivalBonus.DamageUp), Does.Contain("10"));
        }
    }
}
