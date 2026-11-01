using UnityEngine;

namespace ShonenClash.Game.Art
{
    /// <summary>Mots affichés à l'impact. Chaque mot a son propre pool de TextMesh préparés à l'avance.</summary>
    public enum OnomatopoeiaKind
    {
        Bam,
        Krak,
        Doom,
        /// <summary>Garde parfaite.</summary>
        Pare,
        /// <summary>Substitution (nuage de fumée).</summary>
        Pouf,
        /// <summary>Forme libérée du héros (« Éclat », nom de sa lame).</summary>
        Eclat
    }

    /// <summary>
    /// VFX d'impact entièrement par code, à pool fixe : flash (quad additif), onde de choc (anneau plat),
    /// onomatopée 3D (TextMesh), plus un helper de traînée de dash (TrailRenderer).
    /// Tout est créé dans Create() ; ensuite, Flash / Shockwave / Onomatopoeia / Hit ne font qu'activer un élément libre
    /// (ou recycler le plus ancien) et Update ne fait aucune allocation. Un seul HitVfx par scène (HitVfx.Instance).
    /// </summary>
    public sealed class HitVfx : MonoBehaviour
    {
        enum Kind { Flash, Wave, Text }

        sealed class Item
        {
            public Kind Kind;
            public Transform T;
            public Renderer R;
            public Material M;       // matériau propre à l'élément (flash, onde) : sa couleur est animée
            public TextMesh Text;    // onomatopée
            public bool Active;
            public float Age, Duration, Size, Roll;
            public Color Color;
            public Vector3 Pos;
        }

        public static HitVfx Instance { get; private set; }

        /// <summary>Si vrai, les effets continuent pendant un hit-stop (Time.timeScale réduit).</summary>
        public bool UseUnscaledTime;

        const int FlashCount = 6;
        const int WaveCount = 4;
        const int TextPerKind = 3;

        Item[] _items;
        int _flashStart, _waveStart, _textStart;
        Camera _cam;
        Mesh _ringMesh;
        Font _font;
        Material _fallbackLit;

        /// <summary>Crée le gestionnaire et son pool. Appeler une fois au démarrage du combat.</summary>
        public static HitVfx Create(Material fallbackLit = null, Camera cam = null)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("HitVfx");
            var vfx = go.AddComponent<HitVfx>();
            vfx._fallbackLit = fallbackLit;
            vfx._cam = cam;
            vfx.Build();
            Instance = vfx;
            return vfx;
        }

        void Build()
        {
            int kinds = System.Enum.GetValues(typeof(OnomatopoeiaKind)).Length;
            _items = new Item[FlashCount + WaveCount + TextPerKind * kinds];
            int n = 0;

            _flashStart = n;
            for (int i = 0; i < FlashCount; i++) _items[n++] = MakeFlash();
            _waveStart = n;
            _ringMesh = ArtMeshes.CreateAnnulus(0.8f, 1f, 48, "ShockRing");
            for (int i = 0; i < WaveCount; i++) _items[n++] = MakeWave();
            _textStart = n;
            _font = LoadFont();
            if (_font != null)
            {
                for (int k = 0; k < kinds; k++)
                    for (int i = 0; i < TextPerKind; i++)
                        _items[n++] = MakeText((OnomatopoeiaKind)k);
            }
            else
            {
                // Police introuvable : onomatopées désactivées, le reste fonctionne.
                System.Array.Resize(ref _items, n);
                Debug.LogWarning("[HitVfx] Police par défaut introuvable : onomatopées désactivées.");
            }
        }

        static Font LoadFont()
        {
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (System.Exception) { }
            if (f == null)
            {
                try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (System.Exception) { }
            }
            if (f != null && (f.material == null || f.material.shader == null || !f.material.shader.isSupported)) return null;
            return f;
        }

        Item MakeFlash()
        {
            var go = new GameObject("Flash");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = ArtMeshes.Quad();
            var r = go.AddComponent<MeshRenderer>();
            var m = ToonMaterials.AuraFlat(Color.white, 3f, true, _fallbackLit);
            r.sharedMaterial = m;
            Configure(r);
            go.SetActive(false);
            return new Item { Kind = Kind.Flash, T = go.transform, R = r, M = m };
        }

