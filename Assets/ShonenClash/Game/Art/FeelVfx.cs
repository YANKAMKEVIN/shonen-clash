using UnityEngine;
using UnityEngine.Rendering;

namespace ShonenClash.Game.Art
{
    /// <summary>
    /// Effets de « ressenti » complémentaires de <see cref="HitVfx"/>, à pool fixe et sans allocation par frame :
    /// - éclats (garde brisée, garde parfaite) : un seul maillage dynamique de triangles (1 draw call pour tous les éclats) ;
    /// - traits de vitesse des ruées (dash, ruée, substitution) : un seul maillage dynamique de quads orientés vers la caméra ;
    ///   le même pool sert aux particules montantes des auras de forme (buff d'aura, forme libérée : <see cref="EmitRising"/>) ;
    /// - silhouette de substitution : enveloppe d'aura (fresnel) à la taille du corps qui monte et s'estompe (2 en pool).
    /// Les deux maillages dynamiques utilisent la couleur de sommet (shader ShonenClash/Aura en mode « à plat »), ce qui permet
    /// de mélanger les couleurs d'énergie des deux combattants dans un seul draw call. Un objet n'est actif que s'il a du contenu.
    /// <see cref="EffectTimeScale"/> ralentit ces effets et ceux de <see cref="HitVfx"/> (ralenti de K.O., rendu seulement).
    /// </summary>
    public sealed class FeelVfx : MonoBehaviour
    {
        public static FeelVfx Instance { get; private set; }

        /// <summary>Échelle de temps des effets d'impact (renseignée chaque frame par le directeur du ressenti).</summary>
        public static float EffectTimeScale = 1f;

        const int ShardCount = 24;
        const int StreakCount = 40;
        const int GhostCount = 2;

        struct Shard
        {
            public bool Active;
            public Vector3 Pos, Vel, Spin;
            public Quaternion Rot;
            public float Age, Life, Size;
            public Color32 Color;
        }

        struct Streak
        {
            public bool Active;
            public Vector3 Head, Dir;
            public float Age, Life, Length, Width;
            /// <summary>Vitesse de la tête le long de Dir (0 = trait de vitesse fixe, > 0 = particule montante).</summary>
            public float Speed;
            public Color32 Color;
        }

        sealed class GhostItem
        {
            public Transform T;
            public Material M;
            public bool Active;
            public float Age, Life, Height;
            public Vector3 Feet;
            public Color Color;
        }

        static readonly Vector3[] ShardShape = { new Vector3(-0.5f, -0.35f, 0f), new Vector3(0.55f, -0.2f, 0f), new Vector3(-0.05f, 0.6f, 0f) };

        readonly Shard[] _shards = new Shard[ShardCount];
        readonly Streak[] _streaks = new Streak[StreakCount];
        readonly GhostItem[] _ghosts = new GhostItem[GhostCount];
        Vector3[] _shardVerts, _streakVerts;
        Color32[] _shardColors, _streakColors;
        Mesh _shardMesh, _streakMesh;
        GameObject _shardGo, _streakGo;
        Material _shardMat, _streakMat;
        Camera _cam;

        /// <summary>Crée le gestionnaire (une fois par scène ; renvoie l'existant sinon).</summary>
        public static FeelVfx Create(Material fallbackLit = null)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("FeelVfx");
            var v = go.AddComponent<FeelVfx>();
            v.Build(fallbackLit);
            Instance = v;
            return v;
        }

        void Build(Material fallbackLit)
        {
            _shardVerts = new Vector3[ShardCount * 3];
            _shardColors = new Color32[ShardCount * 3];
            var shardTris = new int[ShardCount * 3];
            for (int i = 0; i < shardTris.Length; i++) shardTris[i] = i;
            _shardMat = ToonMaterials.AuraFlat(Color.white, 2.4f, false, fallbackLit);
            SetCoverage(_shardMat);
            _shardMesh = NewDynamicMesh("FeelShards", _shardVerts, _shardColors, shardTris);
            _shardGo = MakeRenderer("Shards", _shardMesh, _shardMat);

            _streakVerts = new Vector3[StreakCount * 4];
            _streakColors = new Color32[StreakCount * 4];
            var streakTris = new int[StreakCount * 6];
            for (int i = 0; i < StreakCount; i++)
            {
                int v = i * 4, t = i * 6;
                streakTris[t] = v; streakTris[t + 1] = v + 1; streakTris[t + 2] = v + 2;
                streakTris[t + 3] = v + 2; streakTris[t + 4] = v + 1; streakTris[t + 5] = v + 3;
            }
            _streakMat = ToonMaterials.AuraFlat(Color.white, 2f, false, fallbackLit);
            SetCoverage(_streakMat);
            _streakMesh = NewDynamicMesh("FeelStreaks", _streakVerts, _streakColors, streakTris);
            _streakGo = MakeRenderer("Streaks", _streakMesh, _streakMat);

            for (int i = 0; i < GhostCount; i++)
            {
                var g = new GhostItem();
                var go = new GameObject("SubstitutionGhost");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = ArtMeshes.Sphere();
                var r = go.AddComponent<MeshRenderer>();
                g.M = ToonMaterials.Aura(Color.white, 1.6f, fallbackLit);
                r.sharedMaterial = g.M;
                Configure(r);
                go.SetActive(false);
                g.T = go.transform;
                _ghosts[i] = g;
            }
        }

