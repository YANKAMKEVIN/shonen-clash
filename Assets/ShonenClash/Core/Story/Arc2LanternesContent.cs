using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 2 Mio (arène <c>val_lanternes</c>) : cinq combats, trois dialogues, boss Tessa en deux phases.
    /// Les « soldats » sont des modèles <c>mio</c>/<c>tessa</c> sous un autre nom d'affichage.
    /// Apprentissages : <c>encre_doubles</c> (leçon de Mio) puis <c>encre_substitution</c> (leçon de Mio, devant Tessa).
    /// Script lisible : <c>docs/story/arc2-mio.md</c> (mêmes ids). Aucune réplique n'est tirée des œuvres.
    /// </summary>
    static class Arc2LanternesContent
    {
        public const string ChapterId = "arc2_lanternes";
        const string Arena = "val_lanternes";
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
                Battle("arc2_c1", "mio", "Ninja de la fissure", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Il bondit d'arbre en arbre : garde, puis riposte.",
                    "Un Tir de Noyau (T1) le punit quand il retombe."),
                Battle("arc2_c2", "tessa", "Sentinelle des dunes", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Il garde ses distances : ferme l'écart avec un dash.",
                    "Casse sa garde au coup lourd, puis enchaîne."),

                // 4. Mio met Kevin à l'épreuve
                Battle("arc2_c3", "mio", "Mio", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Mio bouge sans cesse : n'attaque pas à l'aveugle.",
                    "Garde parfaite sur son assaut, puis frappe."),

                // 5. Première leçon : les clones
                new DialogueNode("arc2_d2", new[]
                {
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Joy, R, "Pas mal ! Tu te bats comme si tu étais seul au monde."),
                    Kevin(DialogueEmotion.Neutral, "Je suis seul. Depuis le début."),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Determination, R, "Alors apprends ça : un clone, c'est une pensée en plus."),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Determination, R, "Chacun doit être assumé, sinon il tremble et il s'efface."),
                    Kevin(DialogueEmotion.Surprise, "Le Noyau les traduit… Ce sont des copies de moi ?"),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Pas des copies. Des toi qui acceptent de t'aider."),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Joy, R, "Voilà ! Essaie, je garde le terrain pour toi."),
                }),
                new RewardNode("arc2_r1", "Clones de l'ombre",
                    "Chaque clone est une pensée : Kevin apprend à toutes les assumer.",
                    xp: 400, unlockedSkillId: "encre_doubles", grantedTechniqueId: "encre_doubles"),
                new TutorialNode("arc2_t1", "Clones de l'ombre", Arena, new[]
                {
                    new TutorialStep("Lance tes Clones de l'ombre avec la touche de la technique.",
                        TutorialCondition.UseTechnique("encre_doubles"), "Ils frappent tous ensemble. Tu n'es plus seul."),
                }),

                // 6-7. Épreuves avant la deuxième leçon
                Battle("arc2_c4", "tessa", "Capitaine des dunes", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Ses tirs de sable sont lents : dash de côté.",
                    "Quand il recule, place tes clones sur lui."),
                Battle("arc2_c5", "mio", "Mio", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Mio enchaîne vite : garde, puis riposte juste après.",
                    "Ses clones sont nombreux : vise celui qui frappe."),

                // 8. Deuxième leçon : la substitution, puis Tessa
                new DialogueNode("arc2_d3", new[]
                {
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Joy, R, "Dernier tour : la substitution. Un autre prend ta place."),
                    Kevin(DialogueEmotion.Surprise, "Me laisser remplacer ? Pour mieux me retrouver ?"),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Determination, R, "Une bûche prend le coup. Toi, tu reparais ailleurs."),
                    Narration("Le sable se lève entre les arbres, doux comme une marée."),
                    Line(StorySpeakers.Tessa, "Tessa", DialogueEmotion.Neutral, R, "Il y a une bête en toi. Comme en moi."),
                    Kevin(DialogueEmotion.Determination, "Une étoile, pas une bête. Je crois."),
                    Line(StorySpeakers.Tessa, "Tessa", DialogueEmotion.Neutral, R, "On porte tous quelque chose. Montre-moi comment."),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Determination, R, "Il te teste. Tiens bon, et ne reste pas seul."),
                }),
                new RewardNode("arc2_r2", "Substitution améliorée",
                    "Kevin laisse un autre prendre le coup, et se retrouve ailleurs.",
                    xp: 450, unlockedSkillId: "encre_substitution", grantedTechniqueId: ""),
                new TutorialNode("arc2_t2", "Substitution", Arena, new[]
                {
                    new TutorialStep("Quand le mannequin frappe, appuie sur SUBSTITUTION.",
                        TutorialCondition.SubstituteTimes(1), "Il a frappé une bûche ! Tu reparais dans son dos.",
                        dummyAttacks: true),
                }),

                // 9. Boss
                AsBoss(
                    Battle("arc2_boss", "tessa", "Tessa", AiLevel.Normal, Arena,
                        new BattleRules { TimerSeconds = 120f },
                        "Tessa garde ses distances : rapproche-toi au dash.",
                        "Son sable pousse fort : une garde parfaite l'ouvre."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Cercle de sable",
                    signatureDescription: "Le sable tremble autour de Kevin pendant 0,8 s, puis se referme en cercle. " +
                        "Sortir du cercle au dash, ou se substituer pour reparaître derrière Tessa.",
                    telegraphSeconds: 0.8f,
                    banner: "Le sable de Tessa se referme en cercle !",
                    signatureSlot: 1,
                    phase2Hints: new[]
                    {
                        "Le sable tremble ? Un cercle se ferme : sors-en !",
                        "Substitue-toi : tu reparais dans son dos.",
                    }),

                // 10. Fin de chapitre
                new ChapterEndNode("arc2_end", "Arc 2 terminé",
                    "Le sable retombe. Tessa incline la tête : « Reste debout. »\nLa fissure s'ouvre sur des nuages blancs, une ville claire.",
                    "arc3_cloches"),
            };

            return new Chapter(ChapterId, "Arc 2 : la forêt ninja", StoryUniverse.Lanternes, Arena, 20,
                "Dans un monde d'entraide et de ruse, Kevin apprend les clones et la substitution, puis affronte Tessa.", nodes);
        }
    }
}
