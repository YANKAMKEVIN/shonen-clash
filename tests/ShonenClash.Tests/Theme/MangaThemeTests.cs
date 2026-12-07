using System.Linq;
using NUnit.Framework;
using ShonenClash.Game.Theme;

namespace ShonenClash.Tests.Theme
{
    /// <summary>Identité « planche de manga » : palette imposée, contrastes WCAG, vocabulaire et glyphes de la police de titre.</summary>
    public class MangaThemeTests
    {
        [Test]
        public void Palette_is_exactly_the_four_colours_of_the_art_direction()
        {
            CollectionAssert.AreEqual(new[] { "#FFFFFF", "#111111", "#F23D3D", "#FFD400" }, MangaPalette.Colors.Select(c => c.Hex).ToArray());
        }

        [Test]
        public void Hex_round_trips()
        {
            Assert.AreEqual(MangaPalette.Red, Rgb.FromHex("f23d3d"));
            Assert.AreEqual("#F23D3D", Rgb.FromHex("#F23D3D").Hex);
            Assert.Throws<System.FormatException>(() => Rgb.FromHex("#FFF"));
        }

        [Test]
        public void Contrast_matches_the_wcag_reference_values()
        {
            Assert.AreEqual(21.0, MangaPalette.Contrast(new Rgb(0, 0, 0), new Rgb(255, 255, 255)), 0.01);
            Assert.AreEqual(1.0, MangaPalette.Contrast(MangaPalette.Red, MangaPalette.Red), 1e-9);
            Assert.AreEqual(MangaPalette.Contrast(MangaPalette.Ink, MangaPalette.Paper), MangaPalette.Contrast(MangaPalette.Paper, MangaPalette.Ink), 1e-12);
        }

        [Test]
        public void Tones_are_ink_on_paper_not_new_hues()
        {
            foreach (Rgb tone in new[] { MangaPalette.ToneLight, MangaPalette.ToneMid, MangaPalette.InkSoft, MangaPalette.PaperSoft })
            {
                Assert.AreEqual(tone.R, tone.G, tone.Hex);
                Assert.AreEqual(tone.G, tone.B, tone.Hex);
                Assert.That(tone.R, Is.InRange(MangaPalette.Ink.R, MangaPalette.Paper.R), tone.Hex);
            }
        }

        [TestCase(MangaRole.Paper)]
        [TestCase(MangaRole.Ink)]
        [TestCase(MangaRole.Red)]
        [TestCase(MangaRole.Yellow)]
        [TestCase(MangaRole.Tone)]
        public void Text_on_every_surface_reaches_body_contrast(MangaRole role)
        {
            Rgb fill = MangaPalette.Fill(role);
            Assert.That(MangaPalette.Contrast(MangaPalette.TextOn(role), fill), Is.GreaterThanOrEqualTo(MangaPalette.BodyContrast), role.ToString());
            Assert.That(MangaPalette.Contrast(MangaPalette.SoftTextOn(fill), fill), Is.GreaterThanOrEqualTo(MangaPalette.BodyContrast), role + " (secondaire)");
        }

        [Test]
        public void Red_and_yellow_take_ink_text()
        {
            Assert.AreEqual(MangaPalette.Ink, MangaPalette.TextOn(MangaRole.Red));
            Assert.AreEqual(MangaPalette.Ink, MangaPalette.TextOn(MangaRole.Yellow));
            Assert.AreEqual(MangaPalette.Paper, MangaPalette.TextOn(MangaRole.Ink));
        }

        [Test]
        public void Red_lettering_on_paper_is_reserved_for_large_titles()
        {
            double c = MangaPalette.Contrast(MangaPalette.Red, MangaPalette.Paper);
            Assert.That(c, Is.GreaterThanOrEqualTo(MangaPalette.LargeContrast));
            Assert.That(c, Is.LessThan(MangaPalette.BodyContrast), "si le rouge passait le seuil du texte courant, la règle des gros titres serait inutile");
        }

        [Test]
        public void Each_fighter_has_one_distinct_accent()
        {
            Assert.AreEqual(MangaPalette.Red, MangaPalette.FighterColor(0));
            Assert.AreEqual(MangaPalette.Yellow, MangaPalette.FighterColor(1));
            Assert.That(MangaPalette.Contrast(MangaPalette.FighterColor(0), MangaPalette.Ink), Is.GreaterThanOrEqualTo(MangaPalette.LargeContrast));
            Assert.That(MangaPalette.Contrast(MangaPalette.FighterColor(1), MangaPalette.Ink), Is.GreaterThanOrEqualTo(MangaPalette.LargeContrast));
        }

