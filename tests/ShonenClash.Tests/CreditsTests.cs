using NUnit.Framework;
using ShonenClash.Core.Ux;
using ShonenClash.EditorTools;

namespace ShonenClash.Tests
{
    public class CreditsTests
    {
        [Test]
        public void Every_vroid_model_has_its_credit()
        {
            foreach (var (folder, _, ids) in CharacterModels.All)
            {
                if (!CharacterModels.IsVroid(folder)) continue;
                CreditEntry c = Credits.ForModel(folder);
                Assert.That(c, Is.Not.Null, $"{folder} ({string.Join(",", ids)}) n'a pas de crédit");
                Assert.That(c.Author, Is.Not.Empty);
            }
        }

        [Test]
        public void Required_attributions_are_present()
        {
            Assert.That(Credits.ForModel("VRoid/goku").Author, Is.EqualTo("Aluria Casoru"), "attribution exigée par le modèle");
            bool bangers = false, mixamo = false;
            foreach (var c in Credits.All)
            {
                if (c.Title == "Bangers" && c.License.Contains("Open Font License")) bangers = true;
                if (c.Author.Contains("Mixamo")) mixamo = true;
            }
            Assert.That(bangers, Is.True);
            Assert.That(mixamo, Is.True);
        }

        [Test]
        public void Sections_keep_their_order_and_lines()
        {
            var sections = Credits.Sections();
            Assert.That(sections[0].Key, Is.EqualTo(Credits.SectionGame));
            Assert.That(sections.Count, Is.EqualTo(6));
            Assert.That(Credits.ForModel("VRoid/goku").Line, Does.Contain("Aluria Casoru"));
            foreach (var c in Credits.All) Assert.That(c.Line.Length, Is.LessThan(140), c.Title);
        }
    }
}
