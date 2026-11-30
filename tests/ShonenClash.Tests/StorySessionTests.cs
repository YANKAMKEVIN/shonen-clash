using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;

namespace ShonenClash.Tests
{
    public class StorySessionTests
    {
        static BattleResult Win(AiLevel level = AiLevel.Normal) => new BattleResult(true, ComboGrade.B, 0.6f, level, 5);
        static BattleResult Loss() => new BattleResult(false, ComboGrade.D, 0f, AiLevel.Normal, 1);

        /// <summary>Joue le nœud courant comme le ferait le StoryRunner (victoire à chaque combat).</summary>
        static void PlayCurrent(StorySession s)
        {
            switch (s.CurrentNode.Kind)
            {
                case StoryNodeKind.Dialogue: Assert.That(s.CompleteDialogue(), Is.True); break;
                case StoryNodeKind.Tutorial: Assert.That(s.CompleteTutorial(), Is.True); break;
                case StoryNodeKind.Reward: Assert.That(s.ClaimReward(), Is.Not.Null); break;
                case StoryNodeKind.Battle: Assert.That(s.ResolveBattle(Win(((BattleNode)s.CurrentNode).AiLevel)).Won, Is.True); break;
                case StoryNodeKind.ChapterEnd: Assert.That(s.CompleteChapter(), Is.Not.Null); break;
            }
        }

        static void PlayUntil(StorySession s, string nodeId)
        {
            for (int guard = 0; guard < 100 && s.CurrentNode != null && s.CurrentNode.Id != nodeId; guard++) PlayCurrent(s);
            Assert.That(s.CurrentNode?.Id, Is.EqualTo(nodeId));
        }

        [Test]
        public void A_new_profile_starts_on_the_prologue_dialogue_and_only_the_right_action_advances()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            Assert.That(s.CurrentChapterId, Is.EqualTo("prologue"));
            Assert.That(s.CurrentNode.Id, Is.EqualTo("prologue_d1"));
            Assert.That(s.CanContinue, Is.True);
            Assert.That(s.CompleteTutorial(), Is.False);
            Assert.That(s.ClaimReward(), Is.Null);
            Assert.That(s.ResolveBattle(Win()), Is.Null);
            Assert.That(s.CompleteChapter(), Is.Null);
            Assert.That(s.PrepareBattle(), Is.Null, "pas de combat sur un dialogue");
            Assert.That(s.CompleteDialogue(), Is.True);
            Assert.That(s.CurrentNode.Id, Is.EqualTo("prologue_t1"));
            Assert.That(StorySession.Describe(s.CurrentNode), Is.EqualTo("Tutoriel : Premiers pas"));
        }

        [Test]
        public void Tutorial_setup_uses_the_training_dummy_and_keeps_the_required_technique()
        {
            var profile = PlayerProfile.CreateNew();
            profile.UnequipTechnique(0);
            var s = new StorySession(profile);
            PlayUntil(s, "prologue_t1");
            StoryBattleSetup setup = s.PrepareBattle();
            Assert.That(setup.IsTutorial, Is.True);
            Assert.That(setup.Tutorial.Id, Is.EqualTo("prologue_t1"));
            Assert.That(setup.OpponentId, Is.EqualTo(StoryBattleSetup.TutorialDummyCharacterId));
            Assert.That(setup.OpponentName, Is.EqualTo("Mannequin d'entraînement"));
            Assert.That(setup.ArenaId, Is.EqualTo("noyau"));
            Assert.That(setup.RoundsToWin, Is.EqualTo(1));
            Assert.That(setup.HeroTechniqueIds, Does.Contain("noyau_tir"), "l'étape T1 doit rester faisable");
            Assert.That(profile.GetEquippedTechnique(0), Is.Null, "le profil n'est pas modifié");
        }

