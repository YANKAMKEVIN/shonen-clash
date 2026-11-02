using UnityEngine;

namespace ShonenClash.Game.Art
{
    /// <summary>
    /// Fabrique de matériaux pour les shaders ShonenClash/Toon, Aura, EnergyBeam et Sky.
    /// Chaque méthode ne plante jamais : si le shader est introuvable (strippé du build, erreur de compilation),
    /// elle replie sur le matériau URP Lit fourni (ou sur le matériau par défaut du moteur) et journalise un avertissement.
    /// ATTENTION build : Shader.Find ne trouve un shader que s'il est inclus dans le build, c'est-à-dire référencé par un
    /// matériau sauvegardé dans le projet ou listé dans « Always Included Shaders » (voir README.md).
    /// </summary>
    public static class ToonMaterials
    {
        public const string ToonShaderName = "ShonenClash/Toon";
        public const string AuraShaderName = "ShonenClash/Aura";
        public const string BeamShaderName = "ShonenClash/EnergyBeam";
        public const string SkyShaderName = "ShonenClash/Sky";

        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        public static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        public static readonly int StepsId = Shader.PropertyToID("_Steps");
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        public static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        public static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        public static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        public static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        public static readonly int OutlineRadialId = Shader.PropertyToID("_OutlineRadial");

        public static readonly int ColorId = Shader.PropertyToID("_Color");
        public static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        public static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        public static readonly int SpeedId = Shader.PropertyToID("_Speed");
        public static readonly int ScaleId = Shader.PropertyToID("_Scale");
        public static readonly int FresnelPowerId = Shader.PropertyToID("_FresnelPower");
        public static readonly int CoverageId = Shader.PropertyToID("_Coverage");
        public static readonly int ScrollDirId = Shader.PropertyToID("_ScrollDir");
        public static readonly int FlatId = Shader.PropertyToID("_Flat");
        public static readonly int RadialId = Shader.PropertyToID("_Radial");
        public static readonly int CullId = Shader.PropertyToID("_Cull");
        public static readonly int CutoffId = Shader.PropertyToID("_Cutoff");

        public static readonly int TopColorId = Shader.PropertyToID("_TopColor");
        public static readonly int HorizonColorId = Shader.PropertyToID("_HorizonColor");
        public static readonly int BottomColorId = Shader.PropertyToID("_BottomColor");

        /// <summary>
        /// Matériau URP Lit de repli par défaut (typiquement GameBootstrap.BaseMaterial), renseigné une fois au démarrage.
        /// Utilisé quand une méthode reçoit fallbackLit == null.
        /// </summary>
        public static Material DefaultFallbackLit;

        static bool _warnedToon, _warnedAura, _warnedBeam, _warnedSky;

        /// <summary>Vrai si le shader nommé est utilisable dans cette exécution.</summary>
        public static bool IsAvailable(string shaderName)
        {
            var s = Shader.Find(shaderName);
            return s != null && s.isSupported;
        }

        static Shader FindShader(string name, ref bool warned)
        {
            Shader s = Shader.Find(name);
            if (s != null && s.isSupported) return s;
            if (!warned)
            {
                warned = true;
                Debug.LogWarning("[Art] Shader introuvable ou non supporté : " + name +
                                 " (stripping du build ? voir Game/Art/README.md). Repli sur le matériau URP Lit.");
            }
            return null;
        }

        // ------------------------------------------------------------------ Toon

        /// <summary>
        /// Matériau cel-shading. <paramref name="outline"/> est l'épaisseur du contour (0.02 ≈ 5 px sur un écran 1080p,
        /// 0 = pas de contour et la passe de contour est désactivée, donc un draw call de moins).
        /// </summary>
        public static Material Toon(Color baseColor, Color? emission = null, float outline = 0.02f, Material fallbackLit = null)
        {
            Shader shader = FindShader(ToonShaderName, ref _warnedToon);
            if (shader == null)
            {
                var fb = CreateFallback(fallbackLit, baseColor);
                if (emission.HasValue && emission.Value.maxColorComponent > 0.01f && fb.HasProperty(EmissionColorId))
                {
                    fb.EnableKeyword("_EMISSION");
                    fb.SetColor(EmissionColorId, emission.Value);
                }
                return fb;
            }

            var m = new Material(shader) { name = "Toon" };
            m.SetColor(BaseColorId, baseColor);
            m.SetColor(EmissionColorId, emission ?? Color.black);
            m.SetColor(OutlineColorId, DefaultOutlineColor(baseColor));
            SetOutline(m, outline);
            return m;
        }

        /// <summary>Change l'épaisseur du contour et active / désactive la passe correspondante.</summary>
        public static void SetOutline(Material m, float width)
        {
            if (m == null || !m.HasProperty(OutlineWidthId)) return;
            m.SetFloat(OutlineWidthId, Mathf.Max(0f, width));
            // La passe de contour porte le LightMode SRPDefaultUnlit : la couper évite son draw call.
            m.SetShaderPassEnabled("SRPDefaultUnlit", width > 0.00001f);
        }

        public static void SetOutlineColor(Material m, Color c)
        {
            if (m != null && m.HasProperty(OutlineColorId)) m.SetColor(OutlineColorId, c);
        }

        /// <summary>Contour radial : pour les formes à arêtes vives (cubes) dont les normales ouvriraient des trous.</summary>
        public static void SetOutlineRadial(Material m, bool radial)
        {
            if (m != null && m.HasProperty(OutlineRadialId)) m.SetFloat(OutlineRadialId, radial ? 1f : 0f);
        }

