using System;
using NUnit.Framework;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Table des vibrations graduées (Core/Ux/HapticPatterns).</summary>
    public class UxHapticPatternsTests
    {
        static HapticPulse P(HapticEvent e) => HapticPatterns.For(e);

        [Test]
        public void EveryEvent_HasAShortPulse_WithAValidAmplitude()
        {
            foreach (HapticEvent e in Enum.GetValues(typeof(HapticEvent)))
            {
                HapticPulse p = P(e);
                Assert.That(p.Milliseconds, Is.InRange(5, 150), e.ToString());
                Assert.That(p.Amplitude, Is.InRange(1, HapticPatterns.MaxAmplitude), e.ToString());
            }
        }

        [Test]
        public void Durations_AreTheOnesTheGameAlreadyUsed()
        {
            Assert.That(P(HapticEvent.LightHitDealt).Milliseconds, Is.EqualTo(18));
            Assert.That(P(HapticEvent.HeavyHitDealt).Milliseconds, Is.EqualTo(30));
            Assert.That(P(HapticEvent.LightHitTaken).Milliseconds, Is.EqualTo(30));
            Assert.That(P(HapticEvent.HeavyHitTaken).Milliseconds, Is.EqualTo(45));
            Assert.That(P(HapticEvent.KoTaken).Milliseconds, Is.EqualTo(80));
            Assert.That(P(HapticEvent.GuardBroken).Milliseconds, Is.EqualTo(60));
            Assert.That(P(HapticEvent.UltimateHit).Milliseconds, Is.EqualTo(120));
            Assert.That(P(HapticEvent.UltimateImpact).Milliseconds, Is.EqualTo(90));
            Assert.That(P(HapticEvent.AuraBuff).Milliseconds, Is.EqualTo(25));
            Assert.That(P(HapticEvent.FormReleased).Milliseconds, Is.EqualTo(50));
        }

        [Test]
        public void Amplitude_TellsAGivenHitFromATakenOne_AndLightFromHeavy()
        {
            Assert.That(P(HapticEvent.LightHitDealt).Amplitude, Is.LessThan(P(HapticEvent.LightHitTaken).Amplitude));
            Assert.That(P(HapticEvent.HeavyHitDealt).Amplitude, Is.LessThan(P(HapticEvent.HeavyHitTaken).Amplitude));
            Assert.That(P(HapticEvent.LightHitDealt).Amplitude, Is.LessThan(P(HapticEvent.HeavyHitDealt).Amplitude));
            Assert.That(P(HapticEvent.LightHitTaken).Amplitude, Is.LessThan(P(HapticEvent.HeavyHitTaken).Amplitude));
            Assert.That(P(HapticEvent.HeavyHitTaken).Amplitude, Is.LessThan(P(HapticEvent.KoTaken).Amplitude));
            Assert.That(P(HapticEvent.KoTaken).Amplitude, Is.EqualTo(HapticPatterns.MaxAmplitude));
            Assert.That(P(HapticEvent.UltimateHit).Amplitude, Is.EqualTo(HapticPatterns.MaxAmplitude));
            Assert.That(P(HapticEvent.ButtonTap).Amplitude, Is.LessThan(P(HapticEvent.LightHitDealt).Amplitude), "le tic d'un bouton reste le plus discret");
        }

        [Test]
        public void TestWaveform_IsThreeRisingPulses_SeparatedBySilences()
        {
            HapticPatterns.TestWaveform(out long[] timings, out int[] amplitudes);
            Assert.That(timings.Length, Is.EqualTo(5));
            Assert.That(amplitudes.Length, Is.EqualTo(timings.Length), "Android exige deux tableaux de même longueur");
            Assert.That(amplitudes[1], Is.EqualTo(0));
            Assert.That(amplitudes[3], Is.EqualTo(0));
            Assert.That(timings[1], Is.EqualTo(HapticPatterns.TestGapMs));
            Assert.That(amplitudes[0], Is.LessThan(amplitudes[2]));
            Assert.That(amplitudes[2], Is.LessThan(amplitudes[4]));
            foreach (long t in timings) Assert.That(t, Is.GreaterThan(0));
            foreach (int a in amplitudes) Assert.That(a, Is.InRange(0, HapticPatterns.MaxAmplitude));
        }
    }
}
