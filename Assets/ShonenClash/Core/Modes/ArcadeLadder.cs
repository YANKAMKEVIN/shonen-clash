using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Modes
{
    /// <summary>Un combat de la tournée Arcade.</summary>
    public sealed class ArcadeFight
    {
        /// <summary>Rang dans la tournée, de 0 à <see cref="ArcadeLadder.FightCount"/> - 1.</summary>
        public int Index { get; }
        public string OpponentId { get; }
        public string ArenaId { get; }
        public AiLevel Level { get; }
        /// <summary>Dernier combat : le boss <see cref="Roster.GardienNoyau"/>.</summary>
        public bool IsBoss { get; }

        public ArcadeFight(int index, string opponentId, string arenaId, AiLevel level, bool isBoss)
        {
            Index = index;
            OpponentId = opponentId;
            ArenaId = arenaId;
            Level = level;
            IsBoss = isBoss;
        }

        public override string ToString() => $"#{Index + 1} {OpponentId} @ {ArenaId} ({Level}{(IsBoss ? ", boss" : "")})";
    }

    /// <summary>
    /// Tirage de la tournée Arcade « Tour des mondes » : 8 combats, 7 adversaires du roster jouable tirés sans doublon
    /// (le personnage du joueur exclu), puis le boss <see cref="Roster.GardienNoyau"/> dans l'arène du Noyau.
    /// Les arènes tournent sur les 5 thèmes (jamais deux fois de suite la même). L'IA monte de Facile à Difficile.
    /// Entièrement déterminé par la graine.
    /// </summary>
    public static class ArcadeLadder
    {
        public const int FightCount = 8;
        public const string BossId = Roster.GardienNoyau;
        /// <summary>Arène du boss (thème « noyau » côté Unity).</summary>
        public const string DefaultBossArena = "noyau";

        /// <summary>Niveau d'IA du combat <paramref name="index"/> : 2 Facile, 3 Normal, 3 Difficile (boss compris).</summary>
        public static AiLevel LevelFor(int index)
        {
            if (index < 2) return AiLevel.Easy;
            if (index < 5) return AiLevel.Normal;
            return AiLevel.Hard;
        }

        /// <summary>Identifiants des personnages jouables du roster (candidats par défaut).</summary>
        public static List<string> PlayableIds()
        {
            var ids = new List<string>();
            foreach (CharacterData c in Roster.Playable) ids.Add(c.Id);
            return ids;
        }

        /// <summary>
        /// Construit la tournée. <paramref name="candidates"/> : identifiants jouables (le joueur et le boss en sont retirés) ;
        /// s'il en reste moins de 7, la liste est réutilisée en boucle (doublons inévitables). <paramref name="arenaIds"/> :
        /// arènes disponibles (au moins une) ; <paramref name="bossArenaId"/> : arène du combat de boss.
        /// </summary>
        public static List<ArcadeFight> Build(string playerId, IReadOnlyList<string> candidates, IReadOnlyList<string> arenaIds,
            int seed, string bossArenaId = DefaultBossArena)
        {
            if (candidates == null) throw new ArgumentNullException(nameof(candidates));
            if (arenaIds == null || arenaIds.Count == 0) throw new ArgumentException("Au moins une arène est nécessaire", nameof(arenaIds));

            var rng = new ModeRandom(seed);
            var pool = new List<string>();
            foreach (string id in candidates)
                if (!string.IsNullOrEmpty(id) && id != playerId && id != BossId && !pool.Contains(id)) pool.Add(id);
            if (pool.Count == 0) pool.Add(playerId ?? Roster.Sora);   // roster réduit à un seul perso : miroir
            rng.Shuffle(pool);

            List<string> arenas = ArenaSequence(arenaIds, FightCount - 1, rng);
            var fights = new List<ArcadeFight>(FightCount);
            for (int i = 0; i < FightCount - 1; i++)
                fights.Add(new ArcadeFight(i, pool[i % pool.Count], arenas[i], LevelFor(i), false));
            fights.Add(new ArcadeFight(FightCount - 1, BossId, string.IsNullOrEmpty(bossArenaId) ? arenaIds[0] : bossArenaId,
                LevelFor(FightCount - 1), true));
            return fights;
        }

        /// <summary>Suite de <paramref name="count"/> arènes : chaque tour mélange toutes les arènes, sans répétition consécutive.</summary>
        static List<string> ArenaSequence(IReadOnlyList<string> arenaIds, int count, ModeRandom rng)
        {
            var result = new List<string>(count);
            var round = new List<string>();
            while (result.Count < count)
            {
                round.Clear();
                foreach (string a in arenaIds) round.Add(a);
                rng.Shuffle(round);
                // Raccord entre deux tours : pas deux fois la même arène d'affilée.
                if (result.Count > 0 && round.Count > 1 && round[0] == result[result.Count - 1])
                {
                    string tmp = round[0];
                    round[0] = round[1];
                    round[1] = tmp;
                }
                for (int i = 0; i < round.Count && result.Count < count; i++) result.Add(round[i]);
            }
            return result;
        }
    }
}
