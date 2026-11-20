using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Affiche du combat de l'écran de chargement (Core/Ux/FightPoster).</summary>
    public class UxFightPosterTests
    {
        [Test]
        public void Side_UsesTheRosterName_InCapitals_AndItsEnergyColor()
        {
            CharacterData kevin = Roster.Get(Roster.Kevin);
            PosterSide s = FightPoster.Side(Roster.Kevin, null);
            Assert.That(s.Name, Is.EqualTo(kevin.DisplayName.ToUpperInvariant()));
            Assert.That(s.Color.R, Is.InRange(0f, 1f));
            Assert.That(s.Color.G, Is.InRange(0f, 1f));
            Assert.That(s.Color.B, Is.InRange(0f, 1f));
        }

        [Test]
        public void Side_PrefersTheDisplayNameOfTheMode()
        {
            Assert.That(FightPoster.Side(Roster.Kevin, "Écho de Kevin").Name, Is.EqualTo("ÉCHO DE KEVIN"));
        }

        [Test]
        public void Side_ToleratesAnUnknownOrMissingFighter()
        {
            Assert.That(FightPoster.Side("inconnu", null).Name, Is.EqualTo("INCONNU"));
            Assert.That(FightPoster.Side(null, null).Name, Is.Empty);
        }

        [Test]
        public void EveryRosterName_GetsAFontSizeThatFitsItsHalfOfThePoster()
        {
            foreach (CharacterData c in Roster.Playable)
            {
                string name = FightPoster.Side(c.Id, null).Name;
                int size = FightPoster.NameFontSize(name);
                // Largeur approchée d'un texte gras italique : 0,62 × taille par caractère ; un côté d'affiche fait ~690 px.
                Assert.That(name.Length * size * 0.62f, Is.LessThan(760f), name);
            }
            Assert.That(FightPoster.NameFontSize("GOKU"), Is.GreaterThan(FightPoster.NameFontSize("GARDIEN DU NOYAU")));
            Assert.That(FightPoster.NameFontSize(null), Is.GreaterThan(0));
        }

        [Test]
        public void Tips_Rotate_WithoutImmediateRepeat_AndFitOneLine()
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < FightPoster.TipCount; i++)
            {
                string tip = FightPoster.Tip(i);
                Assert.That(tip, Is.Not.Empty);
                Assert.That(tip.Length, Is.LessThanOrEqualTo(70), tip);
                Assert.That(seen.Add(tip), Is.True, "astuce en double : " + tip);
                Assert.That(FightPoster.Tip(i + 1), Is.Not.EqualTo(tip));
            }
            Assert.That(FightPoster.Tip(FightPoster.TipCount), Is.EqualTo(FightPoster.Tip(0)));
            Assert.That(FightPoster.Tip(-1), Is.EqualTo(FightPoster.Tip(FightPoster.TipCount - 1)));
        }
    }
}
