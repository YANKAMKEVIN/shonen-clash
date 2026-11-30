using System;
using System.Collections.Generic;

namespace ShonenClash.Core
{
    /// <summary>
    /// Roster : Kevin, 8 champions originaux des quatre Éclats et 2 boss, tous créés pour le jeu. Valeurs d'équilibrage initiales,
    /// à régler en playtest. Les noms de techniques sont des références de travail.
    /// Les fiches et techniques sont partagées : ne pas les modifier (utiliser <see cref="CharacterData.CreateFighter"/>
    /// et <see cref="TechniqueDef"/> clonés si le mode histoire doit les altérer).
    /// </summary>
    public static class Roster
    {
        public const string Kevin = "kevin";
        public const string Sora = "sora";
        public const string Odai = "odai";
        public const string Mio = "mio";
        public const string Tessa = "tessa";
        public const string Ren = "ren";
        public const string Liora = "liora";
        public const string Brakka = "brakka";
        public const string Ilan = "ilan";
        public const string GardienNoyau = "gardien_noyau";
        public const string OmbreNoyau = "ombre_noyau";

        static readonly CharacterData[] _playable;
        static readonly CharacterData[] _bosses;
        static readonly CharacterData[] _all;
        static readonly Dictionary<string, CharacterData> _byId = new Dictionary<string, CharacterData>();
        static readonly Dictionary<string, TechniqueDef> _techniques = new Dictionary<string, TechniqueDef>();
        static readonly List<TechniqueDef> _techniqueList = new List<TechniqueDef>();

        /// <summary>Les 9 personnages jouables, dans l'ordre de la sélection.</summary>
        public static IReadOnlyList<CharacterData> Playable => _playable;
        /// <summary>Les 2 boss (histoire).</summary>
        public static IReadOnlyList<CharacterData> Bosses => _bosses;
        /// <summary>Jouables puis boss.</summary>
        public static IReadOnlyList<CharacterData> All => _all;
        /// <summary>Toutes les techniques et ultimes du roster.</summary>
        public static IReadOnlyList<TechniqueDef> Techniques => _techniqueList;

        public static CharacterData Get(string id)
        {
            if (id != null && _byId.TryGetValue(id, out var c)) return c;
            throw new KeyNotFoundException($"Personnage inconnu : {id}");
        }

        public static bool TryGet(string id, out CharacterData data)
        {
            data = null;
            return id != null && _byId.TryGetValue(id, out data);
        }

        /// <summary>Technique par id (<c>sora_t1</c>, <c>noyau_tir</c>…), null si inconnue.</summary>
        public static TechniqueDef FindTechnique(string id) =>
            id != null && _techniques.TryGetValue(id, out var t) ? t : null;

        /// <summary>Couleur d'énergie de référence d'un univers.</summary>
        public static RgbColor UniverseColor(Universe u)
        {
            switch (u)
            {
                case Universe.Ambre: return new RgbColor(1f, 0.85f, 0.25f);
                case Universe.Lanternes: return new RgbColor(0.3f, 0.9f, 0.45f);
                case Universe.Cloches: return new RgbColor(0.35f, 0.6f, 1f);
                case Universe.Marees: return new RgbColor(1f, 0.42f, 0.2f);
                default: return new RgbColor(0.62f, 0.35f, 1f);
            }
        }

