using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    public class ProgressionXpTests
    {
        static PlayerProfile InChapter(string chapter)
        {
            var p = PlayerProfile.CreateNew();
            p.Story.CurrentChapter = chapter;
            return p;
        }

        // ---------- Courbe ----------

        [Test]
        public void Curve_is_strictly_increasing_and_positive()
        {
            int previous = 0;
            for (int level = 1; level < XpCurve.MaxLevel; level++)
            {
                int need = XpCurve.XpToNext(level);
                Assert.That(need, Is.GreaterThan(0), "niveau " + level);
                Assert.That(need, Is.GreaterThanOrEqualTo(previous), "la courbe ne doit jamais baisser (niveau " + level + ")");
                previous = need;
            }
            for (int level = 2; level <= XpCurve.MaxLevel; level++)
                Assert.That(XpCurve.TotalXpForLevel(level), Is.GreaterThan(XpCurve.TotalXpForLevel(level - 1)));
        }

        [Test]
        public void Curve_has_no_xp_at_max_level_or_out_of_range()
        {
            Assert.That(XpCurve.XpToNext(XpCurve.MaxLevel), Is.EqualTo(0));
            Assert.That(XpCurve.XpToNext(0), Is.EqualTo(0));
            Assert.That(XpCurve.XpToNext(99), Is.EqualTo(0));
            Assert.That(XpCurve.TotalXpForLevel(1), Is.EqualTo(0));
        }

        [Test]
        public void Curve_total_and_level_lookup_are_consistent()
        {
            for (int level = 1; level <= XpCurve.MaxLevel; level++)
            {
                int total = XpCurve.TotalXpForLevel(level);
                Assert.That(XpCurve.LevelForTotalXp(total), Is.EqualTo(level));
                if (level > 1) Assert.That(XpCurve.LevelForTotalXp(total - 1), Is.EqualTo(level - 1));
            }
            Assert.That(XpCurve.LevelForTotalXp(int.MaxValue), Is.EqualTo(XpCurve.MaxLevel));
            Assert.That(XpCurve.LevelForTotalXp(-5), Is.EqualTo(1));
        }

        [Test]
        public void Curve_total_to_max_level_is_reachable_with_story_income()
        {
            // Environ 36 combats d'histoire, rang B, la moitié des PV, IA normale, première victoire : ~190 XP chacun.
            int perFight = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 0.5f, AiLevel.Normal), true).Total;
            int total = XpCurve.TotalXpForLevel(XpCurve.MaxLevel);
            Assert.That(total, Is.InRange(4000, 12000));
            Assert.That(perFight * 36, Is.GreaterThan(total), "les 6 chapitres suffisent pour finir au niveau 40");
            Assert.That(perFight * 20, Is.LessThan(total), "mais pas en quelques combats");
        }

        // ---------- Plafonds ----------

        [Test]
        public void Caps_match_the_design_per_chapter()
        {
            Assert.That(LevelCaps.ForChapter(ChapterIds.Prologue), Is.EqualTo(5));
            Assert.That(LevelCaps.ForChapter(ChapterIds.Arc1Dragonball), Is.EqualTo(12));
            Assert.That(LevelCaps.ForChapter(ChapterIds.Arc2Naruto), Is.EqualTo(20));
            Assert.That(LevelCaps.ForChapter(ChapterIds.Arc3Bleach), Is.EqualTo(28));
            Assert.That(LevelCaps.ForChapter(ChapterIds.Arc4Onepiece), Is.EqualTo(36));
            Assert.That(LevelCaps.ForChapter(ChapterIds.Final), Is.EqualTo(40));
            Assert.That(LevelCaps.ForChapter("inconnu"), Is.EqualTo(5), "chapitre inconnu = plafond du prologue");
        }

        [Test]
        public void Xp_beyond_cap_is_kept_but_does_not_raise_the_level()
        {
            var p = InChapter(ChapterIds.Prologue);
            LevelUpResult r = p.GrantXp(100000);
            Assert.That(p.Level, Is.EqualTo(5));
            Assert.That(p.TotalXp, Is.EqualTo(100000));
            Assert.That(r.CappedByChapter, Is.True);
            Assert.That(p.IsLevelCapped, Is.True);
            Assert.That(p.PendingLevels, Is.GreaterThan(0));
            Assert.That(p.BankedXp, Is.GreaterThan(0));
        }

        [Test]
        public void Advancing_chapter_releases_banked_xp()
        {
            var p = InChapter(ChapterIds.Prologue);
            p.GrantXp(XpCurve.TotalXpForLevel(15));
            Assert.That(p.Level, Is.EqualTo(5));

            LevelUpResult r = p.AdvanceChapter();
            Assert.That(p.Story.CurrentChapter, Is.EqualTo(ChapterIds.Arc1Dragonball));
            Assert.That(p.Level, Is.EqualTo(12), "plafonné par le nouveau chapitre");
            Assert.That(r.OldLevel, Is.EqualTo(5));
            Assert.That(r.LevelsGained, Is.EqualTo(7));
            Assert.That(r.CappedByChapter, Is.True, "il reste de l'XP pour monter au-delà de 12");

            p.AdvanceChapter();
            Assert.That(p.Level, Is.EqualTo(15));
        }

        [Test]
        public void Advancing_resets_node_index_and_stops_at_final_chapter()
        {
            var p = InChapter(ChapterIds.Final);
            p.Story.SetNextNodeIndex(7);
            LevelUpResult r = p.AdvanceChapter();
            Assert.That(p.Story.CurrentChapter, Is.EqualTo(ChapterIds.Final));
            Assert.That(p.Story.NextNodeIndex, Is.EqualTo(7), "pas de chapitre après le final : rien ne bouge");
            Assert.That(r.LeveledUp, Is.False);

            var q = InChapter(ChapterIds.Prologue);
            q.Story.SetNextNodeIndex(4);
            q.AdvanceChapter();
            Assert.That(q.Story.NextNodeIndex, Is.EqualTo(0));
        }

        [Test]
        public void One_reward_can_raise_several_levels_and_give_skill_points()
        {
            var p = InChapter(ChapterIds.Arc1Dragonball);
            LevelUpResult r = p.GrantXp(XpCurve.TotalXpForLevel(9));
            Assert.That(r.OldLevel, Is.EqualTo(1));
            Assert.That(r.NewLevel, Is.EqualTo(9));
            Assert.That(r.LevelsGained, Is.EqualTo(8));
            Assert.That(r.SkillPointsGained, Is.EqualTo(8));
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(8));
            Assert.That(r.CappedByChapter, Is.False);
        }

        [Test]
        public void Progress_inside_a_level_is_tracked()
        {
            var p = InChapter(ChapterIds.Arc1Dragonball);
            int need = XpCurve.XpToNext(1);
            p.GrantXp(need + 7);
            Assert.That(p.Level, Is.EqualTo(2));
            Assert.That(p.CurrentXp, Is.EqualTo(7));
            Assert.That(p.XpToNextLevel, Is.EqualTo(XpCurve.XpToNext(2)));
        }

        [Test]
        public void Negative_or_zero_xp_changes_nothing()
        {
            var p = PlayerProfile.CreateNew();
            LevelUpResult r = p.GrantXp(-50);
            Assert.That(p.TotalXp, Is.EqualTo(0));
            Assert.That(r.LeveledUp, Is.False);
            p.GrantXp(0);
            Assert.That(p.TotalXp, Is.EqualTo(0));
        }

        [Test]
        public void Level_stops_at_forty_in_the_final_chapter()
        {
            var p = InChapter(ChapterIds.Final);
            p.GrantXp(1000000);
            Assert.That(p.Level, Is.EqualTo(40));
            Assert.That(p.XpToNextLevel, Is.EqualTo(0));
            Assert.That(p.SkillPointsEarned, Is.EqualTo(39));
        }

        [Test]
        public void Playing_the_whole_story_reaches_level_forty()
        {
            var p = PlayerProfile.CreateNew();
            int[] fightsPerChapter = { 4, 6, 7, 7, 7, 7 };
            AiLevel[] ai = { AiLevel.Easy, AiLevel.Normal, AiLevel.Normal, AiLevel.Hard, AiLevel.Hard, AiLevel.Hard };
            for (int chapter = 0; chapter < fightsPerChapter.Length; chapter++)
            {
                for (int fight = 0; fight < fightsPerChapter[chapter]; fight++)
                    p.RecordBattle(p.Story.CurrentChapter + "_c" + fight, new BattleResult(true, ComboGrade.B, 0.5f, ai[chapter]));
                Assert.That(p.Level, Is.LessThanOrEqualTo(LevelCaps.ForChapter(p.Story.CurrentChapter)));
                p.AdvanceChapter();
            }
            Assert.That(p.Level, Is.EqualTo(40));
        }

        // ---------- Récompenses ----------

        [Test]
        public void Defeat_gives_small_consolation_without_bonuses()
        {
            XpBreakdown loss = XpRewards.Compute(new BattleResult(false, ComboGrade.S, 1f, AiLevel.Normal), true);
            XpBreakdown win = XpRewards.Compute(new BattleResult(true, ComboGrade.D, 0f, AiLevel.Normal), false);
            Assert.That(loss.Total, Is.EqualTo(XpRewards.DefeatBase));
            Assert.That(loss.FirstVictoryBonus, Is.EqualTo(0));
            Assert.That(loss.RankBonus, Is.EqualTo(0));
            Assert.That(loss.Total, Is.LessThan(win.Total));
        }

        [Test]
        public void Better_rank_gives_more_xp()
        {
            int previous = -1;
            foreach (ComboGrade grade in new[] { ComboGrade.D, ComboGrade.C, ComboGrade.B, ComboGrade.A, ComboGrade.S })
            {
                int xp = XpRewards.Compute(new BattleResult(true, grade, 0.5f, AiLevel.Normal), false).Total;
                Assert.That(xp, Is.GreaterThan(previous), grade.ToString());
                previous = xp;
            }
        }

        [Test]
        public void More_hp_left_and_harder_ai_give_more_xp()
        {
            int low = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 0.1f, AiLevel.Normal), false).Total;
            int high = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 1f, AiLevel.Normal), false).Total;
            Assert.That(high, Is.GreaterThan(low));

            int easy = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 0.5f, AiLevel.Easy), false).Total;
            int normal = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 0.5f, AiLevel.Normal), false).Total;
            int hard = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 0.5f, AiLevel.Hard), false).Total;
            Assert.That(easy, Is.LessThan(normal));
            Assert.That(normal, Is.LessThan(hard));
        }

        [Test]
        public void Hp_fraction_out_of_range_is_clamped()
        {
            int over = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 7f, AiLevel.Normal), false).Total;
            int full = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 1f, AiLevel.Normal), false).Total;
            int under = XpRewards.Compute(new BattleResult(true, ComboGrade.B, -3f, AiLevel.Normal), false).Total;
            int zero = XpRewards.Compute(new BattleResult(true, ComboGrade.B, 0f, AiLevel.Normal), false).Total;
            int nan = XpRewards.Compute(new BattleResult(true, ComboGrade.B, float.NaN, AiLevel.Normal), false).Total;
            Assert.That(over, Is.EqualTo(full));
            Assert.That(under, Is.EqualTo(zero));
            Assert.That(nan, Is.EqualTo(zero));
        }

        [Test]
        public void Breakdown_total_is_sum_of_parts()
        {
            XpBreakdown b = XpRewards.Compute(new BattleResult(true, ComboGrade.A, 0.8f, AiLevel.Hard), true);
            Assert.That(b.Total, Is.EqualTo(b.Base + b.RankBonus + b.HpBonus + b.AiAdjustment + b.FirstVictoryBonus));
            Assert.That(b.FirstVictoryBonus, Is.EqualTo(XpRewards.FirstVictoryBonusXp));
        }

        [Test]
        public void First_victory_bonus_applies_only_once_per_node()
        {
            var p = PlayerProfile.CreateNew();
            var result = new BattleResult(true, ComboGrade.C, 0.6f, AiLevel.Normal);
            BattleReport first = p.RecordBattle("prologue_c1", result);
            BattleReport second = p.RecordBattle("prologue_c1", result);
            BattleReport other = p.RecordBattle("prologue_c2", result);
            Assert.That(first.FirstVictory, Is.True);
            Assert.That(second.FirstVictory, Is.False);
            Assert.That(other.FirstVictory, Is.True);
            Assert.That(first.Xp.Total - second.Xp.Total, Is.EqualTo(XpRewards.FirstVictoryBonusXp));
        }

        [Test]
        public void A_defeat_does_not_clear_the_node_nor_give_the_first_bonus()
        {
            var p = PlayerProfile.CreateNew();
            BattleReport loss = p.RecordBattle("prologue_c1", new BattleResult(false, ComboGrade.D, 0f, AiLevel.Normal));
            Assert.That(loss.FirstVictory, Is.False);
            Assert.That(p.Story.IsCleared("prologue_c1"), Is.False);
            BattleReport win = p.RecordBattle("prologue_c1", new BattleResult(true, ComboGrade.D, 0.2f, AiLevel.Normal));
            Assert.That(win.FirstVictory, Is.True);
        }

        [Test]
        public void Recording_battles_updates_stats_and_best_rank()
        {
            var p = PlayerProfile.CreateNew();
            BattleReport a = p.RecordBattle("prologue_c1", new BattleResult(true, ComboGrade.C, 0.5f, AiLevel.Easy, 6));
            BattleReport b = p.RecordBattle("prologue_c1", new BattleResult(true, ComboGrade.S, 0.5f, AiLevel.Easy, 11));
            BattleReport c = p.RecordBattle("prologue_c1", new BattleResult(true, ComboGrade.B, 0.5f, AiLevel.Easy, 3));
            p.RecordBattle("prologue_c2", new BattleResult(false, ComboGrade.D, 0f, AiLevel.Easy, 2));
            Assert.That(a.NewBestRank, Is.True);
            Assert.That(b.NewBestRank, Is.True);
            Assert.That(c.NewBestRank, Is.False);
            Assert.That(p.Story.GetBestRank("prologue_c1"), Is.EqualTo(ComboGrade.S));
            Assert.That(p.Story.GetBestRank("prologue_c2"), Is.Null);
            Assert.That(p.Stats.BattlesPlayed, Is.EqualTo(4));
            Assert.That(p.Stats.BattlesWon, Is.EqualTo(3));
            Assert.That(p.Stats.BestCombo, Is.EqualTo(11));
        }

        [Test]
        public void Battle_without_id_gives_xp_but_records_nothing()
        {
            var p = PlayerProfile.CreateNew();
            BattleReport r = p.RecordBattle(null, new BattleResult(true, ComboGrade.A, 1f, AiLevel.Normal));
            Assert.That(r.FirstVictory, Is.False);
            Assert.That(p.Story.ClearedBattleCount, Is.EqualTo(0));
            Assert.That(p.TotalXp, Is.EqualTo(r.Xp.Total));
        }
    }
}
