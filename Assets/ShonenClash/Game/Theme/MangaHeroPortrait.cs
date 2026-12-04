using System;
using System.Collections;
using ShonenClash.Game.Visual;
using UnityEngine;

namespace ShonenClash.Game.Theme
{
    /// <summary>
    /// Portrait encré du héros pour la grande case de l'écran titre : le vrai modèle 3D de Kevin Hoshino est posé (victoire,
    /// poing levé), rendu une seule fois hors écran, puis passé à l'encre sur le processeur (<see cref="MangaInker"/>) :
    /// contour noir, ombres en aplat, demi-teintes en trame, lumières en papier. Le résultat est gardé pour toute la session
    /// (rendu au premier affichage du menu, réutilisé ensuite) ; rien ne tourne par image.
    /// </summary>
    public sealed class MangaHeroPortrait : MonoBehaviour
    {
        public const int Width = 600, Height = 860;
        static readonly Color Key = new Color(0f, 1f, 0f, 1f);   // fond d'incrustation, remplacé par la transparence

        static Texture2D _cached;

        /// <summary>Boîte de la silhouette dans le portrait (pixels, origine en bas à gauche) ; vide tant que rien n'est rendu.</summary>
        public static RectInt Figure { get; private set; }
        static bool _failed;

        /// <summary>Portrait déjà calculé (null tant qu'il ne l'est pas).</summary>
        public static Texture2D Cached => _cached;

        /// <summary>Calcule le portrait (une fois par session) puis appelle <paramref name="done"/> (null si le rendu a échoué).</summary>
        public static void Request(MonoBehaviour host, string characterId, Action<Texture2D> done)
        {
            if (_cached != null || _failed) { done?.Invoke(_cached); return; }
            host.StartCoroutine(Render(characterId, done));
        }

        static IEnumerator Render(string characterId, Action<Texture2D> done)
        {
            var stage = new GameObject("PortraitStage");
            stage.transform.position = new Vector3(0f, -400f, 0f);
            RenderTexture rt = null;
            Texture2D result = null;
            try
            {
                Transform model = CharacterVisualFactory.Create(stage.transform, characterId, CharacterLook.ForId(characterId), null, out IFighterAnimator animator, 0.03f);
                if (model == null) throw new InvalidOperationException("modèle introuvable : " + characterId);
                if (animator is MixamoAnimator mixamo) mixamo.AutoFace = false;
                model.localRotation = Quaternion.Euler(0f, 160f, 0f);

                var lightGo = new GameObject("PortraitLight");
                lightGo.transform.SetParent(stage.transform, false);
                lightGo.transform.rotation = Quaternion.Euler(30f, -20f, 0f);   // de face, en haut à gauche, côté caméra
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.25f;
                light.shadows = LightShadows.None;

                var camGo = new GameObject("PortraitCamera");
                camGo.transform.SetParent(stage.transform, false);
                camGo.transform.localRotation = Quaternion.identity;
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Key;
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 20f;
                cam.allowMSAA = false; cam.allowHDR = false;
                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "HeroPortraitRT" };
                cam.targetTexture = rt;

                // Pose : quelques pas d'animation vers la victoire poing levé.
                var input = AnimatorInput.Neutral;
                input.Action = MannequinAction.Victory;
                input.Variant = 1;
                for (int i = 0; i < 40; i++) animator?.Apply(in input, 1f / 30f);

                // Cadrage sur les bornes réelles du modèle posé (la taille des modèles varie d'un personnage à l'autre).
                Bounds b = default;
                bool any = false;
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (!any) throw new InvalidOperationException("modèle sans rendu : " + characterId);
                float halfH = b.extents.y * 1.06f, halfW = b.extents.x * 1.06f;
                float half = Mathf.Max(halfH, halfW * Height / (float)Width);
                float dist = half / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + b.extents.z;
                camGo.transform.position = b.center - new Vector3(0f, 0f, dist);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ShonenClash] Portrait du héros impossible : " + e.Message);
                _failed = true;
                if (rt != null) rt.Release();
                Destroy(stage);
                done?.Invoke(null);
                yield break;
            }

            yield return null;               // une image de rendu avec la pose posée
            yield return new WaitForEndOfFrame();
            try
            {
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                var raw = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                raw.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                raw.Apply(false, false);
                RenderTexture.active = prev;
                byte[] px = raw.GetRawTextureData<byte>().ToArray();
                Destroy(raw);
                byte[] inked = MangaInker.Ink(px, Width, Height, new Rgb(0, 255, 0));
                result = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { name = "HeroPortrait", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                result.LoadRawTextureData(inked);
                result.Apply(false, true);
                _cached = result;
                Figure = MangaInker.OpaqueBounds(inked, Width, Height, out int x0, out int y0, out int x1, out int y1)
                    ? new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1)
                    : new RectInt(0, 0, Width, Height);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ShonenClash] Encrage du portrait impossible : " + e.Message);
                _failed = true;
            }
            finally
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                Destroy(stage);
            }
            done?.Invoke(_cached);
        }
    }
}
