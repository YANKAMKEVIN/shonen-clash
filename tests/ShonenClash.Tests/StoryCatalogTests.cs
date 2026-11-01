using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Story;

namespace ShonenClash.Tests
{
    public class StoryCatalogTests
    {
        // Identifiants fixés par docs/tech/plan-p1-p4.md, section 3.
        static readonly string[] PlanOpponents =
        {
            "kevin", "goku", "vegeta", "naruto", "gaara", "ichigo", "byakuya", "luffy", "zoro",
            "gardien_noyau", "ombre_noyau",
        };

        static readonly string[] PlanSkills =
        {
            "noyau_tir", "noyau_frappe", "esquive", "ki_teleport", "ki_aura", "ninja_clones", "ninja_substitution",
            "zanpakuto_liberee", "haki_garde", "fruit_capacite", "noyau_forme_finale",
        };

        static readonly string[] PlanChapters = { "prologue", "arc1_dragonball", "arc2_naruto", "arc3_bleach", "arc4_onepiece", "final" };
        static readonly string[] PlanArenas = { "noyau", "terres_ki", "foret_ninja", "soul_society", "pont_navire" };

        static IEnumerable<StoryNode> AllNodes()
        {
            foreach (var chapter in StoryCatalog.Chapters)
                foreach (var node in chapter.Nodes)
                    yield return node;
        }

        static bool IsPlanSkill(string id)
        {
            if (System.Array.IndexOf(PlanSkills, id) >= 0) return true;
            foreach (var stat in new[] { "pv_plus_", "energie_plus_", "degats_plus_" })
                if (id.StartsWith(stat) && int.TryParse(id.Substring(stat.Length), out int n) && n > 0) return true;
            return false;
        }

        static IEnumerable<string> LinesOf(string text)
        {
            return text.Split('\n');
        }

        [Test]
        public void Catalog_lists_prologue_then_arc1_in_order()
        {
            Assert.That(StoryCatalog.Chapters.Count, Is.EqualTo(2));
            Assert.That(StoryCatalog.Chapters[0].Id, Is.EqualTo("prologue"));
            Assert.That(StoryCatalog.Chapters[1].Id, Is.EqualTo("arc1_dragonball"));
            Assert.That(StoryCatalog.FirstChapterId, Is.EqualTo("prologue"));
            Assert.That(StoryCatalog.GetChapter("prologue").ArenaId, Is.EqualTo("noyau"));
            Assert.That(StoryCatalog.GetChapter("arc1_dragonball").ArenaId, Is.EqualTo("terres_ki"));
            Assert.That(StoryCatalog.GetChapter("arc1_dragonball").Universe, Is.EqualTo(StoryUniverse.DragonBall));
            Assert.That(StoryCatalog.GetChapter("inconnu"), Is.Null);
        }

        [Test]
        public void Chapter_ids_and_arenas_come_from_the_plan()
        {
            foreach (var chapter in StoryCatalog.Chapters)
            {
                Assert.That(PlanChapters, Does.Contain(chapter.Id));
                Assert.That(PlanArenas, Does.Contain(chapter.ArenaId));
                Assert.That(chapter.Title, Is.Not.Empty);
                Assert.That(chapter.LevelCap, Is.InRange(1, 40));
            }
        }

        [Test]
        public void Level_caps_grow_with_the_story()
        {
            int last = 0;
            foreach (var chapter in StoryCatalog.Chapters)
            {
                Assert.That(chapter.LevelCap, Is.GreaterThan(last));
                last = chapter.LevelCap;
            }
        }

        [Test]
        public void Node_ids_are_unique_and_prefixed_by_their_chapter()
        {
            var seen = new HashSet<string>();
            foreach (var chapter in StoryCatalog.Chapters)
                foreach (var node in chapter.Nodes)
                {
                    Assert.That(node.Id, Is.Not.Empty);
                    Assert.That(seen.Add(node.Id), Is.True, "id en double : " + node.Id);
                    Assert.That(node.Id, Does.StartWith(chapter.Id.Split('_')[0] + "_"), node.Id);
                }
        }

