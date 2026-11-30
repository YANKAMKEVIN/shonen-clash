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
            ["goku"] = new[]
            {
                "Haha ! Ce Gardien cognait vraiment fort !",
                "Il reste des fissures ? Alors il reste des adversaires.",
                "Je m'entraîne et je reviens. Encore plus fort !",
            },
            ["vegeta"] = new[]
            {
                "Le Gardien est tombé. Personne ne m'arrête.",
                "Ce Noyau ne m'impressionne pas. Pas encore.",
                "La prochaine fissure, c'est moi qui l'ouvrirai.",
            },
            ["naruto"] = new[]
            {
                "J'ai réussi ! Vous avez vu ça ?",
                "Chaque monde avait quelqu'un de seul. Plus maintenant.",
                "Bon… on fête ça avec un grand bol de ramen ?",
            },
            ["gaara"] = new[]
            {
                "Le sable s'apaise. Le Gardien aussi.",
                "Protéger les autres, c'est ce qui m'a rendu fort.",
                "Je rentre au village. On m'y attend.",
            },
            ["ichigo"] = new[]
            {
                "Ce Gardien ne voulait pas tuer. Il voulait savoir.",
                "Je me bats pour protéger, pas pour gagner.",
                "Bon. Je rentre avant qu'on s'inquiète.",
            },
            ["byakuya"] = new[]
            {
                "L'ordre est rétabli entre les mondes.",
                "Le Gardien s'est battu avec honneur. Je le salue.",
                "Les fissures seront scellées. Une à une.",
            },
            ["luffy"] = new[]
            {
                "Haha ! Ce Gardien de pierre est super costaud !",
                "Et si on l'invitait dans l'équipage ?",
                "Allez, cap sur la prochaine fissure ! J'ai faim !",
            },
            ["zoro"] = new[]
            {
                "Huit duels. Ma lame n'a pas tremblé.",
                "Le Gardien était fort. Le prochain le sera plus.",
                "… C'est par où, la sortie ?",
            },
        };

        /// <summary>Répliques de fin du personnage (liste vide s'il n'en a pas).</summary>
        public static IReadOnlyList<string> For(string characterId) =>
            characterId != null && _lines.TryGetValue(characterId, out string[] l) ? l : (IReadOnlyList<string>)new string[0];

        public static bool Has(string characterId) => characterId != null && _lines.ContainsKey(characterId);
    }
}
