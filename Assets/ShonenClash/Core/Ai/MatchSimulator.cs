using System;
using System.Collections.Generic;
using System.Text;

namespace ShonenClash.Core.Ai
{
    /// <summary>Statistiques d'un côté pendant un set simulé.</summary>
    public readonly struct SimSideStats
    {
        public readonly int Hits;
        public readonly int Blocked;
        public readonly int Techniques;
        public readonly int Projectiles;
        public readonly int Heavies;
        public readonly int Substitutions;
        public readonly int PerfectGuards;
        public readonly int Ultimates;
        public readonly int UltimatesLanded;
        public readonly int MaxCombo;
        public readonly float Damage;

        public SimSideStats(int hits, int blocked, int techniques, int projectiles, int heavies, int substitutions,
            int perfectGuards, int ultimates, int ultimatesLanded, int maxCombo, float damage)
        {
            Hits = hits; Blocked = blocked; Techniques = techniques; Projectiles = projectiles; Heavies = heavies;
            Substitutions = substitutions; PerfectGuards = perfectGuards; Ultimates = ultimates;
            UltimatesLanded = ultimatesLanded; MaxCombo = maxCombo; Damage = damage;
        }
    }

    /// <summary>Résultat d'un set simulé (versus : 2 manches gagnantes, ou règles au choix).</summary>
    public sealed class SimResult
    {
        public string IdA, IdB;
        public AiLevel LevelA, LevelB;
        /// <summary>0 = A, 1 = B, -1 = nul ou temps maximal atteint.</summary>
        public int Winner = -1;
        public int RoundsA, RoundsB;
        public int RoundsPlayed;
        /// <summary>PV restants à la fin de la dernière manche.</summary>
        public float HpA, HpB, HpRatioA, HpRatioB;
        /// <summary>Secondes de combat simulées (intros et manches ; hors pauses entre manches).</summary>
        public float Duration;
        /// <summary>Le temps maximal a été atteint avant la fin du set.</summary>
        public bool TimedOut;
        /// <summary>Au moins une manche a fini par K.O.</summary>
        public bool AnyKo;
        public SimSideStats A, B;

        public string WinnerId => Winner == 0 ? IdA : Winner == 1 ? IdB : null;
        public int Hits => A.Hits + B.Hits;
    }

    /// <summary>Résultats d'une simulation en lot et synthèse d'équilibrage.</summary>
    public sealed class BatchReport
    {
        readonly List<SimResult> _results = new List<SimResult>();
        public IReadOnlyList<SimResult> Results => _results;
        internal void Add(SimResult r) => _results.Add(r);

        /// <summary>Taux de victoire d'un personnage (tous adversaires, côtés confondus). Nuls et dépassements comptent comme non-victoires.</summary>
        public double WinRate(string id, AiLevel? level = null)
        {
            int n = 0, w = 0;
            foreach (var r in _results)
            {
                if (level.HasValue && r.LevelA != level.Value) continue;
                if (r.IdA != id && r.IdB != id) continue;
                if (r.IdA == r.IdB) continue;
                n++;
                if (r.WinnerId == id) w++;
            }
            return n == 0 ? 0.5 : (double)w / n;
        }

        /// <summary>Taux de victoire de <paramref name="id"/> contre <paramref name="vs"/>.</summary>
        public double WinRate(string id, string vs, AiLevel? level = null)
        {
            int n = 0, w = 0;
            foreach (var r in _results)
            {
                if (level.HasValue && r.LevelA != level.Value) continue;
                if (!((r.IdA == id && r.IdB == vs) || (r.IdA == vs && r.IdB == id))) continue;
                n++;
                if (r.WinnerId == id) w++;
            }
            return n == 0 ? 0.5 : (double)w / n;
        }

        public int Count(AiLevel? level = null)
        {
            int n = 0;
            foreach (var r in _results) if (!level.HasValue || r.LevelA == level.Value) n++;
            return n;
        }

        public double AverageDuration(AiLevel? level = null)
        {
            double sum = 0;
            int n = 0;
            foreach (var r in _results)
            {
                if (level.HasValue && r.LevelA != level.Value) continue;
                sum += r.Duration;
                n++;
            }
            return n == 0 ? 0 : sum / n;
        }

