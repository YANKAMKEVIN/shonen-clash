using ShonenClash.Core;

namespace ShonenClash.Game.Combat
{
    /// <summary>
    /// Préparation d'un <see cref="FighterModel"/> avant le match : techniques équipées, facteurs de PV et de dégâts
    /// (mode histoire, handicap). Les <see cref="TechniqueDef"/> du roster sont partagées : on les clone avant de les modifier.
    /// </summary>
    public static class FighterSetup
    {
        /// <summary>
        /// Équipe les techniques demandées (ids) dans les emplacements 0..2. Un id vide ou inconnu garde la technique
        /// par défaut du roster pour cet emplacement. <paramref name="ids"/> null = aucune modification.
        /// </summary>
        public static void EquipTechniques(FighterModel fighter, CharacterData data, string[] ids)
        {
            if (fighter == null || ids == null) return;
            for (int slot = 0; slot < FighterModel.TechniqueSlots; slot++)
            {
                TechniqueDef def = slot < ids.Length ? Roster.FindTechnique(ids[slot]) : null;
                if (def != null && def.IsUltimate) def = null;     // un ultime n'occupe jamais un emplacement de technique
                if (def == null) def = DefaultTechnique(data, slot);
                fighter.SetTechnique(slot, def);
            }
        }

        static TechniqueDef DefaultTechnique(CharacterData data, int slot)
        {
            if (data == null) return null;
            return slot == 0 ? data.Technique1 : slot == 1 ? data.Technique2 : data.Technique3;
        }

        /// <summary>Multiplie les PV max (et remet les PV au maximum).</summary>
        public static void ApplyHpFactor(FighterModel fighter, float factor)
        {
            if (fighter == null || factor <= 0f || factor == 1f) return;
            fighter.Stats.MaxHp *= factor;
            fighter.SetHp(fighter.Stats.MaxHp);
        }

        /// <summary>
        /// Multiplie tous les dégâts infligés : chaîne légère, coup lourd (réglages déjà clonés par le roster),
        /// techniques et ultime (clonés ici pour ne pas toucher aux fiches partagées).
        /// </summary>
        public static void ApplyDamageFactor(FighterModel fighter, float factor)
        {
            if (fighter == null || factor <= 0f || factor == 1f) return;
            FighterStats s = fighter.Stats;
            if (s.LightChain != null)
                for (int i = 0; i < s.LightChain.Length; i++) s.LightChain[i].Damage *= factor;
            s.HeavyAttack.Damage *= factor;
            for (int slot = 0; slot < FighterModel.TechniqueSlots; slot++)
            {
                TechniqueDef t = fighter.Equipped[slot];
                if (t != null) fighter.SetTechnique(slot, Scaled(t, factor));
            }
            if (fighter.Ultimate != null) fighter.Ultimate = Scaled(fighter.Ultimate, factor);
        }

        /// <summary>Copie d'une technique dont les dégâts sont multipliés (même id, pour le visuel et le réseau).</summary>
        public static TechniqueDef Scaled(TechniqueDef t, float damageFactor)
        {
            TechniqueDef c = Clone(t);
            c.Damage *= damageFactor;
            return c;
        }

        /// <summary>Copie champ par champ (TechniqueDef n'expose pas de Clone).</summary>
        public static TechniqueDef Clone(TechniqueDef t)
        {
            if (t == null) return null;
            return new TechniqueDef
            {
                Id = t.Id,
                DisplayName = t.DisplayName,
                Kind = t.Kind,
                EnergyCost = t.EnergyCost,
                Startup = t.Startup,
                Active = t.Active,
                Recovery = t.Recovery,
                Damage = t.Damage,
                Range = t.Range,
                Speed = t.Speed,
                Radius = t.Radius,
                Knockback = t.Knockback,
                GuardPierce = t.GuardPierce,
                GuardFill = t.GuardFill,
                Knockdown = t.Knockdown,
                Teleport = t.Teleport,
                IsUltimate = t.IsUltimate,
                CinematicSeconds = t.CinematicSeconds,
            };
        }
    }
}
