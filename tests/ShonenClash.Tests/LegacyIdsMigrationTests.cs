using System.Linq;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    /// <summary>Migration v2 → v3 : une sauvegarde de la version sous licence se relit dans l'univers original.</summary>
    public class LegacyIdsMigrationTests
    {
        const string V2Save = "{\"version\":2,\"level\":6,\"totalXp\":0," +
            "\"unlockedSkills\":[\"noyau_tir\",\"esquive\",\"ki_teleport\",\"ki_aura\",\"ninja_clones\"]," +
            "\"grantedSkills\":[\"haki_garde\"]," +
            "\"equipped\":[\"noyau_tir\",\"ki_aura\",null]," +
            "\"story\":{\"chapter\":\"arc2_naruto\",\"nextNode\":3,\"completed\":false,\"bestRanks\":{\"arc1_boss\":\"S\"}}," +
            "\"modes\":{\"arcadeBest\":{\"goku\":4200,\"zoro\":3100},\"survivalCharacter\":\"luffy\"}," +
            "\"recent\":[{\"mode\":\"versus\",\"me\":\"ichigo\",\"vs\":\"byakuya\",\"result\":1,\"seconds\":40,\"combo\":7,\"date\":\"\"}]," +
            "\"versus\":{\"goku\":{\"w\":3,\"l\":1,\"d\":0,\"vs\":{\"naruto\":[2,1,0],\"gaara\":[1,0,0]}}}}";

        [Test]
        public void A_v2_save_is_rewritten_with_the_original_ids()
        {
            Assert.That(ProfileSerializer.TryDeserialize(V2Save, out PlayerProfile p), Is.True);
            Assert.That(p.UnlockedSkills, Does.Contain("souffle_eclair").And.Contain("souffle_aura").And.Contain("encre_doubles"));
            Assert.That(p.UnlockedSkills, Has.None.EqualTo("ki_teleport"));
            Assert.That(p.GetEquippedTechnique(1), Is.EqualTo("souffle_aura"));
            Assert.That(p.Story.CurrentChapter, Is.EqualTo(ChapterIds.Arc2Lanternes));
            Assert.That(p.Story.NextNodeIndex, Is.EqualTo(3));
            Assert.That(p.Modes.ArcadeBestFor(Roster.Sora), Is.EqualTo(4200));
            Assert.That(p.Modes.ArcadeBestFor(Roster.Ilan), Is.EqualTo(3100));
            Assert.That(p.Recent.Items[0].Character, Is.EqualTo(Roster.Ren));
            Assert.That(p.Recent.Items[0].Opponent, Is.EqualTo(Roster.Liora));
            Assert.That(p.Versus.For(Roster.Sora).Wins, Is.EqualTo(3));
            Assert.That(p.Versus.Against(Roster.Sora, Roster.Mio).Played, Is.EqualTo(3));
            Assert.That(p.Versus.Against(Roster.Sora, Roster.Tessa).Wins, Is.EqualTo(1));
        }

        [Test]
        public void A_migrated_save_holds_no_legacy_id()
        {
            Assert.That(ProfileSerializer.TryDeserialize(V2Save, out PlayerProfile p), Is.True);
            string json = ProfileSerializer.Serialize(p);
            foreach (string legacy in LegacyIds.Map.Keys)
                Assert.That(json, Does.Not.Contain("\"" + legacy + "\""), legacy);
        }

        static readonly string[] Titles = { "Rival de l'Abbesse", "Pas du sonneur", "Capitaine des courants" };
        static readonly string[] Arenas = { "cimes_ambre", "val_lanternes", "cite_cloches", "archipel_marees" };

        [Test]
        public void Every_new_id_exists_in_the_game()
        {
            foreach (var pair in LegacyIds.Map)
            {
                string id = pair.Value;
                bool known = Roster.TryGet(id, out _) || Roster.FindTechnique(id) != null || ChapterIds.IndexOf(id) >= 0
                    || SkillTree.Get(id) != null || Arenas.Contains(id) || id.StartsWith("arc")
                    || ShonenClash.Core.Story.ChallengeCatalog.Get(id) != null || Titles.Contains(id);
                Assert.That(known, Is.True, pair.Key + " → " + id);
            }
            Assert.That(LegacyIds.Upgrade("noyau_tir"), Is.EqualTo("noyau_tir"));
            Assert.That(LegacyIds.Upgrade(null), Is.Null);
        }
    }
}
