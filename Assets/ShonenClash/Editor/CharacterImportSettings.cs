using System.Collections.Generic;
using System.IO;
using ShonenClash.Game.Visual;
using UnityEditor;
using UnityEngine;

namespace ShonenClash.EditorTools
{
    /// <summary>
    /// Import automatique des personnages (tout FBX sous <c>Assets/ShonenClash/Characters/</c>) et génération des ressources
    /// chargées au runtime.
    ///
    /// Modèle (<c>&lt;Nom&gt;_TPose.fbx</c>, ou tout FBX sans <c>@</c>) : rig Humanoid avec avatar créé depuis ce modèle,
    /// échelle 1 (unités du fichier converties), matériaux non importés (on applique les nôtres), ni caméras ni lumières,
    /// pas d'animation. Animations (<c>&lt;Nom&gt;@&lt;Clip&gt;.fbx</c>, sans maillage) : Humanoid avec l'avatar copié du
    /// T-pose (<c>sourceAvatar</c>), compression optimale, un clip nommé d'après la partie après le <c>@</c> ; boucle
    /// (<c>loopTime</c> + <c>loopPose</c>) pour Idle / Walk / Run ; racine entièrement « cuite » dans la pose
    /// (rotation, hauteur, XZ, d'après l'original) : les clips jouent sur place, c'est le CharacterController qui déplace le corps.
    ///
    /// Idempotent : les réglages sont réappliqués à chaque import ; <see cref="GetVersion"/> force le réimport de tous les
    /// FBX concernés quand ces règles changent (à incrémenter à chaque modification).
    ///
    /// Ressources : <see cref="BuildCharacterResources"/> écrit, pour chaque personnage associé à un modèle
    /// (<see cref="Models"/>), <c>Assets/ShonenClash/Resources/Characters/&lt;id&gt;/Model.prefab</c> et <c>ClipSet.asset</c>
    /// (<see cref="MixamoClipSet"/>). Appelé par <c>BuildScript.Setup</c> et, dans l'éditeur, après chaque import de FBX de personnage.
    /// </summary>
    public sealed class CharacterImportSettings : AssetPostprocessor
    {
        /// <summary>Version des règles d'import : à incrémenter pour forcer le réimport après une fusion.</summary>
        const uint Version = 2;   // 2 : Knockdown / Dodge sans XZ cuit, textures incorporées ignorées

        public const string CharactersRoot = "Assets/ShonenClash/Characters/";
        public const string ImportRoot = "Assets/ShonenClash/Characters/Import";
        public const string ResourcesRoot = "Assets/ShonenClash/Resources/Characters";

        /// <summary>Clips joués en boucle.</summary>
        static readonly string[] LoopClips = { "Idle", "Walk", "Run" };

        /// <summary>Clips dont le déplacement XZ de la racine n'est pas cuit dans la pose (chute et esquive sur place).</summary>
        static readonly string[] FreeRootXZClips = { "Knockdown", "Dodge" };

        /// <summary>
        /// Modèles importés → personnages qui les portent. Le Y Bot est associé au héros seulement ; les autres restent en
        /// mannequin procédural (ou prennent le Y Bot teinté si <c>MixamoAnimator.UseForAll</c>).
        /// </summary>
        public static readonly (string folder, string baseName, string[] ids)[] Models =
        {
            ("YBot", "YBot", new[] { "kevin" }),
            // Personnages Mixamo de la bibliothèque (T-pose seule : les clips humanoïdes du Y Bot sont partagés).
            ("goku", "goku", new[] { "goku" }),
            ("vegeta", "vegeta", new[] { "vegeta" }),
            ("naruto", "naruto", new[] { "naruto" }),
            ("gaara", "gaara", new[] { "gaara" }),
            ("ichigo", "ichigo", new[] { "ichigo" }),
            ("byakuya", "byakuya", new[] { "byakuya" }),
            ("luffy", "luffy", new[] { "luffy" }),
            ("zoro", "zoro", new[] { "zoro" }),
            ("gardien_noyau", "gardien_noyau", new[] { "gardien_noyau" }),
            ("ombre_noyau", "ombre_noyau", new[] { "ombre_noyau" }),
        };

        /// <summary>Animations importées sans avatar (T-pose pas encore importé) : réimportées dès qu'il existe.</summary>
        static readonly HashSet<string> PendingAvatar = new HashSet<string>();
        static bool _buildScheduled;

        public override uint GetVersion() => Version;

        static bool IsCharacterAsset(string path) =>
            path.StartsWith(CharactersRoot, System.StringComparison.Ordinal)
            && path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);

        static bool IsAnimationFile(string path) => Path.GetFileNameWithoutExtension(path).IndexOf('@') > 0;

