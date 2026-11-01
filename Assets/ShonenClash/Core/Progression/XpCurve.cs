namespace ShonenClash.Core.Progression
{
    /// <summary>
    /// Courbe d'XP du héros : niveaux 1 à 40. Courbe douce (quadratique légère), en entiers pour rester déterministe.
    /// Le total pour atteindre le niveau 40 (~6 600 XP) correspond à une trentaine de combats d'histoire.
    /// </summary>
    public static class XpCurve
    {
        public const int MaxLevel = 40;

        // _cumulative[n] = XP totale nécessaire pour atteindre le niveau n (n de 1 à MaxLevel ; [0] et [1] valent 0).
        static readonly int[] _cumulative;

        static XpCurve()
        {
            _cumulative = new int[MaxLevel + 1];
            for (int level = 1; level < MaxLevel; level++)
                _cumulative[level + 1] = _cumulative[level] + Raw(level);
        }

        static int Raw(int level) => 25 + 4 * level + level * level / 8;

        /// <summary>XP à gagner pour passer du niveau donné au suivant. 0 au niveau maximal ou hors bornes.</summary>
        public static int XpToNext(int level) => level >= 1 && level < MaxLevel ? Raw(level) : 0;

        /// <summary>XP totale cumulée nécessaire pour atteindre un niveau (le niveau 1 vaut 0). Le niveau est borné à 1..40.</summary>
        public static int TotalXpForLevel(int level)
        {
            if (level < 1) level = 1;
            if (level > MaxLevel) level = MaxLevel;
            return _cumulative[level];
        }

        /// <summary>Niveau le plus haut atteint avec ce total d'XP, sans tenir compte d'un plafond de chapitre.</summary>
        public static int LevelForTotalXp(int totalXp)
        {
            for (int level = MaxLevel; level > 1; level--)
                if (totalXp >= _cumulative[level]) return level;
            return 1;
        }
    }
}
