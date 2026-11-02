using System.Collections.Generic;
using ShonenClash.Game.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Couleurs et gabarit d'un modèle Mixamo (les matériaux des FBX ne sont pas importés : tout vient de <see cref="CharacterLook"/>,
    /// voir <see cref="MixamoPalettes"/>). Une couleur par rôle de <see cref="MixamoRig.Part"/>, deux émissions (surface, accent).
    /// </summary>
    public struct MixamoPalette
    {
        public Color Surface, Joints, Skin, Pants, Hair, Shoes, Eyes;
        /// <summary>Émission de la surface (et de la peau, du bas, des cheveux) : boss monochromes, noir sinon.</summary>
        public Color SurfaceGlow;
        /// <summary>Émission des articulations et pièces secondaires (accent d'énergie).</summary>
        public Color JointsGlow;
        /// <summary>Émission des yeux (boss : yeux lumineux).</summary>
        public Color EyesGlow;
        public Color Rim;
        public float RimStrength;
        /// <summary>Taille visée (m) : le modèle est mis à l'échelle pour l'atteindre.</summary>
        public float TargetHeight;
        /// <summary>
        /// Rôles imposés aux sous-maillages d'un maillage à plusieurs matériaux (index = sous-maillage) ; null = sous-maillage 0
        /// d'après le nom du maillage, les suivants en articulations (accent).
        /// </summary>
        public MixamoRig.Part[] SubmeshRoles;

        public Color ColorOf(MixamoRig.Part p)
        {
            switch (p)
            {
                case MixamoRig.Part.Joints: return Joints;
                case MixamoRig.Part.Skin: return Skin;
                case MixamoRig.Part.Pants: return Pants;
                case MixamoRig.Part.Hair: return Hair;
                case MixamoRig.Part.Shoes: return Shoes;
                case MixamoRig.Part.Eyes: return Eyes;
                default: return Surface;
            }
        }

        public Color GlowOf(MixamoRig.Part p)
        {
            switch (p)
            {
                case MixamoRig.Part.Joints: return JointsGlow;
                case MixamoRig.Part.Eyes: return EyesGlow;
                case MixamoRig.Part.Shoes: return Color.black;
                default: return SurfaceGlow;
            }
        }
    }

    /// <summary>
    /// Modèle Mixamo instancié sous un nœud « Mannequin » (même nom et même place que le mannequin procédural : le décalage
    /// visuel du hit-stop de <c>FighterController</c> déplace ce nœud). Hiérarchie :
    /// <c>Fighter / Mannequin (MixamoRig, MixamoAnimator) / Model (Animator humanoïde, squelette, SkinnedMeshRenderer…)</c>.
    ///
    /// Taille : le modèle (<c>Model</c>) est mis à l'échelle pour que sa hauteur mesurée (bornes des maillages en pose de liaison)
    /// atteigne <see cref="MixamoPalette.TargetHeight"/> ; <see cref="Height"/> vaut alors cette cible.
    /// Apparence : un matériau toon par rôle utilisé (<see cref="Part"/>), choisi d'après le nom de chaque maillage (cheveux,
    /// chaussures, haut, bas, corps…) et l'index de ses sous-maillages ; contour toon ; ombre projetée par la surface et la peau.
    /// Le flash de coup teinte <c>_BaseColor</c> comme celui du mannequin. Formes du héros : épaisseur de contour, lueur d'accent
    /// (forme finale), lame de forme libérée tenue dans la main droite. Os résolus une fois (aucun Find par frame).
    /// </summary>
    public sealed class MixamoRig : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>Rôles de matériau du modèle.</summary>
        public enum Part
        {
            /// <summary>Tenue principale (ou tout le modèle s'il n'a qu'un matériau).</summary>
            Surface = 0,
            /// <summary>Articulations du Y Bot, pièces secondaires, visières : accent d'énergie émissif.</summary>
            Joints = 1,
            Skin = 2,
            Pants = 3,
            Hair = 4,
            Shoes = 5,
            Eyes = 6,
        }
        public const int PartCount = 7;

        public MixamoClipSet ClipSet { get; private set; }
        /// <summary>Racine du modèle instancié (porte l'Animator) ; l'animateur l'oriente un peu dans le sens du pas latéral.</summary>
        public Transform ModelRoot { get; private set; }
        public Animator Animator { get; private set; }
        /// <summary>Taille du personnage (m) après mise à l'échelle.</summary>
        public float Height { get; private set; } = 1.8f;
        /// <summary>Hauteur mesurée du modèle importé, avant mise à l'échelle (m).</summary>
        public float RawHeight { get; private set; } = 1.8f;
        /// <summary>Échelle appliquée au nœud du modèle.</summary>
        public float ModelScale { get; private set; } = 1f;
        public Transform Hips { get; private set; }
        public Transform Spine { get; private set; }
        public Transform Chest { get; private set; }
        public Transform Neck { get; private set; }
        public Transform Head { get; private set; }
        public Transform HandL { get; private set; }
        public Transform HandR { get; private set; }
        public IReadOnlyList<SkinnedMeshRenderer> Renderers => _renderers;
        /// <summary>Pointe de la lame de forme libérée, ou la main droite sans lame.</summary>
        public Transform BladeTip => _bladeTip != null ? _bladeTip : HandR;
        public bool HasReleaseBlade => _blade != null;

        readonly List<SkinnedMeshRenderer> _renderers = new List<SkinnedMeshRenderer>(8);
        readonly Material[] _materials = new Material[PartCount];
        readonly Color[] _baseColors = new Color[PartCount];
        readonly Color[] _baseEmission = new Color[PartCount];
        readonly float[] _outlineBase = new float[PartCount];
        // Modèle texturé : matériaux par emplacement (voir SetupTexturedMaterials).
        readonly List<Material> _textured = new List<Material>(8);
        readonly List<Color> _texturedBase = new List<Color>(8);
        readonly List<float> _texturedOutline = new List<float>(8);
        /// <summary>Vrai pour un modèle texturé (VRoid) : pas de palette, pas de pièces posées.</summary>
        public bool IsTextured => _textured.Count > 0;
        float _outlineScale = 1f;
        float _lastFlash = -1f;
        bool _visible = true;

        Renderer _blade;
        Material _bladeMat;
        Transform _bladeTip;
        bool _bladeShown;

        /// <summary>
        /// Instancie le modèle du jeu de clips sous <paramref name="parent"/> (pieds à l'origine locale, regard vers +Z).
        /// Renvoie null si le jeu de clips est inutilisable ou l'avatar invalide.
        /// </summary>
        /// <param name="palette">Couleurs par rôle et taille visée.</param>
        /// <param name="outline">Épaisseur du contour toon (0 = aucun).</param>
        /// <param name="baseMaterial">Matériau URP Lit de repli si le shader toon manque.</param>
        /// <param name="allShadows">Vrai = toutes les pièces projettent une ombre.</param>
        /// <param name="look">Look du personnage : avec <see cref="HybridParts"/>, sa tête (crâne, coiffure, visage), sa tenue de buste
        /// et de bassin sont posées sur le modèle (<see cref="Kit"/>). Null = modèle seul.</param>
        public static MixamoRig Create(Transform parent, MixamoClipSet set, in MixamoPalette palette, float outline,
            Material baseMaterial, bool allShadows = false, MannequinLook look = null, string name = "Mannequin")
        {
            if (set == null || !set.IsUsable) return null;
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var rig = go.AddComponent<MixamoRig>();
            if (!rig.Build(set, in palette, outline, baseMaterial, allShadows, look))
            {
                Destroy(go);
                return null;
            }
            return rig;
        }

        /// <summary>Vrai (défaut) : tête, coiffure, visage et accessoires du mannequin posés sur les modèles Mixamo (hybride).</summary>
        public static bool HybridParts = true;
        /// <summary>Rayon de la tête anime / rayon mesuré du modèle (tête un peu plus grosse : style anime, couvre la tête d'origine).</summary>
        public static float KitHeadScale = 1.1f;
        /// <summary>Échelle de l'os Head du modèle sous la tête anime (la tête d'origine rétrécit à l'intérieur du crâne posé).</summary>
        public static float ModelHeadShrink = 0.78f;
        /// <summary>Part de l'avancée du sommet du crâne (os HeadTop_End) reportée sur la tête anime (les os Head Mixamo sont à l'arrière du cou).</summary>
        public static float KitHeadForward = 0.7f;

        /// <summary>Pièces du mannequin posées sur le modèle (null sans <see cref="HybridParts"/>).</summary>
        public MannequinRig Kit { get; private set; }

        bool Build(MixamoClipSet set, in MixamoPalette palette, float outline, Material baseMaterial, bool allShadows, MannequinLook look)
        {
            ClipSet = set;
            GameObject model = Instantiate(set.Model, transform, false);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            ModelRoot = model.transform;

            Animator anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            if (anim.avatar == null) anim.avatar = set.Avatar;
            anim.runtimeAnimatorController = null;
            anim.applyRootMotion = false;
            // Le graphe est évalué à la main (MixamoAnimator) : pas de culling, pas de mise à jour propre de l'Animator.
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Animator = anim;
            if (anim.avatar == null || !anim.avatar.isHuman)
            {
                Debug.LogWarning("[ShonenClash] Modèle Mixamo sans avatar humanoïde (" + set.name + ") : repli sur le mannequin procédural.");
                return false;
            }

            Hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            Spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            Chest = anim.GetBoneTransform(HumanBodyBones.Chest) ?? Spine;
            Neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            Head = anim.GetBoneTransform(HumanBodyBones.Head);
            HandL = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            HandR = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (Hips == null || Spine == null || Head == null || HandR == null) return false;

            model.GetComponentsInChildren(true, _renderers);
            // Accessoires qui n'ont pas leur place dans le jeu (hache du Brute…) : cachés et retirés de la liste.
            for (int i = _renderers.Count - 1; i >= 0; i--)
            {
                if (!IsHidden(_renderers[i].name)) continue;
                _renderers[i].enabled = false;
                _renderers.RemoveAt(i);
            }
            if (_renderers.Count == 0) return false;
            bool clothed = false;
            for (int i = 0; i < _renderers.Count; i++)
            {
                string n = _renderers[i].name;
                if (Has(n, "top") || Has(n, "bottom") || Has(n, "shirt") || Has(n, "pant")) clothed = true;
            }
            // Hybride : la tête anime remplace cheveux, yeux et cils d'origine (maillages séparés : Remy, Brute, Exo…).
            bool kit = HybridParts && look != null && !set.Textured;
            if (kit)
            {
                for (int i = _renderers.Count - 1; i >= 0; i--)
                {
                    Part r = RoleOf(_renderers[i].name, clothed);
                    if (r != Part.Hair && r != Part.Eyes) continue;
                    _renderers[i].enabled = false;
                    _renderers.RemoveAt(i);
                }
                if (_renderers.Count == 0) return false;
            }
            int roles = 0;
            bool multiSubmesh = false;

            float top = 0f;
            if (set.Textured) top = SetupTexturedMaterials(outline);
            else
            for (int i = 0; i < _renderers.Count; i++)
            {
                SkinnedMeshRenderer smr = _renderers[i];
                Part main = RoleOf(smr.name, clothed);
                int slots = smr.sharedMesh != null ? Mathf.Max(1, smr.sharedMesh.subMeshCount) : 1;
                var mats = new Material[slots];
                bool caster = allShadows;
                for (int s = 0; s < slots; s++)
                {
                    Part role = palette.SubmeshRoles != null && slots > 1 && s < palette.SubmeshRoles.Length ? palette.SubmeshRoles[s]
                        : s == 0 ? main : Part.Joints;
                    mats[s] = MaterialFor(role, in palette, outline, baseMaterial);
                    if (role == Part.Surface || role == Part.Skin) caster = true;
                    roles |= 1 << (int)role;
                }
                if (slots > 1) multiSubmesh = true;
                smr.sharedMaterials = mats;
                smr.updateWhenOffscreen = false;
                smr.skinnedMotionVectors = false;
                smr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                smr.lightProbeUsage = LightProbeUsage.Off;
                smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                smr.receiveShadows = true;
                smr.shadowCastingMode = caster ? ShadowCastingMode.On : ShadowCastingMode.Off;
                Bounds b = smr.bounds;
                float h = b.max.y - transform.position.y;
                if (h > top) top = h;
            }

            // Mise à l'échelle : hauteur mesurée (pose de liaison) → hauteur visée.
            RawHeight = top > 0.3f && top < 10f ? top : 1.8f;
            float target = palette.TargetHeight > 0.5f ? palette.TargetHeight : 1.8f;
            ModelScale = target / RawHeight;
            if (Mathf.Abs(ModelScale - 1f) > 0.005f) ModelRoot.localScale = new Vector3(ModelScale, ModelScale, ModelScale);
            else ModelScale = 1f;
            Height = RawHeight * ModelScale;

            // Modèle à une seule teinte (un rôle, un matériau) : col et ceinture du mannequin ajoutés, accent émissif.
            bool singleTint = !multiSubmesh && (roles & (roles - 1)) == 0;
            if (kit) AttachKit(look, in palette, outline, baseMaterial, singleTint);
            return true;
        }

        /// <summary>
        /// Pose les pièces du mannequin sur les os humanoïdes (en pose de liaison, après la mise à l'échelle) :
        /// tête anime sur <c>Head</c> (rayon = longueur Head → HeadTop_End / 2,06 × <see cref="KitHeadScale"/>, os Head du modèle
        /// réduit à <see cref="ModelHeadShrink"/>), tenue du buste sur <c>UpperChest</c> (repère placé à l'os <c>Spine</c>, longueur
        /// du torse calée sur le cou, largeur sur les épaules), tenue du bassin sur <c>Hips</c> (hauteur et largeur des hanches).
        /// Chaque pivot garde le repère du modèle (Y en haut, Z devant) et une échelle compensée (dimensions en mètres).
        /// </summary>
        void AttachKit(MannequinLook look, in MixamoPalette palette, float outline, Material baseMaterial, bool singleTint)
        {
            Transform root = transform;
            Animator anim = Animator;
            Transform upper = anim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (upper == null) upper = Chest != null ? Chest : Spine;
            Transform lua = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), rua = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform lul = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg), rul = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);

            // Tête : longueur os Head → sommet du crâne (os de fin Mixamo « HeadTop_End », sinon proportion du mannequin).
            Vector3 headL = root.InverseTransformPoint(Head.position);
            Transform top = FindDescendant(Head, "HeadTop");
            Vector3 topL = top != null ? root.InverseTransformPoint(top.position) - headL : Vector3.zero;
            float headLen = topL.y > 0.08f && topL.y < 0.6f ? topL.y : MannequinProportions.HeadRadius * Height * 2.06f;
            float headR = Mathf.Clamp(headLen / 2.06f * KitHeadScale, 0.05f, 0.18f);

            // Buste : la longueur du torse du mannequin tombe sur le cou du modèle ; carrure d'après l'écart des épaules.
            Vector3 spineL = root.InverseTransformPoint(Spine.position);
            Vector3 neckL = root.InverseTransformPoint((Neck != null ? Neck : Head).position);
            float torsoH = Mathf.Clamp((neckL.y - spineL.y) / MannequinProportions.TorsoLength, 1.2f, 3.2f);
            float torsoBuild = 1f;
            if (lua != null && rua != null)
            {
                float half = Mathf.Abs(root.InverseTransformPoint(lua.position).x - root.InverseTransformPoint(rua.position).x) * 0.5f;
                torsoBuild = Mathf.Clamp(half / (MannequinProportions.ShoulderHalfWidth * torsoH), 0.8f, 1.6f);
            }

            // Bassin : hauteur des hanches, largeur d'après l'écart des cuisses.
            Vector3 hipsL = root.InverseTransformPoint(Hips.position);
            float pelvisH = Mathf.Clamp(hipsL.y / MannequinProportions.HipHeight, 1.2f, 3.2f);
            float pelvisBuild = 1f;
            if (lul != null && rul != null)
            {
                float half = Mathf.Abs(root.InverseTransformPoint(lul.position).x - root.InverseTransformPoint(rul.position).x) * 0.5f;
                float x = half / (MannequinProportions.HipHalfWidth * pelvisH);
                pelvisBuild = Mathf.Clamp(2f * x - 1f, 0.8f, 1.6f);
            }

            var spec = new MannequinRig.KitSpec
            {
                Head = true, Torso = true, Pelvis = true,
                HeadRadius = headR,
                TorsoHeight = torsoH, TorsoBuild = torsoBuild,
                PelvisHeight = pelvisH, PelvisBuild = pelvisBuild,
                ForceTrim = singleTint,
                AccentGlow = singleTint ? palette.JointsGlow * 1.6f : Color.black,
            };
            MannequinLook kitLook = look.Clone();
            kitLook.Height = Height;
            // Gabarit toon (contour compris) dont le mannequin copie ses matériaux, comme pour un mannequin entier.
            Material template = ToonMaterials.Toon(Color.white, null, outline, baseMaterial);
            ToonMaterials.SetOutlineColor(template, new Color(0.04f, 0.03f, 0.07f, 1f));
            Kit = MannequinRig.CreateKit(root, kitLook, template != null ? template : baseMaterial, in spec);
            if (template != null) Destroy(template);

            // Tête d'origine réduite à l'intérieur du crâne posé (l'animation humanoïde n'écrit pas l'échelle des os).
            Head.localScale = Head.localScale * ModelHeadShrink;
            Quaternion frame = root.rotation;
            Place(Kit.KitHead, Head, Head.position + root.TransformVector(new Vector3(0f, 0f, topL.z * KitHeadForward)), frame);
            Place(Kit.KitTorso, upper, Spine.position, frame);
            Place(Kit.KitPelvis, Hips, Hips.position, frame);
        }

        static void Place(Transform pivot, Transform bone, Vector3 worldPos, Quaternion worldRot)
        {
            if (pivot == null || bone == null) return;
            pivot.SetParent(bone, false);
            pivot.position = worldPos;
            pivot.rotation = worldRot;
            float s = Mathf.Abs(bone.lossyScale.y);
            float k = s > 1e-5f ? 1f / s : 1f;
            pivot.localScale = new Vector3(k, k, k);
        }

        static Transform FindDescendant(Transform t, string key)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                Transform c = t.GetChild(i);
                if (Has(c.name, key)) return c;
                Transform r = FindDescendant(c, key);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>
        /// Modèle texturé (VRoid) : copies des matériaux toon texturés du prefab (texture, découpe alpha, double face conservées),
        /// contour à l'épaisseur du combattant, tout projette une ombre. Renvoie le haut du modèle (pose de liaison).
        /// </summary>
        float SetupTexturedMaterials(float outline)
        {
            float top = 0f;
            for (int i = 0; i < _renderers.Count; i++)
            {
                SkinnedMeshRenderer smr = _renderers[i];
                Material[] src = smr.sharedMaterials;
                var mats = new Material[src.Length];
                for (int s = 0; s < src.Length; s++)
                {
                    Material m = src[s] != null ? new Material(src[s]) : ToonMaterials.Toon(Color.gray, null, outline, null);
                    if (m == null) continue;
                    m.name = (src[s] != null ? src[s].name : "slot") + "_inst";
                    float w = m.HasProperty(ToonMaterials.OutlineWidthId) ? outline : 0f;
                    if (w > 0f) ToonMaterials.SetOutline(m, w);
                    _textured.Add(m);
                    _texturedBase.Add(m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white);
                    _texturedOutline.Add(w);
                    mats[s] = m;
                }
                smr.sharedMaterials = mats;
                smr.updateWhenOffscreen = false;
                smr.skinnedMotionVectors = false;
                smr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                smr.lightProbeUsage = LightProbeUsage.Off;
                smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                smr.receiveShadows = true;
                smr.shadowCastingMode = ShadowCastingMode.On;
                Bounds b = smr.bounds;
                float h = b.max.y - transform.position.y;
                if (h > top) top = h;
            }
            return top;
        }

        Material MaterialFor(Part part, in MixamoPalette palette, float outline, Material baseMaterial)
        {
            int p = (int)part;
            if (_materials[p] != null) return _materials[p];
            Color color = palette.ColorOf(part);
            Color glow = palette.GlowOf(part);
            // Petites pièces (yeux, chaussures) : pas de contour (un draw call de moins, pas de trous sur les yeux).
            float w = part == Part.Eyes ? 0f : outline;
            Material m = ToonMaterials.Toon(color, glow, w, baseMaterial);
            if (m == null) return null;
            m.name = "Mixamo_" + part;
            ToonMaterials.SetOutlineColor(m, new Color(0.04f, 0.03f, 0.07f, 1f));
            ToonMaterials.SetRim(m, palette.RimStrength > 0f ? palette.Rim : Color.white, palette.RimStrength > 0f ? palette.RimStrength : 0.25f, 3.5f);
            _materials[p] = m;
            _baseColors[p] = color;
            _baseEmission[p] = glow;
            _outlineBase[p] = m.HasProperty(ToonMaterials.OutlineWidthId) ? m.GetFloat(ToonMaterials.OutlineWidthId) : 0f;
            return m;
        }

        static bool Has(string name, string key) => name.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Accessoires masqués : armes portées par certains modèles de la bibliothèque.</summary>
        static bool IsHidden(string name) => Has(name, "axe") || Has(name, "weapon");

        /// <summary>
        /// Rôle d'un maillage d'après son nom (noms des modèles Mixamo : <c>Alpha_Surface</c> / <c>Alpha_Joints</c> du Y Bot,
        /// <c>Body</c> / <c>Tops</c> / <c>Bottoms</c> / <c>Shoes</c> / <c>Hair</c> / <c>Eyes</c> des personnages habillés, visière…).
        /// Le corps est la peau seulement si le modèle a des vêtements séparés ; sinon c'est la surface.
        /// </summary>
        public static Part RoleOf(string meshName, bool clothed)
        {
            string n = meshName ?? string.Empty;
            if (Has(n, "joint") || Has(n, "visor") || Has(n, "earring") || Has(n, "crystal")) return Part.Joints;
            if (Has(n, "hair") || Has(n, "moustache") || Has(n, "beard") || Has(n, "brow") || Has(n, "lash")) return Part.Hair;
            if (Has(n, "eye") || Has(n, "teeth") || Has(n, "caruncula") || Has(n, "mouth") || Has(n, "tongue")) return Part.Eyes;
            if (Has(n, "shoe") || Has(n, "boot")) return Part.Shoes;
            if (Has(n, "bottom") || Has(n, "pant") || Has(n, "trouser")) return Part.Pants;
            if (Has(n, "top") || Has(n, "shirt") || Has(n, "jacket")) return Part.Surface;
            if (clothed && Has(n, "body")) return Part.Skin;
            return Part.Surface;
        }

        void OnDestroy()
        {
            for (int p = 0; p < PartCount; p++) if (_materials[p] != null) Destroy(_materials[p]);
            for (int i = 0; i < _textured.Count; i++) if (_textured[i] != null) Destroy(_textured[i]);
            if (_bladeMat != null) Destroy(_bladeMat);
        }

        // ------------------------------------------------------------------ API visuelle (aucune allocation)

        /// <summary>Teinte les matériaux vers <paramref name="color"/> (flash de coup) ; amount 0 = couleurs d'origine.</summary>
        public void SetFlash(Color color, float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (amount <= 0f && _lastFlash <= 0f) return;
            _lastFlash = amount;
            if (Kit != null) Kit.SetFlash(color, amount);
            for (int p = 0; p < PartCount; p++)
            {
                if (_materials[p] == null) continue;
                Color c = amount <= 0f ? _baseColors[p] : Color.Lerp(_baseColors[p], color, amount);
                SetColor(_materials[p], c);
            }
            for (int i = 0; i < _textured.Count; i++)
                SetColor(_textured[i], amount <= 0f ? _texturedBase[i] : Color.Lerp(_texturedBase[i], color, amount));
        }

        /// <summary>Change la couleur de base d'un rôle (suivie par le flash).</summary>
        public void SetPartColor(Part part, Color color)
        {
            _baseColors[(int)part] = color;
            if (_lastFlash <= 0f) SetColor(_materials[(int)part], color);
        }

        /// <summary>Émission d'un rôle (noir = aucune) ; sans effet si le modèle n'utilise pas ce rôle.</summary>
        public void SetPartEmission(Part part, Color emission) => SetEmission(_materials[(int)part], emission);

        /// <summary>Remet l'émission de la construction.</summary>
        public void ResetPartEmission(Part part) => SetEmission(_materials[(int)part], _baseEmission[(int)part]);

        /// <summary>Épaisseur du contour × <paramref name="scale"/> (1 = celle de la construction).</summary>
        public void SetOutlineScale(float scale)
        {
            if (Mathf.Approximately(scale, _outlineScale)) return;
            _outlineScale = scale;
            for (int p = 0; p < PartCount; p++)
                if (_outlineBase[p] > 0f) ToonMaterials.SetOutline(_materials[p], _outlineBase[p] * scale);
            for (int i = 0; i < _textured.Count; i++)
                if (_texturedOutline[i] > 0f) ToonMaterials.SetOutline(_textured[i], _texturedOutline[i] * scale);
            if (Kit != null) Kit.SetOutlineScale(scale);
        }

        /// <summary>Expression du visage posé (échange de maillage, sans allocation) ; sans effet sans <see cref="Kit"/>.</summary>
        public void SetExpression(MannequinExpression expression)
        {
            if (Kit != null) Kit.SetExpression(expression);
        }

        /// <summary>Affiche ou masque le modèle (Renderers seulement ; les accessoires masqués le restent).</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            for (int i = 0; i < _renderers.Count; i++) _renderers[i].enabled = visible;
            if (Kit != null)
            {
                var kitRenderers = Kit.Renderers;
                for (int i = 0; i < kitRenderers.Count; i++) kitRenderers[i].enabled = visible;
            }
            if (_blade != null) _blade.enabled = visible && _bladeShown;
        }

        // ------------------------------------------------------------------ lame de forme libérée

        /// <summary>
        /// Crée (une fois, à la construction du combattant) la lame de forme libérée : une boîte fine émissive tenue dans le
        /// poing droit, cachée hors forme. Repère de la main Mixamo : Y le long des doigts, l'index du côté -X (après la
        /// conversion d'axes de l'import FBX), le pouce vers +Z : la lame sort du côté de l'index, légèrement vers l'avant.
        /// </summary>
        public void EnsureReleaseBlade(Material baseMaterial)
        {
            if (_blade != null || HandR == null) return;
            var holder = new GameObject("ReleaseBlade");
            holder.transform.SetParent(HandR, false);
            // Compense l'échelle du squelette (unités de l'import, mise à l'échelle du modèle) : la lame est dimensionnée en mètres.
            Vector3 lossy = HandR.lossyScale;
            float k = Mathf.Abs(lossy.y) > 1e-4f ? 1f / Mathf.Abs(lossy.y) : 1f;
            holder.transform.localScale = new Vector3(k, k, k);
            holder.transform.localPosition = new Vector3(0f, 0.075f, 0.015f) * k;   // centre du poing fermé
            Vector3 dir = new Vector3(-1f, 0.05f, 0.3f).normalized;
            holder.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);

            const float length = 1.05f, width = 0.045f, thickness = 0.012f;
            var bladeGo = new GameObject("Blade");
            bladeGo.transform.SetParent(holder.transform, false);
            bladeGo.transform.localPosition = new Vector3(0f, 0.06f + length * 0.5f, 0f);
            bladeGo.transform.localScale = new Vector3(width, length, thickness);
            bladeGo.AddComponent<MeshFilter>().sharedMesh = ArtMeshes.Cube();
            var mr = bladeGo.AddComponent<MeshRenderer>();
            _bladeMat = ToonMaterials.Toon(new Color(0.85f, 0.95f, 1f), Color.black, 0f, baseMaterial);
            if (_bladeMat != null) _bladeMat.name = "Mixamo_ReleaseBlade";
            mr.sharedMaterial = _bladeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            mr.enabled = false;
            _blade = mr;

            var tip = new GameObject("BladeTip");
            tip.transform.SetParent(holder.transform, false);
            tip.transform.localPosition = new Vector3(0f, 0.06f + length, 0f);
            _bladeTip = tip.transform;
        }

        /// <summary>Montre ou cache la lame et règle son émission (couleur × intensité).</summary>
        public void SetReleaseBlade(bool shown, Color emission)
        {
            if (_blade == null) return;
            _bladeShown = shown;
            bool on = shown && _visible;
            if (_blade.enabled != on) _blade.enabled = on;
            if (shown) SetEmission(_bladeMat, emission);
        }

        // ------------------------------------------------------------------ utilitaires

        static void SetColor(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, c);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
        }

        static void SetEmission(Material m, Color c)
        {
            if (m == null || !m.HasProperty(EmissionColorId)) return;
            if (c.maxColorComponent > 0.001f) m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionColorId, c);
        }
    }
}
