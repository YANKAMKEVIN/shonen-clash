using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Prologue (arène <c>noyau</c>) : éveil du Noyau, tutoriel guidé, deux échos, Gardien du Noyau.
    /// Script lisible : <c>docs/story/prologue.md</c> (mêmes ids).
    /// </summary>
    static class PrologueContent
    {
        public const string ChapterId = "prologue";
        const string Arena = "noyau";
        const DialogueSide L = DialogueSide.Left;
        const DialogueSide R = DialogueSide.Right;

        public static Chapter Build()
        {
            var nodes = new List<StoryNode>
            {
                // 1. Éveil
                new DialogueNode("prologue_d1", new[]
                {
                    Kevin(DialogueEmotion.Pain, "Ça brûle… Où suis-je ?"),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Tu es en moi. Ou bien je suis en toi."),
                    Kevin(DialogueEmotion.Surprise, "Cette lueur violette… elle sort de ma poitrine ?"),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Tu m'as avalé enfant. Je me réveille enfin."),
                    Kevin(DialogueEmotion.Determination, "Alors dis-moi ce que je dois faire."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Bouge. Garde. Frappe. Le reste viendra."),
                }),

                // 2. Tutoriel guidé
                new TutorialNode("prologue_t1", "Premiers pas", Arena, new[]
                {
                    new TutorialStep("Pousse le stick pour te déplacer.",
                        TutorialCondition.MoveFor(3f), "Bien. Tes jambes t'obéissent."),
                    new TutorialStep("Maintiens GARDE et bloque 2 coups du mannequin.",
                        TutorialCondition.GuardHits(2), "Encaissé. Tu tiens debout.", dummyAttacks: true),
                    new TutorialStep("Appuie 3 fois sur DASH pour te propulser.",
                        TutorialCondition.DashTimes(3), "Vif ! Le Noyau t'accompagne."),
                    new TutorialStep("Tape ATK en rythme : réussis un combo de 3 coups.",
                        TutorialCondition.LandCombo(3), "Trois coups, un seul souffle."),
                    new TutorialStep("Appuie sur T1 pour lancer le Tir de Noyau.",
                        TutorialCondition.UseTechnique("noyau_tir"), "Ta première étincelle. Garde-la."),
                }),

                // 3. Échauffement 1 : le double du héros
                Battle("prologue_c1", "kevin", "Écho de Kevin", AiLevel.Easy, Arena,
                    new BattleRules { TimerSeconds = 60f, HeroHpCap = 1000f, OpponentHpFactor = 0.6f, OpponentDamageFactor = 0.7f },
                    "Ton écho copie tes gestes : garde, puis riposte.",
                    "Un dash pour éviter ses coups, un combo pour punir."),

                // 4. Échauffement 2 : un fragment du Gardien
                Battle("prologue_c2", "gardien_noyau", "Écho du Gardien", AiLevel.Easy, Arena,
                    new BattleRules { TimerSeconds = 60f, HeroHpCap = 1000f, OpponentHpFactor = 0.5f, OpponentDamageFactor = 0.6f },
                    "Il frappe lentement mais fort : garde ou esquive.",
                    "Place un Tir de Noyau (T1) quand il recule."),

                // 5. Le Gardien se dresse
                new DialogueNode("prologue_d2", new[]
                {
                    Line(StorySpeakers.GardienNoyau, "Gardien du Noyau", DialogueEmotion.Anger, R, "Halte. Le Noyau n'appartient pas à un enfant."),
                    Kevin(DialogueEmotion.Anger, "Il est dans ma poitrine. Je ne l'ai pas volé !"),
                    Line(StorySpeakers.GardienNoyau, "Gardien du Noyau", DialogueEmotion.Determination, R, "Alors prouve que tu peux le porter."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Il garde la porte des fissures. Passe-le."),
                    Kevin(DialogueEmotion.Determination, "Compris. On y va, Noyau."),
                }),

                // 6. Boss
                AsBoss(
                    Battle("prologue_boss", "gardien_noyau", "Gardien du Noyau", AiLevel.Normal, Arena,
                        new BattleRules { TimerSeconds = 120f },
                        "Ses combos sont lents : garde, puis contre-attaque.",
                        "Un Tir de Noyau (T1) à distance fait toujours mouche."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Onde du Noyau",
                    signatureDescription: "Le Gardien frappe le sol : un anneau violet grossit autour de lui, " +
                        "après 0,7 s de lueur au sol. Se dasher à travers l'anneau, ou garde parfaite.",
                    telegraphSeconds: 0.7f,
                    banner: "Le Gardien libère le Noyau !",
                    phase2Hints: new[]
                    {
                        "Le sol s'illumine ? Une onde arrive : DASH !",
                        "Après l'onde, il est ouvert : fonce et combo.",
                    }),

                // 7. Récompense
                new RewardNode("prologue_r1", "Tir de Noyau confirmé",
                    "Le Noyau fixe en toi son premier geste : l'étincelle devient une technique.",
                    xp: 150, unlockedSkillId: "noyau_tir", grantedTechniqueId: "noyau_tir"),

                // 8. Fin de chapitre
                new ChapterEndNode("prologue_end", "Prologue terminé",
                    "Le Gardien s'efface en poussière d'étoile. Derrière lui,\nune fissure s'ouvre sur un ciel doré, vibrant de ki.",
                    "arc1_dragonball"),
            };

            return new Chapter(ChapterId, "Prologue : l'éveil du Noyau", StoryUniverse.Original, Arena, 5,
                "Kevin se réveille avec un cœur d'étoile et doit convaincre son gardien.", nodes);
        }
    }
}
