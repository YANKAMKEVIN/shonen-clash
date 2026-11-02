using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Implémente <see cref="IFighterAnimator"/> pour un modèle Mixamo (<see cref="MixamoRig"/>) avec l'API Playables, sans
    /// AnimatorController : un <see cref="PlayableGraph"/> en mise à jour manuelle, un <see cref="AnimationMixerPlayable"/> à
    /// deux entrées pour le fondu (entrée courante qui monte, précédente qui descend) et deux <see cref="AnimationClipPlayable"/>
    /// par clip (un par entrée, pour pouvoir fondre un clip vers lui-même : jab → direct sur Punch1).
    ///
    /// Le temps de chaque clip est fixé par l'animateur à chaque frame (SetTime), puis le graphe est évalué (Evaluate(0)) :
    /// - actions pilotées par la progression du noyau (coups, techniques) : position = <see cref="MixamoClipTiming.ProgressToClip"/>,
    ///   le contact du clip coïncide avec le début de la fenêtre active ;
    /// - réactions (coup reçu, chute, relevée, K.O.) : horloge de l'action, durée calée sur le noyau, puis pose figée ;
    /// - locomotion : repos / marche / course en boucle selon la vitesse locale (hystérésis), cadence proportionnelle à la
    ///   vitesse, marche arrière = clip joué à l'envers, pas latéral = corps tourné jusqu'à 45° vers le déplacement.
    ///
    /// Gel et ralenti du ressenti : <c>FighterController</c> passe dt × <c>FeelDirector.VisualScale</c> et n'appelle pas
    /// <see cref="Apply"/> pendant un gel ; le graphe n'avance que de ce dt (mode manuel), la pose est donc figée ou ralentie.
    /// Après l'évaluation, des couches additives tournent quelques os (lean, secousse et coup du lapin sur coup reçu,
    /// tremblement de charge, vacillement de garde brisée) ; l'évaluation suivante les écrase, rien ne s'accumule.
    /// Aucune allocation par frame après la construction.
    /// </summary>
    public sealed class MixamoAnimator : MonoBehaviour, IFighterAnimator
    {
        /// <summary>
        /// Chaque personnage du roster a désormais son modèle (<c>Resources/Characters/&lt;id&gt;/</c>). Vrai (défaut) = un id sans
        /// modèle à lui (perso hors roster, test) prend le Y Bot de <c>kevin</c>, teinté par son look ; faux = mannequin procédural.
        /// </summary>
        public static bool UseForAll = true;

        [Header("Locomotion (m/s)")]
        [Tooltip("Vitesse lissée à partir de laquelle on quitte le repos (et seuil de retour, plus bas).")]
        public float WalkStartSpeed = 0.35f;
        public float WalkStopSpeed = 0.2f;
        [Tooltip("Passage marche → course (et retour, plus bas).")]
        public float RunStartSpeed = 3.2f;
        public float RunStopSpeed = 2.6f;
        [Tooltip("Vitesse au sol des clips à cadence 1 (marche Mixamo sur place ≈ 1,5 m/s, course ≈ 4,6 m/s).")]
        public float WalkReferenceSpeed = 1.5f;
        public float RunReferenceSpeed = 4.6f;
        [Tooltip("Rotation maximale du corps vers un déplacement latéral (pas de clip de pas chassé).")]
        public float StrafeYawDegrees = 45f;

        [Header("Couches additives")]
        public float LeanDegrees = 5f;
        public float DashLeanDegrees = 15f;
        public float HitShakeDegrees = 6f;
        [Tooltip("Coup du lapin sur coup reçu (degrés par seconde initiaux).")]
        public float HeadWhipSpeed = 260f;
        public float FlashSeconds = 0.14f;

        [Header("Visage (tête du mannequin posée, MixamoRig.Kit)")]
        [Tooltip("Expressions et clignements automatiques d'après l'action (mêmes règles que le mannequin).")]
        public bool AutoFace = true;
        [Tooltip("Expression imposée (-1 = automatique) : gros plans de l'aperçu.")]
        public int ExpressionOverride = -1;

        public MixamoRig Rig { get; private set; }
        public MannequinAction CurrentAction => _action;
        /// <summary>Clip de l'entrée courante du mélangeur.</summary>
        public MixamoClip CurrentClip => (MixamoClip)_slots[_cur].Clip;
        /// <summary>Temps normalisé (0–1) du clip courant.</summary>
        public float CurrentClipTime => _slots[_cur].Time;

        struct Slot
        {
            public int Clip;      // -1 = vide
            public float Time;    // temps normalisé du clip
            public float Rate;    // vitesse normalisée par seconde (boucles), 0 = figé
            public bool Loop;
        }

        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        AnimationClipPlayable[,] _playables;
        float[] _lengths;
        readonly Slot[] _slots = new Slot[2];
        int _cur;
        float _fadeT, _fadeDur;

        MannequinAction _action = (MannequinAction)(-1);
        MixamoClipTiming _timing;
        float _actionTime;
        float _lastProgress = -1f;
        bool _dodging;

        // Locomotion : 0 repos, 1 marche, 2 course ; sens (1 avant, -1 arrière).
        int _locoState, _locoDir = 1, _locoClip = -1;
        float _speedSm, _yaw, _leanF, _leanR;

        // Additifs.
        float _hitAmp, _hitClock, _whip, _whipVel, _tremorClock, _dazeClock;
        float _flashT;
        Color _flashColor = Color.white;
        float _blinkTimer = 2.5f, _blinkLeft;

        /// <summary>Ajoute l'animateur au nœud du rig et construit le graphe (une fois).</summary>
        public static MixamoAnimator Attach(MixamoRig rig)
        {
            if (rig == null || rig.ClipSet == null || rig.Animator == null) return null;
            var a = rig.gameObject.AddComponent<MixamoAnimator>();
            a.Build(rig);
            return a;
        }

        void Build(MixamoRig rig)
        {
            Rig = rig;
            MixamoClipSet set = rig.ClipSet;
            _graph = PlayableGraph.Create(rig.name + "_Mixamo");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Animation", rig.Animator);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            output.SetSourcePlayable(_mixer);

            _playables = new AnimationClipPlayable[2, MixamoClipSet.ClipCount];
            _lengths = new float[MixamoClipSet.ClipCount];
            for (int c = 0; c < MixamoClipSet.ClipCount; c++)
            {
                AnimationClip clip = set.Get((MixamoClip)c);
                _lengths[c] = clip != null ? Mathf.Max(0.05f, clip.length) : 1f;
                if (clip == null) continue;
                for (int s = 0; s < 2; s++)
                {
                    AnimationClipPlayable p = AnimationClipPlayable.Create(_graph, clip);
                    p.SetApplyFootIK(true);
                    p.SetApplyPlayableIK(false);
                    _playables[s, c] = p;
                }
            }
            _slots[0].Clip = _slots[1].Clip = -1;
            _graph.Play();
            // Pose de repos dès la première image (pas de pose en T visible avant le premier Apply).
            Connect(0, (int)MixamoClip.Idle, 0f, 1f / _lengths[(int)MixamoClip.Idle], true);
            _cur = 0;
            _mixer.SetInputWeight(0, 1f);
            _fadeT = _fadeDur = 0f;
            SetPlayableTimes();
            _graph.Evaluate(0f);
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        // ------------------------------------------------------------------ boucle

        public void Apply(in AnimatorInput input, float dt)
        {
            if (Rig == null || !_graph.IsValid()) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);

            MannequinAction a = input.Action;
            bool locomotion = a == MannequinAction.Idle || a == MannequinAction.Walk || a == MannequinAction.Run;
            MannequinAction key = locomotion ? MannequinAction.Idle : a;

            bool restart = key != _action;
            if (!restart && !locomotion && input.ActionProgress >= 0f && input.ActionProgress < _lastProgress - 0.4f) restart = true;   // même coup relancé
            if (!restart && key == MannequinAction.Hit && input.HitImpulse > 0.01f) restart = true;                                    // second coup pendant la stun
            _lastProgress = input.ActionProgress;
            if (restart) BeginAction(key, in input);
            _actionTime += dt;

            if (locomotion) UpdateLocomotion(in input, dt);
            else UpdateAction(in input, dt);

            // Fondu entre les deux entrées.
            float w = 1f;
            if (_fadeT < _fadeDur)
            {
                _fadeT += dt;
                float u = Mathf.Clamp01(_fadeT / _fadeDur);
                w = u * u * (3f - 2f * u);
            }
            int prev = 1 - _cur;
            if (w >= 1f && _slots[prev].Clip >= 0) Disconnect(prev);
            _mixer.SetInputWeight(_cur, w);
            if (_slots[prev].Clip >= 0)
            {
                _mixer.SetInputWeight(prev, 1f - w);
                AdvanceFree(prev, dt);
            }

            SetPlayableTimes();
            UpdateYaw(key, dt);
            _graph.Evaluate(0f);
            ApplyAdditive(in input, key, dt);
            if (Rig.Kit != null && (AutoFace || ExpressionOverride >= 0)) UpdateFace(in input, key, dt);
        }

        // ------------------------------------------------------------------ actions

        void BeginAction(MannequinAction key, in AnimatorInput input)
        {
            _action = key;
            _actionTime = 0f;
            // Dash : esquive en retrait si le déplacement s'écarte de plus de 60° de l'avant, course accélérée sinon.
            bool sideOrBack = false;
            if (key == MannequinAction.Dash)
            {
                float f = input.LocalForward, r = input.LocalRight;
                float sp = Mathf.Sqrt(f * f + r * r);
                sideOrBack = sp > 0.5f && f < 0.5f * sp;
            }
            _timing = MixamoClipMap.For(key, sideOrBack);
            // Clip ajouté absent du jeu de clips (ancien ClipSet) : ancien mappage.
            if (_timing.Mode != MixamoPlayback.Locomotion && !HasClip((int)_timing.Clip)) _timing = MixamoClipMap.Fallback(key);
            _dodging = key == MannequinAction.Dash && _timing.Clip == MixamoClip.Dodge;
            if (_timing.Mode == MixamoPlayback.Locomotion)
            {
                _locoClip = -1;   // la locomotion choisit son clip à la prochaine mise à jour
                return;
            }
            int clip = Available((int)_timing.Clip);
            float len = _lengths[clip];
            bool loop = _timing.Mode == MixamoPlayback.Loop;
            float start = _timing.Mode == MixamoPlayback.Freeze ? _timing.Contact : _timing.Start;
            CrossFade(clip, start, loop ? _timing.Speed / len : 0f, loop, _timing.Transition);
        }

        void UpdateAction(in AnimatorInput input, float dt)
        {
            int clip = _slots[_cur].Clip;
            if (clip < 0) return;
            float len = _lengths[clip];
            switch (_timing.Mode)
            {
                case MixamoPlayback.Progress:
                    _slots[_cur].Time = input.ActionProgress >= 0f ? _timing.ProgressToClip(input.ActionProgress)
                        : _timing.ClockToClip(_actionTime, len);
                    break;
                case MixamoPlayback.Clock:
                    _slots[_cur].Time = _timing.ClockToClip(_actionTime, len);
                    break;
                case MixamoPlayback.Freeze:
                    _slots[_cur].Time = _timing.Contact;
                    break;
                case MixamoPlayback.Loop:
                    if (_action == MannequinAction.Dash)
                    {
                        // Dash en arrière : course jouée à l'envers (le corps recule, penché en arrière par le lean).
                        float f = input.LocalForward, r = input.LocalRight;
                        float sp = Mathf.Sqrt(f * f + r * r);
                        float sign = sp > 0.5f && f < -0.2f * sp ? -1f : 1f;
                        _slots[_cur].Rate = sign * _timing.Speed / len;
                    }
                    AdvanceFree(_cur, dt);
                    break;
            }
        }

        // ------------------------------------------------------------------ locomotion

        void UpdateLocomotion(in AnimatorInput input, float dt)
        {
            float f = input.LocalForward, r = input.LocalRight;
            float speed = Mathf.Sqrt(f * f + r * r);
            if (input.Action == MannequinAction.Walk && speed < WalkReferenceSpeed) { f = WalkReferenceSpeed; r = 0f; speed = f; }
            else if (input.Action == MannequinAction.Run && speed < RunReferenceSpeed) { f = RunReferenceSpeed; r = 0f; speed = f; }
            _speedSm += (speed - _speedSm) * (1f - Mathf.Exp(-12f * dt));

            // Hystérésis repos / marche / course.
            int state = _locoState;
            if (state == 0 && _speedSm > WalkStartSpeed) state = 1;
            if (state >= 1 && _speedSm < WalkStopSpeed) state = 0;
            if (state == 1 && _speedSm > RunStartSpeed) state = 2;
            if (state == 2 && _speedSm < RunStopSpeed) state = 1;

            // Sens : en arrière au-delà d'environ 100° du regard (le pas latéral reste « en avant », corps tourné).
            int dir = _locoDir;
            if (speed > 0.15f)
            {
                float cos = f / speed;
                if (cos < -0.2f) dir = -1;
                else if (cos > 0f) dir = 1;
            }

            int clip = state == 0 ? (int)MixamoClip.Idle : state == 1 ? (int)MixamoClip.Walk : (int)MixamoClip.Run;
            clip = Available(clip);
            float len = _lengths[clip];
            float rate;
            if (state == 0) rate = 1f / len;
            else
            {
                float reference = state == 1 ? WalkReferenceSpeed : RunReferenceSpeed;
                float cadence = Mathf.Clamp(_speedSm / reference, state == 1 ? 0.6f : 0.75f, state == 1 ? 2.2f : 1.45f);
                rate = dir * cadence / len;
            }

            if (clip != _locoClip || (state > 0 && dir != _locoDir) || _slots[_cur].Clip != clip)
            {
                // Marche ↔ course : on garde la phase du pas ; depuis le repos ou une action, on part du début du cycle.
                bool keepPhase = _locoClip >= 0 && state > 0 && _locoState > 0 && dir == _locoDir;
                float start = keepPhase ? _slots[_cur].Time : 0f;
                float fade = _locoClip < 0 ? _timing.Transition : 0.1f;
                CrossFade(clip, start, rate, true, fade);
                _locoClip = clip;
            }
            _slots[_cur].Rate = rate;
            AdvanceFree(_cur, dt);
            _locoState = state;
            _locoDir = dir;
        }

        /// <summary>
        /// Rotation du modèle autour de la verticale (pas latéral et dash de côté) : le combattant garde son regard de gameplay,
        /// seul le corps visuel pivote vers le déplacement, puis revient de face hors locomotion.
        /// </summary>
        void UpdateYaw(MannequinAction key, float dt)
        {
            float target = 0f;
            bool moving = (key == MannequinAction.Idle && _locoState > 0) || key == MannequinAction.Dash;
            float f = _leanF, r = _leanR;
            if (moving && f * f + r * r > 0.04f)
            {
                float ang = Mathf.Atan2(r, f) * Mathf.Rad2Deg;           // 0 = avant, 90 = droite, ±180 = arrière
                if (_dodging)
                {
                    // Esquive en retrait : le dos du corps visuel est tourné vers le déplacement (60° au plus).
                    float back = ang > 0f ? ang - 180f : ang + 180f;
                    target = Mathf.Clamp(back, -60f, 60f);
                }
                else
                {
                    if (ang > 100f) ang -= 180f;                          // arrière : clip à l'envers, corps tourné vers le côté
                    else if (ang < -100f) ang += 180f;
                    target = Mathf.Clamp(ang, -StrafeYawDegrees, StrafeYawDegrees);
                }
            }
            _yaw += (target - _yaw) * (1f - Mathf.Exp(-(moving ? 10f : 14f) * dt));
            if (Mathf.Abs(_yaw) < 0.05f && target == 0f) _yaw = 0f;
            Rig.ModelRoot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        // ------------------------------------------------------------------ mélangeur

        bool HasClip(int clip) => clip >= 0 && clip < MixamoClipSet.ClipCount && _playables[0, clip].IsValid();

        int Available(int clip)
        {
            if (clip >= 0 && _playables[0, clip].IsValid()) return clip;
            return (int)MixamoClip.Idle;
        }

        void CrossFade(int clip, float startTime, float rate, bool loop, float fade)
        {
            int next = 1 - _cur;
            // Fondu interrompu : l'entrée qui descendait est remplacée (petit saut possible, comme une transition coupée).
            Connect(next, clip, startTime, rate, loop);
            _cur = next;
            _fadeT = 0f;
            _fadeDur = Mathf.Max(0f, fade);
            if (_fadeDur <= 0f)
            {
                Disconnect(1 - _cur);
                _mixer.SetInputWeight(_cur, 1f);
            }
        }

        void Connect(int slot, int clip, float time, float rate, bool loop)
        {
            if (_mixer.GetInput(slot).IsValid()) _graph.Disconnect(_mixer, slot);
            if (!_playables[slot, clip].IsValid()) { _slots[slot].Clip = -1; return; }
            _graph.Connect(_playables[slot, clip], 0, _mixer, slot);
            _mixer.SetInputWeight(slot, 0f);
            _slots[slot].Clip = clip;
            _slots[slot].Time = time;
            _slots[slot].Rate = rate;
            _slots[slot].Loop = loop;
        }

        void Disconnect(int slot)
        {
            if (_slots[slot].Clip < 0) return;
            if (_mixer.GetInput(slot).IsValid()) _graph.Disconnect(_mixer, slot);
            _mixer.SetInputWeight(slot, 0f);
            _slots[slot].Clip = -1;
        }

        void AdvanceFree(int slot, float dt)
        {
            float t = _slots[slot].Time + _slots[slot].Rate * dt;
            if (_slots[slot].Loop) t -= Mathf.Floor(t);
            else t = Mathf.Clamp01(t);
            _slots[slot].Time = t;
        }

        void SetPlayableTimes()
        {
            for (int s = 0; s < 2; s++)
            {
                int c = _slots[s].Clip;
                if (c < 0) continue;
                // Juste avant la fin pour un clip non bouclé : à exactement 1, certains clips repartent sur leur première image.
                float t = _slots[s].Loop ? _slots[s].Time : Mathf.Min(_slots[s].Time, 0.999f);
                _playables[s, c].SetTime(t * _lengths[c]);
            }
        }

        // ------------------------------------------------------------------ visage (tête posée)

        /// <summary>
        /// Expression du visage posé, mêmes règles que le mannequin (<see cref="MannequinAnimator.ExpressionFor"/> : concentré sur les
        /// coups, cri sur la frappe lourde et les techniques, grimace sur coup reçu, K.O., sourire de victoire) et clignement sur le
        /// visage neutre toutes les 2,5 à 4,5 s. Progression : celle du noyau, sinon l'horloge de l'action.
        /// </summary>
        void UpdateFace(in AnimatorInput input, MannequinAction key, float dt)
        {
            MannequinExpression e;
            if (ExpressionOverride >= 0) e = (MannequinExpression)ExpressionOverride;
            else
            {
                float t = input.ActionProgress >= 0f ? input.ActionProgress
                    : _timing.Seconds > 0f ? Mathf.Clamp01(_actionTime / _timing.Seconds)
                    : _slots[_cur].Time;
                e = MannequinAnimator.ExpressionFor(key, t);
                if (e == MannequinExpression.Neutral)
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
            }
            Rig.SetExpression(e);
        }

        // ------------------------------------------------------------------ couches additives (après l'évaluation)

        void ApplyAdditive(in AnimatorInput input, MannequinAction key, float dt)
        {
            Transform model = Rig.ModelRoot;
            Vector3 right = model.right, fwd = model.forward;

            // Lean selon la vitesse locale (lissée) : léger en locomotion (les clips penchent déjà), franc pendant le dash.
            _leanF += (input.LocalForward - _leanF) * (1f - Mathf.Exp(-10f * dt));
            _leanR += (input.LocalRight - _leanR) * (1f - Mathf.Exp(-10f * dt));
            float leanW = key == MannequinAction.Idle ? LeanDegrees : key == MannequinAction.Dash ? (_dodging ? LeanDegrees : DashLeanDegrees)
                : key == MannequinAction.Guard ? LeanDegrees * 0.4f : 0f;
            if (leanW > 0f)
            {
                // Le corps est déjà tourné vers le déplacement (UpdateYaw) : on penche dans le repère du modèle.
                float yawRad = _yaw * Mathf.Deg2Rad;
                float c = Mathf.Cos(yawRad), s = Mathf.Sin(yawRad);
                float mf = _leanF * c - _leanR * s, mr = _leanF * s + _leanR * c;   // vitesse exprimée dans le repère du modèle
                float pitch = Mathf.Clamp(mf / 10f, -1f, 1f) * leanW;
                float roll = -Mathf.Clamp(mr / 10f, -1f, 1f) * leanW * 0.6f;
                Rotate(Rig.Spine, right, pitch * 0.6f);
                Rotate(Rig.Chest, right, pitch * 0.4f);
                Rotate(Rig.Spine, fwd, roll);
            }

            // Tremblement : charge d'ultime, armé du coup lourd ; vacillement lent de la garde brisée.
            float tremor = key == MannequinAction.UltimateCharge ? 1f
                : key == MannequinAction.Heavy && input.ActionProgress >= 0f && input.ActionProgress < MannequinActionMapper.StartupEnd ? 0.6f : 0f;
            if (tremor > 0f)
            {
                _tremorClock += dt;
                float s1 = Mathf.Sin(_tremorClock * 63f), s2 = Mathf.Sin(_tremorClock * 79f + 1.3f);
                Rotate(Rig.Spine, right, s1 * 1.3f * tremor);
                Rotate(Rig.Chest, Vector3.up, s2 * 1.6f * tremor);
                if (Rig.Head != null) Rotate(Rig.Head, right, s2 * 0.8f * tremor);
            }
            if (key == MannequinAction.GuardBroken)
            {
                _dazeClock += dt;
                float sw = Mathf.Sin(_dazeClock * 4.2f), sw2 = Mathf.Sin(_dazeClock * 2.7f + 0.8f);
                Rotate(Rig.Spine, fwd, sw * 5f);
                Rotate(Rig.Spine, right, 4f + sw2 * 2.5f);
                if (Rig.Head != null) Rotate(Rig.Head, fwd, -sw * 6f);
            }
            else _dazeClock = 0f;

            // Secousse sur coup reçu + flash + coup du lapin (comme le mannequin).
            if (input.HitImpulse > 0.001f)
            {
                float amp = input.HitImpulse * (input.HitWasBlocked ? 0.4f : 1f);
                if (amp > _hitAmp) _hitAmp = amp;
                _hitClock = 0f;
                _flashT = FlashSeconds;
                _flashColor = input.HitWasBlocked ? new Color(0.4f, 1f, 1f) : Color.white;
                _whipVel -= HeadWhipSpeed * amp;
            }
            if (_hitAmp > 0.002f)
            {
                _hitClock += dt;
                _hitAmp *= Mathf.Exp(-12f * dt);
                float s1 = Mathf.Sin(_hitClock * 70f), s2 = Mathf.Sin(_hitClock * 83f + 1f), s3 = Mathf.Sin(_hitClock * 57f + 2f);
                float d = HitShakeDegrees * _hitAmp;
                Rotate(Rig.Spine, right, -d * 0.8f + s1 * d * 0.4f);
                Rotate(Rig.Spine, Vector3.up, s2 * d * 0.5f);
                Rotate(Rig.Spine, fwd, s3 * d * 0.4f);
                if (Rig.Head != null) Rotate(Rig.Head, Vector3.up, s1 * d * 0.7f);
            }
            else _hitAmp = 0f;
            _whipVel += (-130f * _whip - 15f * _whipVel) * dt;
            _whip += _whipVel * dt;
            if (Mathf.Abs(_whip) > 0.05f || Mathf.Abs(_whipVel) > 0.5f)
            {
                // Angle négatif autour de l'axe droit = tête rejetée en arrière.
                if (Rig.Neck != null) Rotate(Rig.Neck, right, _whip * 0.35f);
                if (Rig.Head != null) Rotate(Rig.Head, right, _whip);
            }
            else { _whip = 0f; _whipVel = 0f; }

            if (_flashT > 0f)
            {
                _flashT -= dt;
                Rig.SetFlash(_flashColor, Mathf.Clamp01(_flashT / FlashSeconds) * 0.8f);
            }
            else Rig.SetFlash(Color.white, 0f);
        }

        /// <summary>Tourne un os autour d'un axe monde (degrés) ; positif autour de l'axe droit = penché en avant.</summary>
        static void Rotate(Transform bone, Vector3 worldAxis, float degrees)
        {
            if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(degrees, worldAxis) * bone.rotation;
        }
    }
}
