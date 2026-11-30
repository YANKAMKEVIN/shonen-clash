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
        /// <summary>
        /// Contenu illisible, mais la copie de la sauvegarde précédente était bonne : elle est rendue (quelques minutes de
        /// progression au plus sont perdues). Le contenu abîmé est conservé sous <see cref="ProfileLoadResult.BackupKey"/>.
        /// </summary>
        RestoredFromBackup,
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

        /// <summary>Message à afficher au menu (vide si tout va bien).</summary>
        public string Message => ProfileRepository.MessageFor(Status);
    }

    /// <summary>Charger, sauvegarder et réinitialiser le profil sur un <see cref="ISaveStore"/>.</summary>
    public sealed class ProfileRepository
    {
        /// <summary>Clé unique du profil (contrat du plan P1-P4).</summary>
        public const string DefaultKey = "profile_v1";
        public const string CorruptSuffix = "_corrupt";
        public const string PreviousSuffix = "_prev";
        public const string DateSuffix = "_date";
        /// <summary>Nombre de copies de contenus corrompus gardées (les plus récentes).</summary>
        public const int CorruptCopies = 3;

        readonly ISaveStore _store;
        readonly Func<DateTime> _clock;

        public string Key { get; }

        /// <summary>Clé de la copie la plus récente d'un contenu corrompu (les plus anciennes : <see cref="CorruptKey"/>(2), (3)).</summary>
        public string BackupKey => CorruptKey(1);
        /// <summary>Copie de la dernière sauvegarde lisible, prise avant chaque écriture.</summary>
        public string PreviousKey => Key + PreviousSuffix;

        /// <summary>Clé de la n-ième copie corrompue (1 = la plus récente) ; sa date (UTC, ISO 8601) est sous la clé + « _date ».</summary>
        public string CorruptKey(int n) => Key + CorruptSuffix + "_" + n;

        public ProfileRepository(ISaveStore store, string key = DefaultKey, Func<DateTime> clock = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Key = string.IsNullOrEmpty(key) ? DefaultKey : key;
            _clock = clock ?? (() => DateTime.UtcNow);
        }

        /// <summary>Texte du menu pour un statut de chargement (vide quand il n'y a rien à dire).</summary>
        public static string MessageFor(ProfileLoadStatus status)
        {
            switch (status)
            {
                case ProfileLoadStatus.RestoredFromBackup: return "Sauvegarde abîmée : la copie précédente a été restaurée.";
                case ProfileLoadStatus.RecoveredFromCorruption: return "Sauvegarde illisible : profil réinitialisé (une copie est gardée).";
                default: return "";
            }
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

            if (content != null) KeepCorruptCopy(content);
            if (_store.Has(PreviousKey) && ProfileSerializer.TryDeserialize(_store.Load(PreviousKey), out PlayerProfile previous))
                return new ProfileLoadResult(previous, ProfileLoadStatus.RestoredFromBackup, BackupKey);
            return new ProfileLoadResult(PlayerProfile.CreateNew(), ProfileLoadStatus.RecoveredFromCorruption, BackupKey);
        }

        /// <summary>Copies tournantes : la plus ancienne (n° 3) est remplacée, la nouvelle devient la n° 1.</summary>
        void KeepCorruptCopy(string content)
        {
            if (_store.Load(CorruptKey(1)) == content) return; // même contenu relu à un nouveau lancement : pas de doublon
            for (int n = CorruptCopies; n > 1; n--)
            {
                string from = CorruptKey(n - 1);
                if (!_store.Has(from)) continue;
                _store.Save(CorruptKey(n), _store.Load(from));
                _store.Save(CorruptKey(n) + DateSuffix, _store.Load(from + DateSuffix) ?? "");
            }
            _store.Save(CorruptKey(1), content);
            _store.Save(CorruptKey(1) + DateSuffix, _clock().ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>Écrit le profil ; la sauvegarde précédente, si elle est lisible, est d'abord copiée sous <see cref="PreviousKey"/>.</summary>
        public void Save(PlayerProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (_store.Has(Key))
            {
                string current = _store.Load(Key);
                if (ProfileSerializer.TryDeserialize(current, out _)) _store.Save(PreviousKey, current);
            }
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
