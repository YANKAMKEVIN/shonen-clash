using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Game.Art;
using UnityEngine;

namespace ShonenClash.Game.Combat
{
    /// <summary>
    /// Visuel des projectiles du noyau. Suit la liste <c>MatchModel.Projectiles</c> par différence (création à la première
    /// apparition d'un id, disparition quand l'id n'est plus vivant), ce qui fonctionne aussi pour le client PvP :
    /// <see cref="BeginFrame"/> / <see cref="Report"/> / <see cref="EndFrame"/> avec les projectiles reçus de l'hôte.
    ///
    /// Rendu : boule d'énergie (aura additive + cœur clair) ou rayon (tube <c>ShonenClash/EnergyBeam</c> tiré depuis la main
    /// du lanceur jusqu'à la tête) pour les techniques de type « rayon ». Couleur = énergie du lanceur.
    /// Pool fixe créé au démarrage : aucune allocation ni création d'objet pendant le combat.
    /// </summary>
    public sealed class ProjectileView : MonoBehaviour
    {
        public const int PoolSize = 8;
        /// <summary>Hauteur de vol des projectiles (le noyau est plan).</summary>
        public const float FlightHeight = 1.15f;

        /// <summary>Techniques rendues en rayon continu plutôt qu'en boule (ids du roster).</summary>
        static readonly HashSet<string> BeamIds = new HashSet<string>
        {
            "goku_t1", "goku_ulti", "vegeta_t2", "vegeta_ulti", "byakuya_t2", "ombre_noyau_ulti",
        };

        sealed class Item
        {
            public GameObject Root;
            public Transform Head;
            public Renderer Aura;
            public Renderer Core;
            public Transform Beam;
            public Material BeamMat;
            public Material CoreMat;
            public TrailRenderer Trail;     // traînée des boules d'énergie (ressenti)
            public Material TrailMat;
            public int Id = -1;
            public int Owner;
            public bool InUse;
            public bool Seen;
            public bool IsBeam;
            public bool Dying;
            public float Fade;
            public float Size;
            public float Age;
            public Vector3 Position;
            public Vector3 Origin;
        }

        static Mesh _tube;
        readonly Item[] _items = new Item[PoolSize];
        readonly Dictionary<int, int> _byId = new Dictionary<int, int>(PoolSize * 2);
        FighterController _a, _b;

        /// <summary>Nombre de projectiles visibles (vivants ou en train de disparaître).</summary>
        public int ActiveCount { get; private set; }
        /// <summary>Vrai si au moins un projectile vivant est en vol (cadrage caméra).</summary>
        public bool AnyInFlight { get; private set; }

        public static ProjectileView Create(FighterController a, FighterController b, Material fallbackLit)
        {
            var go = new GameObject("Projectiles");
            var view = go.AddComponent<ProjectileView>();
            view._a = a;
            view._b = b;
            view.Build(fallbackLit);
            return view;
        }

        void Build(Material fallbackLit)
        {
            if (_tube == null) _tube = ArtMeshes.CreateTube(10, "ProjectileBeamTube");
            for (int i = 0; i < PoolSize; i++)
            {
                var it = new Item();
                it.Root = new GameObject("Projectile_" + i);
                it.Root.transform.SetParent(transform, false);

                var head = new GameObject("Head");
                head.transform.SetParent(it.Root.transform, false);
                it.Head = head.transform;
                it.Aura = AuraFactory.Attach(it.Head, Color.white, 2f, Vector3.zero, Vector3.one, fallbackLit);

                var core = new GameObject("Core");
                core.transform.SetParent(it.Head, false);
                core.transform.localScale = Vector3.one * 0.45f;
                core.AddComponent<MeshFilter>().sharedMesh = ArtMeshes.Sphere();
                var cr = core.AddComponent<MeshRenderer>();
                it.CoreMat = ToonMaterials.AuraFlat(Color.white, 2.2f, false, fallbackLit);
                cr.sharedMaterial = it.CoreMat;
                Configure(cr);
                it.Core = cr;

                var beam = new GameObject("Beam");
                beam.transform.SetParent(it.Root.transform, false);
                beam.AddComponent<MeshFilter>().sharedMesh = _tube;
                var br = beam.AddComponent<MeshRenderer>();
                it.BeamMat = ToonMaterials.Beam(Color.white, Color.white, 1.8f, fallbackLit);
                br.sharedMaterial = it.BeamMat;
                Configure(br);
                it.Beam = beam.transform;

                // Traînée : rend la trajectoire lisible (couleur d'énergie posée au lancement ; 1 draw call par tir visible).
                it.Trail = HitVfx.AttachDashTrail(head, Color.white, 0.2f, 0.5f, fallbackLit);
                it.TrailMat = it.Trail != null ? it.Trail.sharedMaterial : null;
                if (it.Trail != null) it.Trail.minVertexDistance = 0.08f;

                it.Root.SetActive(false);
                _items[i] = it;
            }
        }

