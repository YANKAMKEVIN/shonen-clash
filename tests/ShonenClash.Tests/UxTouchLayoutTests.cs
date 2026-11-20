using NUnit.Framework;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Disposition pour gaucher (Core/Ux/TouchLayout) et option enregistrée dans le profil.</summary>
    public class UxTouchLayoutTests
    {
        [Test]
        public void RightHanded_IsTheReferenceLayout()
        {
            Assert.That(TouchLayout.ButtonAnchorX(false), Is.EqualTo(1f));
            Assert.That(TouchLayout.ButtonX(-330f, false), Is.EqualTo(-330f));
            Assert.That(TouchLayout.StickZoneMinX(false), Is.EqualTo(0f));
            Assert.That(TouchLayout.StickZoneMaxX(false), Is.EqualTo(TouchLayout.StickZoneWidth));
            Assert.That(TouchLayout.StickAnchorX(false), Is.EqualTo(0f));
            Assert.That(TouchLayout.StickRestX(250f, false), Is.EqualTo(250f));
        }

        [Test]
        public void LeftHanded_IsTheMirrorImage()
        {
            Assert.That(TouchLayout.ButtonAnchorX(true), Is.EqualTo(0f));
            // Un bouton à 330 px du bord droit se retrouve à 330 px du bord gauche.
            Assert.That(TouchLayout.ButtonX(-330f, true), Is.EqualTo(330f));
            Assert.That(TouchLayout.StickZoneMinX(true), Is.EqualTo(1f - TouchLayout.StickZoneWidth).Within(1e-6f));
            Assert.That(TouchLayout.StickZoneMaxX(true), Is.EqualTo(1f));
            Assert.That(TouchLayout.StickAnchorX(true), Is.EqualTo(1f));
            Assert.That(TouchLayout.StickRestX(250f, true), Is.EqualTo(-250f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StickZone_KeepsItsWidth_AndStaysOnTheSideOppositeToTheButtons(bool left)
        {
            float min = TouchLayout.StickZoneMinX(left), max = TouchLayout.StickZoneMaxX(left);
            Assert.That(max - min, Is.EqualTo(TouchLayout.StickZoneWidth).Within(1e-6f));
            float center = (min + max) * 0.5f;
            Assert.That(System.Math.Abs(center - TouchLayout.ButtonAnchorX(left)), Is.GreaterThan(0.5f));
        }

        [Test]
        public void Option_DefaultsToRightHanded_AndSurvivesASave()
        {
            var p = new PlayerProfile();
            Assert.That(p.Options.ButtonsOnLeft, Is.False);
            p.Options.ButtonsOnLeft = true;
            PlayerProfile back = ProfileSerializer.Deserialize(ProfileSerializer.Serialize(p));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Options.ButtonsOnLeft, Is.True);
        }

        [Test]
        public void Option_MissingFromAnOlderSave_ReadsAsRightHanded()
        {
            string json = ProfileSerializer.Serialize(new PlayerProfile()).Replace("\"buttonsOnLeft\"", "\"ancienneCle\"");
            PlayerProfile back = ProfileSerializer.Deserialize(json);
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Options.ButtonsOnLeft, Is.False);
        }
    }
}
