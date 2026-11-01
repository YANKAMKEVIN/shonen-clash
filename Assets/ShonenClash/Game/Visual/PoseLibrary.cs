using System.Collections.Generic;
using ShonenClash.Core;
using UnityEngine;
using J = ShonenClash.Game.Visual.MannequinJoint;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Bibliothèque de poses et de clips, écrite en code (degrés) et construite une seule fois au premier accès.
    /// Les attaques sont normalisées : startup = 0 → 0.35, active = 0.35 → 0.55, recovery = 0.55 → 1
    /// (voir <see cref="MannequinActionMapper.AttackProgress"/>) ; le point de frappe tombe donc toujours dans la fenêtre active.
    /// Chaque frappe suit le même schéma : anticipation (armé, poids en arrière) → frappe (Snap) → dépassement (overshoot : hanches et
    /// épaule vont un peu plus loin) → retour sur la frappe → récupération. Les hanches pivotent avec le coup.
    /// Repère : le personnage regarde +Z, sa droite est +X ; pour viser droit devant malgré une rotation du buste de Ty degrés,
    /// le bras gauche prend un azimut +Ty et le bras droit -Ty.
    /// Pour ajouter une pose : écrire une fonction ici, l'enregistrer avec <see cref="Reg"/>, l'insérer dans un clip (voir README.md).
    /// </summary>
    public static class PoseLibrary
    {
        static readonly List<Pose> _poses = new List<Pose>(96);
        static readonly List<PoseClip> _clips = new List<PoseClip>(40);
        static readonly PoseClip[] _byAction;
        static readonly PoseClip[] _intros = new PoseClip[5];
        static readonly PoseClip[] _victories = new PoseClip[2];

        /// <summary>Poses clés nommées (hors échantillons de cycles de marche).</summary>
        public static IReadOnlyList<Pose> NamedPoses => _poses;
        public static IReadOnlyList<PoseClip> Clips => _clips;

        public static readonly Pose Rest;
        public static readonly Pose Stance;
        public static readonly PoseClip IdleLoop;
        public static readonly PoseClip WalkForward, WalkBack, StrafeLeft, StrafeRight, RunForward;

        /// <summary>Clip d'une action (null pour Idle/Walk/Run : gérés par le blend de locomotion de l'animateur).</summary>
        public static PoseClip ClipFor(MannequinAction action) => _byAction[(int)action];

        /// <summary>Pose d'intro d'un archétype (Rapide : garde basse mobile, Lourd : bras croisés, Zoneur : main tendue, Technique : sceau, Polyvalent : poing dans la paume).</summary>
        public static PoseClip IntroFor(Archetype archetype)
        {
            int i = (int)archetype;
            return i >= 0 && i < _intros.Length ? _intros[i] : _intros[0];
        }

        /// <summary>Victoire : variante 1 = poing levé, 2 = bras croisés.</summary>
        public static PoseClip VictoryFor(int variant) => _victories[variant == 2 ? 1 : 0];

        static Pose Reg(Pose p) { _poses.Add(p); return p; }
        static Pose Fin(Pose p) { p.GroundFit(); return Reg(p); }
        static PoseClip Clip(string name, float duration, bool loop, MannequinAction action = (MannequinAction)(-1), int keys = 9)
        {
            var c = new PoseClip(name, duration, loop, keys);
            _clips.Add(c);
            if ((int)action >= 0) _byAction[(int)action] = c;
            return c;
        }

        // ------------------------------------------------------------------
        // Blocs de construction
        // ------------------------------------------------------------------

        /// <summary>
        /// Garde de combat de base (pied gauche devant), pieds plantés par IK : bassin abaissé et déporté au-dessus du pied arrière
        /// (jambe d'appui), légèrement incliné ; pied arrière tourné vers l'extérieur. <paramref name="ty"/> : rotation totale du buste,
        /// compensée sur les bras et le regard.
        /// </summary>
        static Pose Fight(string name, float ty = 20f)
        {
            var p = new Pose(name);
            p.Joint(J.Pelvis, 0f, ty * 0.5f, 2.5f);
            p.Joint(J.Torso, 6f, ty * 0.5f, -3f);
            p.Joint(J.Neck, 2f, -ty * 0.5f, 0.5f);
            p.Joint(J.Head, 6f, -ty * 0.5f);
            p.Move(0.014f, -0.04f, -0.012f);
            p.PlantFeet(LX, LZ, LYaw, RX, RZ, RYaw);
            p.Arm(false, 55f, ty + 0f, 0f, 105f);
            p.Arm(true, 45f, -ty - 5f, 0f, 115f);
            return p;
        }

        /// <summary>Debout, pieds plantés (positions en fraction de la taille), bassin réglé à part : base des intros et des victoires.</summary>
        static Pose Stand(string name, float pelvisYaw, float drop, float lx, float lz, float lyaw, float rx, float rz, float ryaw, float shiftX = 0f)
        {
            var p = new Pose(name);
            p.Joint(J.Pelvis, 0f, pelvisYaw, 0f);
            p.Joint(J.Torso, 2f, 0f, 0f);
            p.Joint(J.Neck, 0f, -pelvisYaw * 0.5f, 0f);
            p.Joint(J.Head, 2f, -pelvisYaw * 0.5f, 0f);
            p.Move(shiftX, -drop, 0f);
            p.PlantFeet(lx, lz, lyaw, rx, rz, ryaw);
            p.Arm(false, 12f, 10f, 0f, 20f);
            p.Arm(true, 12f, 10f, 0f, 20f);
            return p;
        }

        // Pieds de la garde : avant gauche, arrière droit tourné vers l'extérieur (fractions de la taille, degrés).
        const float LX = -0.07f, LZ = 0.1f, LYaw = 12f, RX = 0.085f, RZ = -0.1f, RYaw = 38f;

        /// <summary>
        /// Pose aux deux pieds au sol : règle le bassin (décalage en fraction de la taille), replante les pieds par IK sur les cibles
        /// (par défaut ceux de la garde), puis enregistre. Le bassin peut avancer ou plonger sans que les pieds glissent.
        /// </summary>
        static Pose Planted(Pose p, float px, float py, float pz,
            float lx = LX, float lz = LZ, float lyaw = LYaw, float rx = RX, float rz = RZ, float ryaw = RYaw)
        {
            p.Move(px, py, pz);
            p.PlantFeet(lx, lz, lyaw, rx, rz, ryaw);
            return Reg(p);
        }

        /// <summary>Plante un seul pied (l'autre jambe reste en cinématique directe : coups de pied).</summary>
        static void PlantOne(Pose p, bool right, float x, float z, float yaw)
        {
            Quaternion foot = Quaternion.Euler(0f, yaw, 0f);
            p.SolveLeg(right, new Vector3(x, MannequinProportions.Ankle, z), foot, foot * new Vector3(right ? 0.25f : -0.25f, 0f, 1f));
        }

        /// <summary>Rotation du buste en un bloc, avec compensation des bras de garde et du regard.</summary>
        static Pose Twist(Pose p, float pelvisYaw, float torsoYaw, float torsoPitch)
        {
            float ty = pelvisYaw + torsoYaw;
            p.Joint(J.Pelvis, 0f, pelvisYaw);
            p.Joint(J.Torso, torsoPitch, torsoYaw);
            p.Joint(J.Neck, 2f, -ty * 0.5f);
            p.Joint(J.Head, 6f, -ty * 0.5f);
            return p;
        }

        /// <summary>
        /// Frappe avec dépassement : copie la pose de frappe en poussant les hanches, le buste et le regard un peu plus loin ;
        /// <paramref name="forward"/> = avancée du bassin (fraction de la taille) au sommet du dépassement.
        /// </summary>
        static Pose Over(Pose strike, string name, float extraYaw, float extraPitch, float forward)
        {
            var p = strike.Clone(name);
            p.Rot[(int)J.Pelvis] = Quaternion.Euler(0f, extraYaw * 0.5f, 0f) * p.Rot[(int)J.Pelvis];
            p.Rot[(int)J.Torso] = Quaternion.Euler(extraPitch, extraYaw * 0.5f, 0f) * p.Rot[(int)J.Torso];
            p.Rot[(int)J.Head] = Quaternion.Euler(-extraPitch * 0.6f, -extraYaw * 0.6f, 0f) * p.Rot[(int)J.Head];
            Fin(p);
            p.AddMove(0f, 0f, forward - p.PelvisOffset.z);
            return p;
        }

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        static PoseLibrary()
        {
            _byAction = new PoseClip[System.Enum.GetValues(typeof(MannequinAction)).Length];

            Rest = new Pose("Rest");
            Reg(Rest);
            Stance = Fin(Fight("Stance"));

            // ---------------- Idle (respiration en boucle ; jambes identiques : les pieds ne glissent pas) -----------------
            var idleB = Fight("IdleInhale").Joint(J.Torso, 3f, 10f, -3.5f).Joint(J.Head, 4f, -10f);
            idleB.Arm(false, 58f, 20f, 0f, 102f);
            idleB.Arm(true, 48f, -25f, 0f, 112f);
            Fin(idleB);
            IdleLoop = Clip("Idle", 1.8f, true, MannequinAction.Idle, 3)
                .Key(0f, Stance).Key(0.5f, idleB).Key(1f, Stance);

            // ---------------- Marche / strafe / course ---------------------
            WalkForward = BuildGait("WalkForward", 0f, 1f, false, 0.9f);
            WalkBack = BuildGait("WalkBack", 0f, -1f, false, 0.9f);
            StrafeLeft = BuildGait("StrafeLeft", -1f, 0f, false, 0.9f);
            StrafeRight = BuildGait("StrafeRight", 1f, 0f, false, 0.9f);
            RunForward = BuildGait("RunForward", 0f, 1f, true, 0.55f);
            _byAction[(int)MannequinAction.Walk] = WalkForward;
            _byAction[(int)MannequinAction.Run] = RunForward;

            BuildDashGuard();
            BuildLightAttacks();
            BuildHeavy();
            BuildReactions();
            BuildTechniques();
            BuildUltimate();
            BuildVictories();
            BuildIntrosAndTaunt();
        }

        static PoseClip BuildGait(string name, float dx, float dz, bool run, float duration)
        {
            // La course a de grands angles : plus d'échantillons, sinon l'interpolation entre deux clés enfonce le pied dans le sol.
            int samples = run ? 12 : 8;
            var clip = Clip(name, duration, true, (MannequinAction)(-1), samples + 1);
            for (int i = 0; i <= samples; i++)
            {
                float ph = (float)i / samples;
                clip.Key(ph, Gait(name + "_" + i, ph, dx, dz, run), Ease.Linear);
            }
            return clip;
        }

        static Pose Gait(string name, float ph, float dx, float dz, bool run)
        {
            float th = ph * Mathf.PI * 2f;
            float sn = Mathf.Sin(th), cs = Mathf.Cos(th);
            var p = Fight(name, run ? 8f : 20f);
            p.Move(0f, 0f, 0f);
            float legAmp = run ? 48f : 24f;
            float kneeBase = run ? 18f : 16f;
            float kneeAmp = run ? 80f : 36f;
            for (int leg = 0; leg < 2; leg++)
            {
                bool right = leg == 1;
                float a = (right ? sn : -sn) * legAmp;
                float cosLeg = right ? cs : -cs;
                float knee = kneeBase + kneeAmp * Mathf.Max(0f, cosLeg);
                float side = (right ? a * dx : -a * dx) + (run ? 3f : 6f);
                p.Leg(right, a * dz, side, knee);
            }
            if (run)
            {
                // Course penchée : buste incliné, tête relevée, bras qui balancent en opposition, rebond du bassin.
                Twist(p, -6f * sn, 6f * sn, 24f);
                p.Joint(J.Head, -8f, 0f);
                for (int arm = 0; arm < 2; arm++)
                {
                    bool right = arm == 1;
                    float sw = (right ? -sn : sn) * 52f;           // bras opposé à la jambe du même côté
                    float up = Mathf.Abs(sw) + 18f;
                    p.Arm(right, up, sw >= 0f ? 0f : 180f, 0f, 92f);
                }
            }
            else
            {
                float ty = 20f + 5f * sn;
                Twist(p, ty * 0.5f, ty * 0.5f, 6f);
                p.Arm(false, 55f, ty, 0f, 105f);
                p.Arm(true, 45f, -ty - 5f, 0f, 115f);
            }
            p.GroundFit(false);   // pas de pied « planté » : la jambe en l'air fait partie du cycle
            if (run) p.AddMove(0f, 0.016f * Mathf.Abs(sn), 0f);   // phase de vol quand les jambes sont écartées
            return Reg(p);
        }

        // ---------------- Dash, garde, garde brisée ------------------------

        static void BuildDashGuard()
        {
            // Dash : très penché, bras rejetés en arrière, tête relevée (la traînée part du dos).
            var lean = Fight("DashLean", 6f);
            lean.Move(0f, 0f, 0f);
            Twist(lean, 3f, 3f, 32f);
            lean.Joint(J.Head, -18f, -3f);
            lean.Leg(false, 40f, 4f, 52f);
            lean.Leg(true, -38f, 4f, 30f);
            lean.Arm(false, 46f, 165f, 0f, 20f);
            lean.Arm(true, 50f, 168f, 0f, 20f);
            Fin(lean).AddMove(0f, 0f, 0.03f);
            var leanIn = lean.Clone("DashCrouch");
            leanIn.Joint(J.Torso, 20f, 3f);
            leanIn.Leg(false, 30f, 4f, 60f);
            leanIn.Leg(true, -20f, 6f, 50f);
            Fin(leanIn);
            Clip("Dash", 0.25f, false, MannequinAction.Dash, 4)
                .Key(0f, Stance).Key(0.15f, leanIn, Ease.Out).Key(0.4f, lean, Ease.Snap).Key(1f, lean);

            // Garde : avant-bras levés devant le visage, coudes serrés, genoux fléchis, menton rentré.
            var guard = Fight("Guard", 10f);
            Twist(guard, 5f, 5f, 12f);
            guard.Joint(J.Head, 14f, -5f);
            guard.Arm(false, 88f, -6f, -15f, 80f, 40f);
            guard.Arm(true, 84f, -17f, -33f, 83f, 45f);
            Planted(guard, 0.01f, -0.058f, -0.01f, -0.075f, 0.1f, 10f, 0.09f, -0.11f, 36f);
            Clip("Guard", 0.14f, false, MannequinAction.Guard, 2)
                .Key(0f, Stance).Key(1f, guard, Ease.BackOut);

            // Garde brisée : recul, bras écartés, genoux qui plient.
            var broken = Fight("GuardBroken", 0f);
            broken.Move(0f, 0f, 0f);
            Twist(broken, 0f, -4f, -22f);
            broken.Joint(J.Head, -26f, 4f);
            broken.Arm(false, 80f, 88f, 0f, 20f, -10f);
            broken.Arm(true, 84f, 82f, 0f, 22f, -10f);
            Planted(broken, 0f, -0.06f, -0.045f, -0.09f, 0.06f, 0f, 0.1f, -0.14f, 30f);
            var broken2 = broken.Clone("GuardBrokenSag");
            broken2.Joint(J.Torso, -10f, 0f, 6f).Joint(J.Head, -6f, 0f);
            broken2.Arm(false, 50f, 70f, 0f, 30f);
            broken2.Arm(true, 55f, 72f, 0f, 30f);
            Planted(broken2, 0f, -0.095f, -0.055f, -0.09f, 0.06f, 0f, 0.1f, -0.14f, 30f);
            Clip("GuardBroken", 0.7f, false, MannequinAction.GuardBroken, 3)
                .Key(0f, guard).Key(0.2f, broken, Ease.Snap).Key(1f, broken2, Ease.Out);
        }

        // ---------------- Coups légers ------------------------------------

        static void BuildLightAttacks()
        {
            // 1 : direct du gauche (main avant). Anticipation : épaule et poing ramenés, poids en arrière.
            var jWind = Fight("Jab_Wind", 10f);
            Twist(jWind, 2f, 4f, 8f);
            jWind.Arm(false, 48f, 8f, 0f, 132f);
            Planted(jWind, 0.022f, -0.048f, -0.026f);
            var jStrike = Fight("Jab_Strike", 34f);
            Twist(jStrike, 20f, 14f, 10f);
            jStrike.Arm(false, 96f, 34f, 0f, 8f);
            jStrike.Arm(true, 48f, -40f, 0f, 118f);
            Planted(jStrike, 0f, -0.056f, 0.04f, -0.062f, 0.15f, 8f, RX, RZ, 46f);
            var jOver = Over(jStrike, "Jab_Over", 7f, 3f, 0.055f);
            jOver.Arm(false, 98f, 37f, 0f, 3f);
            Planted(jOver, -0.004f, -0.059f, 0.055f, -0.062f, 0.15f, 8f, RX, RZ, 48f);
            var jRec = Fight("Jab_Recover", 22f);
            jRec.Arm(false, 64f, 22f, 0f, 85f);
            Planted(jRec, 0.01f, -0.046f, 0.008f, -0.066f, 0.13f, 10f, RX, RZ, RYaw);
            Clip("Light1", 0.46f, false, MannequinAction.Light1, 7)
                .Key(0f, Stance).Key(0.2f, jWind, Ease.Out).Key(0.36f, jStrike, Ease.Snap).Key(0.45f, jOver, Ease.Out)
                .Key(0.55f, jStrike, Ease.InOut).Key(0.8f, jRec, Ease.InOut).Key(1f, Stance);

            // 2 : direct du droit. Anticipation : hanches qui se referment, poing droit armé ; frappe : grande rotation de hanche.
            var sWind = Fight("Straight_Wind", -6f);
            Twist(sWind, 8f, 4f, 10f);
            sWind.Arm(true, 40f, 26f, 0f, 138f);
            sWind.Arm(false, 60f, 0f, 0f, 112f);
            Planted(sWind, 0.02f, -0.048f, -0.022f);
            var sStrike = Fight("Straight_Strike", -36f);
            Twist(sStrike, -24f, -12f, 14f);
            sStrike.Arm(true, 97f, 36f, 0f, 8f);
            sStrike.Arm(false, 62f, -46f, 0f, 120f);
            Planted(sStrike, -0.01f, -0.052f, 0.036f, -0.07f, 0.12f, 10f, RX, RZ, 64f);
            var sOver = Over(sStrike, "Straight_Over", -8f, 4f, 0.05f);
            sOver.Arm(true, 99f, 40f, 0f, 3f);
            Planted(sOver, -0.015f, -0.055f, 0.05f, -0.07f, 0.12f, 10f, RX, RZ, 68f);
            var sRec = Fight("Straight_Recover", -10f);
            Twist(sRec, -6f, -2f, 8f);
            sRec.Arm(true, 62f, 8f, 0f, 90f);
            Planted(sRec, 0.008f, -0.046f, 0.01f);
            Clip("Light2", 0.46f, false, MannequinAction.Light2, 7)
                .Key(0f, Stance).Key(0.2f, sWind, Ease.Out).Key(0.36f, sStrike, Ease.Snap).Key(0.45f, sOver, Ease.Out)
                .Key(0.55f, sStrike, Ease.InOut).Key(0.8f, sRec, Ease.InOut).Key(1f, Stance);

            // 3 : coup de pied circulaire de la jambe arrière (droite), le bassin tourne sur la jambe d'appui.
            var kChamber = Fight("Kick_Chamber", 4f);
            kChamber.Move(0f, 0f, 0f);
            Twist(kChamber, 20f, 4f, 2f);
            kChamber.Joint(J.Torso, 0f, 4f, 14f);
            kChamber.LegAz(true, 80f, 70f, 115f);
            kChamber.Arm(false, 75f, 20f, 0f, 110f);
            kChamber.Arm(true, 75f, 70f, 0f, 30f);
            kChamber.Move(0.0f, -0.03f, 0.01f);
            PlantOne(kChamber, false, LX, LZ, LYaw + 20f);
            Reg(kChamber);
            var kStrike = Fight("Kick_Strike", 0f);
            kStrike.Move(0f, 0f, 0f);
            Twist(kStrike, -36f, -6f, -6f);
            kStrike.Joint(J.Torso, -8f, -6f, 22f);
            kStrike.LegAz(true, 88f, 38f, 10f);
            kStrike.Arm(false, 80f, 10f, 0f, 100f);
            kStrike.Arm(true, 60f, 92f, 0f, 20f);
            kStrike.Move(-0.01f, -0.02f, 0.02f);
            PlantOne(kStrike, false, LX, LZ, LYaw + 50f);
            Reg(kStrike);
            var kOver = kStrike.Clone("Kick_Over");
            Twist(kOver, -46f, -8f, -8f);
            kOver.Joint(J.Torso, -10f, -8f, 24f);
            kOver.LegAz(true, 90f, 26f, 6f);
            kOver.Move(-0.014f, -0.022f, 0.025f);
            PlantOne(kOver, false, LX, LZ, LYaw + 58f);
            Reg(kOver);
            var kRec = kChamber.Clone("Kick_Recover");
            kRec.LegAz(true, 55f, 40f, 90f);
            PlantOne(kRec, false, LX, LZ, LYaw + 20f);
            Reg(kRec);
            Clip("Light3", 0.84f, false, MannequinAction.Light3, 7)
                .Key(0f, Stance).Key(0.22f, kChamber, Ease.Out).Key(0.4f, kStrike, Ease.Snap).Key(0.47f, kOver, Ease.Out)
                .Key(0.55f, kStrike, Ease.InOut).Key(0.78f, kRec, Ease.InOut).Key(1f, Stance);
        }

        // ---------------- Coup lourd --------------------------------------

        static void BuildHeavy()
        {
            // Charge : les deux bras au-dessus de la tête, buste cambré. Frappe : bras en masse vers le bas, buste plongé, puis dépassement.
            var charge = Fight("Heavy_Charge", 0f);
            charge.Move(0f, 0f, 0f);
            Twist(charge, 0f, 0f, -14f);
            charge.Joint(J.Head, -10f, 0f);
            charge.Arm(false, 150f, 10f, 0f, 55f);
            charge.Arm(true, 150f, -10f, 0f, 55f);
            Planted(charge, 0f, -0.032f, -0.01f, -0.1f, 0.06f, 0f, 0.1f, -0.05f, 20f);
            var chargeHold = charge.Clone("Heavy_ChargeHold");
            chargeHold.Joint(J.Torso, -20f, 0f).Arm(false, 162f, 14f, 0f, 62f).Arm(true, 162f, -14f, 0f, 62f);
            Planted(chargeHold, 0f, -0.055f, -0.022f, -0.1f, 0.06f, 0f, 0.1f, -0.05f, 20f);
            var slam = Fight("Heavy_Slam", 0f);
            slam.Move(0f, 0f, 0f);
            Twist(slam, 0f, 0f, 38f);
            slam.Joint(J.Head, -6f, 0f);
            slam.Arm(false, 66f, 4f, 0f, 12f);
            slam.Arm(true, 66f, -4f, 0f, 12f);
            Planted(slam, 0f, -0.085f, 0.05f, -0.1f, 0.17f, 0f, 0.1f, -0.06f, 20f);
            var slamOver = slam.Clone("Heavy_Over");
            Twist(slamOver, 0f, 0f, 46f);
            slamOver.Joint(J.Head, -12f, 0f);
            slamOver.Arm(false, 58f, 4f, 0f, 8f);
            slamOver.Arm(true, 58f, -4f, 0f, 8f);
            Planted(slamOver, 0f, -0.1f, 0.065f, -0.1f, 0.17f, 0f, 0.1f, -0.06f, 20f);
            var heavyRec = slam.Clone("Heavy_Recover");
            heavyRec.Joint(J.Torso, 24f, 0f);
            heavyRec.Arm(false, 50f, 10f, 0f, 40f);
            heavyRec.Arm(true, 50f, -10f, 0f, 40f);
            Planted(heavyRec, 0f, -0.065f, 0.03f, -0.1f, 0.17f, 0f, 0.1f, -0.06f, 20f);
            Clip("Heavy", 0.9f, false, MannequinAction.Heavy, 8)
                .Key(0f, Stance).Key(0.2f, charge, Ease.Out).Key(0.32f, chargeHold, Ease.Linear)
                .Key(0.4f, slam, Ease.Snap).Key(0.48f, slamOver, Ease.Out).Key(0.58f, slam, Ease.InOut)
                .Key(0.8f, heavyRec, Ease.InOut).Key(1f, Stance);
        }

        // ---------------- Réactions, projection, relevée, K.O. -----------------

        /// <summary>Allongé sur le dos, visage vers le haut ; <paramref name="raisedKnee"/> relève le genou droit (0 = jambes à plat).</summary>
        static Pose Lying(string name, float armSpread, float raisedKnee)
        {
            var p = new Pose(name);
            p.Joint(J.Pelvis, -90f, 0f, 0f);
            p.Joint(J.Head, -6f, 0f, 0f);
            p.Leg(false, 0f, 12f, 4f, 20f);
            p.Leg(true, raisedKnee * 0.55f, 16f, raisedKnee + 4f, 20f);
            p.Arm(false, 20f + armSpread * 0.2f, 100f, 0f, 10f);
            p.Arm(true, 20f + armSpread * 0.2f, 100f, 0f, 10f);
            p.GroundFit(false);
            return Reg(p);
        }

        static void BuildReactions()
        {
            // Réaction au coup : buste renversé, tête rejetée en arrière (le coup du lapin vient en plus de l'animateur), bras qui s'ouvrent.
            var hit = Fight("Hit", 0f);
            hit.Move(0f, 0f, 0f);
            Twist(hit, 0f, 0f, -20f);
            hit.Joint(J.Head, -32f, 0f);
            hit.Arm(false, 70f, 50f, 0f, 55f);
            hit.Arm(true, 75f, 50f, 0f, 60f);
            Planted(hit, 0.006f, -0.045f, -0.045f);
            var hit2 = hit.Clone("Hit_Settle");
            hit2.Joint(J.Torso, -8f, 0f).Joint(J.Head, -8f, 0f);
            hit2.Arm(false, 60f, 30f, 0f, 80f);
            hit2.Arm(true, 62f, 28f, 0f, 90f);
            Planted(hit2, 0.01f, -0.045f, -0.03f);
            Clip("Hit", 0.34f, false, MannequinAction.Hit, 4)
                .Key(0f, Stance).Key(0.2f, hit, Ease.Snap).Key(0.6f, hit2, Ease.Out).Key(1f, Stance, Ease.InOut);

            // Projection : cambré en l'air, puis allongé sur le dos.
            var air = Fight("Knockdown_Air", 0f);
            Twist(air, -30f, 0f, -16f);
            air.Joint(J.Head, -26f, 0f);
            air.Leg(false, 36f, 10f, 70f);
            air.Leg(true, 10f, 14f, 50f);
            air.Arm(false, 120f, 60f, 0f, 20f);
            air.Arm(true, 125f, 60f, 0f, 20f);
            air.Move(0f, 0.04f, -0.08f);
            Reg(air);
            var land = Lying("Knockdown_Land", 40f, 0f);
            land.AddMove(0f, 0.03f, 0f);
            var lie = Lying("Down", 60f, 60f);
            Clip("Knockdown", 0.9f, false, MannequinAction.Knockdown, 5)
                .Key(0f, Stance).Key(0.2f, air, Ease.Snap).Key(0.5f, land, Ease.In).Key(0.65f, lie, Ease.Out).Key(1f, lie);

            // Relevée : allongé → assis → accroupi → garde.
            var sit = new Pose("GetUp_Sit");
            sit.Joint(J.Pelvis, -55f, 0f, 0f);
            sit.Joint(J.Torso, 40f, 0f, 0f);
            sit.Joint(J.Head, 10f, 0f, 0f);
            sit.Leg(false, 62f, 12f, 100f);
            sit.Leg(true, 54f, 16f, 104f);
            sit.Arm(false, 40f, 150f, 0f, 20f);
            sit.Arm(true, 40f, 150f, 0f, 20f);
            sit.GroundFit();
            Reg(sit);
            var crouch = Fight("GetUp_Crouch", 10f);
            crouch.Move(0f, 0f, 0f);
            Twist(crouch, 6f, 4f, 36f);
            crouch.Leg(false, 62f, 8f, 118f);
            crouch.Leg(true, 40f, 14f, 112f);
            crouch.Arm(false, 40f, 10f, 0f, 60f);
            crouch.Arm(true, 40f, -10f, 0f, 60f);
            Fin(crouch);
            Clip("GetUp", 0.7f, false, MannequinAction.GetUp, 5)
                .Key(0f, lie).Key(0.3f, sit, Ease.InOut).Key(0.62f, crouch, Ease.InOut).Key(1f, Stance, Ease.Out);

            // K.O. en deux temps : le coup encaissé fait plier les genoux (à genoux, buste affaissé), un temps d'arrêt,
            // puis la chute face contre terre, la tête tournée sur le côté.
            var kneel = new Pose("KO_Kneel");
            kneel.Joint(J.Pelvis, 8f, 0f, 3f);
            kneel.Joint(J.Torso, 16f, 0f, -4f);
            kneel.Joint(J.Head, 30f, 6f, 6f);
            kneel.Leg(false, 4f, 10f, 104f);
            kneel.Leg(true, 10f, 12f, 98f);
            kneel.Arm(false, 10f, 20f, 0f, 18f);
            kneel.Arm(true, 14f, 25f, 0f, 22f);
            kneel.GroundFit(false);
            Reg(kneel);
            var kneel2 = kneel.Clone("KO_KneelSag");
            kneel2.Joint(J.Torso, 26f, 4f, -6f).Joint(J.Head, 38f, 8f, 8f);
            kneel2.Arm(false, 8f, 10f, 0f, 12f);
            kneel2.Arm(true, 10f, 15f, 0f, 14f);
            kneel2.GroundFit(false);
            Reg(kneel2);
            var tip = new Pose("KO_Tip");
            tip.Joint(J.Pelvis, 48f, 0f, 4f);
            tip.Joint(J.Torso, 20f, 0f, 0f);
            tip.Joint(J.Head, 10f, 30f, 0f);
            tip.Leg(false, -30f, 10f, 70f);
            tip.Leg(true, -26f, 12f, 66f);
            tip.Arm(false, 60f, 20f, 0f, 30f);
            tip.Arm(true, 64f, 25f, 0f, 30f);
            tip.GroundFit(false);
            Reg(tip);
            var flat = new Pose("KO_Down");
            flat.Joint(J.Pelvis, 90f, 0f, 0f);
            flat.Joint(J.Torso, 0f, 0f, 0f);
            flat.Joint(J.Head, -18f, 70f, 0f);
            flat.Leg(false, -4f, 10f, 6f, 30f);
            flat.Leg(true, -2f, 16f, 40f, 30f);
            flat.Arm(false, 70f, 60f, 0f, 30f);
            flat.Arm(true, 25f, 140f, 0f, 10f);
            flat.GroundFit(false);
            Reg(flat);
            var flatBounce = flat.Clone("KO_Bounce");
            flatBounce.AddMove(0f, 0.025f, 0f);
            flatBounce.Joint(J.Head, -26f, 70f, 0f);
            Clip("KO", 1.6f, false, MannequinAction.KO, 8)
                .Key(0f, Stance).Key(0.08f, hit, Ease.Snap).Key(0.3f, kneel, Ease.Out).Key(0.5f, kneel2, Ease.InOut)
                .Key(0.66f, tip, Ease.In).Key(0.78f, flat, Ease.In).Key(0.86f, flatBounce, Ease.Out).Key(1f, flat, Ease.In);
        }

        // ---------------- Techniques ------------------------------------

        static void BuildTechniques()
        {
            // Projectile : mains jointes ramenées à la hanche, puis poussées droit devant (paumes ouvertes, type onde d'énergie).
            var pWind = Fight("Proj_Wind", -20f);
            Twist(pWind, -16f, -8f, 6f);
            pWind.Arm(false, 28f, -30f, 0f, 78f, 20f);
            pWind.Arm(true, 24f, -30f, 0f, 84f, 20f);
            Planted(pWind, 0.01f, -0.075f, -0.022f, -0.09f, 0.09f, 10f, 0.1f, -0.1f, 40f);
            var pThrust = Fight("Proj_Thrust", 0f);
            Twist(pThrust, 0f, 0f, 10f);
            pThrust.Joint(J.Head, 4f, 0f);
            pThrust.Arm(false, 94f, -15f, 0f, 8f, 30f);
            pThrust.Arm(true, 94f, -15f, 0f, 8f, 30f);
            Planted(pThrust, 0f, -0.07f, 0.03f, -0.09f, 0.09f, 10f, 0.1f, -0.1f, 40f);
            var pOver = Over(pThrust, "Proj_Over", 0f, 4f, 0.04f);
            pOver.Arm(false, 96f, -14f, 0f, 3f, 34f);
            pOver.Arm(true, 96f, -14f, 0f, 3f, 34f);
            Planted(pOver, 0f, -0.074f, 0.042f, -0.09f, 0.09f, 10f, 0.1f, -0.1f, 40f);
            var pRec = pThrust.Clone("Proj_Recover");
            pRec.Joint(J.Torso, 6f, 0f);
            pRec.Arm(false, 78f, -10f, 0f, 40f);
            pRec.Arm(true, 78f, -10f, 0f, 40f);
            Planted(pRec, 0f, -0.06f, 0.012f, -0.09f, 0.09f, 10f, 0.1f, -0.1f, 40f);
            Clip("TechProjectile", 0.9f, false, MannequinAction.TechProjectile, 7)
                .Key(0f, Stance).Key(0.22f, pWind, Ease.Out).Key(0.35f, pWind, Ease.Linear)
                .Key(0.42f, pThrust, Ease.Snap).Key(0.5f, pOver, Ease.Out).Key(0.75f, pThrust, Ease.InOut).Key(1f, Stance, Ease.InOut);

            // Zone : bras levés (charge), puis frappe vers le sol.
            var zUp = Fight("Zone_Raise", 0f);
            zUp.Move(0f, 0f, 0f);
            Twist(zUp, 0f, 0f, -16f);
            zUp.Joint(J.Head, -14f, 0f);
            zUp.Arm(false, 165f, 24f, 0f, 14f);
            zUp.Arm(true, 165f, -24f, 0f, 14f);
            Planted(zUp, 0f, -0.012f, -0.01f, -0.1f, 0.04f, -5f, 0.1f, -0.03f, 12f);
            var zSlam = Fight("Zone_Slam", 0f);
            zSlam.Move(0f, 0f, 0f);
            Twist(zSlam, 0f, 0f, 52f);
            zSlam.Joint(J.Head, -14f, 0f);
            zSlam.Arm(false, 62f, 6f, 0f, 6f);
            zSlam.Arm(true, 62f, -6f, 0f, 6f);
            Planted(zSlam, 0f, -0.16f, 0.06f, -0.1f, 0.22f, 0f, 0.11f, -0.07f, 20f);
            var zOver = zSlam.Clone("Zone_Over");
            Twist(zOver, 0f, 0f, 58f);
            zOver.Arm(false, 54f, 8f, 0f, 4f);
            zOver.Arm(true, 54f, -8f, 0f, 4f);
            Planted(zOver, 0f, -0.17f, 0.068f, -0.1f, 0.22f, 0f, 0.11f, -0.07f, 20f);
            Clip("TechZone", 1.1f, false, MannequinAction.TechZone, 7)
                .Key(0f, Stance).Key(0.25f, zUp, Ease.Out).Key(0.34f, zUp, Ease.Linear)
                .Key(0.42f, zSlam, Ease.Snap).Key(0.5f, zOver, Ease.Out).Key(0.75f, zSlam, Ease.InOut).Key(1f, Stance, Ease.InOut);

            // Rush : poing droit armé en arrière, fente complète poing en avant.
            var rCoil = Fight("Rush_Coil", -26f);
            Twist(rCoil, -16f, -12f, 12f);
            rCoil.Arm(true, 50f, 30f, 0f, 140f);
            rCoil.Arm(false, 60f, -42f, 0f, 115f);
            Planted(rCoil, 0.02f, -0.072f, -0.02f, -0.07f, 0.12f, 12f, 0.09f, -0.1f, 40f);
            var rLunge = Fight("Rush_Lunge", -20f);
            Twist(rLunge, -14f, -8f, 18f);
            rLunge.Arm(true, 102f, 22f, 0f, 6f);
            rLunge.Arm(false, 40f, -40f, 0f, 120f);
            Planted(rLunge, 0f, -0.12f, 0.07f, -0.07f, 0.3f, 5f, 0.09f, -0.14f, 50f);
            var rOver = Over(rLunge, "Rush_Over", -8f, 4f, 0.085f);
            rOver.Arm(true, 104f, 26f, 0f, 2f);
            Planted(rOver, 0f, -0.126f, 0.085f, -0.07f, 0.3f, 5f, 0.09f, -0.14f, 52f);
            Clip("TechRush", 0.8f, false, MannequinAction.TechRush, 7)
                .Key(0f, Stance).Key(0.2f, rCoil, Ease.Out).Key(0.34f, rCoil, Ease.Linear)
                .Key(0.4f, rLunge, Ease.Snap).Key(0.48f, rOver, Ease.Out).Key(0.7f, rLunge, Ease.InOut).Key(1f, Stance, Ease.InOut);
        }

        // ---------------- Ultime --------------------------------------------

        static void BuildUltimate()
        {
            // Concentration : accroupi, poings serrés écartés, buste penché, tête baissée.
            var conc = Fight("Ult_Focus", 0f);
            conc.Move(0f, 0f, 0f);
            Twist(conc, 0f, 0f, 18f);
            conc.Joint(J.Head, 20f, 0f);
            conc.Arm(false, 28f, 40f, 0f, 30f, -20f);
            conc.Arm(true, 28f, 40f, 0f, 30f, -20f);
            Planted(conc, 0f, -0.09f, 0f, -0.13f, 0.03f, -15f, 0.13f, -0.01f, 15f);
            var conc2 = conc.Clone("Ult_FocusDeep");
            conc2.Joint(J.Torso, 26f, 0f).Joint(J.Head, 26f, 0f);
            conc2.Arm(false, 22f, 46f, 0f, 36f, -24f);
            conc2.Arm(true, 22f, 46f, 0f, 36f, -24f);
            Planted(conc2, 0f, -0.115f, 0f, -0.13f, 0.03f, -15f, 0.13f, -0.01f, 15f);
            Clip("UltimateCharge", 1.2f, false, MannequinAction.UltimateCharge, 3)
                .Key(0f, Stance).Key(0.3f, conc, Ease.Out).Key(1f, conc2, Ease.InOut);

            // Explosion : bras jetés en croix vers le haut, buste cambré, jambes plantées largement.
            var burst = Fight("Ult_Burst", 0f);
            burst.Move(0f, 0f, 0f);
            Twist(burst, 0f, 0f, -22f);
            burst.Joint(J.Head, -26f, 0f);
            burst.Arm(false, 125f, 55f, 0f, 8f, 10f);
            burst.Arm(true, 125f, 55f, 0f, 8f, 10f);
            Planted(burst, 0f, -0.02f, 0f, -0.13f, 0.03f, -15f, 0.13f, -0.01f, 15f);
            var burstHold = burst.Clone("Ult_BurstHold");
            burstHold.Joint(J.Torso, -16f, 0f).Joint(J.Head, -20f, 0f);
            burstHold.Arm(false, 112f, 62f, 0f, 14f);
            burstHold.Arm(true, 112f, 62f, 0f, 14f);
            Planted(burstHold, 0f, -0.032f, 0f, -0.13f, 0.03f, -15f, 0.13f, -0.01f, 15f);
            Clip("UltimateRelease", 1.0f, false, MannequinAction.UltimateRelease, 3)
                .Key(0f, conc2).Key(0.12f, burst, Ease.BackOut).Key(1f, burstHold, Ease.Out);
        }

        // ---------------- Victoire (deux variantes) --------------------------

        /// <summary>Bras croisés sur la poitrine (avant-bras à l'horizontale, l'un sur l'autre).</summary>
        static void CrossArms(Pose p)
        {
            p.Arm(false, 47f, -13f, -88f, 86f, 0f);
            p.Arm(true, 56f, -8f, -85f, 84f, 1f);
        }

        static void BuildVictories()
        {
            // A : poing droit levé, l'autre poing à la hanche, buste bombé, regard vers le haut.
            var win = Stand("Victory", 6f, 0.012f, -0.09f, 0.03f, -8f, 0.1f, -0.02f, 18f, 0.01f);
            win.Joint(J.Torso, -8f, 6f, 0f);
            win.Joint(J.Head, -12f, -6f, 0f);
            win.Arm(true, 168f, 8f, 0f, 24f);
            win.Arm(false, 54f, 130f, -53f, 94f, 56f);
            Reg(win);
            var win2 = win.Clone("Victory_Pump");
            win2.Arm(true, 150f, 12f, 0f, 44f);
            win2.Joint(J.Head, -8f, -6f, 0f);
            Reg(win2);
            var pre = Stand("Victory_Pre", 0f, 0.03f, -0.09f, 0.03f, -8f, 0.1f, -0.02f, 18f);
            pre.Joint(J.Torso, 14f, 0f, 0f);
            pre.Arm(true, 40f, 10f, 0f, 120f);
            pre.Arm(false, 34f, 30f, 0f, 100f);
            Reg(pre);
            _victories[0] = Clip("Victory", 1.4f, false, MannequinAction.Victory, 6)
                .Key(0f, Stance).Key(0.18f, pre, Ease.Out).Key(0.34f, win, Ease.BackOut).Key(0.55f, win2, Ease.InOut)
                .Key(0.78f, win, Ease.InOut).Key(1f, win2, Ease.InOut);

            // B : bras croisés, menton levé, appui sur une jambe.
            var crossed = Stand("Victory_Crossed", -8f, 0.008f, -0.1f, 0.02f, -14f, 0.09f, 0f, 16f, 0.012f);
            crossed.Joint(J.Torso, -4f, 4f, -3f);
            crossed.Joint(J.Head, -10f, 18f, 4f);
            CrossArms(crossed);
            Reg(crossed);
            var crossedNod = crossed.Clone("Victory_CrossedNod");
            crossedNod.Joint(J.Head, -4f, 12f, 2f);
            Reg(crossedNod);
            _victories[1] = Clip("Victory_Crossed", 1.4f, false, (MannequinAction)(-1), 4)
                .Key(0f, Stance).Key(0.3f, crossed, Ease.BackOut).Key(0.65f, crossedNod, Ease.InOut).Key(1f, crossed, Ease.InOut);
        }

        // ---------------- Intros par archétype + provocation ------------------

        static void BuildIntrosAndTaunt()
        {
            // Polyvalent : poing droit dans la paume gauche devant la poitrine, regard droit.
            var palm = Stand("Intro_FistPalm", 0f, 0.025f, -0.1f, 0.02f, -10f, 0.1f, 0f, 14f);
            palm.Joint(J.Torso, 6f, 0f, 0f);
            palm.Joint(J.Head, 4f, 0f, 0f);
            palm.Arm(false, 49f, 14f, -50f, 87f, 56f);
            palm.Arm(true, 45f, 25f, -38f, 111f, -45f);
            Reg(palm);
            var palm2 = palm.Clone("Intro_FistPalmPress");
            palm2.Joint(J.Torso, 10f, 0f, 0f).Joint(J.Head, 10f, 0f, 0f);
            Reg(palm2);
            _intros[(int)Archetype.Polyvalent] = Clip("Intro_Polyvalent", 1.2f, false, MannequinAction.Intro, 4)
                .Key(0f, Stance).Key(0.35f, palm, Ease.BackOut).Key(0.6f, palm2, Ease.InOut).Key(1f, palm, Ease.InOut);

            // Rapide : garde basse mobile (rebond sur place, poings bas), en boucle.
            var lowA = Stand("Intro_LowGuardA", 14f, 0.06f, -0.08f, 0.1f, 8f, 0.09f, -0.1f, 34f, 0.006f);
            lowA.Joint(J.Torso, 16f, 6f, 0f);
            lowA.Joint(J.Head, -6f, -10f, 0f);
            lowA.Arm(false, 40f, 20f, 0f, 96f);
            lowA.Arm(true, 30f, -14f, 0f, 104f);
            Reg(lowA);
            var lowB = Stand("Intro_LowGuardB", 18f, 0.035f, -0.08f, 0.1f, 8f, 0.09f, -0.1f, 34f, -0.006f);
            lowB.Joint(J.Torso, 12f, 8f, 0f);
            lowB.Joint(J.Head, -4f, -12f, 0f);
            lowB.Arm(false, 46f, 24f, 0f, 100f);
            lowB.Arm(true, 34f, -10f, 0f, 108f);
            Reg(lowB);
            _intros[(int)Archetype.Rapide] = Clip("Intro_Rapide", 0.6f, true, (MannequinAction)(-1), 3)
                .Key(0f, lowA).Key(0.5f, lowB, Ease.InOut).Key(1f, lowA, Ease.InOut);

            // Lourd : bras croisés, jambes larges, menton levé.
            var heavy = Stand("Intro_Crossed", 0f, 0.012f, -0.12f, 0.01f, -16f, 0.12f, 0f, 16f);
            heavy.Joint(J.Torso, -6f, 0f, 0f);
            heavy.Joint(J.Head, -12f, 0f, 0f);
            CrossArms(heavy);
            Reg(heavy);
            var heavy2 = heavy.Clone("Intro_CrossedBreath");
            heavy2.Joint(J.Torso, -9f, 0f, 0f);
            Reg(heavy2);
            _intros[(int)Archetype.Lourd] = Clip("Intro_Lourd", 1.4f, false, (MannequinAction)(-1), 4)
                .Key(0f, Stance).Key(0.3f, heavy, Ease.BackOut).Key(0.65f, heavy2, Ease.InOut).Key(1f, heavy, Ease.InOut);

            // Zoneur : de profil, main droite tendue paume ouverte vers l'adversaire, l'autre bras le long du corps.
            var reach = Stand("Intro_Reach", -30f, 0.02f, -0.06f, 0.08f, -20f, 0.1f, -0.06f, 10f);
            reach.Joint(J.Torso, 2f, -10f, 0f);
            reach.Joint(J.Neck, 0f, 18f, 0f);
            reach.Joint(J.Head, -4f, 20f, 0f);
            reach.Arm(true, 91f, 43f, 45f, 2f, 60f);
            reach.Arm(false, 14f, 20f, 0f, 24f);
            Reg(reach);
            var reach2 = reach.Clone("Intro_ReachHold");
            reach2.Arm(true, 94f, 41f, 45f, 1f, 66f);
            Reg(reach2);
            _intros[(int)Archetype.Zoneur] = Clip("Intro_Zoneur", 1.2f, false, (MannequinAction)(-1), 4)
                .Key(0f, Stance).Key(0.35f, reach, Ease.BackOut).Key(0.7f, reach2, Ease.InOut).Key(1f, reach, Ease.InOut);

            // Technique : sceau des mains devant la poitrine, tête légèrement baissée (concentration).
            var seal = Stand("Intro_Seal", 0f, 0.03f, -0.09f, 0.04f, -6f, 0.09f, -0.02f, 10f);
            seal.Joint(J.Torso, 8f, 0f, 0f);
            seal.Joint(J.Head, 12f, 0f, 0f);
            seal.Arm(false, 56f, 15f, -48f, 94f, 58f);
            seal.Arm(true, 56f, 15f, -48f, 94f, 58f);
            Reg(seal);
            var seal2 = seal.Clone("Intro_SealFocus");
            seal2.Joint(J.Head, 18f, 0f, 0f);
            Reg(seal2);
            _intros[(int)Archetype.Technique] = Clip("Intro_Technique", 1.2f, false, (MannequinAction)(-1), 4)
                .Key(0f, Stance).Key(0.3f, seal, Ease.BackOut).Key(0.7f, seal2, Ease.InOut).Key(1f, seal, Ease.InOut);

            // Provocation : bras gauche tendu, paume vers le haut, deux appels du poignet ; buste en arrière, poing droit sur la hanche.
            var beckon = Stand("Taunt", 10f, 0.015f, -0.09f, 0.06f, -6f, 0.1f, -0.04f, 20f, 0.01f);
            beckon.Joint(J.Torso, -10f, 0f, 0f);
            beckon.Joint(J.Head, -10f, -6f, 4f);
            beckon.Arm(false, 68f, 3f, -174f, 11f, -39f);
            beckon.Arm(true, 48f, 86f, -81f, 109f, -58f);
            Reg(beckon);
            var beckon2 = beckon.Clone("Taunt_Curl");
            beckon2.Arm(false, 70f, 3f, -174f, 45f, 10f);
            Reg(beckon2);
            Clip("Taunt", 1.4f, false, MannequinAction.Taunt, 7)
                .Key(0f, Stance).Key(0.2f, beckon, Ease.Out).Key(0.36f, beckon2, Ease.InOut).Key(0.5f, beckon, Ease.InOut)
                .Key(0.66f, beckon2, Ease.InOut).Key(0.82f, beckon, Ease.InOut).Key(1f, beckon);
        }
    }
}
