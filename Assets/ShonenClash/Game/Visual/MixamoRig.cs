using System.Collections.Generic;
using ShonenClash.Game.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Modèle Mixamo instancié sous un nœud « Mannequin » (même nom et même place que le mannequin procédural : le décalage
    /// visuel du hit-stop de <c>FighterController</c> déplace ce nœud). Hiérarchie :
    /// <c>Fighter / Mannequin (MixamoRig, MixamoAnimator) / Model (Animator humanoïde, squelette, SkinnedMeshRenderer)</c>.
    ///
    /// Apparence : un matériau toon par rôle (surface = teinte du corps, articulations = accent émissif), contour toon, ombres
    /// projetées par la surface seulement. Le flash de coup teinte <c>_BaseColor</c> comme celui du mannequin. Formes du héros :
    /// épaisseur de contour, lueur d'accent (forme finale), lame de forme libérée tenue dans la main droite.
    /// Les os utiles sont résolus une fois à la construction (aucun Find par frame).
    /// </summary>
    public sealed class MixamoRig : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>Rôles de matériau du modèle.</summary>
        public enum Part { Surface = 0, Joints = 1 }
        const int PartCount = 2;

        public MixamoClipSet ClipSet { get; private set; }
        /// <summary>Racine du modèle instancié (porte l'Animator) ; l'animateur l'oriente un peu dans le sens du pas latéral.</summary>
        public Transform ModelRoot { get; private set; }
        public Animator Animator { get; private set; }
        /// <summary>Taille du personnage (m), mesurée sur le maillage en pose de liaison.</summary>
        public float Height { get; private set; } = 1.8f;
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

        readonly List<SkinnedMeshRenderer> _renderers = new List<SkinnedMeshRenderer>(2);
        readonly Material[] _materials = new Material[PartCount];
        readonly Color[] _baseColors = new Color[PartCount];
        readonly Color[] _baseEmission = new Color[PartCount];
        readonly float[] _outlineBase = new float[PartCount];
        float _outlineScale = 1f;
        float _lastFlash = -1f;
        bool _visible = true;

        Renderer _blade;
        Material _bladeMat;
        Transform _bladeTip;
        bool _bladeShown;

        /// <summary>
        /// Instancie le modèle du jeu de clips sous <paramref name="parent"/> (pieds à l'origine locale, regard vers +Z).
        /// Renvoie null si le jeu de clips est inutilisable.
        /// </summary>
        /// <param name="surface">Couleur du corps (surface du Y Bot).</param>
        /// <param name="joints">Couleur des articulations.</param>
        /// <param name="jointsEmission">Émission des articulations (accent ; noir = aucune).</param>
        /// <param name="outline">Épaisseur du contour toon (0 = aucun).</param>
        /// <param name="baseMaterial">Matériau URP Lit de repli si le shader toon manque.</param>
        /// <param name="allShadows">Vrai = les articulations projettent aussi une ombre.</param>
        public static MixamoRig Create(Transform parent, MixamoClipSet set, Color surface, Color joints, Color jointsEmission,
            float outline, Material baseMaterial, bool allShadows = false, string name = "Mannequin")
        {
            if (set == null || !set.IsUsable) return null;
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var rig = go.AddComponent<MixamoRig>();
            if (!rig.Build(set, surface, joints, jointsEmission, outline, baseMaterial, allShadows))
            {
                Destroy(go);
                return null;
            }
            return rig;
        }

        bool Build(MixamoClipSet set, Color surface, Color joints, Color jointsEmission, float outline, Material baseMaterial, bool allShadows)
        {
            ClipSet = set;
            GameObject model = Instantiate(set.Model, transform, false);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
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

            // Matériaux toon par rôle (copies : chaque combattant a les siens, pour le flash et les formes).
            _materials[(int)Part.Surface] = MakeMaterial("Mixamo_Surface", surface, Color.black, outline, baseMaterial);
            _materials[(int)Part.Joints] = MakeMaterial("Mixamo_Joints", joints, jointsEmission, outline, baseMaterial);
            _baseColors[(int)Part.Surface] = surface;
            _baseColors[(int)Part.Joints] = joints;
            _baseEmission[(int)Part.Surface] = Color.black;
            _baseEmission[(int)Part.Joints] = jointsEmission;
            for (int p = 0; p < PartCount; p++)
            {
                Material m = _materials[p];
                _outlineBase[p] = m != null && m.HasProperty(ToonMaterials.OutlineWidthId) ? m.GetFloat(ToonMaterials.OutlineWidthId) : 0f;
            }

            model.GetComponentsInChildren(true, _renderers);
            float top = 0f;
            for (int i = 0; i < _renderers.Count; i++)
            {
                SkinnedMeshRenderer smr = _renderers[i];
                Part part = PartOf(smr, i);
                Material mat = _materials[(int)part];
                int slots = smr.sharedMesh != null ? Mathf.Max(1, smr.sharedMesh.subMeshCount) : 1;
                var mats = new Material[slots];
                for (int s = 0; s < slots; s++) mats[s] = mat;
                smr.sharedMaterials = mats;
                smr.updateWhenOffscreen = false;
                smr.skinnedMotionVectors = false;
                smr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                smr.lightProbeUsage = LightProbeUsage.Off;
                smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                smr.receiveShadows = true;
                smr.shadowCastingMode = part == Part.Surface || allShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                Bounds b = smr.bounds;
                float h = b.max.y - transform.position.y;
                if (h > top) top = h;
            }
            Height = top > 1.2f && top < 2.6f ? top : 1.8f;
            return _renderers.Count > 0;
        }

        /// <summary>Le Y Bot a deux maillages : « Alpha_Surface » (corps) et « Alpha_Joints » (articulations).</summary>
        static Part PartOf(SkinnedMeshRenderer smr, int index)
        {
            string n = smr.name;
            if (n.IndexOf("Joint", System.StringComparison.OrdinalIgnoreCase) >= 0) return Part.Joints;
            return Part.Surface;
        }

        static Material MakeMaterial(string name, Color color, Color emission, float outline, Material baseMaterial)
        {
            Material m = ToonMaterials.Toon(color, emission, outline, baseMaterial);
            if (m == null) return null;
            m.name = name;
            ToonMaterials.SetOutlineColor(m, new Color(0.04f, 0.03f, 0.07f, 1f));
            ToonMaterials.SetRim(m, Color.white, 0.25f, 3.5f);
            return m;
        }

        void OnDestroy()
        {
            for (int p = 0; p < PartCount; p++) if (_materials[p] != null) Destroy(_materials[p]);
            if (_bladeMat != null) Destroy(_bladeMat);
        }

        // ------------------------------------------------------------------ API visuelle (aucune allocation)

        /// <summary>Teinte les matériaux vers <paramref name="color"/> (flash de coup) ; amount 0 = couleurs d'origine.</summary>
        public void SetFlash(Color color, float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (amount <= 0f && _lastFlash <= 0f) return;
            _lastFlash = amount;
            for (int p = 0; p < PartCount; p++)
            {
                Color c = amount <= 0f ? _baseColors[p] : Color.Lerp(_baseColors[p], color, amount);
                SetColor(_materials[p], c);
            }
        }

        /// <summary>Change la couleur de base d'un rôle (suivie par le flash).</summary>
        public void SetPartColor(Part part, Color color)
        {
            _baseColors[(int)part] = color;
            if (_lastFlash <= 0f) SetColor(_materials[(int)part], color);
        }

        /// <summary>Émission d'un rôle (noir = aucune).</summary>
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
        }

        /// <summary>Affiche ou masque le modèle (Renderers seulement).</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            for (int i = 0; i < _renderers.Count; i++) _renderers[i].enabled = visible;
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
            // Compense une éventuelle échelle du squelette (unités de l'import) : la lame est dimensionnée en mètres.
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
