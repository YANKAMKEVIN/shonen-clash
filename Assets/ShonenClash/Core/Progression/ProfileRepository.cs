using System;

namespace ShonenClash.Core.Progression
{
    public enum ProfileLoadStatus
    {
        /// <summary>Profil lu normalement.</summary>
        Loaded,
        /// <summary>Rien de sauvegardé : profil neuf.</summary>
        Created,
        /// <summary>Contenu illisible : profil neuf, ancien contenu conservé sous <see cref="ProfileLoadResult.BackupKey"/>.</summary>
        RecoveredFromCorruption,
    }

    public readonly struct ProfileLoadResult
    {
        public PlayerProfile Profile { get; }
        public ProfileLoadStatus Status { get; }
        /// <summary>Clé où a été copié le contenu corrompu (seulement si <see cref="Status"/> = RecoveredFromCorruption).</summary>
        public string BackupKey { get; }

        public ProfileLoadResult(PlayerProfile profile, ProfileLoadStatus status, string backupKey)
        {
            Profile = profile;
            Status = status;
            BackupKey = backupKey;
        }
    }

    /// <summary>Charger, sauvegarder et réinitialiser le profil sur un <see cref="ISaveStore"/>.</summary>
    public sealed class ProfileRepository
    {
        /// <summary>Clé unique du profil (contrat du plan P1-P4).</summary>
        public const string DefaultKey = "profile_v1";
        public const string CorruptSuffix = "_corrupt";

        readonly ISaveStore _store;

        public string Key { get; }

        /// <summary>Clé de la copie d'un contenu corrompu. Une nouvelle corruption remplace la copie précédente.</summary>
        public string BackupKey => Key + CorruptSuffix;

        public ProfileRepository(ISaveStore store, string key = DefaultKey)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Key = string.IsNullOrEmpty(key) ? DefaultKey : key;
        }

        /// <summary>
        /// Charge le profil. Profil neuf si rien n'est sauvegardé ; profil neuf aussi si le contenu est corrompu,
        /// après en avoir gardé une copie. Rien n'est écrit sur la clé principale : c'est à l'appelant de sauvegarder.
        /// </summary>
        public ProfileLoadResult Load()
        {
            if (!_store.Has(Key)) return new ProfileLoadResult(PlayerProfile.CreateNew(), ProfileLoadStatus.Created, null);

            string content = _store.Load(Key);
            if (ProfileSerializer.TryDeserialize(content, out PlayerProfile profile))
                return new ProfileLoadResult(profile, ProfileLoadStatus.Loaded, null);

            if (content != null) _store.Save(BackupKey, content);
            return new ProfileLoadResult(PlayerProfile.CreateNew(), ProfileLoadStatus.RecoveredFromCorruption, BackupKey);
        }

        public void Save(PlayerProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            _store.Save(Key, ProfileSerializer.Serialize(profile));
        }

        /// <summary>Repart de zéro : écrit et renvoie un profil neuf (la copie d'un éventuel contenu corrompu est conservée).</summary>
        public PlayerProfile Reset()
        {
            PlayerProfile profile = PlayerProfile.CreateNew();
            Save(profile);
            return profile;
        }
    }
}
