using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>Courbes d'adoucissement pour interpoler entre deux poses clés.</summary>
    public enum Ease
    {
        Linear,
        In,
        Out,
        InOut,
        /// <summary>Départ très rapide puis freinage (frappes).</summary>
        Snap,
        /// <summary>Arrivée qui dépasse la clé d'environ 8 % puis y revient (suivi / overshoot des frappes).</summary>
        BackOut,
    }

    public static class Easing
    {
        public static float Apply(Ease ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case Ease.In: return t * t;
                case Ease.Out: return 1f - (1f - t) * (1f - t);
                case Ease.InOut: return t * t * (3f - 2f * t);
                case Ease.Snap: { float u = 1f - t; return 1f - u * u * u; }
                case Ease.BackOut: { const float C1 = 1.5f, C3 = C1 + 1f; float u = t - 1f; return 1f + C3 * u * u * u + C1 * u * u; }
                default: return t;
            }
        }
    }

    /// <summary>
    /// Une pose du mannequin : une rotation locale par articulation (tableau, pas d'allocation à l'usage) et un décalage
    /// du bassin exprimé en fraction de la taille du personnage (indépendant de la taille du rig).
    /// Les méthodes de construction (<see cref="Arm"/>, <see cref="Leg"/>, <see cref="Joint"/>...) servent à écrire les poses
    /// en degrés ; elles sont utilisées au démarrage, jamais pendant le jeu.
    /// </summary>
    public sealed class Pose
    {
        public string Name;
        public readonly Quaternion[] Rot = new Quaternion[MannequinJoints.Count];
        /// <summary>Décalage du bassin en fraction de la taille (x droite, y haut, z avant).</summary>
        public Vector3 PelvisOffset;

        public Pose(string name = "Pose")
        {
            Name = name;
            Reset();
        }

        public void Reset()
        {
            for (int i = 0; i < Rot.Length; i++) Rot[i] = Quaternion.identity;
            PelvisOffset = Vector3.zero;
        }

        public void CopyFrom(Pose other)
        {
            for (int i = 0; i < Rot.Length; i++) Rot[i] = other.Rot[i];
            PelvisOffset = other.PelvisOffset;
        }

        public Pose Clone(string name)
        {
            var p = new Pose(name);
            p.CopyFrom(this);
            return p;
        }

        /// <summary>Interpolation sphérique articulation par articulation. <paramref name="result"/> peut être a ou b.</summary>
        public static void Blend(Pose a, Pose b, float t, Pose result)
        {
            for (int i = 0; i < a.Rot.Length; i++) result.Rot[i] = Quaternion.Slerp(a.Rot[i], b.Rot[i], t);
            result.PelvisOffset = Vector3.Lerp(a.PelvisOffset, b.PelvisOffset, t);
        }

        /// <summary>Comme <see cref="Blend"/>, mais <paramref name="t"/> peut sortir de 0–1 (extrapolation : overshoot).</summary>
        public static void BlendUnclamped(Pose a, Pose b, float t, Pose result)
        {
            for (int i = 0; i < a.Rot.Length; i++) result.Rot[i] = Quaternion.SlerpUnclamped(a.Rot[i], b.Rot[i], t);
            result.PelvisOffset = Vector3.LerpUnclamped(a.PelvisOffset, b.PelvisOffset, t);
        }

        // ------------------------------------------------------------------
        // Cinématique des jambes (fractions de la taille, repère du rig : pieds au sol en y = 0)
        // ------------------------------------------------------------------

        /// <summary>Position de la hanche (décalage du bassin compris).</summary>
        public Vector3 HipPosition(bool right)
        {
            return new Vector3(0f, MannequinProportions.HipHeight, 0f) + PelvisOffset
                   + Rot[(int)MannequinJoint.Pelvis] * new Vector3((right ? 1f : -1f) * MannequinProportions.HipHalfWidth, 0f, 0f);
        }

        /// <summary>Position du genou.</summary>
        public Vector3 KneePosition(bool right)
        {
            int hip = right ? (int)MannequinJoint.HipR : (int)MannequinJoint.HipL;
            Quaternion qHp = Rot[(int)MannequinJoint.Pelvis] * Rot[hip];
            return HipPosition(right) + qHp * new Vector3(0f, -MannequinProportions.Thigh, 0f);
        }

        /// <summary>Position de la cheville.</summary>
        public Vector3 AnklePosition(bool right)
        {
            int hip = right ? (int)MannequinJoint.HipR : (int)MannequinJoint.HipL;
            Quaternion qHp = Rot[(int)MannequinJoint.Pelvis] * Rot[hip];
            Quaternion qK = qHp * Rot[hip + 1];
            return HipPosition(right) + qHp * new Vector3(0f, -MannequinProportions.Thigh, 0f) + qK * new Vector3(0f, -MannequinProportions.Shin, 0f);
        }

        /// <summary>Orientation du pied dans le repère du rig.</summary>
        public Quaternion FootRotation(bool right)
        {
            int hip = right ? (int)MannequinJoint.HipR : (int)MannequinJoint.HipL;
            return Rot[(int)MannequinJoint.Pelvis] * Rot[hip] * Rot[hip + 1] * Rot[hip + 2];
        }

        /// <summary>
        /// IK à deux os : oriente hanche, genou et cheville pour que la cheville atteigne <paramref name="ankleTarget"/> (hors de portée :
        /// jambe tendue vers la cible) avec le pied orienté selon <paramref name="footRotation"/>. Le genou plie du côté de
        /// <paramref name="kneeHint"/> (direction dans le repère du rig, typiquement l'avant du pied). Aucune allocation.
        /// </summary>
        public void SolveLeg(bool right, Vector3 ankleTarget, Quaternion footRotation, Vector3 kneeHint)
        {
            int hip = right ? (int)MannequinJoint.HipR : (int)MannequinJoint.HipL;
            const float A = MannequinProportions.Thigh, B = MannequinProportions.Shin;
            Vector3 hp = HipPosition(right);
            Vector3 dv = ankleTarget - hp;
            float len = dv.magnitude;
            Vector3 dn = len > 1e-5f ? dv / len : Vector3.down;
            len = Mathf.Clamp(len, Mathf.Abs(A - B) + 1e-3f, A + B - 1e-4f);
            float cosA = Mathf.Clamp((A * A + len * len - B * B) / (2f * A * len), -1f, 1f);
            float alpha = Mathf.Acos(cosA);
            float cosK = Mathf.Clamp((len * len - A * A - B * B) / (2f * A * B), -1f, 1f);
            float knee = Mathf.Acos(cosK) * Mathf.Rad2Deg;

            Vector3 n = kneeHint - Vector3.Dot(kneeHint, dn) * dn;
            if (n.sqrMagnitude < 1e-8f)
            {
                n = Vector3.forward - Vector3.Dot(Vector3.forward, dn) * dn;
                if (n.sqrMagnitude < 1e-8f) n = Vector3.up;
            }
            n.Normalize();
            Vector3 thigh = dn * Mathf.Cos(alpha) + n * Mathf.Sin(alpha);
            Vector3 front = n - Vector3.Dot(n, thigh) * thigh;   // côté du genou, perpendiculaire à la cuisse
            Quaternion thighRot = Quaternion.LookRotation(front.normalized, -thigh);
            Quaternion kneeRot = Quaternion.Euler(knee, 0f, 0f);
            Rot[hip] = Quaternion.Inverse(Rot[(int)MannequinJoint.Pelvis]) * thighRot;
            Rot[hip + 1] = kneeRot;
            Rot[hip + 2] = Quaternion.Inverse(thighRot * kneeRot) * footRotation;
        }

        /// <summary>
        /// Plante les deux pieds : chevilles sur les cibles (x, z en fraction de la taille ; y imposé à la hauteur de cheville), pieds à
        /// plat tournés de <paramref name="leftYaw"/> / <paramref name="rightYaw"/> degrés (+ = vers la droite), genoux vers l'avant du pied
        /// et un peu vers l'extérieur. À appeler après avoir réglé le bassin (rotation + <see cref="PelvisOffset"/>).
        /// </summary>
        public Pose PlantFeet(float lx, float lz, float leftYaw, float rx, float rz, float rightYaw)
        {
            for (int side = 0; side < 2; side++)
            {
                bool right = side == 1;
                float yaw = right ? rightYaw : leftYaw;
                Quaternion foot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 target = new Vector3(right ? rx : lx, MannequinProportions.Ankle, right ? rz : lz);
                Vector3 hint = foot * new Vector3(right ? 0.25f : -0.25f, 0f, 1f);
                SolveLeg(right, target, foot, hint);
            }
            return this;
        }

        // ------------------------------------------------------------------
        // Écriture des poses (degrés)
        // ------------------------------------------------------------------

        /// <summary>Rotation Euler directe : pitch = basculer vers l'avant (+), yaw = tourner vers la droite (+), roll = pencher vers la gauche (+).</summary>
        public Pose Joint(MannequinJoint j, float pitch, float yaw = 0f, float roll = 0f)
        {
            Rot[(int)j] = Quaternion.Euler(pitch, yaw, roll);
            return this;
        }

        public Pose Move(float x, float y, float z)
        {
            PelvisOffset = new Vector3(x, y, z);
            return this;
        }

        public Pose AddMove(float x, float y, float z)
        {
            PelvisOffset += new Vector3(x, y, z);
            return this;
        }

        /// <summary>
        /// Épaule + coude + poignet. <paramref name="up"/> : élévation depuis le long du corps (0 pendu, 90 horizontal, 180 vers le haut).
        /// <paramref name="az"/> : azimut (0 devant, +90 vers l'extérieur de son côté, -90 en travers du corps, 180 derrière).
        /// <paramref name="twist"/> : torsion autour de l'axe du bras (oriente le plan de flexion du coude).
        /// <paramref name="elbow"/> : flexion du coude en degrés (0 tendu). <paramref name="wrist"/> : flexion du poignet.
        /// </summary>
        public Pose Arm(bool right, float up, float az, float twist, float elbow, float wrist = 0f)
        {
            float s = right ? 1f : -1f;
            Rot[(int)(right ? MannequinJoint.ShoulderR : MannequinJoint.ShoulderL)] = LimbRotation(s, up, az, twist);
            Rot[(int)(right ? MannequinJoint.ElbowR : MannequinJoint.ElbowL)] = Quaternion.Euler(-elbow, 0f, 0f);
            Rot[(int)(right ? MannequinJoint.WristR : MannequinJoint.WristL)] = Quaternion.Euler(-wrist, 0f, 0f);
            return this;
        }

        /// <summary>
        /// Hanche + genou + cheville. <paramref name="fwd"/> : cuisse vers l'avant (+) ou l'arrière (-). <paramref name="side"/> : écart vers l'extérieur.
        /// <paramref name="knee"/> : flexion du genou (tibia vers l'arrière). La cheville compense pour garder le pied à plat (+ <paramref name="ankleExtra"/>).
        /// </summary>
        public Pose Leg(bool right, float fwd, float side, float knee, float ankleExtra = 0f)
        {
            float s = right ? 1f : -1f;
            Rot[(int)(right ? MannequinJoint.HipR : MannequinJoint.HipL)] = Quaternion.Euler(0f, 0f, s * side) * Quaternion.Euler(-fwd, 0f, 0f);
            Rot[(int)(right ? MannequinJoint.KneeR : MannequinJoint.KneeL)] = Quaternion.Euler(knee, 0f, 0f);
            Rot[(int)(right ? MannequinJoint.AnkleR : MannequinJoint.AnkleL)] = Quaternion.Euler(fwd - knee + ankleExtra, 0f, 0f);
            return this;
        }

        /// <summary>
        /// Jambe orientée en coordonnées sphériques (comme <see cref="Arm"/>) : <paramref name="up"/> élévation depuis la verticale,
        /// <paramref name="az"/> azimut (0 devant, +90 vers l'extérieur, 180 derrière). Pour les coups de pied.
        /// </summary>
        public Pose LegAz(bool right, float up, float az, float knee, float ankleExtra = 0f)
        {
            float s = right ? 1f : -1f;
            Rot[(int)(right ? MannequinJoint.HipR : MannequinJoint.HipL)] = LimbRotation(s, up, az, 0f);
            Rot[(int)(right ? MannequinJoint.KneeR : MannequinJoint.KneeL)] = Quaternion.Euler(knee, 0f, 0f);
            float fwdEquivalent = up * Mathf.Cos(az * Mathf.Deg2Rad);
            Rot[(int)(right ? MannequinJoint.AnkleR : MannequinJoint.AnkleL)] = Quaternion.Euler(fwdEquivalent - knee + ankleExtra, 0f, 0f);
            return this;
        }

        /// <summary>Rotation qui amène un membre pendu (-Y) sur la direction (élévation, azimut) puis le tord autour de son axe.</summary>
        public static Quaternion LimbRotation(float side, float up, float az, float twist)
        {
            up = Mathf.Clamp(up, 0f, 179f);
            float u = up * Mathf.Deg2Rad, a = az * Mathf.Deg2Rad;
            var dir = new Vector3(side * Mathf.Sin(u) * Mathf.Sin(a), -Mathf.Cos(u), Mathf.Sin(u) * Mathf.Cos(a));
            return Quaternion.FromToRotation(Vector3.down, dir) * Quaternion.AngleAxis(twist * side, Vector3.up);
        }

        /// <summary>
        /// Pose le corps sur le sol : cinématique directe de quelques sphères (bassin, buste, tête, coudes, mains, genoux, chevilles),
        /// puis décalage vertical du bassin pour que la plus basse touche y = 0. Marche pour les poses debout, accroupies et couchées.
        /// Avec <paramref name="plant"/>, un pied resté juste au-dessus du sol (écart &lt; 6 % de la taille) est ramené au sol en
        /// dépliant son genou, pour que les deux pieds d'une garde soient bien à plat. À appeler en dernier lors de l'écriture d'une pose.
        /// </summary>
        public Pose GroundFit(bool plant = true)
        {
            PelvisOffset.y = 0f;
            PelvisOffset.y = -LowestPoint();
            if (plant)
            {
                PlantFoot(false);
                PlantFoot(true);
            }
            return this;
        }

        // Rayons des sphères d'appui (fraction de la taille).
        const float RPelvis = 0.075f, RChest = 0.08f, RHead = 0.065f, RElbow = 0.035f, RHand = 0.035f, RKnee = 0.05f, RAnkle = 0.035f;

        float LowestPoint()
        {
            Quaternion q0 = Rot[(int)MannequinJoint.Pelvis];
            Vector3 p0 = new Vector3(0f, MannequinProportions.HipHeight, 0f);
            Quaternion qT = q0 * Rot[(int)MannequinJoint.Torso];
            Vector3 pT = p0 + q0 * new Vector3(0f, MannequinProportions.PelvisToWaist, 0f);
            float low = p0.y - RPelvis;
            low = Mathf.Min(low, (pT + qT * new Vector3(0f, 0.17f, 0f)).y - RChest);
            Quaternion qN = qT * Rot[(int)MannequinJoint.Neck];
            Vector3 pN = pT + qT * new Vector3(0f, MannequinProportions.TorsoLength, 0f);
            Quaternion qH = qN * Rot[(int)MannequinJoint.Head];
            Vector3 pH = pN + qN * new Vector3(0f, MannequinProportions.NeckLength, 0f);
            low = Mathf.Min(low, (pH + qH * new Vector3(0f, MannequinProportions.HeadRadius, 0f)).y - RHead);
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                int sh = side == 0 ? (int)MannequinJoint.ShoulderL : (int)MannequinJoint.ShoulderR;
                Quaternion qS = qT * Rot[sh];
                Vector3 pS = pT + qT * new Vector3(sx * MannequinProportions.ShoulderHalfWidth, MannequinProportions.TorsoLength - MannequinProportions.ShoulderDrop, 0f);
                Vector3 pE = pS + qS * new Vector3(0f, -MannequinProportions.UpperArm, 0f);
                Quaternion qE = qS * Rot[sh + 1];
                Vector3 pW = pE + qE * new Vector3(0f, -MannequinProportions.Forearm, 0f);
                Quaternion qW = qE * Rot[sh + 2];
                low = Mathf.Min(low, pE.y - RElbow);
                low = Mathf.Min(low, (pW + qW * new Vector3(0f, -0.03f, 0f)).y - RHand);
                low = Mathf.Min(low, AnkleHeight(side == 1) - RAnkle);
                int hip = side == 0 ? (int)MannequinJoint.HipL : (int)MannequinJoint.HipR;
                Quaternion qHp = q0 * Rot[hip];
                Vector3 pHp = p0 + q0 * new Vector3(sx * MannequinProportions.HipHalfWidth, 0f, 0f);
                low = Mathf.Min(low, (pHp + qHp * new Vector3(0f, -MannequinProportions.Thigh, 0f)).y - RKnee);
            }
            return low;
        }

        /// <summary>Hauteur de la cheville (monde, bassin décalé inclus).</summary>
        float AnkleHeight(bool right)
        {
            int hip = right ? (int)MannequinJoint.HipR : (int)MannequinJoint.HipL;
            Quaternion q0 = Rot[(int)MannequinJoint.Pelvis];
            Quaternion qHp = q0 * Rot[hip];
            Quaternion qK = qHp * Rot[hip + 1];
            Vector3 pHp = new Vector3(0f, MannequinProportions.HipHeight + PelvisOffset.y, 0f)
                + q0 * new Vector3((right ? 1f : -1f) * MannequinProportions.HipHalfWidth, 0f, 0f);
            Vector3 pK = pHp + qHp * new Vector3(0f, -MannequinProportions.Thigh, 0f);
            return (pK + qK * new Vector3(0f, -MannequinProportions.Shin, 0f)).y;
        }

        static float KneeAngle(Quaternion q) => 2f * Mathf.Atan2(q.x, q.w) * Mathf.Rad2Deg;

        void PlantFoot(bool right)
        {
            int hip = right ? (int)MannequinJoint.HipR : (int)MannequinJoint.HipL;
            int knee = hip + 1, ankle = hip + 2;
            float gap = AnkleHeight(right) - MannequinProportions.Ankle;
            if (gap < 0.004f || gap > 0.06f) return;
            float kOld = KneeAngle(Rot[knee]);
            float ankleOld = KneeAngle(Rot[ankle]);
            float lo = 0f, hi = kOld;
            Rot[knee] = Quaternion.Euler(0f, 0f, 0f);
            if (AnkleHeight(right) - MannequinProportions.Ankle > 0.001f) { Rot[knee] = Quaternion.Euler(kOld, 0f, 0f); return; }
            for (int i = 0; i < 14; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Rot[knee] = Quaternion.Euler(mid, 0f, 0f);
                if (AnkleHeight(right) - MannequinProportions.Ankle > 0f) hi = mid; else lo = mid;
            }
            float kNew = (lo + hi) * 0.5f;
            Rot[knee] = Quaternion.Euler(kNew, 0f, 0f);
            Rot[ankle] = Quaternion.Euler(ankleOld + (kOld - kNew), 0f, 0f);
        }
    }
}
