namespace ShonenClash.Core
{
    /// <summary>Type d'événement de combat, émis pendant un tick et lisible dans <see cref="MatchModel.Events"/>.</summary>
    public enum MatchEventType
    {
        /// <summary>Fin de l'intro : le combat commence (Fighter = -1).</summary>
        FightStarted,
        /// <summary>Coup reçu sans garde. Fighter = attaquant, Target = défenseur, Amount = dégâts appliqués.</summary>
        Hit,
        /// <summary>Coup bloqué. Amount = dégâts passés à travers la garde.</summary>
        Blocked,
        /// <summary>Garde parfaite. Fighter = attaquant, Target = défenseur.</summary>
        PerfectGuard,
        /// <summary>Garde brisée. Fighter = attaquant, Target = défenseur étourdi.</summary>
        GuardBroken,
        /// <summary>Projeté au sol. Fighter = celui qui tombe.</summary>
        Knockdown,
        /// <summary>Se relève. Amount = 1 si remontée rapide, sinon 0.</summary>
        GetUp,
        /// <summary>Coup lourd armé. Fighter = attaquant.</summary>
        HeavyStarted,
        /// <summary>Technique lancée (startup). TechniqueId, Slot = emplacement 0 à 2.</summary>
        TechniqueStarted,
        /// <summary>Fenêtre active d'une technique de zone : Position = centre, Amount = rayon.</summary>
        ZoneTriggered,
        /// <summary>Ruée ou téléportation d'une technique Rush. Position = point d'arrivée visé.</summary>
        RushStarted,
        /// <summary>Projectile créé. ProjectileId, TechniqueId, Position.</summary>
        ProjectileSpawned,
        /// <summary>Projectile détruit. ProjectileId, Reason, Position.</summary>
        ProjectileDestroyed,
        /// <summary>Ultime lancé (startup punissable). Fighter = lanceur, TechniqueId.</summary>
        UltimateStarted,
        /// <summary>Ultime raté (hors de portée ou cible invulnérable) : le lanceur reste en récupération.</summary>
        UltimateMissed,
        /// <summary>Ultime touché : la cinématique commence. Fighter = lanceur, Target = victime, Amount = durée.</summary>
        CinematicStarted,
        /// <summary>Fin de la cinématique, dégâts appliqués. Amount = dégâts.</summary>
        CinematicEnded,
        /// <summary>Substitution. Fighter = celui qui se substitue, Position = point d'arrivée.</summary>
        Substitution,
        /// <summary>Fin d'un combo. Fighter = auteur, Amount = dégâts du combo, Hits, Rank.</summary>
        ComboEnded,
        /// <summary>Un boss passe en phase 2. Fighter = boss.</summary>
        PhaseTwo,
        /// <summary>K.O. Fighter = tueur, Target = mort.</summary>
        Killed,
        /// <summary>Temps écoulé à égalité : mort subite. Amount = durée.</summary>
        SuddenDeathStarted,
        /// <summary>Fin de manche. Fighter = vainqueur (-1 = égalité).</summary>
        RoundFinished,
        /// <summary>Set : une nouvelle manche démarre. Amount = numéro de manche (1, 2, 3…).</summary>
        RoundStarted,
        /// <summary>Set terminé. Fighter = vainqueur du set (-1 = nul).</summary>
        SetFinished,

        // --- Compétences du héros (HeroSkillEffects), ajoutées à la suite ---

        /// <summary>Buff temporaire lancé (aura de ki). Fighter = bénéficiaire, TechniqueId = « souffle_aura », Amount = durée (s).
        /// Réémis si le buff est relancé avant la fin (durée remise au maximum).</summary>
        BuffStarted,
        /// <summary>Fin du buff (durée écoulée, K.O. ou reset de manche). Fighter, TechniqueId = « souffle_aura ».</summary>
        BuffEnded,
        /// <summary>Forme libérée (lame libérée). Fighter, TechniqueId = « resonance_liberee », Amount = durée (s).</summary>
        FormReleased,
        /// <summary>Fin de la forme libérée (durée écoulée, K.O. ou reset de manche). Fighter, TechniqueId = « resonance_liberee ».</summary>
        FormEnded,

        /// <summary>Esquive parfaite (dash latéral au bon timing). Fighter = attaquant, Target = celui qui esquive.
        /// Côté Unity : ralenti court ; l'attaquant au corps à corps est déséquilibré (contre-attaque gratuite).</summary>
        PerfectDodge,

        /// <summary>Saisie réussie (projection). Fighter = celui qui saisit, Target = projeté ; suivie de l'événement Hit/Killed.</summary>
        Grab,
        /// <summary>Saisie ratée (personne à portée). Fighter = celui qui a saisi dans le vide.</summary>
        GrabMissed,
        /// <summary>Deux saisies sur le même tick : elles se cassent, les deux combattants sont repoussés.</summary>
        GrabClash,
    }

    /// <summary>Raison de la destruction d'un projectile.</summary>
    public enum ProjectileEndReason { None, HitFighter, Blocked, OutOfRange, OutOfArena, Clashed, RoundReset }

    /// <summary>Événement de combat (valeur, pas d'allocation hors de la liste du match).</summary>
    public struct MatchEvent
    {
        public MatchEventType Type;
        /// <summary>Combattant à l'origine (0 = A, 1 = B, -1 = aucun).</summary>
        public int Fighter;
        /// <summary>Combattant visé (0 = A, 1 = B, -1 = aucun).</summary>
        public int Target;
        /// <summary>Valeur numérique selon le type (dégâts, durée, rayon…).</summary>
        public float Amount;
        public Planar Position;
        public string TechniqueId;
        /// <summary>Emplacement de technique (0 à 2), 3 = ultime, -1 = sans objet.</summary>
        public int Slot;
        public int ProjectileId;
        public HitOutcome Outcome;
        public ProjectileEndReason Reason;
        public int Hits;
        public ComboRank Rank;

        public override string ToString() => $"{Type} f={Fighter} t={Target} a={Amount:0.##} id={TechniqueId}";
    }
}
