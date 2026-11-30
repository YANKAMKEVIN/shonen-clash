using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Fuzz des invariants du combat : des milliers de manches MatchModel pilotées par des intentions aléatoires
    /// (graine fixe, donc reproductible) et vérification, à chaque tick, des règles qui ne doivent jamais casser.
    /// </summary>
    public class FuzzInvariantTests
    {
        const float Dt = MatchModel.FixedStep;

        /// <summary>Pilote aléatoire « collant » : les boutons maintenus durent plusieurs ticks (coups lourds, garde).</summary>
        sealed class RandomPilot
        {
            readonly Random _rng;
            float _mx, _my;
            bool _atkHeld, _guardHeld;
            public RandomPilot(Random rng) { _rng = rng; }

            public FighterIntent Next()
            {
                if (_rng.NextDouble() < 0.08) { _mx = (float)(_rng.NextDouble() * 2 - 1); _my = (float)(_rng.NextDouble() * 2 - 1); }
                if (_rng.NextDouble() < 0.06) _atkHeld = !_atkHeld;
                if (_rng.NextDouble() < 0.05) _guardHeld = !_guardHeld;
                bool atkPressed = _rng.NextDouble() < 0.12;
                return new FighterIntent
                {
                    MoveX = _mx, MoveY = _my,
                    AttackPressed = atkPressed, AttackHeld = _atkHeld || atkPressed,
                    GuardHeld = _guardHeld,
                    DashPressed = _rng.NextDouble() < 0.03,
                    Technique1Pressed = _rng.NextDouble() < 0.015,
                    Technique2Pressed = _rng.NextDouble() < 0.015,
                    Technique3Pressed = _rng.NextDouble() < 0.01,
                    UltimatePressed = _rng.NextDouble() < 0.03,
                    SubstitutePressed = _rng.NextDouble() < 0.02,
                };
            }
        }

        static bool DealsDamage(in MatchEvent e) =>
            (e.Type == MatchEventType.Hit || e.Type == MatchEventType.Blocked || e.Type == MatchEventType.Killed
             || e.Type == MatchEventType.GuardBroken || e.Type == MatchEventType.CinematicEnded) && e.Amount > 0f;

        /// <summary>Résumé de couverture : ce que le fuzz a réellement exercé.</summary>
        sealed class Coverage
        {
            public int Rounds, Kos, TimeOuts, SuddenDeaths, Draws, Cinematics, CinematicsAfterGong, KoOnCinematicStartTick, UltimateTrades;
        }

        static void PlayRound(Random rng, Coverage cov, List<string> failures)
        {
            IReadOnlyList<CharacterData> all = Roster.All;
            CharacterData ca = all[rng.Next(all.Count)], cb = all[rng.Next(all.Count)];
            var a = ca.CreateFighter(new Planar(0f, -2f));
            var b = cb.CreateFighter(new Planar(0f, 2f));
            var m = new MatchModel(a, b, 4f + (float)rng.NextDouble() * 8f) { IntroSeconds = 0.1f, SuddenDeathSeconds = 3f };
            // Départ varié : PV bas (K.O. rapides) ou hauts (fin au temps), jauges pleines (cinématiques fréquentes),
            // égalité parfois (mort subite).
            float hp = rng.NextDouble() < 0.5 ? 0.04f + (float)rng.NextDouble() * 0.3f : 0.5f + (float)rng.NextDouble() * 0.5f;
            a.SetHp(a.Stats.MaxHp * hp);
            b.SetHp(rng.NextDouble() < 0.4 ? b.Stats.MaxHp * hp : b.Stats.MaxHp * (0.04f + (float)rng.NextDouble() * 0.9f));
            if (rng.NextDouble() < 0.7) a.SetUltimateGauge(FighterModel.UltimateBarsMax);
            if (rng.NextDouble() < 0.7) b.SetUltimateGauge(FighterModel.UltimateBarsMax);
            a.SetEnergy(a.Stats.EnergyMax * (float)rng.NextDouble());
            b.SetEnergy(b.Stats.EnergyMax * (float)rng.NextDouble());

            var pa = new RandomPilot(rng);
            var pb = new RandomPilot(rng);
            // Quelques manches passives à PV égaux : fin au temps, mort subite puis nul.
            bool passive = rng.NextDouble() < 0.03;
            if (passive) b.SetHp(b.Stats.MaxHp * a.Hp / a.Stats.MaxHp);
            string tag = $"{ca.Id} vs {cb.Id}";
            int roundFinished = 0;
            float cinematicStartedAt = -1f;
            float t = 0f, finishedAt = -1f;
            float hpAAtFinish = 0f, hpBAtFinish = 0f;
            bool cinematicAtFinish = false;

            while (t < 60f)
            {
                bool wasFinished = m.Phase == MatchPhase.Finished;
                FighterIntent ia = pa.Next(), ib = pb.Next();
                if (passive) ia = ib = FighterIntent.None;
                m.Tick(ia, ib, Dt);
                t += Dt;

                bool startedThisTick = false, finishedThisTick = false;
                foreach (var e in m.Events)
                {
                    if (e.Type == MatchEventType.RoundFinished) { roundFinished++; finishedThisTick = true; }
                    if (e.Type == MatchEventType.CinematicStarted) { startedThisTick = true; cinematicStartedAt = t; cov.Cinematics++; }
                    if (wasFinished && DealsDamage(e)) failures.Add($"{tag} : {e.Type} ({e.Amount:0.#}) après la fin de manche");
                }
                if (startedThisTick && finishedThisTick && m.WonByKo) cov.KoOnCinematicStartTick++;
                if (startedThisTick && m.UltimateTradePending) cov.UltimateTrades++;

                foreach (var f in new[] { m.A, m.B })
                    if (f.Hp < 0f || f.Hp > f.Stats.MaxHp + 1e-3f || float.IsNaN(f.Hp))
                        failures.Add($"{tag} : PV hors bornes ({f.Hp}) pour {f.Name}");
                    else if (f.Hp <= 0f && f.IsAlive)
                        failures.Add($"{tag} : {f.Name} à 0 PV mais vivant (état {f.State}, t = {t:0.00})");

                if (m.CinematicActive && cinematicStartedAt >= 0f && t - cinematicStartedAt > m.CinematicDuration + 2 * Dt)
                    failures.Add($"{tag} : cinématique jamais terminée ({t - cinematicStartedAt:0.00} s)");

                if (finishedThisTick)
                {
                    finishedAt = t;
                    hpAAtFinish = m.A.Hp; hpBAtFinish = m.B.Hp;
                    cinematicAtFinish = m.CinematicActive;
                }
                if (wasFinished && (m.A.Hp != hpAAtFinish || m.B.Hp != hpBAtFinish))
                {
                    failures.Add($"{tag} : PV modifiés après la fin de manche");
                    hpAAtFinish = m.A.Hp; hpBAtFinish = m.B.Hp;
                }
                // Une fois fini, on laisse tourner 6 s de plus pour vérifier la stabilité et la fin de cinématique.
                if (finishedAt >= 0f && t - finishedAt > 6f) break;
            }

            cov.Rounds++;
            if (roundFinished != 1) failures.Add($"{tag} : {roundFinished} RoundFinished au lieu d'un seul");
            if (m.Phase != MatchPhase.Finished) { failures.Add($"{tag} : manche pas finie en 60 s"); return; }
            if (m.CinematicActive) failures.Add($"{tag} : cinématique encore active 6 s après la fin");
            if (cinematicAtFinish) cov.CinematicsAfterGong++;
            if (m.IsDraw) { cov.Draws++; if (m.Winner != -1) failures.Add($"{tag} : nul avec un vainqueur"); }
            else
            {
                if (m.Winner < 0) failures.Add($"{tag} : ni nul ni vainqueur");
                else if (!m.Get(m.Winner).IsAlive) failures.Add($"{tag} : le vainqueur est K.O.");
                else if (m.WonByKo && m.Get(1 - m.Winner).IsAlive) failures.Add($"{tag} : victoire par K.O. sans K.O.");
            }
            if (m.WonByKo) cov.Kos++; else if (!m.IsDraw) cov.TimeOuts++;
            if (m.WentToSuddenDeath) cov.SuddenDeaths++;
        }

        [Test]
        public void Thousands_of_random_rounds_never_break_the_invariants()
        {
            var rng = new Random(20261123);
            var cov = new Coverage();
            var failures = new List<string>();
            for (int i = 0; i < 2000 && failures.Count < 20; i++) PlayRound(rng, cov, failures);

            TestContext.WriteLine($"manches {cov.Rounds}, K.O. {cov.Kos}, au temps {cov.TimeOuts}, nulles {cov.Draws}, " +
                $"mort subite {cov.SuddenDeaths}, cinématiques {cov.Cinematics}, cinématique au gong {cov.CinematicsAfterGong}, " +
                $"K.O. au tick d'une cinématique {cov.KoOnCinematicStartTick}, échanges d'ultimes {cov.UltimateTrades}");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
            // Le fuzz doit vraiment couvrir les cas visés.
            Assert.That(cov.Kos, Is.GreaterThan(400));
            Assert.That(cov.TimeOuts + cov.Draws, Is.GreaterThan(100));
            Assert.That(cov.Cinematics, Is.GreaterThan(200));
            Assert.That(cov.SuddenDeaths, Is.GreaterThan(0));
            Assert.That(cov.UltimateTrades, Is.GreaterThan(0), "au moins un échange d'ultimes (deux ultimes sur le même tick)");
        }

        /// <summary>
        /// Cas trouvé par le fuzz ciblé (K.O. sur le tick où une cinématique démarre) : Tessa tue Sora (1 PV) avec sa zone
        /// sur le tick même où le Kaméhaméha amplifié de Sora, déjà en vol, touche Tessa. Avant correction, le mort lançait
        /// la cinématique, repassait « vivant » à 0 PV et pouvait gagner la manche.
        /// </summary>
        [Test]
        public void Ko_on_the_tick_an_ultimate_projectile_connects_does_not_start_a_cinematic()
        {
            var a = Roster.Get("sora").CreateFighter(new Planar(0f, 0f));
            var b = Roster.Get("tessa").CreateFighter(new Planar(0f, 3f));
            var m = new MatchModel(a, b, 30f) { IntroSeconds = 0f };
            a.SetHp(1f);
            a.SetUltimateGauge(FighterModel.UltimateBarsMax);
            b.SetEnergy(100f);
            bool cinematic = false;
            for (int t = 0; t < 400 && m.Phase != MatchPhase.Finished; t++)
            {
                m.Tick(new FighterIntent { UltimatePressed = t == 30 }, new FighterIntent { Technique2Pressed = t == 36 }, Dt);
                foreach (var e in m.Events) if (e.Type == MatchEventType.CinematicStarted) cinematic = true;
                Assert.That(a.Hp > 0f || !a.IsAlive, Is.True, $"tick {t} : Sora à 0 PV mais vivant ({a.State})");
            }
            Assert.That(cinematic, Is.False, "un combattant K.O. ne lance pas de cinématique");
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m.Winner, Is.EqualTo(1));
            Assert.That(m.WonByKo, Is.True);
        }
    }
}
