using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    /// <summary>Records des modes et difficulté d'histoire dans le profil : règles et sérialisation.</summary>
    public class ModesProfileTests
    {
        [Test]
        public void ArcadeBest_IsKeptPerCharacter_AndOnlyRaised()
        {
            var r = new PlayerProfile().Modes;
            Assert.That(r.ArcadeBestFor(Roster.Goku), Is.EqualTo(0));
            Assert.That(r.SubmitArcadeScore(Roster.Goku, 12000, false), Is.True);
            Assert.That(r.SubmitArcadeScore(Roster.Goku, 9000, true), Is.False, "pas de record plus bas");
            Assert.That(r.SubmitArcadeScore(Roster.Naruto, 5000, false), Is.True);
            Assert.That(r.ArcadeBestFor(Roster.Goku), Is.EqualTo(12000));
            Assert.That(r.ArcadeBestFor(Roster.Naruto), Is.EqualTo(5000));
            Assert.That(r.ArcadeClears, Is.EqualTo(1));
            Assert.That(r.SubmitArcadeScore(Roster.Goku, 0, false), Is.False);
        }

        [Test]
        public void SurvivalBest_ComparesWinsThenDamage()
        {
            var r = new PlayerProfile().Modes;
            Assert.That(r.SubmitSurvival(Roster.Kevin, 0, 0), Is.False);
            Assert.That(r.SubmitSurvival(Roster.Kevin, 4, 3000), Is.True);
            Assert.That(r.SubmitSurvival(Roster.Luffy, 3, 9000), Is.False);
            Assert.That(r.SubmitSurvival(Roster.Luffy, 4, 3500), Is.True);
            Assert.That(r.SurvivalBestWins, Is.EqualTo(4));
            Assert.That(r.SurvivalBestDamage, Is.EqualTo(3500));
            Assert.That(r.SurvivalBestCharacter, Is.EqualTo(Roster.Luffy));
        }

        [Test]
        public void ModesAndDifficulty_SurviveASaveRoundTrip()
        {
            PlayerProfile p = PlayerProfile.CreateNew();
            p.Options.StoryDifficulty = StoryDifficulty.Hard;
            p.Modes.SubmitArcadeScore(Roster.Ichigo, 45210, true);
            p.Modes.SubmitArcadeScore(Roster.Kevin, 18000, false);
            p.Modes.SubmitSurvival(Roster.Zoro, 11, 14321);

            PlayerProfile back = ProfileSerializer.Deserialize(ProfileSerializer.Serialize(p));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Options.StoryDifficulty, Is.EqualTo(StoryDifficulty.Hard));
            Assert.That(back.Modes.ArcadeBestFor(Roster.Ichigo), Is.EqualTo(45210));
            Assert.That(back.Modes.ArcadeBestFor(Roster.Kevin), Is.EqualTo(18000));
            Assert.That(back.Modes.ArcadeClears, Is.EqualTo(1));
            Assert.That(back.Modes.SurvivalBestWins, Is.EqualTo(11));
            Assert.That(back.Modes.SurvivalBestDamage, Is.EqualTo(14321));
            Assert.That(back.Modes.SurvivalBestCharacter, Is.EqualTo(Roster.Zoro));
            Assert.That(ProfileSerializer.Serialize(back), Is.EqualTo(ProfileSerializer.Serialize(p)), "écriture stable");
        }

        [Test]
        public void OldSave_WithoutModesFields_LoadsWithDefaults()
        {
            const string old = "{\"version\":1,\"level\":3,\"totalXp\":0,\"options\":{\"vibration\":false}}";
            PlayerProfile p = ProfileSerializer.Deserialize(old);
            Assert.That(p, Is.Not.Null);
            Assert.That(p.Options.StoryDifficulty, Is.EqualTo(StoryDifficulty.Normal));
            Assert.That(p.Modes.ArcadeBestScores.Count, Is.EqualTo(0));
            Assert.That(p.Modes.SurvivalBestWins, Is.EqualTo(0));
            Assert.That(p.Modes.SurvivalBestCharacter, Is.Null);
        }

        [Test]
        public void CorruptModesValues_AreNormalized()
        {
            const string json = "{\"version\":1,\"options\":{\"storyDifficulty\":\"extreme\"}," +
                                "\"modes\":{\"arcadeBest\":{\"goku\":-5,\"naruto\":\"beaucoup\",\"luffy\":700},\"arcadeClears\":-3,\"survivalWins\":-1,\"survivalDamage\":-9}}";
            PlayerProfile p = ProfileSerializer.Deserialize(json);
            Assert.That(p.Options.StoryDifficulty, Is.EqualTo(StoryDifficulty.Normal));
            Assert.That(p.Modes.ArcadeBestFor(Roster.Goku), Is.EqualTo(0));
            Assert.That(p.Modes.ArcadeBestFor(Roster.Naruto), Is.EqualTo(0));
            Assert.That(p.Modes.ArcadeBestFor(Roster.Luffy), Is.EqualTo(700));
            Assert.That(p.Modes.ArcadeClears, Is.EqualTo(0));
            Assert.That(p.Modes.SurvivalBestWins, Is.EqualTo(0));
            Assert.That(p.Modes.SurvivalBestDamage, Is.EqualTo(0));
        }
    }
}
