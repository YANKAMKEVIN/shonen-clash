using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Progression
{
    /// <summary>Un combat terminé, pour l'historique du menu.</summary>
    public sealed class FightRecord
    {
        /// <summary>Mode : « histoire », « versus », « arcade », « survie », « pvp »… (texte libre, court).</summary>
        public string Mode = "";
        public string Character = "";
        public string Opponent = "";
        /// <summary>1 = victoire, -1 = défaite, 0 = nul.</summary>
        public int Outcome;
        /// <summary>Durée du combat en secondes.</summary>
        public float Seconds;
        /// <summary>Plus long combo (touches).</summary>
        public int MaxCombo;
        /// <summary>Date UTC au format ISO 8601 (« 2026-11-23T21:05:00Z »), vide si inconnue.</summary>
        public string DateUtc = "";

        /// <summary>« VICTOIRE », « DÉFAITE » ou « NUL ».</summary>
        public string OutcomeLabel => Outcome > 0 ? "VICTOIRE" : Outcome < 0 ? "DÉFAITE" : "NUL";

        public static string FormatDate(DateTime utc) =>
            utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Les derniers combats (10 au plus), le plus récent en tête.</summary>
    public sealed class RecentFights
    {
        public const int Capacity = 10;
        readonly List<FightRecord> _items = new List<FightRecord>();

        public IReadOnlyList<FightRecord> Items => _items;
        public int Count => _items.Count;

        /// <summary>Ajoute un combat en tête ; le plus ancien sort au-delà de <see cref="Capacity"/>.</summary>
        public void Add(FightRecord record)
        {
            if (record == null) return;
            _items.Insert(0, record);
            while (_items.Count > Capacity) _items.RemoveAt(_items.Count - 1);
        }

        internal void SetRaw(IEnumerable<FightRecord> records)
        {
            _items.Clear();
            foreach (var r in records)
            {
                if (r == null || _items.Count >= Capacity) continue;
                _items.Add(r);
            }
        }
    }
}
