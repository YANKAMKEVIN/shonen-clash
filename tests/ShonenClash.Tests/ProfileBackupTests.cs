using System;
using NUnit.Framework;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    /// <summary>Sauvegarde corrompue : copie de la sauvegarde précédente, 3 copies corrompues datées, message au menu.</summary>
    public class ProfileBackupTests
    {
        static ProfileRepository Repo(InMemorySaveStore store, DateTime now) => new ProfileRepository(store, clock: () => now);

        [Test]
        public void Corrupted_save_is_restored_from_the_previous_good_one()
        {
            var store = new InMemorySaveStore();
            var repo = Repo(store, new DateTime(2026, 11, 23, 10, 0, 0, DateTimeKind.Utc));
            var profile = PlayerProfile.CreateNew();
            profile.GrantXp(500);
            repo.Save(profile);           // 1re sauvegarde : rien à copier
            profile.GrantXp(10);
            repo.Save(profile);           // la 1re part dans _prev
            store.Save("profile_v1", "{coupé net");

            ProfileLoadResult r = repo.Load();
            Assert.That(r.Status, Is.EqualTo(ProfileLoadStatus.RestoredFromBackup));
            Assert.That(r.Profile.TotalXp, Is.EqualTo(500), "la sauvegarde d'avant est rendue");
            Assert.That(r.Message, Does.Contain("restaurée"));
            Assert.That(store.Load(r.BackupKey), Is.EqualTo("{coupé net"));
            Assert.That(store.Load(r.BackupKey + ProfileRepository.DateSuffix), Is.EqualTo("2026-11-23T10:00:00Z"));
        }

        [Test]
        public void Without_a_good_copy_the_profile_is_reset_and_said_so()
        {
            var store = new InMemorySaveStore();
            store.Save("profile_v1", "{cassé");
            ProfileLoadResult r = Repo(store, DateTime.UtcNow).Load();
            Assert.That(r.Status, Is.EqualTo(ProfileLoadStatus.RecoveredFromCorruption));
            Assert.That(r.Message, Does.Contain("réinitialisé"));
            Assert.That(new ProfileLoadResult(r.Profile, ProfileLoadStatus.Loaded, null).Message, Is.Empty);
        }

        [Test]
        public void A_corrupted_main_save_never_overwrites_the_good_copy()
        {
            var store = new InMemorySaveStore();
            var repo = Repo(store, DateTime.UtcNow);
            var p = PlayerProfile.CreateNew();
            p.GrantXp(300);
            repo.Save(p);
            repo.Save(p);
            store.Save("profile_v1", "{cassé");
            repo.Save(PlayerProfile.CreateNew()); // la clé principale illisible ne remplace pas la bonne copie
            Assert.That(ProfileSerializer.TryDeserialize(store.Load(repo.PreviousKey), out PlayerProfile prev), Is.True);
            Assert.That(prev.TotalXp, Is.EqualTo(300));
        }

        [Test]
        public void Three_dated_corrupt_copies_rotate()
        {
            var store = new InMemorySaveStore();
            for (int i = 1; i <= 4; i++)
            {
                store.Save("profile_v1", "{casse n" + i);
                Repo(store, new DateTime(2026, 11, i, 8, 0, 0, DateTimeKind.Utc)).Load();
            }
            var repo = new ProfileRepository(store);
            Assert.That(store.Load(repo.CorruptKey(1)), Is.EqualTo("{casse n4"));
            Assert.That(store.Load(repo.CorruptKey(2)), Is.EqualTo("{casse n3"));
            Assert.That(store.Load(repo.CorruptKey(3)), Is.EqualTo("{casse n2"), "la plus ancienne (n1) est sortie");
            Assert.That(store.Load(repo.CorruptKey(3) + ProfileRepository.DateSuffix), Is.EqualTo("2026-11-02T08:00:00Z"));
            Assert.That(store.Has(repo.CorruptKey(4)), Is.False);
        }

        [Test]
        public void Reading_the_same_corrupt_content_again_does_not_push_out_older_copies()
        {
            var store = new InMemorySaveStore();
            store.Save("profile_v1", "{a");
            Repo(store, DateTime.UtcNow).Load();
            store.Save("profile_v1", "{b");
            Repo(store, DateTime.UtcNow).Load();
            Repo(store, DateTime.UtcNow).Load(); // relancé sans avoir sauvegardé
            var repo = new ProfileRepository(store);
            Assert.That(store.Load(repo.CorruptKey(1)), Is.EqualTo("{b"));
            Assert.That(store.Load(repo.CorruptKey(2)), Is.EqualTo("{a"));
        }
    }
}
