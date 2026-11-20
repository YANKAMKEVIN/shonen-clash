using NUnit.Framework;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Chrono des dix dernières secondes (Core/Ux/TimerPulse).</summary>
    public class UxTimerPulseTests
    {
        [Test]
        public void Beats_OncePerSecond_FromTenToOne_OnlyWhileTheRoundIsLive()
        {
            int beats = 0;
            for (int s = 89; s >= 0; s--) if (TimerPulse.ShouldBeat(s + 1, s, true)) beats++;
            Assert.That(beats, Is.EqualTo(10));
            Assert.That(TimerPulse.ShouldBeat(11, 10, true), Is.True);
            Assert.That(TimerPulse.ShouldBeat(1, 0, true), Is.False, "à zéro, c'est « TEMPS ÉCOULÉ » qui parle");
            Assert.That(TimerPulse.ShouldBeat(8, 7, false), Is.False);
            Assert.That(TimerPulse.ShouldBeat(7, 7, true), Is.False, "pas de battement sans changement de seconde");
        }

        [Test]
        public void DoesNotBeat_WhenTheTimerJumpsBackUp_OrOnTheFirstDisplay()
        {
            Assert.That(TimerPulse.ShouldBeat(3, 90, true), Is.False, "nouvelle manche");
            Assert.That(TimerPulse.ShouldBeat(-1, 9, true), Is.False, "premier affichage du HUD");
        }

        [Test]
        public void Announces_Once_WhenCrossingTenSeconds()
        {
            int announces = 0;
            for (int s = 59; s >= 0; s--) if (TimerPulse.ShouldAnnounce(s + 1, s, true)) announces++;
            Assert.That(announces, Is.EqualTo(1));
            Assert.That(TimerPulse.ShouldAnnounce(11, 10, false), Is.False);
            Assert.That(TimerPulse.ShouldAnnounce(-1, 10, true), Is.False, "une manche de 10 s n'annonce rien au départ");
            Assert.That(TimerPulse.ShouldAnnounce(10, 10, true), Is.False);
        }

        [Test]
        public void Bounce_StartsBig_FallsBackToOne_AndEndsBeforeTheNextSecond()
        {
            Assert.That(TimerPulse.Scale(0f), Is.EqualTo(TimerPulse.BounceScale));
            float prev = TimerPulse.BounceScale;
            for (float t = 0.01f; t < 0.5f; t += 0.01f)
            {
                float s = TimerPulse.Scale(t);
                Assert.That(s, Is.InRange(1f, prev));
                prev = s;
            }
            Assert.That(TimerPulse.Scale(TimerPulse.BounceSeconds), Is.EqualTo(1f));
            Assert.That(TimerPulse.Scale(-1f), Is.EqualTo(1f));
            Assert.That(TimerPulse.BounceSeconds, Is.LessThan(1f));
        }
    }
}
