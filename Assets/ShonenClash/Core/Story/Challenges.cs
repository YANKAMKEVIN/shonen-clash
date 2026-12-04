using System;
using System.Collections.Generic;
using ShonenClash.Core.Progression;

namespace ShonenClash.Core.Story
{
    /// <summary>Type d'épreuve (en plus de la victoire, toujours exigée).</summary>
    public enum ChallengeKind
    {
        /// <summary>Gagner sans jamais garder (aucun coup bloqué, jamais en garde).</summary>
        NoGuard,
        /// <summary>Gagner avec au moins le rang de combat donné.</summary>
        MinGrade,
        /// <summary>Gagner en moins de N secondes de combat.</summary>
        MaxSeconds,
        /// <summary>Réussir pendant le combat une condition de tutoriel (gardes parfaites, substitutions, combo…).</summary>
        Feat,
    }

    /// <summary>Épreuve d'après-histoire : rejouer un combat d'un chapitre avec une contrainte, contre XP et/ou titre.</summary>
    public sealed class ChallengeDef
    {
        public string Id { get; }
        public string ChapterId { get; }
        /// <summary>Combat d'histoire rejoué (id de <see cref="BattleNode"/>).</summary>
        public string BattleId { get; }
        public string Title { get; }
        /// <summary>Consigne affichée (60 caractères maximum).</summary>
        public string Description { get; }
        public ChallengeKind Kind { get; }
        public ComboGrade Grade { get; }
        public float Seconds { get; }
        /// <summary>Condition des épreuves <see cref="ChallengeKind.Feat"/> (comptée par <see cref="TutorialEvaluator"/>).</summary>
        public TutorialCondition Feat { get; }
        public int RewardXp { get; }
        /// <summary>Titre débloqué (vide = aucun).</summary>
        public string RewardTitle { get; }

        internal ChallengeDef(string id, string chapterId, string battleId, string title, string description, ChallengeKind kind,
            int rewardXp, string rewardTitle = "", ComboGrade grade = ComboGrade.D, float seconds = 0f, TutorialCondition feat = null)
        {
            Id = id; ChapterId = chapterId; BattleId = battleId; Title = title; Description = description; Kind = kind;
            RewardXp = rewardXp; RewardTitle = rewardTitle ?? ""; Grade = grade; Seconds = seconds; Feat = feat;
        }
    }

    /// <summary>
    /// Épreuves après l'histoire (une fois le final terminé, <see cref="StoryCatalog.NextChapter"/> ne propose plus rien).
    /// Textes, combats, seuils et récompenses : premier jet à valider par Kevin.
    /// </summary>
    public static class ChallengeCatalog
    {
        static readonly ChallengeDef[] _all =
        {
            new ChallengeDef("ep_prologue_mur", ChapterIds.Prologue, "prologue_boss", "Sans bouclier",
                "Bats le Gardien du Noyau sans jamais garder.", ChallengeKind.NoGuard, 300),
            new ChallengeDef("ep_prologue_eclair", ChapterIds.Prologue, "prologue_c1", "Plus vif que l'écho",
                "Bats l'Écho de Kevin en moins de 30 secondes.", ChallengeKind.MaxSeconds, 250, seconds: 30f),
            new ChallengeDef("ep_arc1_abbesse", ChapterIds.Arc1Ambre, "arc1_boss", "L'invaincue",
                "Bats Maîtresse Odaï avec le rang S.", ChallengeKind.MinGrade, 500, "Rival de l'Abbesse", grade: ComboGrade.S),
            new ChallengeDef("ep_arc1_rythme", ChapterIds.Arc1Ambre, "arc1_c3", "Le rythme du Souffle",
                "Bats Sora avec 3 gardes parfaites.", ChallengeKind.Feat, 350, feat: TutorialCondition.PerfectGuard(3)),
            new ChallengeDef("ep_arc2_silhouettes", ChapterIds.Arc2Lanternes, "arc2_boss", "Silhouettes d'encre",
                "Bats Tessa en te substituant 2 fois.", ChallengeKind.Feat, 450, feat: TutorialCondition.SubstituteTimes(2)),
            new ChallengeDef("ep_arc2_papier", ChapterIds.Arc2Lanternes, "arc2_c5", "Sans mur de papier",
                "Bats Mio sans jamais garder.", ChallengeKind.NoGuard, 400),
            new ChallengeDef("ep_arc3_battement", ChapterIds.Arc3Cloches, "arc3_boss", "Entre deux battements",
                "Bats Dame Liora en moins de 45 secondes.", ChallengeKind.MaxSeconds, 550, "Pas du sonneur", seconds: 45f),
            new ChallengeDef("ep_arc3_accord", ChapterIds.Arc3Cloches, "arc3_c4", "Accord parfait",
                "Bats Ren avec le rang S.", ChallengeKind.MinGrade, 450, grade: ComboGrade.S),
            new ChallengeDef("ep_arc4_maree", ChapterIds.Arc4Marees, "arc4_boss", "Contre la marée",
                "Bats Brakka sans jamais garder.", ChallengeKind.NoGuard, 600, "Capitaine des courants"),
            new ChallengeDef("ep_arc4_harpon", ChapterIds.Arc4Marees, "arc4_c5", "Six nœuds",
                "Bats Ilan avec un combo de 6 coups.", ChallengeKind.Feat, 450, feat: TutorialCondition.LandCombo(6)),
            new ChallengeDef("ep_final_ombre", ChapterIds.Final, "final_boss", "Lumière du Noyau",
                "Bats l'Ombre du Noyau avec au moins le rang A.", ChallengeKind.MinGrade, 800, "Gardien du Noyau",
                grade: ComboGrade.A),
            new ChallengeDef("ep_final_trio", ChapterIds.Final, "final_c3", "Dernier duel",
                "Bats Ren en moins de 30 secondes.", ChallengeKind.MaxSeconds, 600, seconds: 30f),
        };