        /// <summary>
        /// Réglages de base d'un archétype.
        /// Rapide : vitesse, dash moins cher, chaîne de 4 coups plus légers.
        /// Lourd : PV, dégâts, garde solide (jauge qui se remplit moins vite), lourd qui brise mieux.
        /// Zoneur : énergie abondante pour les tirs, corps à corps faible.
        /// Technique : coûts de technique réduits, substitution et remontée moins chères.
        /// </summary>
        public static FighterStats StatsFor(Archetype archetype)
        {
            var s = new FighterStats();
            switch (archetype)
            {
                case Archetype.Rapide:
                    s.MaxHp = 880f;
                    s.MoveSpeed = 5.8f;
                    s.DashSpeed = 16f;
                    s.DashCooldown = 0.1f;
                    s.DashStaminaCost = 25f;
                    s.StaminaRegenPerSecond = 32f;
                    s.LightChain = new[]
                    {
                        Step(0.10f, 0.07f, 0.22f, 22f, 2.2f, 2.5f),
                        Step(0.10f, 0.07f, 0.22f, 22f, 2.2f, 2.5f),
                        Step(0.10f, 0.07f, 0.24f, 24f, 2.2f, 2.5f),
                        Step(0.13f, 0.09f, 0.36f, 46f, 3.2f, 6f),
                    };
                    s.HeavyAttack = Heavy(0.30f, 0.09f, 0.42f, 70f, 4f, 7f, 0.25f, 35f);
                    break;

                case Archetype.Lourd:
                    s.MaxHp = 1150f;
                    s.MoveSpeed = 4.4f;
                    s.DashSpeed = 12.5f;
                    s.DashStaminaCost = 40f;
                    s.LightChain = new[]
                    {
                        Step(0.14f, 0.09f, 0.30f, 30f, 2.0f, 3f),
                        Step(0.14f, 0.09f, 0.30f, 30f, 2.0f, 3f),
                        Step(0.18f, 0.11f, 0.48f, 66f, 3.0f, 7f),
                    };
                    s.HeavyAttack = Heavy(0.38f, 0.11f, 0.50f, 105f, 3.5f, 8f, 0.4f, 60f);
                    s.GuardFillPerDamage = 0.4f;
                    s.GuardDamageFactor = 0.25f;
                    break;

                case Archetype.Zoneur:
                    s.MaxHp = 950f;
                    s.MoveSpeed = 4.8f;
                    s.AttackReach = 2.2f;
                    s.LightChain = new[]
                    {
                        Step(0.13f, 0.08f, 0.28f, 24f, 1.8f, 2.5f),
                        Step(0.13f, 0.08f, 0.28f, 24f, 1.8f, 2.5f),
                        Step(0.17f, 0.10f, 0.44f, 46f, 2.5f, 5.5f),
                    };
                    s.HeavyAttack = Heavy(0.36f, 0.10f, 0.48f, 65f, 3f, 6.5f, 0.25f, 30f);
                    s.EnergyStart = 40f;
                    s.EnergyRegenPerSecond = 5.6f;
                    break;

                case Archetype.Technique:
                    s.MaxHp = 980f;
                    s.TechniqueCostFactor = 0.8f;
                    s.SubstituteEnergyCost = 20f;
                    s.QuickRiseEnergyCost = 6f;
                    s.EnergyOnHitDealt = 3f;
                    break;
            }
            return s;
        }

        static AttackStep Step(float startup, float active, float recovery, float damage, float lunge, float knockback) =>
            new AttackStep { Startup = startup, Active = active, Recovery = recovery, Damage = damage, Lunge = lunge, Knockback = knockback };

        static AttackStep Heavy(float startup, float active, float recovery, float damage, float lunge, float knockback, float pierce, float fill) =>
            new AttackStep
            {
                Startup = startup, Active = active, Recovery = recovery, Damage = damage, Lunge = lunge, Knockback = knockback,
                GuardPierce = pierce, GuardFill = fill, Knockdown = true,
            };

        static TechniqueDef Projectile(string id, string name, float cost, float startup, float damage, float range, float speed, float radius,
            float knockback, float pierce = 0f, float fill = 0f, bool knockdown = false, float active = 0.1f, float recovery = 0.4f) =>
            Register(new TechniqueDef
            {
                Id = id, DisplayName = name, Kind = TechniqueKind.Projectile, EnergyCost = cost, Startup = startup, Active = active,
                Recovery = recovery, Damage = damage, Range = range, Speed = speed, Radius = radius, Knockback = knockback,
                GuardPierce = pierce, GuardFill = fill, Knockdown = knockdown,
            });

        static TechniqueDef Zone(string id, string name, float cost, float delay, float damage, float radius, float knockback,
            float pierce = 0f, float fill = 0f, bool knockdown = false, float active = 0.12f, float recovery = 0.45f) =>
            Register(new TechniqueDef
            {
                Id = id, DisplayName = name, Kind = TechniqueKind.Zone, EnergyCost = cost, Startup = delay, Active = active,
                Recovery = recovery, Damage = damage, Range = radius, Speed = 0f, Radius = radius, Knockback = knockback,
                GuardPierce = pierce, GuardFill = fill, Knockdown = knockdown,
            });

