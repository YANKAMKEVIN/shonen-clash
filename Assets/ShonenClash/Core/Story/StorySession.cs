using System;
using System.Collections.Generic;
using ShonenClash.Core.Progression;

namespace ShonenClash.Core.Story
{
    /// <summary>État d'un chapitre sur la carte des chapitres.</summary>
    public enum ChapterState { Locked, InProgress, Completed }

    /// <summary>Ligne de la carte des chapitres : état, progression des combats et des nœuds.</summary>
    public readonly struct ChapterStatus
    {
        public Chapter Chapter { get; }
        public ChapterState State { get; }
        public int BattlesCleared { get; }
        public int BattleCount { get; }
        /// <summary>Index du prochain nœud (chapitre en cours), sinon 0 ou le nombre de nœuds.</summary>
        public int NodeIndex { get; }
        public int NodeCount => Chapter?.Nodes.Count ?? 0;

        public ChapterStatus(Chapter chapter, ChapterState state, int battlesCleared, int battleCount, int nodeIndex)
        {
            Chapter = chapter;
            State = state;
            BattlesCleared = battlesCleared;
            BattleCount = battleCount;
            NodeIndex = nodeIndex;
        }
    }

    /// <summary>Photo du niveau du héros, pour animer la barre d'XP avant / après un gain.</summary>
    public readonly struct LevelSnapshot
    {
        public int Level { get; }
        /// <summary>XP dans le niveau courant (peut dépasser <see cref="XpToNext"/> sous le plafond du chapitre).</summary>
        public int XpInLevel { get; }
        public int XpToNext { get; }
        public bool Capped { get; }
        public int TotalXp { get; }
        public int SkillPoints { get; }

        public LevelSnapshot(int level, int xpInLevel, int xpToNext, bool capped, int totalXp, int skillPoints)
        {
            Level = level;
            XpInLevel = xpInLevel;
            XpToNext = xpToNext;
            Capped = capped;
            TotalXp = totalXp;
            SkillPoints = skillPoints;
        }

        /// <summary>Remplissage de la barre (0 à 1) ; pleine au plafond ou au niveau maximal.</summary>
        public float Ratio => XpToNext <= 0 ? 1f : Math.Min(1f, Math.Max(0f, XpInLevel / (float)XpToNext));

        public static LevelSnapshot Of(PlayerProfile profile) =>
            new LevelSnapshot(profile.Level, profile.CurrentXp, profile.XpToNextLevel, profile.IsLevelCapped,
                profile.TotalXp, profile.SkillPointsAvailable);
    }

    /// <summary>Ce qu'un nœud de récompense a donné.</summary>
    public sealed class RewardOutcome
    {
        public RewardNode Node;
        public LevelSnapshot Before;
        public LevelSnapshot After;
        public LevelUpResult LevelUp;
        /// <summary>Compétence offerte (vide si aucune ou déjà acquise).</summary>
        public string GrantedSkillId = "";
        /// <summary>Technique équipée par la récompense et son emplacement (-1 si aucune).</summary>
        public string EquippedTechniqueId = "";
        public int EquippedSlot = -1;
    }

    /// <summary>Résultat d'un combat d'histoire enregistré.</summary>
    public sealed class BattleOutcome
    {
        public BattleNode Node;
        public bool Won;
        public BattleReport Report;
        public LevelSnapshot Before;
        public LevelSnapshot After;
    }

    /// <summary>Passage de fin de chapitre.</summary>
    public sealed class ChapterEndOutcome
    {
        public ChapterEndNode Node;
        /// <summary>Niveaux libérés par le nouveau plafond (XP conservée sous l'ancien).</summary>
        public LevelUpResult Released;
        public LevelSnapshot Before;
        public LevelSnapshot After;
        /// <summary>Chapitre suivant s'il est déjà écrit, sinon null (« suite à venir » ou fin de l'histoire).</summary>
        public Chapter NextChapter;
        public string NextChapterId = "";
        public bool StoryFinished;
    }

