using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Modes
{
    /// <summary>Un adversaire de la Survie.</summary>
    public readonly struct SurvivalFight
    {
        /// <summary>Numéro de l'adversaire dans la série (0 = premier).</summary>
        public int Wave { get; }
        public string OpponentId { get; }
        public string ArenaId { get; }
        public AiLevel Level { get; }
        /// <summary>Multiplicateurs appliqués à l'adversaire (au-delà du niveau Difficile, l'IA « monte » encore).</summary>
        public float HpFactor { get; }
        public float DamageFactor { get; }

        public SurvivalFight(int wave, string opponentId, string arenaId, AiLevel level, float hpFactor, float damageFactor)
        {
            Wave = wave;
            OpponentId = opponentId;
            ArenaId = arenaId;
            Level = level;
            HpFactor = hpFactor;
            DamageFactor = damageFactor;
        }
    }

    /// <summary>Bonus proposé entre deux adversaires de la Survie (mode « choix du bonus »).</summary>
    public enum SurvivalBonus
    {
        /// <summary>Soin plus fort que le soin automatique (<see cref="SurvivalRun.ChoiceHeal"/>).</summary>
        Heal,
        /// <summary>Le prochain combat commence avec l'énergie pleine.</summary>
        FullEnergy,
        /// <summary>+10 % de dégâts infligés pour le reste de la série (cumulable, plafonné).</summary>
        DamageUp,
    }

    /// <summary>
    /// Série de Survie : une seule barre de PV pour toute la série (+15 % de soin par victoire), adversaires sans fin
    /// (roster jouable en boucle, remélangé à chaque tour, sans le même adversaire deux fois de suite), IA Facile puis
    /// Normal puis Difficile, puis PV et dégâts adverses en hausse. Score : victoires, puis dégâts infligés.
    /// Entièrement déterminé par la graine.
    /// </summary>
    public sealed class SurvivalRun
    {
        public const float HealPerVictory = 0.15f;
        /// <summary>Chrono d'un combat de Survie (1 manche gagnante).</summary>
        public const float RoundSeconds = 60f;
        public const int NormalFromWave = 3;
        public const int HardFromWave = 7;
        public const float MaxHpFactor = 1.6f;
        public const float MaxDamageFactor = 1.4f;
        /// <summary>Mode choix : soin du bonus Soin (à la place des 15 % automatiques).</summary>
        public const float ChoiceHeal = 0.30f;
        /// <summary>Mode choix : gain de dégâts du bonus Dégâts, et plafond du cumul.</summary>
        public const float DamageUpStep = 0.10f;
        public const float MaxPlayerDamageFactor = 1.5f;

        readonly List<string> _pool = new List<string>();
        readonly List<string> _arenas = new List<string>();
        readonly Dictionary<int, List<string>> _cycles = new Dictionary<int, List<string>>();

        public string CharacterId { get; }
        public int Seed { get; }
        public int Wins { get; private set; }
        /// <summary>Dégâts infligés pendant toute la série.</summary>
        public float DamageDealt { get; private set; }
        /// <summary>PV actuels (part des PV max), conservés d'un combat à l'autre.</summary>
        public float HpRatio { get; private set; } = 1f;
        public float TotalSeconds { get; private set; }
        public bool IsOver { get; private set; }
        /// <summary>Vrai si la série s'est arrêtée sur une défaite (sinon : arrêt volontaire).</summary>
        public bool EndedByDefeat { get; private set; }
        /// <summary>Adversaire à affronter (numéro = nombre de victoires).</summary>
        public SurvivalFight Current => FightFor(Wins);

        /// <summary>
        /// Mode « choix du bonus » : après chaque victoire, pas de soin automatique, le joueur choisit entre deux bonus
        /// (<see cref="Offer"/>, <see cref="ChooseBonus"/>). Faux par défaut : comportement d'avant (+15 % de PV).
        /// </summary>
        public bool BonusChoice { get; }
        /// <summary>Un choix de bonus attend le joueur (le combat suivant ne doit pas commencer avant).</summary>
        public bool PendingChoice { get; private set; }
        /// <summary>Les deux bonus proposés (valables tant que <see cref="PendingChoice"/> est vrai).</summary>
        public SurvivalBonus[] Offer { get; private set; } = new SurvivalBonus[0];
        /// <summary>Multiplicateur des dégâts du joueur (bonus Dégâts cumulés), 1 sans bonus.</summary>
        public float PlayerDamageFactor { get; private set; } = 1f;
        /// <summary>Le prochain combat commence avec l'énergie pleine (à lire avec <see cref="ConsumeFullEnergy"/>).</summary>
        public bool NextFightFullEnergy { get; private set; }

        public SurvivalRun(string characterId, IReadOnlyList<string> candidates, IReadOnlyList<string> arenaIds, int seed, bool bonusChoice)
            : this(characterId, candidates, arenaIds, seed)
        {
            BonusChoice = bonusChoice;
        }

        public SurvivalRun(string characterId, IReadOnlyList<string> candidates, IReadOnlyList<string> arenaIds, int seed)
        {
            if (candidates == null) throw new ArgumentNullException(nameof(candidates));
            if (arenaIds == null || arenaIds.Count == 0) throw new ArgumentException("Au moins une arène est nécessaire", nameof(arenaIds));
            CharacterId = characterId;
            Seed = seed;
            foreach (string id in candidates)
                if (!string.IsNullOrEmpty(id) && id != characterId && !_pool.Contains(id)) _pool.Add(id);
            if (_pool.Count == 0) _pool.Add(characterId ?? Roster.Goku);
            foreach (string a in arenaIds) _arenas.Add(a);
            new ModeRandom(seed ^ 0x5EED).Shuffle(_arenas);
        }

        public static AiLevel LevelFor(int wave)
        {
            if (wave < NormalFromWave) return AiLevel.Easy;
            if (wave < HardFromWave) return AiLevel.Normal;
            return AiLevel.Hard;
        }

        /// <summary>PV adverses : ×1 jusqu'au premier adversaire Difficile, puis +6 % par adversaire (plafond ×1,6).</summary>
        public static float HpFactorFor(int wave)
        {
            int over = wave - HardFromWave;
            return over <= 0 ? 1f : Math.Min(MaxHpFactor, 1f + 0.06f * over);
        }

        /// <summary>Dégâts adverses : ×1 jusqu'au premier adversaire Difficile, puis +4 % par adversaire (plafond ×1,4).</summary>
        public static float DamageFactorFor(int wave)
        {
            int over = wave - HardFromWave;
            return over <= 0 ? 1f : Math.Min(MaxDamageFactor, 1f + 0.04f * over);
        }

        /// <summary>Adversaire numéro <paramref name="wave"/> (stable : le même numéro donne toujours le même combat).</summary>
        public SurvivalFight FightFor(int wave)
        {
            if (wave < 0) wave = 0;
            int n = _pool.Count;
            string opponent = Cycle(wave / n)[wave % n];
            string arena = _arenas[wave % _arenas.Count];
            return new SurvivalFight(wave, opponent, arena, LevelFor(wave), HpFactorFor(wave), DamageFactorFor(wave));
        }

        List<string> Cycle(int index)
        {
            if (_cycles.TryGetValue(index, out List<string> cached)) return cached;
            var order = new List<string>(_pool);
            new ModeRandom(Seed + index * 7919).Shuffle(order);
            if (index > 0 && order.Count > 1)
            {
                List<string> previous = Cycle(index - 1);
                if (order[0] == previous[previous.Count - 1])
                {
                    string tmp = order[0];
                    order[0] = order[1];
                    order[1] = tmp;
                }
            }
            _cycles[index] = order;
            return order;
        }

        /// <summary>Victoire : +1, dégâts cumulés, soin de 15 % des PV max.</summary>
        public void RecordVictory(float hpRatioEnd, float damageDealt, float seconds = 0f)
        {
            if (IsOver) throw new InvalidOperationException("Série terminée");
            Wins++;
            DamageDealt += Positive(damageDealt);
            TotalSeconds += Positive(seconds);
            if (!BonusChoice)
            {
                HpRatio = ArcadeRun.Heal(hpRatioEnd, HealPerVictory);
                return;
            }
            HpRatio = ArcadeRun.Heal(hpRatioEnd, 0f);
            Offer = OfferFor(Wins, HpRatio);
            PendingChoice = true;
        }

        /// <summary>
        /// Deux bonus distincts, tirés par la graine et le numéro de victoire (stables) ; jamais de Soin à PV pleins,
        /// jamais de Dégâts une fois le plafond atteint.
        /// </summary>
        SurvivalBonus[] OfferFor(int wins, float hpRatio)
        {
            var pool = new List<SurvivalBonus>();
            if (hpRatio < 0.999f) pool.Add(SurvivalBonus.Heal);
            pool.Add(SurvivalBonus.FullEnergy);
            if (PlayerDamageFactor < MaxPlayerDamageFactor - 1e-4f) pool.Add(SurvivalBonus.DamageUp);
            new ModeRandom(Seed * 31 + wins * 977).Shuffle(pool);
            return pool.Count >= 2 ? new[] { pool[0], pool[1] } : pool.ToArray();
        }

        /// <summary>Applique le bonus choisi (doit faire partie de <see cref="Offer"/>). Renvoie faux sinon.</summary>
        public bool ChooseBonus(SurvivalBonus bonus)
        {
            if (!PendingChoice || IsOver || Array.IndexOf(Offer, bonus) < 0) return false;
            switch (bonus)
            {
                case SurvivalBonus.Heal: HpRatio = ArcadeRun.Heal(HpRatio, ChoiceHeal); break;
                case SurvivalBonus.FullEnergy: NextFightFullEnergy = true; break;
                case SurvivalBonus.DamageUp: PlayerDamageFactor = Math.Min(MaxPlayerDamageFactor, PlayerDamageFactor + DamageUpStep); break;
            }
            PendingChoice = false;
            Offer = new SurvivalBonus[0];
            return true;
        }

        /// <summary>Au lancement du combat : vrai si l'énergie doit être pleine (le bonus ne sert qu'une fois).</summary>
        public bool ConsumeFullEnergy()
        {
            bool full = NextFightFullEnergy;
            NextFightFullEnergy = false;
            return full;
        }

        /// <summary>Libellé du bouton d'un bonus.</summary>
        public static string Label(SurvivalBonus bonus)
        {
            switch (bonus)
            {
                case SurvivalBonus.Heal: return "SOIN +30 %";
                case SurvivalBonus.FullEnergy: return "ÉNERGIE PLEINE";
                default: return "DÉGÂTS +10 %";
            }
        }

        /// <summary>Défaite (ou égalité) : fin de la série, les dégâts du combat perdu comptent.</summary>
        public void RecordDefeat(float damageDealt, float seconds = 0f)
        {
            if (IsOver) return;
            DamageDealt += Positive(damageDealt);
            TotalSeconds += Positive(seconds);
            HpRatio = 0f;
            IsOver = true;
            EndedByDefeat = true;
        }

        /// <summary>Arrêt volontaire (pause) : la série s'arrête, les victoires acquises comptent.</summary>
        public void Stop(float damageDealt = 0f, float seconds = 0f)
        {
            if (IsOver) return;
            DamageDealt += Positive(damageDealt);
            TotalSeconds += Positive(seconds);
            IsOver = true;
        }

        /// <summary>Dégâts arrondis, tels qu'enregistrés dans le profil.</summary>
        public int DamageScore => (int)Math.Round(DamageDealt, MidpointRounding.AwayFromZero);

        /// <summary>Vrai si (winsA, damageA) bat (winsB, damageB) : plus de victoires, puis plus de dégâts.</summary>
        public static bool IsBetter(int winsA, int damageA, int winsB, int damageB) =>
            winsA > winsB || (winsA == winsB && damageA > damageB);

        static float Positive(float v) => float.IsNaN(v) || v < 0f ? 0f : v;
    }
}
