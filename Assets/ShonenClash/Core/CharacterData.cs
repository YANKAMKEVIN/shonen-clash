using System.Collections.Generic;

namespace ShonenClash.Core
{
    /// <summary>
    /// Fiche pure d'un personnage (sans UnityEngine) : identité, univers, archétype, réglages, techniques, couleur.
    /// Les instances de <see cref="Roster"/> sont partagées : ne pas les modifier, créer les combattants avec
    /// <see cref="CreateFighter"/> (qui clone les réglages).
    /// </summary>
    public sealed class CharacterData
    {
        public string Id = "";
        public string DisplayName = "";
        public Universe Universe;
        public Archetype Archetype;
        public FighterStats Stats = new FighterStats();
        /// <summary>Techniques par défaut des emplacements 1, 2, 3 (le 3e est vide au départ pour le roster).</summary>
        public TechniqueDef Technique1;
        public TechniqueDef Technique2;
        public TechniqueDef Technique3;
        public TechniqueDef Ultimate;
        /// <summary>Couleur d'énergie (aura, tirs, HUD), RGB 0 à 1.</summary>
        public RgbColor EnergyColor = new RgbColor(1f, 1f, 1f);
        /// <summary>Boss créé pour le jeu (pas dans la sélection versus).</summary>
        public bool IsBoss;

        /// <summary>1 = combattant normal, 2 = boss à deux phases (porté par <see cref="FighterStats.BossPhases"/>).</summary>
        public int BossPhases => Stats.BossPhases;
        public float PhaseTwoHpRatio => Stats.PhaseTwoHpRatio;

        public TechniqueDef[] DefaultTechniques => new[] { Technique1, Technique2, Technique3 };

        /// <summary>Crée un combattant prêt à jouer : réglages clonés, techniques et ultime équipés.</summary>
        public FighterModel CreateFighter(Planar position)
        {
            var f = new FighterModel(Stats.Clone(), DisplayName, position, Id);
            f.SetTechnique(0, Technique1);
            f.SetTechnique(1, Technique2);
            f.SetTechnique(2, Technique3);
            f.Ultimate = Ultimate;
            return f;
        }

        /// <summary>Vérifie la fiche ; renvoie la liste des erreurs (vide si tout va bien).</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (string.IsNullOrEmpty(Id)) errors.Add("id vide");
            if (string.IsNullOrEmpty(DisplayName)) errors.Add($"{Id} : nom vide");
            if (Stats == null) { errors.Add($"{Id} : réglages absents"); return errors; }
            if (Stats.MaxHp <= 0f) errors.Add($"{Id} : PV non positifs");
            if (Stats.MoveSpeed <= 0f || Stats.DashSpeed <= 0f) errors.Add($"{Id} : vitesses non positives");
            if (Stats.DashStaminaCost <= 0f || Stats.SubstituteEnergyCost <= 0f) errors.Add($"{Id} : coûts non positifs");
            if (Stats.LightChain == null || Stats.LightChain.Length < 3) errors.Add($"{Id} : chaîne légère trop courte");
            if (Stats.HeavyAttack.Damage <= 0f || Stats.HeavyAttack.Startup <= 0f) errors.Add($"{Id} : coup lourd invalide");
            if (Stats.BossPhases < 1 || Stats.BossPhases > 2) errors.Add($"{Id} : BossPhases hors de [1, 2]");
            if (Technique1 == null || Technique2 == null) errors.Add($"{Id} : il faut deux techniques");
            if (Ultimate == null) errors.Add($"{Id} : ultime absent");
            else if (!Ultimate.IsUltimate) errors.Add($"{Id} : l'ultime n'est pas marqué IsUltimate");
            foreach (var t in new[] { Technique1, Technique2, Technique3, Ultimate })
            {
                if (t == null) continue;
                string e = t.Validate();
                if (e != null) errors.Add(e);
                if (t != Ultimate && t.IsUltimate) errors.Add($"{t.Id} : un ultime ne peut pas occuper un emplacement de technique");
            }
            if (EnergyColor.R < 0f || EnergyColor.R > 1f || EnergyColor.G < 0f || EnergyColor.G > 1f || EnergyColor.B < 0f || EnergyColor.B > 1f)
                errors.Add($"{Id} : couleur hors de [0, 1]");
            return errors;
        }
    }
}