    /// <summary>
    /// Configuration d'un combat ou d'un tutoriel d'histoire, prête à recopier dans <c>GameSession</c> (côté Unity).
    /// </summary>
    public sealed class StoryBattleSetup
    {
        /// <summary>Id de roster utilisé comme modèle du mannequin d'entraînement (écho du héros).</summary>
        public const string TutorialDummyCharacterId = Roster.Kevin;
        public const string TutorialDummyName = "Mannequin d'entraînement";
        /// <summary>Chrono d'un tutoriel : pas de limite réelle (le pont garde les deux combattants en vie).</summary>
        public const float TutorialRoundSeconds = 999f;

        public string ChapterId = "";
        public string NodeId = "";
        public bool IsTutorial;
        public bool IsBoss;
        public BattleNode Battle;
        public TutorialNode Tutorial;

        public string HeroId = Roster.Kevin;
        public string OpponentId = "";
        public string OpponentName = "";
        public AiLevel AiLevel = AiLevel.Normal;
        public string ArenaId = "noyau";
        public int RoundsToWin = 1;
        public float RoundSeconds = 90f;
        public float OpponentHpFactor = 1f;
        public float OpponentDamageFactor = 1f;
        /// <summary>Difficulté à appliquer à ce combat : l'option du joueur, ou Facile s'il l'a acceptée pour ce combat.</summary>
        public StoryDifficulty Difficulty = StoryDifficulty.Normal;
        /// <summary>PV max du héros plafonnés à cette valeur ; 0 = pas de plafond.</summary>
        public float HeroHpCap;
        public bool HeroHpCapped => HeroHpCap > 0f;
        /// <summary>Techniques des 3 emplacements (null = vide), ids de <see cref="HeroTechniques"/>.</summary>
        public string[] HeroTechniqueIds = new string[HeroTechniques.SlotCount];
        /// <summary>Bonus de l'arbre (PV, énergie, dégâts) à appliquer au héros.</summary>
        public StatModifiers HeroModifiers = StatModifiers.Identity;
    }

