using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    public class ProgressionSkillTests
    {
        /// <summary>Profil au chapitre donné avec assez d'XP pour le niveau voulu (niveau plafonné par le chapitre).</summary>
        static PlayerProfile Profile(string chapter, int level)
        {
            var p = PlayerProfile.CreateNew();
            p.Story.CurrentChapter = chapter;
            p.GrantXp(XpCurve.TotalXpForLevel(level));
            return p;
        }

        static readonly string[] PlanSkillIds =
        {
            "noyau_tir", "noyau_frappe", "esquive", "souffle_eclair", "souffle_aura", "encre_doubles", "encre_substitution",
            "resonance_liberee", "maree_garde", "maree_courant", "noyau_forme_finale",
            "pv_plus_1", "pv_plus_2", "pv_plus_3", "energie_plus_1", "energie_plus_2", "energie_plus_3",
            "degats_plus_1", "degats_plus_2", "degats_plus_3",
        };

        // ---------- Profil neuf ----------

        [Test]
        public void New_profile_has_sensible_defaults()
        {
            var p = PlayerProfile.CreateNew();
            Assert.That(p.Level, Is.EqualTo(1));
            Assert.That(p.TotalXp, Is.EqualTo(0));
            Assert.That(p.CurrentXp, Is.EqualTo(0));
            Assert.That(p.UnlockedSkills, Is.EqualTo(new[] { "noyau_tir" }));
            Assert.That(p.GetEquippedTechnique(0), Is.EqualTo("noyau_tir"));
            Assert.That(p.GetEquippedTechnique(1), Is.Null);
            Assert.That(p.GetEquippedTechnique(2), Is.Null);
            Assert.That(p.Story.CurrentChapter, Is.EqualTo(ChapterIds.Prologue));
            Assert.That(p.Story.NextNodeIndex, Is.EqualTo(0));
            Assert.That(p.Story.ClearedBattleCount, Is.EqualTo(0));
            Assert.That(p.Stats.BattlesPlayed, Is.EqualTo(0));
            Assert.That(p.Options.VibrationEnabled, Is.True);
            Assert.That(p.Options.ButtonScale, Is.EqualTo(1f));
            Assert.That(p.Options.SfxVolume, Is.InRange(0f, 1f));
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(0));
        }

        [Test]
        public void Options_are_clamped()
        {
            var o = new PlayerOptions();
            o.ButtonScale = 5f;
            Assert.That(o.ButtonScale, Is.EqualTo(1.3f));
            o.ButtonScale = 0.1f;
            Assert.That(o.ButtonScale, Is.EqualTo(0.8f));
            o.ButtonScale = float.NaN;
            Assert.That(o.ButtonScale, Is.EqualTo(1f));
            o.SfxVolume = 3f;
            Assert.That(o.SfxVolume, Is.EqualTo(1f));
            o.SfxVolume = -1f;
            Assert.That(o.SfxVolume, Is.EqualTo(0f));
        }

        // ---------- Contenu de l'arbre ----------

        [Test]
        public void Tree_contains_every_skill_of_the_plan_with_french_texts()
        {
            Assert.That(SkillTree.All.Count, Is.EqualTo(PlanSkillIds.Length));
            foreach (string id in PlanSkillIds)
            {
                Assert.That(SkillTree.TryGet(id, out SkillNode node), Is.True, id);
                Assert.That(node.Name, Is.Not.Empty, id);
                Assert.That(node.Description, Is.Not.Empty, id);
                Assert.That(node.Cost, Is.GreaterThanOrEqualTo(0), id);
            }
            Assert.That(SkillTree.Get("noyau_tir").Cost, Is.EqualTo(0));
            Assert.That(SkillTree.Get("inconnu"), Is.Null);
        }

        [Test]
        public void Tree_prerequisites_exist_and_do_not_need_a_later_arc()
        {
            foreach (SkillNode node in SkillTree.All)
            {
                Assert.That(ChapterIds.IsKnown(node.UnlockChapter), Is.True, node.Id);
                foreach (string prerequisite in node.Prerequisites)
                {
                    Assert.That(SkillTree.TryGet(prerequisite, out SkillNode pre), Is.True, node.Id + " -> " + prerequisite);
                    Assert.That(ChapterIds.IndexOf(pre.UnlockChapter), Is.LessThanOrEqualTo(ChapterIds.IndexOf(node.UnlockChapter)), node.Id);
                }
            }
        }

        [Test]
        public void Whole_tree_is_affordable_at_max_level()
        {
            Assert.That(SkillTree.TotalCost, Is.LessThanOrEqualTo(SkillTree.PointsForLevel(XpCurve.MaxLevel)));
            Assert.That(SkillTree.PointsForLevel(1), Is.EqualTo(0));
            Assert.That(SkillTree.PointsForLevel(10), Is.EqualTo(9));
            Assert.That(SkillTree.PointsForLevel(99), Is.EqualTo(39));
        }

        [Test]
        public void Players_can_buy_every_skill_by_the_end()
        {
            var p = Profile(ChapterIds.Final, 40);
            bool progress = true;
            while (progress)
            {
                progress = false;
                foreach (SkillNode node in SkillTree.GetAvailable(p))
                    if (p.TryUnlockSkill(node.Id) == SkillUnlockStatus.Ok) progress = true;
            }
            Assert.That(p.UnlockedSkills.Count, Is.EqualTo(SkillTree.All.Count));
        }

        // ---------- Déblocage ----------

        [Test]
        public void Unlock_requires_points()
        {
            var p = PlayerProfile.CreateNew();
            Assert.That(p.TryUnlockSkill("esquive"), Is.EqualTo(SkillUnlockStatus.NotEnoughPoints));
            Assert.That(p.IsSkillUnlocked("esquive"), Is.False);
        }

        [Test]
        public void Unlock_spends_points_and_refuses_duplicates()
        {
            var p = Profile(ChapterIds.Prologue, 5);
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(4));
            Assert.That(p.TryUnlockSkill("esquive"), Is.EqualTo(SkillUnlockStatus.Ok));
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(3));
            Assert.That(p.TryUnlockSkill("esquive"), Is.EqualTo(SkillUnlockStatus.AlreadyUnlocked));
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(3));
            Assert.That(p.TryUnlockSkill("noyau_tir"), Is.EqualTo(SkillUnlockStatus.AlreadyUnlocked));
            Assert.That(p.TryUnlockSkill("nimporte"), Is.EqualTo(SkillUnlockStatus.UnknownSkill));
        }

        [Test]
        public void Unlock_requires_the_arc_to_be_reached()
        {
            var p = Profile(ChapterIds.Prologue, 5);
            p.GrantXp(XpCurve.TotalXpForLevel(30));
            Assert.That(p.TryUnlockSkill("souffle_aura"), Is.EqualTo(SkillUnlockStatus.ArcNotReached), "le niveau seul ne suffit pas");
            p.AdvanceChapter();
            Assert.That(p.TryUnlockSkill("souffle_aura"), Is.EqualTo(SkillUnlockStatus.Ok));
        }

        [Test]
        public void Unlock_requires_prerequisites()
        {
            var p = Profile(ChapterIds.Arc2Lanternes, 20);
            Assert.That(p.TryUnlockSkill("souffle_eclair"), Is.EqualTo(SkillUnlockStatus.PrerequisiteMissing));
            Assert.That(p.TryUnlockSkill("esquive"), Is.EqualTo(SkillUnlockStatus.Ok));
            Assert.That(p.TryUnlockSkill("souffle_eclair"), Is.EqualTo(SkillUnlockStatus.Ok));
            Assert.That(p.TryUnlockSkill("pv_plus_2"), Is.EqualTo(SkillUnlockStatus.PrerequisiteMissing));
            Assert.That(p.TryUnlockSkill("pv_plus_1"), Is.EqualTo(SkillUnlockStatus.Ok));
            Assert.That(p.TryUnlockSkill("pv_plus_2"), Is.EqualTo(SkillUnlockStatus.Ok));
        }

        [Test]
        public void Final_form_needs_all_four_branches()
        {
            var p = Profile(ChapterIds.Final, 40);
            Assert.That(p.TryUnlockSkill("noyau_forme_finale"), Is.EqualTo(SkillUnlockStatus.PrerequisiteMissing));
            foreach (string id in new[] { "noyau_frappe", "esquive", "souffle_aura", "encre_doubles", "resonance_liberee", "maree_garde" })
                Assert.That(p.TryUnlockSkill(id), Is.EqualTo(SkillUnlockStatus.Ok), id);
            Assert.That(p.TryUnlockSkill("noyau_forme_finale"), Is.EqualTo(SkillUnlockStatus.Ok));
        }

        [Test]
        public void Evaluate_does_not_change_the_profile()
        {
            var p = Profile(ChapterIds.Prologue, 5);
            Assert.That(SkillTree.Evaluate(p, "esquive"), Is.EqualTo(SkillUnlockStatus.Ok));
            Assert.That(p.IsSkillUnlocked("esquive"), Is.False);
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(4));
        }

        [Test]
        public void Available_skills_follow_arc_and_prerequisites()
        {
            var p = PlayerProfile.CreateNew();
            var ids = new List<string>();
            foreach (SkillNode n in SkillTree.GetAvailable(p)) ids.Add(n.Id);
            Assert.That(ids, Is.EquivalentTo(new[] { "noyau_frappe", "esquive", "pv_plus_1", "energie_plus_1" }));

            p.Story.CurrentChapter = ChapterIds.Arc1Ambre;
            ids.Clear();
            foreach (SkillNode n in SkillTree.GetAvailable(p)) ids.Add(n.Id);
            Assert.That(ids, Does.Contain("souffle_aura"));
            Assert.That(ids, Does.Not.Contain("energie_plus_2"), "energie_plus_1 manque");
            Assert.That(ids, Does.Contain("degats_plus_1"));
            Assert.That(ids, Does.Not.Contain("souffle_eclair"), "esquive manque");
            Assert.That(ids, Does.Not.Contain("encre_doubles"), "arc 2 pas atteint");
            Assert.That(ids, Does.Not.Contain("noyau_tir"), "déjà débloquée");
        }

        [Test]
        public void Purchasable_skills_are_limited_by_points()
        {
            var p = PlayerProfile.CreateNew();
            Assert.That(SkillTree.GetPurchasable(p), Is.Empty);
            p.GrantXp(XpCurve.TotalXpForLevel(2));
            var ids = new List<string>();
            foreach (SkillNode n in SkillTree.GetPurchasable(p)) ids.Add(n.Id);
            Assert.That(ids, Is.EquivalentTo(new[] { "noyau_frappe", "esquive", "pv_plus_1", "energie_plus_1" }));
        }

        // ---------- Modificateurs de stats ----------

        [Test]
        public void Modifiers_are_identity_for_a_new_profile_and_grow_with_stat_skills()
        {
            var p = Profile(ChapterIds.Final, 40);
            StatModifiers none = p.ComputeModifiers();
            Assert.That(none.HpMultiplier, Is.EqualTo(1f));
            Assert.That(none.EnergyMultiplier, Is.EqualTo(1f));
            Assert.That(none.DamageMultiplier, Is.EqualTo(1f));

            p.TryUnlockSkill("pv_plus_1");
            p.TryUnlockSkill("pv_plus_2");
            p.TryUnlockSkill("energie_plus_1");
            StatModifiers m = p.ComputeModifiers();
            Assert.That(m.HpMultiplier, Is.EqualTo(1.16f).Within(1e-5f));
            Assert.That(m.EnergyMultiplier, Is.EqualTo(1.10f).Within(1e-5f));
            Assert.That(m.DamageMultiplier, Is.EqualTo(1f));
        }

        // ---------- Techniques équipées ----------

        [Test]
        public void Unlocked_technique_equips_itself_in_first_free_slot()
        {
            var p = Profile(ChapterIds.Prologue, 5);
            p.TryUnlockSkill("noyau_frappe");
            Assert.That(p.GetEquippedTechnique(0), Is.EqualTo("noyau_tir"));
            Assert.That(p.GetEquippedTechnique(1), Is.EqualTo("noyau_frappe"));
            p.TryUnlockSkill("esquive");
            Assert.That(p.EquippedTechniques, Does.Not.Contain("esquive"), "un passif ne s'équipe pas");
        }

        [Test]
        public void Third_slot_is_locked_until_the_ninja_arc()
        {
            var p = Profile(ChapterIds.Arc1Ambre, 12);
            Assert.That(p.IsSlotUnlocked(0), Is.True);
            Assert.That(p.IsSlotUnlocked(1), Is.True);
            Assert.That(p.IsSlotUnlocked(2), Is.False);
            p.TryUnlockSkill("noyau_frappe");
            p.TryUnlockSkill("esquive");
            p.TryUnlockSkill("souffle_aura");
            Assert.That(p.EquipTechnique(2, "souffle_aura"), Is.EqualTo(EquipResult.SlotLocked));
            Assert.That(p.GetEquippedTechnique(2), Is.Null);

            p.GrantXp(XpCurve.TotalXpForLevel(15));
            p.AdvanceChapter();
            Assert.That(p.IsSlotUnlocked(2), Is.True);
            Assert.That(p.EquipTechnique(2, "souffle_aura"), Is.EqualTo(EquipResult.Ok));
            Assert.That(p.GetEquippedTechnique(2), Is.EqualTo("souffle_aura"));
        }

        // ---------- Compétences offertes par l'histoire ----------

        [Test]
        public void Granted_skill_costs_nothing_and_ignores_arc_and_prerequisites()
        {
            var p = PlayerProfile.CreateNew();
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(0));
            Assert.That(p.GrantSkill("souffle_eclair"), Is.True, "arc 1 pas atteint, prérequis esquive absent, 0 point");
            Assert.That(p.IsSkillUnlocked("souffle_eclair"), Is.True);
            Assert.That(p.SkillPointsSpent, Is.EqualTo(0));
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(0));
            Assert.That(p.GrantedSkills, Does.Contain("souffle_eclair"));
        }

        [Test]
        public void Granted_skill_leaves_earned_points_available_for_purchases()
        {
            var p = Profile(ChapterIds.Prologue, 5);
            p.GrantSkill("souffle_eclair");
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(4));
            Assert.That(p.TryUnlockSkill("esquive"), Is.EqualTo(SkillUnlockStatus.Ok));
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(3));
        }

        [Test]
        public void Granted_skill_satisfies_prerequisites_of_other_skills()
        {
            var p = Profile(ChapterIds.Arc1Ambre, 12);
            p.GrantSkill("esquive");
            Assert.That(p.TryUnlockSkill("souffle_eclair"), Is.EqualTo(SkillUnlockStatus.Ok));
        }

        [Test]
        public void Granting_twice_or_an_unknown_skill_changes_nothing()
        {
            var p = PlayerProfile.CreateNew();
            Assert.That(p.GrantSkill("souffle_aura"), Is.True);
            Assert.That(p.GrantSkill("souffle_aura"), Is.False);
            Assert.That(p.GrantSkill("magie_noire"), Is.False);
            Assert.That(p.GrantSkill(null), Is.False);
            Assert.That(p.UnlockedSkills, Is.EqualTo(new[] { "noyau_tir", "souffle_aura" }));
        }

        [Test]
        public void Granting_a_purchased_skill_refunds_its_points()
        {
            var p = Profile(ChapterIds.Prologue, 5);
            p.TryUnlockSkill("noyau_frappe");
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(3));
            Assert.That(p.GrantSkill("noyau_frappe"), Is.True);
            Assert.That(p.SkillPointsAvailable, Is.EqualTo(4));
            Assert.That(p.UnlockedSkills, Is.EqualTo(new[] { "noyau_tir", "noyau_frappe" }), "pas de doublon");
        }

        [Test]
        public void Granted_technique_equips_itself_and_stat_skill_applies()
        {
            var p = PlayerProfile.CreateNew();
            p.GrantSkill("souffle_eclair");
            Assert.That(p.GetEquippedTechnique(1), Is.EqualTo("souffle_eclair"));
            p.GrantSkill("pv_plus_1");
            Assert.That(p.ComputeModifiers().HpMultiplier, Is.EqualTo(1.08f).Within(1e-5f));
        }

        [Test]
        public void Equip_validates_slot_and_skill()
        {
            var p = Profile(ChapterIds.Arc2Lanternes, 20);
            p.TryUnlockSkill("esquive");
            Assert.That(p.EquipTechnique(-1, "noyau_tir"), Is.EqualTo(EquipResult.InvalidSlot));
            Assert.That(p.EquipTechnique(3, "noyau_tir"), Is.EqualTo(EquipResult.InvalidSlot));
            Assert.That(p.EquipTechnique(1, "souffle_aura"), Is.EqualTo(EquipResult.SkillNotUnlocked));
            Assert.That(p.EquipTechnique(1, "esquive"), Is.EqualTo(EquipResult.NotATechnique));
            Assert.That(p.EquipTechnique(1, "pv_plus_1"), Is.EqualTo(EquipResult.SkillNotUnlocked));
            Assert.That(p.EquipTechnique(1, null), Is.EqualTo(EquipResult.SkillNotUnlocked));
        }

        [Test]
        public void Equipping_a_technique_already_equipped_swaps_slots()
        {
            var p = Profile(ChapterIds.Arc2Lanternes, 20);
            p.TryUnlockSkill("noyau_frappe");
            Assert.That(p.EquippedTechniques[0], Is.EqualTo("noyau_tir"));
            Assert.That(p.EquippedTechniques[1], Is.EqualTo("noyau_frappe"));
            Assert.That(p.EquipTechnique(0, "noyau_frappe"), Is.EqualTo(EquipResult.Ok));
            Assert.That(p.GetEquippedTechnique(0), Is.EqualTo("noyau_frappe"));
            Assert.That(p.GetEquippedTechnique(1), Is.EqualTo("noyau_tir"));
        }

        [Test]
        public void Unequip_empties_the_slot()
        {
            var p = PlayerProfile.CreateNew();
            Assert.That(p.UnequipTechnique(0), Is.True);
            Assert.That(p.GetEquippedTechnique(0), Is.Null);
            Assert.That(p.UnequipTechnique(0), Is.False);
            Assert.That(p.UnequipTechnique(7), Is.False);
            Assert.That(p.EquipTechnique(0, "noyau_tir"), Is.EqualTo(EquipResult.Ok));
        }
    }
}