        static TechniqueDef Rush(string id, string name, float cost, float startup, float damage, float range, float speed, float knockback,
            float pierce = 0f, float fill = 0f, bool knockdown = false, bool teleport = false, float active = 0.1f, float recovery = 0.4f) =>
            Register(new TechniqueDef
            {
                Id = id, DisplayName = name, Kind = TechniqueKind.Rush, EnergyCost = cost, Startup = startup, Active = active,
                Recovery = recovery, Damage = damage, Range = range, Speed = speed, Radius = 0.5f, Knockback = knockback,
                GuardPierce = pierce, GuardFill = fill, Knockdown = knockdown, Teleport = teleport,
            });

        static TechniqueDef Ulti(string id, string name, TechniqueKind kind, float startup, float damage, float range, float speed,
            float radius, bool teleport = false, float cinematic = 3.5f) =>
            Register(new TechniqueDef
            {
                Id = id, DisplayName = name, Kind = kind, EnergyCost = 0f, Startup = startup, Active = 0.12f, Recovery = 0.6f,
                Damage = damage, Range = range, Speed = speed, Radius = radius, Knockback = 8f, Knockdown = true,
                Teleport = teleport, IsUltimate = true, CinematicSeconds = cinematic,
            });

        static TechniqueDef Register(TechniqueDef t)
        {
            _techniques.Add(t.Id, t);
            _techniqueList.Add(t);
            return t;
        }

        static CharacterData Make(string id, string name, Universe u, Archetype a, TechniqueDef t1, TechniqueDef t2, TechniqueDef ulti,
            RgbColor color, FighterStats stats = null, bool boss = false)
        {
            var c = new CharacterData
            {
                Id = id, DisplayName = name, Universe = u, Archetype = a, Stats = stats ?? StatsFor(a),
                Technique1 = t1, Technique2 = t2, Technique3 = null, Ultimate = ulti, EnergyColor = color, IsBoss = boss,
            };
            _byId.Add(id, c);
            return c;
        }

        /// <summary>
        /// Réglages de l'archétype ajustés pour un personnage (équilibrage mesuré par simulations IA contre IA,
        /// voir Core/Ai/README.md) : PV propres et échelle des dégâts de la chaîne légère et du coup lourd.
        /// </summary>
        static FighterStats Tuned(Archetype archetype, float hp, float damageScale)
        {
            var s = StatsFor(archetype);
            s.MaxHp = hp;
            for (int i = 0; i < s.LightChain.Length; i++) s.LightChain[i].Damage *= damageScale;
            var heavy = s.HeavyAttack;
            heavy.Damage *= damageScale;
            s.HeavyAttack = heavy;
            return s;
        }

