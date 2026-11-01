using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Pilote un <see cref="MannequinRig"/> à partir d'un <see cref="AnimatorInput"/> : choix du clip, blend entre la pose courante
    /// et la pose cible (transition courte de 60 à 120 ms), locomotion à 4 directions blendées selon la vitesse locale,
    /// puis couches additives (respiration, lean selon la vitesse, secousse sur coup reçu, tremblement de charge, jambes repliées en l'air).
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
        public float LeanDegrees = 10f;
        public float HitShakeDegrees = 7f;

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
        float _transT, _transDur;

        float _idlePhase, _locoPhase, _speedSm;
        float _leanF, _leanR;
        float _breathPhase;
        float _hitAmp, _hitClock;
        float _flashT;
        Color _flashColor;
        float _trail;
        float _air;
        float _tremorClock;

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
            if (key == MannequinAction.Idle) EvaluateLocomotion(in input, dt, _target);
            else
            {
                PoseClip clip = PoseLibrary.ClipFor(key);
                float t = input.ActionProgress >= 0f ? input.ActionProgress : (clip.Duration > 0f ? _actionTime / clip.Duration : 1f);
                clip.Evaluate(t, _target);
            }

            // --- Transition ------------------------------------------------
            if (_transT < _transDur)
            {
                _transT += dt;
                Pose.Blend(_from, _target, Easing.Apply(Ease.InOut, _transT / _transDur), _base);
            }
            else _base.CopyFrom(_target);

            // --- Couches additives -------------------------------------------
            _final.CopyFrom(_base);
            ApplyAdditive(in input, key, dt);

            Rig.ApplyPose(_final);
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

            float walkW = Smooth(WalkStartSpeed, WalkFullSpeed, _speedSm);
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
            bool calm = key == MannequinAction.Idle || key == MannequinAction.Guard;

            // Respiration : toujours présente, atténuée pendant les actions.
            float breathW = calm ? 1f : (key == MannequinAction.Victory || key == MannequinAction.UltimateCharge ? 0.6f : 0.12f);
            _breathPhase += dt * Mathf.PI * 2f * BreathHz;
            float b = Mathf.Sin(_breathPhase) * breathW;
            Add(p, MannequinJoint.Torso, b * BreathDegrees, 0f, 0f);
            Add(p, MannequinJoint.Head, -b * BreathDegrees * 0.6f, 0f, 0f);
            Add(p, MannequinJoint.ShoulderL, 0f, 0f, -b * 1.2f);
            Add(p, MannequinJoint.ShoulderR, 0f, 0f, b * 1.2f);
            p.PelvisOffset.y += b * 0.0035f;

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
                : key == MannequinAction.Heavy && input.ActionProgress > 0.12f && input.ActionProgress < 0.36f ? 0.6f : 0f;
            if (tremor > 0f)
            {
                _tremorClock += dt;
                float s1 = Mathf.Sin(_tremorClock * 63f), s2 = Mathf.Sin(_tremorClock * 79f + 1.3f);
                Add(p, MannequinJoint.Torso, s1 * 1.2f * tremor, s2 * 1.5f * tremor, 0f);
                Add(p, MannequinJoint.ShoulderL, s2 * 2f * tremor, 0f, 0f);
                Add(p, MannequinJoint.ShoulderR, s1 * 2f * tremor, 0f, 0f);
                p.PelvisOffset.x += s1 * 0.0025f * tremor;
            }

            // Secousse sur coup reçu + flash.
            if (input.HitImpulse > 0.001f)
            {
                float amp = input.HitImpulse * (input.HitWasBlocked ? 0.4f : 1f);
                if (amp > _hitAmp) _hitAmp = amp;
                _hitClock = 0f;
                _flashT = 0.14f;
                _flashColor = input.HitWasBlocked ? new Color(0.4f, 1f, 1f) : Color.white;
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
    }
}
