using System.Collections.Generic;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    /// <summary>Outils partagés des tests P1 : combattants, techniques types, boucles de simulation.</summary>
    static class TestKit
    {
        public const float Dt = MatchModel.FixedStep;
        public static readonly Planar Forward = new Planar(0f, 1f);

        public static FighterModel Fighter(float x, float z, FighterStats stats = null) =>
            new FighterModel(stats ?? new FighterStats(), "T", new Planar(x, z));

        public static int Ticks(float seconds) => (int)System.Math.Round(seconds / Dt);

        /// <summary>Match sans intro : après ce premier tick, la phase est Fighting.</summary>
        public static MatchModel Fighting(FighterModel a, FighterModel b, float round = 90f)
        {
            var m = new MatchModel(a, b, round) { IntroSeconds = 0f };
            m.Tick(FighterIntent.None, FighterIntent.None, Dt);
            return m;
        }

        /// <summary>Fait tourner le match et accumule tous les événements émis.</summary>
        public static List<MatchEvent> Run(MatchModel m, FighterIntent ia, FighterIntent ib, float seconds, List<MatchEvent> into = null)
        {
            var events = into ?? new List<MatchEvent>();
            int n = Ticks(seconds);
            for (int i = 0; i < n; i++)
            {
                m.Tick(ia, ib, Dt);
                events.AddRange(m.Events);
            }
            return events;
        }

        public static void Advance(FighterModel f, FighterIntent intent, float seconds)
        {
            int n = Ticks(seconds);
            for (int i = 0; i < n; i++) { f.Tick(intent, Forward, Dt); f.Integrate(Dt); }
        }

        public static TechniqueDef Projectile(float cost = 25f, float range = 14f, float damage = 70f, float speed = 18f) => new TechniqueDef
        {
            Id = "test_tir", DisplayName = "Tir test", Kind = TechniqueKind.Projectile, EnergyCost = cost,
            Startup = 0.2f, Active = 0.08f, Recovery = 0.35f, Damage = damage, Range = range, Speed = speed, Radius = 0.4f, Knockback = 4f,
        };

        public static TechniqueDef Zone(float radius = 3.2f, float delay = 0.35f) => new TechniqueDef
        {
            Id = "test_zone", DisplayName = "Zone test", Kind = TechniqueKind.Zone, EnergyCost = 30f,
            Startup = delay, Active = 0.12f, Recovery = 0.45f, Damage = 90f, Range = radius, Knockback = 5f,
        };

        public static TechniqueDef Rush(float range = 9f, bool teleport = false) => new TechniqueDef
        {
            Id = "test_ruee", DisplayName = "Ruée test", Kind = TechniqueKind.Rush, EnergyCost = 30f,
            Startup = 0.4f, Active = 0.1f, Recovery = 0.4f, Damage = 95f, Range = range, Speed = 20f, Knockback = 6f, Teleport = teleport,
        };

        public static TechniqueDef UltimateRush(float damage = 300f, float range = 6f) => new TechniqueDef
        {
            Id = "test_ulti", DisplayName = "Ultime test", Kind = TechniqueKind.Rush, IsUltimate = true, EnergyCost = 0f,
            Startup = 0.45f, Active = 0.12f, Recovery = 0.6f, Damage = damage, Range = range, Speed = 22f, Knockback = 8f,
            Knockdown = true, CinematicSeconds = 3.5f,
        };

        public static TechniqueDef UltimateProjectile() => new TechniqueDef
        {
            Id = "test_ulti_tir", DisplayName = "Ultime tir test", Kind = TechniqueKind.Projectile, IsUltimate = true,
            Startup = 0.6f, Active = 0.12f, Recovery = 0.6f, Damage = 340f, Range = 18f, Speed = 26f, Radius = 0.9f,
            Knockback = 8f, Knockdown = true, CinematicSeconds = 3.5f,
        };

        public static int Count(List<MatchEvent> events, MatchEventType type)
        {
            int c = 0;
            foreach (var e in events) if (e.Type == type) c++;
            return c;
        }

        public static MatchEvent First(List<MatchEvent> events, MatchEventType type)
        {
            foreach (var e in events) if (e.Type == type) return e;
            return default;
        }
    }
}