        /// <summary>Chemin du T-pose d'une animation : <c>Dossier/Nom@Clip.fbx</c> → <c>Dossier/Nom_TPose.fbx</c> (ou <c>Nom.fbx</c>).</summary>
        public static string TPosePathFor(string animationPath)
        {
            string dir = Path.GetDirectoryName(animationPath)?.Replace('\\', '/');
            string file = Path.GetFileNameWithoutExtension(animationPath);
            int at = file.IndexOf('@');
            string baseName = at > 0 ? file.Substring(0, at) : file;
            string tpose = dir + "/" + baseName + "_TPose.fbx";
            if (File.Exists(tpose)) return tpose;
            string plain = dir + "/" + baseName + ".fbx";
            return File.Exists(plain) ? plain : tpose;
        }

        // ------------------------------------------------------------------ import du modèle

        void OnPreprocessModel()
        {
            if (!IsCharacterAsset(assetPath)) return;
            var mi = assetImporter as ModelImporter;
            if (mi == null) return;

            mi.globalScale = 1f;
            mi.useFileScale = true;
            // Matériaux non importés : les textures incorporées des FBX (jusqu'à 50 Mo) ne deviennent pas des assets du projet
            // et n'entrent pas dans le build ; ExtractTextures n'est jamais appelé. Le poids reste dans les fichiers sources
            // (voir docs/tech/assets.md pour les alléger).
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.importBlendShapes = false;
            mi.isReadable = false;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.optimizeGameObjects = false;   // os accessibles (main droite pour la lame, couches additives)

            if (!IsAnimationFile(assetPath))
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;   // T-pose : aucune prise utile
                return;
            }

