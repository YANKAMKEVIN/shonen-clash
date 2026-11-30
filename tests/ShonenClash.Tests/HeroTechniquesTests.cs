using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class HeroTechniquesTests
    {
        [Test]
        public void Every_equippable_skill_of_the_tree_has_a_valid_technique_with_the_same_id()
        {
            int techniques = 0;
            foreach (SkillNode skill in SkillTree.All)
            {
                if (!skill.IsTechnique)
                {
                    Assert.That(HeroTechniques.Get(skill.Id), Is.Null, skill.Id + " est un passif");
                    continue;
                }
                techniques++;
                TechniqueDef def = HeroTechniques.Get(skill.Id);
                Assert.That(def, Is.Not.Null, skill.Id);
                Assert.That(def.Id, Is.EqualTo(skill.Id));
                Assert.That(def.Validate(), Is.Null);
                Assert.That(def.IsUltimate, Is.False);
                Assert.That(HeroTechniques.IsHeroTechnique(skill.Id), Is.True);
            }
            Assert.That(techniques, Is.EqualTo(HeroTechniques.Ids.Length));
            Assert.That(HeroTechniques.All.Count, Is.EqualTo(HeroTechniques.Ids.Length));
        }

        [Test]
        public void Core_techniques_are_the_shared_roster_instances_and_new_ones_stay_out_of_the_roster()
        {
            Assert.That(HeroTechniques.Get("noyau_tir"), Is.SameAs(Roster.FindTechnique("noyau_tir")));
            Assert.That(HeroTechniques.Get("noyau_frappe"), Is.SameAs(Roster.FindTechnique("noyau_frappe")));
            foreach (string id in new[] { "souffle_eclair", "souffle_aura", "encre_doubles", "resonance_liberee", "maree_courant" })
                Assert.That(Roster.FindTechnique(id), Is.Null, id);
        }

        [Test]
        public void Kinds_match_the_design()
        {
            TechniqueDef teleport = HeroTechniques.Get("souffle_eclair");
            Assert.That(teleport.Kind, Is.EqualTo(TechniqueKind.Rush));
            Assert.That(teleport.Teleport, Is.True);

            TechniqueDef aura = HeroTechniques.Get("souffle_aura");
            Assert.That(aura.Kind, Is.EqualTo(TechniqueKind.Zone));
            Assert.That(aura.Range, Is.LessThan(3f), "zone courte autour de soi");

            TechniqueDef clones = HeroTechniques.Get("encre_doubles");
            Assert.That(clones.Kind, Is.EqualTo(TechniqueKind.Zone));
            Assert.That(clones.Startup, Is.GreaterThan(aura.Startup), "zone à délai");

            Assert.That(HeroTechniques.Get("resonance_liberee").Kind, Is.EqualTo(TechniqueKind.Projectile));

            TechniqueDef fruit = HeroTechniques.Get("maree_courant");
            Assert.That(fruit.Kind, Is.EqualTo(TechniqueKind.Rush));
            Assert.That(fruit.Teleport, Is.False);
            Assert.That(fruit.Range, Is.GreaterThan(teleport.Range), "ruée longue");
        }

        [Test]
        public void Costs_and_damage_stay_in_the_roster_range()
        {
            float minUltimate = float.MaxValue;
            foreach (CharacterData c in Roster.All) if (c.Ultimate.Damage < minUltimate) minUltimate = c.Ultimate.Damage;
            float energyMax = Roster.Get(Roster.Kevin).Stats.EnergyMax;
            foreach (TechniqueDef def in HeroTechniques.All)
            {
                Assert.That(def.EnergyCost, Is.InRange(20f, 45f).And.LessThanOrEqualTo(energyMax), def.Id);
                Assert.That(def.Damage, Is.InRange(60f, 130f), def.Id);
                Assert.That(def.Damage, Is.LessThan(minUltimate), def.Id);
            }
        }

        [Test]
        public void Resolve_gives_three_slots_with_nulls_for_empty_or_unknown_ids()
        {
            TechniqueDef[] none = HeroTechniques.Resolve(null);
            Assert.That(none.Length, Is.EqualTo(3));
            Assert.That(none, Is.All.Null);

            TechniqueDef[] slots = HeroTechniques.Resolve(new[] { "souffle_eclair", null, "inconnu", "souffle_aura" });
            Assert.That(slots.Length, Is.EqualTo(3));
            Assert.That(slots[0].Id, Is.EqualTo("souffle_eclair"));
            Assert.That(slots[1], Is.Null);
            Assert.That(slots[2], Is.Null);

            TechniqueDef[] shortList = HeroTechniques.Resolve(new[] { "noyau_tir" });
            Assert.That(shortList[0].Id, Is.EqualTo("noyau_tir"));
            Assert.That(shortList[1], Is.Null);

            Assert.That(HeroTechniques.Resolve(new[] { "sora_t1" })[0], Is.Null, "pas de technique de roster étrangère");
        }

        [Test]
        public void Equip_replaces_the_hero_slots_and_the_technique_fires_in_a_match()
        {
            var hero = Roster.Get(Roster.Kevin).CreateFighter(new Planar(0f, -3f));
            var foe = Roster.Get(Roster.Sora).CreateFighter(new Planar(0f, 3f));
            HeroTechniques.Equip(hero, new[] { "noyau_tir", "souffle_eclair", null });
            Assert.That(hero.Equipped[1].Id, Is.EqualTo("souffle_eclair"));
            Assert.That(hero.Equipped[2], Is.Null);

            var m = Fighting(hero, foe);
            hero.SetEnergy(100f);
            var events = new List<MatchEvent>();
            m.Tick(new FighterIntent { Technique2Pressed = true }, FighterIntent.None, Dt);
            events.AddRange(m.Events);
            Run(m, FighterIntent.None, FighterIntent.None, 0.6f, events);
            MatchEvent started = First(events, MatchEventType.TechniqueStarted);
            Assert.That(started.Type, Is.EqualTo(MatchEventType.TechniqueStarted));
            Assert.That(started.TechniqueId, Is.EqualTo("souffle_eclair"));
            Assert.That(Count(events, MatchEventType.RushStarted), Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Boss_signatures_are_wide_zones_telegraphed_for_at_least_0_7_seconds()
        {
            foreach (string id in new[] { Roster.GardienNoyau, Roster.OmbreNoyau })
            {
                TechniqueDef signature = Roster.Get(id).Technique2;
                Assert.That(signature.Kind, Is.EqualTo(TechniqueKind.Zone), id);
                Assert.That(signature.Startup, Is.GreaterThanOrEqualTo(0.7f), id);
                Assert.That(signature.Range, Is.GreaterThanOrEqualTo(5f), id);
                Assert.That(signature.Knockdown, Is.True, id);
            }
            Assert.That(Roster.Get(Roster.GardienNoyau).Technique2.DisplayName, Is.EqualTo("Onde du Noyau"));
            Assert.That(Roster.Get(Roster.GardienNoyau).Technique1.Kind, Is.EqualTo(TechniqueKind.Projectile),
                "un outil à distance en phase 1");
        }
    }
}
