using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;
using ShonenClash.Core.Progression;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    /// <summary>Effets en combat des compétences de l'arbre du héros (HeroSkillEffects).</summary>
    public class HeroSkillEffectsTests
    {
        static readonly FighterIntent Atk = new FighterIntent { AttackPressed = true };
        static readonly FighterIntent T1 = new FighterIntent { Technique1Pressed = true };
        static readonly FighterIntent T2 = new FighterIntent { Technique2Pressed = true };
        static readonly FighterIntent Sub = new FighterIntent { SubstitutePressed = true };
        static readonly FighterIntent Guard = new FighterIntent { GuardHeld = true };
        static readonly FighterIntent Ulti = new FighterIntent { UltimatePressed = true };

        static FighterModel Hero() => Roster.Get(Roster.Kevin).CreateFighter(new Planar(0f, 0f));

        /// <summary>Applique les compétences données, avec les bonus de stats que l'arbre en déduit.</summary>
        static FighterModel Hero(params string[] skills)
        {
            FighterModel h = Hero();
            HeroSkillEffects.Apply(h, skills, SkillTree.ComputeModifiers(skills));
            return h;
        }

        /// <summary>Héros (A, en 0,0) contre un mannequin sans réglages spéciaux (B) à la distance donnée.</summary>
        static MatchModel Duel(FighterModel hero, float distance = 1.5f) => Fighting(hero, Fighter(0f, distance));

        /// <summary>Coup léger de A : dégâts du premier événement Hit/Blocked de A.</summary>
        static float LightStrike(MatchModel m, FighterIntent defender = default)
        {
            var events = new List<MatchEvent>();
            m.Tick(Atk, defender, Dt);
            events.AddRange(m.Events);
            Run(m, FighterIntent.None, defender, 0.3f, events);
            foreach (var e in events)
                if (e.Fighter == 0 && (e.Type == MatchEventType.Hit || e.Type == MatchEventType.Blocked)) return e.Amount;
            Assert.Fail("le coup léger n'a pas touché");
            return 0f;
        }

        /// <summary>Un seul appui (front montant) de A, puis A et B au neutre.</summary>
        static List<MatchEvent> Press(MatchModel m, FighterIntent intent, float seconds)
        {
            var events = new List<MatchEvent>();
            m.Tick(intent, FighterIntent.None, Dt);
            events.AddRange(m.Events);
            return Run(m, FighterIntent.None, FighterIntent.None, seconds, events);
        }

        static float BaseLight => Roster.Get(Roster.Kevin).Stats.LightChain[0].Damage;

        // ---------- Apply : neutralité, stats, idempotence ----------

        [Test]
        public void Apply_without_skills_changes_nothing()
        {
            FighterModel fresh = Hero();
            FighterModel h = Hero(new string[0]);
            Assert.That(h.Stats.MaxHp, Is.EqualTo(fresh.Stats.MaxHp));
            Assert.That(h.Stats.EnergyMax, Is.EqualTo(fresh.Stats.EnergyMax));
            Assert.That(h.Stats.SubstituteEnergyCost, Is.EqualTo(fresh.Stats.SubstituteEnergyCost));
            Assert.That(h.Stats.DashStaminaCost, Is.EqualTo(fresh.Stats.DashStaminaCost));
            Assert.That(h.Stats.PerfectGuardWindow, Is.EqualTo(fresh.Stats.PerfectGuardWindow));
            Assert.That(h.Stats.HeavyAttack.Knockback, Is.EqualTo(fresh.Stats.HeavyAttack.Knockback));
            Assert.That(h.Stats.EnergyStart, Is.EqualTo(fresh.Stats.EnergyStart));
            Assert.That(h.Energy, Is.EqualTo(fresh.Energy));
            Assert.That(h.DamageMultiplier, Is.EqualTo(1f));
            Assert.That(h.OutgoingDamageScale, Is.EqualTo(1f));
            Assert.That(h.Ultimate, Is.SameAs(Roster.Get(Roster.Kevin).Ultimate), "pas de copie inutile");
            Assert.That(h.HasFinalForm || h.AuraActive || h.IsReleased, Is.False);
            Assert.That(h.EffectiveTechnique(0), Is.SameAs(h.Equipped[0]));
        }

        [Test]
        public void Default_stat_modifiers_struct_is_treated_as_neutral()
        {
            FighterModel h = Hero();
            HeroSkillEffects.Apply(h, null, default);
            Assert.That(h.Stats.MaxHp, Is.EqualTo(Roster.Get(Roster.Kevin).Stats.MaxHp));
            Assert.That(h.DamageMultiplier, Is.EqualTo(1f));
        }

        [Test]
        public void Stat_skills_scale_max_hp_energy_and_damage_and_refill()
        {
            var skills = new[] { "pv_plus_1", "pv_plus_2", "energie_plus_1", "degats_plus_1", "degats_plus_2", "degats_plus_3" };
            FighterModel h = Hero(skills);
            FighterStats basis = Roster.Get(Roster.Kevin).Stats;
            Assert.That(h.Stats.MaxHp, Is.EqualTo(basis.MaxHp * 1.16f).Within(1e-2f));
            Assert.That(h.Hp, Is.EqualTo(h.Stats.MaxHp));
            Assert.That(h.Stats.EnergyMax, Is.EqualTo(basis.EnergyMax * 1.10f).Within(1e-3f));
            Assert.That(h.DamageMultiplier, Is.EqualTo(1.18f).Within(1e-5f));
        }

        [Test]
        public void Damage_multiplier_scales_a_real_light_hit()
        {
            float plain = LightStrike(Duel(Hero()));
            float boosted = LightStrike(Duel(Hero("degats_plus_1", "degats_plus_2", "degats_plus_3")));
            Assert.That(plain, Is.EqualTo(BaseLight).Within(1e-3f));
            Assert.That(boosted, Is.EqualTo(BaseLight * 1.18f).Within(1e-3f));
        }

        [Test]
        public void Damage_multiplier_reaches_the_ultimate_through_a_copy()
        {
            TechniqueDef shared = Roster.Get(Roster.Kevin).Ultimate;
            float sharedDamage = shared.Damage;
            FighterModel h = Hero("degats_plus_1");
            Assert.That(h.Ultimate, Is.Not.SameAs(shared));
            Assert.That(h.Ultimate.Id, Is.EqualTo(shared.Id));
            Assert.That(h.Ultimate.Damage, Is.EqualTo(sharedDamage * 1.05f).Within(1e-3f));
            Assert.That(shared.Damage, Is.EqualTo(sharedDamage), "fiche partagée intacte");
        }

        [Test]
        public void Apply_is_idempotent_and_removes_effects_of_missing_skills()
        {
            var all = new[] { "esquive", "encre_substitution", "maree_garde", "maree_courant", "noyau_forme_finale", "pv_plus_1", "degats_plus_1" };
            FighterModel h = Hero();
            StatModifiers mods = SkillTree.ComputeModifiers(all);
            HeroSkillEffects.Apply(h, all, mods);
            float hp = h.Stats.MaxHp, sub = h.Stats.SubstituteEnergyCost, guard = h.Stats.PerfectGuardWindow;
            float heavy = h.Stats.HeavyAttack.Knockback, ult = h.Ultimate.Damage, cine = h.Ultimate.CinematicSeconds;

            HeroSkillEffects.Apply(h, all, mods);
            Assert.That(h.Stats.MaxHp, Is.EqualTo(hp));
            Assert.That(h.Stats.SubstituteEnergyCost, Is.EqualTo(sub));
            Assert.That(h.Stats.PerfectGuardWindow, Is.EqualTo(guard));
            Assert.That(h.Stats.HeavyAttack.Knockback, Is.EqualTo(heavy));
            Assert.That(h.Ultimate.Damage, Is.EqualTo(ult));
            Assert.That(h.Ultimate.CinematicSeconds, Is.EqualTo(cine));

            FighterModel fresh = Hero();
            HeroSkillEffects.Apply(h, new string[0], StatModifiers.Identity);
            Assert.That(h.Stats.MaxHp, Is.EqualTo(fresh.Stats.MaxHp));
            Assert.That(h.Stats.SubstituteEnergyCost, Is.EqualTo(fresh.Stats.SubstituteEnergyCost));
            Assert.That(h.Stats.SubstituteFromGuardBroken, Is.False);
            Assert.That(h.Stats.PerfectGuardWindow, Is.EqualTo(fresh.Stats.PerfectGuardWindow));
            Assert.That(h.Stats.HeavyAttack.Knockback, Is.EqualTo(fresh.Stats.HeavyAttack.Knockback));
            Assert.That(h.Stats.EnergyStart, Is.EqualTo(fresh.Stats.EnergyStart));
            Assert.That(h.Ultimate, Is.SameAs(Roster.Get(Roster.Kevin).Ultimate));
            Assert.That(h.HasFinalForm, Is.False);
        }

        [Test]
        public void Profile_overload_reads_unlocked_skills_and_tree_modifiers()
        {
            PlayerProfile p = PlayerProfile.CreateNew();
            p.GrantSkill("esquive");
            p.GrantSkill("pv_plus_1");
            FighterModel h = Hero();
            HeroSkillEffects.Apply(h, p);
            Assert.That(h.Stats.SubstituteEnergyCost, Is.EqualTo(25f * 0.75f).Within(1e-4f));
            Assert.That(h.Stats.MaxHp, Is.EqualTo(Roster.Get(Roster.Kevin).Stats.MaxHp * 1.08f).Within(1e-2f));
        }

        // ---------- Esquive et substitution ----------

        [Test]
        public void Dodge_cuts_substitution_cost_by_a_quarter_and_dash_a_little()
        {
            FighterModel h = Hero("esquive");
            Assert.That(h.Stats.SubstituteEnergyCost, Is.EqualTo(25f * 0.75f).Within(1e-4f));
            Assert.That(h.Stats.DashStaminaCost, Is.EqualTo(Roster.Get(Roster.Kevin).Stats.DashStaminaCost * 0.85f).Within(1e-4f));
        }

        [Test]
        public void Ninja_substitution_cuts_cost_by_40_percent_and_stacks_with_dodge()
        {
            Assert.That(Hero("encre_substitution").Stats.SubstituteEnergyCost, Is.EqualTo(25f * 0.6f).Within(1e-4f));
            Assert.That(Hero("esquive", "encre_substitution").Stats.SubstituteEnergyCost, Is.EqualTo(25f * 0.75f * 0.6f).Within(1e-4f));
        }

        [Test]
        public void Substitution_cost_has_a_floor_of_8()
        {
            var h = new FighterModel(new FighterStats { SubstituteEnergyCost = 12f }, "T", new Planar(0f, 0f));
            var skills = new[] { "esquive", "encre_substitution" };
            HeroSkillEffects.Apply(h, skills, StatModifiers.Identity);
            Assert.That(h.Stats.SubstituteEnergyCost, Is.EqualTo(8f));

            var cheap = new FighterModel(new FighterStats { SubstituteEnergyCost = 5f }, "T", new Planar(0f, 0f));
            HeroSkillEffects.Apply(cheap, skills, StatModifiers.Identity);
            Assert.That(cheap.Stats.SubstituteEnergyCost, Is.EqualTo(5f), "le plancher ne renchérit jamais");
        }

        /// <summary>A encaisse un coup léger de B avec 12 d'énergie (16 après le coup), puis tente la substitution.</summary>
        static (bool substituted, float spent) SubstituteWithLowEnergy(FighterModel hero)
        {
            MatchModel m = Duel(hero);
            hero.SetEnergy(12f);
            m.Tick(FighterIntent.None, Atk, Dt);
            for (int i = 0; i < 30 && hero.State != FighterState.Hitstun; i++) m.Tick(FighterIntent.None, FighterIntent.None, Dt);
            Assert.That(hero.State, Is.EqualTo(FighterState.Hitstun));
            float before = hero.Energy;
            m.Tick(Sub, FighterIntent.None, Dt);
            bool done = false;
            foreach (var e in m.Events) if (e.Type == MatchEventType.Substitution && e.Fighter == 0) done = true;
            return (done, before - hero.Energy);
        }

        [Test]
        public void Cheaper_substitution_is_actually_paid_in_a_match()
        {
            Assert.That(SubstituteWithLowEnergy(Hero()).substituted, Is.False, "25 d'énergie exigés");
            var (ok, spent) = SubstituteWithLowEnergy(Hero("esquive", "encre_substitution"));
            Assert.That(ok, Is.True);
            Assert.That(spent, Is.EqualTo(11.25f).Within(1e-3f));
        }

        /// <summary>A appuie sur substitution ~0,25 s avant d'être touché.</summary>
        static bool EarlySubstitution(FighterModel hero)
        {
            MatchModel m = Duel(hero);
            hero.SetEnergy(50f);
            var events = new List<MatchEvent>();
            m.Tick(Sub, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 6 * Dt, events);
            m.Tick(FighterIntent.None, Atk, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 0.4f, events);
            Assert.That(Count(events, MatchEventType.Hit), Is.EqualTo(1), "le coup a bien touché");
            return Count(events, MatchEventType.Substitution) == 1;
        }

        [Test]
        public void Ninja_substitution_widens_the_substitution_window()
        {
            Assert.That(EarlySubstitution(Hero()), Is.False);
            Assert.That(EarlySubstitution(Hero("encre_substitution")), Is.True);
        }

        static bool SubstituteFromGuardBreak(FighterModel hero)
        {
            MatchModel m = Duel(hero);
            hero.SetEnergy(50f);
            Run(m, Guard, FighterIntent.None, 0.3f);
            Assert.That(hero.State, Is.EqualTo(FighterState.Guard));
            HitOutcome o = hero.ReceiveHit(new HitInfo { Damage = 10f, GuardFill = 500f }, new Planar(0f, -1f));
            Assert.That(o, Is.EqualTo(HitOutcome.GuardBroken));
            var events = Run(m, Sub, FighterIntent.None, 2 * Dt);
            return Count(events, MatchEventType.Substitution) == 1;
        }

        [Test]
        public void Ninja_substitution_also_works_out_of_a_guard_break()
        {
            Assert.That(SubstituteFromGuardBreak(Hero()), Is.False);
            Assert.That(SubstituteFromGuardBreak(Hero("encre_substitution")), Is.True);
        }

        // ---------- Haki de garde ----------

        static HitOutcome GuardAfter(FighterModel f, float seconds)
        {
            int n = Ticks(seconds) + 1;
            for (int i = 0; i < n; i++) f.Tick(Guard, Forward, Dt);
            return f.ReceiveHit(new HitInfo { Damage = 50f }, new Planar(0f, -1f));
        }

        [Test]
        public void Haki_widens_the_perfect_guard_window_from_120_to_200_ms()
        {
            Assert.That(Hero("maree_garde").Stats.PerfectGuardWindow, Is.EqualTo(0.20f));
            Assert.That(GuardAfter(Hero(), 0.16f), Is.EqualTo(HitOutcome.Blocked));
            Assert.That(GuardAfter(Hero("maree_garde"), 0.16f), Is.EqualTo(HitOutcome.PerfectGuard));
            Assert.That(GuardAfter(Hero("maree_garde"), 0.25f), Is.EqualTo(HitOutcome.Blocked));
        }

        /// <summary>B frappe, A garde juste avant l'impact : recul et étourdissement de B.</summary>
        static (float pushed, int stunTicks) PerfectGuardPush(FighterModel hero)
        {
            MatchModel m = Duel(hero);
            m.Tick(FighterIntent.None, Atk, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 4 * Dt);
            float z0 = 0f;
            bool perfect = false;
            for (int i = 0; i < 20 && !perfect; i++)
            {
                m.Tick(Guard, FighterIntent.None, Dt);
                foreach (var e in m.Events) if (e.Type == MatchEventType.PerfectGuard) perfect = true;
                z0 = m.B.Position.Z;
            }
            Assert.That(perfect, Is.True);
            int stun = 0;
            for (int i = 0; i < Ticks(0.8f); i++)
            {
                m.Tick(Guard, FighterIntent.None, Dt);
                if (m.B.State == FighterState.Hitstun) stun++;
            }
            return (m.B.Position.Z - z0, stun);
        }

        [Test]
        public void Haki_pushes_and_staggers_the_attacker_harder()
        {
            var plain = PerfectGuardPush(Hero());
            var haki = PerfectGuardPush(Hero("maree_garde"));
            Assert.That(haki.pushed, Is.GreaterThan(plain.pushed * 1.3f));
            Assert.That(haki.stunTicks, Is.GreaterThan(plain.stunTicks));
        }

        // ---------- Capacité du fruit ----------

        [Test]
        public void Fruit_ability_makes_the_heavy_attack_launch_further()
        {
            FighterModel h = Hero("maree_courant");
            FighterStats basis = Roster.Get(Roster.Kevin).Stats;
            Assert.That(h.Stats.HeavyAttack.Knockback, Is.EqualTo(basis.HeavyAttack.Knockback * 1.5f).Within(1e-4f));
            Assert.That(h.Stats.HeavyAttack.Damage, Is.EqualTo(basis.HeavyAttack.Damage));
            Assert.That(basis.HeavyAttack.Knockback, Is.EqualTo(Hero().Stats.HeavyAttack.Knockback), "fiche intacte");
        }

        // ---------- Aura de ki ----------

        static (MatchModel m, List<MatchEvent> events) CastAura(FighterModel hero)
        {
            hero.SetTechnique(0, HeroTechniques.Get(HeroTechniques.SouffleAura));
            MatchModel m = Duel(hero, 6f);
            hero.SetEnergy(100f);
            var events = new List<MatchEvent>();
            m.Tick(T1, FighterIntent.None, Dt);
            events.AddRange(m.Events);
            Run(m, FighterIntent.None, FighterIntent.None, 0.8f, events);
            return (m, events);
        }

        [Test]
        public void Aura_without_the_skill_is_only_a_zone()
        {
            var (m, events) = CastAura(Hero());
            Assert.That(Count(events, MatchEventType.ZoneTriggered), Is.EqualTo(1));
            Assert.That(Count(events, MatchEventType.BuffStarted), Is.Zero);
            Assert.That(m.A.AuraActive, Is.False);
        }

        [Test]
        public void Aura_buff_lasts_six_seconds_with_start_and_end_events()
        {
            var (m, events) = CastAura(Hero("souffle_aura"));
            MatchEvent start = First(events, MatchEventType.BuffStarted);
            Assert.That(start.Type, Is.EqualTo(MatchEventType.BuffStarted));
            Assert.That(start.Fighter, Is.EqualTo(0));
            Assert.That(start.TechniqueId, Is.EqualTo("souffle_aura"));
            Assert.That(start.Amount, Is.EqualTo(6f));
            Assert.That(m.A.AuraActive, Is.True);
            Assert.That(m.A.View.AuraActive, Is.True);
            float left = m.A.AuraTimeLeft;
            Assert.That(left, Is.InRange(5f, 5.5f));

            Run(m, FighterIntent.None, FighterIntent.None, left - 0.05f, events);
            Assert.That(m.A.AuraActive, Is.True);
            Assert.That(Count(events, MatchEventType.BuffEnded), Is.Zero);
            Run(m, FighterIntent.None, FighterIntent.None, 0.1f, events);
            Assert.That(m.A.AuraActive, Is.False);
            Assert.That(m.A.View.AuraTimeLeft, Is.Zero);
            Assert.That(Count(events, MatchEventType.BuffEnded), Is.EqualTo(1));
        }

        [Test]
        public void Aura_buff_adds_15_percent_damage()
        {
            var (m, _) = CastAura(Hero("souffle_aura"));
            m.B.SetPosition(new Planar(0f, 1.5f));
            Assert.That(LightStrike(m), Is.EqualTo(BaseLight * 1.15f).Within(1e-3f));
        }

        [Test]
        public void Aura_buff_regenerates_energy_one_and_a_half_times_faster()
        {
            var (plainMatch, _) = CastAura(Hero());
            var (auraMatch, _) = CastAura(Hero("souffle_aura"));
            plainMatch.A.SetEnergy(10f);
            auraMatch.A.SetEnergy(10f);
            Run(plainMatch, FighterIntent.None, FighterIntent.None, 1f);
            Run(auraMatch, FighterIntent.None, FighterIntent.None, 1f);
            float regen = Roster.Get(Roster.Kevin).Stats.EnergyRegenPerSecond;
            Assert.That(plainMatch.A.Energy - 10f, Is.EqualTo(regen).Within(0.05f));
            Assert.That(auraMatch.A.Energy - 10f, Is.EqualTo(regen * 1.5f).Within(0.05f));
        }

        // ---------- Lame libérée ----------

        static (MatchModel m, List<MatchEvent> events) Release(FighterModel hero, float distance = 6f)
        {
            hero.SetTechnique(0, HeroTechniques.Get(HeroTechniques.ReleasedBlade));
            MatchModel m = Duel(hero, distance);
            hero.SetEnergy(100f);
            var events = new List<MatchEvent>();
            m.Tick(T1, FighterIntent.None, Dt);
            events.AddRange(m.Events);
            for (int i = 0; i < 60 && !hero.IsReleased; i++)
            {
                m.Tick(FighterIntent.None, FighterIntent.None, Dt);
                events.AddRange(m.Events);
            }
            return (m, events);
        }

        [Test]
        public void Without_the_skill_the_slot_fires_the_blade_wave_directly()
        {
            FighterModel h = Hero();
            h.SetTechnique(0, HeroTechniques.Get(HeroTechniques.ReleasedBlade));
            MatchModel m = Duel(h, 6f);
            h.SetEnergy(100f);
            var events = Press(m, T1, 0.5f);
            Assert.That(Count(events, MatchEventType.ProjectileSpawned), Is.EqualTo(1));
            Assert.That(Count(events, MatchEventType.FormReleased), Is.Zero);
            Assert.That(h.IsReleased, Is.False);
        }

        [Test]
        public void Release_costs_45_energy_and_opens_the_released_form()
        {
            FighterModel h = Hero("resonance_liberee");
            h.SetTechnique(0, HeroTechniques.Get(HeroTechniques.ReleasedBlade));
            Assert.That(h.EffectiveTechnique(0), Is.SameAs(HeroTechniques.BladeRelease));
            Assert.That(HeroTechniques.BladeRelease.Validate(), Is.Null);

            var (m, events) = Release(h);
            Assert.That(h.IsReleased, Is.True);
            Assert.That(h.View.IsReleased, Is.True);
            Assert.That(h.Energy, Is.EqualTo(55f).Within(1e-3f));
            Assert.That(First(events, MatchEventType.TechniqueStarted).TechniqueId, Is.EqualTo("resonance_liberee"));
            MatchEvent form = First(events, MatchEventType.FormReleased);
            Assert.That(form.Fighter, Is.EqualTo(0));
            Assert.That(form.Amount, Is.EqualTo(8f));
            Assert.That(form.TechniqueId, Is.EqualTo("resonance_liberee"));
            Assert.That(Count(events, MatchEventType.ProjectileSpawned), Is.Zero, "la libération n'est pas l'onde");
            Assert.That(h.EffectiveTechnique(0), Is.SameAs(h.Equipped[0]));
        }

        [Test]
        public void Released_form_turns_the_slot_into_the_blade_wave()
        {
            var (m, _) = Release(Hero("resonance_liberee"));
            Run(m, FighterIntent.None, FighterIntent.None, 0.6f);
            Assert.That(m.A.State, Is.EqualTo(FighterState.Neutral));
            m.A.SetEnergy(100f);
            var events = Press(m, T1, 0.5f);
            MatchEvent shot = First(events, MatchEventType.ProjectileSpawned);
            Assert.That(shot.Type, Is.EqualTo(MatchEventType.ProjectileSpawned));
            Assert.That(shot.TechniqueId, Is.EqualTo("resonance_liberee"));
            Assert.That(Count(events, MatchEventType.FormReleased), Is.Zero);
        }

        [Test]
        public void Released_form_is_faster_and_hits_harder()
        {
            var (m, _) = Release(Hero("resonance_liberee"));
            Run(m, FighterIntent.None, FighterIntent.None, 0.6f);
            m.Tick(new FighterIntent { MoveY = 1f }, FighterIntent.None, Dt);
            Assert.That(m.A.Velocity.Magnitude, Is.EqualTo(m.A.Stats.MoveSpeed * 1.12f).Within(1e-3f));
            Assert.That(m.A.SpeedScale, Is.EqualTo(1.12f).Within(1e-5f));

            m.B.SetPosition(new Planar(m.A.Position.X, m.A.Position.Z + 1.5f));
            Assert.That(LightStrike(m), Is.EqualTo(BaseLight * 1.2f).Within(1e-3f));
        }

        [Test]
        public void Released_light_chain_pierces_a_quarter_of_the_guard()
        {
            // Hors forme libérée : garde normale (30 % des dégâts).
            MatchModel plain = Duel(Hero("resonance_liberee"));
            Run(plain, FighterIntent.None, Guard, 0.3f);
            Assert.That(LightStrike(plain, Guard), Is.EqualTo(BaseLight * 0.3f).Within(1e-3f));

            var (m, _) = Release(Hero("resonance_liberee"));
            Run(m, FighterIntent.None, FighterIntent.None, 0.6f);
            m.B.SetPosition(new Planar(m.A.Position.X, m.A.Position.Z + 1.5f));
            Run(m, FighterIntent.None, Guard, 0.3f);
            float expected = BaseLight * 1.2f * (0.3f + 0.7f * 0.25f);
            Assert.That(LightStrike(m, Guard), Is.EqualTo(expected).Within(1e-3f));
        }

        [Test]
        public void Released_form_ends_after_eight_seconds()
        {
            var (m, events) = Release(Hero("resonance_liberee"));
            float left = m.A.ReleasedTimeLeft;
            Assert.That(left, Is.InRange(7.8f, 8f));
            Run(m, FighterIntent.None, FighterIntent.None, left - 0.05f, events);
            Assert.That(m.A.IsReleased, Is.True);
            Run(m, FighterIntent.None, FighterIntent.None, 0.1f, events);
            Assert.That(m.A.IsReleased, Is.False);
            Assert.That(Count(events, MatchEventType.FormEnded), Is.EqualTo(1));
            Assert.That(First(events, MatchEventType.FormEnded).TechniqueId, Is.EqualTo("resonance_liberee"));
            Assert.That(m.A.SpeedScale, Is.EqualTo(1f));
            Assert.That(m.A.EffectiveTechnique(0), Is.SameAs(HeroTechniques.BladeRelease), "à relibérer");
        }

        [Test]
        public void Temporary_forms_end_on_round_reset()
        {
            var (m, _) = Release(Hero("resonance_liberee"));
            Assert.That(m.A.IsReleased, Is.True);
            m.ResetRound(true);
            Assert.That(m.A.IsReleased, Is.False);
            bool ended = false;
            foreach (var e in m.Events) if (e.Type == MatchEventType.FormEnded) ended = true;
            Assert.That(ended, Is.True, "le visuel retire l'effet");
        }

        // ---------- Forme finale ----------

        [Test]
        public void Final_form_passive_starts_at_40_energy_and_fills_the_ultimate_faster()
        {
            FighterModel h = Hero("noyau_forme_finale");
            FighterStats basis = Roster.Get(Roster.Kevin).Stats;
            Assert.That(h.HasFinalForm, Is.True);
            Assert.That(h.View.HasFinalForm, Is.True);
            Assert.That(h.Energy, Is.EqualTo(40f));
            Assert.That(h.Stats.EnergyStart, Is.EqualTo(40f));
            Assert.That(h.Stats.UltimatePerDamageDealt, Is.EqualTo(basis.UltimatePerDamageDealt * 1.2f).Within(1e-7f));
            Assert.That(h.Stats.UltimatePerDamageTaken, Is.EqualTo(basis.UltimatePerDamageTaken * 1.2f).Within(1e-7f));

            float plain = LightGaugeGain(Hero());
            float final = LightGaugeGain(h);
            Assert.That(final, Is.EqualTo(plain * 1.2f).Within(1e-5f));
        }

        static float LightGaugeGain(FighterModel hero)
        {
            MatchModel m = Duel(hero);
            LightStrike(m);
            return hero.UltimateGauge;
        }

        [Test]
        public void Final_form_extends_the_ultimate()
        {
            TechniqueDef shared = Roster.Get(Roster.Kevin).Ultimate;
            FighterModel h = Hero("noyau_forme_finale");
            Assert.That(h.Ultimate.Damage, Is.EqualTo(shared.Damage * 1.25f).Within(1e-3f));
            Assert.That(h.Ultimate.CinematicSeconds, Is.EqualTo(shared.CinematicSeconds + 1f).Within(1e-5f));

            MatchModel m = Duel(h);
            h.SetUltimateGauge(3f);
            var events = Press(m, Ulti, 0.8f);
            Assert.That(m.CinematicActive, Is.True);
            Assert.That(m.CinematicDuration, Is.EqualTo(shared.CinematicSeconds + 1f).Within(1e-5f));
            Run(m, FighterIntent.None, FighterIntent.None, shared.CinematicSeconds + 1.2f, events);
            MatchEvent end = First(events, MatchEventType.CinematicEnded);
            Assert.That(end.Type, Is.EqualTo(MatchEventType.CinematicEnded));
            Assert.That(end.Amount, Is.EqualTo(shared.Damage * 1.25f).Within(1e-2f));
        }

        // ---------- Cumul, adversaire, déterminisme, réseau ----------

        [Test]
        public void Damage_multipliers_stack_multiplicatively()
        {
            FighterModel h = Hero("souffle_aura", "resonance_liberee", "degats_plus_1", "degats_plus_2", "degats_plus_3");
            h.SetTechnique(1, HeroTechniques.Get(HeroTechniques.SouffleAura));
            var (m, events) = Release(h);
            Run(m, FighterIntent.None, FighterIntent.None, 0.6f, events);
            m.A.SetEnergy(100f);
            m.Tick(T2, FighterIntent.None, Dt);
            Run(m, FighterIntent.None, FighterIntent.None, 0.8f, events);
            Assert.That(m.A.AuraActive && m.A.IsReleased, Is.True);
            float scale = 1.18f * 1.15f * 1.2f;
            Assert.That(m.A.OutgoingDamageScale, Is.EqualTo(scale).Within(1e-4f));
            m.B.SetPosition(new Planar(m.A.Position.X, m.A.Position.Z + 1.5f));
            Assert.That(LightStrike(m), Is.EqualTo(BaseLight * scale).Within(1e-3f));
        }

        [Test]
        public void Opponent_and_shared_data_are_not_affected()
        {
            float kevinHp = Roster.Get(Roster.Kevin).Stats.MaxHp;
            float kevinSub = Roster.Get(Roster.Kevin).Stats.SubstituteEnergyCost;
            float ultDamage = Roster.Get(Roster.Kevin).Ultimate.Damage;
            var all = new List<string>();
            foreach (SkillNode n in SkillTree.All) all.Add(n.Id);
            FighterModel h = Hero(all.ToArray());
            h.SetTechnique(0, HeroTechniques.Get(HeroTechniques.SouffleAura));

            FighterModel sora = Roster.Get(Roster.Sora).CreateFighter(new Planar(0f, 6f));
            FighterModel freshGoku = Roster.Get(Roster.Sora).CreateFighter(new Planar(0f, 6f));
            MatchModel m = Fighting(h, sora);
            h.SetEnergy(100f);
            Press(m, T1, 0.6f);
            Assert.That(h.AuraActive, Is.True);

            Assert.That(sora.OutgoingDamageScale, Is.EqualTo(1f));
            Assert.That(sora.SpeedScale, Is.EqualTo(1f));
            Assert.That(sora.View.AuraActive || sora.View.IsReleased || sora.View.HasFinalForm, Is.False);
            Assert.That(sora.Stats.SubstituteEnergyCost, Is.EqualTo(freshGoku.Stats.SubstituteEnergyCost));
            Assert.That(sora.Stats.PerfectGuardWindow, Is.EqualTo(freshGoku.Stats.PerfectGuardWindow));
            Assert.That(sora.Ultimate, Is.SameAs(freshGoku.Ultimate));

            Assert.That(Roster.Get(Roster.Kevin).Stats.MaxHp, Is.EqualTo(kevinHp));
            Assert.That(Roster.Get(Roster.Kevin).Stats.SubstituteEnergyCost, Is.EqualTo(kevinSub));
            Assert.That(Roster.Get(Roster.Kevin).Ultimate.Damage, Is.EqualTo(ultDamage));
            Assert.That(Hero().Stats.MaxHp, Is.EqualTo(kevinHp), "un nouveau héros repart des valeurs de base");
        }

        static string Scripted()
        {
            FighterModel h = Hero("souffle_aura", "resonance_liberee", "esquive", "maree_garde", "degats_plus_1");
            h.SetTechnique(0, HeroTechniques.Get(HeroTechniques.ReleasedBlade));
            h.SetTechnique(1, HeroTechniques.Get(HeroTechniques.SouffleAura));
            MatchModel m = Duel(h, 2f);
            var events = new List<MatchEvent>();
            var ai = new SimpleAi(AiLevel.Normal, 7);
            for (int i = 0; i < Ticks(12f); i++)
            {
                FighterIntent ia = (i % 90) == 0 ? T1 : (i % 90) == 45 ? T2 : (i % 7) == 0 ? Atk : FighterIntent.None;
                FighterIntent ib = ai.Sample(m.B.View, m.A.View, Dt);
                m.Tick(ia, ib, Dt);
                events.AddRange(m.Events);
            }
            return $"{m.A.Hp:R}|{m.B.Hp:R}|{m.A.Energy:R}|{m.A.Position.X:R},{m.A.Position.Z:R}|{events.Count}|" +
                   $"{Count(events, MatchEventType.FormReleased)}|{Count(events, MatchEventType.BuffStarted)}";
        }

        [Test]
        public void Simulation_with_skills_stays_deterministic()
        {
            string first = Scripted();
            Assert.That(Scripted(), Is.EqualTo(first));
        }

        [Test]
        public void Skill_state_survives_the_network_round_trip()
        {
            var (m, _) = Release(Hero("resonance_liberee", "noyau_forme_finale"));
            NetFighterState s = NetFighterState.FromFighter(m.A);
            var w = new NetWriter();
            s.Write(w);
            FighterView back = NetFighterState.Read(new NetReader(w.ToArray())).ToView(0.5f, 2.4f);
            Assert.That(back.IsReleased, Is.True);
            Assert.That(back.ReleasedTimeLeft, Is.EqualTo(m.A.ReleasedTimeLeft));
            Assert.That(back.HasFinalForm, Is.True);
            Assert.That(back.AuraActive, Is.False);
        }
    }
}
