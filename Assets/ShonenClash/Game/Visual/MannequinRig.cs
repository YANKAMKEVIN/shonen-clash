using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShonenClash.Game.Visual
{
    /// <summary>Emplacements de matériau d'un mannequin (un matériau instancié par emplacement et par rig). Nouveaux emplacements en fin de liste.</summary>
    public enum MannequinSlot
    {
        Skin = 0,
        Outfit,
        Pants,
        Hair,
        Accent,
        Accent2,
        Shoes,
        Metal,
        Dark,
        /// <summary>Iris (et yeux émissifs des boss).</summary>
        Eyes,
        /// <summary>Blanc des yeux, reflets, dents.</summary>
        Sclera,
        /// <summary>Sourcils (couleur des cheveux assombrie).</summary>
        Brow,
        /// <summary>Intérieur de la bouche, trait des lèvres, cicatrice.</summary>
        Mouth,
    }

    /// <summary>Forme des mains (maillages préconstruits échangés sur le Renderer de la main).</summary>
    public enum MannequinHand
    {
        Fist = 0,
        Open,
    }

    /// <summary>
    /// Hiérarchie de Transform articulée d'un mannequin humanoïde : bassin → (abdomen) → torse → cou → tête ; épaules → bras → avant-bras
    /// → main ; hanches → cuisse → tibia → pied. Un Renderer par segment (16, abdomen compris) + le visage + une traînée de dash
    /// = 18 Renderers (19 avec la lame de forme libérée), sans collider. L'abdomen suit la moitié de la rotation du torse (colonne souple).
    /// Cheveux, accessoires, liserés sont fondus dans le maillage du segment qui les porte (sous-maillages par matériau).
    /// Le visage et les mains changent de forme par échange de maillages préconstruits (aucune allocation en jeu).
    /// Les matériaux sont instanciés depuis un matériau de base URP Lit (propriété <c>_BaseColor</c>), comme <c>MaterialFactory.Colored</c>.
    /// Le rig ne sait rien du gameplay : on lui envoie des <see cref="Pose"/> via <see cref="ApplyPose"/>.
    /// </summary>
    public sealed partial class MannequinRig : MonoBehaviour
    {
        public const int MaxRenderers = 24;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        const int SlotCount = 13;

        public MannequinLook Look { get; private set; }
        public float Height { get; private set; }
        public int RendererCount => _renderers.Count;
        public IReadOnlyList<Renderer> Renderers => _renderers;

        Transform[] _joints;
        Transform _abdomen;
        Vector3 _pelvisRest;
        Material[] _materials;
        Color[] _slotColors;
        readonly List<Renderer> _renderers = new List<Renderer>(24);
        readonly List<Mesh> _meshes = new List<Mesh>(40);
        readonly List<int> _usedSlots = new List<int>(SlotCount);
        Transform _trail;
        Renderer _trailRenderer;
        float _trailAmount = -1f;
        float _lastFlash = -1f;

        // Visage et mains interchangeables.
        MeshFilter _face;
        Mesh[] _faceMeshes;
        MannequinExpression _expression = MannequinExpression.Neutral;
        readonly MeshFilter[] _handFilters = new MeshFilter[2];
        readonly Mesh[,] _handMeshes = new Mesh[2, 2];
        readonly MannequinHand[] _handShapes = new MannequinHand[2];

        // Étirement des membres pendant la frappe (smear) : avant-bras gauche/droit, tibias gauche/droit.
        readonly float[] _smear = new float[4];
        readonly float[] _smearApplied = new float[4];
        static readonly MannequinJoint[] SmearJoints = { MannequinJoint.ElbowL, MannequinJoint.ElbowR, MannequinJoint.KneeL, MannequinJoint.KneeR };

        // Formes du héros (ajouts) : lame de forme libérée, émissions d'origine, contour.
        Color[] _baseEmission;
        Renderer _releaseBlade;
        Material _releaseBladeMat;
        Transform _bladeTip;
        bool _bladeShown, _visible = true;
        float[] _outlineBase;
        float _outlineScale = 1f;

        // ------------------------------------------------------------------
        // API publique
        // ------------------------------------------------------------------

        public Transform GetJoint(MannequinJoint j) => _joints[(int)j];
        public Transform Pelvis => _joints[(int)MannequinJoint.Pelvis];
        public Transform Torso => _joints[(int)MannequinJoint.Torso];
        public Transform Head => _joints[(int)MannequinJoint.Head];
        public Transform HandL => _joints[(int)MannequinJoint.WristL];
        public Transform HandR => _joints[(int)MannequinJoint.WristR];
        /// <summary>Pièce d'abdomen (enfant du bassin, suit la moitié de la rotation du torse).</summary>
        public Transform Abdomen => _abdomen;
        /// <summary>Expression affichée.</summary>
        public MannequinExpression Expression => _expression;

        /// <summary>Crée un mannequin sous <paramref name="parent"/> (position locale zéro = pieds au sol). Le matériau de base peut être null (URP Lit trouvé par nom).</summary>
        public static MannequinRig Create(Transform parent, MannequinLook look, Material baseMaterial, string name = "Mannequin")
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var rig = go.AddComponent<MannequinRig>();
            rig.Build(look.Clone(), baseMaterial);
            return rig;
        }

        /// <summary>Applique une pose : rotations locales de chaque pivot et décalage du bassin (fraction de la taille).</summary>
        public void ApplyPose(Pose pose)
        {
            for (int i = 0; i < _joints.Length; i++) _joints[i].localRotation = pose.Rot[i];
            _joints[0].localPosition = _pelvisRest + pose.PelvisOffset * Height;
            if (_abdomen != null) _abdomen.localRotation = Quaternion.Slerp(Quaternion.identity, pose.Rot[(int)MannequinJoint.Torso], 0.5f);
            for (int i = 0; i < 4; i++)
            {
                if (Mathf.Abs(_smear[i] - _smearApplied[i]) < 0.0005f) continue;
                _smearApplied[i] = _smear[i];
                float s = 1f + _smear[i];
                float w = 1f / Mathf.Sqrt(s);   // volume à peu près conservé : le membre s'allonge et s'affine
                _joints[(int)SmearJoints[i]].localScale = new Vector3(w, s, w);
            }
        }

        /// <summary>
        /// Étirement de frappe (smear), appliqué au prochain <see cref="ApplyPose"/> : 0 = aucun, 0.3 = membre allongé de 30 %.
        /// Porte sur l'avant-bras (et le poing, qui s'allonge avec lui) ou sur le tibia.
        /// </summary>
        public void SetSmear(float leftArm, float rightArm, float leftLeg, float rightLeg)
        {
            _smear[0] = Mathf.Clamp(leftArm, 0f, 0.6f);
            _smear[1] = Mathf.Clamp(rightArm, 0f, 0.6f);
            _smear[2] = Mathf.Clamp(leftLeg, 0f, 0.6f);
            _smear[3] = Mathf.Clamp(rightLeg, 0f, 0.6f);
        }

        /// <summary>Change l'expression du visage (échange de maillage, sans allocation ; rien si inchangée).</summary>
        public void SetExpression(MannequinExpression expression)
        {
            if (expression == _expression || _face == null) return;
            int i = (int)expression;
            if (i < 0 || i >= _faceMeshes.Length) return;
            _expression = expression;
            _face.sharedMesh = _faceMeshes[i];
        }

        /// <summary>
        /// Forme d'une main (poing / main ouverte). La main droite reste fermée tant qu'elle tient une lame (katana du look ou lame
        /// de la forme libérée affichée).
        /// </summary>
        public void SetHandShape(bool right, MannequinHand shape)
        {
            int h = right ? 1 : 0;
            if (right && (_bladeShown || Look.Has(MannequinAccessory.BladeHand))) shape = MannequinHand.Fist;
            if (_handShapes[h] == shape || _handFilters[h] == null) return;
            _handShapes[h] = shape;
            _handFilters[h].sharedMesh = _handMeshes[h, (int)shape];
        }

        public MannequinHand GetHandShape(bool right) => _handShapes[right ? 1 : 0];

        /// <summary>Teinte tous les matériaux vers <paramref name="color"/> (flash de coup). amount 0 = couleurs d'origine.</summary>
        public void SetFlash(Color color, float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (amount <= 0f && _lastFlash <= 0f) return;
            _lastFlash = amount;
            for (int s = 0; s < SlotCount; s++)
            {
                Color c = amount <= 0f ? _slotColors[s] : Color.Lerp(_slotColors[s], color, amount);
                SetColor(_materials[s], c);
            }
        }

        /// <summary>Traînée de dash : 0 = invisible, 1 = pleine longueur.</summary>
        public void SetTrail(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (Mathf.Approximately(amount, _trailAmount)) return;
            _trailAmount = amount;
            bool on = amount > 0.02f && _visible;
            if (_trailRenderer.enabled != on) _trailRenderer.enabled = on;
            // La traînée s'allonge et s'élargit un peu en sortie de dash.
            if (amount > 0.02f) _trail.localScale = new Vector3(0.75f + 0.25f * amount, 0.75f + 0.25f * amount, amount * 1.1f * Height);
        }

        /// <summary>Affiche ou masque tout le mannequin (les Renderers seulement).</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            for (int i = 0; i < _renderers.Count; i++) _renderers[i].enabled = visible;
            if (_trailAmount <= 0.02f || !visible) _trailRenderer.enabled = false;
            _trailAmount = -1f;   // le prochain SetTrail réévalue l'affichage
            if (_releaseBlade != null) _releaseBlade.enabled = visible && _bladeShown;
        }

        // ------------------------------------------------------------------
        // Formes du héros (buff d'aura, forme libérée, forme finale) : changements rares, aucune allocation après la création
        // ------------------------------------------------------------------

        /// <summary>Pointe de la lame de forme libérée (traînée de lame) ; la main droite si le rig n'a pas de lame séparée.</summary>
        public Transform BladeTip => _bladeTip != null ? _bladeTip : HandR;
        /// <summary>Vrai si la lame séparée de la forme libérée existe (voir <see cref="EnsureReleaseBlade"/>).</summary>
        public bool HasReleaseBlade => _releaseBlade != null;

        /// <summary>
        /// Crée (une fois) la lame de la forme libérée : un Renderer à part, enfant de la main droite, caché hors forme, avec son
        /// propre matériau émissif (le métal partagé des autres pièces n'est pas touché). Sans effet si le look tient déjà une lame
        /// en main (<see cref="MannequinAccessory.BladeHand"/>) : <see cref="SetReleaseBlade"/> allume alors le métal.
        /// À appeler à la construction du combattant (pas pendant un coup : construction de maillage).
        /// </summary>
        public void EnsureReleaseBlade()
        {
            if (_releaseBlade != null || Look.Has(MannequinAccessory.BladeHand)) return;
            float H = Height;
            int metal = S(MannequinSlot.Metal), dark = S(MannequinSlot.Dark), acc = S(MannequinSlot.Accent);
            var handCenter = new Vector3(0f, -MannequinProportions.HandCenter * H, 0f);
            Vector3 d = new Vector3(0f, -0.9f, 0.45f).normalized;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, d);
            var mb = new MannequinMeshBuilder(SlotCount);
            mb.AddBox(handCenter + d * (0.37f * H), new Vector3(0.032f * H, 0.64f * H, 0.009f * H), rot, metal);   // lame
            mb.AddBox(handCenter + d * (0.045f * H), new Vector3(0.085f * H, 0.014f * H, 0.028f * H), rot, acc);   // garde
            mb.AddBox(handCenter - d * (0.005f * H), new Vector3(0.022f * H, 0.11f * H, 0.022f * H), rot, dark);   // poignée
            Mesh mesh = mb.ToMesh(name + "_ReleaseBlade", _usedSlots);
            _meshes.Add(mesh);

            _releaseBladeMat = new Material(_materials[metal]) { name = "Mannequin_ReleaseBlade" };
            SetColor(_releaseBladeMat, new Color(0.85f, 0.95f, 1f));
            Art.ToonMaterials.SetOutline(_releaseBladeMat, 0f);   // boîte fine : un contour ouvrirait des trous, et coûterait une passe
            var mats = new Material[_usedSlots.Count];
            for (int i = 0; i < mats.Length; i++) mats[i] = _usedSlots[i] == metal ? _releaseBladeMat : _materials[_usedSlots[i]];

            var go = new GameObject("ReleaseBlade");
            go.transform.SetParent(HandR, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            mr.enabled = false;
            _releaseBlade = mr;

            var tip = new GameObject("BladeTip");
            tip.transform.SetParent(go.transform, false);
            tip.transform.localPosition = handCenter + d * (0.68f * H);
            _bladeTip = tip.transform;
        }

        /// <summary>
        /// Montre ou cache la lame de forme libérée et règle son émission (couleur × intensité, noir = éteinte).
        /// Sans lame séparée mais avec une lame en main, c'est le métal du rig qui s'allume.
        /// </summary>
        public void SetReleaseBlade(bool shown, Color emission)
        {
            if (_releaseBlade != null)
            {
                _bladeShown = shown;
                bool on = shown && _visible;
                if (_releaseBlade.enabled != on) _releaseBlade.enabled = on;
                if (shown) SetEmission(_releaseBladeMat, emission);
                if (shown) SetHandShape(true, MannequinHand.Fist);
            }
            else if (Look.Has(MannequinAccessory.BladeHand))
                SetSlotEmission(MannequinSlot.Metal, shown ? emission : Color.black);
        }

        /// <summary>Couleur de base d'un emplacement (suivie par le flash de coup, qui y revient).</summary>
        public Color GetSlotColor(MannequinSlot slot) => _slotColors[S(slot)];

        /// <summary>Change la couleur de base d'un emplacement (ex. cheveux teintés de la forme finale).</summary>
        public void SetSlotColor(MannequinSlot slot, Color color)
        {
            int s = S(slot);
            _slotColors[s] = color;
            if (_lastFlash <= 0f) SetColor(_materials[s], color);   // pendant un flash, SetFlash y reviendra
        }

        /// <summary>Émission d'un emplacement (noir = aucune).</summary>
        public void SetSlotEmission(MannequinSlot slot, Color color) => SetEmission(S(slot), color);

        /// <summary>Remet l'émission d'origine (celle du look) d'un emplacement.</summary>
        public void ResetSlotEmission(MannequinSlot slot) => SetEmission(S(slot), _baseEmission[S(slot)]);

        /// <summary>
        /// Épaisseur du contour toon × <paramref name="scale"/> (1 = celle de la construction). Les pièces sans contour (yeux,
        /// accessoires…) restent sans contour.
        /// </summary>
        public void SetOutlineScale(float scale)
        {
            if (Mathf.Approximately(scale, _outlineScale)) return;
            if (_outlineBase == null)
            {
                _outlineBase = new float[SlotCount];
                for (int s = 0; s < SlotCount; s++)
                {
                    Material m = _materials[s];
                    _outlineBase[s] = m != null && m.HasProperty(Art.ToonMaterials.OutlineWidthId) ? m.GetFloat(Art.ToonMaterials.OutlineWidthId) : 0f;
                }
            }
            _outlineScale = scale;
            for (int s = 0; s < SlotCount; s++)
                if (_outlineBase[s] > 0f) Art.ToonMaterials.SetOutline(_materials[s], _outlineBase[s] * scale);
        }

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        /// <summary>Mesures dérivées du look, partagées par les constructeurs de pièces.</summary>
        struct Dims
        {
            public float H, Bw, Bd, Th, Arm, Hw, R;
            public float UaLen, FaLen, ThLen, ShLen;
        }

        void Build(MannequinLook look, Material baseMaterial)
        {
            Look = look;
            Height = look.Height;
            CreateMaterials(look, baseMaterial);

            var d = new Dims();
            float H = d.H = Height;
            d.Bw = look.Build;                          // largeur
            d.Bd = Mathf.Lerp(1f, look.Build, 0.7f);    // profondeur
            d.Th = Mathf.Lerp(1f, look.Build, 0.8f);    // épaisseur des membres
            d.Arm = look.ArmLength;
            d.Hw = Mathf.Lerp(1f, look.Build, 0.3f);    // largeur de la tête
            d.R = MannequinProportions.HeadRadius * H;
            d.UaLen = MannequinProportions.UpperArm * H * d.Arm;
            d.FaLen = MannequinProportions.Forearm * H * d.Arm;
            d.ThLen = MannequinProportions.Thigh * H;
            d.ShLen = MannequinProportions.Shin * H;

            _joints = new Transform[MannequinJoints.Count];
            _pelvisRest = new Vector3(0f, MannequinProportions.HipHeight * H, 0f);

            // --- Pivots ---------------------------------------------------
            var pelvis = MakePivot(MannequinJoint.Pelvis, transform, _pelvisRest);
            var waist = new Vector3(0f, MannequinProportions.PelvisToWaist * H, 0f);
            var torso = MakePivot(MannequinJoint.Torso, pelvis, waist);
            var neck = MakePivot(MannequinJoint.Neck, torso, new Vector3(0f, MannequinProportions.TorsoLength * H, 0f));
            var head = MakePivot(MannequinJoint.Head, neck, new Vector3(0f, MannequinProportions.NeckLength * H, 0f));
            var abGo = new GameObject("Abdomen");
            abGo.transform.SetParent(pelvis, false);
            abGo.transform.localPosition = waist;
            _abdomen = abGo.transform;

            float shoulderX = MannequinProportions.ShoulderHalfWidth * H * d.Bw;
            float shoulderY = (MannequinProportions.TorsoLength - MannequinProportions.ShoulderDrop) * H;
            float hipX = MannequinProportions.HipHalfWidth * H * Mathf.Lerp(1f, d.Bw, 0.5f);

            var shoulderL = MakePivot(MannequinJoint.ShoulderL, torso, new Vector3(-shoulderX, shoulderY, 0f));
            var elbowL = MakePivot(MannequinJoint.ElbowL, shoulderL, new Vector3(0f, -d.UaLen, 0f));
            var wristL = MakePivot(MannequinJoint.WristL, elbowL, new Vector3(0f, -d.FaLen, 0f));
            var shoulderR = MakePivot(MannequinJoint.ShoulderR, torso, new Vector3(shoulderX, shoulderY, 0f));
            var elbowR = MakePivot(MannequinJoint.ElbowR, shoulderR, new Vector3(0f, -d.UaLen, 0f));
            var wristR = MakePivot(MannequinJoint.WristR, elbowR, new Vector3(0f, -d.FaLen, 0f));

            var hipL = MakePivot(MannequinJoint.HipL, pelvis, new Vector3(-hipX, 0f, 0f));
            var kneeL = MakePivot(MannequinJoint.KneeL, hipL, new Vector3(0f, -d.ThLen, 0f));
            var ankleL = MakePivot(MannequinJoint.AnkleL, kneeL, new Vector3(0f, -d.ShLen, 0f));
            var hipR = MakePivot(MannequinJoint.HipR, pelvis, new Vector3(hipX, 0f, 0f));
            var kneeR = MakePivot(MannequinJoint.KneeR, hipR, new Vector3(0f, -d.ThLen, 0f));
            var ankleR = MakePivot(MannequinJoint.AnkleR, kneeR, new Vector3(0f, -d.ShLen, 0f));

            // --- Tronc --------------------------------------------------------
            var mb = new MannequinMeshBuilder(SlotCount);
            BuildPelvis(mb, look, d);
            Attach(pelvis, mb, "Pelvis");

            mb = new MannequinMeshBuilder(SlotCount);
            BuildAbdomen(mb, look, d);
            Attach(_abdomen, mb, "Abdomen");

            mb = new MannequinMeshBuilder(SlotCount);
            BuildChest(mb, look, d);
            Attach(torso, mb, "Torso");

            // --- Tête : crâne, cheveux, accessoires ; visage à part (expressions) ---
            mb = new MannequinMeshBuilder(SlotCount);
            BuildHead(mb, look, d);
            Attach(head, mb, "Head");
            BuildFace(head, look, d);

            // --- Bras ------------------------------------------------------
            for (int side = 0; side < 2; side++)
            {
                bool right = side == 1;
                Transform sh = right ? shoulderR : shoulderL, el = right ? elbowR : elbowL, wr = right ? wristR : wristL;
                string sfx = right ? "R" : "L";
                mb = new MannequinMeshBuilder(SlotCount);
                BuildUpperArm(mb, look, d, right);
                Attach(sh, mb, "UpperArm" + sfx);

                mb = new MannequinMeshBuilder(SlotCount);
                BuildForearm(mb, look, d, right);
                Attach(el, mb, "Forearm" + sfx);

                BuildHands(wr, look, d, right, "Hand" + sfx);
            }

            // --- Jambes ----------------------------------------------------
            for (int side = 0; side < 2; side++)
            {
                bool right = side == 1;
                Transform hp = right ? hipR : hipL, kn = right ? kneeR : kneeL, an = right ? ankleR : ankleL;
                string sfx = right ? "R" : "L";
                mb = new MannequinMeshBuilder(SlotCount);
                BuildThigh(mb, look, d, right);
                Attach(hp, mb, "Thigh" + sfx);

                mb = new MannequinMeshBuilder(SlotCount);
                BuildShin(mb, look, d, right);
                Attach(kn, mb, "Shin" + sfx);

                mb = new MannequinMeshBuilder(SlotCount);
                BuildFoot(mb, look, d, right);
                Attach(an, mb, "Foot" + sfx);
            }

            BuildTrail(look, H);
            ApplyPose(new Pose("rest"));
            if (_renderers.Count + 1 > MaxRenderers)
                Debug.LogWarning($"[Mannequin] {name} : {_renderers.Count + 1} Renderers (budget {MaxRenderers}).");
        }

        static int S(MannequinSlot slot) => (int)slot;

        Transform MakePivot(MannequinJoint joint, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(MannequinJoints.Names[(int)joint]);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            _joints[(int)joint] = go.transform;
            return go.transform;
        }

        /// <summary>Transforme le constructeur en maillage + MeshRenderer sur le pivot. Les sous-maillages suivent l'ordre des emplacements non vides.</summary>
        void Attach(Transform pivot, MannequinMeshBuilder builder, string meshName)
        {
            Mesh mesh = builder.ToMesh(name + "_" + meshName, _usedSlots);
            _meshes.Add(mesh);
            var mats = new Material[_usedSlots.Count];
            for (int i = 0; i < mats.Length; i++) mats[i] = _materials[_usedSlots[i]];
            AddRenderer(pivot.gameObject, mesh, mats, true);
        }

        MeshFilter AddRenderer(GameObject go, Mesh mesh, Material[] mats, bool shadows)
        {
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _renderers.Add(mr);
            return mf;
        }

        /// <summary>Matériaux d'une liste d'emplacements imposée (maillages interchangeables).</summary>
        Material[] MaterialsFor(IList<int> slots)
        {
            var mats = new Material[slots.Count];
            for (int i = 0; i < mats.Length; i++) mats[i] = _materials[slots[i]];
            return mats;
        }

        // ------------------------------------------------------------------
        // Matériaux
        // ------------------------------------------------------------------

        void CreateMaterials(MannequinLook look, Material baseMaterial)
        {
            _materials = new Material[SlotCount];
            _slotColors = new Color[SlotCount];
            _baseEmission = new Color[SlotCount];
            _slotColors[S(MannequinSlot.Skin)] = look.Skin;
            _slotColors[S(MannequinSlot.Outfit)] = look.Outfit;
            _slotColors[S(MannequinSlot.Pants)] = look.Pants;
            _slotColors[S(MannequinSlot.Hair)] = look.HairColor;
            _slotColors[S(MannequinSlot.Accent)] = look.Accent;
            _slotColors[S(MannequinSlot.Accent2)] = look.Accent2;
            _slotColors[S(MannequinSlot.Shoes)] = look.Shoes;
            _slotColors[S(MannequinSlot.Metal)] = new Color(0.82f, 0.86f, 0.92f);
            _slotColors[S(MannequinSlot.Dark)] = new Color(0.1f, 0.1f, 0.13f);
            _slotColors[S(MannequinSlot.Eyes)] = look.Eyes;
            _slotColors[S(MannequinSlot.Sclera)] = new Color(0.97f, 0.97f, 0.98f);
            _slotColors[S(MannequinSlot.Brow)] = look.Hair == HairStyle.None
                ? Color.Lerp(look.Skin, Color.black, 0.55f)
                : Color.Lerp(look.HairColor, Color.black, 0.3f);
            _slotColors[S(MannequinSlot.Mouth)] = Color.Lerp(new Color(0.38f, 0.1f, 0.12f), look.Skin * 0.35f, 0.25f);

            for (int s = 0; s < SlotCount; s++)
            {
                _materials[s] = Colored(baseMaterial, _slotColors[s]);
                _materials[s].name = "Mannequin_" + (MannequinSlot)s;
            }
            // Traits du visage : maillages plats juste devant la peau, un contour en coque inversée les noircirait.
            Art.ToonMaterials.SetOutline(_materials[S(MannequinSlot.Eyes)], 0f);
            Art.ToonMaterials.SetOutline(_materials[S(MannequinSlot.Sclera)], 0f);
            Art.ToonMaterials.SetOutline(_materials[S(MannequinSlot.Brow)], 0f);
            Art.ToonMaterials.SetOutline(_materials[S(MannequinSlot.Mouth)], 0f);
            // Mèches à facettes plates : contour radial (depuis le pivot de la tête) pour ne pas ouvrir de fentes aux arêtes.
            Art.ToonMaterials.SetOutlineRadial(_materials[S(MannequinSlot.Hair)], true);

            if (look.AccentGlow > look.Glow)
                SetEmission(S(MannequinSlot.Accent), look.Accent * look.AccentGlow);

            if (look.Glow > 0f)
            {
                SetEmission(S(MannequinSlot.Accent), look.Accent * look.Glow);
                SetEmission(S(MannequinSlot.Accent2), look.Accent2 * (0.8f * look.Glow));
                SetEmission(S(MannequinSlot.Eyes), look.Accent * look.Glow * 1.5f);
                SetEmission(S(MannequinSlot.Outfit), look.Outfit * (0.25f * look.Glow));
                SetEmission(S(MannequinSlot.Skin), look.Skin * (0.2f * look.Glow));
                SetEmission(S(MannequinSlot.Pants), look.Pants * (0.2f * look.Glow));
            }
            for (int s = 0; s < SlotCount; s++)
                if (_materials[s].HasProperty(EmissionColorId)) _baseEmission[s] = _materials[s].GetColor(EmissionColorId);
        }

        void SetEmission(int slot, Color color)
        {
            var m = _materials[slot];
            if (!m.HasProperty(EmissionColorId)) return;
            m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionColorId, color);
        }

        static Material Colored(Material baseMaterial, Color color)
        {
            Material m;
            if (baseMaterial != null) m = new Material(baseMaterial);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(shader);
            }
            SetColor(m, color);
            return m;
        }

        static void SetColor(Material m, Color color)
        {
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
        }

        void BuildTrail(MannequinLook look, float H)
        {
            var go = new GameObject("DashTrail");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.55f * H, -0.12f * H);
            _trail = go.transform;
            var mb = new MannequinMeshBuilder(1);
            // Cône couché dont la pointe part vers l'arrière (-Z) ; longueur 1 mise à l'échelle par SetTrail.
            mb.AddCone(Vector3.zero, 0.22f * H, 1f, Quaternion.Euler(-90f, 0f, 0f), 0, 6);
            Mesh mesh = mb.ToMesh(name + "_Trail", _usedSlots);
            _meshes.Add(mesh);
            var mat = Colored(_materials[0], look.Trail);
            mat.name = "Mannequin_Trail";
            Art.ToonMaterials.SetOutline(mat, 0f);
            _trailMaterial = mat;
            SetEmission(mat, look.Trail * 0.9f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.enabled = false;
            _trailRenderer = mr;
            go.transform.localScale = new Vector3(1f, 1f, 0.001f);
        }

        Material _trailMaterial;

        static void SetEmission(Material m, Color c)
        {
            if (!m.HasProperty(EmissionColorId)) return;
            m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionColorId, c);
        }

        void OnDestroy()
        {
            for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
            if (_materials != null) for (int i = 0; i < _materials.Length; i++) if (_materials[i] != null) Destroy(_materials[i]);
            if (_trailMaterial != null) Destroy(_trailMaterial);
            if (_releaseBladeMat != null) Destroy(_releaseBladeMat);
        }
    }
}
