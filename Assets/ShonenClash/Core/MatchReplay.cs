using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ShonenClash.Core
{
    /// <summary>
    /// Enregistrement d'un set : configuration de départ + intentions des deux combattants à chaque tick. La simulation
    /// étant déterministe, cela suffit pour rejouer le combat à l'identique (bouton REVOIR, reproduction d'un bug).
    /// Format texte compact et exact (flottants en bits hexadécimaux, ticks identiques regroupés), lisible par
    /// <see cref="TryParse"/>.
    /// </summary>
    public sealed class MatchRecording
    {
        public const int FormatVersion = 1;
        const string Magic = "shonen-replay";

        public string CharacterA = "", CharacterB = "";
        public Planar SpawnA, SpawnB;
        public int RoundsToWin = 2, MaxRounds = 5;
        public float RoundSeconds = 90f, SuddenDeathSeconds = 15f, RoundOverSeconds = 2.5f, IntroSeconds = 1.2f;
        public bool CarryUltimate = true;
        public float Dt = MatchModel.FixedStep;
        /// <summary>Techniques des emplacements 1 à 3 puis ultime (ids, vide = aucun), pour A et B.</summary>
        public string[] TechniquesA = new string[4], TechniquesB = new string[4];
        /// <summary>État de départ (PV, énergie, jauge d'ultime) : l'histoire et les modes le modifient parfois.</summary>
        public float HpA, EnergyA, UltimateA, HpB, EnergyB, UltimateB;
        /// <summary>Empreinte de l'état de départ (réglages compris) : un rejeu qui ne la retrouve pas n'est pas fidèle.</summary>
        public uint StartFingerprint;
        public readonly List<FighterIntent> IntentsA = new List<FighterIntent>();
        public readonly List<FighterIntent> IntentsB = new List<FighterIntent>();

        public int Ticks => IntentsA.Count;

        public string Serialize()
        {
            var sb = new StringBuilder(256 + Ticks * 8);
            sb.Append(Magic).Append(' ').Append(FormatVersion).Append('\n');
            sb.Append("a ").Append(CharacterA).Append(' ').Append(F(SpawnA.X)).Append(' ').Append(F(SpawnA.Z)).Append('\n');
            sb.Append("b ").Append(CharacterB).Append(' ').Append(F(SpawnB.X)).Append(' ').Append(F(SpawnB.Z)).Append('\n');
            sb.Append("rules ").Append(RoundsToWin).Append(' ').Append(MaxRounds).Append(' ').Append(F(RoundSeconds)).Append(' ')
              .Append(F(SuddenDeathSeconds)).Append(' ').Append(F(RoundOverSeconds)).Append(' ').Append(F(IntroSeconds)).Append(' ')
              .Append(CarryUltimate ? 1 : 0).Append(' ').Append(F(Dt)).Append('\n');
            sb.Append("techA ").Append(string.Join("|", Ids(TechniquesA))).Append('\n');
            sb.Append("techB ").Append(string.Join("|", Ids(TechniquesB))).Append('\n');
            sb.Append("init ").Append(F(HpA)).Append(' ').Append(F(EnergyA)).Append(' ').Append(F(UltimateA)).Append(' ')
              .Append(F(HpB)).Append(' ').Append(F(EnergyB)).Append(' ').Append(F(UltimateB)).Append('\n');
            sb.Append("start ").Append(StartFingerprint.ToString("x8", CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("ticks ").Append(Ticks).Append('\n');
            int i = 0;
            while (i < Ticks)
            {
                int run = 1;
                while (i + run < Ticks && Same(IntentsA[i + run], IntentsA[i]) && Same(IntentsB[i + run], IntentsB[i])) run++;
                sb.Append(run).Append(' ').Append(Encode(IntentsA[i])).Append(' ').Append(Encode(IntentsB[i])).Append('\n');
                i += run;
            }
            return sb.ToString();
        }

        public static bool TryParse(string text, out MatchRecording recording)
        {
            recording = null;
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                string[] lines = text.Replace("\r", "").Split('\n');
                var r = new MatchRecording();
                int n = 0;
                string[] head = Fields(lines[n++]);
                if (head.Length != 2 || head[0] != Magic || head[1] != FormatVersion.ToString(CultureInfo.InvariantCulture)) return false;
                string[] a = Expect(lines[n++], "a", 4), b = Expect(lines[n++], "b", 4);
                r.CharacterA = a[1]; r.SpawnA = new Planar(P(a[2]), P(a[3]));
                r.CharacterB = b[1]; r.SpawnB = new Planar(P(b[2]), P(b[3]));
                string[] rules = Expect(lines[n++], "rules", 9);
                r.RoundsToWin = int.Parse(rules[1], CultureInfo.InvariantCulture);
                r.MaxRounds = int.Parse(rules[2], CultureInfo.InvariantCulture);
                r.RoundSeconds = P(rules[3]); r.SuddenDeathSeconds = P(rules[4]); r.RoundOverSeconds = P(rules[5]);
                r.IntroSeconds = P(rules[6]); r.CarryUltimate = rules[7] == "1"; r.Dt = P(rules[8]);
                r.TechniquesA = ParseIds(Expect(lines[n++], "techA", 2)[1]);
                r.TechniquesB = ParseIds(Expect(lines[n++], "techB", 2)[1]);
                string[] init = Expect(lines[n++], "init", 7);
                r.HpA = P(init[1]); r.EnergyA = P(init[2]); r.UltimateA = P(init[3]);
                r.HpB = P(init[4]); r.EnergyB = P(init[5]); r.UltimateB = P(init[6]);
                r.StartFingerprint = uint.Parse(Expect(lines[n++], "start", 2)[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                int ticks = int.Parse(Expect(lines[n++], "ticks", 2)[1], CultureInfo.InvariantCulture);
                while (r.Ticks < ticks)
                {
                    string[] f = Fields(lines[n++]);
                    if (f.Length != 7) return false;
                    int run = int.Parse(f[0], CultureInfo.InvariantCulture);
                    if (run <= 0 || r.Ticks + run > ticks) return false;
                    FighterIntent ia = Decode(f[1], f[2], f[3]), ib = Decode(f[4], f[5], f[6]);
                    for (int k = 0; k < run; k++) { r.IntentsA.Add(ia); r.IntentsB.Add(ib); }
                }
                recording = r;
                return true;
            }
            catch (Exception e) when (e is FormatException || e is OverflowException || e is IndexOutOfRangeException)
            {
                return false;
            }
        }

        // --- Codage ---

        static string F(float v) => BitConverter.SingleToInt32Bits(v).ToString("x8", CultureInfo.InvariantCulture);
        static float P(string s) => BitConverter.Int32BitsToSingle(int.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        static string[] Fields(string line) => line.Split(' ');

        static string[] Expect(string line, string key, int count)
        {
            string[] f = Fields(line);
            if (f.Length != count || f[0] != key) throw new FormatException("ligne « " + key + " » attendue");
            return f;
        }

        static IEnumerable<string> Ids(string[] ids)
        {
            for (int i = 0; i < 4; i++) yield return ids != null && i < ids.Length && !string.IsNullOrEmpty(ids[i]) ? ids[i] : "-";
        }

        static string[] ParseIds(string field)
        {
            string[] parts = field.Split('|');
            if (parts.Length != 4) throw new FormatException("4 techniques attendues");
            for (int i = 0; i < 4; i++) if (parts[i] == "-") parts[i] = "";
            return parts;
        }

        static int Mask(in FighterIntent i) =>
            (i.AttackPressed ? 1 : 0) | (i.AttackHeld ? 2 : 0) | (i.DashPressed ? 4 : 0) | (i.GuardHeld ? 8 : 0)
            | (i.Technique1Pressed ? 16 : 0) | (i.Technique2Pressed ? 32 : 0) | (i.Technique3Pressed ? 64 : 0)
            | (i.UltimatePressed ? 128 : 0) | (i.SubstitutePressed ? 256 : 0) | (i.ChargeHeld ? 512 : 0);

        static string Encode(in FighterIntent i) => Mask(i).ToString("x", CultureInfo.InvariantCulture) + " " + F(i.MoveX) + " " + F(i.MoveY);

        static FighterIntent Decode(string mask, string x, string y)
        {
            int m = int.Parse(mask, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new FighterIntent
            {
                MoveX = P(x), MoveY = P(y),
                AttackPressed = (m & 1) != 0, AttackHeld = (m & 2) != 0, DashPressed = (m & 4) != 0, GuardHeld = (m & 8) != 0,
                Technique1Pressed = (m & 16) != 0, Technique2Pressed = (m & 32) != 0, Technique3Pressed = (m & 64) != 0,
                UltimatePressed = (m & 128) != 0, SubstitutePressed = (m & 256) != 0, ChargeHeld = (m & 512) != 0,
            };
        }

        static bool Same(in FighterIntent a, in FighterIntent b) =>
            Mask(a) == Mask(b) && BitConverter.SingleToInt32Bits(a.MoveX) == BitConverter.SingleToInt32Bits(b.MoveX)
            && BitConverter.SingleToInt32Bits(a.MoveY) == BitConverter.SingleToInt32Bits(b.MoveY);

        /// <summary>Empreinte (FNV-1a) de l'état de départ d'un combattant : réglages principaux, PV, énergie, jauge, techniques.</summary>
        public static uint Fingerprint(FighterModel a, FighterModel b)
        {
            uint h = 2166136261u;
            foreach (var f in new[] { a, b })
            {
                FighterStats s = f.Stats;
                foreach (float v in new[]
                {
                    s.MaxHp, s.MoveSpeed, s.DashSpeed, s.AttackReach, s.HeavyAttack.Damage, s.EnergyMax, s.TechniqueCostFactor,
                    s.SubstituteEnergyCost, s.GuardDamageFactor, f.Hp, f.Energy, f.UltimateGauge, f.DamageMultiplier,
                })
                    h = Mix(h, BitConverter.SingleToInt32Bits(v));
                foreach (var step in s.LightChain) h = Mix(h, BitConverter.SingleToInt32Bits(step.Damage));
                for (int i = 0; i < FighterModel.TechniqueSlots; i++)
                    foreach (char c in f.Equipped[i]?.Id ?? "-") h = Mix(h, c);
                h = Mix(h, f.HasFinalForm ? 1 : 0);
            }
            return h;
        }

        static uint Mix(uint h, int v)
        {
            unchecked
            {
                for (int k = 0; k < 4; k++) { h ^= (byte)(v >> (8 * k)); h *= 16777619u; }
                return h;
            }
        }
    }

    /// <summary>
    /// Enregistreur : à créer juste avant le premier tick du set (combattants prêts), puis <see cref="Record"/> à CHAQUE
    /// appel de <see cref="SetModel.Tick"/> avec les intentions passées (aussi entre deux manches).
    /// </summary>
    public sealed class MatchRecorder
    {
        public MatchRecording Recording { get; }

        public MatchRecorder(SetModel set)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            MatchModel m = set.Match;
            SetRules rules = set.Rules;
            Recording = new MatchRecording
            {
                CharacterA = m.A.CharacterId, CharacterB = m.B.CharacterId,
                SpawnA = m.SpawnA, SpawnB = m.SpawnB,
                RoundsToWin = rules.RoundsToWin, MaxRounds = rules.MaxRounds, RoundSeconds = rules.RoundSeconds,
                SuddenDeathSeconds = m.SuddenDeathSeconds, RoundOverSeconds = rules.RoundOverSeconds,
                IntroSeconds = m.IntroSeconds, CarryUltimate = rules.CarryUltimate,
                TechniquesA = TechniqueIds(m.A), TechniquesB = TechniqueIds(m.B),
                HpA = m.A.Hp, EnergyA = m.A.Energy, UltimateA = m.A.UltimateGauge,
                HpB = m.B.Hp, EnergyB = m.B.Energy, UltimateB = m.B.UltimateGauge,
                StartFingerprint = MatchRecording.Fingerprint(m.A, m.B),
            };
        }

        public void Record(in FighterIntent a, in FighterIntent b, float dt = MatchModel.FixedStep)
        {
            if (Recording.Ticks == 0) Recording.Dt = dt;
            Recording.IntentsA.Add(a);
            Recording.IntentsB.Add(b);
        }

        static string[] TechniqueIds(FighterModel f) =>
            new[] { f.Equipped[0]?.Id ?? "", f.Equipped[1]?.Id ?? "", f.Equipped[2]?.Id ?? "", f.Ultimate?.Id ?? "" };
    }

    /// <summary>Rejoue un <see cref="MatchRecording"/> sur un set neuf.</summary>
    public static class MatchReplayer
    {
        /// <summary>Reconstruit le set de départ (null si un personnage ou une technique est inconnu).</summary>
        public static SetModel CreateSet(MatchRecording r)
        {
            if (r == null || !Roster.TryGet(r.CharacterA, out CharacterData ca) || !Roster.TryGet(r.CharacterB, out CharacterData cb)) return null;
            FighterModel a = ca.CreateFighter(r.SpawnA), b = cb.CreateFighter(r.SpawnB);
            if (!Equip(a, r.TechniquesA) || !Equip(b, r.TechniquesB)) return null;
            var rules = new SetRules
            {
                RoundsToWin = r.RoundsToWin, MaxRounds = r.MaxRounds, RoundSeconds = r.RoundSeconds,
                SuddenDeathSeconds = r.SuddenDeathSeconds, RoundOverSeconds = r.RoundOverSeconds, CarryUltimate = r.CarryUltimate,
            };
            var set = new SetModel(a, b, rules);
            set.Match.IntroSeconds = r.IntroSeconds;
            a.SetHp(r.HpA); a.SetEnergy(r.EnergyA); a.SetUltimateGauge(r.UltimateA);
            b.SetHp(r.HpB); b.SetEnergy(r.EnergyB); b.SetUltimateGauge(r.UltimateB);
            return set;
        }

        /// <summary>
        /// Rejoue tout l'enregistrement. <paramref name="onTick"/> est appelé après chaque tick (événements, affichage).
        /// Renvoie le set final, ou null si l'enregistrement ne peut pas être reconstruit. <paramref name="faithful"/> est
        /// faux si l'état de départ ne correspond pas à l'empreinte (réglages changés depuis, compétences du héros…).
        /// </summary>
        public static SetModel Run(MatchRecording r, out bool faithful, Action<SetModel> onTick = null)
        {
            faithful = false;
            SetModel set = CreateSet(r);
            if (set == null) return null;
            faithful = MatchRecording.Fingerprint(set.Match.A, set.Match.B) == r.StartFingerprint;
            for (int i = 0; i < r.Ticks; i++)
            {
                set.Tick(r.IntentsA[i], r.IntentsB[i], r.Dt);
                onTick?.Invoke(set);
            }
            return set;
        }

        static bool Equip(FighterModel f, string[] ids)
        {
            for (int i = 0; i < FighterModel.TechniqueSlots; i++)
            {
                string id = ids != null && i < ids.Length ? ids[i] : "";
                TechniqueDef def = string.IsNullOrEmpty(id) ? null : Roster.FindTechnique(id);
                if (!string.IsNullOrEmpty(id) && def == null) return false;
                f.SetTechnique(i, def);
            }
            string ult = ids != null && ids.Length > 3 ? ids[3] : "";
            f.Ultimate = string.IsNullOrEmpty(ult) ? null : Roster.FindTechnique(ult);
            return string.IsNullOrEmpty(ult) || f.Ultimate != null;
        }
    }
}
