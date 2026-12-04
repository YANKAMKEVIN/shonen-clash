using System;
using System.Collections.Generic;
using ShonenClash.Core.Progression;

namespace ShonenClash.Core
{
    /// <summary>
    /// Effets en combat des compétences de l'arbre du héros (GDD 5.2, <c>Core/Progression/SkillTree.cs</c>), appliqués
    /// au <see cref="FighterModel"/> du héros avant le combat, depuis le profil. C# pur, déterministe ; seuls des
    /// réglages et des drapeaux du modèle changent, rien n'est alloué pendant les ticks.
    /// <para>Effets permanents (réglages) : PV max, énergie max, dégâts, coûts de substitution et de dash, fenêtre de
    /// garde parfaite, recul du coup lourd, énergie de départ, gain d'ultime, ultime étendu (copie de l'ultime).
    /// Effets temporaires (simulés par <see cref="FighterModel"/>) : buff d'aura de ki, forme libérée.</para>
    /// <para><see cref="Apply(FighterModel, IReadOnlyCollection{string}, StatModifiers)"/> est idempotent : les réglages
    /// touchés sont capturés au premier appel et recalculés depuis ces valeurs d'origine à chaque appel. Le combattant
    /// doit avoir ses propres réglages (<see cref="CharacterData.CreateFighter"/> les clone) ; l'ultime partagé du roster
    /// n'est jamais modifié (copie).</para>
    /// </summary>
    public static class HeroSkillEffects
    {
        // --- Ids des compétences sans technique (les techniques sont dans HeroTechniques) ---
        public const string Dodge = "esquive";
        public const string EncreSubstitution = "encre_substitution";
        public const string MareeGuard = "maree_garde";
        public const string FinalForm = "noyau_forme_finale";

        // --- esquive ---
        /// <summary>Réduction du coût de substitution (−25 %).</summary>
        public const float DodgeSubstituteReduction = 0.25f;
        /// <summary>Coût d'endurance du dash × 0,85.</summary>
        public const float DodgeDashCostFactor = 0.85f;

        // --- encre_substitution ---
        /// <summary>Réduction du coût de substitution (−40 %), multiplicative avec celle de l'esquive.</summary>
        public const float EncreSubstituteReduction = 0.40f;
        /// <summary>Plancher du coût de substitution réduit.</summary>
        public const float SubstituteCostFloor = 8f;
        /// <summary>Fenêtre de substitution élargie : l'appui est mémorisé 0,30 s (au lieu de 0,18 s).</summary>
        public const float EncreSubstituteBufferSeconds = 0.30f;

        // --- souffle_aura (buff) ---
        public const float AuraSeconds = 6f;
        public const float AuraDamageBonus = 0.15f;
        public const float AuraEnergyRegenFactor = 1.5f;

        // --- resonance_liberee (forme libérée) ---
        public const float ReleasedSeconds = 8f;
        public const float ReleaseEnergyCost = 45f;
        public const float ReleasedSpeedBonus = 0.12f;
        public const float ReleasedDamageBonus = 0.20f;
        /// <summary>Part de la réduction de garde ignorée par la chaîne légère en forme libérée.</summary>
        public const float ReleasedLightGuardPierce = 0.25f;

        // --- maree_garde ---
        public const float MareePerfectGuardWindow = 0.20f;
        public const float MareePushbackFactor = 1.5f;
        public const float MareeStaggerBonus = 0.1f;

        // --- maree_courant ---
        /// <summary>Recul du coup lourd × 1,5 (projette plus loin).</summary>
        public const float CourantHeavyKnockbackFactor = 1.5f;

        // --- noyau_forme_finale ---
        public const float FinalFormEnergyStart = 40f;
        /// <summary>Gain de jauge d'ultime × 1,2.</summary>
        public const float FinalFormUltimateGainFactor = 1.2f;
        /// <summary>Dégâts de l'ultime × 1,25.</summary>
        public const float FinalFormUltimateDamageFactor = 1.25f;
        /// <summary>Cinématique de l'ultime + 1 s.</summary>
        public const float FinalFormCinematicBonusSeconds = 1f;

        /// <summary>Raccourci : compétences et bonus de stats du profil.</summary>
        public static void Apply(FighterModel hero, PlayerProfile profile)
        {
            if (profile == null) Apply(hero, null, StatModifiers.Identity);
            else Apply(hero, profile.UnlockedSkills, profile.ComputeModifiers());
        }

