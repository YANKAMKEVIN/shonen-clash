using System.Collections.Generic;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Catalogue statique du mode histoire : les chapitres dans l'ordre, et la navigation nœud par nœud.
    /// Aucune donnée de partie ici (la position du joueur vit dans le profil : chapitre + index de nœud).
    /// </summary>
    public static class StoryCatalog
    {
        static readonly IReadOnlyList<Chapter> ChapterList = new List<Chapter>
        {
            PrologueContent.Build(),
            Arc1DragonBallContent.Build(),
            Arc2NarutoContent.Build(),
            Arc3BleachContent.Build(),
            Arc4OnePieceContent.Build(),
            FinalContent.Build(),
        };

        /// <summary>Chapitres disponibles dans l'ordre de jeu.</summary>
        public static IReadOnlyList<Chapter> Chapters => ChapterList;

        public static string FirstChapterId => ChapterList[0].Id;

        /// <summary>Le chapitre d'id donné, ou <c>null</c> s'il n'existe pas (encore).</summary>
        public static Chapter GetChapter(string chapterId)
        {
            for (int i = 0; i < ChapterList.Count; i++)
                if (ChapterList[i].Id == chapterId) return ChapterList[i];
            return null;
        }

        /// <summary>Position du chapitre dans l'ordre de jeu, ou -1.</summary>
        public static int IndexOfChapter(string chapterId)
        {
            for (int i = 0; i < ChapterList.Count; i++)
                if (ChapterList[i].Id == chapterId) return i;
            return -1;
        }

        /// <summary>Le nœud à l'index donné, ou <c>null</c> si le chapitre ou l'index n'existent pas.</summary>
        public static StoryNode GetNode(string chapterId, int index)
        {
            var chapter = GetChapter(chapterId);
            if (chapter == null || index < 0 || index >= chapter.Nodes.Count) return null;
            return chapter.Nodes[index];
        }

        /// <summary>Index d'un nœud (par son id) dans son chapitre, ou -1.</summary>
        public static int IndexOfNode(string chapterId, string nodeId)
        {
            var chapter = GetChapter(chapterId);
            if (chapter == null) return -1;
            for (int i = 0; i < chapter.Nodes.Count; i++)
                if (chapter.Nodes[i].Id == nodeId) return i;
            return -1;
        }

        /// <summary>
        /// Nœud suivant dans le même chapitre, ou <c>null</c> après le dernier nœud
        /// (le <see cref="ChapterEndNode"/> indique alors le chapitre suivant).
        /// </summary>
        public static StoryNode NextNode(string chapterId, int index)
        {
            return GetNode(chapterId, index + 1);
        }

        /// <summary>Chapitre qui suit celui-ci dans le catalogue, ou <c>null</c> (dernier chapitre disponible).</summary>
        public static Chapter NextChapter(string chapterId)
        {
            int i = IndexOfChapter(chapterId);
            if (i < 0 || i + 1 >= ChapterList.Count) return null;
            return ChapterList[i + 1];
        }

        /// <summary>Nombre de combats (boss compris) d'un chapitre ; 0 si le chapitre est inconnu.</summary>
        public static int CountBattles(string chapterId)
        {
            var chapter = GetChapter(chapterId);
            if (chapter == null) return 0;
            int n = 0;
            for (int i = 0; i < chapter.Nodes.Count; i++)
                if (chapter.Nodes[i].Kind == StoryNodeKind.Battle) n++;
            return n;
        }
    }

    /// <summary>Petites fabriques partagées par les contenus de chapitre.</summary>
    static class StoryBuild
    {
        public static DialogueLine Line(string speakerId, string name, DialogueEmotion emotion, DialogueSide side, string text)
        {
            return new DialogueLine(speakerId, name, text, emotion, side);
        }

        public static DialogueLine Kevin(DialogueEmotion emotion, string text)
        {
            return new DialogueLine(StorySpeakers.Kevin, "Kevin", text, emotion, DialogueSide.Left);
        }

        public static DialogueLine Narration(string text)
        {
            return new DialogueLine(StorySpeakers.Narrator, "Narration", text, DialogueEmotion.Neutral, DialogueSide.Left);
        }

        public static BattleNode Battle(string id, string opponentId, string name, AiLevel level, string arena,
                                        BattleRules rules, params string[] hints)
        {
            return new BattleNode(id, opponentId, name, level, arena, rules) { Hints = hints };
        }

        /// <summary>Passe un combat en combat de boss à 2 phases.</summary>
        public static BattleNode AsBoss(BattleNode node, float phase2HpRatio, string signatureName,
                                        string signatureDescription, float telegraphSeconds, string banner,
                                        int signatureSlot = 1, params string[] phase2Hints)
        {
            node.IsBoss = true;
            node.Phase2SignatureSlot = signatureSlot;
            node.Phase2HpRatio = phase2HpRatio;
            node.Phase2SignatureName = signatureName;
            node.Phase2SignatureDescription = signatureDescription;
            node.Phase2TelegraphSeconds = telegraphSeconds;
            node.Phase2Banner = banner;
            node.Phase2Hints = phase2Hints;
            return node;
        }
    }
}