        static void SetCoverage(Material m)
        {
            // Bruit moins troué que l'aura : éclats et traits restent pleins et lisibles.
            if (m != null && m.HasProperty(ToonMaterials.CoverageId)) m.SetFloat(ToonMaterials.CoverageId, 0f);
        }

        static Mesh NewDynamicMesh(string name, Vector3[] verts, Color32[] colors, int[] tris)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.colors32 = colors;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            return mesh;
        }

        GameObject MakeRenderer(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            Configure(r);
            go.SetActive(false);
            return go;
        }

        static void Configure(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        // ------------------------------------------------------------------ API

        /// <summary>Gerbe d'éclats depuis <paramref name="center"/> (garde brisée : nombreux et rapides ; garde parfaite : quelques-uns).</summary>
        public void Shards(Vector3 center, Color color, int count, float speed = 6f, float size = 0.28f)
        {
            Color32 c = color;
            for (int n = 0; n < count; n++)
            {
                int i = AcquireShard();
                Vector3 dir = Random.onUnitSphere;
                if (dir.y < -0.2f) dir.y = -dir.y;
                _shards[i] = new Shard
                {
                    Active = true,
                    Pos = center + dir * 0.15f,
                    Vel = dir * speed * Random.Range(0.55f, 1.1f) + Vector3.up * 1.5f,
                    Spin = Random.insideUnitSphere * 900f,
                    Rot = Random.rotationUniform,
                    Age = 0f,
                    Life = Random.Range(0.35f, 0.6f),
                    Size = size * Random.Range(0.6f, 1.3f),
                    Color = c,
                };
            }
            if (!_shardGo.activeSelf) _shardGo.SetActive(true);
        }

        /// <summary>
        /// Émet des traits de vitesse autour d'un corps en mouvement rapide. <paramref name="accumulator"/> appartient à l'appelant
        /// (un par combattant) : il convertit le débit continu <paramref name="rate"/> (traits/s) en traits entiers.
        /// </summary>
        public void EmitStreaks(Vector3 feet, float height, Vector3 velocity, Color color, float rate, float dt, ref float accumulator)
        {
            velocity.y = 0f;
            float speed = velocity.magnitude;
            if (speed < 0.5f || dt <= 0f) return;
            Vector3 dir = velocity / speed;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            accumulator += rate * dt;
            Color32 c = Color.Lerp(color, Color.white, 0.55f);
            while (accumulator >= 1f)
            {
                accumulator -= 1f;
                int i = AcquireStreak();
                Vector3 offset = side * Random.Range(-0.7f, 0.7f) + Vector3.up * Random.Range(height * 0.15f, height * 1.0f);
                _streaks[i] = new Streak
                {
                    Active = true,
                    Head = feet + offset + dir * Random.Range(-0.2f, 0.4f),
                    Dir = dir,
                    Age = 0f,
                    Life = Random.Range(0.14f, 0.22f),
                    Length = Random.Range(1.1f, 2.3f),
                    Width = Random.Range(0.025f, 0.06f),
                    Color = c,
                };
            }
            if (!_streakGo.activeSelf) _streakGo.SetActive(true);
        }

        /// <summary>
        /// Particules d'aura : courts traits qui montent autour du corps (buff d'aura, forme libérée), dans le pool des traits de
        /// vitesse (même draw call). <paramref name="accumulator"/> appartient à l'appelant (débit continu → particules entières).
        /// </summary>
        public void EmitRising(Vector3 feet, float height, float radius, Color color, float rate, float dt, ref float accumulator)
        {
            if (dt <= 0f || rate <= 0f) return;
            accumulator += rate * dt;
            Color32 c = Color.Lerp(color, Color.white, 0.35f);
            while (accumulator >= 1f)
            {
                accumulator -= 1f;
                int i = AcquireStreak();
                Vector2 ring = Random.insideUnitCircle.normalized * Random.Range(radius * 0.45f, radius);
                _streaks[i] = new Streak
                {
                    Active = true,
                    Head = feet + new Vector3(ring.x, Random.Range(0.05f, height * 0.75f), ring.y),
                    Dir = Vector3.up,
                    Age = 0f,
                    Life = Random.Range(0.35f, 0.6f),
                    Length = Random.Range(0.22f, 0.45f),
                    Width = Random.Range(0.025f, 0.045f),
                    Speed = Random.Range(2.2f, 3.8f),
                    Color = c,
                };
            }
            if (!_streakGo.activeSelf) _streakGo.SetActive(true);
        }

        /// <summary>Silhouette qui s'estompe au point de départ d'une substitution.</summary>
        public void Ghost(Vector3 feet, float height, Color color)
        {
            // Premier libre, sinon le plus ancien.
            GhostItem g = _ghosts[0];
            for (int i = 0; i < GhostCount; i++)
            {
                if (!_ghosts[i].Active) { g = _ghosts[i]; break; }
                if (_ghosts[i].Age > g.Age) g = _ghosts[i];
            }
            g.Active = true;
            g.Age = 0f;
            g.Life = 0.55f;
            g.Height = Mathf.Max(1.2f, height);
            g.Feet = feet;
            g.Color = color;
            g.T.gameObject.SetActive(true);
            ApplyGhost(g, 0f);
        }

        /// <summary>Coupe tous les effets en cours (reset de manche).</summary>
        public void Clear()
        {
            for (int i = 0; i < ShardCount; i++) _shards[i].Active = false;
            for (int i = 0; i < StreakCount; i++) _streaks[i].Active = false;
            for (int i = 0; i < GhostCount; i++) { _ghosts[i].Active = false; _ghosts[i].T.gameObject.SetActive(false); }
            _shardGo.SetActive(false);
            _streakGo.SetActive(false);
        }

        int AcquireShard()
        {
            int oldest = 0;
            float age = -1f;
            for (int i = 0; i < ShardCount; i++)
            {
                if (!_shards[i].Active) return i;
                if (_shards[i].Age > age) { age = _shards[i].Age; oldest = i; }
            }
            return oldest;
        }

        int AcquireStreak()
        {
            int oldest = 0;
            float age = -1f;
            for (int i = 0; i < StreakCount; i++)
            {
                if (!_streaks[i].Active) return i;
                if (_streaks[i].Age > age) { age = _streaks[i].Age; oldest = i; }
            }
            return oldest;
        }

        // ------------------------------------------------------------------ boucle

        void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            float dt = Time.deltaTime * EffectTimeScale;
            if (_shardGo.activeSelf) UpdateShards(dt);
            if (_streakGo.activeSelf) UpdateStreaks(dt);
            for (int i = 0; i < GhostCount; i++)
            {
                GhostItem g = _ghosts[i];
                if (!g.Active) continue;
                g.Age += dt;
                if (g.Age >= g.Life) { g.Active = false; g.T.gameObject.SetActive(false); continue; }
                ApplyGhost(g, g.Age / g.Life);
            }
        }

        void UpdateShards(float dt)
        {
            int active = 0;
            for (int i = 0; i < ShardCount; i++)
            {
                ref Shard s = ref _shards[i];
                int v = i * 3;
                if (s.Active)
                {
                    s.Age += dt;
                    if (s.Age >= s.Life) s.Active = false;
                }
                if (!s.Active)
                {
                    _shardVerts[v] = _shardVerts[v + 1] = _shardVerts[v + 2] = Vector3.zero;
                    continue;
                }
                active++;
                s.Vel += Vector3.down * 14f * dt;
                s.Vel *= 1f - Mathf.Min(1f, 1.5f * dt);
                s.Pos += s.Vel * dt;
                if (s.Pos.y < 0.03f) { s.Pos.y = 0.03f; s.Vel.y = -s.Vel.y * 0.3f; }
                s.Rot = s.Rot * Quaternion.Euler(s.Spin * dt);
                float t = s.Age / s.Life;
                float size = s.Size * (1f - t * t);
                for (int k = 0; k < 3; k++) _shardVerts[v + k] = s.Pos + s.Rot * (ShardShape[k] * size);
                byte a = (byte)(255f * (1f - t));
                Color32 c = new Color32(s.Color.r, s.Color.g, s.Color.b, a);
                _shardColors[v] = _shardColors[v + 1] = _shardColors[v + 2] = c;
            }
            _shardMesh.vertices = _shardVerts;
            _shardMesh.colors32 = _shardColors;
            if (active == 0) _shardGo.SetActive(false);
        }

        void UpdateStreaks(float dt)
        {
            Vector3 camPos = _cam != null ? _cam.transform.position : Vector3.zero;
            int active = 0;
            for (int i = 0; i < StreakCount; i++)
            {
                ref Streak s = ref _streaks[i];
                int v = i * 4;
                if (s.Active)
                {
                    s.Age += dt;
                    if (s.Age >= s.Life) s.Active = false;
                }
                if (!s.Active)
                {
                    _streakVerts[v] = _streakVerts[v + 1] = _streakVerts[v + 2] = _streakVerts[v + 3] = Vector3.zero;
                    continue;
                }
                active++;
                if (s.Speed > 0f) s.Head += s.Dir * (s.Speed * dt);
                float t = s.Age / s.Life;
                // La tête reste (ou monte), la queue rattrape : le trait se rétracte vers l'avant.
                float len = s.Length * (1f - t);
                Vector3 head = s.Head;
                Vector3 tail = head - s.Dir * len;
                Vector3 toCam = camPos - head;
                Vector3 side = Vector3.Cross(s.Dir, toCam);
                float m = side.magnitude;
                side = m > 1e-4f ? side * (s.Width / m) : Vector3.up * s.Width;
                _streakVerts[v] = head - side;
                _streakVerts[v + 1] = head + side;
                _streakVerts[v + 2] = tail - side * 0.2f;
                _streakVerts[v + 3] = tail + side * 0.2f;
                byte aHead = (byte)(230f * (1f - t));
                Color32 ch = new Color32(s.Color.r, s.Color.g, s.Color.b, aHead);
                Color32 ct = new Color32(s.Color.r, s.Color.g, s.Color.b, 0);
                _streakColors[v] = _streakColors[v + 1] = ch;
                _streakColors[v + 2] = _streakColors[v + 3] = ct;
            }
            _streakMesh.vertices = _streakVerts;
            _streakMesh.colors32 = _streakColors;
            if (active == 0) _streakGo.SetActive(false);
        }

        static void ApplyGhost(GhostItem g, float t)
        {
            float h = g.Height;
            float w = Mathf.Lerp(0.75f, 0.45f, t);
            g.T.position = g.Feet + Vector3.up * (h * 0.52f + 0.35f * t);
            g.T.localScale = new Vector3(w, h * Mathf.Lerp(1f, 1.15f, t), w * 0.7f);
            float a = (1f - t) * (1f - t);
            g.M.SetColor(ToonMaterials.ColorId, new Color(g.Color.r, g.Color.g, g.Color.b, a));
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            EffectTimeScale = 1f;
            if (_shardMesh != null) Destroy(_shardMesh);
            if (_streakMesh != null) Destroy(_streakMesh);
            if (_shardMat != null) Destroy(_shardMat);
            if (_streakMat != null) Destroy(_streakMat);
            for (int i = 0; i < GhostCount; i++) if (_ghosts[i] != null && _ghosts[i].M != null) Destroy(_ghosts[i].M);
        }

        // ------------------------------------------------------------------ anneau de charge d'ultime (un par combattant)

        /// <summary>
        /// Anneau au sol qui pulse pendant la charge d'un ultime (le sol « tremble »). Créé une fois par combattant,
        /// enfant du corps ; <see cref="ChargeRing.Update"/> chaque frame avec l'état de charge. 1 draw call quand il est visible.
        /// </summary>
        public sealed class ChargeRing
        {
            readonly Transform _t;
            readonly Material _m;
            float _phase, _level;
            Color _color;

            public ChargeRing(Transform parent, Color color, Material fallbackLit)
            {
                var go = new GameObject("ChargeRing");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = SharedRing();
                var r = go.AddComponent<MeshRenderer>();
                _m = ToonMaterials.AuraFlat(color, 2.6f, false, fallbackLit);
                SetCoverage(_m);
                r.sharedMaterial = _m;
                Configure(r);
                go.SetActive(false);
                _t = go.transform;
                _color = color;
            }

            static Mesh _ring;
            static Mesh SharedRing()
            {
                if (_ring == null) _ring = ArtMeshes.CreateAnnulus(0.82f, 1f, 40, "ChargeRing");
                return _ring;
            }

            /// <param name="charging">Vrai pendant la charge.</param>
            /// <param name="dt">Pas de temps visuel (0 pendant un hit-stop).</param>
            public void Update(bool charging, float dt, float period, float from, float to)
            {
                _level = Mathf.MoveTowards(_level, charging ? 1f : 0f, dt * (charging ? 8f : 4f));
                bool on = _level > 0.01f;
                if (_t.gameObject.activeSelf != on) _t.gameObject.SetActive(on);
                if (!on) { _phase = 0f; return; }
                _phase += dt / Mathf.Max(0.05f, period);
                float t = _phase - Mathf.Floor(_phase);
                float r = Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t));
                _t.localScale = new Vector3(r, 1f, r);
                float a = (1f - t) * _level;
                _m.SetColor(ToonMaterials.ColorId, new Color(_color.r, _color.g, _color.b, a));
            }

            /// <summary>Détruit le matériau (appelé par le propriétaire).</summary>
            public void Dispose()
            {
                if (_m != null) Object.Destroy(_m);
            }
        }
    }
}
