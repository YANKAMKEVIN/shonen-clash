using System;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>Comportement de l'IA par archétype et par niveau (GDD 7).</summary>
    public class AiArchetypeTests
    {
        const float Dt = MatchModel.FixedStep;

        // ---------------------------------------------------------------------------------------------
        // Banc d'essai : une IA contre un pantin piloté par un script d'intentions
        // ---------------------------------------------------------------------------------------------

        sealed class Rig
        {
            public readonly FighterModel A, B;
            public readonly MatchModel Match;
            public readonly ArchetypeAi Ai;
            public int Tick;
            public int MaxGuardRunBeforeT2;
            int _guardRun;
            public int T2Presses;

            public Rig(string idA, AiLevel level, string idB, float distance, int seed, bool attach = true)
            {
                CharacterData a = Roster.Get(idA), b = Roster.Get(idB);
                A = a.CreateFighter(new Planar(0f, -distance / 2f));
                B = b.CreateFighter(new Planar(0f, distance / 2f));
                Match = new MatchModel(A, B, 600f) { IntroSeconds = 0f };
                Ai = new ArchetypeAi(a, level, seed);
                if (attach) Ai.Attach(Match, 0);
            }

            /// <summary>Fait jouer <paramref name="seconds"/> ; <paramref name="puppet"/> donne l'intention du pantin à chaque tick.</summary>
            public System.Collections.Generic.List<MatchEvent> Run(float seconds, Func<Rig, FighterIntent> puppet, bool keepPuppetAlive = true)
            {
                var events = new System.Collections.Generic.List<MatchEvent>();
                int n = (int)(seconds / Dt);
                for (int i = 0; i < n && Match.Phase != MatchPhase.Finished; i++, Tick++)
                {
                    if (keepPuppetAlive && B.Hp < B.Stats.MaxHp * 0.5f && B.IsAlive) B.SetHp(B.Stats.MaxHp);
                    FighterIntent ia = Ai.Sample(A.View, B.View, Dt);
                    if (ia.GuardHeld) _guardRun++;
                    else if (ia.Technique2Pressed) { T2Presses++; if (_guardRun > MaxGuardRunBeforeT2) MaxGuardRunBeforeT2 = _guardRun; _guardRun = 0; }
                    else _guardRun = 0;
                    Match.Tick(ia, puppet(this), Dt);
                    events.AddRange(Match.Events);
                }
                return events;
            }
        }

        static FighterIntent Passive(Rig r) => FighterIntent.None;

        static int Count(System.Collections.Generic.List<MatchEvent> events, MatchEventType type, int fighter = -2, int slot = -2)
        {
            int c = 0;
            foreach (var e in events)
                if (e.Type == type && (fighter == -2 || e.Fighter == fighter) && (slot == -2 || e.Slot == slot)) c++;
            return c;
        }

        // ---------------------------------------------------------------------------------------------
        // Construction et réglages par niveau
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Constructor_rejects_missing_character()
        {
            Assert.Throws<ArgumentNullException>(() => new ArchetypeAi(null, AiLevel.Normal, 1));
        }

        [Test]
        public void Levels_follow_the_reaction_times_of_the_design()
        {
            var easy = AiLevelSettings.For(AiLevel.Easy);
            var normal = AiLevelSettings.For(AiLevel.Normal);
            var hard = AiLevelSettings.For(AiLevel.Hard);
            Assert.That(easy.ReactionMin, Is.EqualTo(0.35f).Within(1e-4f));
            Assert.That(easy.ReactionMax, Is.EqualTo(0.50f).Within(1e-4f));
            Assert.That(normal.ReactionMin, Is.EqualTo(0.20f).Within(1e-4f));
            Assert.That(normal.ReactionMax, Is.EqualTo(0.30f).Within(1e-4f));
            Assert.That(hard.ReactionMin, Is.EqualTo(0.09f).Within(1e-4f));
            Assert.That(hard.ReactionMax, Is.EqualTo(0.14f).Within(1e-4f));
            Assert.That(easy.PerfectGuard, Is.EqualTo(0f));
            Assert.That(easy.TechniqueUse, Is.LessThan(normal.TechniqueUse));
            Assert.That(easy.ChainRestMin, Is.GreaterThan(hard.ChainRestMax), "Facile : longues pauses entre les enchaînements");
            Assert.That(hard.PerfectGuard, Is.GreaterThan(normal.PerfectGuard));
        }

        [Test]
        public void Attach_reads_the_opponent_and_the_arena()
        {
            var rig = new Rig("goku", AiLevel.Normal, "vegeta", 6f, 1);
            Assert.That(rig.Ai.Opponent, Is.Not.Null);
            Assert.That(rig.Ai.Opponent.Id, Is.EqualTo("vegeta"));
        }

        // ---------------------------------------------------------------------------------------------
        // Déterminisme
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Same_seed_gives_the_same_result()
        {
            foreach (var pair in new[] { ("kevin", "goku"), ("gaara", "naruto"), ("vegeta", "byakuya") })
            {
                var a = Roster.Get(pair.Item1);
                var b = Roster.Get(pair.Item2);
                SimResult r1 = MatchSimulator.Run(a, AiLevel.Normal, b, AiLevel.Hard, SetRules.Versus, 77, 400f);
                SimResult r2 = MatchSimulator.Run(a, AiLevel.Normal, b, AiLevel.Hard, SetRules.Versus, 77, 400f);
                Assert.That(r2.Winner, Is.EqualTo(r1.Winner));
                Assert.That(r2.HpA, Is.EqualTo(r1.HpA));
                Assert.That(r2.HpB, Is.EqualTo(r1.HpB));
                Assert.That(r2.Duration, Is.EqualTo(r1.Duration));
                Assert.That(r2.A.Hits, Is.EqualTo(r1.A.Hits));
                Assert.That(r2.B.Techniques, Is.EqualTo(r1.B.Techniques));
            }
        }

        [Test]
        public void Same_seed_gives_the_same_intents_tick_by_tick()
        {
            var rigA = new Rig("naruto", AiLevel.Hard, "kevin", 5f, 5);
            var rigB = new Rig("naruto", AiLevel.Hard, "kevin", 5f, 5);
            for (int i = 0; i < 1800; i++)
            {
                FighterIntent ia = rigA.Ai.Sample(rigA.A.View, rigA.B.View, Dt);
                FighterIntent ib = rigB.Ai.Sample(rigB.A.View, rigB.B.View, Dt);
                Assert.That(ib, Is.EqualTo(ia), $"tick {i}");
                rigA.Match.Tick(ia, FighterIntent.None, Dt);
                rigB.Match.Tick(ib, FighterIntent.None, Dt);
            }
        }

        [Test]
        public void Different_seeds_do_not_all_play_the_same()
        {
            var hp = new System.Collections.Generic.HashSet<float>();
            for (int s = 1; s <= 12; s++)
                hp.Add(MatchSimulator.Run(Roster.Get("kevin"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, SetRules.Versus, s, 400f).HpA);
            Assert.That(hp.Count, Is.GreaterThan(2));
        }

        // ---------------------------------------------------------------------------------------------
        // Chaque archétype fait ce qui le caractérise
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Zoneur_fires_projectiles_and_keeps_its_distance()
        {
            foreach (var id in new[] { "gaara", "byakuya" })
            {
                var t = AiKit.Play(Roster.Get(id), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 6, 10);
                Assert.That(t.Projectiles / (double)t.Sets, Is.GreaterThanOrEqualTo(3.0), $"{id} : tirs par set");
            }
            // Distance moyenne plus grande que celle d'un combattant de mêlée, face au même adversaire.
            double zone = AiKit.TraceRound(Roster.Get("byakuya"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 3).AverageDistance;
            double melee = AiKit.TraceRound(Roster.Get("vegeta"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 3).AverageDistance;
            Assert.That(zone, Is.GreaterThan(melee + 0.4), $"zoneur {zone:0.0} m, lourd {melee:0.0} m");
        }

        [Test]
        public void Zoneur_shoots_from_afar_at_a_passive_target()
        {
            var rig = new Rig("byakuya", AiLevel.Normal, "kevin", 8f, 3);
            var events = rig.Run(8f, Passive);
            Assert.That(Count(events, MatchEventType.ProjectileSpawned, 0), Is.GreaterThanOrEqualTo(1));
            Assert.That(Count(events, MatchEventType.Hit, 0), Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Zoneur_backs_off_when_the_opponent_closes_in()
        {
            var rig = new Rig("gaara", AiLevel.Normal, "kevin", 1.6f, 4);
            rig.A.SetEnergy(0f);
            float start = rig.Match.Distance;
            // L'adversaire reste collé : le Zoneur doit au moins tenter de se dégager (dash ou recul), donc dépenser de l'endurance.
            float stamina = rig.A.Stamina;
            float minStamina = stamina;
            rig.Run(4f, r => { minStamina = Math.Min(minStamina, r.A.Stamina); return new FighterIntent { MoveY = 1f }; });
            Assert.That(minStamina, Is.LessThan(stamina - 20f), "au moins un dash de repli");
        }

        [Test]
        public void Lourd_uses_heavy_attacks_more_than_a_fast_fighter()
        {
            var heavy = AiKit.Play(Roster.Get("vegeta"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 8, 20);
            var fast = AiKit.Play(Roster.Get("goku"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 8, 20);
            Assert.That(heavy.Heavies / (double)heavy.Sets, Is.GreaterThanOrEqualTo(2.0));
            Assert.That(heavy.Heavies / heavy.Seconds, Is.GreaterThan(fast.Heavies / fast.Seconds));
        }

        [Test]
        public void Lourd_breaks_a_turtling_guard_with_heavy_hits()
        {
            var rig = new Rig("luffy", AiLevel.Normal, "kevin", 3f, 6);
            var events = rig.Run(25f, r => new FighterIntent { GuardHeld = true });
            Assert.That(Count(events, MatchEventType.HeavyStarted, 0), Is.GreaterThanOrEqualTo(2), "coups lourds contre la garde");
            Assert.That(rig.B.GuardBreaksSuffered, Is.GreaterThanOrEqualTo(1), "la garde finit par céder");
        }

        [Test]
        public void Technique_archetype_substitutes_when_juggled()
        {
            int tap = 0;
            Func<Rig, FighterIntent> aggressor = r =>
            {
                tap++;
                return new FighterIntent { MoveY = 1f, AttackPressed = tap % 10 == 0 };
            };
            var rig = new Rig("naruto", AiLevel.Hard, "kevin", 1.5f, 8);
            rig.A.SetEnergy(100f);
            rig.Run(20f, aggressor);
            Assert.That(rig.A.Substitutions, Is.GreaterThanOrEqualTo(2));

            tap = 0;
            var easy = new Rig("naruto", AiLevel.Easy, "kevin", 1.5f, 8);
            easy.A.SetEnergy(100f);
            easy.Run(20f, aggressor);
            Assert.That(easy.A.Substitutions, Is.EqualTo(0), "Facile : jamais de substitution");
        }

        [Test]
        public void Technique_archetype_substitutes_more_than_a_fast_fighter()
        {
            var tech = AiKit.Play(Roster.Get("naruto"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 8, 30);
            var fast = AiKit.Play(Roster.Get("goku"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 8, 30);
            var heavy = AiKit.Play(Roster.Get("vegeta"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 8, 30);
            Assert.That(tech.Substitutions / tech.Seconds, Is.GreaterThan(fast.Substitutions / fast.Seconds));
            Assert.That(tech.Techniques / tech.Seconds, Is.GreaterThan(heavy.Techniques / heavy.Seconds), "techniques en cancel");
        }

        [Test]
        public void Rapide_dodges_a_heavy_attack_with_a_dash_while_the_lourd_guards()
        {
            // Un pantin arme un coup lourd à 2 m : le Rapide esquive (dash) plus souvent que le Lourd, qui garde.
            int Dodges(string id)
            {
                int dodges = 0;
                for (int seed = 1; seed <= 40; seed++)
                {
                    var rig = new Rig(id, AiLevel.Hard, "luffy", 2f, seed);
                    rig.Ai.Settings.Aggression = 0f;
                    rig.Ai.Style.MeleeEngage = 0f;
                    rig.Ai.Style.TechniqueChance = 0f;
                    rig.Ai.Style.DashIn = 0f;
                    rig.Ai.Style.GuardStance = 0f;
                    rig.Run(1.0f, Passive);
                    bool dashed = false;
                    for (int i = 0; i < 90 && !dashed; i++)
                    {
                        FighterIntent ia = rig.Ai.Sample(rig.A.View, rig.B.View, Dt);
                        rig.Match.Tick(ia, new FighterIntent { AttackHeld = true }, Dt);
                        if (rig.A.State == FighterState.Dash) dashed = true;
                    }
                    if (dashed) dodges++;
                }
                return dodges;
            }

            int fast = Dodges("goku");
            int heavy = Dodges("vegeta");
            Assert.That(fast, Is.GreaterThanOrEqualTo(8), "le Rapide esquive");
            Assert.That(fast, Is.GreaterThan(heavy), $"esquives : Rapide {fast}, Lourd {heavy}");
        }

        [Test]
        public void Rapide_chains_long_combos()
        {
            var t = AiKit.Play(Roster.Get("goku"), AiLevel.Normal, Roster.Get("kevin"), AiLevel.Normal, 6, 40);
            Assert.That(t.MaxCombo, Is.GreaterThanOrEqualTo(4), "chaîne de 4 coups");
        }

        [Test]
        public void Rapide_closes_the_distance_with_a_dash()
        {
            var rig = new Rig("ichigo", AiLevel.Hard, "kevin", 9f, 11);
            int dashTicks = 0;
            rig.Run(3f, r => { if (r.A.State == FighterState.Dash) dashTicks++; return FighterIntent.None; });
            Assert.That(dashTicks, Is.GreaterThan(0));
            Assert.That(rig.Match.Distance, Is.LessThan(5f));
        }

        [Test]
        public void Polyvalent_mixes_melee_and_techniques()
        {
            var t = AiKit.Play(Roster.Get("kevin"), AiLevel.Normal, Roster.Get("goku"), AiLevel.Normal, 10, 50);
            Assert.That(t.Hits, Is.GreaterThan(0));
            Assert.That(t.Techniques, Is.GreaterThanOrEqualTo(5));
            Assert.That(t.Heavies, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Ai_approaches_a_distant_passive_target_and_hits_it()
        {
            foreach (var id in new[] { "kevin", "vegeta", "goku", "naruto" })
            {
                var rig = new Rig(id, AiLevel.Normal, "zoro", 9f, 2);
                var events = rig.Run(8f, Passive);
                Assert.That(Count(events, MatchEventType.Hit, 0), Is.GreaterThanOrEqualTo(1), id);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Niveaux de difficulté
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Easy_loses_to_hard_most_of_the_time()
        {
            int hardWins = 0;
            const int matches = 20;
            var kevin = Roster.Get("kevin");
            for (int k = 0; k < matches; k++)
            {
                bool swap = (k & 1) == 1;
                SimResult r = swap
                    ? MatchSimulator.Run(kevin, AiLevel.Easy, kevin, AiLevel.Hard, SetRules.Versus, 300 + k, 400f)
                    : MatchSimulator.Run(kevin, AiLevel.Hard, kevin, AiLevel.Easy, SetRules.Versus, 300 + k, 400f);
                if (r.Winner == (swap ? 1 : 0)) hardWins++;
            }
            Assert.That(hardWins, Is.GreaterThanOrEqualTo(15), $"Difficile gagne {hardWins}/{matches}");
        }

        [Test]
        public void Normal_beats_easy_and_hard_beats_normal_for_most_characters()
        {
            int ok = 0, total = 0;
            foreach (var c in Roster.Playable)
            {
                var easy = AiKit.Play(c, AiLevel.Easy, c, AiLevel.Normal, 6, 700);
                var hard = AiKit.Play(c, AiLevel.Hard, c, AiLevel.Normal, 6, 700);
                total++;
                if (easy.Wins <= 2 && hard.Wins >= 4) ok++;
            }
            Assert.That(ok, Is.GreaterThanOrEqualTo(total - 2), $"{ok}/{total} personnages respectent Facile < Normal < Difficile");
        }

        [Test]
        public void Easy_has_no_perfect_guard_skill_and_hard_has_more_than_normal()
        {
            var kevin = Roster.Get("vegeta");
            var easy = AiKit.Play(kevin, AiLevel.Easy, kevin, AiLevel.Normal, 10, 60);
            Assert.That(AiLevelSettings.For(AiLevel.Easy).PerfectGuard, Is.EqualTo(0f));
            var normal = AiKit.Play(kevin, AiLevel.Normal, kevin, AiLevel.Normal, 10, 60);
            var hard = AiKit.Play(kevin, AiLevel.Hard, kevin, AiLevel.Normal, 10, 60);
            Assert.That(easy.PerfectGuards / easy.Seconds, Is.LessThan(0.5 * normal.PerfectGuards / normal.Seconds), "Facile : seulement des gardes parfaites par hasard");
            Assert.That(hard.PerfectGuards / hard.Seconds, Is.GreaterThan(normal.PerfectGuards / normal.Seconds));
        }

        [Test]
        public void Easy_uses_fewer_techniques_and_attacks_less_than_normal()
        {
            var c = Roster.Get("kevin");
            var easy = AiKit.Play(c, AiLevel.Easy, c, AiLevel.Normal, 10, 90);
            var normal = AiKit.Play(c, AiLevel.Normal, c, AiLevel.Normal, 10, 90);
            Assert.That(easy.Techniques / easy.Seconds, Is.LessThan(normal.Techniques / normal.Seconds));
            Assert.That(easy.Hits / easy.Seconds, Is.LessThan(normal.Hits / normal.Seconds), "pauses plus longues entre les enchaînements");
        }

        [Test]
        public void Reaction_time_delays_the_guard_against_a_heavy_attack()
        {
            // L'adversaire (pantin) arme un coup lourd à 1,5 m ; on mesure le premier tick de garde de l'IA.
            double Median(AiLevel level)
            {
                var times = new System.Collections.Generic.List<double>();
                for (int seed = 1; seed <= 40; seed++)
                {
                    var rig = new Rig("vegeta", level, "luffy", 1.6f, seed);
                    var settings = rig.Ai.Settings;
                    settings.Mistake = 0f;
                    settings.GuardSkill = 1f;
                    settings.PerfectGuard = 0f;
                    settings.Aggression = 0f;
                    rig.Ai.Style.GuardResponse = 1f;
                    rig.Ai.Style.DodgeResponse = 0f;
                    rig.Ai.Style.MeleeEngage = 0f;
                    rig.Ai.Style.TechniqueChance = 0f;
                    rig.Ai.Style.DashIn = 0f;
                    rig.Ai.Style.GuardStance = 0f;
                    rig.Run(1.0f, Passive);   // remplit l'historique de lecture
                    int first = -1;
                    for (int i = 0; i < 90 && first < 0; i++)
                    {
                        FighterIntent ia = rig.Ai.Sample(rig.A.View, rig.B.View, Dt);
                        if (ia.GuardHeld) first = i;
                        rig.Match.Tick(ia, new FighterIntent { AttackHeld = true }, Dt);
                    }
                    if (first >= 0) times.Add(first * Dt);
                }
                times.Sort();
                return times.Count == 0 ? double.PositiveInfinity : times[times.Count / 2];
            }

            double easy = Median(AiLevel.Easy);
            double hard = Median(AiLevel.Hard);
            Assert.That(hard, Is.LessThan(easy), $"réaction Difficile {hard:0.00} s, Facile {easy:0.00} s");
        }

        [Test]
        public void Attached_ai_takes_fewer_projectile_hits_than_a_blind_easy_one()
        {
            // Un tireur lance un projectile toutes les ~1,2 s ; un défenseur Difficile en prend moins qu'un défenseur Facile.
            int Hits(AiLevel level)
            {
                int total = 0;
                for (int seed = 1; seed <= 6; seed++)
                {
                    var rig = new Rig("kevin", level, "byakuya", 8f, seed);
                    rig.B.SetEnergy(100f);
                    int n = 0;
                    var events = rig.Run(30f, r =>
                    {
                        n++;
                        if (r.B.Energy < 40f) r.B.SetEnergy(100f);
                        return new FighterIntent { Technique2Pressed = n % 70 == 0 };
                    });
                    foreach (var e in events)
                        if (e.Type == MatchEventType.Hit && e.Fighter == 1 && e.TechniqueId == "byakuya_t2") total++;
                }
                return total;
            }

            int easy = Hits(AiLevel.Easy);
            int hard = Hits(AiLevel.Hard);
            Assert.That(hard, Is.LessThan(easy), $"projectiles reçus : Difficile {hard}, Facile {easy}");
        }

        [Test]
        public void Ultimate_is_used_when_the_gauge_is_full()
        {
            foreach (var level in new[] { AiLevel.Normal, AiLevel.Hard })
            {
                var rig = new Rig("goku", level, "kevin", 3f, 12);
                rig.A.SetUltimateGauge(3f);
                var events = rig.Run(12f, Passive);
                Assert.That(Count(events, MatchEventType.UltimateStarted, 0), Is.GreaterThanOrEqualTo(1), level.ToString());
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Boss (GDD 5.3)
        // ---------------------------------------------------------------------------------------------

        [TestCase("gardien_noyau")]
        [TestCase("ombre_noyau")]
        public void Boss_in_phase_two_telegraphs_then_uses_technique_two(string bossId)
        {
            var rig = new Rig(bossId, AiLevel.Normal, "kevin", 6f, 21);
            rig.A.SetHp(rig.A.Stats.MaxHp * 0.4f);
            Assert.That(rig.A.PhaseTwoReached, Is.True);
            rig.A.SetEnergy(100f);
            var events = rig.Run(15f, Passive);
            Assert.That(Count(events, MatchEventType.TechniqueStarted, 0, 1), Is.GreaterThanOrEqualTo(1), "technique 2 lancée");
            Assert.That(rig.T2Presses, Is.GreaterThanOrEqualTo(1));
            Assert.That(rig.MaxGuardRunBeforeT2, Is.GreaterThanOrEqualTo((int)(0.55f / Dt)), "pose de télégraphie d'au moins 0,6 s avant l'attaque");
            Assert.That(rig.MaxGuardRunBeforeT2, Is.LessThanOrEqualTo((int)(0.95f / Dt)), "mais pas interminable");
        }

        [TestCase("gardien_noyau")]
        [TestCase("ombre_noyau")]
        public void Boss_uses_technique_two_more_in_phase_two(string bossId)
        {
            int T2(bool phaseTwo)
            {
                int total = 0;
                for (int seed = 1; seed <= 5; seed++)
                {
                    var rig = new Rig(bossId, AiLevel.Normal, "kevin", 6f, seed);
                    if (phaseTwo) rig.A.SetHp(rig.A.Stats.MaxHp * 0.4f);
                    else rig.A.SetHp(rig.A.Stats.MaxHp);
                    var events = rig.Run(25f, Passive);
                    total += Count(events, MatchEventType.TechniqueStarted, 0, 1);
                }
                return total;
            }

            int p1 = T2(false);
            int p2 = T2(true);
            Assert.That(p2, Is.GreaterThan(p1), $"technique 2 : phase 1 = {p1}, phase 2 = {p2}");
            Assert.That(p2, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void Non_boss_never_telegraphs_with_the_boss_pose()
        {
            var rig = new Rig("kevin", AiLevel.Normal, "goku", 6f, 21);
            rig.A.SetEnergy(100f);
            rig.Run(15f, Passive);
            Assert.That(rig.MaxGuardRunBeforeT2, Is.LessThan((int)(0.55f / Dt)));
        }

        // ---------------------------------------------------------------------------------------------
        // Robustesse
        // ---------------------------------------------------------------------------------------------

        /// <summary>Source qui vérifie, à chaque tick, que les intentions de l'IA sont légales vis-à-vis de l'état du combattant.</summary>
        sealed class CheckedSource : IIntentSource, IMatchAware
        {
            readonly ArchetypeAi _inner;
            readonly CharacterData _data;
            public int Samples;
            public CheckedSource(ArchetypeAi inner, CharacterData data) { _inner = inner; _data = data; }
            public void Attach(MatchModel match, int slot) => _inner.Attach(match, slot);

            public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
            {
                FighterIntent i = _inner.Sample(self, opponent, dt);
                Samples++;
                Assert.That(float.IsNaN(i.MoveX) || float.IsNaN(i.MoveY), Is.False, "mouvement NaN");
                Assert.That(Math.Abs(i.MoveX), Is.LessThanOrEqualTo(1.0001f));
                Assert.That(Math.Abs(i.MoveY), Is.LessThanOrEqualTo(1.0001f));
                if (i.UltimatePressed) Assert.That(self.UltimateReady, Is.True, "ultime sans jauge pleine");
                for (int s = 0; s < 3; s++)
                    if (i.TechniquePressed(s)) Assert.That(self.TechniqueReady(s), Is.True, $"technique {s} non payable");
                if (i.SubstitutePressed)
                {
                    Assert.That(self.State, Is.EqualTo(FighterState.Hitstun));
                    Assert.That(self.Energy, Is.GreaterThanOrEqualTo(_data.Stats.SubstituteEnergyCost));
                }
                if (i.DashPressed && self.State != FighterState.Knockdown)
                    Assert.That(self.Stamina, Is.GreaterThanOrEqualTo(_data.Stats.DashStaminaCost - 1f), "dash sans endurance");
                return i;
            }
        }

        [Test]
        public void Intents_are_always_legal_over_many_matches()
        {
            var rng = new Random(2026);
            var all = Roster.All;
            var levels = new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard };
            for (int k = 0; k < 40; k++)
            {
                var a = all[rng.Next(all.Count)];
                var b = all[rng.Next(all.Count)];
                var la = levels[rng.Next(3)];
                var lb = levels[rng.Next(3)];
                var ca = new CheckedSource(new ArchetypeAi(a, la, k * 2 + 1), a);
                var cb = new CheckedSource(new ArchetypeAi(b, lb, k * 2 + 2), b);
                MatchSimulator.Run(a, ca, b, cb, SetRules.Versus, k, 400f);
                Assert.That(ca.Samples, Is.GreaterThan(100));
            }
        }

        [Test]
        public void Sample_does_not_allocate_per_tick()
        {
            var rig = new Rig("gaara", AiLevel.Hard, "goku", 6f, 3);
            var other = new ArchetypeAi(Roster.Get("goku"), AiLevel.Hard, 4);
            other.Attach(rig.Match, 1);
            // Échauffement : JIT, tables de la classe Roster, historique.
            for (int i = 0; i < 600; i++)
                rig.Match.Tick(rig.Ai.Sample(rig.A.View, rig.B.View, Dt), other.Sample(rig.B.View, rig.A.View, Dt), Dt);

            var fa = rig.A.View;
            var fb = rig.B.View;
            long before = GC.GetAllocatedBytesForCurrentThread();
            int sink = 0;
            for (int i = 0; i < 20000; i++)
            {
                FighterIntent r = rig.Ai.Sample(fa, fb, Dt);
                if (r.AttackPressed) sink++;
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.EqualTo(0), $"{allocated} octets alloués en 20000 ticks ({sink})");
        }

        [Test]
        public void Reset_can_be_called_at_any_time()
        {
            var rig = new Rig("zoro", AiLevel.Hard, "luffy", 4f, 9);
            for (int i = 0; i < 20; i++)
            {
                rig.Run(1.3f, Passive);
                rig.Ai.Reset();
            }
            Assert.Pass();
        }
    }
}
