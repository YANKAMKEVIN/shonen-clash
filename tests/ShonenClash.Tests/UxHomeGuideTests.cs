using NUnit.Framework;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Guidage de l'accueil vers l'histoire (Core/Ux/HomeGuide).</summary>
    public class UxHomeGuideTests
    {
        [Test]
        public void NewProfile_PutsStoryFirst_WithStartHere()
        {
            HomeGuideInfo g = HomeGuide.For(new PlayerProfile());
            Assert.That(g.StoryFirst, Is.True);
            Assert.That(g.StoryTag, Is.EqualTo(HomeGuide.StartHere));
            Assert.That(HomeGuide.For((PlayerProfile)null).StoryFirst, Is.True);
        }

        [Test]
        public void FightsCountedButStoryNeverOpened_TheOrderIsNormal_WithoutATag()
        {
            HomeGuideInfo g = HomeGuide.For(3, ChapterIds.Prologue, 0, false);
            Assert.That(g.StoryFirst, Is.False);
            Assert.That(g.StoryTag, Is.Empty);
        }

        [Test]
        public void StoryInProgress_ShowsTheCurrentChapter()
        {
            Assert.That(HomeGuide.For(4, ChapterIds.Prologue, 3, false).StoryTag, Is.EqualTo("CONTINUER : PROLOGUE"));
            HomeGuideInfo arc2 = HomeGuide.For(20, ChapterIds.Arc2Naruto, 0, false);
            Assert.That(arc2.StoryTag, Is.EqualTo("CONTINUER : ARC 2"));
            Assert.That(arc2.StoryFirst, Is.False);
            Assert.That(HomeGuide.For(60, ChapterIds.Final, 2, false).StoryTag, Is.EqualTo("CONTINUER : FINAL"));
        }

        [Test]
        public void StoryStartedButNoFightYet_StaysFirst_AndSaysContinue()
        {
            // Le joueur a lu le premier dialogue du prologue puis est revenu au menu.
            HomeGuideInfo g = HomeGuide.For(0, ChapterIds.Prologue, 1, false);
            Assert.That(g.StoryFirst, Is.True);
            Assert.That(g.StoryTag, Is.EqualTo("CONTINUER : PROLOGUE"));
        }

        [Test]
        public void StoryCompleted_HasNoTag()
        {
            HomeGuideInfo g = HomeGuide.For(80, ChapterIds.Final, 9, true);
            Assert.That(g.StoryFirst, Is.False);
            Assert.That(g.StoryTag, Is.Empty);
        }

        [Test]
        public void ChapterNames_FollowTheStoryOrder()
        {
            Assert.That(HomeGuide.ChapterName(ChapterIds.Prologue), Is.EqualTo("PROLOGUE"));
            Assert.That(HomeGuide.ChapterName(ChapterIds.Arc1Dragonball), Is.EqualTo("ARC 1"));
            Assert.That(HomeGuide.ChapterName(ChapterIds.Arc4Onepiece), Is.EqualTo("ARC 4"));
            Assert.That(HomeGuide.ChapterName(ChapterIds.Final), Is.EqualTo("FINAL"));
            Assert.That(HomeGuide.ChapterName("inconnu"), Is.EqualTo("PROLOGUE"));
        }

        [Test]
        public void Tags_FitTheBadge()
        {
            for (int c = 0; c < ChapterIds.Count; c++)
                Assert.That(HomeGuide.For(1, ChapterIds.At(c), 1, false).StoryTag.Length, Is.LessThanOrEqualTo(22));
        }
    }
}
