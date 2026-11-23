namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Univers d'un chapitre. Miroir local de l'enum <c>Universe</c> du plan P1-P4 (les noms sont identiques) :
    /// le mode histoire ne dépend ainsi pas de l'ordre de fusion des branches.
    /// </summary>
    public enum StoryUniverse { Original, DragonBall, Naruto, Bleach, OnePiece }

    /// <summary>Émotion affichée sur le portrait d'un locuteur.</summary>
    public enum DialogueEmotion { Neutral, Anger, Joy, Surprise, Determination, Pain }

    /// <summary>Côté de l'écran où s'affiche le portrait du locuteur.</summary>
    public enum DialogueSide { Left, Right }

    /// <summary>Type d'un nœud d'histoire (évite les tests de type à l'exécution).</summary>
    public enum StoryNodeKind { Dialogue, Battle, Tutorial, Reward, ChapterEnd }

    /// <summary>Condition de réussite d'une étape de tutoriel.</summary>
    public enum TutorialConditionKind { MoveFor, GuardHits, LandCombo, UseTechnique, DashTimes, PerfectGuard, SubstituteTimes, PerfectDodge }
}
