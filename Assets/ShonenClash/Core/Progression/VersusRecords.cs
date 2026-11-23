using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Progression
{
    /// <summary>Bilan victoires / défaites / nuls.</summary>
    public struct WinLoss
    {
        public int Wins;
        public int Losses;
        public int Draws;

        public int Played => Wins + Losses + Draws;
        /// <summary>Part de victoires (0 sans combat).</summary>
        public float WinRate => Played == 0 ? 0f : (float)Wins / Played;

        internal void Add(int outcome)
        {
            if (outcome > 0) Wins++;
            else if (outcome < 0) Losses++;
            else Draws++;
        }

        internal void Clamp()
        {
            if (Wins < 0) Wins = 0;
            if (Losses < 0) Losses = 0;
            if (Draws < 0) Draws = 0;
        }
    }

    /// <summary>
    /// Statistiques de versus (hors histoire) : victoires, défaites et nuls par personnage joué, et par adversaire.
    /// Ajoutées dans la version 2 du profil.
    /// </summary>
    public sealed class VersusRecords
    {
        readonly Dictionary<string, WinLoss> _byCharacter = new Dictionary<string, WinLoss>(StringComparer.Ordinal);
        readonly Dictionary<string, Dictionary<string, WinLoss>> _byMatchup =
            new Dictionary<string, Dictionary<string, WinLoss>>(StringComparer.Ordinal);

        /// <summary>Personnages joués au moins une fois, triés.</summary>
        public IReadOnlyList<string> Characters
        {
            get
            {
                var ids = new List<string>(_byCharacter.Keys);
                ids.Sort(StringComparer.Ordinal);
                return ids;
            }
        }

        /// <summary>Total tous personnages confondus.</summary>
        public WinLoss Total
        {
            get
            {
                var t = new WinLoss();
                foreach (var w in _byCharacter.Values) { t.Wins += w.Wins; t.Losses += w.Losses; t.Draws += w.Draws; }
                return t;
            }
        }

        public WinLoss For(string character) =>
            character != null && _byCharacter.TryGetValue(character, out WinLoss w) ? w : default;

        public WinLoss Against(string character, string opponent) =>
            character != null && opponent != null && _byMatchup.TryGetValue(character, out var m) && m.TryGetValue(opponent, out WinLoss w)
                ? w : default;

        /// <summary>Adversaires rencontrés par un personnage, triés.</summary>
        public IReadOnlyList<string> OpponentsOf(string character)
        {
            var ids = new List<string>();
            if (character != null && _byMatchup.TryGetValue(character, out var m)) ids.AddRange(m.Keys);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>Enregistre un combat : <paramref name="outcome"/> &gt; 0 victoire, &lt; 0 défaite, 0 nul.</summary>
        public void Record(string character, string opponent, int outcome)
        {
            if (string.IsNullOrEmpty(character)) return;
            WinLoss w = For(character);
            w.Add(outcome);
            _byCharacter[character] = w;
            if (string.IsNullOrEmpty(opponent)) return;
            if (!_byMatchup.TryGetValue(character, out var m))
            {
                m = new Dictionary<string, WinLoss>(StringComparer.Ordinal);
                _byMatchup[character] = m;
            }
            m.TryGetValue(opponent, out WinLoss vs);
            vs.Add(outcome);
            m[opponent] = vs;
        }

        // ---- Désérialisation ----

        internal void SetRaw(string character, WinLoss total)
        {
            if (string.IsNullOrEmpty(character)) return;
            total.Clamp();
            _byCharacter[character] = total;
        }

        internal void SetRaw(string character, string opponent, WinLoss vs)
        {
            if (string.IsNullOrEmpty(character) || string.IsNullOrEmpty(opponent)) return;
            vs.Clamp();
            if (!_byMatchup.TryGetValue(character, out var m))
            {
                m = new Dictionary<string, WinLoss>(StringComparer.Ordinal);
                _byMatchup[character] = m;
            }
            m[opponent] = vs;
        }
    }
}
