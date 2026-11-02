using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Pièces du mannequin posées sur un modèle Mixamo (hybride) : un <see cref="MannequinRig"/> partiel, sans corps ni membres,
    /// qui ne construit que trois pivots :
    /// - <c>KitHead</c> : crâne anime (peau), coiffure en mèches du look, accessoires de tête (bandeau, chapeau de paille,
    ///   barrettes, cristal, couronne) et visage plat à expressions — repère de la tête du mannequin (pivot au cou, Y en haut,
    ///   Z devant), rayon de tête imposé (mesuré sur le modèle) ;
    /// - <c>KitTorso</c> : tenue du buste sans coque (col, écharpe, cape courte, lame dans le dos, gourde) — repère de la taille ;
    /// - <c>KitPelvis</c> : tenue du bassin (ceinture, ceinture nouée, trois lames, pans de manteau, fourreau à la hanche pour
    ///   un perso qui tient sa lame en main) — repère du bassin.
    /// Les coques de buste (gilet ouvert, armure, veste) et les pièces de membres ne sont pas construites : le modèle porte ses
    /// propres vêtements. <see cref="MixamoRig"/> accroche ces pivots aux os humanoïdes (Head, UpperChest, Hips).
    /// Matériaux, flash, contour et expressions : ceux du mannequin (<see cref="SetFlash"/>, <see cref="SetOutlineScale"/>,
    /// <see cref="SetExpression"/>). Ne pas appeler les méthodes de pose ni <see cref="SetVisible"/> sur un kit.
    /// </summary>
    public sealed partial class MannequinRig
    {
        /// <summary>Mesures du modèle qui reçoit le kit : quelles pièces construire et à quelle échelle.</summary>
        public struct KitSpec
        {
            public bool Head, Torso, Pelvis;
            /// <summary>Rayon de tête (m) : crâne, cheveux, visage.</summary>
            public float HeadRadius;
            /// <summary>Taille équivalente du mannequin pour le buste (la longueur du torse tombe sur le cou du modèle) et largeur.</summary>
            public float TorsoHeight, TorsoBuild;
            /// <summary>Taille équivalente pour le bassin (hauteur des hanches du modèle) et largeur.</summary>
            public float PelvisHeight, PelvisBuild;
            /// <summary>Ajoute le liseré (col + ceinture) même si le look n'en a pas (modèles à une seule teinte).</summary>
            public bool ForceTrim;
            /// <summary>Émission imposée à l'accent (noir = celle du look).</summary>
            public Color AccentGlow;
        }

        public Transform KitHead => _joints != null ? _joints[(int)MannequinJoint.Head] : null;
        public Transform KitTorso => _joints != null ? _joints[(int)MannequinJoint.Torso] : null;
        public Transform KitPelvis => _joints != null ? _joints[(int)MannequinJoint.Pelvis] : null;

        /// <summary>Crée le kit sous <paramref name="parent"/> ; les pivots sont ensuite placés par l'appelant.</summary>
        public static MannequinRig CreateKit(Transform parent, MannequinLook look, Material baseMaterial, in KitSpec spec, string name = "MannequinKit")
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var rig = go.AddComponent<MannequinRig>();
            rig.BuildKit(look.Clone(), baseMaterial, in spec);
            return rig;
        }

        void BuildKit(MannequinLook look, Material baseMaterial, in KitSpec spec)
        {
            look.Accessories &= ~(MannequinAccessory.OpenVest | MannequinAccessory.Armor | MannequinAccessory.Jacket);
            if (spec.ForceTrim) look.Accessories |= MannequinAccessory.Trim;
            Look = look;
            Height = look.Height;
            CreateMaterials(look, baseMaterial);
            if (spec.AccentGlow.maxColorComponent > 0.001f)
            {
                int acc = S(MannequinSlot.Accent);
                SetEmission(acc, spec.AccentGlow);
                _baseEmission[acc] = spec.AccentGlow;
            }
            _joints = new Transform[MannequinJoints.Count];

            if (spec.Head)
            {
                Transform head = MakePivot(MannequinJoint.Head, transform, Vector3.zero);
                Dims d = KitDims(look, Height, look.Build);
                d.R = spec.HeadRadius;
                var mb = new MannequinMeshBuilder(SlotCount);
                BuildHead(mb, look, d);
                Attach(head, mb, "KitHead");
                BuildFace(head, look, d);
            }
            if (spec.Torso)
            {
                Transform torso = MakePivot(MannequinJoint.Torso, transform, Vector3.zero);
                var mb = new MannequinMeshBuilder(SlotCount);
                AddChestExtras(mb, look, KitDims(look, spec.TorsoHeight, spec.TorsoBuild));
                if (!mb.IsEmpty) Attach(torso, mb, "KitTorso");
            }
            if (spec.Pelvis)
            {
                Transform pelvis = MakePivot(MannequinJoint.Pelvis, transform, Vector3.zero);
                Dims d = KitDims(look, spec.PelvisHeight, spec.PelvisBuild);
                var mb = new MannequinMeshBuilder(SlotCount);
                AddPelvisExtras(mb, look, d);
                if (look.Has(MannequinAccessory.BladeHand)) AddHipScabbard(mb, d);
                if (!mb.IsEmpty) Attach(pelvis, mb, "KitPelvis");
            }
        }

        /// <summary>Mesures dérivées du look pour une taille et une carrure données (mêmes formules que <c>Build</c>).</summary>
        static Dims KitDims(MannequinLook look, float H, float build)
        {
            var d = new Dims();
            d.H = H;
            d.Bw = build;
            d.Bd = Mathf.Lerp(1f, build, 0.7f);
            d.Th = Mathf.Lerp(1f, build, 0.8f);
            d.Arm = look.ArmLength;
            d.Hw = Mathf.Lerp(1f, look.Build, 0.3f);
            d.R = MannequinProportions.HeadRadius * H;
            d.UaLen = MannequinProportions.UpperArm * H * d.Arm;
            d.FaLen = MannequinProportions.Forearm * H * d.Arm;
            d.ThLen = MannequinProportions.Thigh * H;
            d.ShLen = MannequinProportions.Shin * H;
            return d;
        }

        /// <summary>Fourreau à la hanche gauche, poignée vers l'avant (perso dont la lame est en main sur le mannequin).</summary>
        void AddHipScabbard(MannequinMeshBuilder mb, Dims d)
        {
            float H = d.H, bw = d.Bw;
            int metal = S(MannequinSlot.Metal), dark = S(MannequinSlot.Dark), acc = S(MannequinSlot.Accent);
            Vector3 c = new Vector3(-0.112f * H * bw, 0.02f * H, -0.03f * H);
            mb.AddBox(c, new Vector3(0.017f * H, 0.32f * H, 0.017f * H), Quaternion.Euler(76f, 0f, 0f), dark);
            mb.AddBox(c + new Vector3(0f, 0.012f * H, 0.16f * H), new Vector3(0.03f * H, 0.012f * H, 0.03f * H), Quaternion.Euler(70f, 0f, 0f), metal);
            mb.AddBox(c + new Vector3(0f, 0.004f * H, 0.125f * H), new Vector3(0.02f * H, 0.02f * H, 0.075f * H), Id, acc);
        }
    }
}