        [Test]
        public void Battle_ids_follow_the_plan_naming()
        {
            foreach (var chapter in StoryCatalog.Chapters)
            {
                int n = 0;
                foreach (var node in chapter.Nodes)
                {
                    if (!(node is BattleNode battle)) continue;
                    if (battle.IsBoss)
                        Assert.That(battle.Id, Is.EqualTo(chapter.Id.Split('_')[0] + "_boss"));
                    else
                        Assert.That(battle.Id, Is.EqualTo(chapter.Id.Split('_')[0] + "_c" + (++n)));
                }
            }
        }

        [Test]
        public void Every_chapter_ends_with_exactly_one_chapter_end_node()
        {
            foreach (var chapter in StoryCatalog.Chapters)
            {
                Assert.That(chapter.Nodes.Count, Is.GreaterThan(1));
                Assert.That(chapter.Nodes[chapter.Nodes.Count - 1], Is.TypeOf<ChapterEndNode>(), chapter.Id);
                int ends = 0;
                foreach (var node in chapter.Nodes) if (node is ChapterEndNode) ends++;
                Assert.That(ends, Is.EqualTo(1), chapter.Id);
            }
        }

        [Test]
        public void Chapter_end_points_to_a_plan_chapter()
        {
            foreach (var chapter in StoryCatalog.Chapters)
            {
                var end = (ChapterEndNode)chapter.Nodes[chapter.Nodes.Count - 1];
                Assert.That(end.NextChapterId, Is.Not.Empty);
                Assert.That(PlanChapters, Does.Contain(end.NextChapterId));
                Assert.That(end.NextChapterId, Is.Not.EqualTo(chapter.Id));
                Assert.That(end.Epilogue, Is.Not.Empty);
            }
            var prologueEnd = (ChapterEndNode)StoryCatalog.GetChapter("prologue").Nodes[^1];
            Assert.That(prologueEnd.NextChapterId, Is.EqualTo("arc1_dragonball"));
        }

        [Test]
        public void Every_battle_references_a_plan_opponent_and_arena()
        {
            foreach (var node in AllNodes())
            {
                if (!(node is BattleNode battle)) continue;
                Assert.That(PlanOpponents, Does.Contain(battle.OpponentId), battle.Id);
                Assert.That(PlanArenas, Does.Contain(battle.ArenaId), battle.Id);
                Assert.That(battle.OpponentName, Is.Not.Empty, battle.Id);
                Assert.That(battle.Rules.Rounds, Is.GreaterThanOrEqualTo(1), battle.Id);
                Assert.That(battle.Rules.TimerSeconds, Is.GreaterThan(0f), battle.Id);
                Assert.That(battle.Rules.OpponentHpFactor, Is.GreaterThan(0f), battle.Id);
                Assert.That(battle.Rules.OpponentDamageFactor, Is.GreaterThan(0f), battle.Id);
                Assert.That(battle.Hints.Count, Is.GreaterThan(0), battle.Id);
            }
        }

        [Test]
        public void Every_reward_references_a_plan_skill()
        {
            int rewards = 0;
            foreach (var node in AllNodes())
            {
                if (!(node is RewardNode reward)) continue;
                rewards++;
                Assert.That(reward.Xp, Is.GreaterThan(0), reward.Id);
                Assert.That(reward.HasSkill || reward.HasTechnique || reward.Xp > 0, Is.True);
                if (reward.HasSkill) Assert.That(IsPlanSkill(reward.UnlockedSkillId), Is.True, reward.Id);
                if (reward.HasTechnique) Assert.That(IsPlanSkill(reward.GrantedTechniqueId), Is.True, reward.Id);
            }
            Assert.That(rewards, Is.EqualTo(3));
        }

        [Test]
        public void Prologue_confirms_noyau_tir_and_arc1_unlocks_teleport_then_aura()
        {
            var skills = new List<string>();
            foreach (var chapter in StoryCatalog.Chapters)
                foreach (var node in chapter.Nodes)
                    if (node is RewardNode r && r.HasSkill) skills.Add(r.UnlockedSkillId);
            Assert.That(skills, Is.EqualTo(new[] { "noyau_tir", "ki_teleport", "ki_aura" }));

            var arc1 = StoryCatalog.GetChapter("arc1_dragonball");
            Assert.That(StoryCatalog.IndexOfNode("arc1_dragonball", "arc1_r1"), Is.LessThan(StoryCatalog.IndexOfNode("arc1_dragonball", "arc1_r2")));
            Assert.That(StoryCatalog.IndexOfNode("arc1_dragonball", "arc1_r2"), Is.LessThan(StoryCatalog.IndexOfNode("arc1_dragonball", "arc1_boss")));
            Assert.That(arc1.Nodes.Count, Is.GreaterThan(0));
        }

