using NUnit.Framework;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Mise en scène de l'écran de résultat (Core/Ux/ResultTimeline).</summary>
    public class UxResultTimelineTests
    {
        [Test]
        public void Title_FallsFromBigToOne_Monotonically()
        {
            Assert.That(ResultTimeline.TitleScale(0f), Is.EqualTo(ResultTimeline.TitleFromScale));
            float prev = ResultTimeline.TitleFromScale;
            for (float t = 0.01f; t < 0.3f; t += 0.01f)
            {
                float s = ResultTimeline.TitleScale(t);
                Assert.That(s, Is.LessThanOrEqualTo(prev));
                prev = s;
            }
            Assert.That(ResultTimeline.TitleScale(ResultTimeline.TitleSeconds), Is.EqualTo(1f));
        }

        [Test]
        public void Lines_AppearOneAfterTheOther_AndEndInPlace()
        {
            for (int line = 0; line < 4; line++)
            {
                float start = ResultTimeline.LineStart(line);
                Assert.That(ResultTimeline.LineAlpha(line, start - 0.01f), Is.EqualTo(0f));
                Assert.That(ResultTimeline.LineAlpha(line, start + ResultTimeline.LineFade), Is.EqualTo(1f).Within(1e-4f));
                Assert.That(ResultTimeline.LineOffset(line, start), Is.EqualTo(ResultTimeline.LineSlidePixels).Within(1e-3f));
                Assert.That(ResultTimeline.LineOffset(line, start + 1f), Is.EqualTo(0f));
                if (line > 0) Assert.That(start, Is.GreaterThan(ResultTimeline.LineStart(line - 1)));
            }
            // La deuxième ligne n'a pas commencé quand la première démarre.
            Assert.That(ResultTimeline.LineAlpha(1, ResultTimeline.LineStart(0) + 0.05f), Is.EqualTo(0f));
        }

        [Test]
        public void Counter_ClimbsToItsTarget_AndNeverPassesIt()
        {
            Assert.That(ResultTimeline.Count(37, 0f), Is.EqualTo(0));
            int prev = 0;
            for (float t = 0f; t < 1f; t += 0.02f)
            {
                int c = ResultTimeline.Count(37, t);
                Assert.That(c, Is.InRange(prev, 37));
                prev = c;
            }
            Assert.That(ResultTimeline.Count(37, ResultTimeline.CountSeconds), Is.EqualTo(37));
            Assert.That(ResultTimeline.Count(0, 1f), Is.EqualTo(0));
        }

        [Test]
        public void Stamp_IsHiddenUntilTheCounterEnds_ThenSlamsToOne()
        {
            float at = ResultTimeline.StampTime(2);
            Assert.That(ResultTimeline.StampScale(2, at - 0.01f), Is.EqualTo(0f));
            Assert.That(ResultTimeline.StampScale(2, at), Is.EqualTo(ResultTimeline.StampFromScale));
            Assert.That(ResultTimeline.StampScale(2, at + ResultTimeline.StampSeconds), Is.EqualTo(1f));
        }

        [Test]
        public void Buttons_WaitForTheRevealPlusTheDelay()
        {
            float end = ResultTimeline.RevealEnd(4);
            Assert.That(end, Is.GreaterThanOrEqualTo(ResultTimeline.StampTime(2) + ResultTimeline.StampSeconds));
            Assert.That(ResultTimeline.ButtonsEnabled(end + ResultTimeline.ButtonsDelay - 0.01f, 4, true), Is.False);
            Assert.That(ResultTimeline.ButtonsEnabled(end + ResultTimeline.ButtonsDelay, 4, true), Is.True);
            Assert.That(end + ResultTimeline.ButtonsDelay, Is.LessThan(2f), "l'attente reste courte");
        }

        [Test]
        public void Buttons_StillWaitTheDelay_WhenNothingIsStaged()
        {
            Assert.That(ResultTimeline.ButtonsEnabled(0f, 4, false), Is.False, "un appui en cours ne doit pas relancer le combat");
            Assert.That(ResultTimeline.ButtonsEnabled(ResultTimeline.ButtonsDelay, 4, false), Is.True);
        }
    }
}
