using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Simulation de parcours : le plafond de chaque chapitre doit être atteint à peu près au boss, pas avant.
    /// Le prologue et l'arc 1 reprennent le contenu réel de Core/Story (combats, IA, récompenses de 150/250/300 XP).
    /// Les arcs 2 à 4 et le final sont une hypothèse (6 à 7 combats, 2 récompenses de 250 et 300 XP) à remplacer
    /// par le contenu réel quand il existera.
    /// </summary>
    public class ProgressionPacingTests
    {
        enum Kind { Battle, Reward }

        struct Step
        {
            public Kind Kind;
            public string Id;
            public AiLevel Ai;
            public int Xp;
            public bool IsBoss;
        }

        static Step B(string id, AiLevel ai, bool boss = false) => new Step { Kind = Kind.Battle, Id = id, Ai = ai, IsBoss = boss };
        static Step R(int xp) => new Step { Kind = Kind.Reward, Xp = xp };

        // Un chapitre = ses nœuds de combat et de récompense, dans l'ordre.
        static readonly Step[][] Journey =
        {
            // Prologue : 2 échauffements faciles, boss normal, récompense de 150 XP.
            new[] { B("prologue_c1", AiLevel.Easy), B("prologue_c2", AiLevel.Easy), B("prologue_boss", AiLevel.Normal, true), R(150) },
            // Arc 1 : c1 c2 faciles, c3 normal, récompense 250, c4 normal, c5 difficile, récompense 300, boss difficile.
            new[]
            {
                B("arc1_c1", AiLevel.Easy), B("arc1_c2", AiLevel.Easy), B("arc1_c3", AiLevel.Normal), R(250),
                B("arc1_c4", AiLevel.Normal), B("arc1_c5", AiLevel.Hard), R(300), B("arc1_boss", AiLevel.Hard, true),
            },
            // Arcs 2 à 4 et final : hypothèse.
            new[]
            {
                B("arc2_c1", AiLevel.Normal), B("arc2_c2", AiLevel.Normal), B("arc2_c3", AiLevel.Normal), R(250),
                B("arc2_c4", AiLevel.Hard), B("arc2_c5", AiLevel.Hard), B("arc2_c6", AiLevel.Hard), R(300), B("arc2_boss", AiLevel.Hard, true),
            },
            new[]
            {
                B("arc3_c1", AiLevel.Normal), B("arc3_c2", AiLevel.Normal), B("arc3_c3", AiLevel.Hard), R(250),
                B("arc3_c4", AiLevel.Hard), B("arc3_c5", AiLevel.Hard), B("arc3_c6", AiLevel.Hard), R(300), B("arc3_boss", AiLevel.Hard, true),
            },
            new[]
            {
                B("arc4_c1", AiLevel.Normal), B("arc4_c2", AiLevel.Hard), B("arc4_c3", AiLevel.Hard), R(250),
                B("arc4_c4", AiLevel.Hard), B("arc4_c5", AiLevel.Hard), B("arc4_c6", AiLevel.Hard), R(300), B("arc4_boss", AiLevel.Hard, true),
            },
            new[]
            {
                B("final_c1", AiLevel.Hard), B("final_c2", AiLevel.Hard), B("final_c3", AiLevel.Hard),
                B("final_c4", AiLevel.Hard), B("final_c5", AiLevel.Hard), R(300), B("final_boss", AiLevel.Hard, true),
            },
        };

        /// <summary>Rang obtenu : C contre une IA facile, B sinon (victoires correctes mais pas parfaites).</summary>
        static ComboGrade GradeFor(AiLevel ai) => ai == AiLevel.Easy ? ComboGrade.C : ComboGrade.B;

        sealed class ChapterLog
        {
            public readonly List<int> LevelAfterEachStep = new List<int>();
            public int LevelBeforeBoss;
            public int LevelAtBoss;
            public int LevelUpsDuringChapter;
            public int LevelAfterChapter;
        }

        /// <summary>Joue les chapitres [0, lastChapter] avec la fraction de PV donnée ; renvoie un journal par chapitre.</summary>
        static List<ChapterLog> Play(int lastChapter, float hp, out PlayerProfile profile)
        {
            profile = PlayerProfile.CreateNew();
            var logs = new List<ChapterLog>();
            for (int chapter = 0; chapter <= lastChapter; chapter++)
            {
                var log = new ChapterLog();
                foreach (Step step in Journey[chapter])
                {
                    LevelUpResult up;
                    if (step.Kind == Kind.Battle)
                    {
                        if (step.IsBoss) log.LevelBeforeBoss = profile.Level;
                        up = profile.RecordBattle(step.Id, new BattleResult(true, GradeFor(step.Ai), hp, step.Ai)).LevelUp;
                        if (step.IsBoss) log.LevelAtBoss = profile.Level;
                    }
                    else
                    {
                        up = profile.GrantXp(step.Xp);
                    }
                    if (up.LeveledUp) log.LevelUpsDuringChapter++;
                    log.LevelAfterEachStep.Add(profile.Level);
                    Assert.That(profile.Level, Is.LessThanOrEqualTo(LevelCaps.ForChapter(profile.Story.CurrentChapter)), "jamais au-dessus du plafond");
                }
                log.LevelAfterChapter = profile.Level;
                logs.Add(log);
                if (chapter < ChapterIds.Count - 1) profile.AdvanceChapter();
            }
            return logs;
        }

        [TestCase(0.3f)]
        [TestCase(0.5f)]
        [TestCase(0.6f)]
        public void Prologue_reaches_level_five_exactly_at_the_boss(float hp)
        {
            List<ChapterLog> logs = Play(0, hp, out PlayerProfile profile);
            ChapterLog prologue = logs[0];
            Assert.That(prologue.LevelBeforeBoss, Is.LessThanOrEqualTo(4), "niveau avant le boss");
            Assert.That(prologue.LevelAtBoss, Is.EqualTo(5), "plafond du prologue atteint au boss");
            Assert.That(prologue.LevelUpsDuringChapter, Is.GreaterThanOrEqualTo(3), "le joueur voit monter son niveau pendant le prologue");
        }

        [TestCase(0.3f)]
        [TestCase(0.5f)]
        [TestCase(0.6f)]
        public void Arc_one_climbs_progressively_and_hits_the_cap_at_the_boss(float hp)
        {
            List<ChapterLog> logs = Play(1, hp, out PlayerProfile profile);
            ChapterLog arc1 = logs[1];
            Assert.That(arc1.LevelBeforeBoss, Is.InRange(9, 11), "niveau avant le boss de l'arc 1");
            Assert.That(arc1.LevelAtBoss, Is.EqualTo(12), "plafond de l'arc 1 atteint au boss");
            Assert.That(arc1.LevelUpsDuringChapter, Is.GreaterThanOrEqualTo(3), "au moins 3 montées de niveau visibles pendant l'arc 1");
        }

        [Test]
        public void Entering_arc_one_does_not_release_a_pile_of_levels()
        {
            List<ChapterLog> logs = Play(0, 0.5f, out PlayerProfile profile);
            // Après AdvanceChapter, l'XP conservée du prologue (récompense de 150 XP comprise) ne doit pas faire sauter de plusieurs niveaux.
            Assert.That(profile.Story.CurrentChapter, Is.EqualTo(ChapterIds.Arc1Dragonball));
            Assert.That(profile.Level - logs[0].LevelAfterChapter, Is.InRange(0, 2));
            Assert.That(profile.Level, Is.LessThanOrEqualTo(7));
        }

        [Test]
        public void Skill_points_arrive_gradually_not_in_one_lump()
        {
            Play(1, 0.5f, out PlayerProfile profile);
            Assert.That(profile.Level, Is.EqualTo(12));
            Assert.That(profile.SkillPointsEarned, Is.EqualTo(11));
        }

        [TestCase(0.4f)]
        [TestCase(0.5f)]
        [TestCase(0.7f)]
        public void Later_arcs_reach_their_cap_about_at_the_boss(float hp)
        {
            List<ChapterLog> logs = Play(4, hp, out PlayerProfile profile);
            int[] caps = { 5, 12, 20, 28, 36 };
            for (int chapter = 2; chapter <= 4; chapter++)
            {
                ChapterLog log = logs[chapter];
                Assert.That(log.LevelAtBoss, Is.InRange(caps[chapter] - 2, caps[chapter]), "chapitre " + chapter + " : niveau au boss");
                Assert.That(log.LevelBeforeBoss, Is.GreaterThanOrEqualTo(caps[chapter] - 4), "chapitre " + chapter + " : niveau avant le boss");
                Assert.That(log.LevelUpsDuringChapter, Is.GreaterThanOrEqualTo(4), "chapitre " + chapter + " : montées visibles");
            }
        }

        [TestCase(0.4f)]
        [TestCase(0.5f)]
        [TestCase(0.7f)]
        public void Finishing_the_six_chapters_reaches_level_forty(float hp)
        {
            Play(ChapterIds.Count - 1, hp, out PlayerProfile profile);
            Assert.That(profile.Level, Is.EqualTo(40));
            Assert.That(profile.TotalXp, Is.GreaterThanOrEqualTo(XpCurve.TotalXpForLevel(40)));
            Assert.That(profile.TotalXp, Is.LessThan(XpCurve.TotalXpForLevel(40) * 14 / 10), "pas de gaspillage énorme : le total reste proche du coût");
        }

        [Test]
        public void Defeat_only_playthrough_barely_progresses()
        {
            var p = PlayerProfile.CreateNew();
            for (int i = 0; i < 6; i++) p.RecordBattle("prologue_c1", new BattleResult(false, ComboGrade.D, 0f, AiLevel.Easy));
            Assert.That(p.Level, Is.LessThanOrEqualTo(3), "six défaites valent moins d'un seul combat gagné");
            Assert.That(p.TotalXp, Is.LessThan(XpRewards.Compute(new BattleResult(true, ComboGrade.B, 0.5f, AiLevel.Normal), true).Total));
        }

        [Test]
        public void Replaying_cleared_nodes_still_gives_xp_but_less()
        {
            var p = PlayerProfile.CreateNew();
            var win = new BattleResult(true, ComboGrade.B, 0.5f, AiLevel.Normal);
            int first = p.RecordBattle("prologue_c1", win).Xp.Total;
            int replay = p.RecordBattle("prologue_c1", win).Xp.Total;
            Assert.That(replay, Is.GreaterThan(0));
            Assert.That(replay, Is.LessThan(first));
        }
    }
}
