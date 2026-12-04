using System.Collections.Generic;
using UnityEngine;

namespace ShonenClash.Game.Art
{
    /// <summary>
    /// Racine d'une arène construite par <see cref="ArenaBuilder"/> : détruire son GameObject libère les matériaux,
    /// textures et maillages créés. Anime la mer (défilement) et le pulse des émissifs (anneau, cristaux).
    /// </summary>
    public sealed class ArenaRoot : MonoBehaviour
    {
        public ArenaTheme Theme { get; internal set; }
        public Light Sun { get; internal set; }
        public float HalfSize { get; internal set; }

        readonly List<Object> _owned = new List<Object>();

        Material _water;
        Transform _sea;
        float _seaY;
        float _t;

        Material[] _pulseMats = new Material[0];
        Color[] _pulseBase = new Color[0];

        // Noyau fissuré (noyau_final) : fissures et lueurs d'horizon pulsent en décalé, l'anneau central change de couleur.
        Material[] _fissMats = new Material[0];
        Color[] _fissBase = new Color[0];
        Material[] _glowMats = new Material[0];
        Color[] _glowBase = new Color[0];
        Material _cycleRing;
        Color[] _cycleKeys = new Color[0];
        float _cycleSeconds = 8f;

        /// <summary>Confie un objet Unity (matériau, texture, maillage) à l'arène : il sera détruit avec elle.</summary>
        public void Own(Object o) { if (o != null) _owned.Add(o); }

        internal void SetWater(Material water, Transform sea)
        {
            _water = water;
            _sea = sea;
            _seaY = sea != null ? sea.position.y : 0f;
        }

        internal void SetPulse(List<Material> mats, List<Color> baseColors)
        {
            _pulseMats = mats.ToArray();
            _pulseBase = baseColors.ToArray();
        }

        internal void SetFractured(Material[] fissMats, Color[] fissBase, Material[] glowMats, Color[] glowBase,
            Material cycleRing, Color[] cycleKeys, float cycleSeconds)
        {
            _fissMats = fissMats; _fissBase = fissBase;
            _glowMats = glowMats; _glowBase = glowBase;
            _cycleRing = cycleRing; _cycleKeys = cycleKeys; _cycleSeconds = Mathf.Max(0.5f, cycleSeconds);
        }

        /// <summary>Caméra en couleur unie (horizon du thème) : repli propre si le dôme de ciel est absent.</summary>
        public void ApplyToCamera(Camera cam)
        {
            if (cam == null || Theme == null) return;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Theme.SkyHorizon;
        }

        void Update()
        {
            _t += Time.deltaTime;
            if (_water != null) _water.SetTextureOffset(ToonMaterials.BaseMapId, new Vector2(_t * 0.018f, _t * 0.011f));
            if (_sea != null) _sea.position = new Vector3(0f, _seaY + Mathf.Sin(_t * 0.7f) * 0.06f, 0f);
            for (int i = 0; i < _pulseMats.Length; i++)
            {
                if (_pulseMats[i] == null) continue;
                float k = 0.82f + 0.18f * Mathf.Sin(_t * 1.6f + i * 1.3f);
                _pulseMats[i].SetColor(ToonMaterials.EmissionColorId, _pulseBase[i] * k);
            }
            UpdateFractured();
        }

        void UpdateFractured()
        {
            // Quatre fissures, une par univers, décalées d'un quart de période.
            for (int i = 0; i < _fissMats.Length; i++)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(_t * 2.1f + i * Mathf.PI * 0.5f);
                if (_fissMats[i] != null)
                    _fissMats[i].SetColor(ToonMaterials.EmissionColorId, _fissBase[i] * (0.55f + 0.6f * wave));
                if (i < _glowMats.Length && _glowMats[i] != null)
                {
                    Color g = _glowBase[i] * (0.6f + 0.4f * wave);
                    g.a = _glowBase[i].a;
                    _glowMats[i].SetColor(ToonMaterials.ColorId, g);
                }
            }

