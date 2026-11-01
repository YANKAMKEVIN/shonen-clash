using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Caméra « derrière le joueur, lock sur la cible » : un rig calculé chaque frame, suivi par Cinemachine
    /// pour l'amortissement. Recule légèrement quand les combattants s'éloignent ou qu'un projectile est en vol
    /// (<see cref="ProjectileFocus"/>). Les plans d'ultime sont une seconde caméra Cinemachine prioritaire
    /// (voir <c>Combat/UltimateDirector</c>) : le cerveau fond de l'une à l'autre.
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
            cm.Lens.FieldOfView = 60f;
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

        void LateUpdate() { UpdateRig(Time.unscaledDeltaTime); }

        void UpdateRig(float dt)
        {
            if (Player == null || Target == null || _rig == null || _look == null) return;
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
    }
}
