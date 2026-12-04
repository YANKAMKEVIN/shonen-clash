using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 2, le Val des Lanternes (arène <c>val_lanternes</c>) : cinq combats, trois dialogues, boss Tessa Kuro en deux
    /// phases. Les veilleurs sont des modèles <c>mio</c>/<c>tessa</c> sous un autre nom d'affichage.
    /// Apprentissages : <c>encre_doubles</c> puis <c>encre_substitution</c> (leçons de Mio, la seconde devant Tessa).
    /// Script lisible : <c>docs/story/arc2-val-lanternes.md</c> (mêmes ids).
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
                // 1. Arrivée dans le val : doute et solitude
                new DialogueNode("arc2_d1", new[]
                {
                    Narration("La fissure te dépose sous des cèdres piqués de lanternes."),
                    Kevin(DialogueEmotion.Neutral, "Plus de vent chaud. Et personne à qui parler…"),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Ici, je prends la couleur de la mousse."),
                    Kevin(DialogueEmotion.Pain, "Et si je n'étais qu'un reflet, partout où je passe ?"),
                    Line(StorySpeakers.Soldier, "Veilleur du val", DialogueEmotion.Anger, R, "Qui marche sans lanterne ? Montre-toi, étranger !"),
                    Kevin(DialogueEmotion.Determination, "Je cherche juste le passage. Mais si tu insistes…"),
                }),

                // 2-3. Un veilleur, une copiste
                Battle("arc2_c1", "mio", "Veilleur du val", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Il bondit de branche en branche : garde, puis riposte.",
                    "Un Tir de Noyau (T1) le punit quand il retombe."),
                Battle("arc2_c2", "tessa", "Copiste du pont", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Elle garde ses distances : ferme l'écart avec un dash.",
                    "Casse sa garde au coup lourd, puis enchaîne."),

                // 4. Mio met Kevin à l'épreuve
                Battle("arc2_c3", "mio", "Mio", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Mio bouge sans cesse : n'attaque pas à l'aveugle.",
                    "Garde parfaite sur son assaut, puis frappe."),

                // 5. Première leçon : les doubles d'encre
                new DialogueNode("arc2_d2", new[]
                {
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Joy, R, "Pas mal ! Tu te bats comme si tu étais seul au monde."),
                    Kevin(DialogueEmotion.Neutral, "Je suis seul. Depuis le début."),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Determination, R, "Alors apprends ça : un double, c'est un trait de toi."),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Determination, R, "Trace-le sans trembler, sinon l'encre coule et il s'efface."),
                    Kevin(DialogueEmotion.Surprise, "Le Noyau les traduit… Ce sont des copies de moi ?"),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Pas des copies. Des toi qui acceptent de t'aider."),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Joy, R, "Voilà ! Essaie, je garde le pont pour toi."),
                }),
                new RewardNode("arc2_r1", "Doubles d'encre",
                    "Chaque double est un trait de lui : Kevin apprend à tous les assumer.",
                    xp: 400, unlockedSkillId: "encre_doubles", grantedTechniqueId: "encre_doubles"),
                new TutorialNode("arc2_t1", "Doubles d'encre", Arena, new[]
                {
                    new TutorialStep("Lance tes Doubles d'encre avec la touche de la technique.",
                        TutorialCondition.UseTechnique("encre_doubles"), "Ils frappent tous ensemble. Tu n'es plus seul."),
                }),

                // 6-7. Épreuves avant la deuxième leçon
                Battle("arc2_c4", "tessa", "Maître copiste", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Ses traits d'encre sont lents : dash de côté.",
                    "Quand il recule, place tes doubles sur lui."),
                Battle("arc2_c5", "mio", "Mio", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Mio enchaîne vite : garde, puis riposte juste après.",
                    "Ses doubles sont nombreux : vise celle qui frappe."),

                // 8. Deuxième leçon : la substitution, puis Tessa
                new DialogueNode("arc2_d3", new[]
                {
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Joy, R, "Dernier tour : la substitution. L'encre prend ta place."),
                    Kevin(DialogueEmotion.Surprise, "Me laisser remplacer ? Pour mieux me retrouver ?"),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Determination, R, "Ta silhouette prend le coup. Toi, tu reparais ailleurs."),
                    Narration("Des feuilles de papier se lèvent entre les cèdres."),
                    Narration("Une femme en noir trace des signes dans l'air :\n« Tu portes quelque chose. Moi aussi. »"),
                    Kevin(DialogueEmotion.Determination, "Une étoile. Et toi, tout un val, on dirait."),
                    Narration("Tessa lève son pinceau. Dernier signe : « Montre-moi. »"),
                    Line(StorySpeakers.Mio, "Mio", DialogueEmotion.Determination, R, "Elle ne parle jamais. Tiens bon, et ne reste pas seul."),
                }),
                new RewardNode("arc2_r2", "Substitution améliorée",
                    "Kevin laisse une silhouette d'encre prendre le coup, et se retrouve ailleurs.",
                    xp: 450, unlockedSkillId: "encre_substitution", grantedTechniqueId: ""),
                new TutorialNode("arc2_t2", "Substitution", Arena, new[]
                {
                    new TutorialStep("Quand le mannequin frappe, appuie sur SUBSTITUTION.",
                        TutorialCondition.SubstituteTimes(1), "Il a frappé de l'encre ! Tu reparais dans son dos.",
                        dummyAttacks: true),
                }),

                // 9. Boss
                AsBoss(
                    Battle("arc2_boss", "tessa", "Tessa", AiLevel.Normal, Arena,
                        new BattleRules { TimerSeconds = 120f },
                        "Tessa garde ses distances : rapproche-toi au dash.",
                        "Son encre pousse fort : une garde parfaite l'ouvre."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Cercle d'encre",
                    signatureDescription: "Un trait noir court au sol autour de Kevin pendant 0,8 s, puis le cercle se referme " +
                        "en murs de papier. Sortir du cercle au dash, ou se substituer pour reparaître derrière Tessa.",
                    telegraphSeconds: 0.8f,
                    banner: "L'encre de Tessa se referme en cercle !",
                    signatureSlot: 1,
                    phase2Hints: new[]
                    {
                        "Un trait noir au sol ? Le cercle se ferme : sors-en !",
                        "Substitue-toi : tu reparais dans son dos.",
                    }),

                // 10. Fin de chapitre
                new ChapterEndNode("arc2_end", "Arc 2 terminé",
                    "Le papier retombe. Tessa trace un signe : « Reste debout. »\nLa fissure s'ouvre sur une ville blanche pleine de cloches.",
                    "arc3_cloches"),
            };

            return new Chapter(ChapterId, "Arc 2 : le Val des Lanternes", StoryUniverse.Lanternes, Arena, 20,
                "Dans un val d'artisans et de ruse, Kevin apprend l'Encre et la substitution, puis affronte Tessa.", nodes);
        }
    }
}
