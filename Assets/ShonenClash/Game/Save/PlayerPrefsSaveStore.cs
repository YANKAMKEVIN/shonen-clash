using ShonenClash.Core.Progression;
using UnityEngine;

namespace ShonenClash.Game.Save
{
    /// <summary>
    /// <see cref="ISaveStore"/> sur <c>PlayerPrefs</c> (clé/valeur de texte). Chaque écriture est vidée sur le disque
    /// tout de suite (<see cref="AutoFlush"/>), car une application mobile peut être tuée sans prévenir.
    /// Mettre <see cref="AutoFlush"/> à false pour grouper plusieurs écritures puis appeler <see cref="Flush"/>.
    /// </summary>
    public sealed class PlayerPrefsSaveStore : ISaveStore
    {
        public bool AutoFlush = true;

        /// <summary>Renvoie null si la clé n'existe pas (contrat de <see cref="ISaveStore"/>).</summary>
        public string Load(string key)
        {
            if (string.IsNullOrEmpty(key) || !PlayerPrefs.HasKey(key)) return null;
            return PlayerPrefs.GetString(key);
        }

        public void Save(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) throw new System.ArgumentNullException(nameof(key));
            PlayerPrefs.SetString(key, value ?? string.Empty);
            if (AutoFlush) Flush();
        }

        public bool Has(string key) => !string.IsNullOrEmpty(key) && PlayerPrefs.HasKey(key);

        /// <summary>Supprime une clé (utile pour les outils de debug).</summary>
        public void Remove(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            PlayerPrefs.DeleteKey(key);
            if (AutoFlush) Flush();
        }

        /// <summary>Écrit les PlayerPrefs sur le disque.</summary>
        public void Flush() { PlayerPrefs.Save(); }
    }
}