        /// <summary>Rim light : strength = alpha de la couleur (0 = aucun), power plus haut = bande plus fine.</summary>
        public static void SetRim(Material m, Color color, float strength, float power = 3f)
        {
            if (m == null) return;
            if (m.HasProperty(RimColorId)) m.SetColor(RimColorId, new Color(color.r, color.g, color.b, strength));
            if (m.HasProperty(RimPowerId)) m.SetFloat(RimPowerId, power);
        }

        public static void SetShadowTint(Material m, Color tint)
        {
            if (m != null && m.HasProperty(ShadowTintId)) m.SetColor(ShadowTintId, tint);
        }

        /// <summary>Nombre de paliers de lumière : 2 ou 3.</summary>
        public static void SetSteps(Material m, int steps)
        {
            if (m != null && m.HasProperty(StepsId)) m.SetFloat(StepsId, Mathf.Clamp(steps, 2, 3));
        }

        /// <summary>Texture de base (procédurale ou non) avec répétition (tiling) en tuiles par face.</summary>
        public static void SetBaseMap(Material m, Texture texture, Vector2 tiling)
        {
            if (m == null) return;
            if (m.HasProperty(BaseMapId))
            {
                m.SetTexture(BaseMapId, texture);
                m.SetTextureScale(BaseMapId, tiling);
            }
            else if (m.HasProperty("_MainTex"))
            {
                m.mainTexture = texture;
                m.mainTextureScale = tiling;
            }
        }

        static Color DefaultOutlineColor(Color baseColor)
        {
            var dark = new Color(baseColor.r * 0.18f, baseColor.g * 0.18f, baseColor.b * 0.22f, 1f);
            return Color.Lerp(dark, new Color(0.03f, 0.02f, 0.06f, 1f), 0.5f);
        }

        // ------------------------------------------------------------------ Aura

        /// <summary>
        /// Matériau d'aura (additif, bruit défilant, fresnel) pour une sphère ou capsule légèrement plus grande que le corps.
        /// Désactiver les ombres du renderer qui le porte.
        /// </summary>
        public static Material Aura(Color color, float intensity, Material fallbackLit = null)
        {
            Shader shader = FindShader(AuraShaderName, ref _warnedAura);
            if (shader == null) return CreateTransparentFallback(fallbackLit, color, 0.25f);
            var m = new Material(shader) { name = "Aura" };
            m.SetColor(ColorId, color);
            m.SetFloat(IntensityId, intensity);
            return m;
        }

        /// <summary>
        /// Variante « à plat » : pas de fresnel, couleur de sommet appliquée (TrailRenderer) ;
        /// <paramref name="radial"/> ajoute une atténuation radiale d'après les UV (flash d'impact sur un quad).
        /// </summary>
        public static Material AuraFlat(Color color, float intensity, bool radial, Material fallbackLit = null)
        {
            Shader shader = FindShader(AuraShaderName, ref _warnedAura);
            if (shader == null) return CreateTransparentFallback(fallbackLit, color, 0.4f);
            var m = new Material(shader) { name = radial ? "AuraFlatRadial" : "AuraFlat" };
            m.SetColor(ColorId, color);
            m.SetFloat(IntensityId, intensity);
            m.SetFloat(FlatId, 1f);
            m.SetFloat(RadialId, radial ? 1f : 0f);
            m.SetFloat(CullId, 0f); // Cull Off : une traînée ou un quad se voit des deux côtés.
            return m;
        }

        /// <summary>Matériau de rayon d'énergie (maillage tube de EnergyBeamFactory).</summary>
        public static Material Beam(Color color, Color core, float intensity, Material fallbackLit = null)
        {
            Shader shader = FindShader(BeamShaderName, ref _warnedBeam);
            if (shader == null) return CreateTransparentFallback(fallbackLit, color, 0.5f);
            var m = new Material(shader) { name = "EnergyBeam" };
            m.SetColor(ColorId, color);
            m.SetColor(CoreColorId, core);
            m.SetFloat(IntensityId, intensity);
            return m;
        }

        /// <summary>Matériau de ciel en dégradé ; renvoie null si le shader manque (l'appelant garde alors la couleur de fond).</summary>
        public static Material Sky(Color top, Color horizon, Color bottom)
        {
            Shader shader = FindShader(SkyShaderName, ref _warnedSky);
            if (shader == null) return null;
            var m = new Material(shader) { name = "Sky" };
            m.SetColor(TopColorId, top);
            m.SetColor(HorizonColorId, horizon);
            m.SetColor(BottomColorId, bottom);
            return m;
        }

        // ------------------------------------------------------------------ Replis

        static Material CreateFallback(Material fallbackLit, Color color)
        {
            Material src = fallbackLit != null ? fallbackLit : DefaultFallbackLit;
            Material m = null;
            try
            {
                if (src != null) m = new Material(src);
                else
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Lit");
                    if (s == null) s = Shader.Find("Standard");
                    if (s != null) m = new Material(s);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Art] Repli matériau impossible : " + e.Message);
            }
            if (m == null) m = new Material(EngineDefaultMaterial());
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
            return m;
        }

        static Material CreateTransparentFallback(Material fallbackLit, Color color, float alpha)
        {
            var c = new Color(color.r, color.g, color.b, alpha);
            Material m = CreateFallback(fallbackLit, c);
            // Meilleur effort : URP Lit en transparent additif (les propriétés sont celles du Lit URP).
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return m;
        }

        static Material _engineDefault;

        /// <summary>Matériau par défaut du moteur, obtenu via une primitive jetable : existe toujours, même en build.</summary>
        static Material EngineDefaultMaterial()
        {
            if (_engineDefault != null) return _engineDefault;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _engineDefault = go.GetComponent<Renderer>().sharedMaterial;
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
            return _engineDefault;
        }
    }
}
