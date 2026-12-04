using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 3, la Cité des Cloches (arène <c>cite_cloches</c>) : quatre combats, trois dialogues, boss Dame Liora Vey en
    /// deux phases. Les sonneurs sont des modèles <c>ren</c>/<c>liora</c> sous un autre nom d'affichage.
    /// Apprentissage : <c>resonance_liberee</c> (leçon de Ren), plus l'esquive parfaite au tutoriel.
    /// Script lisible : <c>docs/story/arc3-cite-cloches.md</c> (mêmes ids).
    /// </summary>
    static class Arc3ClochesContent
    {
        public const string ChapterId = "arc3_cloches";
        const string Arena = "cite_cloches";
        const DialogueSide R = DialogueSide.Right;

        public static Chapter Build()
        {
            var nodes = new List<StoryNode>
            {
                // 1. Arrivée : duel d'accueil
                new DialogueNode("arc3_d1", new[]
                {
                    Narration("Une ville blanche, toute en hauteur.\nMille cloches, et aucune ne sonne."),
                    Kevin(DialogueEmotion.Neutral, "Le Noyau se calme ici. Tout est net, tout est bleu."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Ici, on parle peu. On écoute."),
                    Line(StorySpeakers.Soldier, "Sonneur de garde", DialogueEmotion.Anger, R, "Nul ne monte au beffroi sans un duel. En garde."),
                    Kevin(DialogueEmotion.Determination, "Je préférerais discuter. Mais d'accord, un duel."),
                }),

                // 2-3. Deux gardiens
                Battle("arc3_c1", "ren", "Sonneur de garde", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Il frappe en ligne droite : esquive de côté.",
                    "Un duel se gagne au rythme : garde, puis coupe."),
                Battle("arc3_c2", "liora", "Prêtresse du beffroi", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Elle garde ses distances : ferme l'écart au dash.",
                    "Ses éclats de verre se voient venir : esquive."),

                // 4. Ren, un duel pour apprendre à écouter
                Battle("arc3_c3", "ren", "Ren", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Ren est rapide : garde, puis riposte sec.",
                    "Son écho tranchant file droit : esquive-le de côté."),

                // 5. Leçon : entendre et accorder sa lame
                new DialogueNode("arc3_d2", new[]
                {
                    Line(StorySpeakers.Ren, "Ren", DialogueEmotion.Neutral, R, "Tu frappes juste. Mais rien ne résonne en toi."),
                    Kevin(DialogueEmotion.Neutral, "Je n'ai pas de lame. J'ai un Noyau."),
                    Line(StorySpeakers.Ren, "Ren", DialogueEmotion.Determination, R, "Tout ce qu'on porte a une note. Écoute la tienne."),
                    Narration("Kevin ferme les yeux. Une cloche, au loin, répond au violet."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Je ne suis pas une arme. Je suis ton cœur qui bat."),
                    Kevin(DialogueEmotion.Determination, "Alors je te donne un nom : Éclat."),
                    Line(StorySpeakers.Ren, "Ren", DialogueEmotion.Surprise, R, "Elle sonne juste. Moi, je cherche encore ma note."),
                }),
                new RewardNode("arc3_r1", "Lame accordée",
                    "Éclat prend forme : une onde de lame qui porte la voix du Noyau.",
                    xp: 1000, unlockedSkillId: "resonance_liberee", grantedTechniqueId: "resonance_liberee"),
                new TutorialNode("arc3_t1", "Accorder sa lame", Arena, new[]
                {
                    new TutorialStep("Accorde ta lame avec la touche de la technique.",
                        TutorialCondition.UseTechnique("resonance_liberee"), "Éclat chante. L'onde fend l'air comme une promesse."),
                    // Esquive parfaite, placée ici par Kevin : le pas des sonneurs, entre deux battements.
                    new TutorialStep("Esquive parfaite : DASH de côté juste avant l'impact.",
                        TutorialCondition.PerfectDodge(1), "Entre deux battements ! Il n'a tranché que ton ombre.",
                        dummyAttacks: true),
                }),

                // 6. L'épreuve de la lame accordée
                Battle("arc3_c4", "ren", "Ren", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Ren teste ta lame : mêle onde et garde parfaite.",
                    "Après son écho, il est ouvert : fonce et coupe."),

                // 7. Dame Liora juge la justesse de Kevin
                new DialogueNode("arc3_d3", new[]
                {
                    Line(StorySpeakers.Liora, "Dame Liora", DialogueEmotion.Neutral, R, "Tu as accordé ta lame. Sonne-t-elle vrai ?"),
                    Kevin(DialogueEmotion.Neutral, "Je ne sais pas. Je sais pourquoi je me bats."),
                    Line(StorySpeakers.Liora, "Dame Liora", DialogueEmotion.Neutral, R, "Alors fais-moi entendre ta justesse. Je ne juge que cela."),
                    Kevin(DialogueEmotion.Determination, "Pas de feinte. Je te montre."),
                    Narration("Mille éclats de verre se lèvent et tintent, pluie figée."),
                    Line(StorySpeakers.Liora, "Dame Liora", DialogueEmotion.Neutral, R, "Ils n'épargnent pas les cœurs qui sonnent faux."),
                }),

                // 8. Boss
                AsBoss(
                    Battle("arc3_boss", "liora", "Dame Liora", AiLevel.Normal, Arena,
                        new BattleRules { TimerSeconds = 120f },
                        "Liora garde ses distances : ferme l'écart au dash.",
                        "Ses éclats sont lents : esquive de côté, puis avance."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Cage de verre",
                    signatureDescription: "Dame Liora lève la main : les éclats se rassemblent en chantant pendant 0,8 s " +
                        "puis se referment en cage autour de Kevin. Fuir par la brèche lumineuse, " +
                        "ou garde parfaite avant l'impact.",
                    telegraphSeconds: 0.8f,
                    banner: "Dame Liora referme ses éclats en cage !",
                    signatureSlot: 0,
                    phase2Hints: new[]
                    {
                        "Le verre chante plus fort ? Fuis par la brèche claire !",
                        "Une fois la cage rompue, elle est ouverte : frappe !",
                    }),

                // 9. Fin de chapitre
                new ChapterEndNode("arc3_end", "Arc 3 terminé",
                    "Les éclats retombent. Liora s'incline : « Tu sonnes juste. »\nLe ciel se fend sur des îles portées par les courants.",
                    "arc4_marees"),
            };

            return new Chapter(ChapterId, "Arc 3 : la Cité des Cloches", StoryUniverse.Cloches, Arena, 28,
                "Dans une cité de silence et de duels, Kevin accorde sa lame, puis subit le jugement de Dame Liora.", nodes);
        }
    }
}
