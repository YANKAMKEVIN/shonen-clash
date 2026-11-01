using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Pilote un <see cref="MannequinRig"/> à partir d'un <see cref="AnimatorInput"/> : choix du clip (variantes d'intro par archétype et de
    /// victoire), blend entre la pose courante et la pose cible (transition courte de 60 à 120 ms), locomotion à 4 directions blendées selon
    /// la vitesse locale, puis couches additives (respiration, balancement du poids, lean selon la vitesse, secousse et coup du lapin sur
    /// coup reçu, tremblement de charge, jambes repliées en l'air). Les pieds restent plantés pendant les couches additives (IK des jambes),
    /// les membres qui frappent s'étirent pendant la fenêtre active (smear), le visage et les mains suivent l'action.
    /// Aucune allocation par frame : poses en tableaux, quaternions en valeur, pas de Find.
    /// </summary>
    public sealed class MannequinAnimator : MonoBehaviour, IFighterAnimator
    {
        [Header("Locomotion (m/s)")]
        [Tooltip("Vitesse à partir de laquelle on quitte l'idle.")]
        public float WalkStartSpeed = 0.25f;
        [Tooltip("Vitesse où la marche est pleinement jouée.")]
        public float WalkFullSpeed = 2.5f;
        [Tooltip("Début du fondu marche → course.")]
        public float RunStartSpeed = 3.6f;
        [Tooltip("Vitesse où la course est pleinement jouée.")]
        public float RunFullSpeed = 5f;

        [Header("Couches additives")]
        public float BreathHz = 0.45f;
        public float BreathDegrees = 1.4f;
        [Tooltip("Balancement du poids d'une jambe sur l'autre au repos (Hz).")]
        public float SwayHz = 0.23f;
        public float LeanDegrees = 10f;
        public float HitShakeDegrees = 7f;
        [Tooltip("Amplitude du coup du lapin (recul de la tête) sur coup reçu, en degrés par seconde initiaux.")]
        public float HeadWhipSpeed = 300f;
        [Tooltip("Étirement maximal du membre qui frappe pendant la fenêtre active (0.3 = +30 %).")]
        public float SmearAmount = 0.28f;

        [Header("Visage et mains")]
        [Tooltip("Expressions et clignements automatiques d'après l'action.")]
        public bool AutoFace = true;
        [Tooltip("Poings / mains ouvertes automatiques d'après l'action.")]
        public bool AutoHands = true;
        [Tooltip("Expression imposée (-1 = automatique) : sert aux gros plans de l'aperçu.")]
        public int ExpressionOverride = -1;

        public MannequinRig Rig { get; private set; }
        public MannequinAction CurrentAction => _action;

        // Poses de travail, allouées une fois.
        readonly Pose _from = new Pose("from");
        readonly Pose _target = new Pose("target");
        readonly Pose _base = new Pose("base");
        readonly Pose _final = new Pose("final");
        readonly Pose _tmpA = new Pose("tmpA");
        readonly Pose _tmpB = new Pose("tmpB");
        readonly Pose _tmpC = new Pose("tmpC");

        MannequinAction _action = (MannequinAction)(-1);
        bool _started;
        float _actionTime;
        float _lastProgress;
        float _clipT;
        float _transT, _transDur;

        float _idlePhase, _locoPhase, _speedSm, _walkW;
        float _leanF, _leanR;
        float _breathPhase, _swayPhase;
        float _hitAmp, _hitClock;
        float _whip, _whipVel;
        float _flashT;
        Color _flashColor;
        float _trail;
        float _air;
        float _tremorClock;
        float _blinkTimer = 2.5f, _blinkLeft;

        // Pieds plantés pendant les couches additives (cible = pose de base).
        readonly Vector3[] _lockAnkle = new Vector3[2];
        readonly Vector3[] _lockKnee = new Vector3[2];
        readonly Quaternion[] _lockFoot = new Quaternion[2];

        public static MannequinAnimator Attach(MannequinRig rig)
        {
            var a = rig.gameObject.AddComponent<MannequinAnimator>();
            a.Rig = rig;
            return a;
        }

        /// <summary>Lie un rig créé séparément (utile si l'animateur est ajouté dans un second temps).</summary>
        public void Bind(MannequinRig rig) { Rig = rig; _started = false; }

        public void Apply(in AnimatorInput input, float dt)
        {
            if (Rig == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);

            MannequinAction a = input.Action;
            bool locomotion = a == MannequinAction.Idle || a == MannequinAction.Walk || a == MannequinAction.Run;
            MannequinAction key = locomotion ? MannequinAction.Idle : a;

            if (!_started)
            {
                _started = true;
                _base.CopyFrom(PoseLibrary.Stance);
                _action = key;
                _transT = _transDur = 0f;
            }

            bool restart = false;
            if (key != _action) restart = true;
            else if (!locomotion && input.ActionProgress >= 0f && input.ActionProgress < _lastProgress - 0.4f) restart = true;   // même action relancée
            else if (key == MannequinAction.Hit && input.HitImpulse > 0.01f) restart = true;                                    // second coup pendant la stun
            _lastProgress = input.ActionProgress;
            if (restart) BeginAction(key);
            _actionTime += dt;

            // --- Pose cible ------------------------------------------------
            _clipT = 0f;
            if (key == MannequinAction.Idle) EvaluateLocomotion(in input, dt, _target);
            else
            {
                _walkW = 0f;
                PoseClip clip = ClipOf(key, input.Variant);
                _clipT = input.ActionProgress >= 0f ? input.ActionProgress : (clip.Duration > 0f ? _actionTime / clip.Duration : 1f);
                clip.Evaluate(_clipT, _target);
            }

            // --- Transition ------------------------------------------------
            if (_transT < _transDur)
            {
                _transT += dt;
                Pose.Blend(_from, _target, Easing.Apply(Ease.InOut, _transT / _transDur), _base);
            }
            else _base.CopyFrom(_target);

            // --- Couches additives, pieds plantés ------------------------------
            float lockW = FootLockWeight(key) * (1f - _air);
            if (lockW > 0.01f) CaptureFeet(_base);
            _final.CopyFrom(_base);
            ApplyAdditive(in input, key, dt);
            if (lockW > 0.01f) RestoreFeet(_final, lockW);

            // --- Étirement de frappe, visage, mains ----------------------------
            ApplySmear(key);
            if (AutoFace || ExpressionOverride >= 0) UpdateFace(key, input.Variant, dt);
            if (AutoHands) UpdateHands(key, input.Variant);

            Rig.ApplyPose(_final);
        }

        /// <summary>Clip de l'action, variantes comprises (intro par archétype, victoire poing levé / bras croisés).</summary>
        PoseClip ClipOf(MannequinAction key, int variant)
        {
            switch (key)
            {
                case MannequinAction.Intro:
                    return PoseLibrary.IntroFor(variant > 0 ? (Archetype)(variant - 1) : Rig.Look.Archetype);
                case MannequinAction.Victory:
                    return PoseLibrary.VictoryFor(variant > 0 ? variant : Rig.Look.DefaultVictoryVariant);
                default:
                    return PoseLibrary.ClipFor(key);
            }
        }

        // ------------------------------------------------------------------
        // Transitions
        // ------------------------------------------------------------------

        void BeginAction(MannequinAction next)
        {
            _from.CopyFrom(_base);
            _action = next;
            _actionTime = 0f;
            _transT = 0f;
            _transDur = TransitionSeconds(next);
        }

        /// <summary>Durée de fondu vers l'action (60 à 120 ms) : sèche pour les frappes et les réactions, plus douce pour le repos.</summary>
        static float TransitionSeconds(MannequinAction a)
        {
            switch (a)
            {
                case MannequinAction.Light1:
                case MannequinAction.Light2:
                case MannequinAction.Light3:
                case MannequinAction.Heavy:
                case MannequinAction.TechRush:
                case MannequinAction.Dash:
                case MannequinAction.Hit:
                case MannequinAction.GuardBroken:
                case MannequinAction.Knockdown:
                    return 0.06f;
                case MannequinAction.Guard:
                case MannequinAction.TechProjectile:
                case MannequinAction.TechZone:
                case MannequinAction.KO:
                case MannequinAction.GetUp:
                    return 0.09f;
                default:
                    return 0.12f;
            }
        }

        // ------------------------------------------------------------------
        // Locomotion : idle ↔ marche (4 directions) ↔ course
        // ------------------------------------------------------------------

        void EvaluateLocomotion(in AnimatorInput input, float dt, Pose result)
        {
            float f = input.LocalForward, r = input.LocalRight;
            float speed = Mathf.Sqrt(f * f + r * r);
            if (input.Action == MannequinAction.Walk && speed < WalkFullSpeed) { f = f * 0.01f + WalkFullSpeed; r *= 0.01f; speed = WalkFullSpeed; }
            else if (input.Action == MannequinAction.Run && speed < RunFullSpeed) { f = f * 0.01f + RunFullSpeed; r *= 0.01f; speed = RunFullSpeed; }

            _speedSm += (speed - _speedSm) * (1f - Mathf.Exp(-12f * dt));

            float walkW = _walkW = Smooth(WalkStartSpeed, WalkFullSpeed, _speedSm);
            float runW = Smooth(RunStartSpeed, RunFullSpeed, _speedSm);

            _idlePhase += dt / PoseLibrary.IdleLoop.Duration;
            _idlePhase -= Mathf.Floor(_idlePhase);
            PoseLibrary.IdleLoop.Evaluate(_idlePhase, result);
            if (walkW <= 0.001f) return;

            // La cadence suit la vitesse : un pas plus rapide en course, un peu plus lent quand on ralentit.
            float cycle = Mathf.Lerp(PoseLibrary.WalkForward.Duration, PoseLibrary.RunForward.Duration, runW);
            float speedFactor = Mathf.Clamp(_speedSm / Mathf.Lerp(WalkFullSpeed, RunFullSpeed, runW), 0.6f, 1.4f);
            _locoPhase += dt / cycle * speedFactor;
            _locoPhase -= Mathf.Floor(_locoPhase);

            // Blend des 4 directions : poids = composantes positives de la vitesse locale.
            float inv = speed > 1e-3f ? 1f / speed : 0f;
            float wF = Mathf.Max(0f, f * inv), wB = Mathf.Max(0f, -f * inv);
            float wR = Mathf.Max(0f, r * inv), wL = Mathf.Max(0f, -r * inv);
            float total = 0f;
            Accumulate(PoseLibrary.WalkForward, wF, _tmpA, ref total);
            Accumulate(PoseLibrary.WalkBack, wB, _tmpA, ref total);
            Accumulate(PoseLibrary.StrafeRight, wR, _tmpA, ref total);
            Accumulate(PoseLibrary.StrafeLeft, wL, _tmpA, ref total);
            if (total <= 0f) PoseLibrary.WalkForward.Evaluate(_locoPhase, _tmpA);

            if (runW > 0.001f)
            {
                PoseLibrary.RunForward.Evaluate(_locoPhase, _tmpB);
                float runMix = runW * (0.35f + 0.65f * wF);
                Pose.Blend(_tmpA, _tmpB, runMix, _tmpA);
            }
            Pose.Blend(result, _tmpA, walkW, result);
        }

        void Accumulate(PoseClip clip, float w, Pose acc, ref float total)
        {
            if (w <= 0.0005f) return;
            if (total <= 0f) { clip.Evaluate(_locoPhase, acc); total = w; return; }
            clip.Evaluate(_locoPhase, _tmpC);
            Pose.Blend(acc, _tmpC, w / (total + w), acc);
            total += w;
        }

        static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / Mathf.Max(1e-4f, b - a));
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------------
        // Pieds plantés : les couches additives bougent le bassin, l'IK garde les pieds où la pose de base les a mis
        // ------------------------------------------------------------------

        float FootLockWeight(MannequinAction key)
        {
            switch (key)
            {
                case MannequinAction.Idle: return 1f - _walkW;
                case MannequinAction.Dash:
                case MannequinAction.Knockdown:
                case MannequinAction.GetUp:
                case MannequinAction.KO:
                case MannequinAction.Walk:
                case MannequinAction.Run:
                    return 0f;
                default: return 1f;
            }
        }

        void CaptureFeet(Pose p)
        {
            for (int s = 0; s < 2; s++)
            {
                bool right = s == 1;
                _lockAnkle[s] = p.AnklePosition(right);
                _lockKnee[s] = p.KneePosition(right);
                _lockFoot[s] = p.FootRotation(right);
            }
        }

        void RestoreFeet(Pose p, float w)
        {
            for (int s = 0; s < 2; s++)
            {
                bool right = s == 1;
                Vector3 cur = p.AnklePosition(right);
                Vector3 target = w >= 0.999f ? _lockAnkle[s] : Vector3.Lerp(cur, _lockAnkle[s], w);
                Quaternion foot = w >= 0.999f ? _lockFoot[s] : Quaternion.Slerp(p.FootRotation(right), _lockFoot[s], w);
                Vector3 hint = _lockKnee[s] - (p.HipPosition(right) + target) * 0.5f;
                p.SolveLeg(right, target, foot, hint);
            }
        }

        // ------------------------------------------------------------------
        // Couches additives
        // ------------------------------------------------------------------

        static void Add(Pose p, MannequinJoint j, float pitch, float yaw, float roll)
        {
            // Composition dans le repère du parent (pré-multiplication) : l'ajout se superpose sans dépendre de la pose.
            p.Rot[(int)j] = Quaternion.Euler(pitch, yaw, roll) * p.Rot[(int)j];
        }

        void ApplyAdditive(in AnimatorInput input, MannequinAction key, float dt)
        {
            Pose p = _final;
            bool calm = key == MannequinAction.Idle || key == MannequinAction.Guard || key == MannequinAction.Intro
                        || key == MannequinAction.Victory || key == MannequinAction.Taunt;

            // Respiration : toujours présente, atténuée pendant les actions ; le bassin descend un peu à l'inspiration (genoux par l'IK).
            float breathW = calm ? 1f : (key == MannequinAction.UltimateCharge ? 0.6f : 0.12f);
            _breathPhase += dt * Mathf.PI * 2f * BreathHz;
            float b = Mathf.Sin(_breathPhase) * breathW;
            Add(p, MannequinJoint.Torso, b * BreathDegrees, 0f, 0f);
            Add(p, MannequinJoint.Head, -b * BreathDegrees * 0.6f, 0f, 0f);
            Add(p, MannequinJoint.ShoulderL, 0f, 0f, -b * 1.4f);
            Add(p, MannequinJoint.ShoulderR, 0f, 0f, b * 1.4f);
            p.PelvisOffset.y -= b * 0.003f;

            // Balancement du poids d'une jambe sur l'autre (repos, garde) : bassin déporté et incliné, buste qui compense.
            float swayW = key == MannequinAction.Idle ? 1f - _walkW : key == MannequinAction.Guard ? 0.5f : calm ? 0.6f : 0f;
            _swayPhase += dt * Mathf.PI * 2f * SwayHz;
            if (swayW > 0.001f)
            {
                float sw = Mathf.Sin(_swayPhase) * swayW;
                p.PelvisOffset.x += sw * 0.007f;
                p.PelvisOffset.y -= Mathf.Abs(sw) * 0.002f;
                Add(p, MannequinJoint.Pelvis, 0f, sw * 1.5f, -sw * 1.6f);
                Add(p, MannequinJoint.Torso, 0f, -sw * 1.2f, sw * 2.2f);
                Add(p, MannequinJoint.Head, 0f, 0f, -sw * 0.8f);
            }

            // Lean selon la vitesse locale (lissé), surtout en déplacement et en dash.
            _leanF += (input.LocalForward - _leanF) * (1f - Mathf.Exp(-10f * dt));
            _leanR += (input.LocalRight - _leanR) * (1f - Mathf.Exp(-10f * dt));
            float leanW = key == MannequinAction.Idle ? 1f : key == MannequinAction.Dash ? 0.5f : key == MannequinAction.Guard ? 0.25f : 0f;
            if (leanW > 0f)
            {
                float pitch = Mathf.Clamp(_leanF / 10f, -1f, 1f) * LeanDegrees * leanW;
                float roll = -Mathf.Clamp(_leanR / 10f, -1f, 1f) * LeanDegrees * 0.6f * leanW;   // roll négatif = penche à droite
                Add(p, MannequinJoint.Torso, pitch, 0f, roll);
                Add(p, MannequinJoint.Head, -pitch * 0.5f, 0f, -roll * 0.5f);
            }

            // Jambes repliées si les pieds quittent le sol (réservé au combat aérien).
            float airTarget = input.Grounded ? 0f : 1f;
            _air = Mathf.MoveTowards(_air, airTarget, dt * 8f);
            if (_air > 0.001f)
            {
                Add(p, MannequinJoint.HipL, -18f * _air, 0f, 0f);
                Add(p, MannequinJoint.HipR, -10f * _air, 0f, 0f);
                p.Rot[(int)MannequinJoint.KneeL] = p.Rot[(int)MannequinJoint.KneeL] * Quaternion.Euler(34f * _air, 0f, 0f);
                p.Rot[(int)MannequinJoint.KneeR] = p.Rot[(int)MannequinJoint.KneeR] * Quaternion.Euler(24f * _air, 0f, 0f);
                p.PelvisOffset.y += 0.05f * _air;
            }

            // Tremblement de charge (ultime, début du coup lourd).
            float tremor = key == MannequinAction.UltimateCharge ? 1f
                : key == MannequinAction.Heavy && _clipT > 0.12f && _clipT < 0.36f ? 0.6f : 0f;
            if (tremor > 0f)
            {
                _tremorClock += dt;
                float s1 = Mathf.Sin(_tremorClock * 63f), s2 = Mathf.Sin(_tremorClock * 79f + 1.3f);
                Add(p, MannequinJoint.Torso, s1 * 1.2f * tremor, s2 * 1.5f * tremor, 0f);
                Add(p, MannequinJoint.ShoulderL, s2 * 2f * tremor, 0f, 0f);
                Add(p, MannequinJoint.ShoulderR, s1 * 2f * tremor, 0f, 0f);
                p.PelvisOffset.x += s1 * 0.0025f * tremor;
            }

            // Secousse sur coup reçu + flash + coup du lapin (la tête part en arrière puis revient avec un petit rebond).
            if (input.HitImpulse > 0.001f)
            {
                float amp = input.HitImpulse * (input.HitWasBlocked ? 0.4f : 1f);
                if (amp > _hitAmp) _hitAmp = amp;
                _hitClock = 0f;
                _flashT = 0.14f;
                _flashColor = input.HitWasBlocked ? new Color(0.4f, 1f, 1f) : Color.white;
                _whipVel -= HeadWhipSpeed * amp;
            }
            if (_hitAmp > 0.002f)
            {
                _hitClock += dt;
                _hitAmp *= Mathf.Exp(-12f * dt);
                float s1 = Mathf.Sin(_hitClock * 70f), s2 = Mathf.Sin(_hitClock * 83f + 1f), s3 = Mathf.Sin(_hitClock * 57f + 2f);
                float d = HitShakeDegrees * _hitAmp;
                Add(p, MannequinJoint.Torso, -d * 0.8f + s1 * d * 0.4f, s2 * d * 0.5f, s3 * d * 0.4f);
                Add(p, MannequinJoint.Head, -d * 0.9f * s2, s1 * d * 0.7f, 0f);
                p.PelvisOffset.x += s2 * 0.012f * _hitAmp;
                p.PelvisOffset.z -= 0.018f * _hitAmp;
            }
            else _hitAmp = 0f;
            _whipVel += (-130f * _whip - 15f * _whipVel) * dt;
            _whip += _whipVel * dt;
            if (Mathf.Abs(_whip) > 0.05f || Mathf.Abs(_whipVel) > 0.5f)
            {
                Add(p, MannequinJoint.Neck, _whip * 0.35f, 0f, 0f);
                Add(p, MannequinJoint.Head, _whip, 0f, 0f);
            }
            else { _whip = 0f; _whipVel = 0f; }

            if (_flashT > 0f)
            {
                _flashT -= dt;
                Rig.SetFlash(_flashColor, Mathf.Clamp01(_flashT / 0.14f) * 0.8f);
            }
            else Rig.SetFlash(Color.white, 0f);

            // Traînée de dash.
            float trailTarget = key == MannequinAction.Dash ? 1f : 0f;
            _trail = Mathf.MoveTowards(_trail, trailTarget, dt * (trailTarget > _trail ? 12f : 5f));
            Rig.SetTrail(_trail);
        }

        // ------------------------------------------------------------------
        // Étirement de frappe (smear) pendant la fenêtre active
        // ------------------------------------------------------------------

        static float Bump(float t, float a, float peak, float b)
        {
            if (t <= a || t >= b) return 0f;
            return t < peak ? (t - a) / (peak - a) : 1f - (t - peak) / (b - peak);
        }

        void ApplySmear(MannequinAction key)
        {
            float t = _clipT, s = SmearAmount;
            float la = 0f, ra = 0f, ll = 0f, rl = 0f;
            switch (key)
            {
                case MannequinAction.Light1: la = s * Bump(t, 0.28f, 0.38f, 0.54f); break;
                case MannequinAction.Light2: ra = s * Bump(t, 0.28f, 0.38f, 0.54f); break;
                case MannequinAction.Light3: rl = s * 0.8f * Bump(t, 0.3f, 0.43f, 0.56f); break;
                case MannequinAction.Heavy: la = ra = s * 1.15f * Bump(t, 0.32f, 0.42f, 0.58f); break;
                case MannequinAction.TechRush: ra = s * 1.2f * Bump(t, 0.32f, 0.42f, 0.6f); break;
                case MannequinAction.TechProjectile: la = ra = s * 0.6f * Bump(t, 0.35f, 0.45f, 0.62f); break;
                case MannequinAction.TechZone: la = ra = s * 0.7f * Bump(t, 0.34f, 0.44f, 0.6f); break;
                case MannequinAction.UltimateRelease: la = ra = s * 0.5f * Bump(t, 0f, 0.12f, 0.35f); break;
            }
            Rig.SetSmear(la, ra, ll, rl);
        }

        // ------------------------------------------------------------------
        // Visage et mains
        // ------------------------------------------------------------------

        void UpdateFace(MannequinAction key, int variant, float dt)
        {
            MannequinExpression e;
            if (ExpressionOverride >= 0) e = (MannequinExpression)ExpressionOverride;
            else e = ExpressionFor(key, _clipT);

            // Clignement : seulement sur le visage neutre, toutes les 2,5 à 4,5 s, 0,12 s.
            if (e == MannequinExpression.Neutral && ExpressionOverride < 0)
            {
                if (_blinkLeft > 0f)
                {
                    _blinkLeft -= dt;
                    e = MannequinExpression.Blink;
                }
                else
                {
                    _blinkTimer -= dt;
                    if (_blinkTimer <= 0f)
                    {
                        _blinkLeft = 0.12f;
                        _blinkTimer = Random.Range(2.5f, 4.5f);
                        e = MannequinExpression.Blink;
                    }
                }
            }
            Rig.SetExpression(e);
        }

        /// <summary>Expression par défaut d'une action (t = progression du clip 0–1).</summary>
        public static MannequinExpression ExpressionFor(MannequinAction key, float t)
        {
            switch (key)
            {
                case MannequinAction.Dash:
                case MannequinAction.Guard:
                case MannequinAction.Light1:
                case MannequinAction.Light2:
                case MannequinAction.Light3:
                case MannequinAction.GetUp:
                case MannequinAction.UltimateCharge:
                case MannequinAction.Intro:
                    return MannequinExpression.Focus;
                case MannequinAction.Heavy:
                    return t >= 0.3f && t < 0.7f ? MannequinExpression.Shout : MannequinExpression.Focus;
                case MannequinAction.TechProjectile:
                case MannequinAction.TechZone:
                case MannequinAction.TechRush:
                    return t >= 0.36f && t < 0.72f ? MannequinExpression.Shout : MannequinExpression.Focus;
                case MannequinAction.UltimateRelease:
                    return MannequinExpression.Shout;
                case MannequinAction.Hit:
                case MannequinAction.GuardBroken:
                case MannequinAction.Knockdown:
                    return MannequinExpression.Pain;
                case MannequinAction.KO:
                    return t < 0.4f ? MannequinExpression.Pain : MannequinExpression.KO;
                case MannequinAction.Victory:
                case MannequinAction.Taunt:
                    return MannequinExpression.Smile;
                default:
                    return MannequinExpression.Neutral;
            }
        }

        void UpdateHands(MannequinAction key, int variant)
        {
            bool openL = false, openR = false;
            switch (key)
            {
                case MannequinAction.TechProjectile:
                case MannequinAction.TechZone:
                case MannequinAction.UltimateRelease:
                case MannequinAction.GuardBroken:
                case MannequinAction.Hit:
                case MannequinAction.Knockdown:
                case MannequinAction.KO:
                case MannequinAction.GetUp:
                    openL = openR = true;
                    break;
                case MannequinAction.Taunt:
                    openL = true;
                    break;
                case MannequinAction.Intro:
                {
                    Archetype arch = variant > 0 ? (Archetype)(variant - 1) : Rig.Look.Archetype;
                    if (arch == Archetype.Zoneur || arch == Archetype.Technique) openL = openR = true;
                    else if (arch == Archetype.Polyvalent) openL = true;
                    break;
                }
            }
            Rig.SetHandShape(false, openL ? MannequinHand.Open : MannequinHand.Fist);
            Rig.SetHandShape(true, openR ? MannequinHand.Open : MannequinHand.Fist);
        }
    }
}