        static Roster()
        {
            // Héros : techniques de départ du mode histoire (remplaçables via FighterModel.SetTechnique).
            var kevin = Make(Kevin, "Kevin Hoshino", Universe.Original, Archetype.Polyvalent,
                Projectile("noyau_tir", "Tir de Noyau", 25f, 0.22f, 70f, 14f, 18f, 0.4f, 4f, recovery: 0.35f),
                Rush("noyau_frappe", "Frappe convertie", 30f, 0.30f, 95f, 7f, 20f, 6f, pierce: 0.2f, fill: 20f),
                Ulti("kevin_ulti", "Éclat de Noyau", TechniqueKind.Rush, 0.45f, 320f, 6f, 22f, 0.5f),
                new RgbColor(0.62f, 0.35f, 1f));   // réglages Polyvalent de base : le héros est équilibré par l'histoire (PV 1000)

            var sora = Make(Sora, "Sora Kazane", Universe.Ambre, Archetype.Rapide,
                Projectile("sora_t1", "Souffle ardent", 35f, 0.40f, 115f, 16f, 22f, 0.6f, 6f),
                Rush("sora_t2", "Pas de braise", 30f, 0.20f, 50f, 9f, 30f, 5f, teleport: true, recovery: 0.35f),
                Ulti("sora_ulti", "Tempête de braises", TechniqueKind.Projectile, 0.60f, 380f, 18f, 26f, 0.9f),
                new RgbColor(1f, 0.85f, 0.25f), Tuned(Archetype.Rapide, 870f, 1.0475f));

            var odai = Make(Odai, "Maîtresse Odaï", Universe.Ambre, Archetype.Lourd,
                Projectile("odai_t1", "Paume du sommet", 35f, 0.35f, 120f, 14f, 17f, 0.7f, 7f, knockdown: true, recovery: 0.45f),
                Projectile("odai_t2", "Colonne d'ambre", 40f, 0.45f, 120f, 16f, 24f, 0.6f, 6f, recovery: 0.45f),
                Ulti("odai_ulti", "Effondrement des cimes", TechniqueKind.Projectile, 0.70f, 320f, 18f, 24f, 1.0f),
                new RgbColor(0.35f, 0.55f, 1f), Tuned(Archetype.Lourd, 1150f, 0.995f));

            var mio = Make(Mio, "Mio Sumika", Universe.Lanternes, Archetype.Technique,
                Zone("mio_t1", "Doubles d'encre : assaut", 30f, 0.35f, 70f, 3.2f, 5f, fill: 20f),
                Rush("mio_t2", "Sceau-tourbillon", 35f, 0.30f, 105f, 6f, 18f, 8f, pierce: 0.3f, knockdown: true),
                Ulti("mio_ulti", "Grand sceau tournoyant", TechniqueKind.Projectile, 0.60f, 310f, 16f, 18f, 1.0f),
                new RgbColor(0.3f, 0.9f, 0.45f), Tuned(Archetype.Technique, 930f, 1.1025f));

            var tessa = Make(Tessa, "Tessa Kuro", Universe.Lanternes, Archetype.Zoneur,
                Projectile("tessa_t1", "Trait d'encre", 25f, 0.30f, 85f, 15f, 22f, 0.7f, 3f, fill: 20f, recovery: 0.35f),
                Zone("tessa_t2", "Mur de papier", 30f, 0.50f, 110f, 4.5f, 7f, pierce: 0.3f, knockdown: true),
                Ulti("tessa_ulti", "Calligraphie finale", TechniqueKind.Zone, 0.70f, 400f, 6f, 0f, 6f),
                new RgbColor(0.6f, 0.85f, 0.4f), Tuned(Archetype.Zoneur, 1100f, 1.1f));

            var ren = Make(Ren, "Ren Akashi", Universe.Cloches, Archetype.Rapide,
                Projectile("ren_t1", "Écho tranchant", 30f, 0.30f, 100f, 14f, 24f, 0.6f, 5f, pierce: 0.2f),
                Rush("ren_t2", "Pas du diapason", 30f, 0.20f, 80f, 9f, 30f, 5f, teleport: true, recovery: 0.35f),
                Ulti("ren_ulti", "Dernier carillon", TechniqueKind.Rush, 0.50f, 350f, 9f, 30f, 0.5f, teleport: true),
                new RgbColor(0.35f, 0.6f, 1f), Tuned(Archetype.Rapide, 970f, 1.1025f));

            var liora = Make(Liora, "Dame Liora Vey", Universe.Cloches, Archetype.Zoneur,
                Projectile("liora_t1", "Éclats chantants", 30f, 0.35f, 90f, 16f, 14f, 0.9f, 3f, fill: 25f, recovery: 0.35f),
                Projectile("liora_t2", "Note perçante", 25f, 0.25f, 90f, 18f, 22f, 0.3f, 4f, pierce: 0.2f, active: 0.08f, recovery: 0.3f),
                Ulti("liora_ulti", "Chœur de verre", TechniqueKind.Zone, 0.60f, 370f, 6.5f, 0f, 6.5f),
                new RgbColor(0.55f, 0.7f, 1f), Tuned(Archetype.Zoneur, 960f, 1.0475f));

            var brakka = Make(Brakka, "Brakka Grand-Ancre", Universe.Marees, Archetype.Lourd,
                Projectile("brakka_t1", "Ancre lancée", 25f, 0.25f, 70f, 8f, 28f, 0.5f, 6f, recovery: 0.35f),
                Zone("brakka_t2", "Moulinet de chaîne", 35f, 0.30f, 110f, 3f, 5f, fill: 30f),
                Ulti("brakka_ulti", "Abordage du colosse", TechniqueKind.Rush, 0.55f, 350f, 7f, 22f, 0.5f),
                new RgbColor(1f, 0.42f, 0.2f), Tuned(Archetype.Lourd, 1150f, 1.1025f));

            var ilan = Make(Ilan, "Ilan Morvoile", Universe.Marees, Archetype.Technique,
                Rush("ilan_t1", "Harpon-boussole", 30f, 0.25f, 100f, 7f, 24f, 6f, pierce: 0.35f, fill: 25f),
                Zone("ilan_t2", "Dérive de marée", 35f, 0.40f, 110f, 3.5f, 8f, knockdown: true),
                Ulti("ilan_ulti", "Grand courant", TechniqueKind.Rush, 0.50f, 350f, 6f, 22f, 0.5f),
                new RgbColor(0.95f, 0.35f, 0.25f), Tuned(Archetype.Technique, 980f, 1.13f));

            // Boss : barre de vie en deux phases (FighterModel.PhaseTwoReached sous 50 % de PV).
            var gardienStats = StatsFor(Archetype.Lourd);
            gardienStats.MaxHp = 1500f;
            gardienStats.BossPhases = 2;
            gardienStats.PhaseTwoHpRatio = 0.5f;
            var gardien = Make(GardienNoyau, "Gardien du Noyau", Universe.Original, Archetype.Lourd,
                Projectile("gardien_noyau_t1", "Éclat de pierre", 25f, 0.40f, 90f, 14f, 16f, 0.6f, 5f),
                // Signature de phase 2 (histoire, prologue_boss) : télégraphie ≥ 0,7 s (lueur au sol), large,
                // longue récupération pour punir. L'IA la réserve à la phase 2 (FighterModel.PhaseTwoReached).
                Zone("gardien_noyau_t2", "Onde du Noyau", 40f, 0.75f, 150f, 5.5f, 8f, pierce: 0.2f, fill: 30f,
                    knockdown: true, active: 0.15f, recovery: 0.7f),
                Ulti("gardien_noyau_ulti", "Effondrement du Noyau", TechniqueKind.Zone, 0.80f, 300f, 6f, 0f, 6f),
                new RgbColor(0.7f, 0.45f, 1f), gardienStats, boss: true);

            var ombreStats = StatsFor(Archetype.Polyvalent);
            ombreStats.MaxHp = 1700f;
            ombreStats.BossPhases = 2;
            ombreStats.PhaseTwoHpRatio = 0.5f;
            ombreStats.TechniqueCostFactor = 0.85f;
            for (int i = 0; i < ombreStats.LightChain.Length; i++) ombreStats.LightChain[i].Damage *= 1.1f;
            var ombre = Make(OmbreNoyau, "Ombre du Noyau", Universe.Original, Archetype.Polyvalent,
                Projectile("ombre_noyau_t1", "Tir d'ombre", 25f, 0.25f, 85f, 15f, 22f, 0.45f, 4f),
                // Signature de phase 2, équivalente à l'Onde du Noyau : télégraphie 0,8 s, large, punissable.
                Zone("ombre_noyau_t2", "Éclipse noire", 40f, 0.80f, 160f, 5.5f, 8f, pierce: 0.2f, fill: 30f,
                    knockdown: true, active: 0.15f, recovery: 0.7f),
                Ulti("ombre_noyau_ulti", "Éclipse du Noyau", TechniqueKind.Projectile, 0.65f, 350f, 18f, 24f, 1.0f),
                new RgbColor(0.4f, 0.15f, 0.6f), ombreStats, boss: true);

            _playable = new[] { kevin, sora, odai, mio, tessa, ren, liora, brakka, ilan };
            _bosses = new[] { gardien, ombre };
            _all = new CharacterData[_playable.Length + _bosses.Length];
            Array.Copy(_playable, _all, _playable.Length);
            Array.Copy(_bosses, 0, _all, _playable.Length, _bosses.Length);
        }
    }
}
