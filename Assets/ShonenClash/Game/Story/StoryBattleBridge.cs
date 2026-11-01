using UnityEngine;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// Pont entre le mode histoire et l'arène — PHASE 2, pas encore écrit (dépend du nouveau <c>MatchManager</c> de
    /// l'agent p1-unity : <c>Model</c>, <c>Set</c>, <c>Hud.ShowBanner/ShowHint/HideHint</c>, <c>event Finished</c>, <c>Pause</c>).
    ///
    /// Créé par l'arène (GameBootstrap) quand <c>GameSession.Mode == GameMode.Story</c>. Il retrouve le nœud par
    /// <c>StoryCatalog.IndexOfNode(GameSession.StoryChapterId, GameSession.StoryNodeId)</c>, puis :
    /// <list type="number">
    /// <item><b>Héros</b> : équipe <c>HeroTechniques.Resolve(GameSession.HeroEquippedTechniqueIds)</c>, applique
    /// <c>PlayerProfile.ComputeModifiers()</c> (PV, énergie, dégâts) et, si <c>BattleRules.IsHeroHpCapped</c>, plafonne les
    /// PV max à <c>BattleRules.HeroHpCap</c> (après les bonus). Adversaire : PV × <c>OpponentHpFactor</c>, dégâts ×
    /// <c>OpponentDamageFactor</c>, nom affiché <c>GameSession.P2DisplayName</c>.</item>
    /// <item><b>Indices</b> : affiche <c>BattleNode.Hints</c> en rotation (<c>Hud.ShowHint</c>, ~6 s chacun, pause entre deux),
    /// puis <c>Phase2Hints</c> après le passage en phase 2.</item>
    /// <item><b>Boss</b> : sur l'événement <c>MatchEventType.PhaseTwo</c> (ou <c>FighterView.PhaseTwoReached</c>), bannière
    /// « PHASE 2 » + <c>Phase2SignatureName</c> (<c>Hud.ShowBanner</c>, avec <c>Phase2Banner</c> en sous-titre) ; l'IA joue
    /// la technique de l'emplacement <c>BattleNode.Phase2SignatureSlot</c> (Gardien : 1 = « Onde du Noyau » ; Vegeta : 0).
    /// Signe avant-coureur visuel au <c>TechniqueStarted</c> de cette technique (lueur au sol pendant son startup).</item>
    /// <item><b>Tutoriel</b> : remplace l'IA de l'adversaire par un <c>TrainingDummyIntent</c> ; chaque tick, après
    /// <c>Set.Tick</c>, appelle <c>TutorialEvaluator.Tick(Set.Events, hero.View, dt)</c>, règle
    /// <c>dummy.Attacking = evaluator.DummyShouldAttack</c> et <c>dummy.UseHeavy = evaluator.DummyShouldUseHeavy</c>,
    /// garde les deux combattants en vie (<c>SetHp</c> à fond quand ils passent sous 30 %), remplit l'énergie pour les
    /// étapes <c>UseTechnique</c>. Superposition : titre du tutoriel, consigne de l'étape (<c>CurrentStep.Instruction</c>),
    /// progression (<c>ProgressLabel</c>, barre <c>ProgressRatio</c>), éloge (<c>PraiseText</c>) avec <c>SfxId.UiConfirm</c> sur
    /// <c>StepJustCompleted</c>, boutons « Passer l'étape » (<c>SkipStep</c>) et « Quitter ». Fin : <c>Completed</c>.</item>
    /// <item><b>Fin</b> : sur <c>Finished</c> (ou tutoriel terminé), remplit <c>GameSession.LastOutcome</c> (<c>Valid</c>,
    /// <c>P1Won</c> — vrai pour un tutoriel réussi —, <c>P1HpRatioEnd</c>, <c>P1MaxCombo</c>, <c>P1ComboGrade</c> 0=D…4=S, etc.) puis
    /// recharge <c>GameSession.MenuScene</c> : <see cref="StoryRunner"/> reprend la main (écran de résultat, nœud suivant).
    /// Quitter un tutoriel ou un combat : <c>Valid = true, P1Won = false</c> (défaite, « Réessayer »).</item>
    /// </list>
    /// </summary>
    public sealed class StoryBattleBridge : MonoBehaviour
    {
    }
}
