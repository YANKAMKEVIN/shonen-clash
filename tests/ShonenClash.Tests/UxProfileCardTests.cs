using NUnit.Framework;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Carte du profil de l'accueil (Core/Ux/ProfileCard).</summary>
    public class UxProfileCardTests
    {
        [Test]
        public void XpRatio_FollowsTheCurrentLevel_AndIsClamped()
        {
            Assert.That(ProfileCard.XpRatio(7, 120, 400), Is.EqualTo(0.3f).Within(1e-5f));
            Assert.That(ProfileCard.XpRatio(7, 0, 400), Is.EqualTo(0f));
            Assert.That(ProfileCard.XpRatio(7, -5, 400), Is.EqualTo(0f));
            Assert.That(ProfileCard.XpRatio(5, 900, 400), Is.EqualTo(1f), "plafond du chapitre : la barre reste pleine");
            Assert.That(ProfileCard.XpRatio(XpCurve.MaxLevel, 0, 0), Is.EqualTo(1f));
        }

        [Test]
        public void XpRatio_OfAFreshProfile_IsEmpty()
        {
            var p = new PlayerProfile();
            Assert.That(ProfileCard.XpRatio(p), Is.EqualTo(0f));
            Assert.That(ProfileCard.XpText(p.Level, p.CurrentXp, p.XpToNextLevel), Is.EqualTo("0 / " + p.XpToNextLevel + " XP"));
        }

        [Test]
        public void XpText_SaysMaxLevel_AtTheTop()
        {
            Assert.That(ProfileCard.XpText(XpCurve.MaxLevel, 0, 0), Is.EqualTo("NIVEAU MAXIMAL"));
            Assert.That(ProfileCard.XpText(7, 120, 400), Is.EqualTo("120 / 400 XP"));
        }

        [Test]
        public void WinRate_IsRounded_AndSafeWithoutFights()
        {
            Assert.That(ProfileCard.WinRatePercent(0, 0), Is.EqualTo(0));
            Assert.That(ProfileCard.WinRatePercent(3, 2), Is.EqualTo(67));
            Assert.That(ProfileCard.WinRatePercent(8, 1), Is.EqualTo(13));
            Assert.That(ProfileCard.WinRatePercent(5, 9), Is.EqualTo(100));
            Assert.That(ProfileCard.RecordText(0, 0), Is.EqualTo("Aucun combat joué"));
            Assert.That(ProfileCard.RecordText(1, 1), Is.EqualTo("1 combat  ·  100 % de victoires"));
            Assert.That(ProfileCard.RecordText(42, 24), Is.EqualTo("42 combats  ·  57 % de victoires"));
        }

        [Test]
        public void Fill_AnimatesFromTheOldValue_ToTheNewOne_WithoutOvershoot()
        {
            Assert.That(ProfileCard.AnimatedRatio(0.2f, 0.7f, 0f), Is.EqualTo(0.2f));
            float prev = 0.2f;
            for (float t = 0.02f; t < ProfileCard.FillSeconds; t += 0.02f)
            {
                float r = ProfileCard.AnimatedRatio(0.2f, 0.7f, t);
                Assert.That(r, Is.InRange(prev, 0.7f));
                prev = r;
            }
            Assert.That(ProfileCard.AnimatedRatio(0.2f, 0.7f, ProfileCard.FillSeconds), Is.EqualTo(0.7f));
        }

        [Test]
        public void Fill_StartsFromZeroAfterALevelUp_AndDoesNotAnimateTheFirstTime()
        {
            Assert.That(ProfileCard.StartRatio(-1, 0f, 3, 0.4f), Is.EqualTo(0.4f), "premier affichage : pas d'animation");
            Assert.That(ProfileCard.StartRatio(3, 0.25f, 3, 0.4f), Is.EqualTo(0.25f));
            Assert.That(ProfileCard.StartRatio(3, 0.9f, 4, 0.1f), Is.EqualTo(0f));
        }
    }
}
