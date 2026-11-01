using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 2 Naruto (arène <c>foret_ninja</c>) : cinq combats, trois dialogues, boss Gaara en deux phases.
    /// Les « soldats » sont des modèles <c>naruto</c>/<c>gaara</c> sous un autre nom d'affichage.
    /// Apprentissages : <c>ninja_clones</c> (leçon de Naruto) puis <c>ninja_substitution</c> (leçon de Naruto, devant Gaara).
    /// Script lisible : <c>docs/story/arc2-naruto.md</c> (mêmes ids). Aucune réplique n'est tirée des œuvres.
    /// </summary>
    static class Arc2NarutoContent
    {
        public const string ChapterId = "arc2_naruto";
        const string Arena = "foret_ninja";
        const DialogueSide R = DialogueSide.Right;

        public static Chapter Build()
        {
            var nodes = new List<StoryNode>
            {
                // 1. Arrivée dans la forêt : doute et solitude
                new DialogueNode("arc2_d1", new[]
                {
                    Narration("La fissure te dépose dans une forêt humide aux cimes vertes."),
                    Kevin(DialogueEmotion.Neutral, "Plus de désert doré. Et personne à qui parler…"),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Ici, je prends la couleur des feuilles."),
                    Kevin(DialogueEmotion.Pain, "Et si je n'étais qu'un reflet, partout où je passe ?"),
                    Line(StorySpeakers.Soldier, "Ninja de la fissure", DialogueEmotion.Anger, R, "Qui rôde dans nos bois ? Montre-toi, étranger !"),
                    Kevin(DialogueEmotion.Determination, "Je cherche juste le passage. Mais si tu insistes…"),
                }),

                // 2-3. Deux ninjas anonymes
                Battle("arc2_c1", "naruto", "Ninja de la fissure", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Il bondit d'arbre en arbre : garde, puis riposte.",
                    "Un Tir de Noyau (T1) le punit quand il retombe."),
                Battle("arc2_c2", "gaara", "Sentinelle des dunes", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Il garde ses distances : ferme l'écart avec un dash.",
                    "Casse sa garde au coup lourd, puis enchaîne."),

                // 4. Naruto met Kevin à l'épreuve
                Battle("arc2_c3", "naruto", "Naruto", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Naruto bouge sans cesse : n'attaque pas à l'aveugle.",
                    "Garde parfaite sur son assaut, puis frappe."),

                // 5. Première leçon : les clones
                new DialogueNode("arc2_d2", new[]
                {
                    Line(StorySpeakers.Naruto, "Naruto", DialogueEmotion.Joy, R, "Pas mal ! Tu te bats comme si tu étais seul au monde."),
                    Kevin(DialogueEmotion.Neutral, "Je suis seul. Depuis le début."),
                    Line(StorySpeakers.Naruto, "Naruto", DialogueEmotion.Determination, R, "Alors apprends ça : un clone, c'est une pensée en plus."),
                    Line(StorySpeakers.Naruto, "Naruto", DialogueEmotion.Determination, R, "Chacun doit être assumé, sinon il tremble et il s'efface."),
                    Kevin(DialogueEmotion.Surprise, "Le Noyau les traduit… Ce sont des copies de moi ?"),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Pas des copies. Des toi qui acceptent de t'aider."),
                    Line(StorySpeakers.Naruto, "Naruto", DialogueEmotion.Joy, R, "Voilà ! Essaie, je garde le terrain pour toi."),
                }),
                new RewardNode("arc2_r1", "Clones de l'ombre",
                    "Chaque clone est une pensée : Kevin apprend à toutes les assumer.",
                    xp: 400, unlockedSkillId: "ninja_clones", grantedTechniqueId: "ninja_clones"),
                new TutorialNode("arc2_t1", "Clones de l'ombre", Arena, new[]
                {
                    new TutorialStep("Lance tes Clones de l'ombre avec la touche de la technique.",
                        TutorialCondition.UseTechnique("ninja_clones"), "Ils frappent tous ensemble. Tu n'es plus seul."),
                }),

                // 6-7. Épreuves avant la deuxième leçon
                Battle("arc2_c4", "gaara", "Capitaine des dunes", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Ses tirs de sable sont lents : dash de côté.",
                    "Quand il recule, place tes clones sur lui."),
                Battle("arc2_c5", "naruto", "Naruto", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Naruto enchaîne vite : garde, puis riposte juste après.",
                    "Ses clones sont nombreux : vise celui qui frappe."),

                // 8. Deuxième leçon : la substitution, puis Gaara
                new DialogueNode("arc2_d3", new[]
                {
                    Line(StorySpeakers.Naruto, "Naruto", DialogueEmotion.Joy, R, "Dernier tour : la substitution. Un autre prend ta place."),
                    Kevin(DialogueEmotion.Surprise, "Me laisser remplacer ? Pour mieux me retrouver ?"),
                    Line(StorySpeakers.Naruto, "Naruto", DialogueEmotion.Determination, R, "Une bûche prend le coup. Toi, tu reparais ailleurs."),
                    Narration("Le sable se lève entre les arbres, doux comme une marée."),
                    Line(StorySpeakers.Gaara, "Gaara", DialogueEmotion.Neutral, R, "Il y a une bête en toi. Comme en moi."),
                    Kevin(DialogueEmotion.Determination, "Une étoile, pas une bête. Je crois."),
                    Line(StorySpeakers.Gaara, "Gaara", DialogueEmotion.Neutral, R, "On porte tous quelque chose. Montre-moi comment."),
                    Line(StorySpeakers.Naruto, "Naruto", DialogueEmotion.Determination, R, "Il te teste. Tiens bon, et ne reste pas seul."),
                }),
                new RewardNode("arc2_r2", "Substitution améliorée",
                    "Kevin laisse un autre prendre le coup, et se retrouve ailleurs.",
                    xp: 450, unlockedSkillId: "ninja_substitution", grantedTechniqueId: ""),
                new TutorialNode("arc2_t2", "Substitution", Arena, new[]
                {
                    new TutorialStep("Quand le mannequin frappe, appuie sur SUBSTITUTION.",
                        TutorialCondition.SubstituteTimes(1), "Il a frappé une bûche ! Tu reparais dans son dos.",
                        dummyAttacks: true),
                }),

                // 9. Boss
                AsBoss(
                    Battle("arc2_boss", "gaara", "Gaara", AiLevel.Normal, Arena,
                        new BattleRules { TimerSeconds = 120f },
                        "Gaara garde ses distances : rapproche-toi au dash.",
                        "Son sable pousse fort : une garde parfaite l'ouvre."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Cercle de sable",
                    signatureDescription: "Le sable tremble autour de Kevin pendant 0,8 s, puis se referme en cercle. " +
                        "Sortir du cercle au dash, ou se substituer pour reparaître derrière Gaara.",
                    telegraphSeconds: 0.8f,
                    banner: "Le sable de Gaara se referme en cercle !",
                    signatureSlot: 1,
                    phase2Hints: new[]
                    {
                        "Le sable tremble ? Un cercle se ferme : sors-en !",
                        "Substitue-toi : tu reparais dans son dos.",
                    }),

                // 10. Fin de chapitre
                new ChapterEndNode("arc2_end", "Arc 2 terminé",
                    "Le sable retombe. Gaara incline la tête : « Reste debout. »\nLa fissure s'ouvre sur des nuages blancs, une ville claire.",
                    "arc3_bleach"),
            };

            return new Chapter(ChapterId, "Arc 2 : la forêt ninja", StoryUniverse.Naruto, Arena, 20,
                "Dans un monde d'entraide et de ruse, Kevin apprend les clones et la substitution, puis affronte Gaara.", nodes);
        }
    }
}