        Item MakeWave()
        {
            var go = new GameObject("Shockwave");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            var r = go.AddComponent<MeshRenderer>();
            var m = ToonMaterials.AuraFlat(Color.white, 2f, false, _fallbackLit);
            r.sharedMaterial = m;
            Configure(r);
            go.SetActive(false);
            return new Item { Kind = Kind.Wave, T = go.transform, R = r, M = m };
        }

        static readonly string[] Words = { "BAM", "KRAK", "DOOM", "PARÉ", "POUF", "ÉCLAT !" };

        Item MakeText(OnomatopoeiaKind kind)
        {
            string word = Words[(int)kind];
            var go = new GameObject("Ono_" + word);
            go.transform.SetParent(transform, false);
            var tm = ConfigureText(go, word, Color.white);

            // Ombre portée : même texte en noir, légèrement décalé derrière.
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(go.transform, false);
            sh.transform.localPosition = new Vector3(0.05f, -0.05f, 0.02f);
            ConfigureText(sh, word, new Color(0.04f, 0.02f, 0.08f, 1f));

            go.SetActive(false);
            return new Item { Kind = Kind.Text, T = go.transform, R = go.GetComponent<Renderer>(), Text = tm };
        }

        TextMesh ConfigureText(GameObject go, string word, Color color)
        {
            _font.RequestCharactersInTexture(word, 64, FontStyle.Bold);
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            tm.text = word;
            tm.fontSize = 64;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _font.material;
            Configure(r);
            return tm;
        }