        /// <summary>
        /// Applique au héros les multiplicateurs de stats (<paramref name="mods"/>) et l'effet de chaque compétence
        /// débloquée. Remet ensuite PV au maximum et énergie à l'énergie de départ (préparation d'avant-combat).
        /// Idempotent ; un second appel avec moins de compétences retire les effets absents.
        /// </summary>
        public static void Apply(FighterModel hero, IReadOnlyCollection<string> unlockedSkills, StatModifiers mods)
        {
            if (hero == null) return;
            FighterStats s = hero.Stats;
            HeroSkillBaseline b = hero.SkillBaseline;
            if (b == null) hero.SkillBaseline = b = HeroSkillBaseline.Capture(hero);
            else if (!ReferenceEquals(hero.Ultimate, b.AppliedUltimate)) b.Ultimate = hero.Ultimate; // ultime changé depuis
            b.Restore(s);

            bool dodge = Has(unlockedSkills, Dodge);
            bool ninja = Has(unlockedSkills, EncreSubstitution);
            bool haki = Has(unlockedSkills, MareeGuard);
            bool fruit = Has(unlockedSkills, HeroTechniques.GrandCourant);
            bool final = Has(unlockedSkills, FinalForm);

            // Stats de l'arbre (pv_plus_N, energie_plus_N, degats_plus_N).
            s.MaxHp = b.MaxHp * Positive(mods.HpMultiplier);
            s.EnergyMax = b.EnergyMax * Positive(mods.EnergyMultiplier);
            float damage = Positive(mods.DamageMultiplier);
            hero.DamageMultiplier = damage;

            // Esquive et substitution améliorée.
            if (dodge || ninja)
            {
                float cost = b.SubstituteEnergyCost;
                if (dodge) cost *= 1f - DodgeSubstituteReduction;
                if (ninja) cost *= 1f - EncreSubstituteReduction;
                s.SubstituteEnergyCost = Math.Max(Math.Min(b.SubstituteEnergyCost, SubstituteCostFloor), cost);
            }
            if (dodge) s.DashStaminaCost = b.DashStaminaCost * DodgeDashCostFactor;
            if (ninja)
            {
                s.SubstituteBufferSeconds = Math.Max(b.SubstituteBufferSeconds, EncreSubstituteBufferSeconds);
                s.SubstituteFromGuardBroken = true;
            }

            // Haki de garde.
            if (haki)
            {
                s.PerfectGuardWindow = Math.Max(b.PerfectGuardWindow, MareePerfectGuardWindow);
                s.PerfectGuardPushback = b.PerfectGuardPushback * MareePushbackFactor;
                s.PerfectGuardStagger = b.PerfectGuardStagger + MareeStaggerBonus;
            }

            // Capacité du fruit : le coup lourd projette plus loin (la ruée est la technique équipable).
            if (fruit)
            {
                AttackStep heavy = b.HeavyAttack;
                heavy.Knockback *= CourantHeavyKnockbackFactor;
                s.HeavyAttack = heavy;
            }

            // Forme finale du Noyau : passif + ultime étendu.
            hero.HasFinalForm = final;
            if (final)
            {
                s.EnergyStart = Math.Max(b.EnergyStart, FinalFormEnergyStart);
                s.UltimatePerDamageDealt = b.UltimatePerDamageDealt * FinalFormUltimateGainFactor;
                s.UltimatePerDamageTaken = b.UltimatePerDamageTaken * FinalFormUltimateGainFactor;
            }

            // Ultime : les dégâts de base de l'arbre s'y appliquent (il ne passe pas par CombatResolver.Deliver).
            TechniqueDef ultimate = b.Ultimate;
            if (ultimate != null && (damage != 1f || final))
            {
                ultimate = Clone(ultimate);
                ultimate.Damage *= damage * (final ? FinalFormUltimateDamageFactor : 1f);
                if (final) ultimate.CinematicSeconds += FinalFormCinematicBonusSeconds;
            }
            hero.Ultimate = ultimate;
            b.AppliedUltimate = ultimate;

            // Techniques à effet (souffle_eclair, encre_doubles, maree_courant : rien de plus que leur TechniqueDef).
            hero.AuraBuffEnabled = Has(unlockedSkills, HeroTechniques.SouffleAura);
            hero.BladeReleaseEnabled = Has(unlockedSkills, HeroTechniques.ReleasedBlade);

            hero.ClearSkillTimers();
            hero.SetHp(s.MaxHp);
            hero.SetEnergy(Math.Min(s.EnergyStart, s.EnergyMax));
        }

