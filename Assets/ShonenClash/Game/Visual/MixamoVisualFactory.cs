using ShonenClash.Game.Art;
using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Fabrique du visuel d'un combattant : modèle Mixamo animé quand le personnage en a un
    /// (<c>Resources/Characters/&lt;id&gt;/ClipSet</c>, voir <see cref="MixamoClipSet"/>), sinon mannequin procédural.
    /// Dans les deux cas le visuel est un nœud « Mannequin » enfant du combattant (pieds à l'origine locale), et l'animateur
    /// renvoyé implémente <see cref="IFighterAnimator"/> : le gameplay ne voit pas la différence.
    /// </summary>
    public static class CharacterVisualFactory
    {
        /// <summary>Personnage qui porte le modèle par défaut (Y Bot) : repli de <see cref="MixamoAnimator.UseForAll"/>.</summary>
        public const string DefaultModelId = "kevin";

        static readonly Color OutlineColor = new Color(0.04f, 0.03f, 0.07f, 1f);

        /// <summary>
        /// Crée le visuel sous <paramref name="parent"/> et renvoie son nœud racine (porte <see cref="MixamoRig"/> ou
        /// <see cref="MannequinRig"/>). <paramref name="animator"/> reçoit l'animateur correspondant.
        /// </summary>
        /// <param name="outlineWidth">Épaisseur du contour toon (celle de <c>FighterController.OutlineWidth</c>).</param>
        /// <param name="allShadows">Vrai = toutes les pièces projettent une ombre (<c>FighterController.FullShadows</c>).</param>
        public static Transform Create(Transform parent, string characterId, MannequinLook look, Material baseMaterial,
            out IFighterAnimator animator, float outlineWidth = 0.018f, bool allShadows = false)
        {
            MixamoRig mixamo = TryCreateMixamo(parent, characterId, look, baseMaterial, outlineWidth, allShadows);
            if (mixamo != null)
            {
                animator = mixamo.GetComponent<MixamoAnimator>();
                return mixamo.transform;
            }

            // Repli : mannequin procédural. Les matériaux du rig sont des copies du gabarit toon (contour compris) ;
            // repli URP Lit si le shader manque.
            Material template = ToonMaterials.Toon(Color.white, null, outlineWidth, baseMaterial);
            ToonMaterials.SetOutlineColor(template, OutlineColor);
            MannequinRig rig = MannequinRig.Create(parent, look, template != null ? template : baseMaterial);
            if (template != null) Object.Destroy(template);
            animator = rig != null ? MannequinAnimator.Attach(rig) : null;
            return rig != null ? rig.transform : null;
        }

        /// <summary>
        /// Substitutions de modèle : id de personnage → id de dossier <c>Resources/Characters/&lt;modèle&gt;</c>. Sert à essayer un
        /// modèle (VRoid…) sur un personnage du roster sans toucher aux ressources : <c>-shonen-model kevin=vroid_seed,sora=x</c>
        /// (ou <c>model:kevin=vroid_seed</c> dans <c>autotest.txt</c> sur Android).
        /// </summary>
        public static readonly System.Collections.Generic.Dictionary<string, string> ModelOverrides =
            new System.Collections.Generic.Dictionary<string, string>();

        /// <summary>Lit « a=b,c=d » dans <see cref="ModelOverrides"/> (null ou vide : rien).</summary>
        public static void ParseModelOverrides(string spec)
        {
            if (string.IsNullOrEmpty(spec)) return;
            foreach (string pair in spec.Split(','))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0 || eq >= pair.Length - 1) continue;
                ModelOverrides[pair.Substring(0, eq).Trim()] = pair.Substring(eq + 1).Trim();
            }
        }

        /// <summary>Jeu de clips du personnage (substitution, sinon le sien, sinon le modèle par défaut si <see cref="MixamoAnimator.UseForAll"/>), null sinon.</summary>
        public static MixamoClipSet FindClipSet(string characterId)
        {
            MixamoClipSet set = null;
            if (!string.IsNullOrEmpty(characterId) && ModelOverrides.TryGetValue(characterId, out string modelId))
            {
                set = Resources.Load<MixamoClipSet>(MixamoClipSet.ResourcePath(modelId));
                if (set != null && set.IsUsable) return set;
                Debug.LogWarning("[ShonenClash] Substitution de modèle introuvable : " + characterId + " → " + modelId);
                set = null;
            }
            if (!string.IsNullOrEmpty(characterId)) set = Resources.Load<MixamoClipSet>(MixamoClipSet.ResourcePath(characterId));
            if ((set == null || !set.IsUsable) && MixamoAnimator.UseForAll)
                set = Resources.Load<MixamoClipSet>(MixamoClipSet.ResourcePath(DefaultModelId));
            return set != null && set.IsUsable ? set : null;
        }

        /// <summary>Vrai si le personnage sera rendu en Mixamo.</summary>
        public static bool HasMixamo(string characterId) => FindClipSet(characterId) != null;

        /// <summary>Modèle Mixamo animé, ou null (pas de jeu de clips, avatar invalide…).</summary>
        public static MixamoRig TryCreateMixamo(Transform parent, string characterId, MannequinLook look, Material baseMaterial,
            float outlineWidth = 0.018f, bool allShadows = false)
        {
            MixamoClipSet set = FindClipSet(characterId);
            if (set == null) return null;
            // Le jeu de clips peut être celui du Y Bot (UseForAll, id sans modèle) : la palette suit toujours l'id demandé.
            MixamoPalette palette = MixamoPalettes.For(characterId, look);
            MixamoRig rig = MixamoRig.Create(parent, set, in palette, outlineWidth, baseMaterial, allShadows, look);
            if (rig == null) return null;
            if (MixamoAnimator.Attach(rig) == null)
            {
                Object.Destroy(rig.gameObject);
                return null;
            }
            return rig;
        }
    }

    /// <summary>
    /// Couleurs et taille des modèles Mixamo par personnage (les matériaux des FBX ne sont pas importés) :
    /// - surface = tenue principale du look (éclaircie si trop sombre pour rester lisible), peau, bas, cheveux, chaussures,
    ///   yeux d'après <see cref="CharacterLook"/> quand le modèle a des maillages séparés ;
    /// - articulations / pièces secondaires (2e matériau d'un maillage, visière, boucles d'oreille) = couleur d'énergie du
    ///   personnage en émissif ; un modèle à un seul matériau garde une seule teinte ;
    /// - héros (Y Bot) : surface gris bleuté d'origine, articulations violettes lumineuses ;
    /// - boss (<c>gardien_noyau</c> Exo Gray, <c>ombre_noyau</c> Nightshade) : monochromes émissifs comme leurs mannequins
    ///   (tenue partout, lueur d'accent, rim de la couleur d'accent, yeux lumineux) ;
    /// - taille : 1,8 m, Brakka (Brute) × 1,1, boss × 1,2.
    /// </summary>
    public static class MixamoPalettes
    {
        /// <summary>Surface d'origine du Y Bot.</summary>
        public static readonly Color YBotSurface = new Color(0.62f, 0.66f, 0.75f);
        public const float BaseHeight = 1.8f;

        /// <summary>Taille visée d'un personnage (m).</summary>
        public static float TargetHeight(string characterId)
        {
            switch (characterId)
            {
                case "brakka": return BaseHeight * 1.1f;
                case "gardien_noyau":
                case "ombre_noyau": return BaseHeight * 1.2f;
                default: return BaseHeight;
            }
        }

        public static bool IsBoss(string characterId) => characterId == "gardien_noyau" || characterId == "ombre_noyau";

        public static MixamoPalette For(string characterId, MannequinLook look)
        {
            look = look ?? new MannequinLook();
            Color energy = look.Accent;
            if (!string.IsNullOrEmpty(characterId) && characterId != CharacterVisualFactory.DefaultModelId
                && ShonenClash.Core.Roster.TryGet(characterId, out ShonenClash.Core.CharacterData data) && data != null)
                energy = Combat.CombatPalette.EnergyOf(data);

            var p = new MixamoPalette
            {
                Surface = Readable(look.Outfit, look.Accent, 0.3f),
                Skin = look.Skin,
                Pants = Readable(look.Pants, look.Outfit, 0.18f),
                Hair = look.HairColor,
                Shoes = look.Shoes,
                Eyes = look.Eyes,
                Joints = Color.Lerp(energy, Color.black, 0.45f),
                JointsGlow = energy * Mathf.Max(0.35f, look.AccentGlow * 0.35f),
                SurfaceGlow = Color.black,
                EyesGlow = Color.black,
                RimStrength = 0f,
                TargetHeight = TargetHeight(characterId),
                SubmeshRoles = SubmeshRolesFor(characterId),
            };

            if (characterId == CharacterVisualFactory.DefaultModelId) p.Surface = YBotSurface;

            if (IsBoss(characterId))
            {
                // Monochrome : la tenue partout, lueur de surface et rim à la couleur d'accent, yeux et pièces secondaires lumineux.
                float glow = Mathf.Max(1f, look.Glow);
                Color mono = look.Outfit;
                p.Surface = p.Skin = p.Pants = p.Hair = p.Shoes = mono;
                p.SurfaceGlow = Luma(mono) > 0.5f ? mono * (0.2f * glow) : look.Accent * (0.12f * glow);
                p.Joints = look.Accent;
                p.JointsGlow = look.Accent * glow;
                p.Eyes = look.Accent;
                p.EyesGlow = look.Accent * (1.5f * glow);
                p.Rim = look.Accent;
                p.RimStrength = 0.6f;
            }

            p.Surface.a = p.Skin.a = p.Pants.a = p.Hair.a = p.Shoes.a = p.Eyes.a = p.Joints.a = 1f;
            return p;
        }

        /// <summary>
        /// Rôles des sous-maillages des modèles à un maillage et plusieurs matériaux (ordre des matériaux du FBX) :
        /// Yaku (tessa) peau puis vêtements, Brute (brakka) corps puis reflet des yeux. Les autres : défaut de <see cref="MixamoRig"/>.
        /// </summary>
        static MixamoRig.Part[] SubmeshRolesFor(string characterId)
        {
            switch (characterId)
            {
                case "tessa": return new[] { MixamoRig.Part.Skin, MixamoRig.Part.Surface };
                case "brakka": return new[] { MixamoRig.Part.Skin, MixamoRig.Part.Eyes };
                default: return null;
            }
        }

        static Color Readable(Color c, Color toward, float minLuma)
        {
            if (Luma(c) < minLuma) c = Color.Lerp(c, toward, 0.5f);
            if (Luma(c) < minLuma) c = Color.Lerp(c, Color.white, 0.4f);
            return Color.Lerp(c, Color.white, 0.12f);
        }

        static float Luma(Color c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
    }
}