        [TestCase(0.97, 0.36, 0.14, MangaRole.Red)]     // ancien orange d'accent
        [TestCase(0.86, 0.17, 0.22, MangaRole.Red)]     // danger
        [TestCase(1.00, 0.82, 0.25, MangaRole.Yellow)]  // ancien doré
        [TestCase(0.25, 0.78, 0.38, MangaRole.Yellow)]  // succès
        [TestCase(0.22, 0.25, 0.40, MangaRole.Paper)]   // neutre bleuté
        [TestCase(0.25, 0.85, 1.00, MangaRole.Paper)]   // cyan
        [TestCase(0.55, 0.28, 0.85, MangaRole.Paper)]   // violet
        [TestCase(0.04, 0.05, 0.10, MangaRole.Ink)]     // encre
        public void Legacy_colours_map_to_a_palette_role(double r, double g, double b, MangaRole expected)
        {
            Assert.AreEqual(expected, MangaPalette.RoleOf(r, g, b));
        }

        [Test]
        public void The_main_verb_is_not_play()
        {
            Assert.AreEqual("COMBATTRE !", MangaVocabulary.FightVerb);
            foreach (string label in MangaVocabulary.DisplayTexts)
                StringAssert.DoesNotContain("JOUER", label);
        }

        [Test]
        public void Button_labels_fit_their_cases()
        {
            foreach (string label in MangaVocabulary.ButtonLabels)
                Assert.That(label.Length, Is.LessThanOrEqualTo(MangaVocabulary.MaxButtonLength), label);
        }

        [Test]
        public void Display_texts_use_only_glyphs_of_the_title_font()
        {
            foreach (string text in MangaVocabulary.DisplayTexts)
                foreach (char c in text)
                    Assert.That(MangaVocabulary.DisplayGlyphs.IndexOf(c), Is.GreaterThanOrEqualTo(0), "glyphe absent de Reggae One : « " + c + " » dans « " + text + " »");
        }

        [Test]
        public void French_accents_are_covered_by_the_title_font()
        {
            foreach (char c in "ÀÂÇÉÈÊËÎÏÔŒÙÛÜàâçéèêëîïôœùûü«»’…")
                Assert.That(MangaVocabulary.DisplayGlyphs.IndexOf(c), Is.GreaterThanOrEqualTo(0), c.ToString());
        }

        static string EmbeddedFont(string file)
        {
            var dir = new System.IO.DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "Assets", "ShonenClash"))) dir = dir.Parent;
            Assert.IsNotNull(dir, "racine du dépôt introuvable");
            return System.IO.Path.Combine(dir.FullName, "Assets", "ShonenClash", "Resources", "Fonts", file);
        }

        [Test]
        public void Declared_glyphs_really_exist_in_the_embedded_title_font()
        {
            var cmap = TrueTypeCmap.CodePoints(EmbeddedFont("ReggaeOne-Regular.ttf"));
            foreach (char c in MangaVocabulary.DisplayGlyphs)
                Assert.That(cmap.Contains(c), "Reggae One n'a pas de glyphe pour « " + c + " » (U+" + ((int)c).ToString("X4") + ")");
        }

        [Test]
        public void Title_font_ships_with_its_licence()
        {
            string licence = System.IO.File.ReadAllText(EmbeddedFont("ReggaeOne-OFL.txt"));
            StringAssert.Contains("SIL Open Font License", licence);
        }

        [Test]
        public void No_em_dash_in_visible_texts()
        {
            foreach (string text in MangaVocabulary.DisplayTexts)
                StringAssert.DoesNotContain("—", text);
        }

        [Test]
        public void Display_texts_are_uppercase_lettering()
        {
            foreach (string text in MangaVocabulary.DisplayTexts)
                Assert.AreEqual(text.ToUpperInvariant(), text);
        }

        [Test]
        public void The_big_case_keeps_the_verb_and_names_where_it_leads()
        {
            Assert.AreNotEqual(MangaVocabulary.FightVerb, MangaVocabulary.QuickFight);
            CollectionAssert.Contains(MangaVocabulary.ButtonLabels, MangaVocabulary.QuickFight);
            CollectionAssert.Contains(MangaVocabulary.DisplayTexts, MangaVocabulary.StoryStart);
        }
    }
}
