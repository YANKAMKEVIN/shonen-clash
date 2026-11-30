using System;
using System.Collections;
using System.Globalization;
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

        /// <summary>Pas de <see cref="MannequinPreview"/> figés pour les captures de la ligne : libellé, suffixe du fichier, délai avant capture (s).</summary>
        static readonly (string label, string tag, float wait)[] LineupHolds =
        {
            ("Intro", "intro", 1.3f),
            ("Garde", "garde", 0.5f),
            ("Coup leger 2", "smear-direct", 0.19f),
            ("Coup lourd", "coup-lourd", 0.46f),
            ("Provocation", "provocation", 0.6f),
            ("Victoire : poing leve", "victoire-a", 0.9f),
            ("Victoire : bras croises", "victoire-b", 0.9f),
            ("K.O.", "ko", 1.9f),
        };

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
            string[] cmd = Environment.GetCommandLineArgs();
            for (int i = 0; i < cmd.Length - 1; i++)
                if (cmd[i] == "-shonen-model") Visual.CharacterVisualFactory.ParseModelOverrides(cmd[i + 1]);
            ToonMaterials.DefaultFallbackLit = BaseMaterial;

            var camGo = new GameObject("Preview Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;

            var preview = MannequinPreview.Spawn(BaseMaterial);
            // Rangée des modèles Mixamo derrière la ligne de mannequins (un par perso du roster), le héros pour les gros plans.
            MixamoPreview[] mixamoRoster = MixamoPreview.SpawnRosterRow(preview, BaseMaterial);
            MixamoPreview mixamoHero = Array.Find(mixamoRoster, m => m.CharacterId == "kevin");
            preview.transform.position = Vector3.zero;

            ArenaRoot arena = null;
            int shot = 0;
            foreach (string id in ArenaTheme.Ids)
            {
                if (arena != null) Destroy(arena.gameObject);
                yield return null;
                arena = ArenaBuilder.Build(ArenaTheme.ForId(id), ArenaHalfSize, BaseMaterial);
                arena.ApplyToCamera(cam);
                if (mixamoRoster.Length > 0) MixamoPreview.FrameLineupWithRow(cam, preview); else preview.FrameCamera(cam);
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

            // Mannequin v2 : actions figées sur toute la ligne (intro par archétype, victoires, provocation, frappes, K.O.),
            // sur l'arène de jour du pont (lisible), puis gros plans des visages (une capture par expression).
            if (arena != null) Destroy(arena.gameObject);
            yield return null;
            arena = ArenaBuilder.Build(ArenaTheme.ForId(ArenaTheme.ArchipelMareesId), ArenaHalfSize, BaseMaterial);
            arena.ApplyToCamera(cam);
            if (mixamoRoster.Length > 0) MixamoPreview.FrameLineupWithRow(cam, preview); else preview.FrameCamera(cam);
            foreach (var (label, tag, wait) in LineupHolds)
            {
                if (!preview.HoldStep(label)) continue;
                yield return new WaitForSecondsRealtime(wait);
                yield return Capture($"{++shot:00}-ligne-{tag}.png");
            }
            // Gros plans Mixamo et bande de timing : le modèle est avancé devant la ligne le temps des captures (dans la rangée,
            // les mannequins de devant et ses voisins masqueraient la vue).
            Vector3 front = preview.transform.position + new Vector3(0f, 0f, 6f);
            if (mixamoHero != null)
            {
                Vector3 heroHome = mixamoHero.transform.position;
                mixamoHero.transform.position = front;
                foreach (var s in MixamoPreview.Shots)
                {
                    mixamoHero.Hold(s.Action, s.Progress);
                    yield return new WaitForSecondsRealtime(s.Wait);
                    mixamoHero.FrameCloseUp(cam);
                    yield return null;
                    yield return Capture($"{++shot:00}-mixamo-{s.Tag}.png");
                }
                mixamoHero.Hold(MannequinAction.Idle);
                mixamoHero.transform.position = heroHome;
            }
            // Un gros plan par modèle Mixamo en repos : échelle (1,8 m, Brakka × 1,1, boss × 1,2) et teintes.
            foreach (var model in mixamoRoster)
            {
                Vector3 home = model.transform.position;
                model.transform.position = front;
                model.Hold(MannequinAction.Idle);
                yield return new WaitForSecondsRealtime(0.5f);
                model.FrameCloseUp(cam, 1.15f);
                yield return null;
                yield return Capture($"{++shot:00}-mixamo-modele-{model.CharacterId}.png");
                model.transform.position = home;
            }
            // Bande de timing des coups Mixamo : de profil, côté du membre qui frappe, progression 0,1 → 0,9.
            if (mixamoHero != null)
            {
                Vector3 home = mixamoHero.transform.position;
                mixamoHero.transform.position = front;
                foreach (var t in MixamoPreview.TimingActions)
                {
                    mixamoHero.Hold(t.Action, MixamoPreview.TimingProgress(0));
                    mixamoHero.FrameProfile(cam, t.RightSide);
                    yield return new WaitForSecondsRealtime(0.25f);   // fondu d'entrée terminé
                    for (int i = 0; i < MixamoPreview.TimingSteps; i++)
                    {
                        float p = MixamoPreview.TimingProgress(i);
                        mixamoHero.SetProgress(p);
                        yield return null;
                        yield return Capture($"{++shot:00}-mixamo-timing-{t.Tag}-{p.ToString("0.0", CultureInfo.InvariantCulture)}.png");
                    }
                }
                mixamoHero.Hold(MannequinAction.Idle);
                mixamoHero.transform.position = home;
            }
            preview.HoldStep("Intro");
            if (preview.FrameCloseUp(cam, "kevin", 0.8f))
            {
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Capture($"{++shot:00}-heros-intro.png");
            }
            preview.HoldStep(null);

            // Trio de têtes derrière la ligne (la caméra, tournée vers lui, ne voit pas la ligne).
            var faces = MannequinPreview.SpawnFaces(BaseMaterial, new Vector3(0f, 0f, -9f));
            yield return new WaitForSecondsRealtime(0.4f);
            for (int e = 0; e < MannequinFace.ExpressionCount; e++)
            {
                faces.SetExpression(e);
                yield return new WaitForSecondsRealtime(0.35f);
                faces.FrameFaces(cam);
                yield return null;
                yield return Capture($"{++shot:00}-visages-{((MannequinExpression)e).ToString().ToLowerInvariant()}.png");
            }

            // Visages Mixamo : tête du mannequin posée sur trois modèles (plus loin derrière, hors du champ des plans précédents).
            var mixFaces = MixamoPreview.SpawnFaceTrio(BaseMaterial, new Vector3(0f, 0f, -14f));
            if (mixFaces.Length > 0)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                for (int e = 0; e < MannequinFace.ExpressionCount; e++)
                {
                    foreach (var f in mixFaces) f.SetExpression(e);
                    yield return new WaitForSecondsRealtime(0.2f);
                    MixamoPreview.FrameFaces(cam, mixFaces);
                    yield return null;
                    yield return Capture($"{++shot:00}-visages-mixamo-{((MannequinExpression)e).ToString().ToLowerInvariant()}.png");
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
