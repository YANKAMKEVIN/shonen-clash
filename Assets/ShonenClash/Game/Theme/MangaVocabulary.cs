namespace ShonenClash.Game.Theme
{
    /// <summary>
    /// Vocabulaire de l'interface « planche de manga » : le verbe de l'action principale (jamais « Jouer »), les libellés des
    /// cases du sommaire et les onomatopées. Tout est en capitales (lettrage de manga) et n'emploie que des glyphes de la
    /// police de titre (<see cref="DisplayGlyphs"/>, vérifiés dans Reggae One). C# pur : vérifié par <c>MangaThemeTests</c>.
    /// </summary>
    public static class MangaVocabulary
    {
        /// <summary>Verbe de l'action principale, écrit comme une onomatopée.</summary>
        public const string FightVerb = "COMBATTRE !";
        /// <summary>Onomatopée qui accompagne le verbe sur l'écran titre.</summary>
        public const string FightSfx = "DOKA";
        /// <summary>Onomatopée du repos (tension qui monte) : elle vibre en boucle à côté du héros.</summary>
        public const string IdleSfx = "GOGOGO";

        public const string TitleTop = "SHONEN";
        public const string TitleBottom = "CLASH";
        /// <summary>Accroche de l'écran titre, dans le récitatif de la première case.</summary>
        public const string Tagline = "QUATRE MONDES. UN HÉROS. AUCUNE LIMITE.";

        public const string Versus = "DUEL CONTRE L'IA";
        public const string Story = "L'HISTOIRE";
        public const string Arcade = "ARCADE";
        /// <summary>Combat immédiat (sous-titre de la grande case, ou case du sommaire quand l'histoire passe devant).</summary>
        public const string QuickFight = "COMBAT RAPIDE";
        /// <summary>Sous-titre de la grande case pour un nouveau joueur : le verbe mène au premier chapitre.</summary>
        public const string StoryStart = "PREMIER CHAPITRE";
        public const string Training = "ENTRAÎNEMENT";
        public const string LocalPvp = "DUEL LOCAL";
        public const string Options = "RÉGLAGES";
        public const string Back = "RETOUR";
        /// <summary>Étiquette du sommaire au-dessus des cases de mode.</summary>
        public const string Contents = "SOMMAIRE";

        public const string Pause = "PAUSE";
        public const string Resume = "REPRENDRE";
        public const string Victory = "VICTOIRE !";
        public const string Defeat = "DÉFAITE";
        public const string Draw = "ÉGALITÉ";

        /// <summary>Tous les libellés de bouton (pour les tests de longueur et de glyphes).</summary>
        public static readonly string[] ButtonLabels =
        {
            FightVerb, Versus, Story, Arcade, QuickFight, Training, LocalPvp, Options, Back, Resume,
        };

        /// <summary>Tous les textes affichés en police de titre.</summary>
        public static readonly string[] DisplayTexts =
        {
            FightVerb, FightSfx, IdleSfx, TitleTop, TitleBottom, Tagline, Versus, Story, Arcade, QuickFight, StoryStart, Training,
            LocalPvp, Options, Back, Contents, Pause, Resume, Victory, Defeat, Draw,
        };

        /// <summary>Longueur maximale d'un libellé de bouton (tient dans une case de 520 px en corps 44).</summary>
        public const int MaxButtonLength = 16;

        /// <summary>
        /// Glyphes présents dans la police de titre embarquée (sous-ensemble latin de Reggae One, voir
        /// <c>Resources/Fonts/ReggaeOne-OFL.txt</c>) : tout texte en police de titre doit s'y limiter.
        /// </summary>
        public const string DisplayGlyphs =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "ÀÁÂÄÆÇÈÉÊËÌÍÎÏÑÒÓÔÖŒÙÚÛÜŸàáâäæçèéêëìíîïñòóôöœùúûüÿ«»’‘“”…–·×";
    }
}
