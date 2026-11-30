using System;
using System.Collections.Generic;

namespace ShonenClash.Core
{
    /// <summary>
    /// Techniques équipables du héros (compétences de l'arbre marquées « technique », voir
    /// <c>Core/Progression/SkillTree.cs</c>). L'id d'une technique est celui de sa compétence : c'est lui qui circule
    /// dans le profil (<c>PlayerProfile.EquippedTechniques</c>), dans <c>GameSession.HeroEquippedTechniqueIds</c> et dans
    /// les événements <see cref="MatchEventType.TechniqueStarted"/> (conditions de tutoriel).
    /// <c>noyau_tir</c> et <c>noyau_frappe</c> sont celles du roster (partagées) ; les autres vivent ici et ne sont pas
    /// enregistrées dans <see cref="Roster.Techniques"/> (qui ne liste que les techniques des fiches de personnages).
    /// Valeurs alignées sur le roster : coût 25–40, dégâts 70–125, sous ceux des ultimes. Ne pas modifier les instances.
    /// </summary>
    public static class HeroTechniques
    {
        public const string CoreShot = "noyau_tir";
        public const string CoreStrike = "noyau_frappe";
        public const string SouffleEclair = "souffle_eclair";
        public const string SouffleAura = "souffle_aura";
        public const string EncreDoubles = "encre_doubles";
        public const string ReleasedBlade = "resonance_liberee";
        public const string FruitAbility = "maree_courant";

        /// <summary>Nombre d'emplacements de techniques (T1, T2, T3).</summary>
        public const int SlotCount = 3;

        /// <summary>Ids des techniques équipables, dans l'ordre de l'arbre.</summary>
        public static readonly string[] Ids =
        {
            CoreShot, CoreStrike, SouffleEclair, SouffleAura, EncreDoubles, ReleasedBlade, FruitAbility,
        };

        static readonly Dictionary<string, TechniqueDef> _own = new Dictionary<string, TechniqueDef>(StringComparer.Ordinal);
        static readonly TechniqueDef[] _all;

        static HeroTechniques()
        {
            // Ruée téléportée : le héros surgit devant sa cible et frappe (proche de sora_t2, un peu moins vive).
            Add(new TechniqueDef
            {
                Id = SouffleEclair, DisplayName = "Éclair de Souffle", Kind = TechniqueKind.Rush, EnergyCost = 30f,
                Startup = 0.22f, Active = 0.1f, Recovery = 0.35f, Damage = 85f, Range = 9f, Speed = 30f, Radius = 0.5f,
                Knockback = 5f, Teleport = true,
            });

            // Aura : explosion courte autour de soi, presque immédiate, qui repousse et remplit la garde adverse. Avec la
            // compétence appliquée (HeroSkillEffects), elle lance en plus un buff temporaire à l'ouverture de sa fenêtre.
            Add(new TechniqueDef
            {
                Id = SouffleAura, DisplayName = "Aura de Souffle", Kind = TechniqueKind.Zone, EnergyCost = 30f,
                Startup = 0.2f, Active = 0.15f, Recovery = 0.35f, Damage = 70f, Range = 2.6f, Speed = 0f, Radius = 2.6f,
                Knockback = 7f, GuardFill = 20f,
            });

            // Clones : zone à délai (les clones convergent), plus large et plus forte, punissable si ratée.
            Add(new TechniqueDef
            {
                Id = EncreDoubles, DisplayName = "Doubles d'encre", Kind = TechniqueKind.Zone, EnergyCost = 35f,
                Startup = 0.45f, Active = 0.15f, Recovery = 0.45f, Damage = 110f, Range = 3.4f, Speed = 0f, Radius = 3.4f,
                Knockback = 5f, GuardFill = 25f,
            });

            // Lame libérée : onde de lame à distance, rapide, qui perce un peu la garde. Avec la compétence appliquée
            // (HeroSkillEffects), l'emplacement lance d'abord la libération (BladeRelease), puis l'onde en forme libérée.
            Add(new TechniqueDef
            {
                Id = ReleasedBlade, DisplayName = "Onde de lame accordée", Kind = TechniqueKind.Projectile, EnergyCost = 35f,
                Startup = 0.3f, Active = 0.1f, Recovery = 0.4f, Damage = 115f, Range = 15f, Speed = 24f, Radius = 0.7f,
                Knockback = 6f, GuardPierce = 0.25f,
            });

            // Capacité du fruit : ruée longue (bras élastique) qui projette au sol.
            Add(new TechniqueDef
            {
                Id = FruitAbility, DisplayName = "Grand courant", Kind = TechniqueKind.Rush, EnergyCost = 40f,
                Startup = 0.35f, Active = 0.12f, Recovery = 0.45f, Damage = 125f, Range = 12f, Speed = 26f, Radius = 0.5f,
                Knockback = 9f, GuardPierce = 0.3f, Knockdown = true,
            });

            // Libération de la lame (forme libérée) : courte onde de choc qui dégage l'adversaire collé. Même id que l'onde
            // (événement TechniqueStarted « resonance_liberee », conditions de tutoriel) ; hors de _own et de All.
            BladeRelease = new TechniqueDef
            {
                Id = ReleasedBlade, DisplayName = "Accord de la lame", Kind = TechniqueKind.Zone,
                EnergyCost = HeroSkillEffects.ReleaseEnergyCost,
                Startup = 0.25f, Active = 0.1f, Recovery = 0.3f, Damage = 40f, Range = 2.2f, Speed = 0f, Radius = 2.2f,
                Knockback = 7f,
            };

            _all = new TechniqueDef[Ids.Length];
            for (int i = 0; i < Ids.Length; i++) _all[i] = Get(Ids[i]);
        }

