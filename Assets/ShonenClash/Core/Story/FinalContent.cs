using System.Collections.Generic;
using static ShonenClash.Core.Story.StoryBuild;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Chapitre final (arène <c>noyau</c> déformée par les quatre mondes) : deux dialogues, trois épreuves contre
    /// les champions, la forme finale du Noyau, puis le boss Ombre du Noyau en deux phases et le dialogue de fin.
    /// Dernier chapitre de l'histoire V1 : son <see cref="ChapterEndNode"/> n'a pas de chapitre suivant.
    /// Script lisible : <c>docs/story/final.md</c> (mêmes ids). Aucune réplique n'est tirée des œuvres.
    /// </summary>
    static class FinalContent
    {
        public const string ChapterId = "final";
        /// <summary>Arène des dialogues et du chapitre (l'arène d'origine, sans les fissures).</summary>
        const string Arena = "noyau";
        /// <summary>Arène des combats et du boss : le Noyau fissuré par les quatre mondes.</summary>
        const string BattleArena = "noyau_final";
        const DialogueSide R = DialogueSide.Right;

        public static Chapter Build()
        {
            var nodes = new List<StoryNode>
            {
                // 1. Le Noyau menacé : les champions ne combattent pas à la place de Kevin
                new DialogueNode("final_d1", new[]
                {
                    Narration("L'arène du Noyau est déchirée par quatre ciels mêlés."),
                    Kevin(DialogueEmotion.Pain, "Le Noyau cogne dans ma poitrine… Il a peur."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Les mondes viennent à toi. Je suis leur dernier éclat."),
                    Line(StorySpeakers.GardienNoyau, "Gardien du Noyau", DialogueEmotion.Neutral, R, "Je reviens, Kevin. Cette fois, comme guide."),
                    Line(StorySpeakers.Goku, "Goku", DialogueEmotion.Joy, R, "On est là ! Mais c'est toi qui porteras ça."),
                    Line(StorySpeakers.Naruto, "Naruto", DialogueEmotion.Determination, R, "On ne se bat pas à ta place. On t'aide à te trouver."),
                    Line(StorySpeakers.Ichigo, "Ichigo", DialogueEmotion.Neutral, R, "Montre ce que tu as appris. Un à un."),
                    Kevin(DialogueEmotion.Determination, "D'accord. Mon premier test : Goku."),
                }),

                // 2-4. Trois épreuves amicales : ki, ninjutsu, lame
                Battle("final_c1", "goku", "Goku", AiLevel.Normal, BattleArena,
                    new BattleRules(),
                    "Goku teste ton ki : téléporte-toi dans son dos.",
                    "Aura de ki quand il approche, puis riposte."),
                Battle("final_c2", "naruto", "Naruto", AiLevel.Normal, BattleArena,
                    new BattleRules { TimerSeconds = 100f },
                    "Naruto multiplie les clones : vise celui qui frappe.",
                    "Substitue-toi après son assaut, puis frappe."),
                Battle("final_c3", "ichigo", "Ichigo", AiLevel.Normal, BattleArena,
                    new BattleRules(),
                    "Ichigo teste ta lame : libère-la quand il recule.",
                    "Garde parfaite sur sa vague, puis coupe."),

                // 5. Les quatre énergies se mêlent au violet ; l'Ombre naît du doute
                new DialogueNode("final_d2", new[]
                {
                    Narration("Ki, chakra, esprit et haki se mêlent au violet du Noyau."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Tu me reconnais enfin. Je suis toi."),
                    Narration("Une ombre se détache de Kevin et prend sa forme."),
                    Line(StorySpeakers.OmbreNoyau, "Ombre du Noyau", DialogueEmotion.Anger, R, "Tu doutes. Je suis ce doute, et je prends ta place."),
                    Kevin(DialogueEmotion.Determination, "Tu es ce que je craignais d'être. Je te regarde en face."),
                    Line(StorySpeakers.GardienNoyau, "Gardien du Noyau", DialogueEmotion.Neutral, R, "Ne la fuis pas. Reconnais-la."),
                    Line(StorySpeakers.OmbreNoyau, "Ombre du Noyau", DialogueEmotion.Anger, R, "Alors bats-moi, si tu l'oses."),
                }),
                new RewardNode("final_r1", "Forme finale du Noyau",
                    "Le Noyau s'éveille pleinement : un passif puissant et un ultime étendu.",
                    xp: 700, unlockedSkillId: "noyau_forme_finale", grantedTechniqueId: ""),

                // 6. Boss : Normal, dégâts atténués
                AsBoss(
                    Battle("final_boss", "ombre_noyau", "Ombre du Noyau", AiLevel.Normal, BattleArena,
                        new BattleRules { TimerSeconds = 150f, OpponentDamageFactor = 0.9f },
                        "L'Ombre emprunte les quatre mondes : change de rythme.",
                        "Elle tire vite : esquive de côté et ferme l'écart."),
                    phase2HpRatio: 0.5f,
                    signatureName: "Éclipse noire",
                    signatureDescription: "L'Ombre lève les bras : le sol noircit pendant 0,8 s, puis un disque d'ombre " +
                        "s'étend autour d'elle. Elle rejoue tes gestes à l'envers : dash à travers l'onde, ou garde parfaite.",
                    telegraphSeconds: 0.8f,
                    banner: "L'Ombre rejoue tes gestes, à l'envers !",
                    signatureSlot: 1,
                    phase2Hints: new[]
                    {
                        "Le sol noircit ? Une éclipse arrive : DASH à travers !",
                        "Elle imite tes gestes : reconnais-la, puis frappe.",
                    }),

                // 7. Dialogue de fin
                new DialogueNode("final_d3", new[]
                {
                    Narration("L'ombre se dissout dans la lumière. Elle fait partie de lui."),
                    Kevin(DialogueEmotion.Neutral, "Tu avais raison de douter. Ça m'a rendu plus fort."),
                    Line(StorySpeakers.Noyau, "Le Noyau", DialogueEmotion.Neutral, R, "Je ne suis ni une arme ni un fardeau. Je suis toi."),
                    Line(StorySpeakers.GardienNoyau, "Gardien du Noyau", DialogueEmotion.Neutral, R, "Garde-le. Choisis où s'ouvrent les fissures."),
                    Line(StorySpeakers.Goku, "Goku", DialogueEmotion.Joy, R, "Repasse nous voir ! Un vrai combat t'attend."),
                    Line(StorySpeakers.Luffy, "Luffy", DialogueEmotion.Joy, R, "Et sur le pont, il y a toujours une place pour toi !"),
                    Kevin(DialogueEmotion.Determination, "Je reviendrai. Mais cette fois, je choisis mon chemin."),
                }),

                // 8. Fin de l'histoire V1 : pas de chapitre suivant
                new ChapterEndNode("final_end", "Fin de l'histoire V1",
                    "Les fissures se taisent. Le Noyau bat, calme, en lui.\nKevin lève les yeux : un ciel étoilé, enfin complet.",
                    ""),
            };

            return new Chapter(ChapterId, "Final : le Noyau", StoryUniverse.Original, Arena, 40,
                "Les quatre mondes convergent : Kevin passe les épreuves des champions et affronte l'Ombre du Noyau.", nodes);
        }
    }
}