        public static IReadOnlyList<ChallengeDef> All => _all;

        public static ChallengeDef Get(string id)
        {
            foreach (var c in _all) if (c.Id == id) return c;
            return null;
        }

        public static IReadOnlyList<ChallengeDef> ForChapter(string chapterId)
        {
            var list = new List<ChallengeDef>();
            foreach (var c in _all) if (c.ChapterId == chapterId) list.Add(c);
            return list;
        }

        /// <summary>Les épreuves s'ouvrent une fois l'histoire terminée.</summary>
        public static bool IsUnlocked(PlayerProfile profile) => profile != null && profile.Story.Completed;
    }

    /// <summary>
    /// Suit une épreuve pendant le combat : appeler <see cref="Observe"/> après chaque tick (événements du tick, vue du
    /// héros), puis <see cref="Succeeded"/> avec le résultat du combat.
    /// </summary>
    public sealed class ChallengeTracker
    {
        readonly int _hero;
        readonly TutorialEvaluator _feat;

        public ChallengeDef Challenge { get; }
        /// <summary>Contrainte déjà violée (garde utilisée pour <see cref="ChallengeKind.NoGuard"/>) : l'épreuve est ratée.</summary>
        public bool Broken { get; private set; }
        /// <summary>Exploit réalisé (épreuves <see cref="ChallengeKind.Feat"/>), pour l'afficher pendant le combat.</summary>
        public bool FeatDone => _feat != null && _feat.Completed;
        /// <summary>Progression lisible de l'exploit (« 2/3 »), vide pour les autres épreuves.</summary>
        public string ProgressLabel => _feat == null ? "" : FeatDone ? "OK" : _feat.ProgressLabel;

        public ChallengeTracker(ChallengeDef challenge, int heroIndex = 0)
        {
            Challenge = challenge ?? throw new ArgumentNullException(nameof(challenge));
            _hero = heroIndex;
            if (challenge.Kind == ChallengeKind.Feat && challenge.Feat != null)
                _feat = new TutorialEvaluator(new[] { new TutorialStep(challenge.Description, challenge.Feat, "") }, heroIndex, 0f);
        }

        public void Observe(IReadOnlyList<MatchEvent> events, in FighterView hero, float dt)
        {
            _feat?.Tick(events, hero, dt);
            if (Challenge.Kind != ChallengeKind.NoGuard || Broken) return;
            if (hero.State == FighterState.Guard) { Broken = true; return; }
            if (events == null) return;
            for (int i = 0; i < events.Count; i++)
            {
                MatchEvent e = events[i];
                if (e.Target == _hero && (e.Type == MatchEventType.Blocked || e.Type == MatchEventType.PerfectGuard
                                          || e.Type == MatchEventType.GuardBroken))
                {
                    Broken = true;
                    return;
                }
            }
        }

        /// <summary>Épreuve réussie ? <paramref name="fightSeconds"/> : durée du combat (intro exclue).</summary>
        public bool Succeeded(BattleResult result, float fightSeconds)
        {
            if (!result.Won || Broken) return false;
            switch (Challenge.Kind)
            {
                case ChallengeKind.MinGrade: return result.Grade >= Challenge.Grade;
                case ChallengeKind.MaxSeconds: return fightSeconds <= Challenge.Seconds + 1e-3f;
                case ChallengeKind.Feat: return FeatDone;
                default: return true;
            }
        }
    }
}
