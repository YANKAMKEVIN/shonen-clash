using System.Collections.Generic;

namespace ShonenClash.Core.Modes
{
    /// <summary>
    /// Fins d'Arcade : 2 à 3 répliques du personnage joué après la victoire contre le Gardien du Noyau, affichées par
    /// l'écran de résultat. Règles de la bible (docs/story/bible.md) : 60 caractères au plus par ligne, aucune citation des
    /// œuvres, ton shōnen. Premier jet à valider par Kevin.
    /// </summary>
    public static class ArcadeEndings
    {
        public const int MaxLineChars = 60;

        static readonly Dictionary<string, string[]> _lines = new Dictionary<string, string[]>
        {
            [Roster.Kevin] = new[]
            {
                "Le Gardien s'efface. Le Noyau bat plus calmement.",
                "Huit combats, huit leçons. Je commence à comprendre.",
                "Pas de fissure ce soir. Juste un ciel plein d'étoiles.",
            },
            ["sora"] = new[]
            {
                "Haha ! Ce Gardien cognait vraiment fort !",
                "Il reste des fissures ? Alors il reste des adversaires.",
                "Je m'entraîne et je reviens. Encore plus fort !",
            },
            ["odai"] = new[]
            {
                "Le Gardien est tombé. Il respirait mal.",
                "Ce Noyau ne m'impressionne pas. Pas encore.",
                "Je remonte à ma terrasse. Les novices m'attendent.",
            },
            ["mio"] = new[]
            {
                "J'ai réussi ! Vous avez vu ça ?",
                "Chaque monde avait quelqu'un de seul. Plus maintenant.",
                "Bon… qui m'aide à rallumer toutes les lanternes ?",
            },
            ["tessa"] = new[]
            {
                "Tessa trace un signe sur la pierre : « Paix. »",
                "Un autre, plus petit : « Le val est sauf. »",
                "Puis elle range son pinceau, et sourit.",
            },
            ["ren"] = new[]
            {
                "Ce Gardien ne voulait pas vaincre. Il voulait entendre.",
                "J'ai trouvé ma note. Elle était là depuis le début.",
                "Bon. Je rentre sonner la cloche du soir.",
            },
            ["liora"] = new[]
            {
                "L'accord est rétabli entre les mondes.",
                "Le Gardien sonnait juste. Je le salue.",
                "Les fissures se tairont. Une à une.",
            },
            ["brakka"] = new[]
            {
                "Haha ! Ce Gardien de pierre pèse plus que mon ancre !",
                "Et si on l'invitait dans l'équipage ?",
                "Allez, on lève l'ancre ! Cap sur la prochaine fissure !",
            },
            ["ilan"] = new[]
            {
                "Huit duels, et mon harpon pointe toujours le nord.",
                "Le Gardien était fort. Le prochain courant le sera plus.",
                "J'ai déjà tracé la route du retour. Suivez-moi.",
            },
        };

        /// <summary>Répliques de fin du personnage (liste vide s'il n'en a pas).</summary>
        public static IReadOnlyList<string> For(string characterId) =>
            characterId != null && _lines.TryGetValue(characterId, out string[] l) ? l : (IReadOnlyList<string>)new string[0];

        public static bool Has(string characterId) => characterId != null && _lines.ContainsKey(characterId);
    }
}
