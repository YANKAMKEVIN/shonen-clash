using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>Taux de victoire précis (beaucoup de sets) sur quelques paires (Explicit).</summary>
    [Explicit("Mesure fine de quelques paires")]
    public class AiPairReport
    {
        [Test]
        public void Print_pairs()
        {
            foreach (var (a, b) in new[] { ("zoro", "kevin"), ("luffy", "goku"), ("zoro", "ichigo"), ("kevin", "naruto"), ("kevin", "goku"), ("luffy", "byakuya") })
            {
                int wins = 0, n = 400;
                for (int k = 0; k < n; k++)
                {
                    bool swap = (k & 1) == 1;
                    var ca = Roster.Get(swap ? b : a);
                    var cb = Roster.Get(swap ? a : b);
                    var r = MatchSimulator.Run(ca, AiLevel.Normal, cb, AiLevel.Normal, SetRules.Versus, 777000 + k * 13, 400f);
                    if (r.WinnerId == a) wins++;
                }
                TestContext.Out.WriteLine($"{a} vs {b} : {100.0 * wins / n:0.0}% sur {n} sets");
            }
        }
    }
}
