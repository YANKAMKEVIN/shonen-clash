using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 1 Dragon Ball (arène <c>terres_ki</c>) : cinq combats, trois dialogues, boss Vegeta en deux phases.
    /// Les « soldats » sont des modèles <c>goku</c>/<c>vegeta</c> sous un autre nom d'affichage.
    /// Script lisible : <c>docs/story/arc1-dragonball.md</c> (mêmes ids). Aucune réplique n'est tirée des œuvres.
    /// </summary>
    static class Arc1DragonBallContent
    {
        public const string ChapterId = "arc1_dragonball";
        const string Arena = "terres_ki";
        const DialogueSide R = DialogueSide.Right;

        public static Chapter Build()
        {
            var nodes = new List<StoryNode>
            {
                // 1. Arrivée dans les Terres du ki
                new DialogueNode("arc1_d1", new[]
                {
                    Narration("La fissure te recrache dans un désert de roche dorée."),
                    Kevin(DialogueEmotion.Surprise, "L'air vibre… Le Noyau réagit à chaque souffle."),
                    Line(StorySpeakers.Soldier, "Soldat de la fissure", DialogueEmotion.Anger, R, "Intrus ! Cette zone est fermée sur ordre du Prince."),
                    Kevin(DialogueEmotion.Determination, "Je ne cherche pas la bagarre. Enfin… pas encore."),
                }),

                // 2-3. Deux soldats
                Battle("arc1_c1", "goku", "Soldat de la fissure", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Les soldats foncent tout droit : esquive de côté.",
                    "Maintiens ATK pour un coup lourd qui brise la garde."),
                Battle("arc1_c2", "vegeta", "Garde de la fissure", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Celui-ci garde souvent : casse sa garde au coup lourd.",
                    "Un Tir de Noyau (T1) l'oblige à bouger."),

                // 4. Goku met Kevin à l'épreuve
                Battle("arc1_c3", "goku", "Goku", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Goku est rapide : n'attaque pas à l'aveugle.",
                    "Garde, attends sa fin de combo, puis riposte."),

                // 5. Première leçon : la téléportation
                new DialogueNode("arc1_d2", new[]
                {
                    Line(StorySpeakers.Goku, "Goku", DialogueEmotion.Joy, R, "Haha ! Tu encaisses bien. Tu t'appelles comment ?"),
                    Kevin(DialogueEmotion.Neutral, "Kevin Hoshino. Pour le reste… je cherche encore."),
                    Line(StorySpeakers.Goku, "Goku", DialogueEmotion.Surprise, R, "Ton énergie change de couleur quand tu frappes."),
                    Kevin(DialogueEmotion.Neutral, "C'est le Noyau. Il traduit tout ce qu'il touche."),
                    Line(StorySpeakers.Goku, "Goku", DialogueEmotion.Joy, R, "Génial ! Alors apprends ça : le ki, ça se déplace."),
                    Line(StorySpeakers.Goku, "Goku", DialogueEmotion.Determination, R, "Fixe ta cible. Ne cours pas : sois déjà là."),
                    Kevin(DialogueEmotion.Surprise, "Se déplacer sans bouger… Le Noyau a compris !"),
                }),
                new RewardNode("arc1_r1", "Téléportation du ki",
                    "Kevin sait désormais surgir dans le dos de sa cible.",
                    xp: 250, unlockedSkillId: "ki_teleport", grantedTechniqueId: "ki_teleport"),
                new TutorialNode("arc1_t1", "Surgir et parer", Arena, new[]
                {
                    new TutorialStep("Lance ta Téléportation pour apparaître dans son dos.",
                        TutorialCondition.UseTechnique("ki_teleport"), "Il ne t'a pas vu venir !"),
                    new TutorialStep("Garde parfaite : tape GARDE juste avant l'impact.",
                        TutorialCondition.PerfectGuard(1), "Pile au bon instant. Le ki est une affaire de rythme.",
                        dummyAttacks: true),
                }),

                // 6-7. Épreuves avant le Prince
                Battle("arc1_c4", "vegeta", "Capitaine de la fissure", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Il charge ses coups : téléporte-toi dans son dos.",
                    "Après une garde parfaite, il est grand ouvert."),
                Battle("arc1_c5", "goku", "Goku", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Goku ne retient plus ses coups : lis son rythme.",
                    "Mélange téléportation et garde parfaite."),

                // 8. Deuxième leçon : l'aura, et l'arrivée de Vegeta
                new DialogueNode("arc1_d3", new[]
                {
                    Line(StorySpeakers.Goku, "Goku", DialogueEmotion.Joy, R, "Dernière leçon : l'aura. Elle protège autant qu'elle frappe."),
                    Kevin(DialogueEmotion.Determination, "Comme ça ? Je laisse le Noyau déborder…"),
                    Narration("Une aura dorée, striée de violet, enveloppe Kevin."),
                    Line(StorySpeakers.Goku, "Goku", DialogueEmotion.Surprise, R, "Waouh. Même lui va la sentir d'ici."),
                    Line(StorySpeakers.Vegeta, "Vegeta", DialogueEmotion.Anger, R, "Je l'ai sentie. Qui gonfle son aura sur mon terrain ?"),
                    Kevin(DialogueEmotion.Determination, "Kevin Hoshino. J'apprends."),
                    Line(StorySpeakers.Vegeta, "Vegeta", DialogueEmotion.Anger, R, "Alors apprends à perdre. Je ne retiens aucun coup."),
                }),
                new RewardNode("arc1_r2", "Aura de ki",
                    "L'aura renforce la garde de Kevin et nourrit sa jauge d'énergie.",
                    xp: 300, unlockedSkillId: "ki_aura", grantedTechniqueId: ""),

                // 9. Boss
                AsBoss(
                    Battle("arc1_boss", "vegeta", "Vegeta", AiLevel.Normal, Arena,
                        new BattleRules { TimerSeconds = 120f },
                        "Vegeta écrase la garde : garde parfaite ou esquive.",
                        "Téléporte-toi derrière lui après chacun de ses combos."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Sphère écarlate",
                    signatureDescription: "Vegeta lève la main : une sphère rouge enfle au-dessus de lui " +
                        "pendant 0,8 s, son aura vire au rouge, puis elle part en ligne droite. " +
                        "Se téléporter dans son dos, esquiver de côté, ou garde parfaite.",
                    telegraphSeconds: 0.8f,
                    banner: "Vegeta libère toute sa puissance !",
                    signatureSlot: 0,
                    phase2Hints: new[]
                    {
                        "Aura rouge ? Une sphère arrive : esquive de côté !",
                        "Après la sphère, il est vide : téléporte-toi et frappe.",
                    }),

                // 10. Fin de chapitre
                new ChapterEndNode("arc1_end", "Arc 1 terminé",
                    "Vegeta recule, le souffle court : « Reviens plus fort. »\nDerrière Kevin, la fissure s'ouvre sur une forêt verte.",
                    "arc2_naruto"),
            };

            return new Chapter(ChapterId, "Arc 1 : les Terres du ki", StoryUniverse.DragonBall, Arena, 12,
                "Dans un monde de ki, Kevin apprend la téléportation et l'aura, puis défie Vegeta.", nodes);
        }
    }
}