        /// <summary>Paires dont l'un des deux gagne plus de <paramref name="threshold"/> des sets (défaut 70 %), par niveau.</summary>
        public List<string> UnbalancedMatchups(double threshold = 0.70)
        {
            var lines = new List<string>();
            var seen = new HashSet<string>();
            foreach (var r in _results)
            {
                if (r.IdA == r.IdB) continue;
                string a = string.CompareOrdinal(r.IdA, r.IdB) < 0 ? r.IdA : r.IdB;
                string b = a == r.IdA ? r.IdB : r.IdA;
                string key = a + "|" + b + "|" + r.LevelA;
                if (!seen.Add(key)) continue;
                double rate = WinRate(a, b, r.LevelA);
                if (rate > threshold) lines.Add($"{r.LevelA} : {a} bat {b} à {rate * 100:0}%");
                else if (1 - rate > threshold) lines.Add($"{r.LevelA} : {b} bat {a} à {(1 - rate) * 100:0}%");
            }
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        /// <summary>Synthèse texte : par niveau, taux de victoire par personnage, durée moyenne, matchups déséquilibrés.</summary>
        public string Summary()
        {
            var sb = new StringBuilder();
            var levels = new List<AiLevel>();
            foreach (var r in _results) if (!levels.Contains(r.LevelA)) levels.Add(r.LevelA);
            levels.Sort();
            foreach (var level in levels)
            {
                var ids = new List<string>();
                foreach (var r in _results)
                {
                    if (r.LevelA != level) continue;
                    if (!ids.Contains(r.IdA)) ids.Add(r.IdA);
                    if (!ids.Contains(r.IdB)) ids.Add(r.IdB);
                }
                int ko = 0, total = 0, drawn = 0;
                float rounds = 0;
                foreach (var r in _results)
                {
                    if (r.LevelA != level) continue;
                    total++;
                    if (r.AnyKo) ko++;
                    if (r.Winner < 0) drawn++;
                    rounds += r.RoundsPlayed;
                }
                sb.AppendLine($"== Niveau {level} : {total} sets, durée moyenne {AverageDuration(level):0.0} s, {rounds / Math.Max(1, total):0.0} manches/set, K.O. {100.0 * ko / Math.Max(1, total):0}%, nuls/temps max {drawn} ==");
                foreach (var id in ids)
                {
                    double dur = 0;
                    int n = 0;
                    foreach (var r in _results)
                    {
                        if (r.LevelA != level || (r.IdA != id && r.IdB != id)) continue;
                        dur += r.Duration;
                        n++;
                    }
                    sb.AppendLine($"  {id,-14} victoires {WinRate(id, level) * 100,3:0}%   durée moyenne {dur / Math.Max(1, n),5:0.0} s");
                }
                var unbalanced = new List<string>();
                foreach (var line in UnbalancedMatchups())
                    if (line.StartsWith(level.ToString() + " :", StringComparison.Ordinal)) unbalanced.Add(line);
                if (unbalanced.Count == 0) sb.AppendLine("  Aucun matchup au-delà de 70 %.");
                else
                {
                    sb.AppendLine("  Matchups déséquilibrés (> 70 %) :");
                    foreach (var l in unbalanced) sb.AppendLine("    " + l);
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Simulateur de sets en C# pur (sans Unity) : fait jouer deux sources d'intentions l'une contre l'autre et résume le
    /// combat. Sert aux tests de l'IA et à la QA d'équilibrage (voir README.md).
    /// </summary>
    public static class MatchSimulator
    {
        const float Dt = MatchModel.FixedStep;

        /// <summary>
        /// Simule un set. <paramref name="aiA"/> / <paramref name="aiB"/> : sources d'intentions (si null, une
        /// <see cref="ArchetypeAi"/> Normal graînée par <paramref name="seed"/>). Les sources <see cref="IMatchAware"/> sont
        /// branchées sur le match. <paramref name="maxSeconds"/> borne le temps de combat simulé.
        /// </summary>
        public static SimResult Run(CharacterData a, IIntentSource aiA, CharacterData b, IIntentSource aiB, SetRules rules, int seed, float maxSeconds)
        {
            if (a == null) throw new ArgumentNullException(nameof(a));
            if (b == null) throw new ArgumentNullException(nameof(b));
            rules = rules ?? SetRules.Versus;
            if (aiA == null) aiA = new ArchetypeAi(a, AiLevel.Normal, seed * 2 + 1);
            if (aiB == null) aiB = new ArchetypeAi(b, AiLevel.Normal, seed * 2 + 2);

            FighterModel fa = a.CreateFighter(new Planar(0f, -3f));
            FighterModel fb = b.CreateFighter(new Planar(0f, 3f));
            var set = new SetModel(fa, fb, rules);
            (aiA as IMatchAware)?.Attach(set.Match, 0);
            (aiB as IMatchAware)?.Attach(set.Match, 1);

            int ultimatesA = 0, ultimatesB = 0, projA = 0, projB = 0, heavyA = 0, heavyB = 0;
            float t = 0f, fightTime = 0f;
            bool timedOut = false;
            while (!set.IsFinished)
            {
                if (fightTime >= maxSeconds) { timedOut = true; break; }
                if (set.Phase == SetPhase.Round)
                {
                    FighterIntent ia = aiA.Sample(fa.View, fb.View, Dt);
                    FighterIntent ib = aiB.Sample(fb.View, fa.View, Dt);
                    set.Tick(ia, ib, Dt);
                    fightTime += Dt;
                }
                else set.Tick(FighterIntent.None, FighterIntent.None, Dt);
                t += Dt;

                var events = set.Events;
                for (int i = 0; i < events.Count; i++)
                {
                    MatchEvent e = events[i];
                    switch (e.Type)
                    {
                        case MatchEventType.UltimateStarted: if (e.Fighter == 0) ultimatesA++; else ultimatesB++; break;
                        case MatchEventType.ProjectileSpawned: if (e.Fighter == 0) projA++; else projB++; break;
                        case MatchEventType.HeavyStarted: if (e.Fighter == 0) heavyA++; else heavyB++; break;
                        case MatchEventType.RoundStarted:
                            (aiA as ArchetypeAi)?.Reset();
                            (aiB as ArchetypeAi)?.Reset();
                            break;
                    }
                }
            }

            var res = new SimResult
            {
                IdA = a.Id, IdB = b.Id,
                LevelA = (aiA as ArchetypeAi)?.Level ?? AiLevel.Normal,
                LevelB = (aiB as ArchetypeAi)?.Level ?? AiLevel.Normal,
                Winner = set.IsFinished ? (set.IsSetDraw ? -1 : set.SetWinner) : -1,
                RoundsA = set.WinsA, RoundsB = set.WinsB,
                RoundsPlayed = set.Results.Count + (set.IsFinished ? 0 : 1),
                HpA = fa.Hp, HpB = fb.Hp,
                HpRatioA = fa.View.HpRatio, HpRatioB = fb.View.HpRatio,
                Duration = fightTime,
                TimedOut = timedOut,
                A = Side(fa, ultimatesA, projA, heavyA),
                B = Side(fb, ultimatesB, projB, heavyB),
            };
            foreach (var r in set.Results) if (r.ByKo) res.AnyKo = true;
            return res;
        }

        static SimSideStats Side(FighterModel f, int ultimates, int projectiles, int heavies) =>
            new SimSideStats(f.HitsLanded, f.HitsBlocked, f.TechniquesUsed, projectiles, heavies, f.Substitutions,
                f.PerfectGuards, ultimates, f.UltimatesLanded, f.BestComboHits, f.DamageDealt);

        /// <summary>Simule un set entre deux personnages avec des <see cref="ArchetypeAi"/> de niveaux donnés.</summary>
        public static SimResult Run(CharacterData a, AiLevel levelA, CharacterData b, AiLevel levelB, SetRules rules, int seed, float maxSeconds)
        {
            var aiA = new ArchetypeAi(a, levelA, seed * 2 + 1);
            var aiB = new ArchetypeAi(b, levelB, seed * 2 + 2);
            return Run(a, aiA, b, aiB, rules, seed, maxSeconds);
        }

        /// <summary>
        /// Toutes les paires du roster (une seule fois chacune, sans le miroir), <paramref name="matchesPerPair"/> sets
        /// par paire et par niveau, en alternant les côtés. Les deux IA ont le même niveau.
        /// </summary>
        public static BatchReport RunBatch(IReadOnlyList<CharacterData> roster, IReadOnlyList<AiLevel> levels, int matchesPerPair,
            SetRules rules, int seed, float maxSeconds, bool includeMirror = false)
        {
            var report = new BatchReport();
            foreach (var level in levels)
                RunBatch(report, roster, level, level, matchesPerPair, rules, seed, maxSeconds, includeMirror);
            return report;
        }

        /// <summary>Comme <see cref="RunBatch(IReadOnlyList{CharacterData}, IReadOnlyList{AiLevel}, int, SetRules, int, float, bool)"/> pour un seul couple de niveaux.</summary>
        public static BatchReport RunBatch(IReadOnlyList<CharacterData> roster, AiLevel levelA, AiLevel levelB, int matchesPerPair,
            SetRules rules, int seed, float maxSeconds, bool includeMirror = false)
        {
            var report = new BatchReport();
            RunBatch(report, roster, levelA, levelB, matchesPerPair, rules, seed, maxSeconds, includeMirror);
            return report;
        }

        static void RunBatch(BatchReport report, IReadOnlyList<CharacterData> roster, AiLevel levelA, AiLevel levelB, int matchesPerPair,
            SetRules rules, int seed, float maxSeconds, bool includeMirror)
        {
            for (int i = 0; i < roster.Count; i++)
            {
                for (int j = i; j < roster.Count; j++)
                {
                    if (i == j && !includeMirror) continue;
                    for (int k = 0; k < matchesPerPair; k++)
                    {
                        int s = seed + (i * 31 + j) * 1009 + k * 7919 + (int)levelA * 13 + (int)levelB;
                        // Côtés alternés : A et B ne sont pas strictement symétriques (ordre de résolution).
                        SimResult r = (k & 1) == 0
                            ? Run(roster[i], levelA, roster[j], levelB, rules, s, maxSeconds)
                            : Run(roster[j], levelB, roster[i], levelA, rules, s, maxSeconds);
                        report.Add(r);
                    }
                }
            }
        }
    }
}