        /// <summary>Vrai si l'id figure dans la collection (comparaison ordinale ; null = aucune compétence).</summary>
        public static bool Has(IReadOnlyCollection<string> skills, string id)
        {
            if (skills == null) return false;
            foreach (string s in skills)
                if (string.Equals(s, id, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Multiplicateur exploitable : 0 ou négatif (ex. <c>default(StatModifiers)</c>) = neutre, sinon au moins 0,1.</summary>
        static float Positive(float m) => m <= 0f ? 1f : m < 0.1f ? 0.1f : m;

        static TechniqueDef Clone(TechniqueDef t) => new TechniqueDef
        {
            Id = t.Id, DisplayName = t.DisplayName, Kind = t.Kind, EnergyCost = t.EnergyCost,
            Startup = t.Startup, Active = t.Active, Recovery = t.Recovery, Damage = t.Damage, Range = t.Range,
            Speed = t.Speed, Radius = t.Radius, Knockback = t.Knockback, GuardPierce = t.GuardPierce,
            GuardFill = t.GuardFill, Knockdown = t.Knockdown, Teleport = t.Teleport, IsUltimate = t.IsUltimate,
            CinematicSeconds = t.CinematicSeconds,
        };
    }

    /// <summary>Valeurs d'origine des réglages touchés par <see cref="HeroSkillEffects"/> (capturées une fois).</summary>
    internal sealed class HeroSkillBaseline
    {
        public float MaxHp, EnergyMax, EnergyStart;
        public float SubstituteEnergyCost, SubstituteBufferSeconds, DashStaminaCost;
        public bool SubstituteFromGuardBroken;
        public float PerfectGuardWindow, PerfectGuardPushback, PerfectGuardStagger;
        public float UltimatePerDamageDealt, UltimatePerDamageTaken;
        public AttackStep HeavyAttack;
        /// <summary>Ultime d'origine (jamais modifié) et copie posée par le dernier Apply.</summary>
        public TechniqueDef Ultimate, AppliedUltimate;

        public static HeroSkillBaseline Capture(FighterModel f)
        {
            FighterStats s = f.Stats;
            return new HeroSkillBaseline
            {
                MaxHp = s.MaxHp, EnergyMax = s.EnergyMax, EnergyStart = s.EnergyStart,
                SubstituteEnergyCost = s.SubstituteEnergyCost, SubstituteBufferSeconds = s.SubstituteBufferSeconds,
                DashStaminaCost = s.DashStaminaCost, SubstituteFromGuardBroken = s.SubstituteFromGuardBroken,
                PerfectGuardWindow = s.PerfectGuardWindow, PerfectGuardPushback = s.PerfectGuardPushback,
                PerfectGuardStagger = s.PerfectGuardStagger,
                UltimatePerDamageDealt = s.UltimatePerDamageDealt, UltimatePerDamageTaken = s.UltimatePerDamageTaken,
                HeavyAttack = s.HeavyAttack, Ultimate = f.Ultimate, AppliedUltimate = f.Ultimate,
            };
        }

        public void Restore(FighterStats s)
        {
            s.MaxHp = MaxHp; s.EnergyMax = EnergyMax; s.EnergyStart = EnergyStart;
            s.SubstituteEnergyCost = SubstituteEnergyCost; s.SubstituteBufferSeconds = SubstituteBufferSeconds;
            s.DashStaminaCost = DashStaminaCost; s.SubstituteFromGuardBroken = SubstituteFromGuardBroken;
            s.PerfectGuardWindow = PerfectGuardWindow; s.PerfectGuardPushback = PerfectGuardPushback;
            s.PerfectGuardStagger = PerfectGuardStagger;
            s.UltimatePerDamageDealt = UltimatePerDamageDealt; s.UltimatePerDamageTaken = UltimatePerDamageTaken;
            s.HeavyAttack = HeavyAttack;
        }
    }
}
