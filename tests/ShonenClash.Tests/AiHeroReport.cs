using System;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>Taux de victoire de Kevin (héros, fiche figée) selon des variantes de son style d'IA (Explicit).</summary>
    [Explicit("Variantes du style de Kevin")]
    public class AiHeroReport
    {
        static double KevinRate(Action<AiStyle> tweak, int sets, int seed)
        {
            int wins = 0, games = 0;
            var kevin = Roster.Get("kevin");
            foreach (var other in Roster.Playable)
            {
                if (other.Id == "kevin") continue;
                for (int k = 0; k < sets; k++)
                {
                    bool swap = (k & 1) == 1;
                    int s = seed + k * 7919 + other.Id.Length * 13;
                    var aiK = new ArchetypeAi(kevin, AiLevel.Normal, s * 2 + 1);
                    var aiO = new ArchetypeAi(other, AiLevel.Normal, s * 2 + 2);
                    tweak?.Invoke(aiK.Style);
                    SimResult r = swap
                        ? MatchSimulator.Run(other, aiO, kevin, aiK, SetRules.Versus, s, 400f)
                        : MatchSimulator.Run(kevin, aiK, other, aiO, SetRules.Versus, s, 400f);
                    games++;
                    if (r.WinnerId == "kevin") wins++;
                }
            }
            return 100.0 * wins / games;
        }

        [Test]
        public void Kevin_variants()
        {
            var variants = new (string, Action<AiStyle>)[]
            {
                ("défaut", null),
                ("Heavy 0.2", s => s.HeavyChance = 0.2f),
                ("Technique 0.7", s => s.TechniqueChance = 0.7f),
                ("Technique 0.3", s => s.TechniqueChance = 0.3f),
                ("DashIn 0.7", s => s.DashIn = 0.7f),
                ("Rest 0.3", s => s.RestScale = 0.3f),
                ("Rest 0.8", s => s.RestScale = 0.8f),
                ("Cancel 0.9", s => s.CancelChance = 0.9f),
                ("Guard+ 0.8", s => { s.GuardResponse = 0.8f; s.DodgeResponse = 0.2f; }),
                ("Sub 1.0", s => s.SubstituteBias = 1.0f),
            };
            foreach (var (name, tweak) in variants)
                TestContext.Out.WriteLine($"{name,-16} seed A {KevinRate(tweak, 60, 1000):0.0}%  seed B {KevinRate(tweak, 60, 50000):0.0}%");
        }
    }
}
