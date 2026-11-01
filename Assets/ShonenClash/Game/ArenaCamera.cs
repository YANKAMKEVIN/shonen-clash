using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Caméra « derrière le joueur, lock sur la cible » : un rig calculé chaque frame,
    /// suivi par Cinemachine pour l'amortissement.
    /// </summary>
    public sealed class ArenaCamera : MonoBehaviour
    {
        public Transform Player;
        public Transform Target;
        public float Distance = 5.0f;
        public float Height = 2.6f;
        public float Side = 2.2f;

        Transform _rig, _look;
        Vector3 _lastForward = Vector3.forward;

        public static ArenaCamera Create(Transform player, Transform target)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();

            var root = new GameObject("ArenaCamera");
            var arena = root.AddComponent<ArenaCamera>();
            arena.Player = player;
            arena.Target = target;
            arena._rig = new GameObject("CameraRig").transform;
            arena._look = new GameObject("CameraLook").transform;
            arena._rig.SetParent(root.transform, false);
            arena._look.SetParent(root.transform, false);
            arena.LateUpdate();

            var cmGo = new GameObject("CM Arena");
            var cm = cmGo.AddComponent<CinemachineCamera>();
            cm.Follow = arena._rig;
            cm.LookAt = arena._look;
            cm.Lens.FieldOfView = 60f;
            var follow = cmGo.AddComponent<CinemachineFollow>();
            follow.FollowOffset = Vector3.zero;
            follow.TrackerSettings.BindingMode = BindingMode.WorldSpace;
            follow.TrackerSettings.PositionDamping = new Vector3(0.2f, 0.25f, 0.2f);
            var composer = cmGo.AddComponent<CinemachineRotationComposer>();
            composer.Damping = new Vector2(0.15f, 0.15f);
            cmGo.transform.position = arena._rig.position;
            cmGo.transform.LookAt(arena._look.position);
            camGo.transform.SetPositionAndRotation(cmGo.transform.position, cmGo.transform.rotation);
            return arena;
        }

        void LateUpdate()
        {
            if (Player == null || Target == null || _rig == null) return;
            Vector3 d = Target.position - Player.position;
            d.y = 0f;
            float separation = d.magnitude;
            if (separation > 0.05f) _lastForward = d / separation;

            float dist = Distance + Mathf.Clamp(separation - 3f, 0f, 9f) * 0.28f;
            float height = Height + Mathf.Clamp(separation - 3f, 0f, 9f) * 0.1f;
            Vector3 right = Vector3.Cross(Vector3.up, _lastForward);
            _rig.position = Player.position - _lastForward * dist + Vector3.up * height + right * Side;
            _look.position = Vector3.Lerp(Player.position, Target.position, 0.8f) + Vector3.up * 1.0f;
        }
    }
}
