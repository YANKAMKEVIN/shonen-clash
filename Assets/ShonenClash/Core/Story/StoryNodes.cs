using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Story
{
    /// <summary>Un chapitre : liste ordonnée de nœuds qui se termine toujours par un <see cref="ChapterEndNode"/>.</summary>
    public sealed class Chapter
    {
        public string Id { get; }
        public string Title { get; }
        public StoryUniverse Universe { get; }
        /// <summary>Identifiant d'arène par défaut (<c>noyau</c>, <c>terres_ki</c>, ...).</summary>
        public string ArenaId { get; }
        /// <summary>Niveau maximal du héros dans ce chapitre (GDD 5.2 : le niveau plafonne par chapitre).</summary>
        public int LevelCap { get; }
        /// <summary>Résumé d'une ligne affiché sur la carte des chapitres.</summary>
        public string Synopsis { get; }
        public IReadOnlyList<StoryNode> Nodes { get; }

        public Chapter(string id, string title, StoryUniverse universe, string arenaId, int levelCap,
                       string synopsis, IReadOnlyList<StoryNode> nodes)
        {
            Id = id;
            Title = title;
            Universe = universe;
            ArenaId = arenaId;
            LevelCap = levelCap;
            Synopsis = synopsis;
            Nodes = nodes;
        }
    }

    /// <summary>Base de tous les nœuds d'histoire. L'id est unique dans tout le catalogue.</summary>
    public abstract class StoryNode
    {
        public string Id { get; }
        public abstract StoryNodeKind Kind { get; }

        protected StoryNode(string id)
        {
            Id = id;
        }
    }

    /// <summary>Une réplique. Texte : au plus 2 lignes (séparées par '\n') de 60 caractères.</summary>
    public sealed class DialogueLine
    {
        public const int MaxLines = 2;
        public const int MaxCharsPerLine = 60;

        public string SpeakerId { get; }
        public string DisplayName { get; }
        public string Text { get; }
        public DialogueEmotion Emotion { get; }
        public DialogueSide Side { get; }

        public DialogueLine(string speakerId, string displayName, string text, DialogueEmotion emotion, DialogueSide side)
        {
            SpeakerId = speakerId;
            DisplayName = displayName;
            Text = text;
            Emotion = emotion;
            Side = side;
        }
    }

    public sealed class DialogueNode : StoryNode
    {
        public override StoryNodeKind Kind => StoryNodeKind.Dialogue;
        public IReadOnlyList<DialogueLine> Lines { get; }

        public DialogueNode(string id, IReadOnlyList<DialogueLine> lines) : base(id)
        {
            Lines = lines;
        }
    }

    /// <summary>Règles d'un combat d'histoire (1 manche par défaut, GDD 3.7).</summary>
    public sealed class BattleRules
    {
        public int Rounds = 1;
        public float TimerSeconds = 90f;
        /// <summary>PV max du héros plafonnés à cette valeur ; 0 = pas de plafond.</summary>
        public float HeroHpCap;
        /// <summary>Multiplicateur des PV de l'adversaire (1 = normal ; &lt; 1 pour un « écho » affaibli).</summary>
        public float OpponentHpFactor = 1f;
        /// <summary>Multiplicateur des dégâts de l'adversaire.</summary>
        public float OpponentDamageFactor = 1f;

        public bool IsHeroHpCapped => HeroHpCap > 0f;
    }

    public sealed class BattleNode : StoryNode
    {
        /// <summary>Durée minimale (secondes) du signe avant-coureur d'une attaque signature (GDD 5.3 : 0,6 s).</summary>
        public const float MinSignatureTelegraphSeconds = 0.6f;

        public override StoryNodeKind Kind => StoryNodeKind.Battle;

        /// <summary>Id du personnage de roster qui sert de modèle (<c>goku</c>, <c>gardien_noyau</c>, ...).</summary>
        public string OpponentId { get; }
        /// <summary>Nom affiché ; différent de l'id pour les soldats et les échos.</summary>
        public string OpponentName { get; }
        public AiLevel AiLevel { get; }
        public string ArenaId { get; }
        public BattleRules Rules { get; }
        /// <summary>Conseils affichés pendant le combat (une ligne de 60 caractères maximum chacun).</summary>
        public IReadOnlyList<string> Hints { get; internal set; } = Array.Empty<string>();

        public bool IsBoss { get; internal set; }
        /// <summary>Boss uniquement : part de PV restante qui déclenche la phase 2.</summary>
        public float Phase2HpRatio { get; internal set; }
        /// <summary>Boss uniquement : nom de l'attaque signature de la phase 2.</summary>
        public string Phase2SignatureName { get; internal set; } = "";
        /// <summary>Boss uniquement : description lisible (signal, réponse attendue) de l'attaque signature.</summary>
        public string Phase2SignatureDescription { get; internal set; } = "";
        /// <summary>Boss uniquement : durée du signe avant-coureur de l'attaque signature.</summary>
        public float Phase2TelegraphSeconds { get; internal set; }
        /// <summary>Boss uniquement : bandeau affiché au passage en phase 2.</summary>
        public string Phase2Banner { get; internal set; } = "";
        /// <summary>
        /// Boss uniquement : emplacement (0 à 2) de la technique du roster qui joue l'attaque signature en phase 2
        /// (Gardien : 1 = « Onde du Noyau » ; Vegeta : 0 = sa technique 1, lancée plus souvent). -1 hors boss.
        /// </summary>
        public int Phase2SignatureSlot { get; internal set; } = -1;
        /// <summary>Boss uniquement : conseils affichés en phase 2.</summary>
        public IReadOnlyList<string> Phase2Hints { get; internal set; } = Array.Empty<string>();

        /// <summary>Nombre de phases : 2 pour un boss, 1 sinon.</summary>
        public int PhaseCount => IsBoss ? 2 : 1;

        public BattleNode(string id, string opponentId, string opponentName, AiLevel aiLevel, string arenaId, BattleRules rules)
            : base(id)
        {
            OpponentId = opponentId;
            OpponentName = opponentName;
            AiLevel = aiLevel;
            ArenaId = arenaId;
            Rules = rules;
        }
    }

    /// <summary>Condition de réussite d'une étape de tutoriel ; construire avec les fabriques statiques.</summary>
    public sealed class TutorialCondition
    {
        public TutorialConditionKind Kind { get; }
        /// <summary>Secondes (MoveFor) ou nombre de répétitions (les autres) ; toujours &gt; 0.</summary>
        public float Amount { get; }
        /// <summary>Id de technique pour <see cref="TutorialConditionKind.UseTechnique"/>, sinon vide.</summary>
        public string TechniqueId { get; }

        TutorialCondition(TutorialConditionKind kind, float amount, string techniqueId)
        {
            Kind = kind;
            Amount = amount;
            TechniqueId = techniqueId;
        }

        public static TutorialCondition MoveFor(float seconds) => new TutorialCondition(TutorialConditionKind.MoveFor, seconds, "");
        public static TutorialCondition GuardHits(int n) => new TutorialCondition(TutorialConditionKind.GuardHits, n, "");
        public static TutorialCondition LandCombo(int n) => new TutorialCondition(TutorialConditionKind.LandCombo, n, "");
        public static TutorialCondition UseTechnique(string techniqueId) => new TutorialCondition(TutorialConditionKind.UseTechnique, 1f, techniqueId);
        public static TutorialCondition DashTimes(int n) => new TutorialCondition(TutorialConditionKind.DashTimes, n, "");
        public static TutorialCondition PerfectGuard(int n) => new TutorialCondition(TutorialConditionKind.PerfectGuard, n, "");
        public static TutorialCondition SubstituteTimes(int n) => new TutorialCondition(TutorialConditionKind.SubstituteTimes, n, "");
        public static TutorialCondition PerfectDodge(int n) => new TutorialCondition(TutorialConditionKind.PerfectDodge, n, "");
    }

    public sealed class TutorialStep
    {
        public const int MaxInstructionChars = 60;

        public string Instruction { get; }
        public TutorialCondition Condition { get; }
        /// <summary>Retour affiché quand l'étape est réussie.</summary>
        public string Praise { get; }
        /// <summary>Le mannequin d'entraînement attaque le joueur pendant cette étape (garde, garde parfaite).</summary>
        public bool DummyAttacks { get; }

        public TutorialStep(string instruction, TutorialCondition condition, string praise, bool dummyAttacks = false)
        {
            Instruction = instruction;
            Condition = condition;
            Praise = praise;
            DummyAttacks = dummyAttacks;
        }
    }

    /// <summary>Tutoriel guidé contre un mannequin d'entraînement (sans barre de vie), étape par étape.</summary>
    public sealed class TutorialNode : StoryNode
    {
        public override StoryNodeKind Kind => StoryNodeKind.Tutorial;
        public string Title { get; }
        public string ArenaId { get; }
        public IReadOnlyList<TutorialStep> Steps { get; }

        public TutorialNode(string id, string title, string arenaId, IReadOnlyList<TutorialStep> steps) : base(id)
        {
            Title = title;
            ArenaId = arenaId;
            Steps = steps;
        }
    }

    /// <summary>
    /// Récompense : XP et, éventuellement, une compétence débloquée et une technique offerte.
    /// Pour les compétences du héros qui donnent une technique équipable, l'id de technique est celui de la compétence.
    /// Chaîne vide = pas de compétence / pas de technique.
    /// </summary>
    public sealed class RewardNode : StoryNode
    {
        public override StoryNodeKind Kind => StoryNodeKind.Reward;
        public string Title { get; }
        public string Text { get; }
        public int Xp { get; }
        public string UnlockedSkillId { get; }
        public string GrantedTechniqueId { get; }

        public RewardNode(string id, string title, string text, int xp, string unlockedSkillId, string grantedTechniqueId)
            : base(id)
        {
            Title = title;
            Text = text;
            Xp = xp;
            UnlockedSkillId = unlockedSkillId ?? "";
            GrantedTechniqueId = grantedTechniqueId ?? "";
        }

        public bool HasSkill => UnlockedSkillId.Length > 0;
        public bool HasTechnique => GrantedTechniqueId.Length > 0;
    }

    public sealed class ChapterEndNode : StoryNode
    {
        public override StoryNodeKind Kind => StoryNodeKind.ChapterEnd;
        public string Title { get; }
        /// <summary>Texte de conclusion (narration), 2 lignes de 60 caractères au plus.</summary>
        public string Epilogue { get; }
        /// <summary>Chapitre suivant ; chaîne vide s'il n'y en a pas.</summary>
        public string NextChapterId { get; }

        public ChapterEndNode(string id, string title, string epilogue, string nextChapterId) : base(id)
        {
            Title = title;
            Epilogue = epilogue;
            NextChapterId = nextChapterId ?? "";
        }
    }
}
