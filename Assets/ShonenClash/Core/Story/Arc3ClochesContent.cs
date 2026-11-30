using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 3 Cloches (arène <c>cite_cloches</c>) : quatre combats, trois dialogues de duel, boss Liora en deux phases.
    /// Les « soldats » sont des modèles <c>ren</c>/<c>liora</c> sous un autre nom d'affichage.
    /// Apprentissage : <c>resonance_liberee</c> (leçon d'Ren : entendre et nommer sa lame).
    /// Script lisible : <c>docs/story/arc3-bleach.md</c> (mêmes ids). Aucune réplique n'est tirée des œuvres.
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
                    Narration("Une ville blanche sous un ciel pâle. Le silence pèse."),
                    Kevin(DialogueEmotion.Neutral, "Le Noyau se calme ici. Tout est net, tout est bleu."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Ici, on parle peu. On écoute."),
                    Line(StorySpeakers.Soldier, "Garde des âmes", DialogueEmotion.Anger, R, "Les intrus passent par ma lame. Dégaine."),
                    Kevin(DialogueEmotion.Determination, "Je préférerais discuter. Mais d'accord, un duel."),
                }),

                // 2-3. Deux gardes
                Battle("arc3_c1", "ren", "Garde des âmes", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Il frappe en ligne droite : esquive de côté.",
                    "Un duel se gagne au rythme : garde, puis coupe."),
                Battle("arc3_c2", "liora", "Capitaine de garde", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Il garde ses distances : ferme l'écart au dash.",
                    "Ses lames volantes se voient venir : esquive."),

                // 4. Ren, un duel pour apprendre à écouter
                Battle("arc3_c3", "ren", "Ren", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Ren est rapide : garde, puis riposte sec.",
                    "Sa vague de lame file droit : esquive-la de côté."),

                // 5. Leçon : entendre et nommer sa lame
                new DialogueNode("arc3_d2", new[]
                {
                    Line(StorySpeakers.Ren, "Ren", DialogueEmotion.Neutral, R, "Tu frappes bien. Mais ta lame ne te répond pas."),
                    Kevin(DialogueEmotion.Neutral, "Je n'ai pas de lame. J'ai un Noyau."),
                    Line(StorySpeakers.Ren, "Ren", DialogueEmotion.Determination, R, "Ce que tu portes connaît déjà sa forme. Écoute-le."),
                    Narration("Kevin ferme les yeux. Le bleu du lieu se mêle de violet."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Je ne suis pas une arme. Je suis ton cœur qui bat."),
                    Kevin(DialogueEmotion.Determination, "Alors je te donne un nom : Éclat."),
                    Line(StorySpeakers.Ren, "Ren", DialogueEmotion.Surprise, R, "Elle est née. Prends-en soin : elle te ressemble."),
                }),
                new RewardNode("arc3_r1", "Lame libérée",
                    "Éclat prend forme : une onde de lame qui porte la voix du Noyau.",
                    xp: 1000, unlockedSkillId: "resonance_liberee", grantedTechniqueId: "resonance_liberee"),
                new TutorialNode("arc3_t1", "Libérer sa lame", Arena, new[]
                {
                    new TutorialStep("Libère ta lame avec la touche de la technique.",
                        TutorialCondition.UseTechnique("resonance_liberee"), "Éclat chante. L'onde fend l'air comme une promesse."),
                    // Esquive parfaite (GDD 3.6), placée ici par Kevin : le pas éclair des shinigami.
                    new TutorialStep("Esquive parfaite : DASH de côté juste avant l'impact.",
                        TutorialCondition.PerfectDodge(1), "Shunpo ! Il n'a tranché que ton ombre.",
                        dummyAttacks: true),
                }),

                // 6. L'épreuve de la lame libérée
                Battle("arc3_c4", "ren", "Ren", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Ren teste ta lame : mêle onde et garde parfaite.",
                    "Après sa vague, il est ouvert : fonce et coupe."),

                // 7. Liora juge la droiture de Kevin
                new DialogueNode("arc3_d3", new[]
                {
                    Line(StorySpeakers.Liora, "Liora", DialogueEmotion.Neutral, R, "Tu as libéré ta lame. L'as-tu mérité ?"),
                    Kevin(DialogueEmotion.Neutral, "Je ne sais pas. Je sais pourquoi je me bats."),
                    Line(StorySpeakers.Liora, "Liora", DialogueEmotion.Neutral, R, "Alors montre ta droiture. Je ne juge que cela."),
                    Kevin(DialogueEmotion.Determination, "Pas de feinte. Je te montre."),
                    Narration("Mille pétales pâles se lèvent, silencieux comme la neige."),
                    Line(StorySpeakers.Liora, "Liora", DialogueEmotion.Neutral, R, "Ils n'épargnent pas les cœurs qui hésitent."),
                }),

                // 8. Boss
                AsBoss(
                    Battle("arc3_boss", "liora", "Liora", AiLevel.Normal, Arena,
                        new BattleRules { TimerSeconds = 120f },
                        "Liora garde ses distances : ferme l'écart au dash.",
                        "Ses pétales sont lents : esquive de côté, puis avance."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Cage de pétales",
                    signatureDescription: "Liora lève la main : les pétales se rassemblent pendant 0,8 s " +
                        "puis se referment en cage autour de Kevin. Fuir par la brèche lumineuse, " +
                        "ou garde parfaite avant l'impact.",
                    telegraphSeconds: 0.8f,
                    banner: "Liora referme ses pétales en cage !",
                    signatureSlot: 0,
                    phase2Hints: new[]
                    {
                        "Les pétales se rassemblent ? Fuis par la brèche claire !",
                        "Une fois la cage rompue, il est ouvert : frappe !",
                    }),

                // 9. Fin de chapitre
                new ChapterEndNode("arc3_end", "Arc 3 terminé",
                    "Liora rengaine : « Ta droiture est entière. »\nL'horizon se fend sur une mer sans fin.",
                    "arc4_marees"),
            };

            return new Chapter(ChapterId, "Arc 3 : le monde des âmes", StoryUniverse.Cloches, Arena, 28,
                "Dans un monde de duels sobres, Kevin entend sa lame et la libère, puis subit le jugement de Liora.", nodes);
        }
    }
}