            mi.importAnimation = true;
            mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            mi.resampleCurves = true;
            string tposePath = TPosePathFor(assetPath);
            // Réimporte l'animation quand le T-pose change (et l'importe après lui).
            if (File.Exists(tposePath)) context.DependsOnArtifact(tposePath);
            Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(tposePath);
            if (avatar != null && avatar.isHuman)
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = avatar;
                PendingAvatar.Remove(assetPath);
            }
            else
            {
                // T-pose pas encore importé (premier import : « @ » passe avant « _ » dans l'ordre alphabétique) :
                // avatar provisoire depuis le squelette de l'animation, réimport dès que le T-pose existe.
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                PendingAvatar.Add(assetPath);
            }
        }

        void OnPreprocessAnimation()
        {
            if (!IsCharacterAsset(assetPath) || !IsAnimationFile(assetPath)) return;
            var mi = assetImporter as ModelImporter;
            if (mi == null) return;
            ModelImporterClipAnimation[] defaults = mi.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) return;

            string file = Path.GetFileNameWithoutExtension(assetPath);
            string clipName = file.Substring(file.IndexOf('@') + 1);
            bool loop = System.Array.IndexOf(LoopClips, clipName) >= 0;

            // Mixamo exporte une seule prise (« mixamo.com ») : on la garde entière, renommée.
            ModelImporterClipAnimation c = defaults[0];
            c.name = clipName;
            c.loopTime = loop;
            c.loopPose = loop;
            c.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            // Racine cuite dans la pose (le clip joue sur place, tel qu'écrit), sauf pour les clips qui déplacent beaucoup le
            // bassin : Knockdown (recul de 1,7 m et quart de tour) et Dodge (retrait de 35 cm) gardent le corps au pied de la
            // capsule (XZ, et lacet pour le Knockdown, non cuits : retirés puisque le mouvement racine n'est pas appliqué).
            bool freeXZ = System.Array.IndexOf(FreeRootXZClips, clipName) >= 0;
            c.lockRootRotation = clipName != "Knockdown";
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;
            c.keepOriginalPositionY = true;
            c.heightFromFeet = false;
            c.lockRootPositionXZ = !freeXZ;
            c.keepOriginalPositionXZ = true;
            c.mirror = false;
            mi.clipAnimations = new[] { c };
        }

        // ------------------------------------------------------------------ après import

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool touched = false;
            foreach (string p in imported) if (IsCharacterAsset(p)) { touched = true; break; }
            if (!touched) return;

            // Animations importées avant leur T-pose : réimport maintenant que l'avatar existe.
            if (PendingAvatar.Count > 0)
            {
                var ready = new List<string>();
                foreach (string anim in PendingAvatar)
                {
                    Avatar a = AssetDatabase.LoadAssetAtPath<Avatar>(TPosePathFor(anim));
                    if (a != null && a.isHuman) ready.Add(anim);
                }
                if (ready.Count > 0)
                {
                    EditorApplication.delayCall += () =>
                    {
                        foreach (string anim in ready) AssetDatabase.ImportAsset(anim, ImportAssetOptions.ForceUpdate);
                    };
                }
            }

            if (_buildScheduled) return;
            _buildScheduled = true;
            EditorApplication.delayCall += () =>
            {
                _buildScheduled = false;
                BuildCharacterResources();
            };
        }

        // ------------------------------------------------------------------ ressources runtime

        /// <summary>
        /// Écrit <c>Resources/Characters/&lt;id&gt;/Model.prefab</c> et <c>ClipSet.asset</c> pour chaque personnage de
        /// <see cref="Models"/>. Idempotent (assets réécrits en place, GUID conservés). Sans T-pose importé : ne fait rien.
        /// </summary>
        [MenuItem("Shonen Clash/Personnages : regénérer les ressources Mixamo")]
        public static void BuildCharacterResources()
        {
            int built = 0;
            foreach (var (folder, baseName, ids) in Models)
                built += BuildModel(folder, baseName, ids);
            if (built > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"[ShonenClash] Ressources Mixamo : {built} personnage(s) dans {ResourcesRoot}");
            }
        }

        static int BuildModel(string folder, string baseName, string[] ids)
        {
            string dir = ImportRoot + "/" + folder;
            string tposePath = dir + "/" + baseName + "_TPose.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(tposePath);
            Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(tposePath);
            if (model == null)
            {
                Debug.LogWarning("[ShonenClash] Modèle Mixamo introuvable : " + tposePath);
                return 0;
            }
            if (avatar == null || !avatar.isHuman)
                Debug.LogWarning("[ShonenClash] Avatar humanoïde absent ou invalide : " + tposePath + " (réimporter le dossier).");

            var clips = new AnimationClip[MixamoClipSet.ClipCount];
            int missing = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                string clipPath = dir + "/" + baseName + "@" + MixamoClipSet.ClipNames[i] + ".fbx";
                clips[i] = LoadClip(clipPath, MixamoClipSet.ClipNames[i]);
                if (clips[i] == null)
                {
                    // Repli : clips humanoïdes partagés du Y Bot (retarget automatique par l'avatar).
                    clipPath = ImportRoot + "/YBot/YBot@" + MixamoClipSet.ClipNames[i] + ".fbx";
                    clips[i] = LoadClip(clipPath, MixamoClipSet.ClipNames[i]);
                }
                if (clips[i] == null)
                {
                    missing++;
                    Debug.LogWarning("[ShonenClash] Clip Mixamo manquant : " + clipPath);
                }
                else if (!clips[i].humanMotion)
                    Debug.LogWarning("[ShonenClash] Clip non humanoïde (avatar source manquant ?) : " + clipPath);
            }

            int count = 0;
            foreach (string id in ids)
            {
                string outDir = ResourcesRoot + "/" + id;
                EnsureFolder(outDir);
                GameObject prefab = SavePrefab(model, avatar, outDir + "/" + MixamoClipSet.PrefabName + ".prefab");
                string setPath = outDir + "/" + MixamoClipSet.AssetName + ".asset";
                var set = AssetDatabase.LoadAssetAtPath<MixamoClipSet>(setPath);
                bool created = set == null;
                if (created) set = ScriptableObject.CreateInstance<MixamoClipSet>();
                set.Model = prefab;
                set.Avatar = avatar;
                set.Clips = clips;
                set.SourceFolder = dir;
                if (created) AssetDatabase.CreateAsset(set, setPath);
                else EditorUtility.SetDirty(set);
                count++;
            }
            if (missing > 0) Debug.LogWarning($"[ShonenClash] {baseName} : {missing} clip(s) manquant(s), repli sur Idle pour ces actions.");
            return count;
        }

        static AnimationClip LoadClip(string path, string clipName)
        {
            AnimationClip fallback = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(o is AnimationClip clip) || clip.name.StartsWith("__preview__", System.StringComparison.Ordinal)) continue;
                if (clip.name == clipName) return clip;
                if (fallback == null) fallback = clip;
            }
            return fallback;
        }

        /// <summary>Prefab du modèle : Animator humanoïde sans contrôleur, pas de mouvement racine, toujours animé.</summary>
        static GameObject SavePrefab(GameObject model, Avatar avatar, string path)
        {
            var instance = (GameObject)Object.Instantiate(model);
            try
            {
                instance.name = model.name;
                Animator anim = instance.GetComponent<Animator>();
                if (anim == null) anim = instance.AddComponent<Animator>();
                if (avatar != null) anim.avatar = avatar;
                anim.runtimeAnimatorController = null;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (SkinnedMeshRenderer smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = false;
                    smr.skinnedMotionVectors = false;
                    smr.sharedMaterials = new Material[smr.sharedMesh != null ? Mathf.Max(1, smr.sharedMesh.subMeshCount) : 1];
                }
                return PrefabUtility.SaveAsPrefabAsset(instance, path);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
