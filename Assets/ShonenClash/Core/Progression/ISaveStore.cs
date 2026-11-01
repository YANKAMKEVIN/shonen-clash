using System.Collections.Generic;

namespace ShonenClash.Core.Progression
{
    /// <summary>
    /// Stockage clé/valeur de texte. Côté Unity : PlayerPrefs ou un fichier dans Application.persistentDataPath.
    /// Contrat du plan P1-P4 : clé unique « profile_v1 ». Load renvoie null si la clé n'existe pas.
    /// </summary>
    public interface ISaveStore
    {
        string Load(string key);
        void Save(string key, string value);
        bool Has(string key);
    }

    /// <summary>Stockage en mémoire, pour les tests et l'autotest.</summary>
    public sealed class InMemorySaveStore : ISaveStore
    {
        readonly Dictionary<string, string> _values = new Dictionary<string, string>();

        public int Count => _values.Count;

        public string Load(string key) => key != null && _values.TryGetValue(key, out string value) ? value : null;

        public void Save(string key, string value)
        {
            if (key == null) throw new System.ArgumentNullException(nameof(key));
            _values[key] = value;
        }

        public bool Has(string key) => key != null && _values.ContainsKey(key);

        /// <summary>Supprime une clé (utile pour simuler un stockage vidé).</summary>
        public bool Remove(string key) => key != null && _values.Remove(key);
    }
}
