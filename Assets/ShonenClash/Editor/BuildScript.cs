using System;
using System.IO;
using System.Linq;
using ShonenClash.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShonenClash.EditorTools
{
    /// <summary>
    /// Configuration du projet et builds en ligne de commande :
    ///   Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod ShonenClash.EditorTools.BuildScript.BuildAndroid
    ///   Unity -batchmode -quit -projectPath . -buildTarget OSXUniversal -executeMethod ShonenClash.EditorTools.BuildScript.BuildMac
    /// </summary>
    public static class BuildScript
    {
        const string ScenePath = "Assets/ShonenClash/Scenes/Arena.unity";
        const string MaterialPath = "Assets/ShonenClash/Materials/Base.mat";
        const string MenuScenePath = "Assets/ShonenClash/Scenes/Menu.unity";
        const string BundleId = "com.kevinyankam.shonenclash";

        [MenuItem("Shonen Clash/Configurer le projet")]
        public static void Setup()
        {
            EnsureScene();
            ConfigurePlayer();
            Branding.GenerateIcons();   // icône et écran de démarrage générés par code (idempotent)
            EnsureAlwaysIncludedShaders();
            CharacterImportSettings.BuildCharacterResources();   // prefab + clips Mixamo dans Resources/Characters/<id>/ (idempotent)
            AssetDatabase.SaveAssets();
            Debug.Log("[ShonenClash] Projet configuré");
        }

        [MenuItem("Shonen Clash/Build Android (APK)")]
        public static void BuildAndroid()
        {
            Setup();
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            Build(BuildTarget.Android, "Builds/Android/ShonenClash.apk");
        }

        [MenuItem("Shonen Clash/Build macOS")]
        public static void BuildMac()
        {
            Setup();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            Build(BuildTarget.StandaloneOSX, "Builds/macOS/ShonenClash.app");
        }

        [MenuItem("Shonen Clash/Build iOS simulateur (Xcode)")]
        public static void BuildIosSimulator()
        {
            Setup();
            // Projet Xcode pour le simulateur : permet de valider la compilation iOS sans iPhone branché.
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.requiresPersistentWiFi = true; // PvP local
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            Build(BuildTarget.iOS, "Builds/iOS-sim");
        }

        [MenuItem("Shonen Clash/Build iOS appareil (Xcode)")]
        public static void BuildIosDevice()
        {
            Setup();
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.requiresPersistentWiFi = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            Build(BuildTarget.iOS, "Builds/iOS");
        }

        static string TargetArg(BuildTarget t) => t == BuildTarget.Android ? "Android" : t == BuildTarget.iOS ? "iOS" : "OSXUniversal";

        static void Build(BuildTarget target, string output)
        {
            // Sans -buildTarget, URP peut retirer des passes de shaders pour la nouvelle cible (monde invisible). On refuse.
            if (Application.isBatchMode && EditorUserBuildSettings.activeBuildTarget != target)
            {
                Debug.LogError($"[ShonenClash] Lancer Unity avec -buildTarget {TargetArg(target)} (cible active : {EditorUserBuildSettings.activeBuildTarget})");
                EditorApplication.Exit(3);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { MenuScenePath, ScenePath },
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[ShonenClash] Build {target} : {s.result}, {s.totalErrors} erreur(s), {s.totalSize / (1024 * 1024)} Mo -> {output}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Scène minimale : un objet avec GameBootstrap et le matériau de référence. Le reste est construit au lancement.</summary>
        static void EnsureScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("Shader URP Lit introuvable");
                mat = new Material(shader) { name = "Base" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }

            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var app = new GameObject("ShonenClash");
                var boot = app.AddComponent<GameBootstrap>();
                boot.BaseMaterial = mat;
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var boot = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
                if (boot != null && boot.BaseMaterial == null)
                {
                    boot.BaseMaterial = mat;
                    EditorSceneManager.SaveScene(scene, ScenePath);
                }
            }

            if (!File.Exists(MenuScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var app = new GameObject("ShonenClashMenu");
                var boot = app.AddComponent<ShonenClash.Game.Flow.MenuBootstrap>();
                boot.BaseMaterial = mat;
                EditorSceneManager.SaveScene(scene, MenuScenePath);
            }

            // Ordre : Menu (scène 0, point d'entrée), puis Arena.
            var scenes = EditorBuildSettings.scenes.Where(s => File.Exists(s.path) && s.path != ScenePath && s.path != MenuScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            scenes.Insert(0, new EditorBuildSettingsScene(MenuScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // Les shaders maison ne sont référencés par aucun asset sauvegardé : le build les retirerait et
        // Shader.Find renverrait null sur l'appareil. Les mettre dans « Always Included Shaders » faisait
        // échouer l'écriture de unity_builtin_extra (assertion m_LockCount) : on les référence donc par un
        // matériau sauvegardé sous Resources/, ce qui suffit à les embarquer.
        static readonly string[] CustomShaders = { "ShonenClash/Toon", "ShonenClash/Aura", "ShonenClash/EnergyBeam", "ShonenClash/Sky" };

        static void EnsureAlwaysIncludedShaders()
        {
            var gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs);
            SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                var sh = list.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null && (sh.name == "GUI/Text Shader" || sh.name.StartsWith("ShonenClash/"))) list.DeleteArrayElementAtIndex(i);
            }
            so.ApplyModifiedProperties();

            const string dir = "Assets/ShonenClash/Resources/ShaderRefs";
            Directory.CreateDirectory(dir);
            foreach (string n in CustomShaders)
            {
                Shader s = Shader.Find(n);
                if (s == null) { Debug.LogError("[ShonenClash] Shader introuvable : " + n); continue; }
                string path = $"{dir}/{n.Substring(n.IndexOf('/') + 1)}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    AssetDatabase.CreateAsset(new Material(s) { name = Path.GetFileNameWithoutExtension(path) }, path);
                    Debug.Log("[ShonenClash] Matériau de référence créé : " + path);
                }
                else if (mat.shader != s) { mat.shader = s; EditorUtility.SetDirty(mat); }
            }
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Kevin Yankam";
            PlayerSettings.productName = "Shonen Clash";
            PlayerSettings.bundleVersion = "0.2.0";   // affichée sur l'accueil via Application.version
            PlayerSettings.Android.forceInternetPermission = true; // PvP local sur Wi-Fi
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);
            PlayerSettings.Android.bundleVersionCode = Math.Max(2, PlayerSettings.Android.bundleVersionCode);
            int.TryParse(PlayerSettings.iOS.buildNumber, out int iosBuild);
            PlayerSettings.iOS.buildNumber = Math.Max(2, iosBuild).ToString();
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            // Paysage uniquement (décision du 1er novembre 2026).
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            // Écran de démarrage : réglé par Branding.GenerateIcons (logo du jeu 2 s, fond violet nuit).
        }
    }
}
