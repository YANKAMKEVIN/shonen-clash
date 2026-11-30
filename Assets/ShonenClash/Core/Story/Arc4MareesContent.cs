using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 4 One Piece (arène <c>archipel_marees</c>) : cinq combats, trois dialogues, boss Brakka en deux phases.
    /// Les « soldats » sont des modèles <c>brakka</c>/<c>ilan</c> sous un autre nom d'affichage (Normal) ; Ilan est l'épreuve.
    /// Apprentissages : <c>maree_garde</c> (leçon de Ilan) puis <c>maree_courant</c> (leçon de Brakka).
    /// Brakka est le seul boss d'arc en Difficile : ses dégâts sont atténués (×0,85) pour rester juste.
    /// Script lisible : <c>docs/story/arc4-onepiece.md</c> (mêmes ids). Aucune réplique n'est tirée des œuvres.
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
                    Narration("Une mer d'acier et d'écume. Un navire tangue sous tes pieds."),
                    Kevin(DialogueEmotion.Surprise, "Du bois, du vent… et le Noyau qui rougit."),
                    Line(StorySpeakers.Soldier, "Matelot de la fissure", DialogueEmotion.Anger, R, "Ce navire est à nous ! À l'eau, ou bats-toi !"),
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Neutral, R, "Tu tombes bien. Ces types veulent notre pont."),
                    Kevin(DialogueEmotion.Determination, "Alors on le tient ensemble. Je me bats avec vous."),
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Joy, R, "Ne gêne pas mon bras, et on s'entendra."),
                }),

                // 2-4. Les assaillants, puis Ilan
                Battle("arc4_c1", "brakka", "Matelot de la fissure", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Il charge tête baissée : esquive de côté, puis frappe.",
                    "Maintiens ATK pour un coup lourd qui brise sa garde."),
                Battle("arc4_c2", "ilan", "Sabreur de la fissure", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Ses coups de lame percent la garde : esquive.",
                    "Après sa ruée, il est ouvert : combo."),
                Battle("arc4_c3", "ilan", "Ilan", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Ilan est précis : lis son rythme avant de frapper.",
                    "Sa tornade de lames se voit venir : recule ou garde."),

                // 5. Première leçon : le haki de garde
                new DialogueNode("arc4_d2", new[]
                {
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Neutral, R, "Ta garde est belle. Elle ne sent pas les coups venir."),
                    Kevin(DialogueEmotion.Surprise, "Les sentir avant de les voir ?"),
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Determination, R, "C'est le haki. Étends ta garde au-delà de ton corps."),
                    Kevin(DialogueEmotion.Determination, "Comme étendre le Noyau au-delà de ma peau."),
                    Line(StorySpeakers.Ilan, "Ilan", DialogueEmotion.Neutral, R, "Voilà. Ne ferme plus les yeux : écoute le pont."),
                }),
                new RewardNode("arc4_r1", "Haki de garde",
                    "Ta garde parfaite devient généreuse : elle sent le coup avant qu'il parte.",
                    xp: 450, unlockedSkillId: "maree_garde", grantedTechniqueId: ""),
                new TutorialNode("arc4_t1", "Haki de garde", Arena, new[]
                {
                    new TutorialStep("Réussis 2 gardes parfaites : GARDE juste avant l'impact.",
                        TutorialCondition.PerfectGuard(2), "Tu sens le coup avant qu'il parte. C'est le haki.",
                        dummyAttacks: true),
                }),

                // 6-7. Épreuves de l'équipage
                Battle("arc4_c4", "ilan", "Maître d'armes de la fissure", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Il presse la garde : garde parfaite, puis contre-attaque.",
                    "Un Tir de Noyau (T1) l'oblige à rompre son élan."),
                Battle("arc4_c5", "ilan", "Ilan", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Ilan ne retient plus ses lames : lis son rythme.",
                    "Garde parfaite sur sa ruée, puis enchaîne."),

                // 8. Deuxième leçon : la capacité du fruit, puis l'épreuve de Brakka
                new DialogueNode("arc4_d3", new[]
                {
                    Line(StorySpeakers.Brakka, "Brakka", DialogueEmotion.Joy, R, "C'est toi qui tiens notre pont ? Moi, c'est Brakka !"),
                    Kevin(DialogueEmotion.Neutral, "Kevin Hoshino. Merci de m'avoir laissé monter."),
                    Line(StorySpeakers.Brakka, "Brakka", DialogueEmotion.Joy, R, "Je te prête un tour de mon fruit. Le Noyau fera le reste !"),
                    Narration("Le Noyau puise la lumière du fruit et la plie à sa façon."),
                    Kevin(DialogueEmotion.Surprise, "Mon bras s'allonge comme une onde. C'est génial !"),
                    Line(StorySpeakers.Brakka, "Brakka", DialogueEmotion.Determination, R, "Maintenant dis-moi : qu'est-ce que tu protèges, ici ?"),
                    Kevin(DialogueEmotion.Determination, "L'équipage. Ce pont. Ceux qui m'ont accueilli."),
                    Line(StorySpeakers.Brakka, "Brakka", DialogueEmotion.Determination, R, "Alors montre-le-moi, poing contre poing."),
                }),
                new RewardNode("arc4_r2", "Capacité du fruit",
                    "Le Noyau traduit le fruit : un bras d'énergie qui s'étire et projette au sol.",
                    xp: 500, unlockedSkillId: "maree_courant", grantedTechniqueId: "maree_courant"),

                // 9. Boss : Hard, mais dégâts atténués
                AsBoss(
                    Battle("arc4_boss", "brakka", "Brakka", AiLevel.Hard, Arena,
                        new BattleRules { TimerSeconds = 120f, OpponentDamageFactor = 0.85f },
                        "Brakka est lourd : garde parfaite ou esquive de côté.",
                        "Ta Capacité du fruit le surprend : lance-la de loin."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Poing géant",
                    signatureDescription: "Le bras de Brakka gonfle pendant 0,8 s (signe visible), puis le poing géant " +
                        "s'abat en zone autour de lui. Reculer hors de la zone, ou garde parfaite ; il est ouvert après.",
                    telegraphSeconds: 0.8f,
                    banner: "Brakka gonfle son bras : le poing géant arrive !",
                    signatureSlot: 1,
                    phase2Hints: new[]
                    {
                        "Son bras gonfle ? Un poing géant arrive : recule !",
                        "Après le poing, son bras est lent : fonce et frappe.",
                    }),

                // 10. Fin de chapitre
                new ChapterEndNode("arc4_end", "Arc 4 terminé",
                    "Brakka rit, le poing encore tendu : « Tu es des nôtres. »\nAu-dessus du navire, les quatre fissures se rejoignent.",
                    "final"),
            };

            return new Chapter(ChapterId, "Arc 4 : la mer et le navire", StoryUniverse.Marees, Arena, 36,
                "Pour la première fois, Kevin se bat pour un équipage : haki de garde, capacité du fruit, puis Brakka.", nodes);
        }
    }
}
