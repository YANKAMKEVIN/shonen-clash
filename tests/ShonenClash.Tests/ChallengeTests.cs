using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;

namespace ShonenClash.Tests
{
    /// <summary>Épreuves d'après-histoire.</summary>
    public class ChallengeTests
    {
        const float Dt = MatchModel.FixedStep;
        static readonly FighterView Idle = new FighterModel(new FighterStats(), "K", Planar.Zero).View;

        static BattleResult Win(ComboGrade g = ComboGrade.B) => new BattleResult(true, g, 0.5f, AiLevel.Normal);

        [Test]
        public void Catalog_points_to_real_battles_with_short_texts()
        {
            var ids = new HashSet<string>();
            foreach (ChallengeDef c in ChallengeCatalog.All)
            {
                Assert.That(ids.Add(c.Id), Is.True, "id unique : " + c.Id);
                int index = StoryCatalog.IndexOfNode(c.ChapterId, c.BattleId);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{c.Id} : {c.BattleId} absent de {c.ChapterId}");
                Assert.That(StoryCatalog.GetNode(c.ChapterId, index), Is.InstanceOf<BattleNode>(), c.Id);
                Assert.That(c.Description.Length, Is.LessThanOrEqualTo(60), c.Id);
                Assert.That(c.RewardXp, Is.GreaterThan(0), c.Id);
                if (c.Kind == ChallengeKind.Feat) Assert.That(c.Feat, Is.Not.Null, c.Id);
                if (c.Kind == ChallengeKind.MaxSeconds) Assert.That(c.Seconds, Is.GreaterThan(0f), c.Id);
            }
            foreach (Chapter ch in StoryCatalog.Chapters)
                Assert.That(ChallengeCatalog.ForChapter(ch.Id).Count, Is.GreaterThanOrEqualTo(2), "deux épreuves par chapitre : " + ch.Id);
        }

        [Test]
        public void Challenges_open_once_the_story_is_completed()
        {
            var p = PlayerProfile.CreateNew();
            Assert.That(ChallengeCatalog.IsUnlocked(p), Is.False);
            p.Story.Completed = true;
            Assert.That(ChallengeCatalog.IsUnlocked(p), Is.True);
        }

        [Test]
        public void No_guard_challenge_breaks_on_the_first_guard()
        {
            var t = new ChallengeTracker(ChallengeCatalog.Get("ep_prologue_mur"));
            t.Observe(null, Idle, Dt);
            Assert.That(t.Succeeded(Win(), 40f), Is.True);
            t.Observe(new List<MatchEvent> { new MatchEvent { Type = MatchEventType.Blocked, Fighter = 1, Target = 0 } }, Idle, Dt);
            Assert.That(t.Broken, Is.True);
            Assert.That(t.Succeeded(Win(), 40f), Is.False);

            var hero = new FighterModel(new FighterStats(), "K", Planar.Zero);
            hero.Tick(new FighterIntent { GuardHeld = true }, new Planar(0f, 1f), Dt);
            var t2 = new ChallengeTracker(ChallengeCatalog.Get("ep_prologue_mur"));
            t2.Observe(null, hero.View, Dt);
            Assert.That(t2.Broken, Is.True, "tenir la garde suffit à rater");
        }

        [Test]
        public void Grade_time_and_defeat_rules()
        {
            var grade = new ChallengeTracker(ChallengeCatalog.Get("ep_arc1_abbesse"));
            Assert.That(grade.Succeeded(Win(ComboGrade.A), 50f), Is.False);
            Assert.That(grade.Succeeded(Win(ComboGrade.S), 50f), Is.True);
            var time = new ChallengeTracker(ChallengeCatalog.Get("ep_prologue_eclair"));
            Assert.That(time.Succeeded(Win(), 29.5f), Is.True);
            Assert.That(time.Succeeded(Win(), 31f), Is.False);
            Assert.That(time.Succeeded(new BattleResult(false, ComboGrade.S, 0f, AiLevel.Normal), 10f), Is.False, "il faut gagner");
        }

        [Test]
        public void Feat_reuses_the_tutorial_conditions()
        {
            var t = new ChallengeTracker(ChallengeCatalog.Get("ep_arc1_rythme"));
            var pg = new List<MatchEvent> { new MatchEvent { Type = MatchEventType.PerfectGuard, Fighter = 1, Target = 0 } };
            t.Observe(pg, Idle, Dt);
            t.Observe(pg, Idle, Dt);
            Assert.That(t.ProgressLabel, Is.EqualTo("2/3"));
            Assert.That(t.Succeeded(Win(), 60f), Is.False);
            t.Observe(pg, Idle, Dt);
            Assert.That(t.FeatDone, Is.True);
            Assert.That(t.Succeeded(Win(), 60f), Is.True);
        }

        [Test]
        public void Completing_gives_xp_and_title_once_and_is_saved()
        {
            var p = PlayerProfile.CreateNew();
            ChallengeDef c = ChallengeCatalog.Get("ep_final_ombre");
            int xp = p.TotalXp;
            p.CompleteChallenge(c.Id, c.RewardXp, c.RewardTitle);
            Assert.That(p.TotalXp, Is.EqualTo(xp + c.RewardXp));
            p.CompleteChallenge(c.Id, c.RewardXp, c.RewardTitle);
            Assert.That(p.TotalXp, Is.EqualTo(xp + c.RewardXp), "une seule fois");
            CollectionAssert.AreEqual(new[] { "Gardien du Noyau" }, p.Titles);

            Assert.That(ProfileSerializer.TryDeserialize(ProfileSerializer.Serialize(p), out PlayerProfile back), Is.True);
            Assert.That(back.IsChallengeCompleted(c.Id), Is.True);
            CollectionAssert.AreEqual(p.Titles, back.Titles);
        }
    }
}
