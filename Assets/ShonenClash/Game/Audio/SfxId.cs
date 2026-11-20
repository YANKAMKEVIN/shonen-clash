namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Identifiants des effets sonores de la banque. L'ordre numérique sert d'index dans les tableaux :
    /// ajouter un nouvel effet à la FIN de l'enum, puis une recette dans <see cref="SfxRecipes"/>.
    /// </summary>
    public enum SfxId
    {
        // Combat : coups
        LightHit1 = 0,
        LightHit2,
        LightHit3,
        HeavyHit,
        Blocked,
        PerfectGuard,
        GuardBreak,
        Whoosh,
        Dash,
        Substitution,

        // Combat : énergie et techniques
        ProjectileFire,
        ProjectileHit,
        EnergyCharge,
        UltimateStart,
        UltimateHit,

        // Déroulement du match
        Ko,
        RoundStart,
        TimerTick,

        // Interface
        UiTap,
        UiConfirm,
        UiBack,
        LevelUp,
        Victory,
        Defeat,
        DialogueBlip,

        // Ajouts (toujours à la suite : l'ordre indexe la banque)
        /// <summary>Appui refusé : technique ou ultime indisponible.</summary>
        UiDenied,
        /// <summary>Battement de cœur des PV critiques.</summary>
        Heartbeat,
    }
}
