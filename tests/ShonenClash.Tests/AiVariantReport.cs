using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>Compare des variantes de réglages d'un niveau (Explicit) : taux de victoire par personnage, tous adversaires confondus.</summary>
    [Explicit("Comparaison de variantes de réglages")]
    public class AiVariantReport
    {
        static string Rates(AiLevel level, Action<ArchetypeAi> tweak, int sets, int seed)
        {
            var wins = new Dictionary<string, int>();
            var games = new Dictionary<string, int>();
            double dur = 0; int n = 0;
            var roster = Roster.Playable;
            foreach (var c in roster) { wins[c.Id] = 0; games[c.Id] = 0; }
            for (int i = 0; i < roster.Count; i++)
                for (int j = i + 1; j < roster.Count; j++)
                    for (int k = 0; k < sets; k++)
                    {
                        int s = seed + (i * 31 + j) * 1009 + k * 7919;
                        bool swap = (k & 1) == 1;
                        var ca = swap ? roster[j] : roster[i];
                        var cb = swap ? roster[i] : roster[j];
                        var aiA = new ArchetypeAi(ca, level, s * 2 + 1);
                        var aiB = new ArchetypeAi(cb, level, s * 2 + 2);
                        tweak?.Invoke(aiA);
                        tweak?.Invoke(aiB);
                        var r = MatchSimulator.Run(ca, aiA, cb, aiB, SetRules.Versus, s, 400f);
                        games[ca.Id]++; games[cb.Id]++;
                        if (r.WinnerId != null) wins[r.WinnerId]++;
                        dur += r.Duration; n++;
                    }
            var sb = new StringBuilder();
            double dev = 0;
            foreach (var c in roster)
            {
                double w = (double)wins[c.Id] / games[c.Id];
                dev += (w - 0.5) * (w - 0.5);
                sb.Append($"{c.Id.Substring(0, 2)}:{w * 100:0} ");
            }
            return $"{sb}dur {dur / n:0} dev {dev:0.000}";
        }

        [Test]
        public void Hard_variants()
        {
            var variants = new (string, Action<ArchetypeAi>)[]
            {
                ("défaut", null),
                ("Substitute 0.4", a => a.Settings.Substitute = 0.4f),
                ("PerfectGuard 0.3", a => a.Settings.PerfectGuard = 0.3f),
                ("Cancel 0.35", a => a.Settings.Cancel = 0.35f),
                ("Safety 0.6", a => a.Settings.Safety = 0.6f),
                ("Punish 0.6", a => a.Settings.Punish = 0.6f),
                ("Guard 0.6", a => a.Settings.GuardSkill = 0.6f),
                ("Technique 0.6", a => a.Settings.TechniqueUse = 0.6f),
                ("Dodge 0.5", a => a.Settings.Dodge = 0.5f),
            };
            foreach (var (name, tweak) in variants)
                TestContext.Out.WriteLine($"{name,-18} {Rates(AiLevel.Hard, tweak, 12, 555)}");
        }

        [Test]
        public void Easy_variants()
        {
            var variants = new (string, Action<ArchetypeAi>)[]
            {
                ("défaut", null),
                ("Rest 0.5", a => { a.Settings.ChainRestMin = 0.5f; a.Settings.ChainRestMax = 0.9f; }),
                ("Mistake 0.15", a => a.Settings.Mistake = 0.15f),
                ("Aggression 0.85", a => a.Settings.Aggression = 0.85f),
                ("Technique 0.5", a => a.Settings.TechniqueUse = 0.5f),
            };
            foreach (var (name, tweak) in variants)
                TestContext.Out.WriteLine($"{name,-18} {Rates(AiLevel.Easy, tweak, 12, 555)}");
        }
    }
}
