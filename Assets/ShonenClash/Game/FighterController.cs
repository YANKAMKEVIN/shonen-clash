using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Enveloppe Unity d'un <see cref="FighterModel"/> : applique la vitesse via CharacterController,
    /// renvoie la position réelle au modèle, et porte les retours visuels de P0 (poing, garde, flash).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FighterController : MonoBehaviour
    {
        public FighterModel Model { get; private set; }
        public CharacterDef Def { get; private set; }
        public IIntentSource Source { get; set; }
        public FighterController Target { get; set; }

        CharacterController _cc;
        Material _bodyMat;
        Color _baseColor;
        Transform _body, _fist, _shield;
        float _flashLeft;
        Color _flashColor;
        float _vy;
        const float Gravity = 25f;

        public static FighterController Create(string goName, CharacterDef def, Vector3 position, Material baseMaterial)
        {
            var go = new GameObject(goName);
            go.transform.position = position;
            var cc = go.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1f, 0f);
            cc.height = 2f;
            cc.radius = def.Stats.Radius;
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.3f;
            cc.minMoveDistance = 0f;
            var fc = go.AddComponent<FighterController>();
            fc.Init(def, baseMaterial);
            return fc;
        }

        void Init(CharacterDef def, Material baseMaterial)
        {
            Def = def;
            _cc = GetComponent<CharacterController>();
            Model = new FighterModel(def.Stats, def.DisplayName, ToPlanar(transform.position));
            _baseColor = def.Color;

            _body = MakePrimitive(PrimitiveType.Capsule, "Body", transform, new Vector3(0f, 1f, 0f), new Vector3(1f, 1f, 1f), def.Color, baseMaterial, out _bodyMat);
            MakePrimitive(PrimitiveType.Cube, "Visor", _body, new Vector3(0f, 0.55f, 0.42f), new Vector3(0.5f, 0.12f, 0.2f), new Color(0.05f, 0.05f, 0.08f), baseMaterial, out _);
            _fist = MakePrimitive(PrimitiveType.Sphere, "Fist", transform, new Vector3(0.35f, 1.1f, 0.8f), Vector3.one * 0.4f, Color.Lerp(def.Color, Color.white, 0.5f), baseMaterial, out _);
            _shield = MakePrimitive(PrimitiveType.Cube, "Shield", transform, new Vector3(0f, 1f, 0.75f), new Vector3(1.4f, 1.8f, 0.08f), new Color(0.3f, 0.9f, 1f), baseMaterial, out _);
            _fist.gameObject.SetActive(false);
            _shield.gameObject.SetActive(false);
        }

        static Transform MakePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale,
            Color color, Material baseMaterial, out Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            material = MaterialFactory.Colored(baseMaterial, color);
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        public static Planar ToPlanar(Vector3 p) => new Planar(p.x, p.z);

        public FighterIntent SampleIntent(float dt)
        {
            if (Source == null || Target == null) return FighterIntent.None;
            return Source.Sample(Model.View, Target.Model.View, dt);
        }

        /// <summary>Après le tick du modèle : déplace la capsule et renvoie la position atteinte.</summary>
        public void ApplyMotion(float dt)
        {
            var v = new Vector3(Model.Velocity.X, 0f, Model.Velocity.Z);
            _vy = _cc.isGrounded ? -2f : _vy - Gravity * dt;
            v.y = _vy;
            _cc.Move(v * dt);
            Model.SetPosition(ToPlanar(transform.position));

            Planar f = Model.Facing;
            if (f.Magnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(new Vector3(f.X, 0f, f.Z), Vector3.up);
        }

        public void OnHitReceived(HitOutcome outcome)
        {
            _flashLeft = 0.15f;
            _flashColor = outcome == HitOutcome.Blocked ? new Color(0.4f, 1f, 1f) : Color.white;
        }

        void Update()
        {
            bool attacking = Model.State == FighterState.Attack;
            _fist.gameObject.SetActive(attacking);
            if (attacking)
            {
                float reach = Model.Phase == AttackPhase.Active ? 1.4f : Model.Phase == AttackPhase.Startup ? 0.9f : 0.6f;
                float side = Model.ComboIndex % 2 == 0 ? 0.35f : -0.35f;
                _fist.localPosition = Vector3.Lerp(_fist.localPosition, new Vector3(side, 1.1f, reach), 25f * Time.deltaTime);
                _fist.localScale = Vector3.one * (Model.Phase == AttackPhase.Active ? 0.55f : 0.4f);
            }
            _shield.gameObject.SetActive(Model.State == FighterState.Guard);

            if (_flashLeft > 0f)
            {
                _flashLeft -= Time.deltaTime;
                _bodyMat.SetColor(MaterialFactory.BaseColorId, Color.Lerp(_baseColor, _flashColor, Mathf.Clamp01(_flashLeft / 0.15f)));
            }
            else if (Model.State == FighterState.Dash)
                _bodyMat.SetColor(MaterialFactory.BaseColorId, Color.Lerp(_baseColor, Color.white, 0.35f));
            else
                _bodyMat.SetColor(MaterialFactory.BaseColorId, _baseColor);

            if (Model.State == FighterState.Dead)
                _body.localRotation = Quaternion.Slerp(_body.localRotation, Quaternion.Euler(-80f, 0f, 0f), 6f * Time.deltaTime);
        }
    }

    public static class MaterialFactory
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int ColorId = Shader.PropertyToID("_Color");

        public static Material Colored(Material baseMaterial, Color color)
        {
            Material m;
            if (baseMaterial != null) m = new Material(baseMaterial);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(shader);
            }
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
            return m;
        }
    }
}
