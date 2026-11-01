using ShonenClash.Core;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Traduit l'état du noyau en entrée d'animation. Couvre tous les états P1 : coups légers, coup lourd, techniques
    /// (projectile / zone / ruée), ultime (charge puis libération), garde brisée, projection au sol, substitution.
    /// La relevée (<see cref="MannequinAction.GetUp"/>) et la victoire n'ont pas d'état noyau : le contrôleur les force.
    /// </summary>
    public static class MannequinActionMapper
    {
        /// <summary>Fin du startup dans la progression normalisée d'un coup (les clips d'attaque sont écrits sur ces repères).</summary>
        public const float StartupEnd = 0.35f;
        /// <summary>Fin de la fenêtre active ; la recovery occupe le reste (0.55 → 1).</summary>
        public const float ActiveEnd = 0.55f;

        /// <summary>
        /// Construit l'entrée de base d'un combattant à partir de sa photo. Vitesse locale, impulsion de coup et sol sont à renseigner ensuite
        /// par l'appelant (voir <see cref="AnimatorInput.SetWorldVelocity"/>). Le type de technique est retrouvé par l'id actif (roster).
        /// </summary>
        /// <param name="comboIndex">Index du coup en cours (<c>FighterModel.ComboIndex</c>), -1 hors attaque.</param>
        /// <param name="attackPhase">Phase du coup (<c>FighterModel.Phase</c>).</param>
        /// <param name="phaseProgress">Progression 0–1 à l'intérieur de la phase (voir <see cref="PhaseOf(float, AttackStep, out AttackPhase, out float)"/>).</param>
        public static AnimatorInput FromView(FighterView view, int comboIndex, AttackPhase attackPhase, float phaseProgress)
        {
            return FromState(view.State, comboIndex, attackPhase, phaseProgress, TechniqueKindOf(view.ActiveTechniqueId), view.IsGuarding);
        }

        /// <summary>Variante sans <see cref="FighterView"/> (contrôleur, client réseau) : le type de technique est fourni directement.</summary>
        public static AnimatorInput FromState(FighterState state, int comboIndex, AttackPhase attackPhase, float phaseProgress,
            TechniqueKind techniqueKind, bool guarding)
        {
            AnimatorInput input = AnimatorInput.Neutral;
            input.Action = ActionFor(state, comboIndex, attackPhase, techniqueKind);
            input.ComboIndex = comboIndex;
            input.Blocking = guarding;
            input.ActionProgress = HasStrikeProgress(state) ? AttackProgress(attackPhase, phaseProgress) : -1f;
            return input;
        }

        /// <summary>États dont le clip est écrit sur les repères startup / active / recovery (progression fournie par le noyau).</summary>
        static bool HasStrikeProgress(FighterState state)
        {
            return state == FighterState.Attack || state == FighterState.HeavyAttack || state == FighterState.Technique;
        }

        /// <summary>État du noyau → action visuelle (compatibilité P0 : sans phase ni type de technique).</summary>
        public static MannequinAction ActionFor(FighterState state, int comboIndex)
        {
            return ActionFor(state, comboIndex, AttackPhase.None, TechniqueKind.Projectile);
        }

        /// <summary>État du noyau → action visuelle.</summary>
        public static MannequinAction ActionFor(FighterState state, int comboIndex, AttackPhase phase, TechniqueKind techniqueKind)
        {
            switch (state)
            {
                case FighterState.Neutral: return MannequinAction.Idle;
                case FighterState.Dash: return MannequinAction.Dash;
                case FighterState.Guard: return MannequinAction.Guard;
                case FighterState.Hitstun: return MannequinAction.Hit;
                case FighterState.Dead: return MannequinAction.KO;
                case FighterState.Attack:
                    return comboIndex <= 0 ? MannequinAction.Light1
                        : comboIndex == 1 ? MannequinAction.Light2
                        : MannequinAction.Light3;
                case FighterState.HeavyAttack: return MannequinAction.Heavy;
                case FighterState.Technique:
                    switch (techniqueKind)
                    {
                        case TechniqueKind.Zone: return MannequinAction.TechZone;
                        case TechniqueKind.Rush: return MannequinAction.TechRush;
                        default: return MannequinAction.TechProjectile;
                    }
                // Ultime : charge pendant le startup, libération ensuite (et pendant la cinématique).
                case FighterState.Ultimate:
                    return phase == AttackPhase.Startup ? MannequinAction.UltimateCharge : MannequinAction.UltimateRelease;
                case FighterState.Knockdown: return MannequinAction.Knockdown;
                case FighterState.GuardBroken: return MannequinAction.GuardBroken;
                // Substitution : l'animateur montre un dash (traînée), le corps est téléporté par le contrôleur.
                case FighterState.Substitute: return MannequinAction.Dash;
                default: return MannequinAction.Idle;
            }
        }

        /// <summary>Type d'une technique d'après son id (roster) ; projectile si inconnue.</summary>
        public static TechniqueKind TechniqueKindOf(string techniqueId)
        {
            if (string.IsNullOrEmpty(techniqueId)) return TechniqueKind.Projectile;
            TechniqueDef def = Roster.FindTechnique(techniqueId);
            return def != null ? def.Kind : TechniqueKind.Projectile;
        }

        /// <summary>Phase + progression dans la phase → progression globale 0–1 sur les repères startup 0–0.35, active 0.35–0.55, recovery 0.55–1.</summary>
        public static float AttackProgress(AttackPhase phase, float phaseProgress)
        {
            if (phaseProgress < 0f) phaseProgress = 0f; else if (phaseProgress > 1f) phaseProgress = 1f;
            switch (phase)
            {
                case AttackPhase.Startup: return StartupEnd * phaseProgress;
                case AttackPhase.Active: return StartupEnd + (ActiveEnd - StartupEnd) * phaseProgress;
                case AttackPhase.Recovery: return ActiveEnd + (1f - ActiveEnd) * phaseProgress;
                default: return 0f;
            }
        }

        /// <summary>
        /// Calcule phase et progression dans la phase depuis le temps écoulé dans l'état (<c>FighterModel.StateTime</c>) et le coup courant
        /// (<c>FighterModel.CurrentStep</c>) : de quoi alimenter <see cref="FromView"/> sans modifier le noyau.
        /// </summary>
        public static void PhaseOf(float stateTime, AttackStep step, out AttackPhase phase, out float progress)
        {
            PhaseOf(stateTime, step.Startup, step.Active, step.Recovery, out phase, out progress);
        }

        /// <summary>Même calcul pour une technique ou un ultime (durées de la <see cref="TechniqueDef"/>).</summary>
        public static void PhaseOf(float stateTime, TechniqueDef def, out AttackPhase phase, out float progress)
        {
            if (def == null) { phase = AttackPhase.Active; progress = 0f; return; }
            PhaseOf(stateTime, def.Startup, def.Active, def.Recovery, out phase, out progress);
        }

        /// <summary>Calcul générique à partir des trois durées.</summary>
        public static void PhaseOf(float stateTime, float startup, float active, float recovery, out AttackPhase phase, out float progress)
        {
            if (stateTime < startup)
            {
                phase = AttackPhase.Startup;
                progress = startup > 1e-5f ? stateTime / startup : 1f;
            }
            else if (stateTime < startup + active)
            {
                phase = AttackPhase.Active;
                progress = active > 1e-5f ? (stateTime - startup) / active : 1f;
            }
            else
            {
                phase = AttackPhase.Recovery;
                progress = recovery > 1e-5f ? (stateTime - startup - active) / recovery : 1f;
            }
            if (progress > 1f) progress = 1f;
            if (progress < 0f) progress = 0f;
        }
    }
}