    /// <summary>
    /// Logique du mode histoire, sans Unity : position du joueur (chapitre, nœud) lue dans le profil, passage d'un
    /// nœud au suivant, récompenses, enregistrement des combats, carte des chapitres, préparation des combats.
    /// Le profil est modifié en place ; la sauvegarde reste à la charge de l'appelant (après chaque nœud).
    /// </summary>
    public sealed class StorySession
    {
        public StorySession(PlayerProfile profile)
        {
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        public PlayerProfile Profile { get; }

        public string CurrentChapterId => Profile.Story.CurrentChapter;
        /// <summary>Chapitre en cours, ou null s'il n'est pas encore écrit (voir <see cref="IsWaitingForContent"/>).</summary>
        public Chapter CurrentChapter => StoryCatalog.GetChapter(CurrentChapterId);
        public int CurrentNodeIndex => Profile.Story.NextNodeIndex;
        /// <summary>Nœud à jouer, ou null (histoire terminée, chapitre pas encore écrit).</summary>
        public StoryNode CurrentNode => StoryCatalog.GetNode(CurrentChapterId, CurrentNodeIndex);
        public bool IsStoryFinished => Profile.Story.Completed;
        /// <summary>Vrai quand le chapitre courant n'existe pas encore dans le catalogue (« suite à venir »).</summary>
        public bool IsWaitingForContent => !IsStoryFinished && CurrentChapter == null;
        public bool CanContinue => CurrentNode != null;

        // ---------- Nœuds ----------

        /// <summary>Fin d'un dialogue : passe au nœud suivant. Faux si le nœud courant n'est pas un dialogue.</summary>
        public bool CompleteDialogue() => AdvanceIf(StoryNodeKind.Dialogue);

        /// <summary>Fin d'un tutoriel réussi : passe au nœud suivant. Faux si le nœud courant n'est pas un tutoriel.</summary>
        public bool CompleteTutorial() => AdvanceIf(StoryNodeKind.Tutorial);

        bool AdvanceIf(StoryNodeKind kind)
        {
            StoryNode node = CurrentNode;
            if (node == null || node.Kind != kind) return false;
            Profile.Story.AdvanceNode();
            return true;
        }

        /// <summary>
        /// Applique le nœud de récompense courant (XP, compétence offerte, technique équipée) et passe au suivant.
        /// Null si le nœud courant n'est pas une récompense.
        /// </summary>
        public RewardOutcome ClaimReward()
        {
            if (!(CurrentNode is RewardNode node)) return null;
            var outcome = new RewardOutcome { Node = node, Before = LevelSnapshot.Of(Profile) };
            outcome.LevelUp = Profile.GrantXp(node.Xp);

            if (node.HasSkill && StoryRewards.GrantSkill(Profile, node.UnlockedSkillId))
                outcome.GrantedSkillId = node.UnlockedSkillId;

            string technique = node.HasTechnique ? node.GrantedTechniqueId
                : outcome.GrantedSkillId.Length > 0 && IsTechniqueSkill(outcome.GrantedSkillId) ? outcome.GrantedSkillId : "";
            if (technique.Length > 0)
            {
                int slot = StoryRewards.EnsureEquipped(Profile, technique, forceSlot: node.HasTechnique);
                if (slot >= 0)
                {
                    outcome.EquippedTechniqueId = technique;
                    outcome.EquippedSlot = slot;
                }
            }

            outcome.After = LevelSnapshot.Of(Profile);
            Profile.Story.AdvanceNode();
            return outcome;
        }

        static bool IsTechniqueSkill(string skillId)
        {
            SkillNode skill = SkillTree.Get(skillId);
            return skill != null && skill.IsTechnique;
        }

        /// <summary>
        /// Enregistre le combat courant (stats, XP, meilleur rang) ; une victoire fait passer au nœud suivant, une défaite
        /// laisse le joueur sur le même combat (« Réessayer »). Null si le nœud courant n'est pas un combat.
        /// </summary>
        public BattleOutcome ResolveBattle(BattleResult result)
        {
            if (!(CurrentNode is BattleNode node)) return null;
            if (_defeatNodeId != node.Id) { _defeatNodeId = node.Id; ConsecutiveDefeats = 0; EasyForCurrentFight = false; }
            if (result.Won) { ConsecutiveDefeats = 0; EasyForCurrentFight = false; }
            else ConsecutiveDefeats++;
            var outcome = new BattleOutcome { Node = node, Won = result.Won, Before = LevelSnapshot.Of(Profile) };
            outcome.Report = Profile.RecordBattle(node.Id, result);
            outcome.After = LevelSnapshot.Of(Profile);
            if (result.Won) Profile.Story.AdvanceNode();
            return outcome;
        }

        /// <summary>
        /// Nœud de fin de chapitre : passe au chapitre suivant (libère l'XP conservée), ou marque l'histoire terminée
        /// s'il n'y a pas de suite. Null si le nœud courant n'est pas une fin de chapitre.
        /// </summary>
        public ChapterEndOutcome CompleteChapter()
        {
            if (!(CurrentNode is ChapterEndNode node)) return null;
            var outcome = new ChapterEndOutcome { Node = node, Before = LevelSnapshot.Of(Profile) };
            // L'ordre des chapitres fait foi (ChapterIds) ; NextChapterId du nœud sert à l'affichage.
            if (ChapterIds.Next(CurrentChapterId) == null)
            {
                Profile.Story.Completed = true;
                Profile.Story.AdvanceNode();
                outcome.StoryFinished = true;
            }
            else
            {
                outcome.Released = Profile.AdvanceChapter();
                outcome.NextChapterId = Profile.Story.CurrentChapter;
                outcome.NextChapter = StoryCatalog.GetChapter(outcome.NextChapterId);
            }
            outcome.After = LevelSnapshot.Of(Profile);
            return outcome;
        }

        // ---------- Combats ----------

        string _defeatNodeId;

        /// <summary>Défaites d'affilée sur le combat courant (remis à zéro par une victoire ou un autre combat ; non sauvegardé).</summary>
        public int ConsecutiveDefeats { get; private set; }
        /// <summary>Le joueur a accepté « Facile pour ce combat » (jusqu'à la victoire).</summary>
        public bool EasyForCurrentFight { get; private set; }

        /// <summary>Difficulté effective du combat courant.</summary>
        public StoryDifficulty EffectiveDifficulty =>
            EasyForCurrentFight && CurrentNode is BattleNode b && b.Id == _defeatNodeId ? StoryDifficulty.Easy : Profile.Options.StoryDifficulty;

        /// <summary>Proposer « Facile pour ce combat » maintenant (après une défaite, avant « Réessayer ») ?</summary>
        public bool ShouldOfferEasyFight =>
            CurrentNode is BattleNode b && b.Id == _defeatNodeId
            && ShonenClash.Core.Modes.StoryDifficultyRules.ShouldOfferEasy(ConsecutiveDefeats, EffectiveDifficulty);

        /// <summary>Le joueur accepte : le combat courant se rejoue en Facile (l'option globale ne change pas).</summary>
        public bool AcceptEasyFight()
        {
            if (!(CurrentNode is BattleNode b) || b.Id != _defeatNodeId) return false;
            EasyForCurrentFight = true;
            return true;
        }

        /// <summary>Configuration du combat ou du tutoriel courant ; null pour un autre type de nœud.</summary>
        public StoryBattleSetup PrepareBattle()
        {
            StoryNode node = CurrentNode;
            Chapter chapter = CurrentChapter;
            if (node == null || chapter == null) return null;

            var setup = new StoryBattleSetup
            {
                ChapterId = chapter.Id,
                NodeId = node.Id,
                HeroTechniqueIds = StoryLoadout.For(Profile, node),
                HeroModifiers = Profile.ComputeModifiers(),
            };

            if (node is BattleNode battle)
            {
                setup.Battle = battle;
                setup.IsBoss = battle.IsBoss;
                setup.OpponentId = battle.OpponentId;
                setup.OpponentName = battle.OpponentName;
                setup.AiLevel = battle.AiLevel;
                setup.ArenaId = string.IsNullOrEmpty(battle.ArenaId) ? chapter.ArenaId : battle.ArenaId;
                setup.RoundsToWin = Math.Max(1, battle.Rules.Rounds);
                setup.RoundSeconds = battle.Rules.TimerSeconds;
                setup.OpponentHpFactor = battle.Rules.OpponentHpFactor;
                setup.OpponentDamageFactor = battle.Rules.OpponentDamageFactor;
                setup.HeroHpCap = battle.Rules.HeroHpCap;
                setup.Difficulty = EffectiveDifficulty;
                return setup;
            }

            if (node is TutorialNode tutorial)
            {
                setup.IsTutorial = true;
                setup.Tutorial = tutorial;
                setup.OpponentId = StoryBattleSetup.TutorialDummyCharacterId;
                setup.OpponentName = StoryBattleSetup.TutorialDummyName;
                setup.AiLevel = AiLevel.Easy;
                setup.ArenaId = string.IsNullOrEmpty(tutorial.ArenaId) ? chapter.ArenaId : tutorial.ArenaId;
                setup.RoundsToWin = 1;
                setup.RoundSeconds = StoryBattleSetup.TutorialRoundSeconds;
                setup.OpponentDamageFactor = 0.5f;
                return setup;
            }

            return null;
        }

        // ---------- Carte des chapitres ----------

        public ChapterStatus GetStatus(Chapter chapter)
        {
            if (chapter == null) return default;
            int battles = 0, cleared = 0;
            for (int i = 0; i < chapter.Nodes.Count; i++)
            {
                if (chapter.Nodes[i].Kind != StoryNodeKind.Battle) continue;
                battles++;
                if (Profile.Story.IsCleared(chapter.Nodes[i].Id)) cleared++;
            }

            int chapterIndex = ChapterIds.IndexOf(chapter.Id);
            int currentIndex = ChapterIds.IndexOf(CurrentChapterId);
            ChapterState state;
            int nodeIndex;
            if (IsStoryFinished || chapterIndex < currentIndex)
            {
                state = ChapterState.Completed;
                nodeIndex = chapter.Nodes.Count;
            }
            else if (chapterIndex == currentIndex)
            {
                state = ChapterState.InProgress;
                nodeIndex = Math.Min(CurrentNodeIndex, chapter.Nodes.Count);
            }
            else
            {
                state = ChapterState.Locked;
                nodeIndex = 0;
            }
            return new ChapterStatus(chapter, state, cleared, battles, nodeIndex);
        }

        /// <summary>Tous les chapitres écrits, dans l'ordre, avec leur état.</summary>
        public List<ChapterStatus> GetAllStatuses()
        {
            var list = new List<ChapterStatus>();
            foreach (Chapter chapter in StoryCatalog.Chapters) list.Add(GetStatus(chapter));
            return list;
        }

        /// <summary>Libellé court d'un nœud pour le bouton « Continuer » (« Combat : Sora »…).</summary>
        public static string Describe(StoryNode node)
        {
            switch (node)
            {
                case null: return "";
                case DialogueNode _: return "Scène";
                case BattleNode b: return (b.IsBoss ? "Boss : " : "Combat : ") + b.OpponentName;
                case TutorialNode t: return "Tutoriel : " + t.Title;
                case RewardNode r: return "Récompense : " + r.Title;
                case ChapterEndNode _: return "Fin du chapitre";
                default: return node.Id;
            }
        }
    }

