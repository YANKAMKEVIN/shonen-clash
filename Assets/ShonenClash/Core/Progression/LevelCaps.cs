namespace ShonenClash.Core.Progression
{
    /// <summary>Plafond de niveau par chapitre (GDD 5.2) : évite le sur-niveau écrasant.</summary>
    public static class LevelCaps
    {
        static readonly int[] Caps = { 5, 12, 20, 28, 36, 40 };

        /// <summary>Plafond du chapitre donné. Un chapitre inconnu est traité comme le prologue (le plus prudent).</summary>
        public static int ForChapter(string chapterId)
        {
            int index = ChapterIds.IndexOf(chapterId);
            return index < 0 ? Caps[0] : Caps[index];
        }
    }
}
