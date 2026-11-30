using NUnit.Framework;
using ShonenClash.Core.Modes;

namespace ShonenClash.Tests
{
    public class ArcadeEndingsTests
    {
        [Test]
        public void Every_arcade_character_has_two_or_three_short_lines()
        {
            foreach (string id in ArcadeLadder.PlayableIds())
            {
                Assert.That(ArcadeEndings.Has(id), Is.True, id);
                var lines = ArcadeEndings.For(id);
                Assert.That(lines.Count, Is.InRange(2, 3), id);
                foreach (string l in lines)
                {
                    Assert.That(l, Is.Not.Empty, id);
                    Assert.That(l.Length, Is.LessThanOrEqualTo(ArcadeEndings.MaxLineChars), $"{id} : « {l} »");
                    Assert.That(l, Does.Not.Contain("  "), id);
                }
            }
            Assert.That(ArcadeEndings.For("inconnu"), Is.Empty);
            Assert.That(ArcadeEndings.For(null), Is.Empty);
        }
    }
}
