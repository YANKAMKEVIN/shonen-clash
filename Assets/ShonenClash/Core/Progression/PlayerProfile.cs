using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Progression
{
    /// <summary>Résultat d'un gain d'XP : niveaux gagnés (plusieurs possibles d'un coup), points de compétence, plafond.</summary>
    public readonly struct LevelUpResult
    {
        public int XpGained { get; }
        public int OldLevel { get; }
        public int NewLevel { get; }
        /// <summary>Vrai si le plafond du chapitre empêche de monter plus haut (l'XP en trop est conservée).</summary>
        public bool CappedByChapter { get; }

        public LevelUpResult(int xpGained, int oldLevel, int newLevel, bool cappedByChapter)
        {
            XpGained = xpGained;
            OldLevel = oldLevel;
            NewLevel = newLevel;
            CappedByChapter = cappedByChapter;
        }

        public int LevelsGained => NewLevel - OldLevel;
        public bool LeveledUp => NewLevel > OldLevel;
        /// <summary>Points de compétence gagnés : 1 par niveau.</summary>
        public int SkillPointsGained => SkillTree.PointsForLevel(NewLevel) - SkillTree.PointsForLevel(OldLevel);
    }

    /// <summary>Résultat d'un combat enregistré dans le profil : XP, première victoire, nouveau record, montée de niveau.</summary>
    public readonly struct BattleReport
    {
        public bool Won { get; }
        public XpBreakdown Xp { get; }
        public bool FirstVictory { get; }
        public bool NewBestRank { get; }
        public LevelUpResult LevelUp { get; }

        public BattleReport(bool won, XpBreakdown xp, bool firstVictory, bool newBestRank, LevelUpResult levelUp)
        {
            Won = won;
            Xp = xp;
            FirstVictory = firstVictory;
            NewBestRank = newBestRank;
            LevelUp = levelUp;
        }
    }

    public enum EquipResult
    {
        Ok,
        InvalidSlot,
        SlotLocked,
        SkillNotUnlocked,
        /// <summary>La compétence existe mais n'est pas une technique (passif, stat).</summary>
        NotATechnique,
    }

    /// <summary>Difficulté du mode histoire (réglée dans les options). Valeurs ajoutées à la suite uniquement.</summary>
    public enum StoryDifficulty { Easy, Normal, Hard }

    /// <summary>
    /// Records des modes de jeu hors histoire : meilleur score Arcade par personnage, tournées terminées,
    /// meilleure série de Survie (victoires, puis dégâts infligés pour départager).
    /// </summary>
    public sealed class ModeRecords
    {
        readonly Dictionary<string, int> _arcadeBest = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Meilleur score Arcade par identifiant de personnage.</summary>
        public IReadOnlyDictionary<string, int> ArcadeBestScores => _arcadeBest;
        /// <summary>Nombre de tournées Arcade terminées (8 victoires).</summary>
        public int ArcadeClears { get; internal set; }

        /// <summary>Meilleure série de Survie : nombre de victoires.</summary>
        public int SurvivalBestWins { get; internal set; }
        /// <summary>Dégâts infligés pendant la meilleure série de Survie.</summary>
        public int SurvivalBestDamage { get; internal set; }
        /// <summary>Personnage de la meilleure série de Survie (null si aucune).</summary>
        public string SurvivalBestCharacter { get; internal set; }

        /// <summary>Meilleur score Arcade du personnage (0 si aucun).</summary>
        public int ArcadeBestFor(string characterId) =>
            characterId != null && _arcadeBest.TryGetValue(characterId, out int s) ? s : 0;

        /// <summary>
        /// Propose un score Arcade (<paramref name="cleared"/> : tournée terminée, compte dans <see cref="ArcadeClears"/>).
        /// Renvoie vrai si c'est un nouveau record pour ce personnage.
        /// </summary>
        public bool SubmitArcadeScore(string characterId, int score, bool cleared)
        {
            if (cleared) ArcadeClears++;
            if (string.IsNullOrEmpty(characterId) || score <= 0) return false;
            if (score <= ArcadeBestFor(characterId)) return false;
            _arcadeBest[characterId] = score;
            return true;
        }

        /// <summary>Propose une série de Survie. Renvoie vrai si elle bat le record (victoires, puis dégâts).</summary>
        public bool SubmitSurvival(string characterId, int wins, int damage)
        {
            if (wins < 0) wins = 0;
            if (damage < 0) damage = 0;
            if (wins == 0 && damage == 0) return false;
            if (wins < SurvivalBestWins || (wins == SurvivalBestWins && damage <= SurvivalBestDamage)) return false;
            SurvivalBestWins = wins;
            SurvivalBestDamage = damage;
            SurvivalBestCharacter = characterId;
            return true;
        }

        internal void SetArcadeBestRaw(string characterId, int score)
        {
            if (!string.IsNullOrEmpty(characterId) && score > 0) _arcadeBest[characterId] = score;
        }

        internal void Normalize()
        {
            if (ArcadeClears < 0) ArcadeClears = 0;
            if (SurvivalBestWins < 0) SurvivalBestWins = 0;
            if (SurvivalBestDamage < 0) SurvivalBestDamage = 0;
            var bad = new List<string>();
            foreach (KeyValuePair<string, int> pair in _arcadeBest) if (pair.Value <= 0) bad.Add(pair.Key);
            foreach (string id in bad) _arcadeBest.Remove(id);
        }
    }

    /// <summary>
    /// Profil du joueur : niveau et XP, compétences, techniques équipées, avancement de l'histoire, statistiques, options.
    /// C# pur et déterministe ; l'écriture et la lecture passent par <see cref="ProfileSerializer"/>.
    /// </summary>
    public sealed class PlayerProfile
    {
        /// <summary>Nombre d'emplacements de techniques (T1, T2, T3).</summary>
        public const int SlotCount = 3;
        /// <summary>Chapitre à partir duquel le 3e emplacement s'ouvre (sinon dès que « encre_doubles » est débloquée).</summary>
        public const string ThirdSlotChapter = ChapterIds.Arc2Lanternes;
        public const string ThirdSlotSkill = "encre_doubles";

        readonly List<string> _unlockedSkills = new List<string>();
        readonly HashSet<string> _grantedSkills = new HashSet<string>(StringComparer.Ordinal);
        readonly string[] _equipped = new string[SlotCount];

        public int Level { get; internal set; } = 1;
        public int TotalXp { get; internal set; }

        public StoryProgress Story { get; } = new StoryProgress();
        public PlayerStats Stats { get; } = new PlayerStats();
        public PlayerOptions Options { get; } = new PlayerOptions();
        /// <summary>Records des modes Arcade et Survie.</summary>
        public ModeRecords Modes { get; } = new ModeRecords();
        /// <summary>Statistiques de versus par personnage et par adversaire (profil v2).</summary>
        public VersusRecords Versus { get; } = new VersusRecords();
        /// <summary>Les 10 derniers combats (tous modes), le plus récent en tête.</summary>
        public RecentFights Recent { get; } = new RecentFights();

        readonly HashSet<string> _challenges = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> _titles = new List<string>();
        /// <summary>Épreuves d'après-histoire réussies (ids de <c>ChallengeCatalog</c>).</summary>
        public IReadOnlyCollection<string> CompletedChallenges => _challenges;
        /// <summary>Titres gagnés, dans l'ordre d'obtention.</summary>
        public IReadOnlyList<string> Titles => _titles;
        public bool IsChallengeCompleted(string id) => id != null && _challenges.Contains(id);

        /// <summary>
        /// Valide une épreuve réussie : la première fois seulement, donne son XP et son titre. Renvoie le gain de niveaux
        /// (0 XP si l'épreuve était déjà faite).
        /// </summary>
        public LevelUpResult CompleteChallenge(string id, int rewardXp, string rewardTitle)
        {
            if (string.IsNullOrEmpty(id) || !_challenges.Add(id)) return new LevelUpResult(0, Level, Level, PendingLevels > 0);
            if (!string.IsNullOrEmpty(rewardTitle) && !_titles.Contains(rewardTitle)) _titles.Add(rewardTitle);
            return GrantXp(rewardXp);
        }

        internal void SetChallengesRaw(IEnumerable<string> ids, IEnumerable<string> titles)
        {
            _challenges.Clear();
            foreach (string id in ids) if (!string.IsNullOrEmpty(id)) _challenges.Add(id);
            _titles.Clear();
            foreach (string t in titles) if (!string.IsNullOrEmpty(t) && !_titles.Contains(t)) _titles.Add(t);
        }

        /// <summary>Profil d'un nouveau joueur : niveau 1, « noyau_tir » débloquée et équipée en T1.</summary>
        public static PlayerProfile CreateNew()
        {
            var profile = new PlayerProfile();
            profile._unlockedSkills.Add(SkillTree.StartingSkillId);
            profile._equipped[0] = SkillTree.StartingSkillId;
            return profile;
        }

        // ---------- Niveau et XP ----------

        /// <summary>Plafond de niveau du chapitre courant.</summary>
        public int LevelCap => LevelCaps.ForChapter(Story.CurrentChapter);

        public bool IsLevelCapped => Level >= LevelCap;

        /// <summary>XP accumulée dans le niveau courant (peut dépasser <see cref="XpToNextLevel"/> si le plafond bloque).</summary>
        public int CurrentXp => TotalXp - XpCurve.TotalXpForLevel(Level);

        /// <summary>XP à gagner pour le niveau suivant (0 au niveau 40).</summary>
        public int XpToNextLevel => XpCurve.XpToNext(Level);

        /// <summary>XP conservée au-delà du plafond : elle fera monter de niveau au chapitre suivant.</summary>
        public int BankedXp => IsLevelCapped && Level < XpCurve.MaxLevel ? Math.Max(0, CurrentXp) : 0;

        /// <summary>Niveaux déjà payés en XP mais retenus par le plafond du chapitre.</summary>
        public int PendingLevels => XpCurve.LevelForTotalXp(TotalXp) - Level;

        /// <summary>Ajoute de l'XP. Peut faire monter de plusieurs niveaux d'un coup, jusqu'au plafond du chapitre.</summary>
        public LevelUpResult GrantXp(int xp)
        {
            int old = Level;
            if (xp > 0) TotalXp = (int)Math.Min((long)TotalXp + xp, MaxStoredXp);
            ApplyLevels();
            return new LevelUpResult(Math.Max(0, xp), old, Level, PendingLevels > 0);
        }

        /// <summary>Limite de sécurité de l'XP totale stockée, loin au-dessus de ce que le jeu peut donner.</summary>
        const int MaxStoredXp = 100000000;

        void ApplyLevels()
        {
            int reachable = XpCurve.LevelForTotalXp(TotalXp);
            int target = Math.Min(reachable, LevelCap);
            if (target > Level) Level = target;
        }

        // ---------- Histoire ----------

        /// <summary>Passe au chapitre suivant (index de nœud remis à 0) et libère l'XP conservée au-delà de l'ancien plafond.</summary>
        public LevelUpResult AdvanceChapter()
        {
            string next = ChapterIds.Next(Story.CurrentChapter);
            if (next == null) return new LevelUpResult(0, Level, Level, false);
            Story.CurrentChapter = next;
            Story.NextNodeIndex = 0;
            int old = Level;
            ApplyLevels();
            return new LevelUpResult(0, old, Level, PendingLevels > 0);
        }

        /// <summary>
        /// Enregistre un combat d'histoire : statistiques, meilleur rang, XP (bonus de première victoire du nœud) et niveaux.
        /// Un identifiant vide (combat hors histoire) donne l'XP sans bonus de première victoire ni rang enregistré.
        /// </summary>
        public BattleReport RecordBattle(string battleId, BattleResult result)
        {
            Stats.BattlesPlayed++;
            if (result.Won) Stats.BattlesWon++;
            if (result.MaxCombo > Stats.BestCombo) Stats.BestCombo = result.MaxCombo;

            bool first = result.Won && !string.IsNullOrEmpty(battleId) && !Story.IsCleared(battleId);
            XpBreakdown xp = XpRewards.Compute(result, first);
            bool newBest = result.Won && Story.RecordVictory(battleId, result.Grade);
            LevelUpResult levelUp = GrantXp(xp.Total);
            return new BattleReport(result.Won, xp, first, newBest, levelUp);
        }

        // ---------- Compétences ----------

        public IReadOnlyList<string> UnlockedSkills => _unlockedSkills;

        public bool IsSkillUnlocked(string skillId) => skillId != null && _unlockedSkills.Contains(skillId);

        /// <summary>Points de compétence gagnés depuis le niveau 1.</summary>
        public int SkillPointsEarned => SkillTree.PointsForLevel(Level);

        /// <summary>Points dépensés : coût des compétences achetées (les compétences offertes par l'histoire ne comptent pas).</summary>
        public int SkillPointsSpent
        {
            get
            {
                int sum = 0;
                foreach (string id in _unlockedSkills)
                    if (!_grantedSkills.Contains(id) && SkillTree.TryGet(id, out SkillNode node)) sum += node.Cost;
                return sum;
            }
        }

        public int SkillPointsAvailable => Math.Max(0, SkillPointsEarned - SkillPointsSpent);

        /// <summary>Compétences offertes par l'histoire (sans coût ni prérequis), sous-ensemble de <see cref="UnlockedSkills"/>.</summary>
        public IReadOnlyCollection<string> GrantedSkills => _grantedSkills;

        /// <summary>
        /// Débloque une compétence si l'arc est atteint, les prérequis remplis et les points suffisants.
        /// Une technique débloquée s'équipe d'elle-même dans le premier emplacement libre et ouvert.
        /// </summary>
        public SkillUnlockStatus TryUnlockSkill(string skillId)
        {
            SkillUnlockStatus status = SkillTree.Evaluate(this, skillId);
            if (status != SkillUnlockStatus.Ok) return status;
            _unlockedSkills.Add(skillId);
            AutoEquip(skillId);
            return SkillUnlockStatus.Ok;
        }

        /// <summary>
        /// Offre une compétence (récompense d'histoire) : sans coût, sans prérequis, sans condition d'arc, et elle ne
        /// consomme aucun point de compétence. Si elle avait déjà été achetée, ses points sont rendus.
        /// Renvoie faux si l'identifiant est inconnu ou si la compétence était déjà offerte.
        /// </summary>
        public bool GrantSkill(string skillId)
        {
            if (!SkillTree.TryGet(skillId, out SkillNode node)) return false;
            if (!_grantedSkills.Add(skillId)) return false;
            if (!_unlockedSkills.Contains(skillId)) _unlockedSkills.Add(skillId);
            AutoEquip(skillId);
            return true;
        }

        void AutoEquip(string skillId)
        {
            if (!SkillTree.Get(skillId).IsTechnique) return;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (string.IsNullOrEmpty(_equipped[slot]) && IsSlotUnlocked(slot) && !Array.Exists(_equipped, e => e == skillId))
                {
                    _equipped[slot] = skillId;
                    break;
                }
            }
        }

        /// <summary>Multiplicateurs de stats (PV, énergie, dégâts) que le noyau de combat applique au héros.</summary>
        public StatModifiers ComputeModifiers() => SkillTree.ComputeModifiers(_unlockedSkills);

        // ---------- Techniques équipées ----------

        /// <summary>Les 3 emplacements (T1, T2, T3) ; un emplacement vide vaut null.</summary>
        public IReadOnlyList<string> EquippedTechniques => _equipped;

        /// <summary>Technique de l'emplacement (0 à 2), ou null si vide ou hors bornes.</summary>
        public string GetEquippedTechnique(int slot) => slot >= 0 && slot < SlotCount ? _equipped[slot] : null;

        /// <summary>Les emplacements 0 et 1 sont ouverts d'emblée ; le 3e s'ouvre à l'arc ninjutsu ou avec les clones.</summary>
        public bool IsSlotUnlocked(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return false;
            if (slot < 2) return true;
            return ChapterIds.IndexOf(Story.CurrentChapter) >= ChapterIds.IndexOf(ThirdSlotChapter) || IsSkillUnlocked(ThirdSlotSkill);
        }

        /// <summary>
        /// Équipe une technique débloquée dans un emplacement ouvert. Si elle est déjà dans un autre emplacement,
        /// les deux emplacements échangent leur contenu.
        /// </summary>
        public EquipResult EquipTechnique(int slot, string skillId)
        {
            if (slot < 0 || slot >= SlotCount) return EquipResult.InvalidSlot;
            if (!IsSlotUnlocked(slot)) return EquipResult.SlotLocked;
            if (!IsSkillUnlocked(skillId)) return EquipResult.SkillNotUnlocked;
            if (!SkillTree.Get(skillId).IsTechnique) return EquipResult.NotATechnique;

            for (int other = 0; other < SlotCount; other++)
            {
                if (other != slot && string.Equals(_equipped[other], skillId, StringComparison.Ordinal))
                {
                    _equipped[other] = _equipped[slot];
                    break;
                }
            }
            _equipped[slot] = skillId;
            return EquipResult.Ok;
        }

        /// <summary>Vide un emplacement. Renvoie faux s'il était déjà vide ou hors bornes.</summary>
        public bool UnequipTechnique(int slot)
        {
            if (slot < 0 || slot >= SlotCount || string.IsNullOrEmpty(_equipped[slot])) return false;
            _equipped[slot] = null;
            return true;
        }

        // ---------- Cohérence ----------

        /// <summary>
        /// Remet le profil dans un état cohérent après une lecture : chapitre connu, XP et niveau alignés sur le plafond,
        /// compétences connues et sans doublon, techniques équipées valides, options bornées.
        /// </summary>
        public void Normalize()
        {
            if (!ChapterIds.IsKnown(Story.CurrentChapter)) Story.CurrentChapter = ChapterIds.Prologue;
            if (Story.NextNodeIndex < 0) Story.NextNodeIndex = 0;

            Level = Math.Min(Math.Max(Level, 1), XpCurve.MaxLevel);
            TotalXp = Math.Min(Math.Max(TotalXp, XpCurve.TotalXpForLevel(Level)), MaxStoredXp);
            Level = Math.Min(XpCurve.LevelForTotalXp(TotalXp), LevelCap);

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var cleaned = new List<string>();
            foreach (string id in _unlockedSkills)
                if (id != null && SkillTree.TryGet(id, out _) && seen.Add(id)) cleaned.Add(id);
            if (seen.Add(SkillTree.StartingSkillId)) cleaned.Insert(0, SkillTree.StartingSkillId);
            _unlockedSkills.Clear();
            _unlockedSkills.AddRange(cleaned);
            _grantedSkills.RemoveWhere(id => !seen.Contains(id));

            var equippedSeen = new HashSet<string>(StringComparer.Ordinal);
            for (int slot = 0; slot < SlotCount; slot++)
            {
                string id = _equipped[slot];
                bool valid = !string.IsNullOrEmpty(id)
                    && IsSlotUnlocked(slot)
                    && IsSkillUnlocked(id)
                    && SkillTree.Get(id).IsTechnique
                    && equippedSeen.Add(id);
                if (!valid) _equipped[slot] = null;
            }

            if (Stats.BattlesPlayed < 0) Stats.BattlesPlayed = 0;
            if (Stats.BattlesWon < 0) Stats.BattlesWon = 0;
            if (Stats.BestCombo < 0) Stats.BestCombo = 0;
            Modes.Normalize();
        }

        // ---------- Accès réservé à la désérialisation ----------

        internal void SetUnlockedSkillsRaw(IEnumerable<string> ids)
        {
            _unlockedSkills.Clear();
            _unlockedSkills.AddRange(ids);
        }

        internal void SetGrantedSkillsRaw(IEnumerable<string> ids)
        {
            _grantedSkills.Clear();
            foreach (string id in ids) _grantedSkills.Add(id);
        }

        internal void SetEquippedRaw(int slot, string skillId)
        {
            if (slot >= 0 && slot < SlotCount) _equipped[slot] = skillId;
        }
    }
}
