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

        /// <summary>Jeu de clips du personnage (ou du modèle par défaut si <see cref="MixamoAnimator.UseForAll"/>), null sinon.</summary>
        public static MixamoClipSet FindClipSet(string characterId)
        {
            MixamoClipSet set = null;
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
            MixamoTint.For(characterId, look, out Color surface, out Color joints, out Color glow);
            MixamoRig rig = MixamoRig.Create(parent, set, surface, joints, glow, outlineWidth, baseMaterial, allShadows);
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
    /// Teintes du modèle Mixamo par personnage. Tant qu'un seul modèle (Y Bot) sert à tous, la teinte distingue P1 / P2 :
    /// le héros garde la surface gris bleuté d'origine du Y Bot avec des articulations violettes lumineuses (son accent),
    /// les autres prennent une surface tirée de leur tenue (éclaircie si trop sombre) et des articulations à leur accent.
    /// </summary>
    public static class MixamoTint
    {
        /// <summary>Surface d'origine du Y Bot.</summary>
        public static readonly Color YBotSurface = new Color(0.62f, 0.66f, 0.75f);

        public static void For(string characterId, MannequinLook look, out Color surface, out Color joints, out Color jointsGlow)
        {
            look = look ?? new MannequinLook();
            Color accent = look.Accent;
            if (characterId == CharacterVisualFactory.DefaultModelId)
            {
                surface = YBotSurface;
            }
            else
            {
                Color c = look.Outfit;
                if (Luma(c) < 0.3f) c = Color.Lerp(c, accent, 0.5f);
                if (Luma(c) < 0.3f) c = Color.Lerp(c, Color.white, 0.4f);
                surface = Color.Lerp(c, Color.white, 0.12f);
            }
            joints = Color.Lerp(accent, Color.black, 0.45f);
            float glow = Mathf.Max(0.35f, look.AccentGlow * 0.35f);
            jointsGlow = accent * glow;
            surface.a = joints.a = jointsGlow.a = 1f;
        }

        static float Luma(Color c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
    }
}
