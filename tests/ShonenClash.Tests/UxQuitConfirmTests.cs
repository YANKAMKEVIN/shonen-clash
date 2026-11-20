using NUnit.Framework;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Confirmations de la pause (Core/Ux/QuitConfirm) : chaque texte nomme ce qui est perdu.</summary>
    public class UxQuitConfirmTests
    {
        [Test]
        public void Fight_NamesTheAction_AndTheScoreOnlyOnceARoundIsPlayed()
        {
            ConfirmText restart = QuitConfirm.ForFight(QuitAction.Restart, 0, 0);
            Assert.That(restart.Title, Does.Contain("RECOMMENCER"));
            Assert.That(restart.Body, Does.Not.Contain("score"));
            Assert.That(restart.ConfirmLabel, Is.EqualTo("RECOMMENCER"));

            ConfirmText menu = QuitConfirm.ForFight(QuitAction.Menu, 1, 0);
            Assert.That(menu.Title, Does.Contain("QUITTER"));
            Assert.That(menu.Body, Does.Contain("1 - 0"));
            Assert.That(menu.ConfirmLabel, Is.EqualTo("QUITTER"));
        }

        [Test]
        public void Fight_BodyFitsTheModal_TwoLinesAtMost()
        {
            foreach (QuitAction a in new[] { QuitAction.Restart, QuitAction.Menu })
                Assert.That(QuitConfirm.ForFight(a, 1, 1).Body.Split('\n').Length, Is.LessThanOrEqualTo(2));
        }

        [Test]
        public void Arcade_CountsTheFightsAndPointsLost_WithFrenchPlurals()
        {
            Assert.That(QuitConfirm.ArcadeBody(0, 0), Does.Not.Contain("combat"));
            Assert.That(QuitConfirm.ArcadeBody(1, 1200), Does.Contain("1 combat gagné\n").And.Contain("1200 points"));
            Assert.That(QuitConfirm.ArcadeBody(5, 8450), Does.Contain("5 combats gagnés").And.Contain("8450 points"));
            Assert.That(QuitConfirm.ArcadeBody(5, 8450).Split('\n').Length, Is.EqualTo(2));
        }
    }
}