    /// <summary>Règles des cadeaux de l'histoire (compétences offertes, techniques équipées).</summary>
    public static class StoryRewards
    {
        /// <summary>
        /// Offre une compétence sans condition d'arc, de prérequis ni de points (don de l'histoire, voir
        /// <see cref="PlayerProfile.GrantSkill"/>). Renvoie faux si inconnue ou déjà acquise.
        /// </summary>
        public static bool GrantSkill(PlayerProfile profile, string skillId)
        {
            if (profile == null || !SkillTree.TryGet(skillId, out _) || profile.IsSkillUnlocked(skillId)) return false;
            return profile.GrantSkill(skillId);
        }

        /// <summary>
        /// Garantit qu'une technique débloquée est équipée et renvoie son emplacement (-1 si impossible).
        /// Emplacement libre et ouvert d'abord ; sinon, avec <paramref name="forceSlot"/>, remplace le dernier
        /// emplacement ouvert (T2 avant l'arc 2) pour que la technique offerte soit tout de suite jouable.
        /// </summary>
        public static int EnsureEquipped(PlayerProfile profile, string techniqueId, bool forceSlot)
        {
            if (profile == null || !profile.IsSkillUnlocked(techniqueId)) return -1;
            for (int slot = 0; slot < PlayerProfile.SlotCount; slot++)
                if (profile.GetEquippedTechnique(slot) == techniqueId) return slot;

            int lastOpen = -1;
            for (int slot = 0; slot < PlayerProfile.SlotCount; slot++)
            {
                if (!profile.IsSlotUnlocked(slot)) continue;
                lastOpen = slot;
                if (string.IsNullOrEmpty(profile.GetEquippedTechnique(slot)))
                    return profile.EquipTechnique(slot, techniqueId) == EquipResult.Ok ? slot : -1;
            }
            if (!forceSlot || lastOpen < 0) return -1;
            return profile.EquipTechnique(lastOpen, techniqueId) == EquipResult.Ok ? lastOpen : -1;
        }
    }

