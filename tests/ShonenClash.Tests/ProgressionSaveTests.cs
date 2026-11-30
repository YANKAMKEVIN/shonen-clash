using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    public class ProgressionSaveTests
    {
        static PlayerProfile RichProfile()
        {
            var p = PlayerProfile.CreateNew();
            p.Story.CurrentChapter = ChapterIds.Arc2Lanternes;
            p.GrantXp(XpCurve.TotalXpForLevel(18) + 13);
            p.TryUnlockSkill("noyau_frappe");
            p.TryUnlockSkill("esquive");
            p.TryUnlockSkill("souffle_aura");
            p.TryUnlockSkill("encre_doubles");
            p.TryUnlockSkill("pv_plus_1");
            p.GrantSkill("souffle_eclair");
            p.GrantSkill("maree_garde");
            p.EquipTechnique(2, "souffle_aura");
            p.Story.SetNextNodeIndex(3);
            p.Story.RecordVictory("prologue_c1", ComboGrade.S);
            p.Story.RecordVictory("prologue_boss", ComboGrade.C);
            p.Story.RecordVictory("arc1_ambre_c1", ComboGrade.A);
            p.Story.Completed = true;
            p.RecordBattle("arc2_lanternes_c1", new BattleResult(false, ComboGrade.D, 0f, AiLevel.Hard, 9));
            p.Options.VibrationEnabled = false;
            p.Options.ButtonScale = 1.15f;
            p.Options.SfxVolume = 0.35f;
            return p;
        }

        static void AssertSameProfile(PlayerProfile expected, PlayerProfile actual)
        {
            Assert.That(actual.Level, Is.EqualTo(expected.Level));
            Assert.That(actual.TotalXp, Is.EqualTo(expected.TotalXp));
            Assert.That(actual.CurrentXp, Is.EqualTo(expected.CurrentXp));
            Assert.That(actual.UnlockedSkills, Is.EqualTo(expected.UnlockedSkills));
            Assert.That(actual.EquippedTechniques, Is.EqualTo(expected.EquippedTechniques));
            Assert.That(actual.GrantedSkills, Is.EquivalentTo(expected.GrantedSkills));
            Assert.That(actual.SkillPointsAvailable, Is.EqualTo(expected.SkillPointsAvailable));
            Assert.That(actual.Story.CurrentChapter, Is.EqualTo(expected.Story.CurrentChapter));
            Assert.That(actual.Story.NextNodeIndex, Is.EqualTo(expected.Story.NextNodeIndex));
            Assert.That(actual.Story.Completed, Is.EqualTo(expected.Story.Completed));
            Assert.That(ToDict(actual.Story), Is.EquivalentTo(ToDict(expected.Story)));
            Assert.That(actual.Stats.BattlesPlayed, Is.EqualTo(expected.Stats.BattlesPlayed));
            Assert.That(actual.Stats.BattlesWon, Is.EqualTo(expected.Stats.BattlesWon));
            Assert.That(actual.Stats.BestCombo, Is.EqualTo(expected.Stats.BestCombo));
            Assert.That(actual.Options.VibrationEnabled, Is.EqualTo(expected.Options.VibrationEnabled));
            Assert.That(actual.Options.ButtonScale, Is.EqualTo(expected.Options.ButtonScale));
            Assert.That(actual.Options.SfxVolume, Is.EqualTo(expected.Options.SfxVolume));
        }

        static Dictionary<string, ComboGrade> ToDict(StoryProgress story)
        {
            var d = new Dictionary<string, ComboGrade>();
            foreach (KeyValuePair<string, ComboGrade> pair in story.BestRanks) d[pair.Key] = pair.Value;
            return d;
        }

        // ---------- Aller-retour ----------

        [Test]
        public void Full_round_trip_keeps_every_field()
        {
            PlayerProfile original = RichProfile();
            string json = ProfileSerializer.Serialize(original);
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile copy), Is.True);
            AssertSameProfile(original, copy);
            Assert.That(copy.EquippedTechniques[2], Is.EqualTo("souffle_aura"));
            Assert.That(copy.Story.GetBestRank("prologue_boss"), Is.EqualTo(ComboGrade.C));
        }

        [Test]
        public void Round_trip_of_a_new_profile_is_identical()
        {
            PlayerProfile original = PlayerProfile.CreateNew();
            PlayerProfile copy = ProfileSerializer.Deserialize(ProfileSerializer.Serialize(original));
            AssertSameProfile(original, copy);
        }

        [Test]
        public void Serialization_is_deterministic_and_stable_after_reload()
        {
            PlayerProfile original = RichProfile();
            string first = ProfileSerializer.Serialize(original);
            string second = ProfileSerializer.Serialize(original);
            string reloaded = ProfileSerializer.Serialize(ProfileSerializer.Deserialize(first));
            Assert.That(second, Is.EqualTo(first));
            Assert.That(reloaded, Is.EqualTo(first));
        }

        [Test]
        public void Json_carries_a_version_field()
        {
            string json = ProfileSerializer.Serialize(PlayerProfile.CreateNew());
            Assert.That(json, Does.Contain("\"version\":3"));
            Assert.That(ProfileSerializer.CurrentVersion, Is.EqualTo(3), "v3 : univers original");
        }

        [Test]
        public void Round_trip_keeps_special_characters_in_ids()
        {
            var p = PlayerProfile.CreateNew();
            p.Story.RecordVictory("combat \"spécial\"\\\n\t\u0001é", ComboGrade.B);
            PlayerProfile copy = ProfileSerializer.Deserialize(ProfileSerializer.Serialize(p));
            Assert.That(copy.Story.GetBestRank("combat \"spécial\"\\\n\t\u0001é"), Is.EqualTo(ComboGrade.B));
        }

        // ---------- Lecture tolérante ----------

        [Test]
        public void Partial_json_fills_missing_fields_with_defaults()
        {
            Assert.That(ProfileSerializer.TryDeserialize("{\"version\":1,\"level\":3,\"totalXp\":" + XpCurve.TotalXpForLevel(3) + "}", out PlayerProfile p), Is.True);
            Assert.That(p.Level, Is.EqualTo(3));
            Assert.That(p.UnlockedSkills, Is.EqualTo(new[] { "noyau_tir" }));
            Assert.That(p.GetEquippedTechnique(0), Is.EqualTo("noyau_tir"));
            Assert.That(p.Story.CurrentChapter, Is.EqualTo(ChapterIds.Prologue));
            Assert.That(p.Options.VibrationEnabled, Is.True);
            Assert.That(p.Options.ButtonScale, Is.EqualTo(1f));
        }

        [Test]
        public void Empty_object_gives_a_new_profile()
        {
            Assert.That(ProfileSerializer.TryDeserialize("{}", out PlayerProfile p), Is.True);
            AssertSameProfile(PlayerProfile.CreateNew(), p);
        }

        [Test]
        public void Unknown_fields_are_ignored_at_every_level()
        {
            const string json = "{\"version\":1,\"futur\":{\"a\":[1,2,{\"b\":null}]},\"level\":1,\"totalXp\":0,"
                + "\"story\":{\"chapter\":\"arc1_ambre\",\"nouveau\":true,\"bestRanks\":{\"x\":\"A\"}},"
                + "\"options\":{\"vibration\":false,\"inconnu\":\"?\"}}";
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile p), Is.True);
            Assert.That(p.Story.CurrentChapter, Is.EqualTo(ChapterIds.Arc1Ambre));
            Assert.That(p.Story.GetBestRank("x"), Is.EqualTo(ComboGrade.A));
            Assert.That(p.Options.VibrationEnabled, Is.False);
        }

        [Test]
        public void Missing_version_is_read_as_version_one()
        {
            Assert.That(ProfileSerializer.TryDeserialize("{\"level\":2,\"totalXp\":" + XpCurve.TotalXpForLevel(2) + "}", out PlayerProfile p), Is.True);
            Assert.That(p.Level, Is.EqualTo(2));
        }

        [Test]
        public void Newer_version_is_read_on_a_best_effort_basis()
        {
            Assert.That(ProfileSerializer.TryDeserialize("{\"version\":9,\"totalXp\":0,\"story\":{\"chapter\":\"final\"}}", out PlayerProfile p), Is.True);
            Assert.That(p.Story.CurrentChapter, Is.EqualTo(ChapterIds.Final));
        }

        [Test]
        public void Wrong_types_fall_back_to_defaults()
        {
            const string json = "{\"level\":\"dix\",\"totalXp\":true,\"unlockedSkills\":\"noyau_tir\",\"equipped\":{\"a\":1},"
                + "\"story\":[1,2],\"stats\":null,\"options\":{\"vibration\":\"oui\",\"buttonScale\":\"grand\"}}";
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile p), Is.True);
            AssertSameProfile(PlayerProfile.CreateNew(), p);
        }

        [Test]
        public void Out_of_range_values_are_corrected()
        {
            const string json = "{\"level\":99,\"totalXp\":-40,\"story\":{\"chapter\":\"nulle_part\",\"nextNode\":-3},"
                + "\"stats\":{\"battlesPlayed\":-1,\"bestCombo\":-9},"
                + "\"options\":{\"buttonScale\":9,\"sfxVolume\":-2}}";
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile p), Is.True);
            Assert.That(p.Story.CurrentChapter, Is.EqualTo(ChapterIds.Prologue));
            Assert.That(p.Story.NextNodeIndex, Is.EqualTo(0));
            Assert.That(p.Level, Is.EqualTo(5), "plafond du prologue");
            Assert.That(p.TotalXp, Is.GreaterThanOrEqualTo(XpCurve.TotalXpForLevel(40)), "l'XP rattrape le niveau annoncé");
            Assert.That(p.Stats.BattlesPlayed, Is.EqualTo(0));
            Assert.That(p.Stats.BestCombo, Is.EqualTo(0));
            Assert.That(p.Options.ButtonScale, Is.EqualTo(1.3f));
            Assert.That(p.Options.SfxVolume, Is.EqualTo(0f));
        }

        [Test]
        public void Invalid_skills_and_equipment_are_cleaned_up()
        {
            const string json = "{\"unlockedSkills\":[\"esquive\",\"esquive\",\"magie_noire\",42,null,\"souffle_aura\"],"
                + "\"equipped\":[\"souffle_aura\",\"esquive\",\"noyau_tir\"],\"story\":{\"chapter\":\"prologue\"}}";
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile p), Is.True);
            Assert.That(p.UnlockedSkills, Is.EqualTo(new[] { "noyau_tir", "esquive", "souffle_aura" }), "doublons, inconnues et non-chaînes retirés, noyau_tir garantie");
            Assert.That(p.GetEquippedTechnique(0), Is.EqualTo("souffle_aura"));
            Assert.That(p.GetEquippedTechnique(1), Is.Null, "esquive est un passif");
            Assert.That(p.GetEquippedTechnique(2), Is.Null, "3e emplacement encore verrouillé");
        }

        [Test]
        public void Equipped_duplicates_are_removed()
        {
            const string json = "{\"unlockedSkills\":[\"noyau_tir\"],\"equipped\":[\"noyau_tir\",\"noyau_tir\",null]}";
            PlayerProfile p = ProfileSerializer.Deserialize(json);
            Assert.That(p.GetEquippedTechnique(0), Is.EqualTo("noyau_tir"));
            Assert.That(p.GetEquippedTechnique(1), Is.Null);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("n'importe quoi")]
        [TestCase("{")]
        [TestCase("{\"level\":3")]
        [TestCase("{\"level\":3,}")]
        [TestCase("{\"level\" 3}")]
        [TestCase("[1,2,3]")]
        [TestCase("\"texte\"")]
        [TestCase("42")]
        [TestCase("null")]
        [TestCase("{\"a\":\"\\u12\"}")]
        [TestCase("{\"a\":1} suite")]
        [TestCase("{\"a\":tru}")]
        public void Corrupted_json_is_rejected(string json)
        {
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile p), Is.False);
            Assert.That(p, Is.Null);
            Assert.That(ProfileSerializer.Deserialize(json), Is.Null);
        }

        [Test]
        public void Null_text_is_rejected()
        {
            Assert.That(ProfileSerializer.TryDeserialize(null, out PlayerProfile _), Is.False);
        }

        [Test]
        public void Absurdly_deep_json_is_rejected_without_crashing()
        {
            string deep = new string('[', 5000) + new string(']', 5000);
            Assert.That(ProfileSerializer.TryDeserialize(deep, out PlayerProfile _), Is.False);
        }

        [Test]
        public void Reader_handles_whitespace_escapes_and_exponents()
        {
            Assert.That(MiniJsonReader.TryParse(" \n{ \"a\" : [ 1 , 2.5e1 , -3 ] , \"b\" : \"x\\u00e9\\n\" } \t", out object value), Is.True);
            var root = (Dictionary<string, object>)value;
            var list = (List<object>)root["a"];
            Assert.That(list[1], Is.EqualTo(25d));
            Assert.That(list[2], Is.EqualTo(-3d));
            Assert.That(root["b"], Is.EqualTo("x\u00e9\n"));
        }

        // ---------- Stockage et dépôt ----------

        [Test]
        public void In_memory_store_follows_the_contract()
        {
            var store = new InMemorySaveStore();
            Assert.That(store.Has("k"), Is.False);
            Assert.That(store.Load("k"), Is.Null);
            store.Save("k", "v");
            Assert.That(store.Has("k"), Is.True);
            Assert.That(store.Load("k"), Is.EqualTo("v"));
            store.Save("k", "w");
            Assert.That(store.Load("k"), Is.EqualTo("w"));
        }

        [Test]
        public void Repository_creates_a_new_profile_when_nothing_is_saved()
        {
            var store = new InMemorySaveStore();
            var repo = new ProfileRepository(store);
            ProfileLoadResult result = repo.Load();
            Assert.That(result.Status, Is.EqualTo(ProfileLoadStatus.Created));
            Assert.That(result.Profile.Level, Is.EqualTo(1));
            Assert.That(store.Count, Is.EqualTo(0), "charger ne sauvegarde rien");
        }

        [Test]
        public void Repository_saves_and_loads_under_profile_v1()
        {
            var store = new InMemorySaveStore();
            var repo = new ProfileRepository(store);
            PlayerProfile original = RichProfile();
            repo.Save(original);
            Assert.That(store.Has("profile_v1"), Is.True);

            ProfileLoadResult result = new ProfileRepository(store).Load();
            Assert.That(result.Status, Is.EqualTo(ProfileLoadStatus.Loaded));
            AssertSameProfile(original, result.Profile);
        }

        [Test]
        public void Repository_recovers_from_corruption_and_keeps_a_copy()
        {
            var store = new InMemorySaveStore();
            store.Save("profile_v1", "{ceci est cassé");
            var repo = new ProfileRepository(store);
            ProfileLoadResult result = repo.Load();
            Assert.That(result.Status, Is.EqualTo(ProfileLoadStatus.RecoveredFromCorruption));
            Assert.That(result.Profile.Level, Is.EqualTo(1));
            Assert.That(result.BackupKey, Is.Not.EqualTo("profile_v1"));
            Assert.That(store.Load(result.BackupKey), Is.EqualTo("{ceci est cassé"));
            Assert.That(store.Load("profile_v1"), Is.EqualTo("{ceci est cassé"), "la clé principale n'est écrasée que par une sauvegarde");

            repo.Save(result.Profile);
            Assert.That(repo.Load().Status, Is.EqualTo(ProfileLoadStatus.Loaded));
        }

        [Test]
        public void Repository_reset_writes_a_fresh_profile()
        {
            var store = new InMemorySaveStore();
            var repo = new ProfileRepository(store);
            repo.Save(RichProfile());
            PlayerProfile fresh = repo.Reset();
            Assert.That(fresh.Level, Is.EqualTo(1));
            ProfileLoadResult reloaded = repo.Load();
            Assert.That(reloaded.Status, Is.EqualTo(ProfileLoadStatus.Loaded));
            AssertSameProfile(PlayerProfile.CreateNew(), reloaded.Profile);
        }

        [Test]
        public void Repository_accepts_a_custom_key()
        {
            var store = new InMemorySaveStore();
            var repo = new ProfileRepository(store, "autre_profil");
            repo.Save(PlayerProfile.CreateNew());
            Assert.That(store.Has("autre_profil"), Is.True);
            Assert.That(store.Has("profile_v1"), Is.False);
        }
    }
}