        [Test]
        public void Dialogue_lines_fit_two_lines_of_sixty_characters()
        {
            int lines = 0;
            foreach (var node in AllNodes())
            {
                if (!(node is DialogueNode dialogue)) continue;
                Assert.That(dialogue.Lines.Count, Is.GreaterThan(0), dialogue.Id);
                foreach (var line in dialogue.Lines)
                {
                    lines++;
                    Assert.That(line.Text, Is.Not.Empty, dialogue.Id);
                    var parts = new List<string>(LinesOf(line.Text));
                    Assert.That(parts.Count, Is.LessThanOrEqualTo(DialogueLine.MaxLines), dialogue.Id + " : " + line.Text);
                    foreach (var part in parts)
                        Assert.That(part.Length, Is.LessThanOrEqualTo(DialogueLine.MaxCharsPerLine), dialogue.Id + " : " + part);
                }
            }
            Assert.That(lines, Is.GreaterThan(20));
        }

        [Test]
        public void Dialogue_speakers_are_known_and_named()
        {
            foreach (var node in AllNodes())
            {
                if (!(node is DialogueNode dialogue)) continue;
                foreach (var line in dialogue.Lines)
                {
                    Assert.That(StorySpeakers.All, Does.Contain(line.SpeakerId), dialogue.Id);
                    Assert.That(line.DisplayName, Is.Not.Empty, dialogue.Id);
                }
            }
        }

        [Test]
        public void Short_texts_stay_readable_on_a_phone()
        {
            foreach (var node in AllNodes())
            {
                if (node is BattleNode battle)
                {
                    foreach (var hint in battle.Hints) Assert.That(hint.Length, Is.LessThanOrEqualTo(60), battle.Id + " : " + hint);
                    foreach (var hint in battle.Phase2Hints) Assert.That(hint.Length, Is.LessThanOrEqualTo(60), battle.Id + " : " + hint);
                    Assert.That(battle.Phase2Banner.Length, Is.LessThanOrEqualTo(60), battle.Id);
                }
                else if (node is TutorialNode tutorial)
                {
                    foreach (var step in tutorial.Steps)
                    {
                        Assert.That(step.Instruction.Length, Is.LessThanOrEqualTo(TutorialStep.MaxInstructionChars), step.Instruction);
                        Assert.That(step.Praise, Is.Not.Empty, tutorial.Id);
                    }
                }
                else if (node is ChapterEndNode end)
                {
                    var parts = new List<string>(LinesOf(end.Epilogue));
                    Assert.That(parts.Count, Is.LessThanOrEqualTo(DialogueLine.MaxLines), end.Id);
                    foreach (var part in parts) Assert.That(part.Length, Is.LessThanOrEqualTo(DialogueLine.MaxCharsPerLine), end.Id + " : " + part);
                }
            }
        }

        [Test]
        public void Bosses_have_two_phases_and_a_readable_signature_attack()
        {
            int bosses = 0;
            foreach (var chapter in StoryCatalog.Chapters)
            {
                int inChapter = 0;
                foreach (var node in chapter.Nodes)
                {
                    if (!(node is BattleNode battle) || !battle.IsBoss) continue;
                    inChapter++;
                    Assert.That(battle.PhaseCount, Is.EqualTo(2));
                    Assert.That(battle.Phase2HpRatio, Is.InRange(0.3f, 0.7f), battle.Id);
                    Assert.That(battle.Phase2SignatureName, Is.Not.Empty, battle.Id);
                    Assert.That(battle.Phase2SignatureDescription, Is.Not.Empty, battle.Id);
                    Assert.That(battle.Phase2TelegraphSeconds, Is.GreaterThanOrEqualTo(BattleNode.MinSignatureTelegraphSeconds), battle.Id);
                    Assert.That(battle.Phase2Banner, Is.Not.Empty, battle.Id);
                    Assert.That(battle.Phase2Hints.Count, Is.GreaterThan(0), battle.Id);
                    // le boss est le dernier combat du chapitre
                    Assert.That(StoryCatalog.CountBattles(chapter.Id), Is.EqualTo(CountBattlesUpTo(chapter, battle.Id)));
                }
                Assert.That(inChapter, Is.EqualTo(1), chapter.Id);
                bosses += inChapter;
            }
            Assert.That(bosses, Is.EqualTo(2));
        }

