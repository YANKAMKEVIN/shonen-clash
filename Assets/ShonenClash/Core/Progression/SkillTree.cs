using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Progression
{
    /// <summary>Branche de l'arbre de compétences (GDD 2.2 : ki, ninjutsu, zanpakutō, haki).</summary>
    public enum SkillBranch { Noyau, Ki, Ninjutsu, Zanpakuto, Haki, Forme, Stats }

    /// <summary>Résultat d'une demande de déblocage (ou d'une évaluation de déblocage).</summary>
    public enum SkillUnlockStatus
    {
        /// <summary>Débloquée par l'appel (ou, pour une évaluation, déblocable maintenant).</summary>
        Ok,
        UnknownSkill,
        AlreadyUnlocked,
        /// <summary>L'arc de déblocage n'est pas encore atteint dans l'histoire.</summary>
        ArcNotReached,
        PrerequisiteMissing,
        NotEnoughPoints,
    }

    /// <summary>
    /// Multiplicateurs de stats issus de l'arbre. Le noyau de combat les applique aux réglages du héros :
    /// PV max × HpMultiplier, énergie max × EnergyMultiplier, dégâts infligés × DamageMultiplier.
    /// </summary>
    public readonly struct StatModifiers
    {
        public float HpMultiplier { get; }
        public float EnergyMultiplier { get; }
        public float DamageMultiplier { get; }

        public StatModifiers(float hp, float energy, float damage)
        {
            HpMultiplier = hp;
            EnergyMultiplier = energy;
            DamageMultiplier = damage;
        }

        /// <summary>Aucun bonus : tous les multiplicateurs valent 1.</summary>
        public static StatModifiers Identity => new StatModifiers(1f, 1f, 1f);
    }

    /// <summary>Une compétence de l'arbre. Données immuables après construction.</summary>
    public sealed class SkillNode
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public SkillBranch Branch { get; }
        /// <summary>Chapitre à partir duquel la compétence peut être débloquée (arc de déblocage).</summary>
        public string UnlockChapter { get; }
        public IReadOnlyList<string> Prerequisites { get; }
        /// <summary>Coût en points de compétence.</summary>
        public int Cost { get; }
        /// <summary>Vrai si la compétence peut être équipée dans un emplacement de technique.</summary>
        public bool IsTechnique { get; }
        /// <summary>Bonus de stats en pourcentage (0 pour les compétences qui ne sont pas des stats).</summary>
        public int HpPercent { get; }
        public int EnergyPercent { get; }
        public int DamagePercent { get; }

        public SkillNode(string id, string name, string description, SkillBranch branch, string unlockChapter,
            string[] prerequisites, int cost, bool isTechnique, int hpPercent = 0, int energyPercent = 0, int damagePercent = 0)
        {
            Id = id;
            Name = name;
            Description = description;
            Branch = branch;
            UnlockChapter = unlockChapter;
            Prerequisites = prerequisites ?? new string[0];
            Cost = cost;
            IsTechnique = isTechnique;
            HpPercent = hpPercent;
            EnergyPercent = energyPercent;
            DamagePercent = damagePercent;
        }
    }

    /// <summary>
    /// Arbre de compétences du héros (GDD 5.2) : contenu, points gagnés par niveau, règles de déblocage.
    /// Les compétences se déverrouillent au passage d'arc ; les niveaux ne donnent que des points.
    /// </summary>
    public static class SkillTree
    {
        /// <summary>Identifiant de la technique de départ, toujours débloquée (coût 0).</summary>
        public const string StartingSkillId = "noyau_tir";

        static readonly SkillNode[] Nodes;
        static readonly Dictionary<string, SkillNode> ById;

        static SkillTree()
        {
            string[] none = new string[0];
            Nodes = new[]
            {
                // Prologue : bases du Noyau.
                new SkillNode("noyau_tir", "Tir de Noyau", "Projectile d'énergie violette. Ta technique de départ.",
                    SkillBranch.Noyau, ChapterIds.Prologue, none, 0, true),
                new SkillNode("noyau_frappe", "Frappe du Noyau", "Coup puissant chargé d'énergie, qui brise la garde adverse.",
                    SkillBranch.Noyau, ChapterIds.Prologue, none, 1, true),
                new SkillNode("esquive", "Esquive", "Un pas de côté rapide pour éviter une attaque au dernier moment.",
                    SkillBranch.Noyau, ChapterIds.Prologue, none, 1, false),

                // Arc 1 : ki.
                new SkillNode("ki_teleport", "Téléportation ki", "Disparais dans un éclair et réapparais derrière ton adversaire.",
                    SkillBranch.Ki, ChapterIds.Arc1Dragonball, new[] { "esquive" }, 2, true),
                new SkillNode("ki_aura", "Aura de ki", "Concentre ton ki : dégâts et vitesse augmentés pendant un court instant.",
                    SkillBranch.Ki, ChapterIds.Arc1Dragonball, new[] { "noyau_tir" }, 2, true),

                // Arc 2 : ninjutsu.
                new SkillNode("ninja_clones", "Clones de l'ombre", "Crée des clones qui attaquent en même temps que toi.",
                    SkillBranch.Ninjutsu, ChapterIds.Arc2Naruto, new[] { "noyau_frappe" }, 2, true),
                new SkillNode("ninja_substitution", "Substitution améliorée", "Remplace-toi par une bûche en pleine attaque, puis contre-attaque.",
                    SkillBranch.Ninjutsu, ChapterIds.Arc2Naruto, new[] { "esquive" }, 2, false),

                // Arc 3 : zanpakutō.
                new SkillNode("zanpakuto_liberee", "Lame libérée", "Libère ta lame : une forme temporaire plus rapide et plus dévastatrice.",
                    SkillBranch.Zanpakuto, ChapterIds.Arc3Bleach, new[] { "noyau_frappe" }, 3, true),

                // Arc 4 : haki et fruit du démon.
                new SkillNode("haki_garde", "Haki de garde", "Ta garde parfaite devient plus généreuse et repousse l'adversaire.",
                    SkillBranch.Haki, ChapterIds.Arc4Onepiece, new[] { "esquive" }, 3, false),
                new SkillNode("fruit_capacite", "Capacité du fruit", "Une capacité unique, née d'un fruit du démon, qui déforme le combat.",
                    SkillBranch.Haki, ChapterIds.Arc4Onepiece, new[] { "haki_garde" }, 3, true),

                // Final : forme finale.
                new SkillNode("noyau_forme_finale", "Forme finale du Noyau", "Le Noyau s'éveille pleinement : passif puissant et ultime étendu.",
                    SkillBranch.Forme, ChapterIds.Final, new[] { "ki_aura", "ninja_clones", "zanpakuto_liberee", "haki_garde" }, 4, false),

                // Stats (3 paliers chacune, chaque palier exige le précédent).
                new SkillNode("pv_plus_1", "Vitalité I", "PV maximum +8 %.", SkillBranch.Stats, ChapterIds.Prologue, none, 1, false, hpPercent: 8),
                new SkillNode("pv_plus_2", "Vitalité II", "PV maximum +8 %.", SkillBranch.Stats, ChapterIds.Arc2Naruto, new[] { "pv_plus_1" }, 1, false, hpPercent: 8),
                new SkillNode("pv_plus_3", "Vitalité III", "PV maximum +10 %.", SkillBranch.Stats, ChapterIds.Arc4Onepiece, new[] { "pv_plus_2" }, 2, false, hpPercent: 10),

                new SkillNode("energie_plus_1", "Réserve d'énergie I", "Énergie maximum +10 %.", SkillBranch.Stats, ChapterIds.Prologue, none, 1, false, energyPercent: 10),
                new SkillNode("energie_plus_2", "Réserve d'énergie II", "Énergie maximum +10 %.", SkillBranch.Stats, ChapterIds.Arc1Dragonball, new[] { "energie_plus_1" }, 1, false, energyPercent: 10),
                new SkillNode("energie_plus_3", "Réserve d'énergie III", "Énergie maximum +15 %.", SkillBranch.Stats, ChapterIds.Arc3Bleach, new[] { "energie_plus_2" }, 2, false, energyPercent: 15),

                new SkillNode("degats_plus_1", "Puissance I", "Dégâts infligés +5 %.", SkillBranch.Stats, ChapterIds.Arc1Dragonball, none, 1, false, damagePercent: 5),
                new SkillNode("degats_plus_2", "Puissance II", "Dégâts infligés +5 %.", SkillBranch.Stats, ChapterIds.Arc3Bleach, new[] { "degats_plus_1" }, 1, false, damagePercent: 5),
                new SkillNode("degats_plus_3", "Puissance III", "Dégâts infligés +8 %.", SkillBranch.Stats, ChapterIds.Final, new[] { "degats_plus_2" }, 2, false, damagePercent: 8),
            };

            ById = new Dictionary<string, SkillNode>(StringComparer.Ordinal);
            foreach (SkillNode node in Nodes) ById[node.Id] = node;
        }

        /// <summary>Toutes les compétences, dans l'ordre de l'histoire.</summary>
        public static IReadOnlyList<SkillNode> All => Nodes;

        public static bool TryGet(string id, out SkillNode node)
        {
            if (id == null) { node = null; return false; }
            return ById.TryGetValue(id, out node);
        }

        /// <summary>La compétence, ou null si l'identifiant est inconnu.</summary>
        public static SkillNode Get(string id) => TryGet(id, out SkillNode node) ? node : null;

        /// <summary>Points de compétence cumulés au niveau donné : 1 point par niveau gagné (le niveau 1 n'en donne pas).</summary>
        public static int PointsForLevel(int level)
        {
            if (level < 1) return 0;
            if (level > XpCurve.MaxLevel) level = XpCurve.MaxLevel;
            return level - 1;
        }

        /// <summary>Somme des coûts de toutes les compétences de l'arbre.</summary>
        public static int TotalCost
        {
            get
            {
                int sum = 0;
                foreach (SkillNode node in Nodes) sum += node.Cost;
                return sum;
            }
        }

        /// <summary>Coût total des compétences données (les identifiants inconnus comptent pour 0).</summary>
        public static int CostOf(IEnumerable<string> skillIds)
        {
            int sum = 0;
            if (skillIds == null) return 0;
            foreach (string id in skillIds)
                if (TryGet(id, out SkillNode node)) sum += node.Cost;
            return sum;
        }

        /// <summary>Vrai si l'arc de déblocage de la compétence est atteint dans l'histoire du profil.</summary>
        public static bool IsArcReached(PlayerProfile profile, SkillNode node)
        {
            return ChapterIds.IndexOf(profile.Story.CurrentChapter) >= ChapterIds.IndexOf(node.UnlockChapter);
        }

        /// <summary>Tous les prérequis de la compétence sont-ils débloqués ?</summary>
        public static bool ArePrerequisitesMet(PlayerProfile profile, SkillNode node)
        {
            foreach (string prerequisite in node.Prerequisites)
                if (!profile.IsSkillUnlocked(prerequisite)) return false;
            return true;
        }

        /// <summary>Dit si la compétence est déblocable maintenant, sans rien modifier.</summary>
        public static SkillUnlockStatus Evaluate(PlayerProfile profile, string skillId)
        {
            if (!TryGet(skillId, out SkillNode node)) return SkillUnlockStatus.UnknownSkill;
            if (profile.IsSkillUnlocked(skillId)) return SkillUnlockStatus.AlreadyUnlocked;
            if (!IsArcReached(profile, node)) return SkillUnlockStatus.ArcNotReached;
            if (!ArePrerequisitesMet(profile, node)) return SkillUnlockStatus.PrerequisiteMissing;
            if (profile.SkillPointsAvailable < node.Cost) return SkillUnlockStatus.NotEnoughPoints;
            return SkillUnlockStatus.Ok;
        }

        /// <summary>
        /// Compétences « disponibles maintenant » : arc atteint et prérequis remplis, pas encore débloquées.
        /// Elles ne sont pas forcément abordables (voir <see cref="GetPurchasable"/>).
        /// </summary>
        public static List<SkillNode> GetAvailable(PlayerProfile profile)
        {
            var list = new List<SkillNode>();
            foreach (SkillNode node in Nodes)
            {
                if (profile.IsSkillUnlocked(node.Id)) continue;
                if (!IsArcReached(profile, node)) continue;
                if (!ArePrerequisitesMet(profile, node)) continue;
                list.Add(node);
            }
            return list;
        }

        /// <summary>Compétences disponibles que le profil a les points de compétence pour acheter tout de suite.</summary>
        public static List<SkillNode> GetPurchasable(PlayerProfile profile)
        {
            var list = GetAvailable(profile);
            list.RemoveAll(node => node.Cost > profile.SkillPointsAvailable);
            return list;
        }

        /// <summary>Multiplicateurs de stats cumulés des compétences données.</summary>
        public static StatModifiers ComputeModifiers(IEnumerable<string> unlockedSkillIds)
        {
            int hp = 0, energy = 0, damage = 0;
            if (unlockedSkillIds != null)
            {
                foreach (string id in unlockedSkillIds)
                {
                    if (!TryGet(id, out SkillNode node)) continue;
                    hp += node.HpPercent;
                    energy += node.EnergyPercent;
                    damage += node.DamagePercent;
                }
            }
            return new StatModifiers(1f + hp / 100f, 1f + energy / 100f, 1f + damage / 100f);
        }
    }
}