        static void Configure(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        void OnDestroy()
        {
            for (int i = 0; i < _items.Length; i++)
            {
                Item it = _items[i];
                if (it == null) continue;
                if (it.BeamMat != null) Destroy(it.BeamMat);
                if (it.CoreMat != null) Destroy(it.CoreMat);
                if (it.TrailMat != null) Destroy(it.TrailMat);
            }
        }

        // ------------------------------------------------------------------ synchronisation

        /// <summary>Synchronise avec les projectiles du modèle (mode simulation). Sans allocation.</summary>
        public void SyncFromModel(MatchModel match)
        {
            BeginFrame();
            if (match != null)
            {
                IReadOnlyList<ProjectileModel> list = match.Projectiles;
                for (int i = 0; i < list.Count; i++)
                {
                    ProjectileModel p = list[i];
                    if (p == null || !p.Alive) continue;
                    Report(p.Id, p.Owner, p.TechniqueId, p.Position, p.Radius, p.IsUltimate);
                }
            }
            EndFrame();
        }

        /// <summary>Début d'une synchronisation : tous les projectiles sont marqués « non vus ».</summary>
        public void BeginFrame()
        {
            for (int i = 0; i < _items.Length; i++) _items[i].Seen = false;
        }

        /// <summary>Déclare un projectile vivant (création à la première apparition de son id).</summary>
        public void Report(int id, int owner, string techniqueId, Planar position, float radius, bool isUltimate)
        {
            Item it;
            if (_byId.TryGetValue(id, out int index)) it = _items[index];
            else
            {
                index = Acquire();
                if (index < 0) return;
                it = _items[index];
                Spawn(it, id, owner, techniqueId, radius, isUltimate);
                _byId[id] = index;
                // Tête posée avant d'effacer la traînée : pas de trait depuis l'ancienne position du pool.
                it.Head.position = new Vector3(position.X, FlightHeight, position.Z);
                if (it.Trail != null)
                {
                    it.Trail.Clear();
                    it.Trail.emitting = !it.IsBeam && FeelSettings.Active;
                }
            }
            it.Seen = true;
            it.Position = new Vector3(position.X, FlightHeight, position.Z);
        }

        /// <summary>Fin de synchronisation : les projectiles non déclarés commencent à disparaître.</summary>
        public void EndFrame()
        {
            for (int i = 0; i < _items.Length; i++)
            {
                Item it = _items[i];
                if (it.InUse && !it.Seen && !it.Dying) BeginDeath(it);
            }
        }

        /// <summary>Position visuelle d'un projectile (pour placer l'impact) ; faux s'il est inconnu.</summary>
        public bool TryGetPosition(int id, out Vector3 position)
        {
            if (_byId.TryGetValue(id, out int index) && _items[index].InUse) { position = _items[index].Position; return true; }
            position = default;
            return false;
        }

        /// <summary>Retire immédiatement tous les projectiles (reset de manche).</summary>
        public void Clear()
        {
            for (int i = 0; i < _items.Length; i++) Release(_items[i]);
            _byId.Clear();
            ActiveCount = 0;
            AnyInFlight = false;
        }

        int Acquire()
        {
            for (int i = 0; i < _items.Length; i++) if (!_items[i].InUse) return i;
            // Pool plein : on recycle le plus ancien qui disparaît déjà, sinon le plus ancien tout court.
            int oldest = -1;
            float age = -1f;
            for (int i = 0; i < _items.Length; i++)
            {
                Item it = _items[i];
                float score = it.Age + (it.Dying ? 100f : 0f);
                if (score > age) { age = score; oldest = i; }
            }
            if (oldest >= 0) Release(_items[oldest]);
            return oldest;
        }

        void Spawn(Item it, int id, int owner, string techniqueId, float radius, bool isUltimate)
        {
            FighterController launcher = owner == 0 ? _a : _b;
            Color energy = launcher != null ? launcher.EnergyColor : Color.white;
            Color core = CombatPalette.CoreOf(energy);

            it.Id = id;
            it.Owner = owner;
            it.InUse = true;
            it.Dying = false;
            it.Fade = 1f;
            it.Age = 0f;
            it.IsBeam = (techniqueId != null && BeamIds.Contains(techniqueId));
            it.Size = Mathf.Max(0.35f, radius * 2f) * (isUltimate ? 1.6f : 1.2f);
            it.Origin = launcher != null ? launcher.HandPosition : Vector3.zero;

            AuraFactory.SetEnergy(it.Aura, energy, isUltimate ? 2.6f : 2f);
            if (it.CoreMat != null && it.CoreMat.HasProperty(ToonMaterials.ColorId)) it.CoreMat.SetColor(ToonMaterials.ColorId, core);
            if (it.BeamMat != null)
            {
                if (it.BeamMat.HasProperty(ToonMaterials.ColorId)) it.BeamMat.SetColor(ToonMaterials.ColorId, energy);
                if (it.BeamMat.HasProperty(ToonMaterials.CoreColorId)) it.BeamMat.SetColor(ToonMaterials.CoreColorId, core);
            }
            if (it.Trail != null)
            {
                if (it.TrailMat != null && it.TrailMat.HasProperty(ToonMaterials.ColorId)) it.TrailMat.SetColor(ToonMaterials.ColorId, energy);
                float w = Mathf.Clamp(it.Size * 0.7f, 0.25f, 1.2f);
                it.Trail.startWidth = w;
                it.Trail.time = isUltimate ? 0.32f : 0.2f;
                it.Trail.emitting = false;
            }
            it.Beam.gameObject.SetActive(it.IsBeam);
            it.Root.SetActive(true);
        }

        void BeginDeath(Item it)
        {
            it.Dying = true;
            if (it.Trail != null) it.Trail.emitting = false;
            if (_byId.TryGetValue(it.Id, out int idx) && _items[idx] == it) _byId.Remove(it.Id);
        }

        void Release(Item it)
        {
            if (it.InUse && _byId.TryGetValue(it.Id, out int idx) && _items[idx] == it) _byId.Remove(it.Id);
            it.InUse = false;
            it.Dying = false;
            it.Id = -1;
            if (it.Root.activeSelf) it.Root.SetActive(false);
        }

        // ------------------------------------------------------------------ rendu (chaque frame, appelé par MatchManager)

        public void UpdateVisual(float dt)
        {
            int active = 0;
            bool inFlight = false;
            for (int i = 0; i < _items.Length; i++)
            {
                Item it = _items[i];
                if (!it.InUse) continue;
                it.Age += dt;
                if (it.Dying)
                {
                    it.Fade -= dt / 0.14f;
                    if (it.Fade <= 0f) { Release(it); continue; }
                }
                else inFlight = true;
                active++;

                float pulse = 1f + 0.08f * Mathf.Sin(it.Age * 30f);
                float s = it.Size * it.Fade * pulse;
                it.Head.position = it.Position;
                it.Head.localScale = new Vector3(s, s, s);

                if (it.IsBeam)
                {
                    FighterController launcher = it.Owner == 0 ? _a : _b;
                    if (launcher != null && !it.Dying) it.Origin = launcher.HandPosition;
                    Vector3 delta = it.Position - it.Origin;
                    float len = delta.magnitude;
                    if (len > 0.05f)
                    {
                        float r = it.Size * 0.32f * it.Fade;
                        it.Beam.position = it.Origin;
                        it.Beam.rotation = Quaternion.LookRotation(delta / len, Vector3.up);
                        it.Beam.localScale = new Vector3(r * 2f, r * 2f, len);
                    }
                }
            }
            ActiveCount = active;
            AnyInFlight = inFlight;
        }
    }
}
