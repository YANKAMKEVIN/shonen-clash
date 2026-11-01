using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Démonstration : enchaîne toutes les actions en boucle sur un ou plusieurs mannequins (une ligne de tous les persos du plan).
    /// À activer par l'orchestrateur dans l'autotest pour une capture d'écran : <c>MannequinPreview.Spawn(baseMaterial)</c>, puis
    /// <c>FrameCamera(camera)</c>. Le composant pilote lui-même les animateurs dans Update (pas d'allocation par frame).
    /// <see cref="HoldStep"/> fige la séquence sur une action (captures déterministes) ; <see cref="SpawnFaces"/> crée un trio de têtes
    /// pour les gros plans du visage, dont <see cref="SetExpression"/> impose l'expression.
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
            public int Variant;
            public string Label;
        }

        /// <summary>Têtes du gros plan « visages » par défaut : le héros, des marques de joues, des cernes.</summary>
        public static readonly string[] DefaultFaceIds = { "kevin", "naruto", "gaara" };

        [Tooltip("Matériau de base URP Lit ; null = recherche par nom.")]
        public Material BaseMaterial;
        [Tooltip("Une silhouette par personnage du plan (sinon un seul mannequin).")]
        public bool Lineup = true;
        [Tooltip("Identifiants imposés (remplacent la ligne complète si non vide).")]
        public string[] CustomIds;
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
        public MannequinAnimator[] Animators => _animators;
        /// <summary>Libellés de la séquence, dans l'ordre (pour <see cref="HoldStep"/>).</summary>
        public static string[] StepLabels { get { BuildSteps(); var l = new string[_steps.Length]; for (int i = 0; i < l.Length; i++) l[i] = _steps[i].Label; return l; } }

        string[] _ids;
        int _hold = -1;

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

        /// <summary>Cadre les têtes de tous les mannequins de ce composant (trio de <see cref="SpawnFaces"/>), de face, légèrement au-dessus.</summary>
        public void FrameFaces(Camera cam)
        {
            if (cam == null || Rigs == null || Rigs.Length == 0) return;
            Vector3 min = Rigs[0].Head.position, max = min;
            for (int i = 1; i < Rigs.Length; i++)
            {
                min = Vector3.Min(min, Rigs[i].Head.position);
                max = Vector3.Max(max, Rigs[i].Head.position);
            }
            float r = MannequinProportions.HeadRadius * Rigs[0].Height;
            Vector3 center = (min + max) * 0.5f + new Vector3(0f, r * 1.1f, 0f);
            float width = (max.x - min.x) + r * 5f;
            float halfH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * Mathf.Max(0.5f, cam.aspect);
            float dist = Mathf.Max(width * 0.5f / halfW, r * 6f / halfH);
            cam.transform.position = center + new Vector3(0f, dist * 0.12f, dist);
            cam.transform.rotation = Quaternion.LookRotation(center - cam.transform.position, Vector3.up);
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

        /// <summary>
        /// Ligne personnalisée (identifiants et espacement imposés), placée en <paramref name="position"/> : le composant est ajouté sur un
        /// objet inactif pour que les réglages précèdent la construction.
        /// </summary>
        public static MannequinPreview Spawn(Material baseMaterial, string[] ids, float spacing, Vector3 position, Transform parent = null)
        {
            var go = new GameObject("MannequinPreview");
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            var p = go.AddComponent<MannequinPreview>();
            p.BaseMaterial = baseMaterial;
            p.CustomIds = ids;
            p.Spacing = spacing;
            go.SetActive(true);
            return p;
        }

        /// <summary>Trio de têtes pour les gros plans du visage : corps au repos, expression imposée par <see cref="SetExpression"/>.</summary>
        public static MannequinPreview SpawnFaces(Material baseMaterial, Vector3 position, string[] ids = null)
        {
            var p = Spawn(baseMaterial, ids ?? DefaultFaceIds, 0.62f, position);
            p.AutoCycle = false;
            p.ForcedAction = MannequinAction.Idle;
            return p;
        }

        /// <summary>Impose une expression à tous les mannequins du composant (-1 = automatique).</summary>
        public void SetExpression(int expression)
        {
            if (_animators == null) return;
            for (int i = 0; i < _animators.Length; i++) _animators[i].ExpressionOverride = expression;
        }

        /// <summary>
        /// Fige la séquence sur le pas de libellé <paramref name="label"/> (rejoué en boucle depuis le début) ; null = reprendre la séquence.
        /// Renvoie faux si le libellé est inconnu.
        /// </summary>
        public bool HoldStep(string label)
        {
            BuildSteps();
            if (label == null) { _hold = -1; return true; }
            for (int s = 0; s < _steps.Length; s++)
            {
                if (_steps[s].Label != label) continue;
                _hold = s;
                if (_clocks != null)
                    for (int i = 0; i < _clocks.Length; i++) { _clocks[i] = 0f; _stepIndex[i] = s; _pulse[i] = true; }
                ActionIndex = s;
                return true;
            }
            return false;
        }

        void Awake()
        {
            BuildSteps();
            string[] ids = CustomIds != null && CustomIds.Length > 0 ? CustomIds : Lineup ? CharacterLook.Ids : new[] { SingleLookId };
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

                if (_hold >= 0)
                {
                    // Pas figé : rejoué en boucle (nouvelle impulsion à chaque reprise).
                    if (_clocks[i] >= _steps[_hold].Seconds) { _clocks[i] -= _steps[_hold].Seconds; _pulse[i] = true; }
                    _stepIndex[i] = _hold;
                }
                else
                {
                    // Avance dans la séquence.
                    while (_clocks[i] >= _steps[_stepIndex[i]].Seconds)
                    {
                        _clocks[i] -= _steps[_stepIndex[i]].Seconds;
                        _stepIndex[i] = (_stepIndex[i] + 1) % _steps.Length;
                        _pulse[i] = true;
                    }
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
            input.Variant = step.Variant;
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
                S(MannequinAction.Intro, 1.6f, "Intro"),
                S(MannequinAction.Idle, 1.4f, "Idle"),
                S(MannequinAction.Idle, 1.1f, "Marche avant", fwd: 2.6f),
                S(MannequinAction.Idle, 0.9f, "Strafe gauche", right: -2.4f),
                S(MannequinAction.Idle, 0.9f, "Strafe droite", right: 2.4f),
                S(MannequinAction.Idle, 0.9f, "Marche arriere", fwd: -2.2f),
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
                S(MannequinAction.Taunt, 1.5f, "Provocation"),
                S(MannequinAction.Victory, 1.6f, "Victoire : poing leve", variant: 1),
                S(MannequinAction.Victory, 1.6f, "Victoire : bras croises", variant: 2),
                S(MannequinAction.KO, 2.0f, "K.O.", hit: 1f),
            };
        }

        static Step S(MannequinAction a, float seconds, string label, float fwd = 0f, float right = 0f, bool progress = false,
            float hit = 0f, bool blocked = false, int combo = -1, int variant = 0)
            => new Step { Action = a, Seconds = seconds, Label = label, Forward = fwd, Right = right, ProgressDriven = progress, HitImpulse = hit, Blocked = blocked, Combo = combo, Variant = variant };
    }
}
