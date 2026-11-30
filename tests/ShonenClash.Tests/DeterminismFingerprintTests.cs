using System;
using System.Text;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Empreinte de déterminisme du combat : un set IA contre IA à graine fixe pour chaque paire ordonnée du roster
    /// jouable, et un hachage des états finaux comparé à une valeur enregistrée. Tout changement de gameplay, voulu ou
    /// non, casse ce test : s'il est voulu, recopier la nouvelle empreinte affichée dans <see cref="Expected"/> (et le dire
    /// dans le commit). La simulation n'utilise que + - * / et racine carrée en float : même résultat sur x64 et ARM64.
    /// </summary>
    public class DeterminismFingerprintTests
    {
        /// <summary>Empreinte attendue (mise à jour volontaire uniquement, voir le résumé de la classe).</summary>
        const string Expected = "3fb3f40c";

        static uint Mix(uint h, int v)
        {
            unchecked
            {
                for (int k = 0; k < 4; k++) { h ^= (byte)(v >> (8 * k)); h *= 16777619u; }
                return h;
            }
        }

        static uint Hash(SimResult r)
        {
            uint h = 2166136261u;
            foreach (int v in new[]
            {
                r.Winner, r.RoundsA, r.RoundsB, r.RoundsPlayed, r.TimedOut ? 1 : 0, r.AnyKo ? 1 : 0,
                BitConverter.SingleToInt32Bits(r.HpA), BitConverter.SingleToInt32Bits(r.HpB),
                BitConverter.SingleToInt32Bits(r.Duration),
                r.A.Hits, r.A.Blocked, r.A.Techniques, r.A.Projectiles, r.A.Heavies, r.A.Substitutions, r.A.PerfectGuards,
                r.A.Ultimates, r.A.UltimatesLanded, r.A.MaxCombo, BitConverter.SingleToInt32Bits(r.A.Damage),
                r.B.Hits, r.B.Blocked, r.B.Techniques, r.B.Projectiles, r.B.Heavies, r.B.Substitutions, r.B.PerfectGuards,
                r.B.Ultimates, r.B.UltimatesLanded, r.B.MaxCombo, BitConverter.SingleToInt32Bits(r.B.Damage),
            })
                h = Mix(h, v);
            return h;
        }

        static string Fingerprint(out string table)
        {
            uint total = 2166136261u;
            var sb = new StringBuilder();
            int k = 0;
            foreach (CharacterData a in Roster.Playable)
            foreach (CharacterData b in Roster.Playable)
            {
                SimResult r = MatchSimulator.Run(a, AiLevel.Normal, b, AiLevel.Normal, SetRules.Versus, 1000 + k++, 400f);
                uint h = Hash(r);
                total = Mix(total, (int)h);
                sb.Append(a.Id).Append(" vs ").Append(b.Id).Append(' ').Append(h.ToString("x8")).Append('\n');
            }
            table = sb.ToString();
            return total.ToString("x8");
        }

        [Test]
        public void Simulation_is_repeatable_within_a_run()
        {
            CharacterData a = Roster.Get("ichigo"), b = Roster.Get("byakuya");
            uint h1 = Hash(MatchSimulator.Run(a, AiLevel.Hard, b, AiLevel.Hard, SetRules.Versus, 77, 400f));
            uint h2 = Hash(MatchSimulator.Run(a, AiLevel.Hard, b, AiLevel.Hard, SetRules.Versus, 77, 400f));
            Assert.That(h2, Is.EqualTo(h1));
        }

        [Test]
        public void Roster_fingerprint_matches_the_recorded_value()
        {
            string actual = Fingerprint(out string table);
            Assert.That(actual, Is.EqualTo(Expected),
                "L'empreinte du combat a changé : un changement de gameplay (réglage, IA, règle) modifie les sets simulés.\n" +
                "Si c'est voulu, remplacer Expected par « " + actual + " » dans DeterminismFingerprintTests.cs.\n" + table);
        }
    }
}
