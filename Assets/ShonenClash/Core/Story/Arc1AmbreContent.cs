using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Arc 1, les Cimes d'Ambre (arène <c>cimes_ambre</c>) : cinq combats, trois dialogues, boss Maîtresse Odaï en deux
    /// phases. Les novices et gardiens sont des modèles <c>sora</c>/<c>odai</c> sous un autre nom d'affichage.
    /// Apprentissages : <c>souffle_eclair</c> puis <c>souffle_aura</c> (leçons de Sora).
    /// Script lisible : <c>docs/story/arc1-cimes-ambre.md</c> (mêmes ids).
    /// </summary>
    static class Arc1AmbreContent
    {
        public const string ChapterId = "arc1_ambre";
        const string Arena = "cimes_ambre";
        const DialogueSide R = DialogueSide.Right;

        public static Chapter Build()
        {
            var nodes = new List<StoryNode>
            {
                // 1. Arrivée sur les Cimes d'Ambre
                new DialogueNode("arc1_d1", new[]
                {
                    Narration("La fissure te recrache sur un piton, au-dessus des nuages."),
                    Kevin(DialogueEmotion.Surprise, "L'air est chaud… Le Noyau réagit à chaque respiration."),
                    Line(StorySpeakers.Soldier, "Novice des Cimes", DialogueEmotion.Anger, R, "Halte ! La terrasse est fermée sur ordre de l'Abbesse."),
                    Kevin(DialogueEmotion.Determination, "Je ne cherche pas la bagarre. Enfin… pas encore."),
                }),

                // 2-3. Un novice, un gardien
                Battle("arc1_c1", "sora", "Novice des Cimes", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Les novices foncent tout droit : esquive de côté.",
                    "Maintiens ATK pour un coup lourd qui brise la garde."),
                Battle("arc1_c2", "odai", "Gardien de la terrasse", AiLevel.Easy, Arena,
                    new BattleRules(),
                    "Celui-ci garde souvent : casse sa garde au coup lourd.",
                    "Un Tir de Noyau (T1) l'oblige à bouger."),

                // 4. Sora met Kevin à l'épreuve
                Battle("arc1_c3", "sora", "Sora", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Sora est rapide : n'attaque pas à l'aveugle.",
                    "Garde, attends sa fin de combo, puis riposte."),

                // 5. Première leçon : l'Éclair de Souffle
                new DialogueNode("arc1_d2", new[]
                {
                    Line(StorySpeakers.Sora, "Sora", DialogueEmotion.Joy, R, "Haha ! Tu encaisses bien. Tu t'appelles comment ?"),
                    Kevin(DialogueEmotion.Neutral, "Kevin Hoshino. Pour le reste… je cherche encore."),
                    Line(StorySpeakers.Sora, "Sora", DialogueEmotion.Surprise, R, "Ton énergie change de couleur quand tu frappes."),
                    Kevin(DialogueEmotion.Neutral, "C'est le Noyau. Il traduit tout ce qu'il touche."),
                    Line(StorySpeakers.Sora, "Sora", DialogueEmotion.Joy, R, "Génial ! Alors apprends ça : ici, on respire le vent."),
                    Line(StorySpeakers.Sora, "Sora", DialogueEmotion.Determination, R, "Inspire, fixe ta cible, expire. Tu y es déjà."),
                    Kevin(DialogueEmotion.Surprise, "Voyager sur un souffle… Le Noyau a compris !"),
                }),
                new RewardNode("arc1_r1", "Éclair de Souffle",
                    "Kevin sait désormais surgir dans le dos de sa cible.",
                    xp: 250, unlockedSkillId: "souffle_eclair", grantedTechniqueId: "souffle_eclair"),
                new TutorialNode("arc1_t1", "Surgir et parer", Arena, new[]
                {
                    new TutorialStep("Lance ton Éclair de Souffle pour surgir dans son dos.",
                        TutorialCondition.UseTechnique("souffle_eclair"), "Il ne t'a pas vu venir !"),
                    new TutorialStep("Garde parfaite : tape GARDE juste avant l'impact.",
                        TutorialCondition.PerfectGuard(1), "Pile au bon instant. Le Souffle est une affaire de rythme.",
                        dummyAttacks: true),
                }),

                // 6-7. Épreuves avant l'Abbesse
                Battle("arc1_c4", "odai", "Doyen de la terrasse", AiLevel.Normal, Arena,
                    new BattleRules(),
                    "Il charge ses coups : surgis dans son dos.",
                    "Après une garde parfaite, il est grand ouvert."),
                Battle("arc1_c5", "sora", "Sora", AiLevel.Normal, Arena,
                    new BattleRules { TimerSeconds = 100f },
                    "Sora ne retient plus ses coups : lis son rythme.",
                    "Mélange Éclair de Souffle et garde parfaite."),

                // 8. Deuxième leçon : l'aura, et l'arrivée de Maîtresse Odaï
                new DialogueNode("arc1_d3", new[]
                {
                    Line(StorySpeakers.Sora, "Sora", DialogueEmotion.Joy, R, "Dernière leçon : l'aura. Garde ton souffle autour de toi."),
                    Kevin(DialogueEmotion.Determination, "Comme ça ? Je laisse le Noyau déborder…"),
                    Narration("Une aura d'ambre, striée de violet, enveloppe Kevin."),
                    Line(StorySpeakers.Sora, "Sora", DialogueEmotion.Surprise, R, "Waouh. Même l'Abbesse va la sentir d'ici."),
                    Line(StorySpeakers.Odai, "Maîtresse Odaï", DialogueEmotion.Anger, R, "Je l'ai sentie. Qui respire si fort sur ma terrasse ?"),
                    Kevin(DialogueEmotion.Determination, "Kevin Hoshino. J'apprends."),
                    Line(StorySpeakers.Odai, "Maîtresse Odaï", DialogueEmotion.Anger, R, "Alors apprends à tomber. Ici, personne ne m'a battue."),
                }),
                new RewardNode("arc1_r2", "Aura de Souffle",
                    "L'aura renforce la garde de Kevin et nourrit sa jauge d'énergie.",
                    xp: 300, unlockedSkillId: "souffle_aura", grantedTechniqueId: ""),

                // 9. Boss
                AsBoss(
                    Battle("arc1_boss", "odai", "Maîtresse Odaï", AiLevel.Normal, Arena,
                        new BattleRules { TimerSeconds = 120f },
                        "Odaï écrase la garde : garde parfaite ou esquive.",
                        "Surgis derrière elle après chacun de ses combos."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Paume du sommet",
                    signatureDescription: "Maîtresse Odaï recule la paume : l'air se comprime devant elle " +
                        "pendant 0,8 s, son aura vire au cuivre, puis l'onde part en ligne droite. " +
                        "Surgir dans son dos, esquiver de côté, ou garde parfaite.",
                    telegraphSeconds: 0.8f,
                    banner: "Maîtresse Odaï rassemble tout son Souffle !",
                    signatureSlot: 0,
                    phase2Hints: new[]
                    {
                        "Aura de cuivre ? Sa paume arrive : esquive de côté !",
                        "Après la paume, elle reprend son souffle : frappe.",
                    }),

                // 10. Fin de chapitre
                new ChapterEndNode("arc1_end", "Arc 1 terminé",
                    "Odaï baisse la paume, essoufflée : « Reviens plus fort. »\nDerrière Kevin, la fissure s'ouvre sur un val de lanternes.",
                    "arc2_lanternes"),
            };

            return new Chapter(ChapterId, "Arc 1 : les Cimes d'Ambre", StoryUniverse.Ambre, Arena, 12,
                "Sur des pitons au-dessus des nuages, Kevin apprend le Souffle, puis défie Maîtresse Odaï.", nodes);
        }
    }
}