            // Anneau central : violet, jaune, vert, bleu, rouge-orange, puis retour au violet, en boucle.
            if (_cycleRing != null && _cycleKeys.Length > 1)
            {
                float u = Mathf.Repeat(_t, _cycleSeconds) / _cycleSeconds * (_cycleKeys.Length - 1);
                int k = Mathf.Min(Mathf.FloorToInt(u), _cycleKeys.Length - 2);
                float f = Mathf.SmoothStep(0f, 1f, u - k);
                Color col = Color.Lerp(_cycleKeys[k], _cycleKeys[k + 1], f);
                _cycleRing.SetColor(ToonMaterials.EmissionColorId, col * 1.7f);
                _cycleRing.SetColor(ToonMaterials.BaseColorId, col * 0.5f);
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++)
                if (_owned[i] != null) Destroy(_owned[i]);
            _owned.Clear();
        }
    }

    /// <summary>
    /// Construit par code une arène thématisée : sol à texture procédurale, anneau et liseré de limite, murs, décor
    /// combiné en quelques maillages (un par matériau), dôme de ciel, brouillard, lumière directionnelle et ambiance plate.
    /// Budget : une quinzaine de renderers et aucun caster d'ombre en dehors des combattants ; pas de lumière additionnelle.
    /// </summary>
    public static class ArenaBuilder
    {
        /// <summary>Durée d'un cycle complet de l'anneau central du Noyau fissuré (violet, quatre couleurs, violet).</summary>
        const float CycleSeconds = 8f;

        /// <summary>
        /// Construit l'arène. <paramref name="halfSize"/> est la demi-largeur du terrain de jeu carré (colliders de murs à
        /// ±halfSize, comme l'arène de P0). <paramref name="fallbackLit"/> est le matériau URP Lit de repli si les shaders manquent.
        /// Détruire le GameObject renvoyé (ArenaRoot.gameObject) supprime l'arène. Les paramètres globaux (brouillard,
        /// ambiance) restent ceux du dernier thème construit.
        /// </summary>
        public static ArenaRoot Build(ArenaTheme theme, float halfSize, Material fallbackLit)
        {
            if (theme == null) theme = ArenaTheme.Noyau();
            float h = Mathf.Max(4f, halfSize);
            if (fallbackLit != null && ToonMaterials.DefaultFallbackLit == null) ToonMaterials.DefaultFallbackLit = fallbackLit;

            var rootGo = new GameObject("Arena_" + theme.Id);
            var owner = rootGo.AddComponent<ArenaRoot>();
            owner.Theme = theme;
            owner.HalfSize = h;

            var c = new Ctx
            {
                T = theme,
                H = h,
                Fallback = fallbackLit,
                Root = rootGo.transform,
                Owner = owner,
                Rng = new System.Random(theme.Seed)
            };

            BuildGround(c);
            BuildRing(c);
            BuildWalls(c);
            switch (theme.Decor)
            {
                case DecorKind.Crystals: BuildCrystals(c); break;
                case DecorKind.Desert: BuildDesert(c); break;
                case DecorKind.Forest: BuildForest(c); break;
                case DecorKind.Pagodas: BuildPagodas(c); break;
                case DecorKind.Ship: BuildShip(c); break;
                case DecorKind.Fractured: BuildCrystals(c); BuildFractured(c); break;
            }
            c.Batch.Flush(c.Root, owner, "Batch");
            BuildSky(c);
            BuildEnvironment(c);

            owner.SetPulse(c.PulseMats, c.PulseBase);
            if (theme.Decor == DecorKind.Fractured)
                owner.SetFractured(c.FissMats.ToArray(), c.FissBase.ToArray(), c.GlowMats.ToArray(), c.GlowBase.ToArray(),
                    c.CycleRing, c.CycleKeys, CycleSeconds);
            if (Camera.main != null) owner.ApplyToCamera(Camera.main);
            return owner;
        }

        // ------------------------------------------------------------------ Contexte de construction

        sealed class Ctx
        {
            public ArenaTheme T;
            public float H;
            public Material Fallback;
            public Transform Root;
            public ArenaRoot Owner;
            public System.Random Rng;
            public readonly DecorBatch Batch = new DecorBatch();
            public readonly List<Material> PulseMats = new List<Material>();
            public readonly List<Color> PulseBase = new List<Color>();

            // Noyau fissuré (noyau_final)
            public readonly List<Material> FissMats = new List<Material>();
            public readonly List<Color> FissBase = new List<Color>();
            public readonly List<Material> GlowMats = new List<Material>();
            public readonly List<Color> GlowBase = new List<Color>();
            public Material CycleRing;
            public Color[] CycleKeys;

            // Étendue du sol (rectangle) : carré pour la plupart des thèmes, allongé pour le pont du navire.
            public float GroundMinX, GroundMaxX, GroundMinZ, GroundMaxZ;

            public float R(float a, float b) { return a + (float)Rng.NextDouble() * (b - a); }

            /// <summary>Matériau toon peu coûteux : contour optionnel, rim discret, émissif pulsant en option.</summary>
            public Material Mat(Color color, Color? emission = null, float outline = 0f, bool pulse = false)
            {
                Material m = ToonMaterials.Toon(color, emission, outline, Fallback);
                ToonMaterials.SetRim(m, Color.white, emission.HasValue ? 0f : 0.18f, 3f);
                Owner.Own(m);
                if (pulse && emission.HasValue) { PulseMats.Add(m); PulseBase.Add(emission.Value); }
                return m;
            }

            public void Add(Material m, Mesh mesh, Vector3 pos, Vector3 scale, Vector3 euler)
            {
                Batch.Add(m, mesh, pos, Quaternion.Euler(euler), scale);
            }

            public void Box(Material m, Vector3 center, Vector3 size, float yaw = 0f)
            {
                Batch.Add(m, ArtMeshes.Cube(), center, Quaternion.Euler(0f, yaw, 0f), size);
            }

            /// <summary>Position sur le sol à un rayon donné et un angle donné (degrés).</summary>
            public static Vector3 Polar(float radius, float angleDeg)
            {
                float a = angleDeg * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
        }

        // ------------------------------------------------------------------ Combinaison de maillages

        /// <summary>Accumule des maillages par matériau puis les fusionne : un renderer (donc un draw call) par matériau.</summary>
        sealed class DecorBatch
        {
            readonly List<Material> _mats = new List<Material>();
            readonly List<List<CombineInstance>> _lists = new List<List<CombineInstance>>();

            public void Add(Material m, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale)
            {
                int i = _mats.IndexOf(m);
                if (i < 0)
                {
                    _mats.Add(m);
                    _lists.Add(new List<CombineInstance>());
                    i = _mats.Count - 1;
                }
                _lists[i].Add(new CombineInstance { mesh = mesh, subMeshIndex = 0, transform = Matrix4x4.TRS(pos, rot, scale) });
            }

            public void Flush(Transform parent, ArenaRoot owner, string prefix)
            {
                for (int i = 0; i < _mats.Count; i++)
                {
                    var list = _lists[i];
                    if (list.Count == 0) continue;
                    long verts = 0;
                    for (int k = 0; k < list.Count; k++) verts += list[k].mesh.vertexCount;

                    var mesh = new Mesh { name = prefix + "_" + _mats[i].name + "_" + i };
                    if (verts > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.CombineMeshes(list.ToArray(), true, true, false);
                    mesh.RecalculateBounds();
                    owner.Own(mesh);

                    var go = new GameObject(mesh.name);
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = _mats[i];
                    SetupRenderer(r);
                }
                _mats.Clear();
                _lists.Clear();
            }
        }

        /// <summary>Réglages de renderer d'arène : aucun caster d'ombre, pas de sondes (budget mobile).</summary>
        static void SetupRenderer(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        static GameObject MakeMeshObject(Ctx c, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(c.Root, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            SetupRenderer(r);
            return go;
        }

        // ------------------------------------------------------------------ Sol, anneau, murs

        static void BuildGround(Ctx c)
        {
            ArenaTheme t = c.T;
            float h = c.H;
            bool ship = t.Decor == DecorKind.Ship;

            float minX = -(h + 4f), maxX = h + 4f, minZ = -(h + 4f), maxZ = h + 4f;
            float thick = 0.5f;
            if (ship) { minX = -(h + 3f); maxX = h + 3f; minZ = -(h + 3f); maxZ = h + 16f; thick = 1.2f; }
            c.GroundMinX = minX; c.GroundMaxX = maxX; c.GroundMinZ = minZ; c.GroundMaxZ = maxZ;
            float gx = maxX - minX, gz = maxZ - minZ;
            Vector3 center = new Vector3((minX + maxX) * 0.5f, -thick * 0.5f, (minZ + maxZ) * 0.5f);

            // Texture du sol : u suit l'axe Z et v l'axe X sur la face haute du cube de ArtMeshes.
            Texture2D tex = ProceduralTextures.Create(t.Pattern, t.GroundA, t.GroundB, 256, t.Seed);
            c.Owner.Own(tex);
            Material groundMat = c.Mat(Color.white, null, 0f);
            ToonMaterials.SetRim(groundMat, Color.white, 0f);
            ToonMaterials.SetBaseMap(groundMat, tex, new Vector2(gz / t.GroundTileSize, gx / t.GroundTileSize));

            var ground = MakeMeshObject(c, "Ground", ArtMeshes.Cube(), groundMat, center, new Vector3(gx, thick, gz));
            ground.AddComponent<BoxCollider>();
            // Le sol reçoit les ombres des combattants.
            ground.GetComponent<Renderer>().receiveShadows = true;

            if (ship)
            {
                // Mer animée sous le pont.
                Texture2D sea = ProceduralTextures.Create(GroundPattern.Water, t.OuterGround * 0.75f, Color.Lerp(t.OuterGround, Color.white, 0.35f), 128, t.Seed + 1);
                c.Owner.Own(sea);
                Material seaMat = c.Mat(Color.white, null, 0f);
                ToonMaterials.SetRim(seaMat, Color.white, 0f);
                const float seaTile = 14f;
                ToonMaterials.SetBaseMap(seaMat, sea, new Vector2(900f / seaTile, 900f / seaTile));
                var seaGo = MakeMeshObject(c, "Sea", ArtMeshes.Cube(), seaMat, new Vector3(0f, -3.1f, 0f), new Vector3(900f, 0.2f, 900f));
                seaGo.GetComponent<Renderer>().receiveShadows = false;
                c.Owner.SetWater(seaMat, seaGo.transform);

                // Coque sous le pont.
                Material hull = c.Mat(t.GroundA * 0.55f, null, 0f);
                c.Box(hull, new Vector3(center.x, -thick - 1.4f, center.z), new Vector3(gx - 1.6f, 2.8f, gz - 3.5f));
            }
            else
            {
                // Sol étendu au-delà de l'arène : même texture, plus grande répétition, teinte propre.
                Material outer = c.Mat(t.OuterGround, null, 0f);
                ToonMaterials.SetRim(outer, Color.white, 0f);
                float tile = t.GroundTileSize * 2.5f;
                ToonMaterials.SetBaseMap(outer, tex, new Vector2(900f / tile, 900f / tile));
                var og = MakeMeshObject(c, "OuterGround", ArtMeshes.Cube(), outer, new Vector3(0f, -0.53f, 0f), new Vector3(900f, 1f, 900f));
                og.GetComponent<Renderer>().receiveShadows = false;
            }
        }

        static void BuildRing(Ctx c)
        {
            ArenaTheme t = c.T;
            float h = c.H;
            Color glow = t.Ring * t.RingGlow;
            glow.a = 1f;
            Material ringMat = c.Mat(t.Ring * 0.55f, glow, 0f, true);

            // Liseré carré le long des murs invisibles.
            const float w = 0.3f, y = 0.015f;
            c.Box(ringMat, new Vector3(0f, y, h - w * 0.5f), new Vector3(2f * h, 0.03f, w));
            c.Box(ringMat, new Vector3(0f, y, -h + w * 0.5f), new Vector3(2f * h, 0.03f, w));
            c.Box(ringMat, new Vector3(h - w * 0.5f, y, 0f), new Vector3(w, 0.03f, 2f * h));
            c.Box(ringMat, new Vector3(-h + w * 0.5f, y, 0f), new Vector3(w, 0.03f, 2f * h));

            // Anneau central de repère de distance.
            Mesh ring = ArtMeshes.CreateAnnulus(h * 0.5f, h * 0.5f + 0.22f, 72, "ArenaRing");
            c.Owner.Own(ring);
            Material centralMat = ringMat;
            if (t.Decor == DecorKind.Fractured)
            {
                // Noyau fissuré : l'anneau central a son propre matériau, animé par ArenaRoot (le liseré reste violet).
                c.CycleKeys = new[]
                {
                    t.Ring, ArenaTheme.CimesAmbre().Energy, ArenaTheme.ValLanternes().Energy,
                    ArenaTheme.CiteCloches().Energy, ArenaTheme.ArchipelMarees().Energy, t.Ring
                };
                centralMat = c.Mat(t.Ring * 0.5f, glow, 0f, false);
                c.CycleRing = centralMat;
            }
            c.Batch.Add(centralMat, ring, new Vector3(0f, 0.02f, 0f), Quaternion.identity, Vector3.one);
        }

        static void BuildWalls(Ctx c)
        {
            ArenaTheme t = c.T;
            float h = c.H;

            // Colliders invisibles : mêmes positions que l'arène de P0 (face intérieure à ±h), 4 m de haut.
            var walls = new GameObject("Walls");
            walls.transform.SetParent(c.Root, false);
            AddWallCollider(walls.transform, "Wall_N", new Vector3(0f, 2f, h + 0.5f), new Vector3(2f * h + 2f, 4f, 1f));
            AddWallCollider(walls.transform, "Wall_S", new Vector3(0f, 2f, -h - 0.5f), new Vector3(2f * h + 2f, 4f, 1f));
            AddWallCollider(walls.transform, "Wall_E", new Vector3(h + 0.5f, 2f, 0f), new Vector3(1f, 4f, 2f * h + 2f));
            AddWallCollider(walls.transform, "Wall_W", new Vector3(-h - 0.5f, 2f, 0f), new Vector3(1f, 4f, 2f * h + 2f));

            if (t.Walls == WallStyle.LowWall)
            {
                Material wall = c.Mat(t.Wall, null, 0f);
                Material trim = c.Mat(new Color(0.62f, 0.2f, 0.22f), null, 0f);
                float ht = 1.1f, th = 0.5f;
                c.Box(wall, new Vector3(0f, ht * 0.5f, h + th * 0.5f), new Vector3(2f * h + 2f * th, ht, th));
                c.Box(wall, new Vector3(0f, ht * 0.5f, -h - th * 0.5f), new Vector3(2f * h + 2f * th, ht, th));
                c.Box(wall, new Vector3(h + th * 0.5f, ht * 0.5f, 0f), new Vector3(th, ht, 2f * h));
                c.Box(wall, new Vector3(-h - th * 0.5f, ht * 0.5f, 0f), new Vector3(th, ht, 2f * h));
                // Liséré rouge sur le dessus et piliers aux coins.
                c.Box(trim, new Vector3(0f, ht + 0.05f, h + th * 0.5f), new Vector3(2f * h + 2f * th + 0.1f, 0.1f, th + 0.12f));
                c.Box(trim, new Vector3(0f, ht + 0.05f, -h - th * 0.5f), new Vector3(2f * h + 2f * th + 0.1f, 0.1f, th + 0.12f));
                c.Box(trim, new Vector3(h + th * 0.5f, ht + 0.05f, 0f), new Vector3(th + 0.12f, 0.1f, 2f * h));
                c.Box(trim, new Vector3(-h - th * 0.5f, ht + 0.05f, 0f), new Vector3(th + 0.12f, 0.1f, 2f * h));
                float p = h + th * 0.5f;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        c.Add(wall, ArtMeshes.Cylinder(), new Vector3(sx * p, 0f, sz * p), new Vector3(1.0f, 2.4f, 1.0f), Vector3.zero);
                        c.Add(trim, ArtMeshes.Cylinder(), new Vector3(sx * p, 2.4f, sz * p), new Vector3(1.25f, 0.18f, 1.25f), Vector3.zero);
                    }
            }
            else if (t.Walls == WallStyle.Balustrade)
            {
                Material wood = c.Mat(t.Wall, null, 0f);
                float x0 = c.GroundMinX + 0.3f, x1 = c.GroundMaxX - 0.3f, z0 = c.GroundMinZ + 0.3f, z1 = c.GroundMaxZ - 0.3f;
                // Lisses haute et basse.
                c.Box(wood, new Vector3(0f, 0.95f, z0), new Vector3(x1 - x0, 0.14f, 0.14f));
                c.Box(wood, new Vector3(0f, 0.95f, z1), new Vector3(x1 - x0, 0.14f, 0.14f));
                c.Box(wood, new Vector3(x0, 0.95f, (z0 + z1) * 0.5f), new Vector3(0.14f, 0.14f, z1 - z0));
                c.Box(wood, new Vector3(x1, 0.95f, (z0 + z1) * 0.5f), new Vector3(0.14f, 0.14f, z1 - z0));
                c.Box(wood, new Vector3(0f, 0.45f, z0), new Vector3(x1 - x0, 0.1f, 0.1f));
                c.Box(wood, new Vector3(0f, 0.45f, z1), new Vector3(x1 - x0, 0.1f, 0.1f));
                c.Box(wood, new Vector3(x0, 0.45f, (z0 + z1) * 0.5f), new Vector3(0.1f, 0.1f, z1 - z0));
                c.Box(wood, new Vector3(x1, 0.45f, (z0 + z1) * 0.5f), new Vector3(0.1f, 0.1f, z1 - z0));
                // Poteaux tous les ~2 m.
                int nx = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 2f));
                int nz = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) / 2f));
                for (int i = 0; i <= nx; i++)
                {
                    float x = Mathf.Lerp(x0, x1, (float)i / nx);
                    c.Box(wood, new Vector3(x, 0.55f, z0), new Vector3(0.22f, 1.1f, 0.22f));
                    c.Box(wood, new Vector3(x, 0.55f, z1), new Vector3(0.22f, 1.1f, 0.22f));
                }
                for (int i = 1; i < nz; i++)
                {
                    float z = Mathf.Lerp(z0, z1, (float)i / nz);
                    c.Box(wood, new Vector3(x0, 0.55f, z), new Vector3(0.22f, 1.1f, 0.22f));
                    c.Box(wood, new Vector3(x1, 0.55f, z), new Vector3(0.22f, 1.1f, 0.22f));
                }
            }
        }

        static void AddWallCollider(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        // ------------------------------------------------------------------ Ciel et environnement

        static void BuildSky(Ctx c)
        {
            ArenaTheme t = c.T;
            Material sky = ToonMaterials.Sky(t.SkyTop, t.SkyHorizon, t.SkyBottom);
            if (sky == null) return; // repli : couleur de fond de la caméra (ArenaRoot.ApplyToCamera)
            c.Owner.Own(sky);
            // Dôme de 150 m de rayon ; le shader le colle au plan lointain, sa taille importe peu.
            MakeMeshObject(c, "SkyDome", ArtMeshes.Sphere(), sky, Vector3.zero, Vector3.one * 300f);
        }

        static void BuildEnvironment(Ctx c)
        {
            ArenaTheme t = c.T;

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(c.Root, false);
            sunGo.transform.rotation = Quaternion.Euler(t.LightEuler);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = t.LightColor;
            sun.intensity = t.LightIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            c.Owner.Sun = sun;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = t.Ambient;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = t.Fog;
            RenderSettings.fogStartDistance = t.FogStart;
            RenderSettings.fogEndDistance = t.FogEnd;
        }

        // ------------------------------------------------------------------ Décors

        static void BuildCrystals(Ctx c)
        {
            ArenaTheme t = c.T;
            float h = c.H;
            Material purple = c.Mat(new Color(0.22f, 0.08f, 0.45f), t.Energy * 0.95f, 0f, true);
            Material cyan = c.Mat(new Color(0.08f, 0.25f, 0.45f), new Color(0.2f, 0.75f, 1f) * 0.85f, 0f, true);
            Material pylon = c.Mat(new Color(0.14f, 0.1f, 0.24f), null, 0.012f);

            // Règle de lisibilité : rien de plus haut que 6 m à moins de 2 × demi-largeur du centre (hors pylônes fins).
            // Les dalles flottantes d'avant ont été retirées : elles passaient devant les barres de PV en caméra de combat.
            const int clusters = 16;
            for (int i = 0; i < clusters; i++)
            {
                float ang = (i + c.R(-0.3f, 0.3f)) / clusters * 360f;
                Vector3 center = Ctx.Polar(c.R(h * 2.4f, h * 3.2f), ang);
                int n = 2 + c.Rng.Next(3);
                Material mat = (i % 3 == 2) ? cyan : purple;
                for (int k = 0; k < n; k++)
                {
                    float height = c.R(3f, 9f) * (k == 0 ? 1.35f : 1f);
                    float w = height * c.R(0.28f, 0.42f);
                    Vector3 off = k == 0 ? Vector3.zero : new Vector3(c.R(-2.5f, 2.5f), 0f, c.R(-2.5f, 2.5f));
                    c.Add(mat, ArtMeshes.Crystal(), center + off + Vector3.down * 0.4f, new Vector3(w, height, w),
                        new Vector3(c.R(-14f, 14f), c.R(0f, 360f), c.R(-14f, 14f)));
                }
            }

            // Pylônes aux diagonales, couronnés d'un grand cristal.
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = Ctx.Polar(h * 2.7f, 45f + 90f * i);
                c.Add(pylon, ArtMeshes.Cylinder(), p, new Vector3(2.4f, 14f, 2.4f), Vector3.zero);
                c.Add(purple, ArtMeshes.Crystal(), p + Vector3.up * 13.5f, new Vector3(3.5f, 7f, 3.5f), new Vector3(0f, c.R(0f, 360f), 0f));
            }
        }

        // ------------------------------------------------------------------ Noyau fissuré (noyau_final)

        /// <summary>
        /// Quatre fissures lumineuses partant du centre (axes +X, +Z, -X, -Z : Souffle, Encre, Résonance, Marée) et, au-delà de
        /// chacune, un quart de décor fantôme emprunté au monde correspondant, reculé au-delà de 2 × demi-largeur.
        /// Les cristaux et pylônes du Noyau (<see cref="BuildCrystals"/>) restent devant. Renderers ajoutés par rapport
        /// à « noyau » : 4 fissures, 1 anneau central, 4 lueurs d'horizon et 9 matériaux de décor fantôme, soit 18.
        /// </summary>
        static void BuildFractured(Ctx c)
        {
            float h = c.H;
            Color[] world =
            {
                ArenaTheme.CimesAmbre().Energy,       // +X : ambre du Souffle
                ArenaTheme.ValLanternes().Energy,     // +Z : vert de l'Encre
                ArenaTheme.CiteCloches().Energy,    // -X : bleu spirituel
                ArenaTheme.ArchipelMarees().Energy      // -Z : corail de la Marée
            };
            float[] axis = { 0f, 90f, 180f, 270f };

            // Fissures : un matériau émissif par univers, animé par ArenaRoot avec un quart de période de décalage.
            for (int i = 0; i < 4; i++)
            {
                Color e = world[i];
                Material m = c.Mat(e * 0.5f, e * 1.1f, 0f, false);
                c.FissMats.Add(m);
                c.FissBase.Add(e * 1.1f);
                BuildFissure(c, m, axis[i], h * 2.1f, 0.5f);
            }

            // Lueurs d'horizon : quads additifs (shader Aura à plat) très loin derrière chaque quart.
            for (int i = 0; i < 4; i++)
            {
                Color e = world[i];
                e.a = 0.9f;
                Material g = ToonMaterials.AuraFlat(e, 3.4f, true, c.Fallback);
                g.SetFloat(ToonMaterials.ScaleId, 0.1f);
                g.SetFloat(ToonMaterials.SpeedId, 0.35f);
                c.Owner.Own(g);
                c.GlowMats.Add(g);
                c.GlowBase.Add(e);
                Vector3 dir = Ctx.Polar(1f, axis[i]);
                var go = MakeMeshObject(c, "HorizonGlow_" + i, ArtMeshes.Quad(), g, dir * 70f + Vector3.up * 4f, new Vector3(90f, 40f, 1f));
                go.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            }

            BuildGhostDesert(c, world[0], axis[0]);
            BuildGhostForest(c, world[1], axis[1]);
            BuildGhostPagodas(c, world[2], axis[2]);
            BuildGhostShip(c, world[3], axis[3]);
        }

        /// <summary>Fissure en marche aléatoire du centre vers <paramref name="axisDeg"/>, avec quelques branches courtes.</summary>
        static void BuildFissure(Ctx c, Material m, float axisDeg, float length, float width)
        {
            Vector3 dir = Ctx.Polar(1f, axisDeg);
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            const int n = 16;
            const float r0 = 0.4f;
            Vector3 prev = dir * r0;
            float lateral = 0f;
            float branchSign = c.Rng.NextDouble() < 0.5 ? 1f : -1f;
            for (int i = 1; i <= n; i++)
            {
                float u = (float)i / n;
                float r = Mathf.Lerp(r0, length, u);
                lateral = Mathf.Clamp(lateral + c.R(-0.9f, 0.9f), -2.2f, 2.2f);
                Vector3 p = dir * r + side * lateral;
                float w = Mathf.Lerp(width, width * 0.45f, u);
                FissureSegment(c, m, prev, p, w);

                if (i % 4 == 2)
                {
                    // Branche : trois tronçons qui s'écartent de l'axe de 30 à 55 degrés, de plus en plus fins.
                    float bAng = axisDeg + branchSign * c.R(30f, 55f);
                    branchSign = -branchSign;
                    Vector3 bd = Ctx.Polar(1f, bAng);
                    Vector3 bPrev = p;
                    for (int k = 1; k <= 3; k++)
                    {
                        Vector3 bp = p + bd * (k * c.R(0.9f, 1.6f)) + new Vector3(c.R(-0.35f, 0.35f), 0f, c.R(-0.35f, 0.35f));
                        FissureSegment(c, m, bPrev, bp, w * (0.7f - 0.15f * k));
                        bPrev = bp;
                    }
                }
                prev = p;
            }
        }

        static void FissureSegment(Ctx c, Material m, Vector3 a, Vector3 b, float width)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            float yaw = -Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
            // Légèrement plus long que le tronçon pour que les joints ne laissent pas de trou.
            c.Box(m, (a + b) * 0.5f + Vector3.up * 0.03f, new Vector3(len * 1.12f, 0.04f, Mathf.Max(0.08f, width)), yaw);
        }

        /// <summary>Teinte fantomatique : désaturée, tirée vers le violet du Noyau, un peu assombrie.</summary>
        static Color Ghostly(Color col)
        {
            float g = col.grayscale;
            Color d = Color.Lerp(col, new Color(g, g, g, 1f), 0.6f);
            d = Color.Lerp(d, new Color(0.42f, 0.3f, 0.65f, 1f), 0.45f) * 0.62f;
            d.a = 1f;
            return d;
        }

        /// <summary>Matériau de décor fantôme : couleur désaturée plus un léger émissif de la couleur de l'univers.</summary>
        static Material GhostMat(Ctx c, Color col, Color world)
        {
            return c.Mat(Ghostly(col), world * 0.12f, 0f, false);
        }

        /// <summary>Point d'un quart de décor : l'écart d'angle reste dans ±36 degrés de l'axe (loin des pylônes en diagonale).</summary>
        static Vector3 QuarterPoint(float radius, float axisDeg, float offsetDeg)
        {
            return Ctx.Polar(radius, axisDeg + offsetDeg);
        }

        static void BuildGhostDesert(Ctx c, Color world, float axis)
        {
            float h = c.H;
            Material rock = GhostMat(c, new Color(0.66f, 0.4f, 0.22f), world);
            Material band = GhostMat(c, new Color(0.82f, 0.56f, 0.3f), world);
            const int mesas = 5;
            for (int i = 0; i < mesas; i++)
            {
                float w = c.R(8f, 14f);
                float hh = c.R(4f, 7f);
                Vector3 p = QuarterPoint(c.R(h * 3.3f + w * 0.5f, h * 4.6f), axis, Mathf.Lerp(-32f, 32f, (i + c.R(-0.2f, 0.2f) + 0.5f) / mesas));
                c.Add(rock, ArtMeshes.Cylinder(), p, new Vector3(w, hh, w), new Vector3(0f, c.R(0f, 360f), 0f));
                c.Add(band, ArtMeshes.Cylinder(), p + Vector3.up * hh, new Vector3(w * 0.86f, 1.6f, w * 0.86f), Vector3.zero);
            }
            for (int i = 0; i < 4; i++)
            {
                float w = c.R(2.5f, 4f);
                c.Add(band, ArtMeshes.Cone(), QuarterPoint(c.R(h * 4.4f, h * 5.6f), axis, c.R(-34f, 34f)), new Vector3(w, c.R(5f, 8f), w), Vector3.zero);
            }
        }

        static void BuildGhostForest(Ctx c, Color world, float axis)
        {
            float h = c.H;
            Material trunk = GhostMat(c, new Color(0.32f, 0.19f, 0.1f), world);
            Material leaf = GhostMat(c, new Color(0.16f, 0.46f, 0.18f), world);
            const int count = 9;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = QuarterPoint(c.R(h * 3.3f, h * 4.8f), axis, Mathf.Lerp(-34f, 34f, (i + c.R(-0.3f, 0.3f) + 0.5f) / count));
                float trunkH = c.R(3f, 4.5f);
                float trunkW = c.R(0.9f, 1.4f);
                c.Add(trunk, ArtMeshes.Cylinder(), p, new Vector3(trunkW, trunkH, trunkW), Vector3.zero);
                if (i % 2 == 0)
                {
                    float s = c.R(1f, 1.4f);
                    for (int k = 0; k < 3; k++)
                    {
                        float w = (4.2f - k * 1f) * s;
                        c.Add(leaf, ArtMeshes.Cone(), p + Vector3.up * (trunkH * 0.4f + k * trunkH * 0.3f), new Vector3(w, trunkH * 0.6f, w), new Vector3(0f, c.R(0f, 360f), 0f));
                    }
                }
                else
                {
                    float w = c.R(3.5f, 5f);
                    c.Add(leaf, ArtMeshes.Sphere(), p + Vector3.up * (trunkH + w * 0.2f), new Vector3(w, w * 0.85f, w), Vector3.zero);
                }
            }
        }

        static void BuildGhostPagodas(Ctx c, Color world, float axis)
        {
            float h = c.H;
            Material wall = GhostMat(c, new Color(0.93f, 0.94f, 0.98f), world);
            Material roof = GhostMat(c, new Color(0.22f, 0.38f, 0.68f), world);
            const int count = 4;
            for (int i = 0; i < count; i++)
            {
                float ang = axis + Mathf.Lerp(-30f, 30f, (i + c.R(-0.15f, 0.15f) + 0.5f) / count);
                float w = c.R(8f, 11f);
                Vector3 p = Ctx.Polar(c.R(h * 3.4f + w * 0.8f, h * 4.4f), ang);
                float yaw = -ang + 90f;
                const int tiers = 2;
                float y = 0f;
                for (int k = 0; k < tiers; k++)
                {
                    float wt = w * (1f - 0.2f * k);
                    const float ht = 2.8f;
                    c.Box(wall, p + new Vector3(0f, y + ht * 0.5f, 0f), new Vector3(wt, ht, wt), yaw);
                    c.Add(roof, ArtMeshes.Pyramid(), p + new Vector3(0f, y + ht, 0f), new Vector3(wt * 2.1f, 1.8f, wt * 2.1f), new Vector3(0f, 45f + yaw, 0f));
                    y += ht + 0.4f;
                }
            }
            // Tronçon d'enceinte lointain, tangent à l'axe du quart.
            Vector3 wp = Ctx.Polar(h * 5f, axis);
            c.Box(wall, wp + Vector3.up * 2.5f, new Vector3(40f, 5f, 2f), -axis + 90f);
            c.Box(roof, wp + Vector3.up * 5.2f, new Vector3(41f, 0.5f, 3f), -axis + 90f);
        }

        /// <summary>Quart de la Marée (axe -Z, 270 degrés) : le mât et ses voiles se déploient selon X, la mer s'étale en disques plats.</summary>
        static void BuildGhostShip(Ctx c, Color world, float axis)
        {
            float h = c.H;
            Material wood = GhostMat(c, new Color(0.42f, 0.27f, 0.14f), world);
            Material cloth = GhostMat(c, new Color(0.96f, 0.91f, 0.8f), world);
            Material sea = GhostMat(c, new Color(0.1f, 0.4f, 0.65f), world);

            // Petit navire lointain (mât 7 m, voiles 4 m) : hors de l'axe de la caméra de combat.
            float mastR = h * 5.2f;
            Vector3 b = Ctx.Polar(mastR, axis);
            c.Add(wood, ArtMeshes.Cylinder(), b, new Vector3(0.35f, 7f, 0.35f), Vector3.zero);
            AddYard(c, wood, b + Vector3.up * 6.2f, 3.6f);
            AddYard(c, wood, b + Vector3.up * 3.6f, 4f);
            c.Box(cloth, b + new Vector3(0f, 4.9f, 0.2f), new Vector3(3.4f, 2.2f, 0.1f));
            c.Box(cloth, b + new Vector3(0f, 2.4f, 0.2f), new Vector3(3.8f, 2f, 0.1f));
            c.Box(wood, b + new Vector3(0f, 0.5f, -0.5f), new Vector3(6f, 1f, 2.4f));

            for (int i = 0; i < 3; i++)
            {
                float d = c.R(14f, 22f);
                Vector3 p = QuarterPoint(c.R(h * 2f + d * 0.5f + 2f, h * 4.4f), axis, Mathf.Lerp(-26f, 26f, (i + 0.5f) / 3f) + c.R(-4f, 4f));
                // Pas sous la coque : on écarte les disques du mât.
                if ((p - b).sqrMagnitude < 14f * 14f) p += (p - b).normalized * 14f;
                c.Add(sea, ArtMeshes.Cylinder(), new Vector3(p.x, 0.02f, p.z), new Vector3(d, 0.1f, d), Vector3.zero);
            }
        }


        static void BuildDesert(Ctx c)
        {
            float h = c.H;
            Material rock = c.Mat(new Color(0.66f, 0.4f, 0.22f), null, 0.012f);
            Material band = c.Mat(new Color(0.82f, 0.56f, 0.3f), null, 0.012f);
            Material dune = c.Mat(new Color(0.88f, 0.68f, 0.38f), null, 0f);

            // Mesas : socle sombre, bandeau clair au sommet.
            for (int i = 0; i < 10; i++)
            {
                float w = c.R(8f, 14f);
                float hh = c.R(8f, 18f);
                // Le bord proche de la mesa reste au-delà de 2 × demi-largeur (rien de haut dans le champ de la caméra).
                Vector3 p = Ctx.Polar(c.R(Mathf.Max(h * 2.1f, h * 2f + w * 0.5f + 1f), h * 3.6f + w), (i + c.R(-0.25f, 0.25f)) / 10f * 360f);
                c.Add(rock, ArtMeshes.Cylinder(), p, new Vector3(w, hh, w), new Vector3(0f, c.R(0f, 360f), 0f));
                c.Add(band, ArtMeshes.Cylinder(), p + Vector3.up * hh, new Vector3(w * 0.86f, 1.6f, w * 0.86f), Vector3.zero);
            }

            // Rochers à demi enterrés.
            for (int i = 0; i < 24; i++)
            {
                Vector3 p = Ctx.Polar(c.R(h * 1.8f, h * 2.9f), c.R(0f, 360f));
                float s = c.R(2f, 5f);
                p.y = s * 0.15f;
                c.Add(rock, ArtMeshes.Sphere(), p, new Vector3(s, s * c.R(0.6f, 0.9f), s * c.R(0.8f, 1.2f)), new Vector3(0f, c.R(0f, 360f), 0f));
            }

            // Aiguilles rocheuses lointaines.
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = Ctx.Polar(c.R(h * 3.4f, h * 5f), c.R(0f, 360f));
                float w = c.R(3f, 6f);
                c.Add(band, ArtMeshes.Cone(), p, new Vector3(w, c.R(14f, 26f), w), Vector3.zero);
            }

            // Dunes basses à l'horizon.
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = Ctx.Polar(c.R(h * 4.2f, h * 6.5f), c.R(0f, 360f));
                p.y = -1.5f;
                c.Add(dune, ArtMeshes.Sphere(), p, new Vector3(c.R(30f, 50f), c.R(7f, 12f), c.R(24f, 40f)), new Vector3(0f, c.R(0f, 360f), 0f));
            }
        }

        static void BuildForest(Ctx c)
        {
            float h = c.H;
            Material trunk = c.Mat(new Color(0.32f, 0.19f, 0.1f), null, 0.012f);
            Material leafA = c.Mat(new Color(0.1f, 0.38f, 0.14f), null, 0.012f);
            Material leafB = c.Mat(new Color(0.2f, 0.55f, 0.2f), null, 0.012f);
            Material stone = c.Mat(new Color(0.45f, 0.5f, 0.48f), null, 0.012f);

            const int count = 40;
            for (int i = 0; i < count; i++)
            {
                float ang = (i + c.R(-0.4f, 0.4f)) / count * 360f;
                Vector3 p = Ctx.Polar(c.R(h * 2f + 5f, h * 3.4f + 5f), ang);
                float trunkH = c.R(4f, 8f);
                float trunkW = c.R(0.9f, 1.6f);
                c.Add(trunk, ArtMeshes.Cylinder(), p, new Vector3(trunkW, trunkH, trunkW), Vector3.zero);
                if (c.Rng.NextDouble() < 0.6)
                {
                    // Pin : trois cônes empilés.
                    float s = c.R(0.9f, 1.3f);
                    for (int k = 0; k < 3; k++)
                    {
                        float w = (5.4f - k * 1.3f) * s;
                        float y = trunkH * 0.4f + k * trunkH * 0.3f;
                        c.Add(k == 1 ? leafB : leafA, ArtMeshes.Cone(), p + Vector3.up * y, new Vector3(w, trunkH * 0.6f, w), new Vector3(0f, c.R(0f, 360f), 0f));
                    }
                }
                else
                {
                    // Arbre rond : deux sphères de feuillage.
                    float w = c.R(5f, 7.5f);
                    c.Add(leafB, ArtMeshes.Sphere(), p + Vector3.up * (trunkH + w * 0.2f), new Vector3(w, w * 0.85f, w), Vector3.zero);
                    float w2 = w * 0.6f;
                    c.Add(leafA, ArtMeshes.Sphere(), p + new Vector3(c.R(-1.5f, 1.5f), trunkH + w * 0.55f, c.R(-1.5f, 1.5f)), new Vector3(w2, w2, w2), Vector3.zero);
                }
            }

            // Buissons bas et rochers moussus, assez loin pour ne pas gêner la caméra.
            for (int i = 0; i < 22; i++)
            {
                Vector3 p = Ctx.Polar(c.R(h * 1.7f, h * 2.6f), c.R(0f, 360f));
                float s = c.R(1.6f, 2.8f);
                p.y = s * 0.3f;
                c.Add(leafB, ArtMeshes.Sphere(), p, new Vector3(s, s * 0.75f, s), Vector3.zero);
            }
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = Ctx.Polar(c.R(h * 1.8f, h * 3f), c.R(0f, 360f));
                float s = c.R(2f, 4f);
                p.y = s * 0.15f;
                c.Add(stone, ArtMeshes.Sphere(), p, new Vector3(s, s * 0.7f, s * 1.1f), new Vector3(0f, c.R(0f, 360f), 0f));
            }
        }

        static void BuildPagodas(Ctx c)
        {
            float h = c.H;
            Material wall = c.Mat(new Color(0.93f, 0.94f, 0.98f), null, 0f);
            Material roof = c.Mat(new Color(0.22f, 0.38f, 0.68f), null, 0f);
            Material trim = c.Mat(new Color(0.68f, 0.18f, 0.2f), null, 0f);

            for (int i = 0; i < 10; i++)
            {
                float ang = (i + c.R(-0.25f, 0.25f)) / 10f * 360f;
                float w = c.R(7f, 11f);
                // Étages et toits dépassent 6 m : le bâtiment entier reste au-delà de 2 × demi-largeur.
                Vector3 p = Ctx.Polar(c.R(h * 2f + w * 0.8f + 1f, h * 3.4f + w), ang);
                float yaw = -ang + 90f;
                int tiers = 2 + c.Rng.Next(2);
                float y = 0f;
                for (int tIdx = 0; tIdx < tiers; tIdx++)
                {
                    float wt = w * (1f - 0.2f * tIdx);
                    const float ht = 3.4f;
                    c.Box(wall, p + new Vector3(0f, y + ht * 0.5f, 0f), new Vector3(wt, ht, wt), yaw);
                    c.Box(trim, p + new Vector3(0f, y + ht - 0.2f, 0f), new Vector3(wt + 0.25f, 0.4f, wt + 0.25f), yaw);
                    // Pyramide de 4 pans (rayon 0.5 sur les diagonales) : * 2.1 couvre le carré du bâtiment avec débord.
                    c.Add(roof, ArtMeshes.Pyramid(), p + new Vector3(0f, y + ht, 0f), new Vector3(wt * 2.1f, 2.0f, wt * 2.1f), new Vector3(0f, 45f + yaw, 0f));
                    y += ht + 0.4f;
                }
                c.Add(trim, ArtMeshes.Cone(), p + new Vector3(0f, y + 1.2f, 0f), new Vector3(0.5f, 2.2f, 0.5f), Vector3.zero);
            }

            // Grand mur d'enceinte lointain, en tronçons.
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f + 30f;
                Vector3 p = Ctx.Polar(h * 4.5f, ang);
                c.Box(wall, p + Vector3.up * 3f, new Vector3(36f, 6f, 2f), -ang + 90f);
                c.Box(roof, p + Vector3.up * 6.2f, new Vector3(37f, 0.5f, 3f), -ang + 90f);
            }
        }

        static void BuildShip(Ctx c)
        {
            float h = c.H;
            Material woodDark = c.Mat(new Color(0.3f, 0.18f, 0.09f), null, 0f);
            Material mast = c.Mat(new Color(0.42f, 0.27f, 0.14f), null, 0.012f);
            Material cloth = c.Mat(new Color(0.96f, 0.91f, 0.8f), null, 0f);
            Material red = c.Mat(new Color(0.75f, 0.15f, 0.15f), null, 0f);
            Material crate = c.Mat(new Color(0.55f, 0.38f, 0.2f), null, 0f);
            Material barrel = c.Mat(new Color(0.45f, 0.28f, 0.14f), null, 0.012f);

            float mastZ = Mathf.Max(h + 8f, h * 2f + 2f);   // voiles larges : au-delà de 2 × demi-largeur
            // Mât, vergues horizontales et voiles.
            c.Add(mast, ArtMeshes.Cylinder(), new Vector3(0f, 0f, mastZ), new Vector3(0.9f, 26f, 0.9f), Vector3.zero);
            AddYard(c, mast, new Vector3(0f, 21f, mastZ), 13f);
            AddYard(c, mast, new Vector3(0f, 12f, mastZ), 14f);
            c.Box(cloth, new Vector3(0f, 17f, mastZ + 0.55f), new Vector3(11.5f, 8f, 0.18f));
            c.Box(cloth, new Vector3(0f, 8.5f, mastZ + 0.6f), new Vector3(12.5f, 7f, 0.18f));
            // Nid-de-pie et pavillon.
            c.Add(woodDark, ArtMeshes.Cylinder(), new Vector3(0f, 23.5f, mastZ), new Vector3(2.4f, 0.8f, 2.4f), Vector3.zero);
            c.Box(red, new Vector3(1.4f, 25.2f, mastZ), new Vector3(2.8f, 1.4f, 0.1f));
            c.Add(mast, ArtMeshes.Cylinder(), new Vector3(0f, 26f, mastZ), new Vector3(0.18f, 1.5f, 0.18f), Vector3.zero);

            // Dunette au fond du pont.
            float zEnd = c.GroundMaxZ;
            c.Box(woodDark, new Vector3(0f, 2.4f, zEnd - 3f), new Vector3((c.GroundMaxX - c.GroundMinX) * 0.75f, 4.8f, 5.5f));
            c.Box(mast, new Vector3(0f, 5.0f, zEnd - 3f), new Vector3((c.GroundMaxX - c.GroundMinX) * 0.8f, 0.4f, 6.2f));

            // Caisses et tonneaux le long des bords, hors du terrain de jeu.
            for (int i = 0; i < 12; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                float z = Mathf.Lerp(-h + 1f, h + 6f, (float)i / 11f) + c.R(-0.6f, 0.6f);
                Vector3 p = new Vector3(side * (h + 1.8f), 0f, z);
                if (c.Rng.NextDouble() < 0.5)
                {
                    float s = c.R(1.1f, 1.8f);
                    c.Box(crate, p + Vector3.up * s * 0.5f, new Vector3(s, s, s), c.R(0f, 90f));
                }
                else
                {
                    float d = c.R(1.1f, 1.5f);
                    c.Add(barrel, ArtMeshes.Cylinder(), p, new Vector3(d, c.R(1.3f, 1.8f), d), Vector3.zero);
                }
            }
        }

        /// <summary>Vergue horizontale centrée : le cylindre d'ArtMeshes a son pivot à la base, d'où le décalage de L/2.</summary>
        static void AddYard(Ctx c, Material m, Vector3 center, float length)
        {
            c.Add(m, ArtMeshes.Cylinder(), center - new Vector3(length * 0.5f, 0f, 0f), new Vector3(0.45f, length, 0.45f), new Vector3(0f, 0f, -90f));
        }
    }
}