        static int CountBattlesUpTo(Chapter chapter, string nodeId)
        {
            int n = 0;
            foreach (var node in chapter.Nodes)
            {
                if (node is BattleNode) n++;
                if (node.Id == nodeId) break;
            }
            return n;
        }

        [Test]
        public void Boss_opponents_match_the_gdd()
        {
            var prologueBoss = (BattleNode)StoryCatalog.GetNode("prologue", StoryCatalog.IndexOfNode("prologue", "prologue_boss"));
            var arc1Boss = (BattleNode)StoryCatalog.GetNode("arc1_dragonball", StoryCatalog.IndexOfNode("arc1_dragonball", "arc1_boss"));
            Assert.That(prologueBoss.OpponentId, Is.EqualTo("gardien_noyau"));
            Assert.That(prologueBoss.OpponentName, Is.EqualTo("Gardien du Noyau"));
            Assert.That(arc1Boss.OpponentId, Is.EqualTo("vegeta"));
            Assert.That(arc1Boss.AiLevel, Is.EqualTo(AiLevel.Hard));
        }

        [Test]
        public void Tutorial_conditions_have_positive_values()
        {
            int steps = 0;
            foreach (var node in AllNodes())
            {
                if (!(node is TutorialNode tutorial)) continue;
                Assert.That(tutorial.Steps.Count, Is.GreaterThan(0), tutorial.Id);
                foreach (var step in tutorial.Steps)
                {
                    steps++;
                    Assert.That(step.Condition.Amount, Is.GreaterThan(0f), step.Instruction);
                    if (step.Condition.Kind == TutorialConditionKind.UseTechnique)
                        Assert.That(IsPlanSkill(step.Condition.TechniqueId), Is.True, step.Instruction);
                    else
                        Assert.That(step.Condition.TechniqueId, Is.Empty);
                }
            }
            Assert.That(steps, Is.GreaterThanOrEqualTo(7));
        }

        [Test]
        public void Prologue_tutorial_covers_move_guard_dash_combo_and_technique()
        {
            var tutorial = (TutorialNode)StoryCatalog.GetNode("prologue", StoryCatalog.IndexOfNode("prologue", "prologue_t1"));
            var kinds = new List<TutorialConditionKind>();
            foreach (var step in tutorial.Steps) kinds.Add(step.Condition.Kind);
            Assert.That(kinds, Is.EqualTo(new[]
            {
                TutorialConditionKind.MoveFor, TutorialConditionKind.GuardHits, TutorialConditionKind.DashTimes,
                TutorialConditionKind.LandCombo, TutorialConditionKind.UseTechnique,
            }));
            Assert.That(tutorial.Steps[3].Condition.Amount, Is.EqualTo(3f));
            Assert.That(tutorial.Steps[4].Condition.TechniqueId, Is.EqualTo("noyau_tir"));
            Assert.That(tutorial.Steps[1].DummyAttacks, Is.True);
        }

        [Test]
        public void Battle_counts_and_dialogue_counts_match_the_gdd()
        {
            Assert.That(StoryCatalog.CountBattles("prologue"), Is.EqualTo(3)); // 2 échos + boss
            Assert.That(StoryCatalog.CountBattles("arc1_dragonball"), Is.InRange(5, 7)); // 4 à 6 combats + boss
            Assert.That(CountKind("prologue", StoryNodeKind.Dialogue), Is.EqualTo(2));
            Assert.That(CountKind("arc1_dragonball", StoryNodeKind.Dialogue), Is.InRange(2, 3));
        }

        static int CountKind(string chapterId, StoryNodeKind kind)
        {
            int n = 0;
            foreach (var node in StoryCatalog.GetChapter(chapterId).Nodes) if (node.Kind == kind) n++;
            return n;
        }

