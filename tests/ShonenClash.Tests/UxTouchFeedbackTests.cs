using NUnit.Framework;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Retour au toucher des boutons de combat (Core/Ux/TouchFeedback).</summary>
    public class UxTouchFeedbackTests
    {
        [Test]
        public void Scale_ReachesPressedThenReleased_WithoutOvershoot()
        {
            float s = 1f;
            for (int i = 0; i < 30; i++)
            {
                float next = TouchFeedback.StepScale(s, true, 1f / 60f);
                Assert.That(next, Is.LessThanOrEqualTo(s));
                Assert.That(next, Is.GreaterThanOrEqualTo(TouchFeedback.PressedScale));
                s = next;
            }
            Assert.That(s, Is.EqualTo(TouchFeedback.PressedScale));
            for (int i = 0; i < 30; i++) s = TouchFeedback.StepScale(s, false, 1f / 60f);
            Assert.That(s, Is.EqualTo(1f));
        }

        [Test]
        public void Scale_IsVisibleWithinThreeFrames_AndSurvivesALongFrame()
        {
            float s = 1f;
            for (int i = 0; i < 3; i++) s = TouchFeedback.StepScale(s, true, 1f / 60f);
            Assert.That(s, Is.LessThan(0.95f), "l'enfoncement doit se voir tout de suite");
            Assert.That(TouchFeedback.StepScale(1f, true, 0.5f), Is.EqualTo(TouchFeedback.PressedScale));
            Assert.That(TouchFeedback.StepScale(0.97f, true, 0f), Is.EqualTo(0.97f));
        }

        [Test]
        public void DeniedShake_StartsAndEndsAtRest_AndStaysWithinAmplitude()
        {
            Assert.That(TouchFeedback.DeniedOffset(0f), Is.EqualTo(0f));
            Assert.That(TouchFeedback.DeniedOffset(TouchFeedback.DeniedSeconds), Is.EqualTo(0f));
            Assert.That(TouchFeedback.DeniedOffset(1f), Is.EqualTo(0f));
            float max = 0f;
            bool left = false, right = false;
            for (float t = 0f; t < TouchFeedback.DeniedSeconds; t += 0.002f)
            {
                float o = TouchFeedback.DeniedOffset(t);
                if (o > 1f) right = true;
                if (o < -1f) left = true;
                if (System.Math.Abs(o) > max) max = System.Math.Abs(o);
            }
            Assert.That(left && right, Is.True, "la secousse va des deux côtés");
            Assert.That(max, Is.LessThanOrEqualTo(TouchFeedback.DeniedPixels));
            Assert.That(max, Is.GreaterThan(TouchFeedback.DeniedPixels * 0.5f));
        }
    }
}
