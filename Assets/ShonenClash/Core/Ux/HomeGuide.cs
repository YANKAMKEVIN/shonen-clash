using ShonenClash.Core.Progression;

namespace ShonenClash.Core.Ux
{
    /// <summary>Ce que l'accueil met en avant pour ce joueur.</summary>
    public readonly struct HomeGuideInfo
    {
        /// <summary>Vrai : HISTOIRE passe en tête des modes (nouveau joueur, le tutoriel s'y trouve).</summary>
        public readonly bool StoryFirst;
        /// <summary>Étiquette posée sur le bouton HISTOIRE (« COMMENCER ICI », « CONTINUER : ARC 2 »), vide si rien à dire.</summary>
        public readonly string StoryTag;
        public HomeGuideInfo(bool storyFirst, string storyTag) { StoryFirst = storyFirst; StoryTag = storyTag ?? string.Empty; }
    }

    /// <summary>
    /// Guidage de l'accueil (calcul pur, testé hors Unity) : tant qu'aucun combat n'est compté par le profil, l'histoire
    /// (qui commence par le tutoriel) est mise en tête avec « COMMENCER ICI » ; ensuite le bouton rappelle le chapitre en
    /// cours. Le profil ne compte que les combats de l'histoire (<c>PlayerProfile.RecordBattle</c>) : un joueur qui n'a fait
    /// que des combats rapides garde donc l'invitation, ce qui est voulu puisqu'il n'a pas vu le tutoriel.
    /// </summary>
    public static class HomeGuide
    {
        public const string StartHere = "COMMENCER ICI";

        public static HomeGuideInfo For(PlayerProfile profile)
        {
            if (profile == null) return new HomeGuideInfo(true, StartHere);
            return For(profile.Stats.BattlesPlayed, profile.Story.CurrentChapter, profile.Story.NextNodeIndex, profile.Story.Completed);
        }

        public static HomeGuideInfo For(int battlesPlayed, string chapterId, int nextNodeIndex, bool storyCompleted)
        {
            bool untouched = ChapterIds.IndexOf(chapterId) <= 0 && nextNodeIndex <= 0 && !storyCompleted;
            bool newcomer = battlesPlayed <= 0;
            if (untouched) return new HomeGuideInfo(newcomer, newcomer ? StartHere : string.Empty);
            if (storyCompleted) return new HomeGuideInfo(false, string.Empty);
            return new HomeGuideInfo(newcomer, "CONTINUER : " + ChapterName(chapterId));
        }

        /// <summary>Nom court d'un chapitre pour l'étiquette (« PROLOGUE », « ARC 2 », « FINAL »).</summary>
        public static string ChapterName(string chapterId)
        {
            int index = ChapterIds.IndexOf(chapterId);
            if (index <= 0) return "PROLOGUE";
            if (index == ChapterIds.Count - 1) return "FINAL";
            return "ARC " + index;
        }
    }
}
