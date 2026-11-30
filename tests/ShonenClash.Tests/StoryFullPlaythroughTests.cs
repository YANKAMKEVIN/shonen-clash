using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Parcours complet des six chapitres avec <see cref="StorySession"/> (victoires simulées) : navigation bout en bout,
    /// plafonds de niveau, rythme de l'XP sur le contenu réel, compétences d'histoire, sauvegarde à chaque nœud.
    /// </summary>
    public class StoryFullPlaythroughTests
    {
        static readonly string[] ChapterOrder = { "prologue", "arc1_ambre", "arc2_lanternes", "arc3_cloches", "arc4_marees", "final" };

        static readonly string[] StorySkills =
        {
            "noyau_tir", "souffle_eclair", "souffle_aura", "encre_doubles", "encre_substitution",
            "resonance_liberee", "maree_garde", "maree_courant", "noyau_forme_finale",
        };

        /// <summary>Victoire correcte mais pas parfaite : rang C contre une IA facile, B sinon.</summary>
        static BattleResult Win(AiLevel ai, float hp) =>
            new BattleResult(true, ai == AiLevel.Easy ? ComboGrade.C : ComboGrade.B, hp, ai, 5);

        static BattleResult Loss(AiLevel ai) => new BattleResult(false, ComboGrade.D, 0f, ai, 1);

        sealed class ChapterLog
        {
            public int Nodes;
            public int Battles;
            public int LevelBeforeBoss;
            public int LevelAtBoss;
            public int LevelUps;
            public int LevelAtEnd;
            public bool BossSeen;
            public readonly List<string> Visited = new List<string>();
        }

        /// <summary>Joue toute l'histoire ; <paramref name="loseFirst"/> perd d'abord chaque combat une fois.</summary>
        static Dictionary<string, ChapterLog> PlayAll(StorySession s, float hp, bool loseFirst = false)
        {
            var logs = new Dictionary<string, ChapterLog>();
            for (int guard = 0; guard < 1000 && s.CanContinue; guard++)
            {
                StoryNode node = s.CurrentNode;
                string chapterId = s.CurrentChapterId;
                if (!logs.TryGetValue(chapterId, out ChapterLog log)) logs[chapterId] = log = new ChapterLog();
                log.Nodes++;
                log.Visited.Add(node.Id);
                bool levelUp = false;
                switch (node.Kind)
                {
                    case StoryNodeKind.Dialogue: Assert.That(s.CompleteDialogue(), Is.True, node.Id); break;
                    case StoryNodeKind.Tutorial:
                        Assert.That(s.PrepareBattle().IsTutorial, Is.True, node.Id);
                        Assert.That(s.CompleteTutorial(), Is.True, node.Id);
                        break;
                    case StoryNodeKind.Reward:
                        levelUp = s.ClaimReward().LevelUp.LeveledUp;
                        break;
                    case StoryNodeKind.Battle:
                        var battle = (BattleNode)node;
                        StoryBattleSetup setup = s.PrepareBattle();
                        Assert.That(setup.Battle, Is.SameAs(battle), node.Id);
                        Assert.That(setup.ArenaId, Is.Not.Empty, node.Id);
                        if (loseFirst)
                        {
                            Assert.That(s.ResolveBattle(Loss(battle.AiLevel)).Won, Is.False);
                            Assert.That(s.CurrentNode.Id, Is.EqualTo(node.Id), "une défaite rejoue le même combat");
                        }
                        if (battle.IsBoss) { log.LevelBeforeBoss = s.Profile.Level; log.BossSeen = true; }
                        BattleOutcome outcome = s.ResolveBattle(Win(battle.AiLevel, hp));
                        Assert.That(outcome.Won, Is.True, node.Id);
                        levelUp = outcome.Report.LevelUp.LeveledUp;
                        log.Battles++;
                        if (battle.IsBoss) log.LevelAtBoss = s.Profile.Level;
                        break;
                    case StoryNodeKind.ChapterEnd:
                        Assert.That(s.CompleteChapter(), Is.Not.Null, node.Id);
                        break;
                }
                if (levelUp) log.LevelUps++;
                log.LevelAtEnd = s.Profile.Level;
                Assert.That(s.Profile.Level, Is.LessThanOrEqualTo(LevelCaps.ForChapter(s.Profile.Story.CurrentChapter)),
                    "jamais au-dessus du plafond du chapitre : " + node.Id);
            }
            return logs;
        }

        [TestCase(0.4f)]
        [TestCase(0.5f)]
        [TestCase(0.7f)]
        public void Playing_the_six_chapters_ends_the_story_at_level_forty_with_every_story_skill(float hp)
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            var logs = PlayAll(s, hp);

            Assert.That(s.IsStoryFinished, Is.True);
            Assert.That(s.CanContinue, Is.False);
            Assert.That(s.CurrentNode, Is.Null);
            Assert.That(s.IsWaitingForContent, Is.False, "plus de « suite à venir » : l'histoire V1 est complète");
            Assert.That(s.Profile.Story.Completed, Is.True);
            Assert.That(s.Profile.Level, Is.EqualTo(40));
            Assert.That(s.Profile.TotalXp, Is.GreaterThanOrEqualTo(XpCurve.TotalXpForLevel(40)));
            Assert.That(s.Profile.TotalXp, Is.LessThan(XpCurve.TotalXpForLevel(40) * 14 / 10), "pas de gaspillage énorme");
            foreach (string skill in StorySkills)
                Assert.That(s.Profile.IsSkillUnlocked(skill), Is.True, skill);

            int totalBattles = 0;
            foreach (string chapterId in ChapterOrder)
            {
                Chapter chapter = StoryCatalog.GetChapter(chapterId);
                Assert.That(logs.ContainsKey(chapterId), Is.True, chapterId);
                Assert.That(logs[chapterId].Nodes, Is.EqualTo(chapter.Nodes.Count), chapterId + " : tous les nœuds joués une fois");
                Assert.That(logs[chapterId].Visited[0], Is.EqualTo(chapter.Nodes[0].Id));
                Assert.That(logs[chapterId].Battles, Is.EqualTo(StoryCatalog.CountBattles(chapterId)), chapterId);
                ChapterStatus status = s.GetStatus(chapter);
                Assert.That(status.State, Is.EqualTo(ChapterState.Completed), chapterId);
                Assert.That(status.BattlesCleared, Is.EqualTo(status.BattleCount), chapterId);
                totalBattles += status.BattleCount;
            }
            Assert.That(s.Profile.Story.ClearedBattleCount, Is.EqualTo(totalBattles));
            Assert.That(logs.Count, Is.EqualTo(ChapterOrder.Length));
        }

        [Test]
        public void The_last_chapter_end_finishes_the_story_without_a_next_chapter()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            for (int guard = 0; guard < 1000 && s.CurrentNode?.Id != "final_end"; guard++) PlayOne(s);
            Assert.That(s.CurrentNode?.Id, Is.EqualTo("final_end"));
            Assert.That(s.CurrentChapterId, Is.EqualTo("final"));
            Assert.That(s.Profile.Level, Is.EqualTo(40), "40 atteint avant la fin du chapitre final");

            ChapterEndOutcome end = s.CompleteChapter();
            Assert.That(end.StoryFinished, Is.True);
            Assert.That(end.NextChapter, Is.Null);
            Assert.That(end.NextChapterId, Is.Empty);
            Assert.That(end.Node.NextChapterId, Is.Empty);
            Assert.That(end.Node.Title, Does.Contain("Fin de l'histoire V1"));
            Assert.That(s.IsStoryFinished, Is.True);
            Assert.That(s.CompleteChapter(), Is.Null, "rien à jouer après la fin");
        }

        static void PlayOne(StorySession s)
        {
            switch (s.CurrentNode.Kind)
            {
                case StoryNodeKind.Dialogue: Assert.That(s.CompleteDialogue(), Is.True); break;
                case StoryNodeKind.Tutorial: Assert.That(s.CompleteTutorial(), Is.True); break;
                case StoryNodeKind.Reward: Assert.That(s.ClaimReward(), Is.Not.Null); break;
                case StoryNodeKind.Battle: Assert.That(s.ResolveBattle(Win(((BattleNode)s.CurrentNode).AiLevel, 0.5f)).Won, Is.True); break;
                case StoryNodeKind.ChapterEnd: Assert.That(s.CompleteChapter(), Is.Not.Null); break;
            }
        }

        [Test]
        public void Losing_every_fight_once_still_leads_to_the_same_ending()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayAll(s, 0.5f, loseFirst: true);
            Assert.That(s.IsStoryFinished, Is.True);
            Assert.That(s.Profile.Level, Is.EqualTo(40));
            foreach (string skill in StorySkills) Assert.That(s.Profile.IsSkillUnlocked(skill), Is.True, skill);
        }

        [TestCase(0.4f)]
        [TestCase(0.5f)]
        [TestCase(0.7f)]
        public void Later_arcs_hit_their_level_cap_about_at_the_boss_and_the_final_ends_at_forty(float hp)
        {
            var logs = PlayAll(new StorySession(PlayerProfile.CreateNew()), hp);
            int[] caps = { 5, 12, 20, 28, 36, 40 };
            for (int chapter = 2; chapter <= 4; chapter++)
            {
                ChapterLog log = logs[ChapterOrder[chapter]];
                Assert.That(log.LevelAtBoss, Is.InRange(caps[chapter] - 2, caps[chapter]), ChapterOrder[chapter] + " : niveau au boss");
                Assert.That(log.LevelBeforeBoss, Is.GreaterThanOrEqualTo(caps[chapter] - 4), ChapterOrder[chapter] + " : niveau avant le boss");
                Assert.That(log.LevelUps, Is.GreaterThanOrEqualTo(4), ChapterOrder[chapter] + " : montées de niveau visibles");
            }
            ChapterLog final = logs["final"];
            Assert.That(final.LevelBeforeBoss, Is.GreaterThanOrEqualTo(38));
            Assert.That(final.LevelAtBoss, Is.EqualTo(40));
            Assert.That(final.LevelUps, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void Progress_survives_a_save_and_reload_after_every_node_of_the_whole_story()
        {
            var repository = new ProfileRepository(new InMemorySaveStore());
            var s = new StorySession(repository.Load().Profile);
            int nodes = 0;
            for (int guard = 0; guard < 1000 && s.CanContinue; guard++)
            {
                PlayOne(s);
                nodes++;
                repository.Save(s.Profile);
                var reloaded = new StorySession(repository.Load().Profile);
                Assert.That(reloaded.CurrentChapterId, Is.EqualTo(s.CurrentChapterId));
                Assert.That(reloaded.CurrentNode?.Id, Is.EqualTo(s.CurrentNode?.Id));
                Assert.That(reloaded.Profile.TotalXp, Is.EqualTo(s.Profile.TotalXp));
                Assert.That(reloaded.Profile.Level, Is.EqualTo(s.Profile.Level));
                Assert.That(reloaded.Profile.UnlockedSkills.Count, Is.EqualTo(s.Profile.UnlockedSkills.Count));
                Assert.That(reloaded.IsStoryFinished, Is.EqualTo(s.IsStoryFinished));
                s = reloaded;
            }
            int expected = 0;
            foreach (var chapter in StoryCatalog.Chapters) expected += chapter.Nodes.Count;
            Assert.That(nodes, Is.EqualTo(expected));
            Assert.That(s.IsStoryFinished, Is.True);
            Assert.That(s.Profile.Level, Is.EqualTo(40));
        }

        [Test]
        public void Every_battle_and_tutorial_can_be_prepared_with_the_techniques_the_hero_owns_at_that_point()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            int prepared = 0;
            for (int guard = 0; guard < 1000 && s.CanContinue; guard++)
            {
                if (s.CurrentNode.Kind == StoryNodeKind.Battle || s.CurrentNode.Kind == StoryNodeKind.Tutorial)
                {
                    StoryBattleSetup setup = s.PrepareBattle();
                    Assert.That(setup, Is.Not.Null, s.CurrentNode.Id);
                    Assert.That(Roster.TryGet(setup.OpponentId, out _), Is.True, s.CurrentNode.Id);
                    Assert.That(setup.HeroTechniqueIds.Length, Is.EqualTo(HeroTechniques.SlotCount));
                    foreach (string id in setup.HeroTechniqueIds)
                        if (!string.IsNullOrEmpty(id)) Assert.That(HeroTechniques.Get(id), Is.Not.Null, id);
                    if (s.CurrentNode is TutorialNode tutorial)
                        foreach (var step in tutorial.Steps)
                            if (step.Condition.Kind == TutorialConditionKind.UseTechnique)
                                Assert.That(setup.HeroTechniqueIds, Does.Contain(step.Condition.TechniqueId), tutorial.Id);
                    prepared++;
                }
                PlayOne(s);
            }
            Assert.That(prepared, Is.GreaterThan(30));
        }
    }
}
