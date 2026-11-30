using System.Collections.Generic;

namespace ShonenClash.Core.Ux
{
    /// <summary>Une ligne de crédits : ce qui est crédité, son auteur et ses conditions.</summary>
    public sealed class CreditEntry
    {
        public string Section { get; }
        public string Title { get; }
        public string Author { get; }
        public string License { get; }
        public string Url { get; }
        /// <summary>Dossier de modèle crédité (<c>CharacterModels.All</c>, ex. « VRoid/goku »), vide sinon.</summary>
        public string ModelFolder { get; }

        public CreditEntry(string section, string title, string author, string license, string url = "", string modelFolder = "")
        {
            Section = section;
            Title = title;
            Author = author;
            License = license;
            Url = url ?? "";
            ModelFolder = modelFolder ?? "";
        }

        /// <summary>Ligne affichée : « Titre — Auteur (licence) ».</summary>
        public string Line => string.IsNullOrEmpty(License) ? $"{Title} — {Author}" : $"{Title} — {Author} ({License})";
    }

    /// <summary>
    /// Crédits du jeu (écran CRÉDITS des options), en données pures. Les attributions exigées par les licences des assets
    /// tiers (docs/tech/assets.md) y sont toutes : un test vérifie que chaque modèle VRoid de <c>CharacterModels</c> a la sienne.
    /// Ajouter un modèle tiers = ajouter sa ligne ici avec son dossier.
    /// </summary>
    public static class Credits
    {
        public const string SectionGame = "Jeu";
        public const string SectionModels = "Modèles 3D";
        public const string SectionAnimations = "Animations";
        public const string SectionFonts = "Polices";
        public const string SectionTools = "Outils";
        public const string SectionLicences = "Univers";

        static readonly CreditEntry[] _all =
        {
            new CreditEntry(SectionGame, "Shonen Clash", "Kevin", "fan game personnel, non commercial, non distribué"),
            new CreditEntry(SectionModels, "Kevin Hoshino", "Kevin (VRoid Studio)", "modèle original", "", "VRoid/kevin"),
            new CreditEntry(SectionModels, "Goku [dragon ball]", "Aluria Casoru", "VRoid Hub, attribution requise",
                "https://hub.vroid.com/en/characters/4878225170159878895/models/8251722306431448087", "VRoid/goku"),
            new CreditEntry(SectionModels, "Seed-san (modèle d'essai)", "VirtualCast, Inc.", "VRM Public License 1.0",
                "https://github.com/vrm-c/vrm-specification", "VRoid/seed"),
            new CreditEntry(SectionModels, "Personnages provisoires (Y Bot, Vanguard, Ninja…)", "Mixamo, Adobe", "conditions d'utilisation Mixamo",
                "https://www.mixamo.com"),
            new CreditEntry(SectionAnimations, "Animations de combat", "Mixamo, Adobe", "conditions d'utilisation Mixamo", "https://www.mixamo.com"),
            new CreditEntry(SectionFonts, "Bangers", "Vernon Adams, The Bangers Project Authors", "SIL Open Font License 1.1",
                "https://github.com/google/fonts/tree/main/ofl/bangers"),
            new CreditEntry(SectionTools, "Moteur", "Unity Technologies", "Unity 6"),
            new CreditEntry(SectionTools, "Musique et effets sonores", "synthétisés par le jeu", ""),
            new CreditEntry(SectionLicences, "Dragon Ball", "Akira Toriyama, Bird Studio / Shueisha", "personnages utilisés sans affiliation"),
            new CreditEntry(SectionLicences, "Naruto", "Masashi Kishimoto / Shueisha", "personnages utilisés sans affiliation"),
            new CreditEntry(SectionLicences, "Bleach", "Tite Kubo / Shueisha", "personnages utilisés sans affiliation"),
            new CreditEntry(SectionLicences, "One Piece", "Eiichiro Oda / Shueisha", "personnages utilisés sans affiliation"),
        };

        public static IReadOnlyList<CreditEntry> All => _all;

        /// <summary>Crédit d'un dossier de modèle (null s'il n'y en a pas).</summary>
        public static CreditEntry ForModel(string folder)
        {
            foreach (var c in _all) if (c.ModelFolder == folder) return c;
            return null;
        }

        /// <summary>Sections dans l'ordre d'affichage, chacune avec ses lignes.</summary>
        public static IReadOnlyList<KeyValuePair<string, List<string>>> Sections()
        {
            var result = new List<KeyValuePair<string, List<string>>>();
            foreach (var c in _all)
            {
                int i = result.FindIndex(p => p.Key == c.Section);
                if (i < 0) { result.Add(new KeyValuePair<string, List<string>>(c.Section, new List<string>())); i = result.Count - 1; }
                result[i].Value.Add(c.Line);
            }
            return result;
        }
    }
}
