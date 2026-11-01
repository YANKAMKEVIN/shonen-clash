using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShonenClash.Game.Visual
{
    /// <summary>Emplacements de matériau d'un mannequin (un matériau instancié par emplacement et par rig).</summary>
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
        Eyes,
    }

    /// <summary>
    /// Hiérarchie de Transform articulée d'un mannequin humanoïde : bassin → torse → cou → tête ; épaules → bras → avant-bras → main ;
    /// hanches → cuisse → tibia → pied. Un Renderer par segment (15) + une traînée de dash = 16 Renderers, sans collider.
    /// Cheveux, accessoires, liserés sont fondus dans le maillage du segment qui les porte (sous-maillages par matériau).
    /// Les matériaux sont instanciés depuis un matériau de base URP Lit (propriété <c>_BaseColor</c>), comme <c>MaterialFactory.Colored</c>.
    /// Le rig ne sait rien du gameplay : on lui envoie des <see cref="Pose"/> via <see cref="ApplyPose"/>.
    /// </summary>
    public sealed class MannequinRig : MonoBehaviour
    {
        public const int MaxRenderers = 20;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        const int SlotCount = 10;

        public MannequinLook Look { get; private set; }
        public float Height { get; private set; }
        public int RendererCount => _renderers.Count;
        public IReadOnlyList<Renderer> Renderers => _renderers;

        Transform[] _joints;
        Vector3 _pelvisRest;
        Material[] _materials;
        Color[] _slotColors;
        readonly List<Renderer> _renderers = new List<Renderer>(20);
        readonly List<Mesh> _meshes = new List<Mesh>(20);
        readonly List<int> _usedSlots = new List<int>(SlotCount);
        Transform _trail;
        Renderer _trailRenderer;
        float _trailAmount = -1f;
        float _flashAmount;
        float _lastFlash = -1f;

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
        }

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
            bool on = amount > 0.02f;
            if (_trailRenderer.enabled != on) _trailRenderer.enabled = on;
            if (on) _trail.localScale = new Vector3(1f, 1f, amount * 0.9f * Height);
        }

        /// <summary>Affiche ou masque tout le mannequin (les Renderers seulement).</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            for (int i = 0; i < _renderers.Count; i++) _renderers[i].enabled = visible;
            if (visible && _trailAmount <= 0.02f) _trailRenderer.enabled = false;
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
            var handCenter = new Vector3(0f, -0.03f * H, 0f);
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

        void Build(MannequinLook look, Material baseMaterial)
        {
            Look = look;
            Height = look.Height;
            CreateMaterials(look, baseMaterial);

            float H = Height;
            float bw = look.Build;                       // largeur
            float bd = Mathf.Lerp(1f, look.Build, 0.7f);  // profondeur
            float th = Mathf.Lerp(1f, look.Build, 0.8f);  // épaisseur des membres
            float arm = look.ArmLength;
            const float Q = MannequinProportions.HipHalfWidth;

            _joints = new Transform[MannequinJoints.Count];
            _pelvisRest = new Vector3(0f, MannequinProportions.HipHeight * H, 0f);

            // --- Pivots ---------------------------------------------------
            var pelvis = MakePivot(MannequinJoint.Pelvis, transform, _pelvisRest);
            var torso = MakePivot(MannequinJoint.Torso, pelvis, new Vector3(0f, MannequinProportions.PelvisToWaist * H, 0f));
            var neck = MakePivot(MannequinJoint.Neck, torso, new Vector3(0f, MannequinProportions.TorsoLength * H, 0f));
            var head = MakePivot(MannequinJoint.Head, neck, new Vector3(0f, MannequinProportions.NeckLength * H, 0f));

            float shoulderX = MannequinProportions.ShoulderHalfWidth * H * bw;
            float shoulderY = (MannequinProportions.TorsoLength - MannequinProportions.ShoulderDrop) * H;
            float uaLen = MannequinProportions.UpperArm * H * arm;
            float faLen = MannequinProportions.Forearm * H * arm;
            float hipX = Q * H * Mathf.Lerp(1f, bw, 0.5f);
            float thLen = MannequinProportions.Thigh * H;
            float shLen = MannequinProportions.Shin * H;

            var shoulderL = MakePivot(MannequinJoint.ShoulderL, torso, new Vector3(-shoulderX, shoulderY, 0f));
            var elbowL = MakePivot(MannequinJoint.ElbowL, shoulderL, new Vector3(0f, -uaLen, 0f));
            var wristL = MakePivot(MannequinJoint.WristL, elbowL, new Vector3(0f, -faLen, 0f));
            var shoulderR = MakePivot(MannequinJoint.ShoulderR, torso, new Vector3(shoulderX, shoulderY, 0f));
            var elbowR = MakePivot(MannequinJoint.ElbowR, shoulderR, new Vector3(0f, -uaLen, 0f));
            var wristR = MakePivot(MannequinJoint.WristR, elbowR, new Vector3(0f, -faLen, 0f));

            var hipL = MakePivot(MannequinJoint.HipL, pelvis, new Vector3(-hipX, 0f, 0f));
            var kneeL = MakePivot(MannequinJoint.KneeL, hipL, new Vector3(0f, -thLen, 0f));
            var ankleL = MakePivot(MannequinJoint.AnkleL, kneeL, new Vector3(0f, -shLen, 0f));
            var hipR = MakePivot(MannequinJoint.HipR, pelvis, new Vector3(hipX, 0f, 0f));
            var kneeR = MakePivot(MannequinJoint.KneeR, hipR, new Vector3(0f, -thLen, 0f));
            var ankleR = MakePivot(MannequinJoint.AnkleR, kneeR, new Vector3(0f, -shLen, 0f));

            // --- Bassin ----------------------------------------------------
            var mb = new MannequinMeshBuilder(SlotCount);
            mb.AddEllipsoid(new Vector3(0f, 0.004f * H, 0f), new Vector3(0.1f * H * bw, 0.058f * H, 0.07f * H * bd), Quaternion.identity, S(MannequinSlot.Pants), 12, 6);
            if (look.Has(MannequinAccessory.TripleBlades)) AddTripleBlades(mb, H, bw, bd);
            Attach(pelvis, mb, "Pelvis");

            // --- Torse (+ cou, col, cape, dos) -----------------------------
            mb = new MannequinMeshBuilder(SlotCount);
            mb.AddEllipsoid(new Vector3(0f, 0.07f * H, 0f), new Vector3(0.09f * H * bw, 0.085f * H, 0.065f * H * bd), Quaternion.identity, S(MannequinSlot.Outfit), 12, 6);
            mb.AddEllipsoid(new Vector3(0f, 0.17f * H, 0.005f * H), new Vector3(0.115f * H * bw, 0.1f * H, 0.078f * H * bd), Quaternion.identity, S(MannequinSlot.Outfit), 12, 6);
            mb.AddCapsule(new Vector3(0f, (MannequinProportions.TorsoLength + 0.012f) * H, 0f), 0.026f * H, 0.026f * H, 0.07f * H, Quaternion.identity, S(MannequinSlot.Skin), 8, 2);
            AddTorsoExtras(mb, look, H, bw, bd);
            Attach(torso, mb, "Torso");

            // --- Tête (visage, cheveux, bandeau, chapeau) ------------------
            mb = new MannequinMeshBuilder(SlotCount);
            AddHead(mb, look, H, bw);
            Attach(head, mb, "Head");

            // --- Bras ------------------------------------------------------
            MannequinSlot upperSlot = look.Sleeves == SleeveStyle.None ? MannequinSlot.Skin : MannequinSlot.Outfit;
            MannequinSlot foreSlot = look.Sleeves == SleeveStyle.Long ? MannequinSlot.Outfit : MannequinSlot.Skin;
            MannequinSlot handSlot = look.Has(MannequinAccessory.Gloves) ? MannequinSlot.Accent : MannequinSlot.Skin;
            foreach (bool right in new[] { false, true })
            {
                Transform sh = right ? shoulderR : shoulderL, el = right ? elbowR : elbowL, wr = right ? wristR : wristL;
                string sfx = right ? "R" : "L";
                mb = new MannequinMeshBuilder(SlotCount);
                mb.AddCapsule(new Vector3(0f, -uaLen * 0.5f, 0f), 0.036f * H * th, 0.036f * H * th, uaLen * 1.08f, Quaternion.identity, S(upperSlot), 10, 3);
                Attach(sh, mb, "UpperArm" + sfx);

                mb = new MannequinMeshBuilder(SlotCount);
                mb.AddCapsule(new Vector3(0f, -faLen * 0.5f, 0f), 0.03f * H * th, 0.03f * H * th, faLen * 1.08f, Quaternion.identity, S(foreSlot), 10, 3);
                Attach(el, mb, "Forearm" + sfx);

                mb = new MannequinMeshBuilder(SlotCount);
                var handCenter = new Vector3(0f, -0.03f * H, 0f);
                mb.AddEllipsoid(handCenter, new Vector3(0.033f * H * th, 0.04f * H, 0.035f * H * th), Quaternion.identity, S(handSlot), 10, 5);
                if (right && look.Has(MannequinAccessory.BladeHand)) AddHandBlade(mb, H, handCenter);
                Attach(wr, mb, "Hand" + sfx);
            }

            // --- Jambes ----------------------------------------------------
            foreach (bool right in new[] { false, true })
            {
                Transform hp = right ? hipR : hipL, kn = right ? kneeR : kneeL, an = right ? ankleR : ankleL;
                string sfx = right ? "R" : "L";
                mb = new MannequinMeshBuilder(SlotCount);
                mb.AddCapsule(new Vector3(0f, -thLen * 0.5f, 0f), 0.056f * H * th, 0.056f * H * th, thLen * 1.1f, Quaternion.identity, S(MannequinSlot.Pants), 10, 3);
                Attach(hp, mb, "Thigh" + sfx);

                mb = new MannequinMeshBuilder(SlotCount);
                mb.AddCapsule(new Vector3(0f, -shLen * 0.5f, 0f), 0.041f * H * th, 0.041f * H * th, shLen * 1.1f, Quaternion.identity, S(MannequinSlot.Pants), 10, 3);
                Attach(kn, mb, "Shin" + sfx);

                mb = new MannequinMeshBuilder(SlotCount);
                mb.AddEllipsoid(new Vector3(0f, -0.01f * H, 0.03f * H), new Vector3(0.037f * H * th, 0.025f * H, 0.075f * H), Quaternion.identity, S(MannequinSlot.Shoes), 10, 5);
                Attach(an, mb, "Foot" + sfx);
            }

            BuildTrail(look, H);
            ApplyPose(new Pose("rest"));
            if (_renderers.Count > MaxRenderers)
                Debug.LogWarning($"[Mannequin] {name} : {_renderers.Count} Renderers (budget {MaxRenderers}).");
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
            var mf = pivot.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = pivot.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _renderers.Add(mr);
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

            for (int s = 0; s < SlotCount; s++)
            {
                _materials[s] = Colored(baseMaterial, _slotColors[s]);
                _materials[s].name = "Mannequin_" + (MannequinSlot)s;
            }

            if (look.AccentGlow > look.Glow)
                SetEmission(S(MannequinSlot.Accent), look.Accent * look.AccentGlow);

            if (look.Glow > 0f)
            {
                SetEmission(S(MannequinSlot.Accent), look.Accent * look.Glow);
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

        // ------------------------------------------------------------------
        // Pièces : tête, torse, accessoires
        // ------------------------------------------------------------------

        void AddHead(MannequinMeshBuilder mb, MannequinLook look, float H, float bw)
        {
            float R = MannequinProportions.HeadRadius * H;
            int skin = S(MannequinSlot.Skin), hair = S(MannequinSlot.Hair);
            float hw = Mathf.Lerp(1f, bw, 0.4f);
            mb.AddEllipsoid(new Vector3(0f, R, 0f), new Vector3(0.92f * R * hw, 1.08f * R, R), Quaternion.identity, skin, 14, 8);

            // Yeux : deux fentes qui indiquent aussi l'orientation du visage.
            int eyes = S(MannequinSlot.Eyes);
            for (int side = -1; side <= 1; side += 2)
            {
                var rot = Quaternion.Euler(0f, side * 14f, -side * 8f);
                mb.AddBox(new Vector3(side * 0.4f * R * hw, 1.1f * R, 0.9f * R), new Vector3(0.28f * R, 0.15f * R, 0.14f * R), rot, eyes);
            }

            Quaternion tilt = Quaternion.identity;
            float hs = look.HairScale;
            switch (look.Hair)
            {
                case HairStyle.Block:
                    mb.AddEllipsoid(new Vector3(0f, 1.28f * R, -0.22f * R), new Vector3(1.05f * R * hw, 0.95f * R, 1.08f * R), tilt, hair, 12, 6);
                    break;
                case HairStyle.Spiky:
                {
                    Vector3 capC = new Vector3(0f, 1.25f * R, -0.2f * R);
                    mb.AddEllipsoid(capC, new Vector3(1.04f * R * hw, 0.95f * R, 1.06f * R), tilt, hair, 12, 5);
                    for (int i = 0; i < SpikeDirs.Length; i++)
                    {
                        Vector3 d = SpikeDirs[i].normalized;
                        float len = SpikeLens[i] * 1.1f * R * hs;
                        Vector3 baseP = capC + Vector3.Scale(d, new Vector3(0.9f * R * hw, 0.85f * R, 0.95f * R));
                        mb.AddCone(baseP, 0.4f * R, len, Quaternion.FromToRotation(Vector3.up, d), hair, 5);
                    }
                    break;
                }
                case HairStyle.Long:
                    mb.AddEllipsoid(new Vector3(0f, 1.28f * R, -0.22f * R), new Vector3(1.06f * R * hw, 0.96f * R, 1.1f * R), tilt, hair, 12, 6);
                    mb.AddCapsule(new Vector3(0f, 1.7f * R - 1.3f * R * hs, -0.9f * R), 0.95f * R * hw, 0.34f * R, 2.6f * R * hs, tilt, hair, 10, 3);
                    mb.AddCapsule(new Vector3(-1.0f * R * hw, 0.7f * R, -0.2f * R), 0.18f * R, 0.3f * R, 1.5f * R, tilt, hair, 8, 2);
                    mb.AddCapsule(new Vector3(1.0f * R * hw, 0.7f * R, -0.2f * R), 0.18f * R, 0.3f * R, 1.5f * R, tilt, hair, 8, 2);
                    break;
            }

            if (look.Has(MannequinAccessory.Headband))
            {
                int acc = S(MannequinSlot.Accent), metal = S(MannequinSlot.Metal);
                mb.AddTorus(new Vector3(0f, 1.5f * R, -0.2f * R), 1f, 0.11f * R, 1.04f * R * hw, 1.06f * R, 1.2f, tilt, acc, 14, 5);
                mb.AddBox(new Vector3(0f, 1.52f * R, 0.88f * R), new Vector3(0.62f * R, 0.34f * R, 0.12f * R), tilt, metal);
                mb.AddBox(new Vector3(0.22f * R, 1.3f * R, -1.35f * R), new Vector3(0.16f * R, 0.7f * R, 0.04f * R), Quaternion.Euler(0f, 0f, -12f), acc);
                mb.AddBox(new Vector3(-0.22f * R, 1.2f * R, -1.35f * R), new Vector3(0.16f * R, 0.6f * R, 0.04f * R), Quaternion.Euler(0f, 0f, 14f), acc);
            }

            if (look.Has(MannequinAccessory.StrawHat))
            {
                int straw = S(MannequinSlot.Accent2), band = S(MannequinSlot.Accent);
                var hatTilt = Quaternion.Euler(-8f, 0f, 0f);
                mb.AddCylinder(new Vector3(0f, 1.78f * R, -0.1f * R), 2.0f * R, 2.0f * R, 0.14f * R, hatTilt, straw, 16);
                mb.AddEllipsoid(new Vector3(0f, 1.82f * R, -0.1f * R), new Vector3(1.12f * R, 0.85f * R, 1.12f * R), hatTilt, straw, 14, 5);
                mb.AddTorus(new Vector3(0f, 1.88f * R, -0.1f * R), 1f, 0.12f * R, 1.14f * R, 1.14f * R, 1.3f, hatTilt, band, 16, 5);
            }
        }

        static readonly Vector3[] SpikeDirs =
        {
            new Vector3(0f, 1f, 0.2f),
            new Vector3(0.55f, 0.85f, 0f),
            new Vector3(-0.55f, 0.85f, 0f),
            new Vector3(0.95f, 0.4f, -0.1f),
            new Vector3(-0.95f, 0.4f, -0.1f),
            new Vector3(0.3f, 0.8f, -0.7f),
            new Vector3(-0.3f, 0.8f, -0.7f),
            new Vector3(0f, 0.5f, -1f),
        };
        static readonly float[] SpikeLens = { 1.15f, 1.0f, 1.0f, 0.85f, 0.85f, 1.05f, 1.05f, 1.0f };

        void AddTorsoExtras(MannequinMeshBuilder mb, MannequinLook look, float H, float bw, float bd)
        {
            int acc = S(MannequinSlot.Accent), dark = S(MannequinSlot.Dark), metal = S(MannequinSlot.Metal), skin = S(MannequinSlot.Skin);
            float top = MannequinProportions.TorsoLength * H;

            if (look.Has(MannequinAccessory.Trim))
            {
                mb.AddTorus(new Vector3(0f, top - 0.012f * H, 0f), 1f, 0.011f * H, 0.062f * H * bw, 0.052f * H * bd, 1.5f, Quaternion.identity, acc, 14, 5);
                mb.AddTorus(new Vector3(0f, 0.004f * H, 0f), 1f, 0.013f * H, 0.092f * H * bw, 0.068f * H * bd, 1.6f, Quaternion.identity, acc, 14, 5);
                mb.AddTorus(new Vector3(0f, 0.12f * H, 0f), 1f, 0.007f * H, 0.103f * H * bw, 0.077f * H * bd, 1.2f, Quaternion.identity, acc, 14, 4);
            }

            if (look.Has(MannequinAccessory.OpenVest))
                mb.AddEllipsoid(new Vector3(0f, 0.15f * H, 0.07f * H * bd), new Vector3(0.04f * H * bw, 0.11f * H, 0.014f * H), Quaternion.identity, skin, 8, 4);

            if (look.Has(MannequinAccessory.Scarf))
            {
                mb.AddTorus(new Vector3(0f, top - 0.004f * H, 0f), 1f, 0.02f * H, 0.066f * H * bw, 0.058f * H * bd, 1.1f, Quaternion.identity, acc, 14, 5);
                mb.AddBox(new Vector3(0.02f * H, top - 0.1f * H, -0.075f * H * bd), new Vector3(0.05f * H, 0.19f * H, 0.014f * H), Quaternion.Euler(8f, 0f, -4f), acc);
                mb.AddBox(new Vector3(-0.03f * H, top - 0.075f * H, -0.083f * H * bd), new Vector3(0.045f * H, 0.13f * H, 0.014f * H), Quaternion.Euler(14f, 0f, 6f), acc);
            }

            if (look.Has(MannequinAccessory.ShortCape))
                mb.AddBox(new Vector3(0f, 0.12f * H, -0.095f * H * bd), new Vector3(0.22f * H * bw, 0.24f * H, 0.012f * H), Quaternion.Euler(-6f, 0f, 0f), acc);

            if (look.Has(MannequinAccessory.BladeBack))
            {
                var rot = Quaternion.Euler(0f, 0f, -32f);
                Vector3 c = new Vector3(0f, 0.15f * H, -0.1f * H * bd);
                mb.AddBox(c, new Vector3(0.034f * H, 0.38f * H, 0.01f * H), rot, metal);
                mb.AddBox(c + rot * new Vector3(0f, 0.22f * H, 0f), new Vector3(0.03f * H, 0.085f * H, 0.016f * H), rot, dark);
                mb.AddBox(c + rot * new Vector3(0f, 0.175f * H, 0f), new Vector3(0.075f * H, 0.012f * H, 0.024f * H), rot, acc);
                mb.AddBox(new Vector3(0f, 0.17f * H, 0.083f * H * bd), new Vector3(0.016f * H, 0.38f * H, 0.01f * H), Quaternion.Euler(0f, 0f, 32f), dark);
            }

            if (look.Has(MannequinAccessory.GourdBack))
            {
                int sand = S(MannequinSlot.Accent2);
                mb.AddEllipsoid(new Vector3(0f, 0.09f * H, -0.115f * H * bd), new Vector3(0.068f * H, 0.09f * H, 0.062f * H), Quaternion.identity, sand, 10, 5);
                mb.AddEllipsoid(new Vector3(0f, 0.2f * H, -0.105f * H * bd), new Vector3(0.04f * H, 0.045f * H, 0.038f * H), Quaternion.identity, sand, 10, 4);
                mb.AddTorus(new Vector3(0f, 0.17f * H, -0.108f * H * bd), 1f, 0.01f * H, 0.036f * H, 0.034f * H, 1f, Quaternion.identity, dark, 10, 4);
                mb.AddBox(new Vector3(0f, 0.16f * H, 0.083f * H * bd), new Vector3(0.016f * H, 0.36f * H, 0.01f * H), Quaternion.Euler(0f, 0f, -34f), dark);
            }
        }

        void AddTripleBlades(MannequinMeshBuilder mb, float H, float bw, float bd)
        {
            int metal = S(MannequinSlot.Metal), dark = S(MannequinSlot.Dark), acc = S(MannequinSlot.Accent);
            // Sash à la couleur d'accent + trois fourreaux inclinés vers l'arrière, côté gauche.
            mb.AddTorus(new Vector3(0f, 0.045f * H, 0f), 1f, 0.016f * H, 0.1f * H * bw, 0.073f * H * bd, 1.4f, Quaternion.identity, acc, 14, 5);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.03f * H + i * 0.022f * H;
                var rot = Quaternion.Euler(70f, 0f, 0f);
                Vector3 c = new Vector3(-0.115f * H * bw, y, -0.02f * H);
                mb.AddBox(c, new Vector3(0.016f * H, 0.3f * H, 0.016f * H), Quaternion.Euler(80f, 0f, 0f), dark);
                mb.AddBox(c + new Vector3(0f, 0.01f * H, 0.15f * H), new Vector3(0.026f * H, 0.012f * H, 0.03f * H), rot, metal);
                mb.AddBox(c + new Vector3(0f, 0f, 0.115f * H), new Vector3(0.02f * H, 0.02f * H, 0.07f * H), Quaternion.identity, acc);
            }
        }

        void AddHandBlade(MannequinMeshBuilder mb, float H, Vector3 handCenter)
        {
            Vector3 d = new Vector3(0f, -0.9f, 0.45f).normalized;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, d);
            int metal = S(MannequinSlot.Metal), dark = S(MannequinSlot.Dark), acc = S(MannequinSlot.Accent);
            mb.AddBox(handCenter + d * (0.33f * H), new Vector3(0.026f * H, 0.56f * H, 0.008f * H), rot, metal);
            mb.AddBox(handCenter + d * (0.045f * H), new Vector3(0.07f * H, 0.012f * H, 0.024f * H), rot, acc);
            mb.AddBox(handCenter - d * (0.005f * H), new Vector3(0.022f * H, 0.1f * H, 0.022f * H), rot, dark);
        }

        void BuildTrail(MannequinLook look, float H)
        {
            var go = new GameObject("DashTrail");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.55f * H, -0.12f * H);
            _trail = go.transform;
            var mb = new MannequinMeshBuilder(1);
            // Cône couché dont la pointe part vers l'arrière (-Z) ; longueur 1 mise à l'échelle par SetTrail.
            mb.AddCone(Vector3.zero, 0.2f * H, 1f, Quaternion.Euler(-90f, 0f, 0f), 0, 6);
            Mesh mesh = mb.ToMesh(name + "_Trail", _usedSlots);
            _meshes.Add(mesh);
            var mat = Colored(_materials[0], look.Trail);
            mat.name = "Mannequin_Trail";
            _trailMaterial = mat;
            SetEmission(mat, look.Trail * 0.8f);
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
