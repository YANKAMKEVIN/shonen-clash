using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Aperçu d'un personnage Mixamo pour les captures (mode « -shonen-preview ») : instancie le visuel via
    /// <see cref="CharacterVisualFactory.TryCreateMixamo"/>, le place au bout de la ligne de mannequins et le tient sur une
    /// action (progression fixe pour les coups, horloge pour les réactions). <see cref="Shots"/> liste les gros plans à capturer.
    /// Utilisé par <c>PreviewRunner</c> (voir <c>Game/Visual/README.md</c>, section Mixamo).
    /// </summary>
    public sealed class MixamoPreview : MonoBehaviour
    {
        /// <summary>Gros plan : action tenue, progression (-1 = horloge de l'action), délai avant capture (s).</summary>
        public readonly struct Shot
        {
            public readonly string Tag;
            public readonly MannequinAction Action;
            public readonly float Progress;
            public readonly float Wait;

            public Shot(string tag, MannequinAction action, float progress, float wait)
            {
                Tag = tag;
                Action = action;
                Progress = progress;
                Wait = wait;
            }
        }

        /// <summary>
        /// Gros plans de vérification : repos, jab et direct tendus (40 % = fenêtre active), crochet, coup de pied circulaire à 45 %
        /// (technique de ruée), coude (coup lourd), garde, coup reçu (tête rejetée), au sol, victoire.
        /// </summary>
        public static readonly Shot[] Shots =
        {
            new Shot("repos", MannequinAction.Idle, -1f, 0.8f),
            new Shot("jab-40", MannequinAction.Light1, 0.40f, 0.3f),
            new Shot("direct-40", MannequinAction.Light2, 0.40f, 0.3f),
            new Shot("crochet-40", MannequinAction.Light3, 0.40f, 0.3f),
            new Shot("coup-de-pied-45", MannequinAction.TechRush, 0.45f, 0.3f),
            new Shot("coude-40", MannequinAction.Heavy, 0.40f, 0.3f),
            new Shot("garde", MannequinAction.Guard, -1f, 0.4f),
            new Shot("coup-recu", MannequinAction.Hit, -1f, 0.12f),
            new Shot("au-sol", MannequinAction.Knockdown, -1f, 1.0f),
            new Shot("victoire", MannequinAction.Victory, -1f, 1.6f),
        };

        /// <summary>Coup de la bande de timing : suffixe du fichier, action, côté du membre qui frappe (vrai = droit).</summary>
        public readonly struct TimingAction
        {
            public readonly string Tag;
            public readonly MannequinAction Action;
            public readonly bool RightSide;

            public TimingAction(string tag, MannequinAction action, bool rightSide)
            {
                Tag = tag;
                Action = action;
                RightSide = rightSide;
            }
        }

        /// <summary>
        /// Bande de timing : chaque coup capturé de profil, du côté du membre qui frappe, tous les 0,1 de progression
        /// (<see cref="TimingSteps"/> captures, <see cref="TimingProgress"/>) : le membre doit être tendu à 0,4–0,5 (fenêtre active 0,35–0,55).
        /// </summary>
        public static readonly TimingAction[] TimingActions =
        {
            new TimingAction("jab", MannequinAction.Light1, false),
            new TimingAction("direct", MannequinAction.Light2, true),
            new TimingAction("crochet", MannequinAction.Light3, true),
            new TimingAction("coude", MannequinAction.Heavy, true),
            new TimingAction("coup-de-pied", MannequinAction.TechRush, true),
        };

        /// <summary>Nombre de captures par coup (0,1 → 0,9).</summary>
        public const int TimingSteps = 9;

        /// <summary>Progression de la capture <paramref name="index"/> (0 → 0,1 … 8 → 0,9).</summary>
        public static float TimingProgress(int index) => (index + 1) * 0.1f;

        public MixamoRig Rig { get; private set; }
        public MixamoAnimator Animator { get; private set; }
        public float Height => Rig != null ? Rig.Height : 1.8f;

        MannequinAction _action = MannequinAction.Idle;
        float _progress = -1f;
        float _forward;

        /// <summary>Crée l'aperçu en <paramref name="position"/> (regard vers +Z, face à la caméra de la ligne) ; null sans modèle Mixamo.</summary>
        public static MixamoPreview Spawn(string characterId, Material baseMaterial, Vector3 position, Transform parent = null)
        {
            var go = new GameObject("MixamoPreview_" + characterId);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            MannequinLook look = CharacterLook.ForId(characterId);
            MixamoRig rig = CharacterVisualFactory.TryCreateMixamo(go.transform, characterId, look, baseMaterial);
            if (rig == null)
            {
                Destroy(go);
                return null;
            }
            var p = go.AddComponent<MixamoPreview>();
            p.CharacterId = characterId;
            p.Rig = rig;
            p.Animator = rig.GetComponent<MixamoAnimator>();
            return p;
        }

        /// <summary>Recul de la rangée Mixamo derrière la ligne de mannequins (m), décalée d'une demi-place pour se voir entre eux.</summary>
        public const float RowDepth = 2.2f;

        /// <summary>
        /// Rangée des modèles Mixamo du roster (<see cref="CharacterLook.Ids"/>) : chacun derrière le mannequin du même id, décalé
        /// d'une demi-place. Les ids sans modèle sont ignorés. Ordre de la ligne.
        /// </summary>
        public static MixamoPreview[] SpawnRosterRow(MannequinPreview lineup, Material baseMaterial)
        {
            var list = new System.Collections.Generic.List<MixamoPreview>(CharacterLook.Ids.Length);
            if (lineup == null) return list.ToArray();
            foreach (string id in CharacterLook.Ids)
            {
                if (!lineup.TryGetPosition(id, out Vector3 pos)) continue;
                MixamoPreview p = Spawn(id, baseMaterial, pos + new Vector3(lineup.Spacing * 0.5f, 0f, -RowDepth), lineup.transform.parent);
                if (p != null) list.Add(p);
            }
            return list.ToArray();
        }

        /// <summary>Cadre la ligne de mannequins et la rangée Mixamo derrière elle (caméra plus haute et plus loin).</summary>
        public static void FrameLineupWithRow(Camera cam, MannequinPreview lineup)
        {
            if (cam == null || lineup == null) return;
            float width = Mathf.Max(2f, (lineup.CharacterCount - 1) * lineup.Spacing + lineup.Spacing * 0.5f + 2f);
            Vector3 center = lineup.transform.position + new Vector3(lineup.Spacing * 0.25f, 1.0f, -RowDepth * 0.5f);
            float halfH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * Mathf.Max(0.5f, cam.aspect);
            float dist = Mathf.Max(Mathf.Max(5f, width * 0.9f), width * 0.5f / halfW + 1.5f) + RowDepth;
            cam.transform.position = center + new Vector3(width * 0.12f, 1.6f, dist);
            cam.transform.rotation = Quaternion.LookRotation(center - cam.transform.position, Vector3.up);
        }

        /// <summary>Têtes du plan « visages Mixamo » (tête du mannequin posée sur le modèle).</summary>
        public static readonly string[] DefaultFaceIds = { "kevin", "naruto", "gaara" };

        /// <summary>Trio de modèles côte à côte (0,9 m) pour cadrer les visages posés ; ceux sans tête posée sont ignorés.</summary>
        public static MixamoPreview[] SpawnFaceTrio(Material baseMaterial, Vector3 position, string[] ids = null)
        {
            ids = ids ?? DefaultFaceIds;
            var list = new System.Collections.Generic.List<MixamoPreview>(ids.Length);
            float x0 = -(ids.Length - 1) * 0.45f;
            for (int i = 0; i < ids.Length; i++)
            {
                MixamoPreview p = Spawn(ids[i], baseMaterial, position + new Vector3(x0 + i * 0.9f, 0f, 0f));
                if (p == null) continue;
                if (p.Rig.Kit == null || p.Rig.Kit.KitHead == null) { Destroy(p.gameObject); continue; }
                list.Add(p);
            }
            return list.ToArray();
        }

        /// <summary>Cadre de face les têtes posées du trio, légèrement au-dessus.</summary>
        public static void FrameFaces(Camera cam, MixamoPreview[] trio)
        {
            if (cam == null || trio == null || trio.Length == 0) return;
            Vector3 min = trio[0].Rig.Kit.KitHead.position, max = min;
            for (int i = 1; i < trio.Length; i++)
            {
                min = Vector3.Min(min, trio[i].Rig.Kit.KitHead.position);
                max = Vector3.Max(max, trio[i].Rig.Kit.KitHead.position);
            }
            float r = MannequinProportions.HeadRadius * trio[0].Height;
            Vector3 center = (min + max) * 0.5f + new Vector3(0f, r * 1.1f, 0f);
            float width = (max.x - min.x) + r * 5f;
            float halfH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * Mathf.Max(0.5f, cam.aspect);
            float dist = Mathf.Max(width * 0.5f / halfW, r * 6f / halfH);
            cam.transform.position = center + new Vector3(0f, dist * 0.12f, dist);
            cam.transform.rotation = Quaternion.LookRotation(center - cam.transform.position, Vector3.up);
        }

        /// <summary>Impose une expression au visage posé (-1 = automatique).</summary>
        public void SetExpression(int expression)
        {
            if (Animator == null) return;
            Animator.ExpressionOverride = expression;
            AnimatorInput input = Input();
            Animator.Apply(in input, 0f);
        }

        /// <summary>Identifiant du personnage affiché.</summary>
        public string CharacterId { get; private set; }

        /// <summary>Place l'aperçu au bout droit de la ligne de mannequins (un emplacement de plus).</summary>
        public static MixamoPreview SpawnBesideLineup(MannequinPreview lineup, string characterId, Material baseMaterial)
        {
            if (lineup == null) return Spawn(characterId, baseMaterial, Vector3.zero);
            float x = ((lineup.CharacterCount - 1) * 0.5f + 1f) * lineup.Spacing;
            return Spawn(characterId, baseMaterial, lineup.transform.position + new Vector3(x, 0f, 0f), lineup.transform.parent);
        }

        /// <summary>Comme <see cref="MannequinPreview.FrameCamera"/>, en comptant l'emplacement de l'aperçu Mixamo au bout de la ligne.</summary>
        public static void FrameLineup(Camera cam, MannequinPreview lineup)
        {
            if (cam == null || lineup == null) return;
            int count = lineup.CharacterCount + 1;
            float width = Mathf.Max(2f, (count - 1) * lineup.Spacing + 2f);
            Vector3 center = lineup.transform.position + new Vector3(lineup.Spacing * 0.5f, 0.95f, 0f);
            float halfH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * Mathf.Max(0.5f, cam.aspect);
            float dist = Mathf.Max(Mathf.Max(5f, width * 0.9f), width * 0.5f / halfW + 1.5f);
            cam.transform.position = center + new Vector3(width * 0.12f, 0.5f, dist);
            cam.transform.rotation = Quaternion.LookRotation(center - cam.transform.position, Vector3.up);
        }

        /// <summary>Tient une action (relancée depuis son début) ; <paramref name="progress"/> ≥ 0 fige un coup à cette progression.</summary>
        public void Hold(MannequinAction action, float progress = -1f, float forwardSpeed = 0f)
        {
            _action = action;
            _progress = progress;
            _forward = forwardSpeed;
            if (Animator == null) return;
            // Une image neutre puis l'action : l'animateur relance l'action même si c'était déjà la courante.
            AnimatorInput reset = AnimatorInput.Neutral;
            Animator.Apply(in reset, 0f);
            AnimatorInput input = Input();
            Animator.Apply(in input, 0f);
        }

        /// <summary>
        /// Change la progression de l'action tenue sans la relancer (progression croissante), et applique la pose tout de suite :
        /// la capture de la même image la montre.
        /// </summary>
        public void SetProgress(float progress)
        {
            _progress = progress;
            if (Animator == null) return;
            AnimatorInput input = Input();
            Animator.Apply(in input, 0f);
        }

        /// <summary>
        /// Cadrage de profil pour la bande de timing : caméra à 90° du regard (+Z), du côté du membre qui frappe, centrée un peu
        /// devant le corps (les coups partent vers +Z, le coude avance avec une fente) pour voir l'extension en entier.
        /// </summary>
        public void FrameProfile(Camera cam, bool rightSide)
        {
            if (cam == null) return;
            float h = Height;
            Vector3 side = rightSide ? transform.right : -transform.right;
            Vector3 look = transform.position + Vector3.up * (h * 0.58f) + transform.forward * 0.35f;
            cam.transform.position = look + side * (h * 2.1f) + Vector3.up * (h * 0.04f);
            cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
        }

        /// <summary>Gros plan trois-quarts (même cadrage que <see cref="MannequinPreview.FrameCloseUp"/>).</summary>
        public void FrameCloseUp(Camera cam, float distanceScale = 1f)
        {
            if (cam == null) return;
            float h = Height;
            Vector3 look = transform.position + new Vector3(0f, h * 0.56f, 0f);
            float dist = h * 1.9f * distanceScale;
            cam.transform.position = look + new Vector3(dist * 0.28f, h * 0.2f, dist);
            cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
        }

        AnimatorInput Input()
        {
            AnimatorInput input = AnimatorInput.Neutral;
            input.Action = _action;
            input.ActionProgress = _progress;
            input.LocalForward = _forward;
            input.Blocking = _action == MannequinAction.Guard;
            return input;
        }

        void Update()
        {
            if (Animator == null) return;
            AnimatorInput input = Input();
            Animator.Apply(in input, Time.deltaTime);
        }
    }
}
