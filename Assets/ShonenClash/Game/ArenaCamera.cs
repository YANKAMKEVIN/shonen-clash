using ShonenClash.Game.Combat;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShonenClash.Game
{
    /// <summary>
    /// Caméra « derrière le joueur, lock sur la cible » : un rig calculé chaque frame, suivi par Cinemachine
    /// pour l'amortissement. Recule légèrement quand les combattants s'éloignent ou qu'un projectile est en vol
    /// (<see cref="ProjectileFocus"/>). Les plans d'ultime sont une seconde caméra Cinemachine prioritaire
    /// (voir <c>Combat/UltimateDirector</c>) : le cerveau fond de l'une à l'autre.
    ///
    /// Ressenti (<see cref="FeelDirector"/>, réglages dans <see cref="FeelSettings"/>) :
    /// - plans scénarisés du rig : travelling d'intro de manche (<see cref="PlayIntro"/>, d'un combattant à l'autre pendant
    ///   « PRÊT ? », retour au cadrage de combat sur « COMBAT ! ») et orbite lente de victoire (<see cref="PlayVictory"/>) ;
    /// - effets appliqués à la caméra Unity juste avant son rendu (<c>RenderPipelineManager.beginCameraRendering</c>), donc
    ///   après Cinemachine, puis annulés après le rendu : secousse amortie (<see cref="AddShake"/>, bruit de Perlin, valable
    ///   aussi pendant les plans d'ultime), gel du cadrage pendant un hit-stop, zoom de K.O. (<see cref="KoZoom"/>).
    ///   Cinemachine ne voit jamais ces décalages : pas de conflit avec son amortissement.
    /// </summary>
    [DefaultExecutionOrder(-10)]   // le rig est placé avant le LateUpdate du CinemachineBrain
    public sealed class ArenaCamera : MonoBehaviour
    {
        public Transform Player;
        public Transform Target;
        public float Distance = 5.0f;
        public float Height = 2.6f;
        public float Side = 2.2f;
        /// <summary>Vrai tant qu'un projectile est en vol : recul et cadrage plus large (mis à jour par MatchManager).</summary>
        public bool ProjectileFocus;

        public Camera Camera { get; private set; }
        public CinemachineBrain Brain { get; private set; }
        public CinemachineCamera ArenaCm { get; private set; }

        Transform _rig, _look;
        Vector3 _lastForward = Vector3.forward;
        float _focus;

        // Plans scénarisés du rig.
        enum Shot { Combat, Intro, Victory }
        const float CombatFov = 60f;
        Shot _shot = Shot.Combat;
        float _shotTime, _shotDuration;
        float _orbitAngle;
        Transform _victor;
        float _victorHeight = 1.8f;
        float _fov = CombatFov;

        // Effets de rendu (secousse, gel, zoom).
        float _trauma;
        float _noiseTime;
        float _koZoomTime = -1f;
        bool _applied;
        Vector3 _savedPos, _lastPos;
        Quaternion _savedRot, _lastRot;
        float _savedFov;
        bool _hasLast;

        /// <summary>Plan scénarisé en cours (intro ou victoire), pour l'autotest.</summary>
        public bool IsPlayingShot => _shot != Shot.Combat;

        public static ArenaCamera Create(Transform player, Transform target)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            var brain = camGo.AddComponent<CinemachineBrain>();
            // Fondu court entre la caméra de combat et les plans d'ultime ; temps réel pour ne pas subir le ralenti.
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.3f);
            brain.IgnoreTimeScale = true;

            var root = new GameObject("ArenaCamera");
            var arena = root.AddComponent<ArenaCamera>();
            arena.Camera = cam;
            arena.Brain = brain;
            arena.Player = player;
            arena.Target = target;
            arena._rig = new GameObject("CameraRig").transform;
            arena._look = new GameObject("CameraLook").transform;
            arena._rig.SetParent(root.transform, false);
            arena._look.SetParent(root.transform, false);
            arena.UpdateRig(0f);

            var cmGo = new GameObject("CM Arena");
            var cm = cmGo.AddComponent<CinemachineCamera>();
            cm.Follow = arena._rig;
            cm.LookAt = arena._look;
            cm.Lens.FieldOfView = CombatFov;
            cm.Priority = 10;
            var follow = cmGo.AddComponent<CinemachineFollow>();
            follow.FollowOffset = Vector3.zero;
            follow.TrackerSettings.BindingMode = BindingMode.WorldSpace;
            follow.TrackerSettings.PositionDamping = new Vector3(0.2f, 0.25f, 0.2f);
            var composer = cmGo.AddComponent<CinemachineRotationComposer>();
            composer.Damping = new Vector2(0.15f, 0.15f);
            cmGo.transform.position = arena._rig.position;
            cmGo.transform.LookAt(arena._look.position);
            camGo.transform.SetPositionAndRotation(cmGo.transform.position, cmGo.transform.rotation);
            arena.ArenaCm = cm;
            return arena;
        }

        /// <summary>Change le joueur suivi (client PvP : le joueur local est B).</summary>
        public void SetTargets(Transform player, Transform target)
        {
            Player = player;
            Target = target;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
        }

        void LateUpdate()
        {
            // Temps réel, sauf en pause (Time.timeScale = 0) : les plans et la secousse s'arrêtent avec le jeu.
            float dt = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
            UpdateEffects(dt);
            UpdateRig(dt);
        }

        // ------------------------------------------------------------------ API du ressenti

        /// <summary>Ajoute du « trauma » de secousse (0..1) ; <paramref name="cap"/> borne le cumul (secousse entretenue).</summary>
        public void AddShake(float trauma, float cap = 1f)
        {
            if (trauma <= 0f) return;
            float limit = Mathf.Clamp(cap, 0.01f, 1f);
            if (_trauma >= limit) return;
            _trauma = Mathf.Min(limit, _trauma + trauma);
        }

        /// <summary>Zoom léger sur K.O. (entrée, maintien pendant le ralenti, sortie).</summary>
        public void KoZoom() { _koZoomTime = 0f; }

        /// <summary>Travelling d'intro de manche pendant <paramref name="seconds"/> s (interrompu par <see cref="EndIntro"/>).</summary>
        public void PlayIntro(float seconds)
        {
            _shot = Shot.Intro;
            _shotTime = 0f;
            _shotDuration = Mathf.Max(0.3f, seconds);
            // Coupe franche vers le premier plan (pas de glissé amorti depuis le cadrage de combat).
            if (ArenaCm != null) ArenaCm.PreviousStateIsValid = false;
        }

        /// <summary>Fin du plan d'intro (« COMBAT ! ») : Cinemachine fond vers le cadrage de combat.</summary>
        public void EndIntro()
        {
            if (_shot == Shot.Intro) _shot = Shot.Combat;
        }

        /// <summary>Orbite lente autour du vainqueur (écran de résultat), jusqu'à <see cref="StopShots"/>.</summary>
        public void PlayVictory(Transform winner, float height)
        {
            if (winner == null) return;
            _victor = winner;
            _victorHeight = Mathf.Max(1f, height);
            Vector3 from = _rig != null ? _rig.position : winner.position + winner.forward * 4f;
            Vector3 d = from - winner.position;
            _orbitAngle = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
            _shot = Shot.Victory;
            _shotTime = 0f;
        }

        /// <summary>Retour immédiat au cadrage de combat (nouvelle manche).</summary>
        public void StopShots()
        {
            _shot = Shot.Combat;
            _victor = null;
            _koZoomTime = -1f;
        }

        // ------------------------------------------------------------------ rig

        void UpdateRig(float dt)
        {
            if (_rig == null || _look == null) return;
            if (_shot == Shot.Victory && _victor != null)
            {
                PlaceVictory(dt);
                ApplyFov(FeelSettings.VictoryFov, dt);
                return;
            }
            if (Player == null || Target == null) return;
            if (_shot == Shot.Intro && PlaceIntro(dt))
            {
                ApplyFov(FeelSettings.IntroFov, dt);
                return;
            }
            ApplyFov(CombatFov, dt);

            Vector3 d = Target.position - Player.position;
            d.y = 0f;
            float separation = d.magnitude;
            if (separation > 0.05f) _lastForward = d / separation;

            _focus = dt <= 0f ? (ProjectileFocus ? 1f : 0f) : Mathf.MoveTowards(_focus, ProjectileFocus ? 1f : 0f, dt * 2.5f);
            float far = Mathf.Clamp(separation - 3f, 0f, 9f);
            float dist = Distance + far * 0.28f + _focus * 1.0f + Mathf.Clamp(separation - 8f, 0f, 6f) * 0.12f;
            float height = Height + far * 0.1f + _focus * 0.35f;
            Vector3 right = Vector3.Cross(Vector3.up, _lastForward);
            _rig.position = Player.position - _lastForward * dist + Vector3.up * height + right * Side;
            float lookLerp = Mathf.Lerp(0.8f, 0.65f, _focus);
            _look.position = Vector3.Lerp(Player.position, Target.position, lookLerp) + Vector3.up * 1.0f;
        }

        /// <summary>
        /// Intro : plan de trois quarts face à l'adversaire, arc sur le côté des deux combattants, puis trois quarts face au
        /// joueur. Faux quand le plan est terminé (retour au cadrage de combat, fondu par l'amortissement de Cinemachine).
        /// </summary>
        bool PlaceIntro(float dt)
        {
            _shotTime += dt;
            if (_shotTime >= _shotDuration) { _shot = Shot.Combat; return false; }
            Vector3 a = Player.position, b = Target.position;
            Vector3 f = b - a;
            f.y = 0f;
            float sep = f.magnitude;
            f = sep > 0.05f ? f / sep : _lastForward;
            _lastForward = f;
            Vector3 r = Vector3.Cross(Vector3.up, f);
            float s = Smooth(_shotTime / _shotDuration);
            Vector3 start = b - f * 2.4f + r * 1.5f + Vector3.up * 1.55f;     // devant l'adversaire
            Vector3 end = a + f * 2.4f - r * 1.5f + Vector3.up * 1.45f;       // devant le joueur
            Vector3 mid = (a + b) * 0.5f + r * (2.6f + sep * 0.35f) + Vector3.up * 1.9f;
            // Bézier quadratique : l'arc passe sur le côté, sans traverser les corps.
            float u = 1f - s;
            _rig.position = u * u * start + 2f * u * s * mid + s * s * end;
            _look.position = Vector3.Lerp(b, a, s) + Vector3.up * 1.25f;
            return true;
        }

        void PlaceVictory(float dt)
        {
            _shotTime += dt;
            _orbitAngle += FeelSettings.VictoryOrbitSpeed * dt;
            float rad = _orbitAngle * Mathf.Deg2Rad;
            Vector3 c = _victor.position;
            float radius = FeelSettings.VictoryRadius - Mathf.Min(1f, _shotTime * 0.3f) * 0.8f;   // lent rapprochement
            _rig.position = c + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * radius + Vector3.up * FeelSettings.VictoryHeight;
            _look.position = c + Vector3.up * (_victorHeight * 0.62f);
        }

        void ApplyFov(float target, float dt)
        {
            if (ArenaCm == null) return;
            if (dt > 0f) _fov = Mathf.MoveTowards(_fov, target, dt * 40f);
            if (!Mathf.Approximately(ArenaCm.Lens.FieldOfView, _fov)) ArenaCm.Lens.FieldOfView = _fov;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------------ effets de rendu

        void UpdateEffects(float dt)
        {
            if (dt <= 0f) return;
            _trauma *= Mathf.Exp(-FeelSettings.ShakeDamping * dt);
            if (_trauma < 0.002f) _trauma = 0f;
            _noiseTime += dt;
            if (_koZoomTime >= 0f)
            {
                _koZoomTime += dt;
                if (_koZoomTime > FeelSettings.KoZoomIn + FeelSettings.KoZoomHold + FeelSettings.KoZoomOut) _koZoomTime = -1f;
            }
        }

        float KoZoomFactor()
        {
            if (_koZoomTime < 0f) return 1f;
            float t = _koZoomTime, k;
            float tin = Mathf.Max(0.01f, FeelSettings.KoZoomIn), hold = FeelSettings.KoZoomHold, tout = Mathf.Max(0.01f, FeelSettings.KoZoomOut);
            if (t < tin) k = Smooth(t / tin);
            else if (t < tin + hold) k = 1f;
            else k = 1f - Smooth((t - tin - hold) / tout);
            return Mathf.Lerp(1f, FeelSettings.KoZoomFov, k);
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null || cam != Camera) return;
            Transform tr = cam.transform;
            _savedPos = tr.position;
            _savedRot = tr.rotation;
            _savedFov = cam.fieldOfView;

            // Gel du hit-stop : on rend la pose de la dernière frame non gelée.
            bool frozen = FeelDirector.IsHitStopped && _hasLast;
            Vector3 pos = frozen ? _lastPos : _savedPos;
            Quaternion rot = frozen ? _lastRot : _savedRot;
            if (!frozen)
            {
                _lastPos = _savedPos;
                _lastRot = _savedRot;
                _hasLast = true;
            }

            bool changed = frozen;
            if (_trauma > 0f && FeelSettings.MotionAllowed)
            {
                float amp = _trauma * FeelSettings.ShakeMaxOffset;
                float t = _noiseTime * FeelSettings.ShakeFrequency;
                float nx = Mathf.PerlinNoise(t, 0.37f) * 2f - 1f;
                float ny = Mathf.PerlinNoise(13.1f, t) * 2f - 1f;
                float nr = Mathf.PerlinNoise(t, 27.9f) * 2f - 1f;
                pos += rot * new Vector3(nx * amp, ny * amp, 0f);
                rot = rot * Quaternion.Euler(0f, 0f, nr * _trauma * FeelSettings.ShakeMaxRoll);
                changed = true;
            }
            if (changed) tr.SetPositionAndRotation(pos, rot);

            float zoom = KoZoomFactor();
            bool zoomed = zoom < 0.999f && FeelSettings.MotionAllowed;
            if (zoomed) cam.fieldOfView = _savedFov * zoom;
            _applied = changed || zoomed;
        }

        void OnEndCamera(ScriptableRenderContext context, Camera cam)
        {
            if (!_applied || cam == null || cam != Camera) return;
            _applied = false;
            cam.transform.SetPositionAndRotation(_savedPos, _savedRot);
            cam.fieldOfView = _savedFov;
        }
    }
}
