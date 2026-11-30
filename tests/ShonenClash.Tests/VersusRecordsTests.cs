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
            v.Record("goku", "naruto", 1);
            v.Record("goku", "naruto", -1);
            v.Record("goku", "zoro", 1);
            v.Record("luffy", "goku", 0);
            Assert.That(v.For("goku").Wins, Is.EqualTo(2));
            Assert.That(v.For("goku").Losses, Is.EqualTo(1));
            Assert.That(v.For("goku").WinRate, Is.EqualTo(2f / 3f).Within(1e-5f));
            Assert.That(v.Against("goku", "naruto").Played, Is.EqualTo(2));
            Assert.That(v.Against("goku", "zoro").Wins, Is.EqualTo(1));
            Assert.That(v.For("luffy").Draws, Is.EqualTo(1));
            Assert.That(v.Total.Played, Is.EqualTo(4));
            CollectionAssert.AreEqual(new[] { "goku", "luffy" }, v.Characters);
            CollectionAssert.AreEqual(new[] { "naruto", "zoro" }, v.OpponentsOf("goku"));
            Assert.That(v.For("inconnu").Played, Is.Zero);
        }

        [Test]
        public void Versus_stats_survive_a_save()
        {
            var p = PlayerProfile.CreateNew();
            p.Versus.Record("ichigo", "byakuya", 1);
            p.Versus.Record("ichigo", "byakuya", 1);
            p.Versus.Record("ichigo", "gaara", -1);
            Assert.That(ProfileSerializer.TryDeserialize(ProfileSerializer.Serialize(p), out PlayerProfile back), Is.True);
            Assert.That(back.Versus.For("ichigo").Wins, Is.EqualTo(2));
            Assert.That(back.Versus.For("ichigo").Losses, Is.EqualTo(1));
            Assert.That(back.Versus.Against("ichigo", "byakuya").Wins, Is.EqualTo(2));
            Assert.That(back.Versus.Against("ichigo", "gaara").Losses, Is.EqualTo(1));
        }

        [Test]
        public void A_version_1_profile_is_migrated_with_empty_versus_stats()
        {
            string v1 = "{\"version\":1,\"level\":4,\"totalXp\":1200,\"stats\":{\"battlesPlayed\":7,\"battlesWon\":5,\"bestCombo\":9}}";
            Assert.That(ProfileSerializer.TryDeserialize(v1, out PlayerProfile p), Is.True);
            Assert.That(p.Stats.BattlesWon, Is.EqualTo(5), "les stats d'histoire sont gardées");
            Assert.That(p.Versus.Total.Played, Is.Zero);
            Assert.That(ProfileSerializer.Serialize(p), Does.Contain("\"version\":2").And.Contain("\"versus\":{}"));
        }

        [Test]
        public void Damaged_versus_entries_are_ignored_or_clamped()
        {
            string json = "{\"version\":2,\"versus\":{\"goku\":{\"w\":-4,\"l\":2,\"d\":\"x\",\"vs\":{\"naruto\":[1,2],\"zoro\":[1,0,0],\"x\":5}},\"bad\":3}}";
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile p), Is.True);
            Assert.That(p.Versus.For("goku").Wins, Is.Zero, "valeur négative ramenée à 0");
            Assert.That(p.Versus.For("goku").Losses, Is.EqualTo(2));
            Assert.That(p.Versus.Against("goku", "naruto").Played, Is.Zero, "tableau incomplet ignoré");
            Assert.That(p.Versus.Against("goku", "zoro").Wins, Is.EqualTo(1));
            Assert.That(p.Versus.For("bad").Played, Is.Zero);
        }
    }
}
