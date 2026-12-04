using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 4, l'Archipel des Marées (arène <c>archipel_marees</c>) : cinq combats, trois dialogues, boss Brakka
    /// Grand-Ancre en deux phases. Les écumeurs sont des modèles <c>brakka</c>/<c>ilan</c> sous un autre nom d'affichage.
    /// Apprentissages : <c>maree_garde</c> (leçon d'Ilan) puis <c>maree_courant</c> (prêt de Brakka).
    /// Script lisible : <c>docs/story/arc4-archipel-marees.md</c> (mêmes ids).
    /// </summary>
    static class Arc4MareesContent
    {
        public const string ChapterId = "arc4_marees";
        const string Arena = "archipel_marees";
        const DialogueSide R = DialogueSide.Right;

        public static Chapter Build()
        {
            var nodes = new List<StoryNode>
            {
                // 1. Arrivée sur le pont : première fois que Kevin se bat pour d'autres
                new DialogueNode("arc4_d1", new[]
                {
                    Narration("Des îles dans le ciel, reliées par des courants.\nUn pont de navire tangue sous tes pieds."),
                    Kevin(DialogueEmotion.Surprise, "Du bois, du vent… et le Noyau qui vire au corail."),
                    Line(StorySpeakers.Soldier, "Écumeur des courants", DialogueEmotion.Anger, R, "Ce navire est à nous ! Saute, ou bats-toi !"),
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Neutral, R, "Tu tombes bien. Ces types veulent le Vent-Libre."),
                    Kevin(DialogueEmotion.Determination, "Alors on le tient ensemble. Je me bats avec vous."),
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Joy, R, "Reste hors de mon harpon, et on s'entendra."),
                }),

                // 2-4. Les assaillants, puis Ilan
                Battle("arc4_c1", "brakka", "Écumeur des courants", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Il charge tête baissée : esquive de côté, puis frappe.",
                    "Maintiens ATK pour un coup lourd qui brise sa garde."),
                Battle("arc4_c2", "ilan", "Harponneuse des courants", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Son harpon perce la garde : esquive.",
                    "Après sa ruée, elle est ouverte : combo."),
                Battle("arc4_c3", "ilan", "Ilan", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Ilan est précise : lis son rythme avant de frapper.",
                    "Sa dérive de marée se voit venir : recule ou garde."),

                // 5. Première leçon : la garde de marée
                new DialogueNode("arc4_d2", new[]
                {
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Neutral, R, "Ta garde est belle. Elle ne sent pas les coups venir."),
                    Kevin(DialogueEmotion.Surprise, "Les sentir avant de les voir ?"),
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Determination, R, "Tout coup pousse un courant devant lui. Lis-le."),
                    Kevin(DialogueEmotion.Determination, "Comme étendre le Noyau au-delà de ma peau."),
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Neutral, R, "Voilà. Ne ferme plus les yeux : écoute le pont."),
                }),
                new RewardNode("arc4_r1", "Garde de marée",
                    "Ta garde parfaite devient généreuse : elle sent le coup avant qu'il parte.",
                    xp: 450, unlockedSkillId: "maree_garde", grantedTechniqueId: ""),
                new TutorialNode("arc4_t1", "Garde de marée", Arena, new[]
                {
                    new TutorialStep("Réussis 2 gardes parfaites : GARDE juste avant l'impact.",
                        TutorialCondition.PerfectGuard(2), "Tu sens le coup avant qu'il parte. C'est la Marée.",
                        dummyAttacks: true),
                }),

                // 6-7. Épreuves de l'équipage
                Battle("arc4_c4", "ilan", "Seconde des écumeurs", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Elle presse la garde : garde parfaite, puis contre.",
                    "Un Tir de Noyau (T1) l'oblige à rompre son élan."),
                Battle("arc4_c5", "ilan", "Ilan", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Ilan ne retient plus son harpon : lis son rythme.",
                    "Garde parfaite sur sa ruée, puis enchaîne."),

                // 8. Deuxième leçon : le Grand courant, puis l'épreuve de Brakka
                new DialogueNode("arc4_d3", new[]
                {
                    Line(StorySpeakers.Brakka, "Brakka", DialogueEmotion.Joy, R, "C'est toi qui tiens mon pont ? Moi, c'est Brakka !"),
                    Kevin(DialogueEmotion.Neutral, "Kevin Hoshino. Merci de m'avoir laissé monter."),
                    Line(StorySpeakers.Brakka, "Brakka", DialogueEmotion.Joy, R, "Attrape ma chaîne ! Sens comme le courant la tire."),
                    Narration("Le Noyau goûte le courant, puis le pousse à sa façon."),
                    Kevin(DialogueEmotion.Surprise, "Mon bras part comme une vague. C'est génial !"),
                    Line(StorySpeakers.Brakka, "Brakka", DialogueEmotion.Determination, R, "Maintenant dis-moi : qu'est-ce que tu protèges, ici ?"),
                    Kevin(DialogueEmotion.Determination, "L'équipage. Ce pont. Ceux qui m'ont accueilli."),
                    Line(StorySpeakers.Brakka, "Brakka", DialogueEmotion.Determination, R, "Alors montre-le-moi, poing contre ancre."),
                }),
                new RewardNode("arc4_r2", "Grand courant",
                    "Le Noyau traduit la Marée : un bras d'énergie qui s'étire et projette au sol.",
                    xp: 500, unlockedSkillId: "maree_courant", grantedTechniqueId: "maree_courant"),

                // 9. Boss : Hard, mais dégâts atténués
                AsBoss(
                    Battle("arc4_boss", "brakka", "Brakka", AiLevel.Hard, Arena,
                        new BattleRules { TimerSeconds = 120f, OpponentDamageFactor = 0.85f },
                        "Brakka est lourd : garde parfaite ou esquive de côté.",
                        "Ton Grand courant le surprend : lance-le de loin."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Grand moulinet",
                    signatureDescription: "Brakka fait tourner son ancre au bout de la chaîne pendant 0,8 s (signe visible), " +
                        "puis elle s'abat en zone autour de lui. Reculer hors de la zone, ou garde parfaite ; il est ouvert après.",
                    telegraphSeconds: 0.8f,
                    banner: "Brakka fait tournoyer son ancre : écarte-toi !",
                    signatureSlot: 1,
                    phase2Hints: new[]
                    {
                        "Sa chaîne siffle ? L'ancre va s'abattre : recule !",
                        "Après le moulinet, il ramène sa chaîne : frappe.",
                    }),

                // 10. Fin de chapitre
                new ChapterEndNode("arc4_end", "Arc 4 terminé",
                    "Brakka rit, l'ancre sur l'épaule : « Tu es des nôtres. »\nAu-dessus du navire, les quatre fissures se rejoignent.",
                    "final"),
            };

            return new Chapter(ChapterId, "Arc 4 : l'Archipel des Marées", StoryUniverse.Marees, Arena, 36,
                "Pour la première fois, Kevin se bat pour un équipage : garde de marée, Grand courant, puis Brakka.", nodes);
        }
    }
}
