using System;
using System.Collections;
using System.IO;
using ShonenClash.Game.Art;
using ShonenClash.Game.Visual;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Mode « -shonen-preview &lt;dossier&gt; » : construit chaque thème d'arène avec la ligne de mannequins
    /// animés, capture une image par thème, puis quitte. Sert à vérifier le rendu (toon, contours, ciel,
    /// poses) sans lancer un combat. Lancé par GameBootstrap à la place du match.
    /// </summary>
    public sealed class PreviewRunner : MonoBehaviour
    {
        public string OutputDir;
        public Material BaseMaterial;
        public float ArenaHalfSize = 12f;

        /// <summary>Personnages cadrés en gros plan après les arènes : le héros puis le boss du prologue.</summary>
        static readonly string[] CloseUpIds = { "kevin", "gardien_noyau" };

        public static bool TryGetOutputDir(out string dir)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-shonen-preview") { dir = args[i + 1]; return true; }
            dir = null;
            return false;
        }

        public static PreviewRunner Run(GameObject host, string dir, Material baseMaterial, float halfSize)
        {
            var r = host.AddComponent<PreviewRunner>();
            r.OutputDir = dir;
            r.BaseMaterial = baseMaterial;
            r.ArenaHalfSize = halfSize;
            return r;
        }

        void Start() { StartCoroutine(Sequence()); }

        IEnumerator Sequence()
        {
            Directory.CreateDirectory(OutputDir);
            ToonMaterials.DefaultFallbackLit = BaseMaterial;

            var camGo = new GameObject("Preview Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;

            var preview = MannequinPreview.Spawn(BaseMaterial);
            preview.transform.position = Vector3.zero;

            ArenaRoot arena = null;
            int shot = 0;
            foreach (string id in ArenaTheme.Ids)
            {
                if (arena != null) Destroy(arena.gameObject);
                yield return null;
                arena = ArenaBuilder.Build(ArenaTheme.ForId(id), ArenaHalfSize, BaseMaterial);
                arena.ApplyToCamera(cam);
                preview.FrameCamera(cam);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Capture($"{++shot:00}-arene-{id}.png");
                // Deuxième capture plus tard dans la séquence d'animation.
                yield return new WaitForSecondsRealtime(1.6f);
                yield return Capture($"{++shot:00}-arene-{id}-b.png");
            }

            // Gros plans sur l'arène sombre du Noyau, là où la tenue noire du héros se confondait avec son contour.
            // Le cadrage part de la position réelle du mannequin dans la ligne (le centre de la ligne n'est pas le héros).
            if (arena != null) Destroy(arena.gameObject);
            yield return null;
            arena = ArenaBuilder.Build(ArenaTheme.ForId(ArenaTheme.NoyauId), ArenaHalfSize, BaseMaterial);
            arena.ApplyToCamera(cam);

            foreach (string id in CloseUpIds)
            {
                if (!preview.FrameCloseUp(cam, id))
                {
                    Debug.LogWarning($"[ShonenClash] Aperçu : « {id} » absent de la ligne, gros plan ignoré.");
                    continue;
                }
                string tag = id == "kevin" ? "heros" : "boss";
                for (int i = 0; i < 6; i++)
                {
                    yield return new WaitForSecondsRealtime(0.9f);
                    yield return Capture($"{++shot:00}-{tag}-{id}-{i}.png");
                }
            }

            Debug.Log($"[ShonenClash] Aperçu terminé : {shot} captures dans {OutputDir}");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        IEnumerator Capture(string file)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(OutputDir, file));
            yield return new WaitForEndOfFrame();
            yield return null;
        }
    }
}
