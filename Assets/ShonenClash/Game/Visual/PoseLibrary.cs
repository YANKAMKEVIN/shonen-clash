using System.Collections.Generic;
using UnityEngine;
using J = ShonenClash.Game.Visual.MannequinJoint;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Bibliothèque de poses et de clips, écrite en code (degrés) et construite une seule fois au premier accès.
    /// Les attaques sont normalisées : startup = 0 → 0.35, active = 0.35 → 0.55, recovery = 0.55 → 1
    /// (voir <see cref="MannequinActionMapper.AttackProgress"/>) ; le point de frappe tombe donc toujours dans la fenêtre active.
    /// Repère : le personnage regarde +Z, sa droite est +X ; pour viser droit devant malgré une rotation du buste de Ty degrés,
    /// le bras gauche prend un azimut +Ty et le bras droit -Ty.
    /// Pour ajouter une pose : écrire une fonction ici, l'enregistrer avec <see cref="Reg"/>, l'insérer dans un clip (voir README.md).
    /// </summary>
    public static class PoseLibrary
    {
        static readonly List<Pose> _poses = new List<Pose>(64);
        static readonly List<PoseClip> _clips = new List<PoseClip>(32);
        static readonly PoseClip[] _byAction;

        /// <summary>Poses clés nommées (hors échantillons de cycles de marche).</summary>
        public static IReadOnlyList<Pose> NamedPoses => _poses;
        public static IReadOnlyList<PoseClip> Clips => _clips;

        public static readonly Pose Rest;
        public static readonly Pose Stance;
        public static readonly PoseClip IdleLoop;
        public static readonly PoseClip WalkForward, WalkBack, StrafeLeft, StrafeRight, RunForward;

        /// <summary>Clip d'une action (null pour Idle/Walk/Run : gérés par le blend de locomotion de l'animateur).</summary>
        public static PoseClip ClipFor(MannequinAction action) => _byAction[(int)action];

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

        /// <summary>Garde de combat de base (pied gauche devant). <paramref name="ty"/> : rotation totale du buste, compensée sur les bras.</summary>
        static Pose Fight(string name, float ty = 20f)
        {
            var p = new Pose(name);
            p.Joint(J.Pelvis, 0f, ty * 0.5f);
            p.Joint(J.Torso, 6f, ty * 0.5f);
            p.Joint(J.Neck, 2f, -ty * 0.5f);
            p.Joint(J.Head, 6f, -ty * 0.5f);
            p.Leg(false, 24f, 6f, 28f);
            p.Leg(true, -16f, 10f, 20f);
            p.Arm(false, 55f, ty + 0f, 0f, 105f);
            p.Arm(true, 45f, -ty - 5f, 0f, 115f);
            return p;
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

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        static PoseLibrary()
        {
            _byAction = new PoseClip[System.Enum.GetValues(typeof(MannequinAction)).Length];

            Rest = new Pose("Rest");
            Reg(Rest);
            Stance = Fin(Fight("Stance"));

            // ---------------- Idle (respiration en boucle) -----------------
            var idleB = Fight("IdleInhale").Joint(J.Torso, 4f, 10f).Joint(J.Head, 4f, -10f);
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
            BuildUltimateAndEnds();
        }

        static PoseClip BuildGait(string name, float dx, float dz, bool run, float duration)
        {
            var clip = Clip(name, duration, true, (MannequinAction)(-1), 9);
            const int samples = 8;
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
            float legAmp = run ? 46f : 24f;
            float kneeBase = run ? 18f : 16f;
            float kneeAmp = run ? 75f : 36f;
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
                Twist(p, -5f * sn, 5f * sn, 16f);
                for (int arm = 0; arm < 2; arm++)
                {
                    bool right = arm == 1;
                    float sw = (right ? -sn : sn) * 48f;           // bras opposé à la jambe du même côté
                    float up = Mathf.Abs(sw) + 18f;
                    p.Arm(right, up, sw >= 0f ? 0f : 180f, 0f, 88f);
                }
            }
            else
            {
                float ty = 20f + 5f * sn;
                Twist(p, ty * 0.5f, ty * 0.5f, 6f);
                p.Arm(false, 55f, ty, 0f, 105f);
                p.Arm(true, 45f, -ty - 5f, 0f, 115f);
            }
            return Reg(p.GroundFit(false));   // pas de pied « planté » : la jambe en l'air fait partie du cycle
        }

        // ---------------- Dash, garde, garde brisée ------------------------

        static void BuildDashGuard()
        {
            var lean = Fight("DashLean", 6f);
            Twist(lean, 3f, 3f, 24f);
            lean.Joint(J.Head, -12f, -3f);
            lean.Leg(false, 34f, 4f, 40f);
            lean.Leg(true, -34f, 4f, 22f);
            lean.Arm(false, 38f, 160f, 0f, 35f);
            lean.Arm(true, 42f, 165f, 0f, 35f);
            Fin(lean);
            Clip("Dash", 0.25f, false, MannequinAction.Dash, 3)
                .Key(0f, Stance).Key(0.3f, lean, Ease.Snap).Key(1f, lean);

            // Garde : avant-bras croisés devant le visage, genoux fléchis, menton rentré.
            var guard = Fight("Guard", 10f);
            Twist(guard, 5f, 5f, 12f);
            guard.Joint(J.Head, 12f, -5f);
            guard.Leg(false, 22f, 8f, 42f);
            guard.Leg(true, -14f, 12f, 34f);
            guard.Arm(false, 72f, -18f, 40f, 125f);
            guard.Arm(true, 76f, -20f, -40f, 128f);
            Fin(guard);
            Clip("Guard", 0.14f, false, MannequinAction.Guard, 2)
                .Key(0f, Stance).Key(1f, guard, Ease.Out);

            // Garde brisée : recul, bras écartés, genoux qui plient.
            var broken = Fight("GuardBroken", 0f);
            Twist(broken, 0f, -4f, -22f);
            broken.Joint(J.Head, -22f, 4f);
            broken.Leg(false, 14f, 14f, 55f);
            broken.Leg(true, -22f, 16f, 40f);
            broken.Arm(false, 78f, 85f, 0f, 20f, -10f);
            broken.Arm(true, 82f, 80f, 0f, 22f, -10f);
            Fin(broken).AddMove(0f, 0f, -0.04f);
            var broken2 = broken.Clone("GuardBrokenSag");
            broken2.Joint(J.Torso, -12f, 0f, 6f).Joint(J.Head, -8f, 0f);
            broken2.Arm(false, 55f, 70f, 0f, 30f);
            broken2.Arm(true, 60f, 72f, 0f, 30f);
            broken2.Leg(false, 12f, 14f, 70f);
            broken2.Leg(true, -18f, 16f, 55f);
            Fin(broken2).AddMove(0f, 0f, -0.05f);
            Clip("GuardBroken", 0.7f, false, MannequinAction.GuardBroken, 3)
                .Key(0f, guard).Key(0.2f, broken, Ease.Snap).Key(1f, broken2, Ease.Out);
        }

        // ---------------- Coups légers ------------------------------------

        static void BuildLightAttacks()
        {
            // 1 : direct du gauche (main avant), le buste pivote vers l'avant.
            var jWind = Fight("Jab_Wind", 14f);
            Twist(jWind, 6f, 6f, 10f);
            jWind.Arm(false, 52f, 14f, 0f, 125f);
            jWind.Leg(false, 18f, 6f, 38f);
            jWind.Leg(true, -18f, 10f, 28f);
            Fin(jWind);
            var jStrike = Fight("Jab_Strike", 30f);
            Twist(jStrike, 18f, 12f, 10f);
            jStrike.Arm(false, 98f, 30f, 0f, 3f);
            jStrike.Arm(true, 48f, -36f, 0f, 118f);
            jStrike.Leg(false, 36f, 6f, 42f);
            jStrike.Leg(true, -24f, 10f, 12f);
            Fin(jStrike).AddMove(0f, 0f, 0.03f);
            var jRec = Fight("Jab_Recover", 22f);
            jRec.Arm(false, 62f, 22f, 0f, 90f);
            Fin(jRec).AddMove(0f, 0f, 0.012f);
            Clip("Light1", 0.46f, false, MannequinAction.Light1, 6)
                .Key(0f, Stance).Key(0.2f, jWind, Ease.Out).Key(0.38f, jStrike, Ease.Snap).Key(0.55f, jStrike, Ease.Linear)
                .Key(0.8f, jRec, Ease.InOut).Key(1f, Stance);

            // 2 : direct du droit, rotation de hanche inverse.
            var sWind = Fight("Straight_Wind", -10f);
            Twist(sWind, -8f, -2f, 12f);
            sWind.Arm(true, 40f, 22f, 0f, 135f);
            sWind.Arm(false, 60f, -30f, 0f, 115f);
            sWind.Leg(false, 20f, 6f, 36f);
            sWind.Leg(true, -16f, 10f, 34f);
            Fin(sWind);
            var sStrike = Fight("Straight_Strike", -34f);
            Twist(sStrike, -22f, -12f, 14f);
            sStrike.Arm(true, 98f, 34f, 0f, 3f);
            sStrike.Arm(false, 62f, -44f, 0f, 120f);
            sStrike.Leg(false, 26f, 6f, 46f);
            sStrike.Leg(true, -14f, 14f, 44f);
            Fin(sStrike).AddMove(0f, 0f, 0.035f);
            var sRec = Fight("Straight_Recover", -10f);
            Twist(sRec, -6f, -2f, 8f);
            sRec.Arm(true, 62f, 8f, 0f, 90f);
            Fin(sRec).AddMove(0f, 0f, 0.012f);
            Clip("Light2", 0.46f, false, MannequinAction.Light2, 6)
                .Key(0f, Stance).Key(0.2f, sWind, Ease.Out).Key(0.38f, sStrike, Ease.Snap).Key(0.55f, sStrike, Ease.Linear)
                .Key(0.8f, sRec, Ease.InOut).Key(1f, Stance);

            // 3 : coup de pied circulaire de la jambe arrière (droite).
            var kChamber = Fight("Kick_Chamber", 4f);
            Twist(kChamber, 18f, 4f, 2f);
            kChamber.Joint(J.Torso, 0f, 4f, 12f);
            kChamber.Leg(false, 4f, 4f, 16f);
            kChamber.LegAz(true, 78f, 70f, 112f);
            kChamber.Arm(false, 75f, 20f, 0f, 110f);
            kChamber.Arm(true, 75f, 70f, 0f, 30f);
            Fin(kChamber);
            var kStrike = Fight("Kick_Strike", 0f);
            Twist(kStrike, -34f, -6f, -6f);
            kStrike.Joint(J.Torso, -8f, -6f, 20f);
            kStrike.Leg(false, 6f, 4f, 14f);
            kStrike.LegAz(true, 86f, 38f, 12f);
            kStrike.Arm(false, 80f, 10f, 0f, 100f);
            kStrike.Arm(true, 60f, 90f, 0f, 20f);
            Fin(kStrike).AddMove(0f, 0.004f, 0.02f);
            var kRec = kChamber.Clone("Kick_Recover");
            kRec.LegAz(true, 55f, 40f, 90f);
            Fin(kRec);
            Clip("Light3", 0.84f, false, MannequinAction.Light3, 6)
                .Key(0f, Stance).Key(0.22f, kChamber, Ease.Out).Key(0.42f, kStrike, Ease.Snap).Key(0.55f, kStrike, Ease.Linear)
                .Key(0.78f, kRec, Ease.InOut).Key(1f, Stance);
        }

        // ---------------- Coup lourd --------------------------------------

        static void BuildHeavy()
        {
            // Charge : les deux bras au-dessus de la tête, buste cambré. Frappe : bras en masse vers le bas, buste plongé.
            var charge = Fight("Heavy_Charge", 0f);
            Twist(charge, 0f, 0f, -14f);
            charge.Joint(J.Head, -10f, 0f);
            charge.Leg(false, 14f, 12f, 30f);
            charge.Leg(true, -14f, 14f, 30f);
            charge.Arm(false, 150f, 10f, 0f, 55f);
            charge.Arm(true, 150f, -10f, 0f, 55f);
            Fin(charge);
            var chargeHold = charge.Clone("Heavy_ChargeHold");
            chargeHold.Joint(J.Torso, -18f, 0f).Arm(false, 160f, 14f, 0f, 60f).Arm(true, 160f, -14f, 0f, 60f);
            chargeHold.Leg(false, 16f, 14f, 44f);
            chargeHold.Leg(true, -16f, 16f, 44f);
            Fin(chargeHold);
            var slam = Fight("Heavy_Slam", 0f);
            Twist(slam, 0f, 0f, 38f);
            slam.Joint(J.Head, -4f, 0f);
            slam.Leg(false, 34f, 10f, 56f);
            slam.Leg(true, -22f, 12f, 30f);
            slam.Arm(false, 66f, 4f, 0f, 12f);
            slam.Arm(true, 66f, -4f, 0f, 12f);
            Fin(slam).AddMove(0f, 0f, 0.05f);
            var heavyRec = slam.Clone("Heavy_Recover");
            heavyRec.Joint(J.Torso, 24f, 0f);
            heavyRec.Arm(false, 50f, 10f, 0f, 40f);
            heavyRec.Arm(true, 50f, -10f, 0f, 40f);
            Fin(heavyRec).AddMove(0f, 0f, 0.03f);
            Clip("Heavy", 0.9f, false, MannequinAction.Heavy, 7)
                .Key(0f, Stance).Key(0.2f, charge, Ease.Out).Key(0.32f, chargeHold, Ease.Linear)
                .Key(0.42f, slam, Ease.Snap).Key(0.55f, slam, Ease.Linear).Key(0.8f, heavyRec, Ease.InOut).Key(1f, Stance);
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
            // Réaction au coup : buste et tête renversés en arrière, bras en l'air, léger recul.
            var hit = Fight("Hit", 0f);
            Twist(hit, 0f, 0f, -20f);
            hit.Joint(J.Head, -24f, 0f);
            hit.Leg(false, 16f, 10f, 34f);
            hit.Leg(true, -20f, 14f, 30f);
            hit.Arm(false, 70f, 50f, 0f, 55f);
            hit.Arm(true, 75f, 50f, 0f, 60f);
            Fin(hit).AddMove(0f, 0f, -0.04f);
            var hit2 = hit.Clone("Hit_Settle");
            hit2.Joint(J.Torso, -8f, 0f).Joint(J.Head, -10f, 0f);
            hit2.Arm(false, 60f, 30f, 0f, 80f);
            hit2.Arm(true, 62f, 28f, 0f, 90f);
            Fin(hit2).AddMove(0f, 0f, -0.025f);
            Clip("Hit", 0.34f, false, MannequinAction.Hit, 4)
                .Key(0f, Stance).Key(0.22f, hit, Ease.Snap).Key(0.6f, hit2, Ease.Out).Key(1f, Stance, Ease.InOut);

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
            Twist(crouch, 6f, 4f, 36f);
            crouch.Leg(false, 62f, 8f, 118f);
            crouch.Leg(true, 40f, 14f, 112f);
            crouch.Arm(false, 40f, 10f, 0f, 60f);
            crouch.Arm(true, 40f, -10f, 0f, 60f);
            Fin(crouch);
            Clip("GetUp", 0.7f, false, MannequinAction.GetUp, 5)
                .Key(0f, lie).Key(0.3f, sit, Ease.InOut).Key(0.62f, crouch, Ease.InOut).Key(1f, Stance, Ease.Out);

            // K.O. : coup encaissé, chute en arrière, allongé, la tête de côté.
            var koDown = Lying("KO_Down", 90f, 0f);
            koDown.Joint(J.Head, -4f, 22f, 0f).Joint(J.Torso, 0f, 4f, 0f);
            koDown.Arm(false, 35f, 110f, 0f, 5f);
            koDown.Arm(true, 28f, 100f, 0f, 14f);
            koDown.Leg(false, 0f, 22f, 4f, 20f);
            koDown.Leg(true, 0f, 6f, 4f, 20f);
            koDown.GroundFit(false);
            Clip("KO", 1.1f, false, MannequinAction.KO, 5)
                .Key(0f, Stance).Key(0.15f, hit, Ease.Snap).Key(0.42f, air, Ease.Out).Key(0.7f, land, Ease.In).Key(1f, koDown, Ease.Out);
        }

        // ---------------- Techniques ------------------------------------

        static void BuildTechniques()
        {
            // Projectile : mains jointes ramenées à la hanche, puis poussées droit devant (type onde d'énergie).
            var pWind = Fight("Proj_Wind", -20f);
            Twist(pWind, -14f, -6f, 6f);
            pWind.Leg(false, 22f, 16f, 54f);
            pWind.Leg(true, -22f, 18f, 48f);
            pWind.Arm(false, 28f, -30f, 0f, 78f, 20f);
            pWind.Arm(true, 24f, -30f, 0f, 84f, 20f);
            Fin(pWind);
            var pThrust = Fight("Proj_Thrust", 0f);
            Twist(pThrust, 0f, 0f, 10f);
            pThrust.Joint(J.Head, 4f, 0f);
            pThrust.Leg(false, 28f, 14f, 50f);
            pThrust.Leg(true, -26f, 16f, 22f);
            pThrust.Arm(false, 96f, -15f, 0f, 4f, 10f);
            pThrust.Arm(true, 96f, -15f, 0f, 4f, 10f);
            Fin(pThrust).AddMove(0f, 0f, 0.03f);
            var pRec = pThrust.Clone("Proj_Recover");
            pRec.Joint(J.Torso, 6f, 0f);
            pRec.Arm(false, 78f, -10f, 0f, 40f);
            pRec.Arm(true, 78f, -10f, 0f, 40f);
            Fin(pRec);
            Clip("TechProjectile", 0.9f, false, MannequinAction.TechProjectile, 6)
                .Key(0f, Stance).Key(0.22f, pWind, Ease.Out).Key(0.35f, pWind, Ease.Linear)
                .Key(0.42f, pThrust, Ease.Snap).Key(0.75f, pThrust, Ease.Linear).Key(1f, Stance, Ease.InOut);

            // Zone : bras levés (charge), puis frappe vers le sol.
            var zUp = Fight("Zone_Raise", 0f);
            Twist(zUp, 0f, 0f, -16f);
            zUp.Joint(J.Head, -14f, 0f);
            zUp.Leg(false, 8f, 14f, 14f);
            zUp.Leg(true, -8f, 14f, 14f);
            zUp.Arm(false, 165f, 24f, 0f, 14f);
            zUp.Arm(true, 165f, -24f, 0f, 14f);
            Fin(zUp).AddMove(0f, 0.01f, 0f);
            var zSlam = Fight("Zone_Slam", 0f);
            Twist(zSlam, 0f, 0f, 52f);
            zSlam.Joint(J.Head, -14f, 0f);
            zSlam.Leg(false, 52f, 16f, 112f);
            zSlam.Leg(true, -10f, 18f, 80f);
            zSlam.Arm(false, 62f, 6f, 0f, 6f);
            zSlam.Arm(true, 62f, -6f, 0f, 6f);
            Fin(zSlam).AddMove(0f, 0f, 0.06f);
            Clip("TechZone", 1.1f, false, MannequinAction.TechZone, 6)
                .Key(0f, Stance).Key(0.25f, zUp, Ease.Out).Key(0.34f, zUp, Ease.Linear)
                .Key(0.44f, zSlam, Ease.Snap).Key(0.75f, zSlam, Ease.Linear).Key(1f, Stance, Ease.InOut);

            // Rush : poing droit armé en arrière, fente complète poing en avant.
            var rCoil = Fight("Rush_Coil", -26f);
            Twist(rCoil, -16f, -12f, 12f);
            rCoil.Leg(false, 28f, 8f, 62f);
            rCoil.Leg(true, -26f, 14f, 38f);
            rCoil.Arm(true, 50f, 30f, 0f, 140f);
            rCoil.Arm(false, 60f, -42f, 0f, 115f);
            Fin(rCoil);
            var rLunge = Fight("Rush_Lunge", -20f);
            Twist(rLunge, -12f, -8f, 18f);
            rLunge.Leg(false, 56f, 6f, 78f);
            rLunge.Leg(true, -42f, 8f, 8f);
            rLunge.Arm(true, 104f, 20f, 0f, 2f);
            rLunge.Arm(false, 40f, -40f, 0f, 120f);
            Fin(rLunge).AddMove(0f, 0f, 0.07f);
            Clip("TechRush", 0.8f, false, MannequinAction.TechRush, 6)
                .Key(0f, Stance).Key(0.2f, rCoil, Ease.Out).Key(0.34f, rCoil, Ease.Linear)
                .Key(0.42f, rLunge, Ease.Snap).Key(0.7f, rLunge, Ease.Linear).Key(1f, Stance, Ease.InOut);
        }

        // ---------------- Ultime, K.O., victoire --------------------------

        static void BuildUltimateAndEnds()
        {
            // Concentration : accroupi, poings serrés écartés, buste penché, tête baissée.
            var conc = Fight("Ult_Focus", 0f);
            Twist(conc, 0f, 0f, 18f);
            conc.Joint(J.Head, 20f, 0f);
            conc.Leg(false, 14f, 26f, 70f);
            conc.Leg(true, -14f, 28f, 70f);
            conc.Arm(false, 28f, 40f, 0f, 30f, -20f);
            conc.Arm(true, 28f, 40f, 0f, 30f, -20f);
            Fin(conc);
            var conc2 = conc.Clone("Ult_FocusDeep");
            conc2.Joint(J.Torso, 26f, 0f).Joint(J.Head, 26f, 0f);
            conc2.Leg(false, 14f, 30f, 82f);
            conc2.Leg(true, -14f, 32f, 82f);
            conc2.Arm(false, 22f, 46f, 0f, 36f, -24f);
            conc2.Arm(true, 22f, 46f, 0f, 36f, -24f);
            Fin(conc2);
            Clip("UltimateCharge", 1.2f, false, MannequinAction.UltimateCharge, 3)
                .Key(0f, Stance).Key(0.3f, conc, Ease.Out).Key(1f, conc2, Ease.InOut);

            // Explosion : bras jetés en croix vers le haut, buste cambré, jambes plantées largement.
            var burst = Fight("Ult_Burst", 0f);
            Twist(burst, 0f, 0f, -22f);
            burst.Joint(J.Head, -26f, 0f);
            burst.Leg(false, 10f, 30f, 26f);
            burst.Leg(true, -10f, 32f, 26f);
            burst.Arm(false, 125f, 55f, 0f, 8f, 10f);
            burst.Arm(true, 125f, 55f, 0f, 8f, 10f);
            Fin(burst).AddMove(0f, 0.012f, 0f);
            var burstHold = burst.Clone("Ult_BurstHold");
            burstHold.Joint(J.Torso, -16f, 0f).Joint(J.Head, -20f, 0f);
            burstHold.Arm(false, 112f, 62f, 0f, 14f);
            burstHold.Arm(true, 112f, 62f, 0f, 14f);
            Fin(burstHold);
            Clip("UltimateRelease", 1.0f, false, MannequinAction.UltimateRelease, 3)
                .Key(0f, conc2).Key(0.12f, burst, Ease.Snap).Key(1f, burstHold, Ease.Out);

            // Victoire : poing droit levé, l'autre main à la hanche, regard vers le haut.
            var win = Fight("Victory", 0f);
            Twist(win, 0f, 6f, -8f);
            win.Joint(J.Head, -10f, -6f);
            win.Leg(false, 8f, 18f, 12f);
            win.Leg(true, -8f, 20f, 10f);
            win.Arm(true, 168f, 8f, 0f, 24f);
            win.Arm(false, 24f, 34f, 0f, 90f, 10f);
            Fin(win).AddMove(0f, 0.008f, 0f);
            var win2 = win.Clone("Victory_Pump");
            win2.Arm(true, 150f, 12f, 0f, 40f);
            Fin(win2);
            Clip("Victory", 1.2f, false, MannequinAction.Victory, 5)
                .Key(0f, Stance).Key(0.28f, win, Ease.Snap).Key(0.5f, win2, Ease.InOut).Key(0.75f, win, Ease.InOut).Key(1f, win2, Ease.InOut);
        }
    }
}
