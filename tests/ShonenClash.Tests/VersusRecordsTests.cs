using NUnit.Framework;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    public class VersusRecordsTests
    {
        [Test]
        public void Records_per_character_and_per_opponent()
        {
            var v = new VersusRecords();
            v.Record("sora", "mio", 1);
            v.Record("sora", "mio", -1);
            v.Record("sora", "ilan", 1);
            v.Record("brakka", "sora", 0);
            Assert.That(v.For("sora").Wins, Is.EqualTo(2));
            Assert.That(v.For("sora").Losses, Is.EqualTo(1));
            Assert.That(v.For("sora").WinRate, Is.EqualTo(2f / 3f).Within(1e-5f));
            Assert.That(v.Against("sora", "mio").Played, Is.EqualTo(2));
            Assert.That(v.Against("sora", "ilan").Wins, Is.EqualTo(1));
            Assert.That(v.For("brakka").Draws, Is.EqualTo(1));
            Assert.That(v.Total.Played, Is.EqualTo(4));
            CollectionAssert.AreEqual(new[] { "brakka", "sora" }, v.Characters);
            CollectionAssert.AreEqual(new[] { "ilan", "mio" }, v.OpponentsOf("sora"));
            Assert.That(v.For("inconnu").Played, Is.Zero);
        }

        [Test]
        public void Versus_stats_survive_a_save()
        {
            var p = PlayerProfile.CreateNew();
            p.Versus.Record("ren", "liora", 1);
            p.Versus.Record("ren", "liora", 1);
            p.Versus.Record("ren", "tessa", -1);
            Assert.That(ProfileSerializer.TryDeserialize(ProfileSerializer.Serialize(p), out PlayerProfile back), Is.True);
            Assert.That(back.Versus.For("ren").Wins, Is.EqualTo(2));
            Assert.That(back.Versus.For("ren").Losses, Is.EqualTo(1));
            Assert.That(back.Versus.Against("ren", "liora").Wins, Is.EqualTo(2));
            Assert.That(back.Versus.Against("ren", "tessa").Losses, Is.EqualTo(1));
        }

        [Test]
        public void A_version_1_profile_is_migrated_with_empty_versus_stats()
        {
            string v1 = "{\"version\":1,\"level\":4,\"totalXp\":1200,\"stats\":{\"battlesPlayed\":7,\"battlesWon\":5,\"bestCombo\":9}}";
            Assert.That(ProfileSerializer.TryDeserialize(v1, out PlayerProfile p), Is.True);
            Assert.That(p.Stats.BattlesWon, Is.EqualTo(5), "les stats d'histoire sont gardées");
            Assert.That(p.Versus.Total.Played, Is.Zero);
            Assert.That(ProfileSerializer.Serialize(p), Does.Contain("\"version\":3").And.Contain("\"versus\":{}"));
        }

        [Test]
        public void Damaged_versus_entries_are_ignored_or_clamped()
        {
            string json = "{\"version\":2,\"versus\":{\"sora\":{\"w\":-4,\"l\":2,\"d\":\"x\",\"vs\":{\"mio\":[1,2],\"ilan\":[1,0,0],\"x\":5}},\"bad\":3}}";
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile p), Is.True);
            Assert.That(p.Versus.For("sora").Wins, Is.Zero, "valeur négative ramenée à 0");
            Assert.That(p.Versus.For("sora").Losses, Is.EqualTo(2));
            Assert.That(p.Versus.Against("sora", "mio").Played, Is.Zero, "tableau incomplet ignoré");
            Assert.That(p.Versus.Against("sora", "ilan").Wins, Is.EqualTo(1));
            Assert.That(p.Versus.For("bad").Played, Is.Zero);
        }
    }
}