        [Test]
        public void Battle_setup_copies_the_rules_of_the_node()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayUntil(s, "prologue_c1");
            StoryBattleSetup setup = s.PrepareBattle();
            Assert.That(setup.IsTutorial, Is.False);
            Assert.That(setup.ChapterId, Is.EqualTo("prologue"));
            Assert.That(setup.NodeId, Is.EqualTo("prologue_c1"));
            Assert.That(setup.OpponentId, Is.EqualTo("kevin"));
            Assert.That(setup.OpponentName, Is.EqualTo("Écho de Kevin"));
            Assert.That(setup.AiLevel, Is.EqualTo(AiLevel.Easy));
            Assert.That(setup.RoundsToWin, Is.EqualTo(1));
            Assert.That(setup.RoundSeconds, Is.EqualTo(60f));
            Assert.That(setup.OpponentHpFactor, Is.EqualTo(0.6f));
            Assert.That(setup.OpponentDamageFactor, Is.EqualTo(0.7f));
            Assert.That(setup.HeroHpCapped, Is.True);
            Assert.That(setup.HeroHpCap, Is.EqualTo(1000f));
            Assert.That(setup.HeroTechniqueIds[0], Is.EqualTo("noyau_tir"));
            Assert.That(setup.HeroModifiers.HpMultiplier, Is.EqualTo(1f));
        }

        [Test]
        public void A_defeat_gives_consolation_xp_and_stays_on_the_battle_a_victory_advances()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayUntil(s, "prologue_c1");
            BattleOutcome lost = s.ResolveBattle(Loss());
            Assert.That(lost.Won, Is.False);
            Assert.That(lost.Report.Xp.Total, Is.GreaterThan(0));
            Assert.That(s.CurrentNode.Id, Is.EqualTo("prologue_c1"), "Réessayer rejoue le même combat");
            Assert.That(s.Profile.Story.IsCleared("prologue_c1"), Is.False);

            BattleOutcome won = s.ResolveBattle(Win(AiLevel.Easy));
            Assert.That(won.Won, Is.True);
            Assert.That(won.Report.FirstVictory, Is.True);
            Assert.That(won.After.TotalXp - won.Before.TotalXp, Is.EqualTo(won.Report.Xp.Total));
            Assert.That(s.Profile.Story.IsCleared("prologue_c1"), Is.True);
            Assert.That(s.CurrentNode.Id, Is.EqualTo("prologue_c2"));
            Assert.That(s.Profile.Stats.BattlesPlayed, Is.EqualTo(2));
        }

        [Test]
        public void Boss_nodes_point_to_their_signature_technique_slot()
        {
            var prologueBoss = (BattleNode)StoryCatalog.GetNode("prologue", StoryCatalog.IndexOfNode("prologue", "prologue_boss"));
            Assert.That(prologueBoss.Phase2SignatureSlot, Is.EqualTo(1));
            TechniqueDef onde = Roster.Get(prologueBoss.OpponentId).DefaultTechniques[prologueBoss.Phase2SignatureSlot];
            Assert.That(onde.DisplayName, Is.EqualTo(prologueBoss.Phase2SignatureName));
            Assert.That(onde.Startup, Is.GreaterThanOrEqualTo(prologueBoss.Phase2TelegraphSeconds - 1e-4f));

            var arcBoss = (BattleNode)StoryCatalog.GetNode("arc1_ambre", StoryCatalog.IndexOfNode("arc1_ambre", "arc1_boss"));
            Assert.That(arcBoss.Phase2SignatureSlot, Is.EqualTo(0), "Odai : sa technique 1 plus souvent");
            Assert.That(Roster.Get(arcBoss.OpponentId).DefaultTechniques[0], Is.Not.Null);

            var normal = (BattleNode)StoryCatalog.GetNode("prologue", StoryCatalog.IndexOfNode("prologue", "prologue_c1"));
            Assert.That(normal.Phase2SignatureSlot, Is.EqualTo(-1));
        }

        [Test]
        public void Chapter_map_shows_progress_then_completion()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            var statuses = s.GetAllStatuses();
            Assert.That(statuses.Count, Is.EqualTo(StoryCatalog.Chapters.Count));
            Assert.That(statuses[0].State, Is.EqualTo(ChapterState.InProgress));
            Assert.That(statuses[0].BattlesCleared, Is.EqualTo(0));
            Assert.That(statuses[0].BattleCount, Is.EqualTo(StoryCatalog.CountBattles("prologue")));
            Assert.That(statuses[1].State, Is.EqualTo(ChapterState.Locked));

            PlayUntil(s, "prologue_d2");
            Assert.That(s.GetStatus(StoryCatalog.GetChapter("prologue")).BattlesCleared, Is.EqualTo(2));

            PlayUntil(s, "arc1_d1");
            statuses = s.GetAllStatuses();
            Assert.That(statuses[0].State, Is.EqualTo(ChapterState.Completed));
            Assert.That(statuses[0].BattlesCleared, Is.EqualTo(statuses[0].BattleCount));
            Assert.That(statuses[1].State, Is.EqualTo(ChapterState.InProgress));
        }

        [Test]
        public void Prologue_reward_and_chapter_end_release_the_level_cap()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayUntil(s, "prologue_r1");
            RewardOutcome reward = s.ClaimReward();
            Assert.That(reward.Node.Xp, Is.EqualTo(150));
            Assert.That(reward.After.TotalXp - reward.Before.TotalXp, Is.EqualTo(150));
            Assert.That(reward.EquippedSlot, Is.EqualTo(0), "noyau_tir déjà équipé en T1");
            Assert.That(s.Profile.Level, Is.LessThanOrEqualTo(LevelCaps.ForChapter("prologue")));

            Assert.That(s.CurrentNode.Kind, Is.EqualTo(StoryNodeKind.ChapterEnd));
            ChapterEndOutcome end = s.CompleteChapter();
            Assert.That(end.StoryFinished, Is.False);
            Assert.That(end.NextChapterId, Is.EqualTo("arc1_ambre"));
            Assert.That(end.NextChapter, Is.Not.Null);
            Assert.That(end.After.Level, Is.GreaterThanOrEqualTo(end.Before.Level));
            Assert.That(s.CurrentNode.Id, Is.EqualTo("arc1_d1"));
            Assert.That(s.CurrentNodeIndex, Is.EqualTo(0));
        }

        [Test]
        public void Arc1_teleport_reward_is_unlocked_and_equipped_even_with_full_slots()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayUntil(s, "arc1_d1");
            // Le joueur achète la Frappe : T1 et T2 sont pleins, T3 est verrouillé avant l'arc 2.
            Assert.That(s.Profile.TryUnlockSkill("noyau_frappe"), Is.EqualTo(SkillUnlockStatus.Ok));
            Assert.That(s.Profile.GetEquippedTechnique(1), Is.EqualTo("noyau_frappe"));
            Assert.That(s.Profile.IsSlotUnlocked(2), Is.False);

            PlayUntil(s, "arc1_r1");
            RewardOutcome reward = s.ClaimReward();
            Assert.That(reward.GrantedSkillId, Is.EqualTo("souffle_eclair"));
            Assert.That(s.Profile.IsSkillUnlocked("souffle_eclair"), Is.True, "offerte même sans le prérequis « esquive »");
            Assert.That(reward.EquippedTechniqueId, Is.EqualTo("souffle_eclair"));
            Assert.That(reward.EquippedSlot, Is.EqualTo(1));
            Assert.That(s.Profile.GetEquippedTechnique(1), Is.EqualTo("souffle_eclair"));

            Assert.That(s.CurrentNode.Id, Is.EqualTo("arc1_t1"));
            s.Profile.UnequipTechnique(1);
            StoryBattleSetup setup = s.PrepareBattle();
            Assert.That(setup.HeroTechniqueIds, Does.Contain("souffle_eclair"), "le tutoriel la remet pour sa durée");
            Assert.That(setup.ArenaId, Is.EqualTo("cimes_ambre"));
        }

        [Test]
        public void Whole_prologue_and_arc1_can_be_finished_and_arc2_starts_on_its_first_dialogue()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayUntil(s, "arc2_d1");

            Assert.That(s.CanContinue, Is.True);
            Assert.That(s.CurrentChapterId, Is.EqualTo("arc2_lanternes"));
            Assert.That(s.CurrentChapter.ArenaId, Is.EqualTo("val_lanternes"));
            Assert.That(s.IsWaitingForContent, Is.False);
            Assert.That(s.IsStoryFinished, Is.False);
            Assert.That(s.Profile.IsSkillUnlocked("souffle_eclair"), Is.True);
            Assert.That(s.Profile.IsSkillUnlocked("souffle_aura"), Is.True);
            Assert.That(s.Profile.Level, Is.LessThanOrEqualTo(LevelCaps.ForChapter("arc2_lanternes")));
            Assert.That(s.Profile.Level, Is.GreaterThan(5));
            ChapterStatus prologue = s.GetStatus(StoryCatalog.GetChapter("prologue"));
            ChapterStatus arc1 = s.GetStatus(StoryCatalog.GetChapter("arc1_ambre"));
            Assert.That(prologue.State, Is.EqualTo(ChapterState.Completed));
            Assert.That(arc1.State, Is.EqualTo(ChapterState.Completed));
            Assert.That(arc1.BattlesCleared, Is.EqualTo(arc1.BattleCount));
            Assert.That(s.GetStatus(StoryCatalog.GetChapter("arc2_lanternes")).State, Is.EqualTo(ChapterState.InProgress));
            Assert.That(s.GetStatus(StoryCatalog.GetChapter("final")).State, Is.EqualTo(ChapterState.Locked));
        }

        [Test]
        public void Arc2_clones_are_equipped_for_the_tutorial_and_substitution_needs_no_slot()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayUntil(s, "arc2_r1");
            RewardOutcome clones = s.ClaimReward();
            Assert.That(clones.GrantedSkillId, Is.EqualTo("encre_doubles"));
            Assert.That(clones.EquippedTechniqueId, Is.EqualTo("encre_doubles"));
            Assert.That(s.Profile.GetEquippedTechnique(clones.EquippedSlot), Is.EqualTo("encre_doubles"));

            Assert.That(s.CurrentNode.Id, Is.EqualTo("arc2_t1"));
            s.Profile.UnequipTechnique(clones.EquippedSlot);
            StoryBattleSetup tutorial = s.PrepareBattle();
            Assert.That(tutorial.IsTutorial, Is.True);
            Assert.That(tutorial.ArenaId, Is.EqualTo("val_lanternes"));
            Assert.That(tutorial.HeroTechniqueIds, Does.Contain("encre_doubles"), "le tutoriel remet les clones");
            Assert.That(s.CompleteTutorial(), Is.True);

            PlayUntil(s, "arc2_r2");
            RewardOutcome substitution = s.ClaimReward();
            Assert.That(substitution.GrantedSkillId, Is.EqualTo("encre_substitution"));
            Assert.That(substitution.EquippedTechniqueId, Is.Empty, "encre_substitution est un passif, pas une technique équipable");
            Assert.That(s.CurrentNode.Id, Is.EqualTo("arc2_t2"));
            Assert.That(s.PrepareBattle().Tutorial.Steps[0].Condition.Kind, Is.EqualTo(TutorialConditionKind.SubstituteTimes));
        }

        [Test]
        public void Boss_setups_carry_their_difficulty_and_damage_factor()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayUntil(s, "arc2_boss");
            StoryBattleSetup tessa = s.PrepareBattle();
            Assert.That(tessa.IsBoss, Is.True);
            Assert.That(tessa.OpponentId, Is.EqualTo("tessa"));
            Assert.That(tessa.AiLevel, Is.EqualTo(AiLevel.Normal));
            Assert.That(tessa.OpponentDamageFactor, Is.EqualTo(1f));
            Assert.That(tessa.RoundSeconds, Is.EqualTo(120f));

            PlayUntil(s, "arc4_boss");
            StoryBattleSetup brakka = s.PrepareBattle();
            Assert.That(brakka.ArenaId, Is.EqualTo("archipel_marees"));
            Assert.That(brakka.AiLevel, Is.EqualTo(AiLevel.Hard));
            Assert.That(brakka.OpponentDamageFactor, Is.EqualTo(0.85f));
            Assert.That(brakka.HeroTechniqueIds, Does.Contain("maree_courant").Or.Contain("resonance_liberee"),
                "les techniques gagnées sont équipées");

            PlayUntil(s, "final_boss");
            StoryBattleSetup ombre = s.PrepareBattle();
            Assert.That(ombre.ArenaId, Is.EqualTo("noyau_final"));
            Assert.That(ombre.OpponentId, Is.EqualTo("ombre_noyau"));
            Assert.That(ombre.AiLevel, Is.EqualTo(AiLevel.Normal));
            Assert.That(ombre.OpponentDamageFactor, Is.EqualTo(0.9f));
            Assert.That(s.Profile.IsSkillUnlocked("noyau_forme_finale"), Is.True, "la forme finale précède l'Ombre");
        }

        [Test]
        public void Progress_survives_a_save_and_reload_after_each_node()
        {
            var store = new InMemorySaveStore();
            var repository = new ProfileRepository(store);
            var s = new StorySession(repository.Load().Profile);
            for (int i = 0; i < 6; i++)
            {
                PlayCurrent(s);
                repository.Save(s.Profile);
                var reloaded = new StorySession(repository.Load().Profile);
                Assert.That(reloaded.CurrentNode.Id, Is.EqualTo(s.CurrentNode.Id));
                Assert.That(reloaded.Profile.TotalXp, Is.EqualTo(s.Profile.TotalXp));
                s = reloaded;
            }
            Assert.That(s.CurrentNode.Id, Is.EqualTo("prologue_r1"), "d1, t1, c1, c2, d2, boss joués");
            Assert.That(s.Profile.Story.IsCleared("prologue_boss"), Is.True);
        }

        [Test]
        public void Level_snapshot_ratio_is_bounded()
        {
            var profile = PlayerProfile.CreateNew();
            LevelSnapshot fresh = LevelSnapshot.Of(profile);
            Assert.That(fresh.Level, Is.EqualTo(1));
            Assert.That(fresh.Ratio, Is.EqualTo(0f));
            profile.GrantXp(100000);
            LevelSnapshot capped = LevelSnapshot.Of(profile);
            Assert.That(capped.Capped, Is.True);
            Assert.That(capped.Ratio, Is.EqualTo(1f));
        }

        [Test]
        public void Three_defeats_on_the_same_fight_offer_easy_for_this_fight_only()
        {
            var s = new StorySession(PlayerProfile.CreateNew());
            PlayUntil(s, "prologue_c1");
            Assert.That(s.PrepareBattle().Difficulty, Is.EqualTo(StoryDifficulty.Normal));
            s.ResolveBattle(Loss());
            s.ResolveBattle(Loss());
            Assert.That(s.ShouldOfferEasyFight, Is.False, "deux défaites : pas encore");
            s.ResolveBattle(Loss());
            Assert.That(s.ConsecutiveDefeats, Is.EqualTo(3));
            Assert.That(s.ShouldOfferEasyFight, Is.True);
            Assert.That(ShonenClash.Core.Modes.StoryDifficultyRules.EasyOfferText(3), Does.Contain("FACILE"));

            Assert.That(s.AcceptEasyFight(), Is.True);
            Assert.That(s.PrepareBattle().Difficulty, Is.EqualTo(StoryDifficulty.Easy));
            Assert.That(s.Profile.Options.StoryDifficulty, Is.EqualTo(StoryDifficulty.Normal), "l'option globale ne change pas");
            Assert.That(s.ShouldOfferEasyFight, Is.False, "déjà en facile");

            s.ResolveBattle(Win());
            Assert.That(s.CurrentNode.Id, Is.Not.EqualTo("prologue_c1"));
            Assert.That(s.ConsecutiveDefeats, Is.Zero);
            PlayUntil(s, "prologue_c2");
            Assert.That(s.PrepareBattle().Difficulty, Is.EqualTo(StoryDifficulty.Normal), "le combat suivant revient à l'option");
        }

        [Test]
        public void Declining_asks_again_three_defeats_later_and_easy_players_are_never_asked()
        {
            Assert.That(ShonenClash.Core.Modes.StoryDifficultyRules.ShouldOfferEasy(3, StoryDifficulty.Hard), Is.True);
            Assert.That(ShonenClash.Core.Modes.StoryDifficultyRules.ShouldOfferEasy(4, StoryDifficulty.Normal), Is.False, "refusé à 3");
            Assert.That(ShonenClash.Core.Modes.StoryDifficultyRules.ShouldOfferEasy(6, StoryDifficulty.Normal), Is.True);
            Assert.That(ShonenClash.Core.Modes.StoryDifficultyRules.ShouldOfferEasy(9, StoryDifficulty.Easy), Is.False);

            var p = PlayerProfile.CreateNew();
            p.Options.StoryDifficulty = StoryDifficulty.Easy;
            var s = new StorySession(p);
            PlayUntil(s, "prologue_c1");
            for (int i = 0; i < 3; i++) s.ResolveBattle(Loss());
            Assert.That(s.ShouldOfferEasyFight, Is.False);
        }
    }
}
