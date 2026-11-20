using NUnit.Framework;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Pause automatique : arrière-plan et touche Retour (Core/Ux/PauseRules).</summary>
    public class UxPauseRulesTests
    {
        static PauseAction Decide(PauseTrigger t, bool networked = false, bool human = true, bool finished = false, bool paused = false, bool modal = false)
            => PauseRules.Decide(t, networked, human, finished, paused, modal);

        [Test]
        public void Background_OpensThePause_Once()
        {
            Assert.That(Decide(PauseTrigger.Background), Is.EqualTo(PauseAction.Open));
            Assert.That(Decide(PauseTrigger.Background, paused: true), Is.EqualTo(PauseAction.None), "déjà en pause : rien à refaire");
            Assert.That(Decide(PauseTrigger.Background, paused: true, modal: true), Is.EqualTo(PauseAction.None));
        }

        [Test]
        public void BackKey_TogglesThePause_AndClosesAConfirmationFirst()
        {
            Assert.That(Decide(PauseTrigger.BackKey), Is.EqualTo(PauseAction.Open));
            Assert.That(Decide(PauseTrigger.BackKey, paused: true), Is.EqualTo(PauseAction.Resume));
            Assert.That(Decide(PauseTrigger.BackKey, paused: true, modal: true), Is.EqualTo(PauseAction.CloseModal));
        }

        [TestCase(PauseTrigger.Background)]
        [TestCase(PauseTrigger.BackKey)]
        public void NeverPauses_ANetworkFight_AnAutomatedFight_OrAFinishedOne(PauseTrigger t)
        {
            Assert.That(Decide(t, networked: true), Is.EqualTo(PauseAction.None));
            Assert.That(Decide(t, human: false), Is.EqualTo(PauseAction.None));
            Assert.That(Decide(t, finished: true), Is.EqualTo(PauseAction.None));
        }
    }
}
