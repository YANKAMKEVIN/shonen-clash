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
        static readonly string[] PlanArenas = { "noyau", "terres_ki", "foret_ninja", "soul_society", "pont_navire", "noyau_final" };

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
        public void Catalog_lists_the_six_chapters_in_story_order()
        {
            Assert.That(StoryCatalog.Chapters.Count, Is.EqualTo(PlanChapters.Length));
            for (int i = 0; i < PlanChapters.Length; i++)
                Assert.That(StoryCatalog.Chapters[i].Id, Is.EqualTo(PlanChapters[i]));
            Assert.That(StoryCatalog.FirstChapterId, Is.EqualTo("prologue"));
            Assert.That(StoryCatalog.GetChapter("prologue").ArenaId, Is.EqualTo("noyau"));
            Assert.That(StoryCatalog.GetChapter("arc1_dragonball").ArenaId, Is.EqualTo("terres_ki"));
            Assert.That(StoryCatalog.GetChapter("arc1_dragonball").Universe, Is.EqualTo(StoryUniverse.DragonBall));
            Assert.That(StoryCatalog.GetChapter("arc2_naruto").ArenaId, Is.EqualTo("foret_ninja"));
            Assert.That(StoryCatalog.GetChapter("arc2_naruto").Universe, Is.EqualTo(StoryUniverse.Naruto));
            Assert.That(StoryCatalog.GetChapter("arc3_bleach").ArenaId, Is.EqualTo("soul_society"));
            Assert.That(StoryCatalog.GetChapter("arc3_bleach").Universe, Is.EqualTo(StoryUniverse.Bleach));
            Assert.That(StoryCatalog.GetChapter("arc4_onepiece").ArenaId, Is.EqualTo("pont_navire"));
            Assert.That(StoryCatalog.GetChapter("arc4_onepiece").Universe, Is.EqualTo(StoryUniverse.OnePiece));
            Assert.That(StoryCatalog.GetChapter("final").ArenaId, Is.EqualTo("noyau"));
            Assert.That(StoryCatalog.GetChapter("final").Universe, Is.EqualTo(StoryUniverse.Original));
            Assert.That(StoryCatalog.GetChapter("inconnu"), Is.Null);
        }

        [Test]
        public void Level_caps_follow_the_gdd_and_the_progression_module()
        {
            int[] expected = { 5, 12, 20, 28, 36, 40 };
            for (int i = 0; i < PlanChapters.Length; i++)
            {
                Assert.That(StoryCatalog.Chapters[i].LevelCap, Is.EqualTo(expected[i]), PlanChapters[i]);
                Assert.That(StoryCatalog.Chapters[i].LevelCap, Is.EqualTo(ShonenClash.Core.Progression.LevelCaps.ForChapter(PlanChapters[i])), PlanChapters[i]);
            }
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
            for (int i = 0; i < StoryCatalog.Chapters.Count; i++)
            {
                var chapter = StoryCatalog.Chapters[i];
                var end = (ChapterEndNode)chapter.Nodes[chapter.Nodes.Count - 1];
                Assert.That(end.Epilogue, Is.Not.Empty);
                if (i == StoryCatalog.Chapters.Count - 1) continue; // le final n'a pas de suite : voir StoryFullPlaythroughTests
                Assert.That(end.NextChapterId, Is.Not.Empty);
                Assert.That(PlanChapters, Does.Contain(end.NextChapterId));
                Assert.That(end.NextChapterId, Is.Not.EqualTo(chapter.Id));
                Assert.That(end.NextChapterId, Is.EqualTo(PlanChapters[i + 1]), "le chapitre suivant suit l'ordre du plan");
            }
            var prologueEnd = (ChapterEndNode)StoryCatalog.GetChapter("prologue").Nodes[^1];
            Assert.That(prologueEnd.NextChapterId, Is.EqualTo("arc1_dragonball"));
        }

        [Test]
        public void Final_chapter_battles_use_the_fractured_core_arena()
        {
            Chapter final = StoryCatalog.GetChapter("final");
            Assert.That(final.ArenaId, Is.EqualTo("noyau"), "les dialogues gardent l'arène d'origine");
            int battles = 0;
            foreach (var node in final.Nodes)
            {
                if (!(node is BattleNode battle)) continue;
                battles++;
                Assert.That(battle.ArenaId, Is.EqualTo("noyau_final"), battle.Id);
            }
            Assert.That(battles, Is.EqualTo(4));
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
            Assert.That(rewards, Is.EqualTo(9)); // 1 + 2 + 2 + 1 + 2 + 1
        }

        [Test]
        public void Rewards_unlock_the_skills_of_their_own_arc_in_the_skill_tree()
        {
            foreach (var chapter in StoryCatalog.Chapters)
                foreach (var node in chapter.Nodes)
                {
                    if (!(node is RewardNode reward) || !reward.HasSkill) continue;
                    ShonenClash.Core.Progression.SkillNode skill = ShonenClash.Core.Progression.SkillTree.Get(reward.UnlockedSkillId);
                    Assert.That(skill, Is.Not.Null, reward.Id);
                    Assert.That(skill.UnlockChapter, Is.EqualTo(chapter.Id), reward.Id + " : la compétence appartient à l'arc");
                    if (reward.HasTechnique)
                    {
                        Assert.That(skill.IsTechnique, Is.True, reward.Id);
                        Assert.That(HeroTechniques.Get(reward.GrantedTechniqueId), Is.Not.Null, reward.Id + " : technique du héros connue");
                    }
                    else if (skill.IsTechnique)
                    {
                        // technique d'arc offerte sans emplacement forcé (ex. l'aura de ki, qui est un mode) : le profil l'équipe seul
                        Assert.That(HeroTechniques.Get(skill.Id), Is.Not.Null, reward.Id);
                    }
                }
        }

        [Test]
        public void Story_unlocks_every_story_skill_exactly_once_in_the_planned_order()
        {
            var skills = new List<string>();
            foreach (var chapter in StoryCatalog.Chapters)
                foreach (var node in chapter.Nodes)
                    if (node is RewardNode r && r.HasSkill) skills.Add(r.UnlockedSkillId);
            Assert.That(skills, Is.EqualTo(new[]
            {
                "noyau_tir", "ki_teleport", "ki_aura", "ninja_clones", "ninja_substitution",
                "zanpakuto_liberee", "haki_garde", "fruit_capacite", "noyau_forme_finale",
            }));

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
            Assert.That(bosses, Is.EqualTo(6));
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
            var arc1Boss = Boss("arc1_dragonball");
            Assert.That(prologueBoss.OpponentId, Is.EqualTo("gardien_noyau"));
            Assert.That(prologueBoss.OpponentName, Is.EqualTo("Gardien du Noyau"));
            Assert.That(arc1Boss.OpponentId, Is.EqualTo("vegeta"));
            Assert.That(arc1Boss.AiLevel, Is.EqualTo(AiLevel.Normal));

            // Bosses d'arc : Gaara et Byakuya en Normal ; Luffy en Difficile et l'Ombre en Normal, dégâts atténués.
            BattleNode gaara = Boss("arc2_naruto"), byakuya = Boss("arc3_bleach"), luffy = Boss("arc4_onepiece"), ombre = Boss("final");
            Assert.That(gaara.OpponentId, Is.EqualTo("gaara"));
            Assert.That(gaara.AiLevel, Is.EqualTo(AiLevel.Normal));
            Assert.That(byakuya.OpponentId, Is.EqualTo("byakuya"));
            Assert.That(byakuya.AiLevel, Is.EqualTo(AiLevel.Normal));
            Assert.That(luffy.OpponentId, Is.EqualTo("luffy"));
            Assert.That(luffy.AiLevel, Is.EqualTo(AiLevel.Hard));
            Assert.That(luffy.Rules.OpponentDamageFactor, Is.EqualTo(0.85f));
            Assert.That(ombre.OpponentId, Is.EqualTo("ombre_noyau"));
            Assert.That(ombre.OpponentName, Is.EqualTo("Ombre du Noyau"));
            Assert.That(ombre.AiLevel, Is.EqualTo(AiLevel.Normal));
            Assert.That(ombre.Rules.OpponentDamageFactor, Is.EqualTo(0.9f));
            foreach (BattleNode normalBoss in new[] { gaara, byakuya })
                Assert.That(normalBoss.Rules.OpponentDamageFactor, Is.EqualTo(1f), normalBoss.Id);
        }

        static BattleNode Boss(string chapterId)
        {
            foreach (var node in StoryCatalog.GetChapter(chapterId).Nodes)
                if (node is BattleNode battle && battle.IsBoss) return battle;
            return null;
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

            Assert.That(StoryCatalog.CountBattles("arc2_naruto"), Is.EqualTo(6)); // 5 combats + Gaara
            Assert.That(StoryCatalog.CountBattles("arc3_bleach"), Is.EqualTo(5)); // 4 combats + Byakuya
            Assert.That(StoryCatalog.CountBattles("arc4_onepiece"), Is.EqualTo(6)); // 5 combats + Luffy
            Assert.That(StoryCatalog.CountBattles("final"), Is.EqualTo(4)); // 3 épreuves + l'Ombre
            foreach (string arc in new[] { "arc2_naruto", "arc3_bleach", "arc4_onepiece", "final" })
                Assert.That(CountKind(arc, StoryNodeKind.Dialogue), Is.InRange(2, 3), arc);
            Assert.That(CountKind("final", StoryNodeKind.Dialogue), Is.EqualTo(3)); // 2 + le dialogue de fin
            Assert.That(CountKind("arc2_naruto", StoryNodeKind.Tutorial), Is.EqualTo(2)); // clones, substitution
            Assert.That(CountKind("arc3_bleach", StoryNodeKind.Tutorial), Is.EqualTo(1));
            Assert.That(CountKind("arc4_onepiece", StoryNodeKind.Tutorial), Is.EqualTo(1));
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
            Assert.That(StoryCatalog.NextChapter("arc1_dragonball").Id, Is.EqualTo("arc2_naruto"));
            Assert.That(StoryCatalog.NextChapter("arc2_naruto").Id, Is.EqualTo("arc3_bleach"));
            Assert.That(StoryCatalog.NextChapter("arc3_bleach").Id, Is.EqualTo("arc4_onepiece"));
            Assert.That(StoryCatalog.NextChapter("arc4_onepiece").Id, Is.EqualTo("final"));
            Assert.That(StoryCatalog.NextChapter("final"), Is.Null, "après le final : fin de l'histoire V1");
            Assert.That(StoryCatalog.CountBattles("inconnu"), Is.EqualTo(0));
        }

        [Test]
        public void Dialogues_have_four_to_eight_lines()
        {
            foreach (var node in AllNodes())
                if (node is DialogueNode dialogue)
                    Assert.That(dialogue.Lines.Count, Is.InRange(4, 8), dialogue.Id);
        }

        [Test]
        public void Never_two_hard_fights_in_a_row_outside_the_boss()
        {
            foreach (var chapter in StoryCatalog.Chapters)
            {
                BattleNode previous = null;
                foreach (var node in chapter.Nodes)
                {
                    if (!(node is BattleNode battle)) continue;
                    if (previous != null && !battle.IsBoss)
                        Assert.That(previous.AiLevel == AiLevel.Hard && battle.AiLevel == AiLevel.Hard, Is.False,
                            chapter.Id + " : " + previous.Id + " puis " + battle.Id + " en Difficile");
                    previous = battle;
                }
            }
        }

        [Test]
        public void Soldiers_of_the_new_arcs_wear_another_name_and_stay_easy_or_normal()
        {
            int soldiers = 0;
            foreach (string arc in new[] { "arc2_naruto", "arc3_bleach", "arc4_onepiece" })
                foreach (var node in StoryCatalog.GetChapter(arc).Nodes)
                {
                    if (!(node is BattleNode battle) || battle.IsBoss) continue;
                    CharacterData model = Roster.Get(battle.OpponentId);
                    Assert.That(model, Is.Not.Null, battle.Id);
                    if (battle.OpponentName == model.DisplayName) continue; // un champion qui se bat sous son nom
                    soldiers++;
                    Assert.That(battle.AiLevel, Is.Not.EqualTo(AiLevel.Hard), battle.Id);
                }
            Assert.That(soldiers, Is.GreaterThanOrEqualTo(7)); // 3 + 2 + 3 soldats, champions exclus
        }

        [Test]
        public void Every_boss_names_a_real_signature_technique_of_its_opponent()
        {
            foreach (var chapter in StoryCatalog.Chapters)
                foreach (var node in chapter.Nodes)
                {
                    if (!(node is BattleNode boss) || !boss.IsBoss) continue;
                    Assert.That(boss.Phase2SignatureSlot, Is.InRange(0, 1), boss.Id + " : T1 ou T2 du boss");
                    TechniqueDef technique = Roster.Get(boss.OpponentId).DefaultTechniques[boss.Phase2SignatureSlot];
                    Assert.That(technique, Is.Not.Null, boss.Id);
                    Assert.That(boss.Phase2SignatureDescription, Does.Contain("0,"), boss.Id + " : le signal de l'attaque est chiffré");
                    Assert.That(boss.Phase2Banner.Length, Is.LessThanOrEqualTo(60), boss.Id);
                }

            // Choix de signature des quatre bosses d'arc ajoutés avec la fin de l'histoire.
            Assert.That(Boss("arc2_naruto").Phase2SignatureName, Is.EqualTo("Cercle de sable"));
            Assert.That(Boss("arc2_naruto").Phase2SignatureSlot, Is.EqualTo(1), "gaara_t2 : Tsunami de sable, zone");
            Assert.That(Boss("arc3_bleach").Phase2SignatureName, Is.EqualTo("Cage de pétales"));
            Assert.That(Boss("arc3_bleach").Phase2SignatureSlot, Is.EqualTo(0), "byakuya_t1 : Senbonzakura, les pétales");
            Assert.That(Boss("arc4_onepiece").Phase2SignatureName, Is.EqualTo("Poing géant"));
            Assert.That(Boss("arc4_onepiece").Phase2SignatureSlot, Is.EqualTo(1), "luffy_t2 : Gatling, zone");
            BattleNode ombre = Boss("final");
            Assert.That(ombre.Phase2SignatureSlot, Is.EqualTo(1), "ombre_noyau_t2 : Éclipse noire");
            TechniqueDef eclipse = Roster.Get("ombre_noyau").DefaultTechniques[ombre.Phase2SignatureSlot];
            Assert.That(eclipse.DisplayName, Is.EqualTo(ombre.Phase2SignatureName));
            Assert.That(eclipse.Startup, Is.GreaterThanOrEqualTo(ombre.Phase2TelegraphSeconds - 1e-4f));
        }

        [Test]
        public void New_arc_tutorials_follow_their_reward_and_teach_the_right_gesture()
        {
            var arc2 = StoryCatalog.GetChapter("arc2_naruto");
            Assert.That(arc2.Nodes[StoryCatalog.IndexOfNode("arc2_naruto", "arc2_r1") + 1].Id, Is.EqualTo("arc2_t1"));
            var clones = Tutorial("arc2_naruto", "arc2_t1");
            Assert.That(clones.Steps.Count, Is.EqualTo(1));
            Assert.That(clones.Steps[0].Condition.Kind, Is.EqualTo(TutorialConditionKind.UseTechnique));
            Assert.That(clones.Steps[0].Condition.TechniqueId, Is.EqualTo("ninja_clones"));

            Assert.That(arc2.Nodes[StoryCatalog.IndexOfNode("arc2_naruto", "arc2_r2") + 1].Id, Is.EqualTo("arc2_t2"));
            var substitution = Tutorial("arc2_naruto", "arc2_t2");
            Assert.That(substitution.Steps[0].Condition.Kind, Is.EqualTo(TutorialConditionKind.SubstituteTimes));
            Assert.That(substitution.Steps[0].Condition.Amount, Is.EqualTo(1f));
            Assert.That(substitution.Steps[0].DummyAttacks, Is.True, "le mannequin frappe : la substitution a un sens");

            var arc3 = StoryCatalog.GetChapter("arc3_bleach");
            Assert.That(arc3.Nodes[StoryCatalog.IndexOfNode("arc3_bleach", "arc3_r1") + 1].Id, Is.EqualTo("arc3_t1"));
            var blade = Tutorial("arc3_bleach", "arc3_t1");
            Assert.That(blade.Steps[0].Condition.Kind, Is.EqualTo(TutorialConditionKind.UseTechnique));
            Assert.That(blade.Steps[0].Condition.TechniqueId, Is.EqualTo("zanpakuto_liberee"));

            var arc4 = StoryCatalog.GetChapter("arc4_onepiece");
            Assert.That(arc4.Nodes[StoryCatalog.IndexOfNode("arc4_onepiece", "arc4_r1") + 1].Id, Is.EqualTo("arc4_t1"));
            var haki = Tutorial("arc4_onepiece", "arc4_t1");
            Assert.That(haki.Steps[0].Condition.Kind, Is.EqualTo(TutorialConditionKind.PerfectGuard));
            Assert.That(haki.Steps[0].Condition.Amount, Is.EqualTo(2f));
            Assert.That(haki.Steps[0].DummyAttacks, Is.True);
            Assert.That(StoryCatalog.IndexOfNode("arc4_onepiece", "arc4_r1"), Is.LessThan(StoryCatalog.IndexOfNode("arc4_onepiece", "arc4_r2")));
        }

        static TutorialNode Tutorial(string chapterId, string nodeId) =>
            (TutorialNode)StoryCatalog.GetNode(chapterId, StoryCatalog.IndexOfNode(chapterId, nodeId));

        [Test]
        public void Each_new_arc_teaches_before_its_boss_and_the_final_form_comes_right_before_the_shadow()
        {
            foreach (string arc in new[] { "arc2_naruto", "arc3_bleach", "arc4_onepiece", "final" })
            {
                var chapter = StoryCatalog.GetChapter(arc);
                int boss = StoryCatalog.IndexOfNode(arc, chapter.Id.StartsWith("arc") ? chapter.Id.Split('_')[0] + "_boss" : "final_boss");
                Assert.That(boss, Is.GreaterThan(0), arc);
                for (int i = 0; i < chapter.Nodes.Count; i++)
                    if (chapter.Nodes[i] is RewardNode) Assert.That(i, Is.LessThan(boss), "récompense avant le boss : " + chapter.Nodes[i].Id);
            }
            var final = StoryCatalog.GetChapter("final");
            int shadow = StoryCatalog.IndexOfNode("final", "final_boss");
            Assert.That(final.Nodes[shadow - 1].Id, Is.EqualTo("final_r1"));
            Assert.That(((RewardNode)final.Nodes[shadow - 1]).UnlockedSkillId, Is.EqualTo("noyau_forme_finale"));
            Assert.That(((BattleNode)final.Nodes[StoryCatalog.IndexOfNode("final", "final_c1")]).OpponentId, Is.EqualTo("goku"));
            Assert.That(((BattleNode)final.Nodes[StoryCatalog.IndexOfNode("final", "final_c2")]).OpponentId, Is.EqualTo("naruto"));
            Assert.That(((BattleNode)final.Nodes[StoryCatalog.IndexOfNode("final", "final_c3")]).OpponentId, Is.EqualTo("ichigo"));
        }

        [Test]
        public void The_final_chapter_closes_the_story_under_a_starry_sky()
        {
            var final = StoryCatalog.GetChapter("final");
            var end = (ChapterEndNode)final.Nodes[final.Nodes.Count - 1];
            Assert.That(end.NextChapterId, Is.Empty);
            Assert.That(end.Title, Does.Contain("Fin de l'histoire V1"));
            string[] lines = end.Epilogue.Split('\n');
            Assert.That(lines[lines.Length - 1], Does.Contain("ciel étoilé"), "dernière image : le ciel étoilé");
            // le dialogue de fin précède la fin du chapitre, après le boss
            Assert.That(final.Nodes[final.Nodes.Count - 2].Id, Is.EqualTo("final_d3"));
            Assert.That(StoryCatalog.IndexOfNode("final", "final_boss"), Is.LessThan(StoryCatalog.IndexOfNode("final", "final_d3")));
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
