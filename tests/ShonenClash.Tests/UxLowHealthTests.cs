using NUnit.Framework;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Alerte de PV critiques du HUD (Core/Ux/LowHealth).</summary>
    public class UxLowHealthTests
    {
        [Test]
        public void Critical_StartsUnderAQuarter_AndStopsOnlyAboveTheExitThreshold()
        {
            Assert.That(LowHealth.IsCritical(false, 0.26f), Is.False);
            Assert.That(LowHealth.IsCritical(false, 0.24f), Is.True);
            Assert.That(LowHealth.IsCritical(true, 0.28f), Is.True, "hystérésis : pas de clignotement autour du seuil");
            Assert.That(LowHealth.IsCritical(true, 0.31f), Is.False);
        }

        [Test]
        public void Critical_IsOffForAKnockedOutFighter()
        {
            Assert.That(LowHealth.IsCritical(true, 0f), Is.False);
            Assert.That(LowHealth.IsCritical(false, 0f), Is.False);
        }

        [Test]
        public void Heartbeat_SpeedsUpAsHealthDrops()
        {
            Assert.That(LowHealth.BeatPeriod(0.25f), Is.EqualTo(LowHealth.SlowBeat).Within(1e-4f));
            Assert.That(LowHealth.BeatPeriod(0.01f), Is.LessThan(LowHealth.BeatPeriod(0.2f)));
            Assert.That(LowHealth.BeatPeriod(0f), Is.EqualTo(LowHealth.FastBeat).Within(1e-4f));
            Assert.That(LowHealth.BeatPeriod(0.9f), Is.EqualTo(LowHealth.SlowBeat).Within(1e-4f));
        }

        [Test]
        public void BeatShape_StrikesAtTheStart_EchoesWeaker_ThenRests()
        {
            Assert.That(LowHealth.BeatShape(0f), Is.EqualTo(1f));
            Assert.That(LowHealth.BeatShape(0.25f), Is.EqualTo(0f));
            Assert.That(LowHealth.BeatShape(0.28f), Is.EqualTo(0.6f).Within(1e-4f));
            Assert.That(LowHealth.BeatShape(0.8f), Is.EqualTo(0f));
            Assert.That(LowHealth.BeatShape(1.4f), Is.EqualTo(LowHealth.BeatShape(0.4f)).Within(1e-3f), "périodique");
            for (float p = 0f; p < 1f; p += 0.01f) Assert.That(LowHealth.BeatShape(p), Is.InRange(0f, 1f));
        }

        [Test]
        public void Veil_StaysDiscreet_AndDeepensWithSeverity()
        {
            Assert.That(LowHealth.VeilAlpha(0.25f, 0f), Is.EqualTo(LowHealth.VeilAtThreshold).Within(1e-4f));
            Assert.That(LowHealth.VeilAlpha(0.05f, 0f), Is.GreaterThan(LowHealth.VeilAlpha(0.2f, 0f)));
            Assert.That(LowHealth.VeilAlpha(0f, 1f), Is.LessThanOrEqualTo(0.65f), "le voile ne masque jamais le combat");
            Assert.That(LowHealth.VeilAlpha(0.1f, 5f), Is.EqualTo(LowHealth.VeilAlpha(0.1f, 1f)));
        }
    }
}
