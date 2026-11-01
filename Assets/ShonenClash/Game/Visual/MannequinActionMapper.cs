using ShonenClash.Core;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Traduit l'état du noyau en entrée d'animation. Fichier volontairement isolé : l'orchestrateur l'étendra quand les états
    /// Technique / Ultimate / GuardBroken (Knockdown, GetUp...) arriveront dans <see cref="FighterState"/> — il suffit d'ajouter
    /// des <c>case</c> dans <see cref="ActionFor"/> et, si besoin, un calcul de progression dans <see cref="FromView"/>.
    /// </summary>
    public static class MannequinActionMapper
    {
        /// <summary>Fin du startup dans la progression normalisée d'un coup (les clips d'attaque sont écrits sur ces repères).</summary>
        public const float StartupEnd = 0.35f;
        /// <summary>Fin de la fenêtre active ; la recovery occupe le reste (0.55 → 1).</summary>
        public const float ActiveEnd = 0.55f;

        /// <summary>
        /// Construit l'entrée de base d'un combattant à partir de sa photo. Vitesse locale, impulsion de coup et sol sont à renseigner ensuite
        /// par l'appelant (voir <see cref="AnimatorInput.SetWorldVelocity"/>).
        /// </summary>
        /// <param name="comboIndex">Index du coup en cours (<c>FighterModel.ComboIndex</c>), -1 hors attaque.</param>
        /// <param name="attackPhase">Phase du coup (<c>FighterModel.Phase</c>).</param>
        /// <param name="phaseProgress">Progression 0–1 à l'intérieur de la phase (voir <see cref="PhaseOf"/>).</param>
        public static AnimatorInput FromView(FighterView view, int comboIndex, AttackPhase attackPhase, float phaseProgress)
        {
            AnimatorInput input = AnimatorInput.Neutral;
            input.Action = ActionFor(view.State, comboIndex);
            input.ComboIndex = comboIndex;
            input.Blocking = view.IsGuarding;
            input.ActionProgress = view.State == FighterState.Attack ? AttackProgress(attackPhase, phaseProgress) : -1f;
            return input;
        }

        /// <summary>État du noyau → action visuelle. Étendre ici pour les nouveaux états.</summary>
        public static MannequinAction ActionFor(FighterState state, int comboIndex)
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
                default: return MannequinAction.Idle;
            }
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
            if (stateTime < step.Startup)
            {
                phase = AttackPhase.Startup;
                progress = step.Startup > 1e-5f ? stateTime / step.Startup : 1f;
            }
            else if (stateTime < step.Startup + step.Active)
            {
                phase = AttackPhase.Active;
                progress = step.Active > 1e-5f ? (stateTime - step.Startup) / step.Active : 1f;
            }
            else
            {
                phase = AttackPhase.Recovery;
                progress = step.Recovery > 1e-5f ? (stateTime - step.Startup - step.Active) / step.Recovery : 1f;
            }
            if (progress > 1f) progress = 1f;
        }
    }
}
