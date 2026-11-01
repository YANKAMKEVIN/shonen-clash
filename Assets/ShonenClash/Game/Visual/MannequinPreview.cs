using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Démonstration : enchaîne toutes les actions en boucle sur un ou plusieurs mannequins (une ligne de tous les persos du plan).
    /// À activer par l'orchestrateur dans l'autotest pour une capture d'écran : <c>MannequinPreview.Spawn(baseMaterial)</c>, puis
    /// <c>FrameCamera(camera)</c>. Le composant pilote lui-même les animateurs dans Update (pas d'allocation par frame).
    /// </summary>
    public sealed class MannequinPreview : MonoBehaviour
    {
        struct Step
        {
            public MannequinAction Action;
            public float Seconds;
            public float Forward;       // vitesse locale simulée
            public float Right;
            public bool ProgressDriven; // coup : la progression est fournie, sinon l'horloge interne de l'animateur
            public float HitImpulse;    // impulsion envoyée à l'entrée du pas
            public bool Blocked;
            public int Combo;
            public string Label;
        }

        [Tooltip("Matériau de base URP Lit ; null = recherche par nom.")]
        public Material BaseMaterial;
        [Tooltip("Une silhouette par personnage du plan (sinon un seul mannequin).")]
        public bool Lineup = true;
        public float Spacing = 1.7f;
        [Tooltip("Décalage de lecture entre deux personnages voisins (0 = tous synchronisés).")]
        public float StaggerSeconds = 0f;
        [Tooltip("Si faux, ne joue que l'action « ForcedAction » en boucle.")]
        public bool AutoCycle = true;
        public MannequinAction ForcedAction = MannequinAction.Idle;
        public string SingleLookId = "kevin";

        public int ActionIndex { get; private set; }
        public string CurrentLabel => _steps[ActionIndex].Label;
        public int CharacterCount => _animators == null ? 0 : _animators.Length;
        public MannequinRig[] Rigs { get; private set; }

        string[] _ids;

        /// <summary>Mannequin de l'identifiant demandé (« kevin », « gardien_noyau »...), ou null s'il n'est pas dans la ligne.</summary>
        public MannequinRig GetRig(string id)
        {
            int i = IndexOf(id);
            return i >= 0 ? Rigs[i] : null;
        }

        /// <summary>Position monde du pied d'un personnage de la ligne (le centre de la ligne n'est pas le héros).</summary>
        public bool TryGetPosition(string id, out Vector3 position)
        {
            MannequinRig rig = GetRig(id);
            position = rig != null ? rig.transform.position : transform.position;
            return rig != null;
        }

        int IndexOf(string id)
        {
            if (_ids == null || Rigs == null) return -1;
            return System.Array.IndexOf(_ids, id);
        }

        /// <summary>
        /// Gros plan trois-quarts sur un personnage de la ligne : la caméra se place d'après la position réelle du mannequin et sa taille,
        /// et le regarde au niveau de la poitrine. Renvoie faux (caméra inchangée) si l'identifiant n'est pas dans la ligne.
        /// </summary>
        public bool FrameCloseUp(Camera cam, string id, float distanceScale = 1f)
        {
            if (cam == null) return false;
            MannequinRig rig = GetRig(id);
            if (rig == null) return false;
            Vector3 foot = rig.transform.position;
            float h = rig.Height;
            Vector3 look = foot + new Vector3(0f, h * 0.56f, 0f);
            float dist = h * 1.9f * distanceScale;
            cam.transform.position = look + new Vector3(dist * 0.28f, h * 0.2f, dist);
            cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
            return true;
        }

        MannequinAnimator[] _animators;
        float[] _clocks;
        int[] _stepIndex;
        bool[] _pulse;
        static Step[] _steps;

        public static MannequinPreview Spawn(Material baseMaterial, bool lineup = true, Transform parent = null)
        {
            var go = new GameObject("MannequinPreview");
            if (parent != null) go.transform.SetParent(parent, false);
            var p = go.AddComponent<MannequinPreview>();
            p.BaseMaterial = baseMaterial;
            p.Lineup = lineup;
            return p;
        }

        void Awake()
        {
            BuildSteps();
            string[] ids = Lineup ? CharacterLook.Ids : new[] { SingleLookId };
            _ids = ids;
            _animators = new MannequinAnimator[ids.Length];
            Rigs = new MannequinRig[ids.Length];
            _clocks = new float[ids.Length];
            _stepIndex = new int[ids.Length];
            _pulse = new bool[ids.Length];
            float x0 = -(ids.Length - 1) * 0.5f * Spacing;
            for (int i = 0; i < ids.Length; i++)
            {
                var holder = new GameObject("Slot_" + ids[i]).transform;
                holder.SetParent(transform, false);
                holder.localPosition = new Vector3(x0 + i * Spacing, 0f, 0f);
                Rigs[i] = MannequinRig.Create(holder, CharacterLook.ForId(ids[i]), BaseMaterial, ids[i]);
                _animators[i] = MannequinAnimator.Attach(Rigs[i]);
                _clocks[i] = -i * StaggerSeconds;
                _pulse[i] = true;
            }
        }

        /// <summary>Place la caméra en trois-quarts devant la ligne de personnages.</summary>
        public void FrameCamera(Camera cam)
        {
            if (cam == null) return;
            float width = Mathf.Max(2f, (CharacterCount - 1) * Spacing + 2f);
            Vector3 center = transform.position + new Vector3(0f, 0.95f, 0f);
            float dist = Mathf.Max(5f, width * 0.9f);
            float fov = cam.fieldOfView;
            // Assez loin pour que toute la ligne tienne dans le champ horizontal.
            float halfH = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * Mathf.Max(0.5f, cam.aspect);
            dist = Mathf.Max(dist, width * 0.5f / halfW + 1.5f);
            cam.transform.position = center + new Vector3(width * 0.12f, 0.5f, dist);
            cam.transform.rotation = Quaternion.LookRotation(center - cam.transform.position, Vector3.up);
        }

        void Update()
        {
            if (_animators == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < _animators.Length; i++)
            {
                _clocks[i] += dt;
                if (_clocks[i] < 0f) { Play(i, ref _steps[0], 0f, false); continue; }

                if (!AutoCycle)
                {
                    var forced = new Step { Action = ForcedAction, Seconds = 1f, ProgressDriven = false, Combo = -1 };
                    var input = Build(ref forced, _clocks[i], false);
                    _animators[i].Apply(in input, dt);
                    continue;
                }

                // Avance dans la séquence.
                while (_clocks[i] >= _steps[_stepIndex[i]].Seconds)
                {
                    _clocks[i] -= _steps[_stepIndex[i]].Seconds;
                    _stepIndex[i] = (_stepIndex[i] + 1) % _steps.Length;
                    _pulse[i] = true;
                }
                Play(i, ref _steps[_stepIndex[i]], _clocks[i], _pulse[i]);
                _pulse[i] = false;
                if (i == 0) ActionIndex = _stepIndex[0];
            }
        }

        void Play(int i, ref Step step, float t, bool pulse)
        {
            var input = Build(ref step, t, pulse);
            _animators[i].Apply(in input, Time.deltaTime);
        }

        static AnimatorInput Build(ref Step step, float t, bool pulse)
        {
            AnimatorInput input = AnimatorInput.Neutral;
            input.Action = step.Action;
            input.ComboIndex = step.Combo;
            input.LocalForward = step.Forward;
            input.LocalRight = step.Right;
            input.ActionProgress = step.ProgressDriven ? Mathf.Clamp01(t / step.Seconds) : -1f;
            input.Blocking = step.Action == MannequinAction.Guard;
            if (pulse && step.HitImpulse > 0f) { input.HitImpulse = step.HitImpulse; input.HitWasBlocked = step.Blocked; }
            return input;
        }

        static void BuildSteps()
        {
            if (_steps != null) return;
            _steps = new[]
            {
                S(MannequinAction.Idle, 1.4f, "Idle"),
                S(MannequinAction.Idle, 1.1f, "Marche avant", fwd: 2.6f),
                S(MannequinAction.Idle, 0.9f, "Strafe gauche", right: -2.4f),
                S(MannequinAction.Idle, 0.9f, "Strafe droite", right: 2.4f),
                S(MannequinAction.Idle, 0.9f, "Marche arrière", fwd: -2.2f),
                S(MannequinAction.Idle, 1.2f, "Course", fwd: 5f),
                S(MannequinAction.Dash, 0.4f, "Dash", fwd: 14f),
                S(MannequinAction.Guard, 0.9f, "Garde"),
                S(MannequinAction.Guard, 0.5f, "Garde : coup bloque", hit: 0.8f, blocked: true),
                S(MannequinAction.GuardBroken, 1.0f, "Garde brisee", hit: 1f),
                S(MannequinAction.Light1, 0.5f, "Coup leger 1", progress: true, combo: 0),
                S(MannequinAction.Light2, 0.5f, "Coup leger 2", progress: true, combo: 1),
                S(MannequinAction.Light3, 0.85f, "Coup leger 3", progress: true, combo: 2),
                S(MannequinAction.Heavy, 1.0f, "Coup lourd", progress: true),
                S(MannequinAction.Hit, 0.6f, "Reaction au coup", hit: 1f),
                S(MannequinAction.Knockdown, 1.1f, "Projection", hit: 1f),
                S(MannequinAction.GetUp, 0.8f, "Relevee"),
                S(MannequinAction.TechProjectile, 1.0f, "Technique : projectile"),
                S(MannequinAction.TechZone, 1.2f, "Technique : zone"),
                S(MannequinAction.TechRush, 0.9f, "Technique : rush"),
                S(MannequinAction.UltimateCharge, 1.3f, "Ultime : concentration"),
                S(MannequinAction.UltimateRelease, 1.1f, "Ultime : explosion"),
                S(MannequinAction.Victory, 1.5f, "Victoire"),
                S(MannequinAction.KO, 1.5f, "K.O."),
            };
        }

        static Step S(MannequinAction a, float seconds, string label, float fwd = 0f, float right = 0f, bool progress = false,
            float hit = 0f, bool blocked = false, int combo = -1)
            => new Step { Action = a, Seconds = seconds, Label = label, Forward = fwd, Right = right, ProgressDriven = progress, HitImpulse = hit, Blocked = blocked, Combo = combo };
    }
}
