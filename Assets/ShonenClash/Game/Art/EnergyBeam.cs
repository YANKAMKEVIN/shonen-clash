using UnityEngine;

namespace ShonenClash.Game.Art
{
    /// <summary>
    /// Rayon d'énergie visuel (Souffle ardent, trait d'encre…) : un tube étiré le long de la direction de tir,
    /// matériau ShonenClash/EnergyBeam, plus une sphère d'aura à la tête. À créer une fois par combattant puis réutiliser
    /// (Fire / Stop), sans allocation par frame.
    /// </summary>
    public sealed class EnergyBeam : MonoBehaviour
    {
        static Mesh _tube;

        Transform _head;
        Material _beamMat;
        Material _headMat;
        Vector3 _origin;
        Vector3 _direction = Vector3.forward;
        float _length, _radius, _age, _duration;
        bool _firing;

        const float ExtendTime = 0.12f;
        const float RetractTime = 0.15f;

        public bool IsFiring { get { return _firing; } }

        /// <summary>Crée un rayon inactif. Les couleurs viennent de la couleur d'énergie de l'univers.</summary>
        public static EnergyBeam Create(Color color, Color core, float intensity = 1.8f, Material fallbackLit = null, Transform parent = null)
        {
            if (_tube == null) _tube = ArtMeshes.CreateTube(10, "BeamTube");

            var go = new GameObject("EnergyBeam");
            if (parent != null) go.transform.SetParent(parent, false);
            var beam = go.AddComponent<EnergyBeam>();

            go.AddComponent<MeshFilter>().sharedMesh = _tube;
            var r = go.AddComponent<MeshRenderer>();
            beam._beamMat = ToonMaterials.Beam(color, core, intensity, fallbackLit);
            r.sharedMaterial = beam._beamMat;
            Configure(r);

            var headGo = new GameObject("BeamHead");
            if (parent != null) headGo.transform.SetParent(parent, false);
            headGo.AddComponent<MeshFilter>().sharedMesh = ArtMeshes.Sphere();
            var hr = headGo.AddComponent<MeshRenderer>();
            beam._headMat = ToonMaterials.Aura(color, intensity * 1.2f, fallbackLit);
            hr.sharedMaterial = beam._headMat;
            Configure(hr);
            beam._head = headGo.transform;

            go.SetActive(false);
            headGo.SetActive(false);
            return beam;
        }

        static void Configure(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        /// <summary>Tire le rayon : il s'étend en 0,12 s, dure <paramref name="duration"/> s puis se rétracte.</summary>
        public void Fire(Vector3 origin, Vector3 direction, float length, float radius, float duration)
        {
            _origin = origin;
            if (direction.sqrMagnitude > 1e-6f) _direction = direction.normalized;
            _length = Mathf.Max(0.1f, length);
            _radius = Mathf.Max(0.02f, radius);
            _duration = Mathf.Max(ExtendTime + RetractTime, duration);
            _age = 0f;
            _firing = true;
            gameObject.SetActive(true);
            if (_head != null) _head.gameObject.SetActive(true);
            Apply();
        }

        /// <summary>Déplace l'origine et la direction pendant le tir (le lanceur bouge ou pivote).</summary>
        public void SetPose(Vector3 origin, Vector3 direction)
        {
            _origin = origin;
            if (direction.sqrMagnitude > 1e-6f) _direction = direction.normalized;
        }

        public void SetColors(Color color, Color core)
        {
            if (_beamMat != null && _beamMat.HasProperty(ToonMaterials.ColorId)) _beamMat.SetColor(ToonMaterials.ColorId, color);
            if (_beamMat != null && _beamMat.HasProperty(ToonMaterials.CoreColorId)) _beamMat.SetColor(ToonMaterials.CoreColorId, core);
            if (_headMat != null && _headMat.HasProperty(ToonMaterials.ColorId)) _headMat.SetColor(ToonMaterials.ColorId, color);
        }

        /// <summary>Coupe immédiatement le rayon.</summary>
        public void Stop()
        {
            _firing = false;
            gameObject.SetActive(false);
            if (_head != null) _head.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!_firing) return;
            _age += Time.deltaTime;
            if (_age >= _duration) { Stop(); return; }
            Apply();
        }

        void Apply()
        {
            float extend = Mathf.Clamp01(_age / ExtendTime);
            extend = 1f - (1f - extend) * (1f - extend);
            float retract = Mathf.Clamp01((_duration - _age) / RetractTime);
            float len = _length * extend;
            float rad = _radius * retract * (0.9f + 0.1f * Mathf.Sin(_age * 40f));

            var t = transform;
            t.position = _origin;
            t.rotation = Quaternion.LookRotation(_direction, Vector3.up);
            t.localScale = new Vector3(rad * 2f, rad * 2f, Mathf.Max(0.01f, len));

            if (_head != null)
            {
                _head.position = _origin + _direction * len;
                float hs = rad * 3.2f;
                _head.localScale = new Vector3(hs, hs, hs);
            }
        }

        void OnDestroy()
        {
            if (_beamMat != null) Destroy(_beamMat);
            if (_headMat != null) Destroy(_headMat);
            if (_head != null) Destroy(_head.gameObject);
        }
    }
}
