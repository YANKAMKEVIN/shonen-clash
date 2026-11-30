using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Équité P1/P2 : la simulation ne doit pas avantager l'emplacement A (l'hôte en PvP). Mêmes intentions, emplacements
    /// inversés, positions en miroir : le résultat doit être exactement le miroir.
    /// </summary>
    public class SlotSymmetryTests
    {
        const float Dt = MatchModel.FixedStep;

        sealed class Outcome
        {
            public int Winner; public bool Draw, Ko; public float HpFirst, HpSecond; public int Ticks;
            public override string ToString() => $"vainqueur {Winner} nul {Draw} ko {Ko} PV {HpFirst:0.###}/{HpSecond:0.###} ticks {Ticks}";
        }

        /// <summary>
        /// Joue « premier » contre « second » avec les intentions données ; <paramref name="swap"/> met le premier en B.
        /// Le résultat est toujours exprimé du point de vue du premier (0 = premier gagne).
        /// </summary>
        static Outcome Play(string first, string second, Func<int, FighterIntent> firstIntent, Func<int, FighterIntent> secondIntent,
            bool swap, Action<FighterModel, FighterModel> setup = null, int maxTicks = 3000)
        {
            FighterModel f = Roster.Get(first).CreateFighter(new Planar(0f, swap ? 1.5f : -1.5f));
            FighterModel s = Roster.Get(second).CreateFighter(new Planar(0f, swap ? -1.5f : 1.5f));
            setup?.Invoke(f, s);
            var m = swap ? new MatchModel(s, f, 20f) : new MatchModel(f, s, 20f);
            m.IntroSeconds = 0f;
            int t = 0;
            for (; t < maxTicks && m.Phase != MatchPhase.Finished; t++)
            {
                FighterIntent fi = firstIntent(t), si = secondIntent(t);
                if (swap) m.Tick(si, fi, Dt); else m.Tick(fi, si, Dt);
            }
            int w = m.Winner < 0 ? -1 : (swap ? 1 - m.Winner : m.Winner);
            return new Outcome { Winner = w, Draw = m.IsDraw, Ko = m.WonByKo, HpFirst = f.Hp, HpSecond = s.Hp, Ticks = t };
        }

        static void AssertMirror(string first, string second, Func<int, FighterIntent> fi, Func<int, FighterIntent> si,
            Action<FighterModel, FighterModel> setup = null, string because = "")
        {
            Outcome asA = Play(first, second, fi, si, false, setup);
            Outcome asB = Play(first, second, fi, si, true, setup);
            Assert.That(asB.ToString(), Is.EqualTo(asA.ToString()), because);
        }

        static Func<int, FighterIntent> At(int tick, FighterIntent intent) => t => t == tick ? intent : FighterIntent.None;

        [Test]
        public void Simultaneous_light_hits_trade_the_same_way_on_both_slots()
        {
            var jab = new FighterIntent { AttackPressed = true };
            AssertMirror("sora", "mio", At(5, jab), At(5, jab), (a, b) => { a.SetHp(20f); b.SetHp(20f); });
        }

        [Test]
        public void Simultaneous_zone_techniques_both_land()
        {
            // Gatling (Brakka) et Tatsumaki (Ilan) partent sur le même tick : chacun doit toucher l'autre, quel que soit son slot.
            var t2 = new FighterIntent { Technique2Pressed = true };
            AssertMirror("brakka", "brakka", At(5, t2), At(5, t2), (a, b) => { a.SetEnergy(100f); b.SetEnergy(100f); });
            Outcome o = Play("brakka", "brakka", At(5, t2), At(5, t2), false, (a, b) => { a.SetEnergy(100f); b.SetEnergy(100f); }, 120);
            Assert.That(o.HpFirst, Is.EqualTo(o.HpSecond), "échange égal");
            Assert.That(o.HpFirst, Is.LessThan(Roster.Get("brakka").Stats.MaxHp), "les deux zones ont touché");
        }

        [Test]
        public void Zone_against_ultimate_on_the_same_tick_does_not_depend_on_the_slot()
        {
            // Ilan (ultime Asura, ruée) contre Tessa (Tsunami de sable, zone) réglés pour s'ouvrir sur le même tick.
            var ulti = new FighterIntent { UltimatePressed = true };
            var zone = new FighterIntent { Technique2Pressed = true };
            for (int off = -3; off <= 3; off++)
            {
                int o = off;
                AssertMirror("ilan", "tessa", At(10, ulti), At(10 + o, zone),
                    (a, b) => { a.SetUltimateGauge(FighterModel.UltimateBarsMax); b.SetEnergy(100f); }, $"décalage {o}");
            }
        }

        [Test]
        public void Two_ultimates_connecting_on_the_same_tick_favour_nobody()
        {
            var ulti = new FighterIntent { UltimatePressed = true };
            AssertMirror("ilan", "ilan", At(5, ulti), At(5, ulti),
                (a, b) => { a.SetUltimateGauge(FighterModel.UltimateBarsMax); b.SetUltimateGauge(FighterModel.UltimateBarsMax); });
        }

        /// <summary>
        /// Combats aléatoires rejoués en miroir. L'égalité exacte n'est pas exigée partout : dans un échange, les gains de
        /// jauge d'ultime (donnés et reçus) s'additionnent dans un ordre qui dépend de l'emplacement, et l'arrondi des
        /// flottants peut faire franchir le seuil d'une barre un tick plus tôt. Exigé : presque tous les combats en miroir
        /// exact, et aucun avantage mesurable pour l'emplacement A.
        /// </summary>
        [Test]
        public void Random_mirrored_fights_end_as_mirrors_without_slot_advantage()
        {
            var rng = new Random(5);
            var ids = new List<string>();
            foreach (var c in Roster.Playable) ids.Add(c.Id);
            int exact = 0, winsAsA = 0, winsAsB = 0;
            var diffs = new List<string>();
            const int fights = 150;
            for (int k = 0; k < fights; k++)
            {
                string first = ids[rng.Next(ids.Count)], second = ids[rng.Next(ids.Count)];
                var listF = Script(rng.Next(), 3000);
                var listS = Script(rng.Next(), 3000);
                Action<FighterModel, FighterModel> setup = (a, b) =>
                {
                    a.SetUltimateGauge(2.5f); b.SetUltimateGauge(2.5f); a.SetEnergy(60f); b.SetEnergy(60f);
                };
                Outcome asA = Play(first, second, t => listF[t], t => listS[t], false, setup);
                Outcome asB = Play(first, second, t => listF[t], t => listS[t], true, setup);
                if (asA.ToString() == asB.ToString()) exact++;
                else diffs.Add($"{first} vs {second} ({k}) : A {asA} / B {asB}");
                if (asA.Winner == 0) winsAsA++;
                if (asB.Winner == 0) winsAsB++;
            }
            TestContext.WriteLine($"miroirs exacts {exact}/{fights}, victoires du premier en A {winsAsA}, en B {winsAsB}\n" + string.Join("\n", diffs));
            Assert.That(exact, Is.GreaterThanOrEqualTo(fights * 95 / 100), string.Join("\n", diffs));
            Assert.That(Math.Abs(winsAsA - winsAsB), Is.LessThanOrEqualTo(3), "pas d'avantage pour l'emplacement A");
        }

        static List<FighterIntent> Script(int seed, int n)
        {
            var rng = new Random(seed);
            var list = new List<FighterIntent>(n);
            float mx = 0f, my = 0f; bool held = false, guard = false;
            for (int i = 0; i < n; i++)
            {
                if (rng.NextDouble() < 0.08) { mx = (float)(rng.NextDouble() * 2 - 1); my = (float)(rng.NextDouble() * 2 - 1); }
                if (rng.NextDouble() < 0.05) held = !held;
                if (rng.NextDouble() < 0.05) guard = !guard;
                bool atk = rng.NextDouble() < 0.12;
                list.Add(new FighterIntent
                {
                    MoveX = mx, MoveY = my, AttackPressed = atk, AttackHeld = held || atk, GuardHeld = guard,
                    DashPressed = rng.NextDouble() < 0.03, Technique1Pressed = rng.NextDouble() < 0.015,
                    Technique2Pressed = rng.NextDouble() < 0.015, UltimatePressed = rng.NextDouble() < 0.02,
                    SubstitutePressed = rng.NextDouble() < 0.02,
                });
            }
            return list;
        }
    }
}