        static void Configure(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        // ------------------------------------------------------------------ API

        /// <summary>Flash d'impact : quad qui grossit et s'éteint en ~0,18 s. size en mètres de diamètre final.</summary>
        public void Flash(Vector3 position, Color color, float size = 1.6f, float duration = 0.18f)
        {
            Item it = Acquire(_flashStart, FlashCount);
            if (it == null) return;
            Begin(it, position, color, size, duration, Random.Range(0f, 360f));
        }

        /// <summary>Anneau d'onde de choc plat qui s'étend jusqu'à <paramref name="radius"/> mètres.</summary>
        public void Shockwave(Vector3 position, Color color, float radius = 3f, float duration = 0.45f)
        {
            Item it = Acquire(_waveStart, WaveCount);
            if (it == null) return;
            Begin(it, position + Vector3.up * 0.05f, color, radius, duration, 0f);
        }

        /// <summary>Onomatopoée 3D qui monte, fait un petit « pop » puis rétrécit jusqu'à disparaître.</summary>
        public void Onomatopoeia(Vector3 position, OnomatopoeiaKind kind, Color color, float size = 1f)
        {
            if (_items == null || _items.Length <= _textStart) return;
            Item it = Acquire(_textStart + (int)kind * TextPerKind, TextPerKind);
            if (it == null) return;
            Begin(it, position, color, size, 0.8f, Random.Range(-14f, 14f));
            it.Text.color = color; // reconstruit le maillage du texte, une fois à l'apparition (pas par frame)
        }

        /// <summary>Combo d'impact prêt à l'emploi : flash + onde, et une onomatopée sur les coups lourds.</summary>
        public void Hit(Vector3 position, Color color, bool heavy)
        {
            Flash(position, Color.Lerp(color, Color.white, 0.5f), heavy ? 2.4f : 1.5f);
            Shockwave(new Vector3(position.x, 0f, position.z), color, heavy ? 3.6f : 2.0f, heavy ? 0.5f : 0.35f);
            if (heavy)
            {
                int k = Random.Range(0, 3);
                Onomatopoeia(position + Vector3.up * 0.6f, (OnomatopoeiaKind)k, Color.Lerp(color, Color.white, 0.35f), 1.2f);
            }
        }

        /// <summary>
        /// Ajoute une traînée de dash au GameObject donné (désactivée au départ : passer `emitting` à vrai pendant le dash).
        /// Le matériau créé appartient à la traînée ; le détruire avec elle si le combattant est détruit.
        /// </summary>
        public static TrailRenderer AttachDashTrail(GameObject host, Color color, float time = 0.25f, float width = 0.7f, Material fallbackLit = null)
        {
            var tr = host.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.minVertexDistance = 0.12f;
            tr.startWidth = width;
            tr.endWidth = 0f;
            tr.numCapVertices = 2;
            tr.alignment = LineAlignment.View;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            tr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            tr.sharedMaterial = ToonMaterials.AuraFlat(Color.white, 1.8f, false, fallbackLit);

            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(color, Color.white, 0.4f), 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.emitting = false;
            return tr;
        }

        // ------------------------------------------------------------------ Pool

        /// <summary>Premier élément libre de la plage, sinon le plus ancien (recyclé).</summary>
        Item Acquire(int start, int count)
        {
            if (_items == null) return null;
            Item oldest = null;
            float oldestAge = -1f;
            for (int i = start; i < start + count && i < _items.Length; i++)
            {
                Item it = _items[i];
                if (!it.Active) return it;
                if (it.Age > oldestAge) { oldestAge = it.Age; oldest = it; }
            }
            return oldest;
        }

        void Begin(Item it, Vector3 pos, Color color, float size, float duration, float roll)
        {
            it.Active = true;
            it.Age = 0f;
            it.Duration = Mathf.Max(0.05f, duration);
            it.Size = size;
            it.Color = color;
            it.Pos = pos;
            it.Roll = roll;
            it.T.position = pos;
            it.T.gameObject.SetActive(true);
            Apply(it, 0f);
        }

        void Update()
        {
            if (_items == null) return;
            if (_cam == null) _cam = Camera.main;
            // Ralenti de K.O. : les effets ralentissent avec le rendu des combattants (FeelVfx.EffectTimeScale).
            float dt = UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime * FeelVfx.EffectTimeScale;
            for (int i = 0; i < _items.Length; i++)
            {
                Item it = _items[i];
                if (!it.Active) continue;
                it.Age += dt;
                if (it.Age >= it.Duration)
                {
                    it.Active = false;
                    it.T.gameObject.SetActive(false);
                    continue;
                }
                Apply(it, it.Age / it.Duration);
            }
        }

        void Apply(Item it, float t)
        {
            Quaternion face = _cam != null ? _cam.transform.rotation : Quaternion.identity;
            switch (it.Kind)
            {
                case Kind.Flash:
                {
                    float grow = 1f - (1f - t) * (1f - t);                 // sortie rapide puis ralentissement
                    float s = it.Size * Mathf.Lerp(0.35f, 1f, grow);
                    it.T.localScale = new Vector3(s, s, s);
                    it.T.rotation = face * Quaternion.Euler(0f, 0f, it.Roll);
                    float a = 1f - t * t;
                    it.M.SetColor(ToonMaterials.ColorId, new Color(it.Color.r, it.Color.g, it.Color.b, a));
                    break;
                }
                case Kind.Wave:
                {
                    float grow = 1f - (1f - t) * (1f - t) * (1f - t);
                    float r = it.Size * Mathf.Lerp(0.15f, 1f, grow);
                    it.T.localScale = new Vector3(r, 1f, r);
                    it.T.rotation = Quaternion.identity;
                    float a = (1f - t) * (1f - t);
                    it.M.SetColor(ToonMaterials.ColorId, new Color(it.Color.r, it.Color.g, it.Color.b, a));
                    break;
                }
                default:
                {
                    // Montée douce, pop initial (0,3 -> 1,35 -> 1), rétrécissement sur le dernier quart.
                    float rise = 1.6f * (1f - (1f - t) * (1f - t));
                    it.T.position = it.Pos + new Vector3(0f, rise, 0f);
                    float pop = t < 0.15f ? Mathf.Lerp(0.3f, 1.35f, t / 0.15f)
                              : t < 0.35f ? Mathf.Lerp(1.35f, 1f, (t - 0.15f) / 0.2f) : 1f;
                    float fade = t > 0.75f ? 1f - Mathf.Clamp01((t - 0.75f) / 0.25f) : 1f;
                    float s = it.Size * 1.6f * pop * fade;
                    it.T.localScale = new Vector3(s, s, s);
                    it.T.rotation = face * Quaternion.Euler(0f, 0f, it.Roll);
                    break;
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_items != null)
                for (int i = 0; i < _items.Length; i++)
                    if (_items[i] != null && _items[i].M != null) Destroy(_items[i].M);
            if (_ringMesh != null) Destroy(_ringMesh);
        }
    }
}