    /// <summary>Techniques du héros pour un nœud d'histoire.</summary>
    public static class StoryLoadout
    {
        /// <summary>
        /// Les 3 emplacements du profil. Pour un tutoriel, chaque technique exigée par une étape <c>UseTechnique</c> est
        /// ajoutée si elle manque (emplacement libre et ouvert, sinon le dernier ouvert) : le tutoriel reste faisable
        /// quel que soit l'équipement choisi. Le profil n'est pas modifié.
        /// </summary>
        public static string[] For(PlayerProfile profile, StoryNode node)
        {
            var ids = new string[PlayerProfile.SlotCount];
            if (profile == null) return ids;
            for (int i = 0; i < ids.Length; i++) ids[i] = profile.GetEquippedTechnique(i);
            if (!(node is TutorialNode tutorial)) return ids;

            var required = new List<string>();
            foreach (TutorialStep step in tutorial.Steps)
            {
                string id = step.Condition.Kind == TutorialConditionKind.UseTechnique ? step.Condition.TechniqueId : "";
                if (!string.IsNullOrEmpty(id) && !required.Contains(id)) required.Add(id);
            }

            foreach (string id in required)
            {
                if (Array.IndexOf(ids, id) >= 0) continue;
                int target = -1;
                for (int slot = 0; slot < ids.Length; slot++)
                {
                    if (!profile.IsSlotUnlocked(slot)) continue;
                    if (string.IsNullOrEmpty(ids[slot])) { target = slot; break; }
                }
                if (target < 0)
                {
                    for (int slot = ids.Length - 1; slot >= 0; slot--)
                    {
                        if (profile.IsSlotUnlocked(slot) && !required.Contains(ids[slot])) { target = slot; break; }
                    }
                }
                if (target >= 0) ids[target] = id;
            }
            return ids;
        }
    }
}