        static void Add(TechniqueDef def) => _own.Add(def.Id, def);

        /// <summary>
        /// Libération de la lame : ce que lance l'emplacement <c>resonance_liberee</c> hors forme libérée quand la
        /// compétence est appliquée (<see cref="FighterModel.EffectiveTechnique"/>). Zone courte, coût 45 ; à l'ouverture de
        /// sa fenêtre, le combattant passe en forme libérée. Pas dans <see cref="All"/> (ce n'est pas une technique à équiper).
        /// </summary>
        public static readonly TechniqueDef BladeRelease;

        /// <summary>Toutes les techniques équipables du héros, dans l'ordre de <see cref="Ids"/>.</summary>
        public static IReadOnlyList<TechniqueDef> All => _all;

        /// <summary>Vrai si l'id est une technique équipable du héros.</summary>
        public static bool IsHeroTechnique(string id) => id != null && Array.IndexOf(Ids, id) >= 0;

        /// <summary>La technique du héros d'id donné (roster pour <c>noyau_tir</c> / <c>noyau_frappe</c>), ou null.</summary>
        public static TechniqueDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_own.TryGetValue(id, out TechniqueDef def)) return def;
            return IsHeroTechnique(id) ? Roster.FindTechnique(id) : null;
        }

        /// <summary>
        /// Les 3 emplacements à équiper sur le combattant du héros : <c>ids[i]</c> → technique, null si vide, inconnu
        /// ou absent. Accepte <c>null</c> (3 emplacements vides) et ignore les ids au-delà du 3e.
        /// </summary>
        public static TechniqueDef[] Resolve(IReadOnlyList<string> ids)
        {
            var slots = new TechniqueDef[SlotCount];
            if (ids == null) return slots;
            for (int i = 0; i < SlotCount && i < ids.Count; i++) slots[i] = Get(ids[i]);
            return slots;
        }

        /// <summary>Équipe les techniques résolues sur un combattant (emplacements 0 à 2, vides compris).</summary>
        public static void Equip(FighterModel hero, IReadOnlyList<string> ids)
        {
            if (hero == null) return;
            TechniqueDef[] slots = Resolve(ids);
            for (int i = 0; i < SlotCount; i++) hero.SetTechnique(i, slots[i]);
        }
    }
}
