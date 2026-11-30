using System;

namespace ShonenClash.Core.Progression
{
    /// <summary>Identifiants des chapitres de l'histoire (contrat du plan P1-P4, section 3) et leur ordre.</summary>
    public static class ChapterIds
    {
        public const string Prologue = "prologue";
        public const string Arc1Ambre = "arc1_ambre";
        public const string Arc2Lanternes = "arc2_lanternes";
        public const string Arc3Cloches = "arc3_cloches";
        public const string Arc4Marees = "arc4_marees";
        public const string Final = "final";

        static readonly string[] Ordered =
        {
            Prologue, Arc1Ambre, Arc2Lanternes, Arc3Cloches, Arc4Marees, Final,
        };

        public static int Count => Ordered.Length;

        /// <summary>Chapitre à l'index donné (0 = prologue), ou null hors bornes.</summary>
        public static string At(int index) => index >= 0 && index < Ordered.Length ? Ordered[index] : null;

        /// <summary>Index du chapitre dans l'ordre de l'histoire, -1 si l'identifiant est inconnu.</summary>
        public static int IndexOf(string chapterId)
        {
            if (chapterId == null) return -1;
            for (int i = 0; i < Ordered.Length; i++)
                if (string.Equals(Ordered[i], chapterId, StringComparison.Ordinal)) return i;
            return -1;
        }

        public static bool IsKnown(string chapterId) => IndexOf(chapterId) >= 0;

        /// <summary>Chapitre suivant, ou null si on est au chapitre final ou si l'identifiant est inconnu.</summary>
        public static string Next(string chapterId)
        {
            int i = IndexOf(chapterId);
            return i < 0 ? null : At(i + 1);
        }
    }
}