        [Test]
        public void Echo_and_soldier_battles_use_a_distinct_display_name_and_easy_or_normal_ai()
        {
            var c1 = (BattleNode)StoryCatalog.GetNode("prologue", StoryCatalog.IndexOfNode("prologue", "prologue_c1"));
            var c2 = (BattleNode)StoryCatalog.GetNode("prologue", StoryCatalog.IndexOfNode("prologue", "prologue_c2"));
            Assert.That(c1.OpponentId, Is.EqualTo("kevin"));
            Assert.That(c1.OpponentName, Is.Not.EqualTo("Kevin"));
            Assert.That(c2.OpponentId, Is.EqualTo("gardien_noyau"));
            Assert.That(c2.Rules.OpponentHpFactor, Is.LessThan(1f));
            Assert.That(c2.Rules.OpponentDamageFactor, Is.LessThan(1f));
            Assert.That(c1.Rules.IsHeroHpCapped, Is.True);

            var soldier = (BattleNode)StoryCatalog.GetNode("arc1_dragonball", StoryCatalog.IndexOfNode("arc1_dragonball", "arc1_c1"));
            Assert.That(soldier.OpponentId, Is.EqualTo("goku"));
            Assert.That(soldier.OpponentName, Is.Not.EqualTo("Goku"));
            Assert.That(soldier.AiLevel, Is.EqualTo(AiLevel.Easy));
        }

        [Test]
        public void NextNode_walks_every_chapter_from_start_to_end()
        {
            foreach (var chapter in StoryCatalog.Chapters)
            {
                int index = 0;
                var node = StoryCatalog.GetNode(chapter.Id, 0);
                var visited = new List<string>();
                while (node != null)
                {
                    Assert.That(node, Is.SameAs(chapter.Nodes[index]));
                    visited.Add(node.Id);
                    node = StoryCatalog.NextNode(chapter.Id, index);
                    index++;
                    Assert.That(index, Is.LessThanOrEqualTo(chapter.Nodes.Count));
                }
                Assert.That(visited.Count, Is.EqualTo(chapter.Nodes.Count));
                Assert.That(visited[visited.Count - 1], Is.EqualTo(chapter.Nodes[chapter.Nodes.Count - 1].Id));
            }
        }

        [Test]
        public void Navigation_handles_unknown_chapters_and_out_of_range_indexes()
        {
            Assert.That(StoryCatalog.GetNode("inconnu", 0), Is.Null);
            Assert.That(StoryCatalog.GetNode("prologue", -1), Is.Null);
            Assert.That(StoryCatalog.GetNode("prologue", 999), Is.Null);
            Assert.That(StoryCatalog.NextNode("inconnu", 0), Is.Null);
            var chapter = StoryCatalog.GetChapter("prologue");
            Assert.That(StoryCatalog.NextNode("prologue", chapter.Nodes.Count - 1), Is.Null);
            Assert.That(StoryCatalog.IndexOfNode("prologue", "n_existe_pas"), Is.EqualTo(-1));
            Assert.That(StoryCatalog.NextChapter("prologue").Id, Is.EqualTo("arc1_dragonball"));
            Assert.That(StoryCatalog.NextChapter("arc1_dragonball"), Is.Null);
            Assert.That(StoryCatalog.CountBattles("inconnu"), Is.EqualTo(0));
        }

        [Test]
        public void Node_kind_matches_the_node_type()
        {
            foreach (var node in AllNodes())
            {
                switch (node)
                {
                    case DialogueNode _: Assert.That(node.Kind, Is.EqualTo(StoryNodeKind.Dialogue)); break;
                    case BattleNode _: Assert.That(node.Kind, Is.EqualTo(StoryNodeKind.Battle)); break;
                    case TutorialNode _: Assert.That(node.Kind, Is.EqualTo(StoryNodeKind.Tutorial)); break;
                    case RewardNode _: Assert.That(node.Kind, Is.EqualTo(StoryNodeKind.Reward)); break;
                    case ChapterEndNode _: Assert.That(node.Kind, Is.EqualTo(StoryNodeKind.ChapterEnd)); break;
                    default: Assert.Fail("type de nœud inconnu : " + node.GetType().Name); break;
                }
            }
        }
    }
}
