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
            // Héros : modèle VRoid de Kevin (tools/vrm-to-fbx.py sur ~/dev/shonen-clash-vrm/kevin_hoshino.vrm). Le Y Bot reste la
            // source des clips partagés (Import/YBot/YBot@*.fbx) mais n'est plus un personnage.
            ("VRoid/kevin", "kevin", new[] { "kevin" }),
            // Personnages Mixamo de la bibliothèque (T-pose seule : les clips humanoïdes du Y Bot sont partagés).
            // Goku : modèle VRoid (~/dev/shonen-clash-vrm/goku.vrm), remplace le Mixamo hybride.
            ("VRoid/goku", "goku", new[] { "goku" }),
            ("vegeta", "vegeta", new[] { "vegeta" }),
            ("naruto", "naruto", new[] { "naruto" }),
            ("gaara", "gaara", new[] { "gaara" }),
            ("ichigo", "ichigo", new[] { "ichigo" }),
            ("byakuya", "byakuya", new[] { "byakuya" }),
            ("luffy", "luffy", new[] { "luffy" }),
            ("zoro", "zoro", new[] { "zoro" }),
            ("gardien_noyau", "gardien_noyau", new[] { "gardien_noyau" }),
            ("ombre_noyau", "ombre_noyau", new[] { "ombre_noyau" }),
            // Modèles texturés (VRoid → tools/vrm-to-fbx.py) : dossier sous VRoid/, matériaux toon texturés d'après <nom>_materials.json.
            ("VRoid/seed", "seed", new[] { "vroid_seed" }),
        };

        /// <summary>Animations importées sans avatar (T-pose pas encore importé) : réimportées dès qu'il existe.</summary>
        static readonly HashSet<string> PendingAvatar = new HashSet<string>();
        static bool _buildScheduled;

        public override uint GetVersion() => Version;

        /// <summary>Dossier des modèles texturés (VRoid convertis) : matériaux importés et remplacés par des toon texturés.</summary>
        public const string TexturedRoot = ImportRoot + "/VRoid/";
        static bool IsTextured(string path) => path.StartsWith(TexturedRoot, System.StringComparison.Ordinal);

        [System.Serializable] class VrmBone { public string human; public string bone; }
        [System.Serializable] class VrmMaterial { public string name; public string baseMap; public string alphaMode; public float cutoff = 0.5f; public bool doubleSided; public float[] baseColor; }
        [System.Serializable] class VrmSidecar { public string vrmVersion; public VrmBone[] humanBones; public VrmMaterial[] materials; }

        static string SidecarPathFor(string tposePath) => tposePath.Substring(0, tposePath.Length - "_TPose.fbx".Length) + "_materials.json";

        static VrmSidecar LoadSidecar(string tposePath)
        {
            string p = SidecarPathFor(tposePath);
            if (!File.Exists(p)) return null;
            try { return JsonUtility.FromJson<VrmSidecar>(File.ReadAllText(p)); }
            catch (System.Exception e) { Debug.LogWarning("[ShonenClash] " + p + " illisible : " + e.Message); return null; }
        }

        static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };

        /// <summary>Nom d'os VRM (<c>leftUpperArm</c>, <c>leftThumbMetacarpal</c>) → nom Unity (<c>LeftUpperArm</c>, <c>Left Thumb Proximal</c>).</summary>
        static string UnityHumanName(string vrm, string vrmVersion)
        {
            if (string.IsNullOrEmpty(vrm)) return null;
            string n = char.ToUpperInvariant(vrm[0]) + vrm.Substring(1);
            foreach (string f in Fingers)
            {
                int i = n.IndexOf(f, System.StringComparison.Ordinal);
                if (i <= 0) continue;
                string side = n.Substring(0, i), seg = n.Substring(i + f.Length);
                if (f == "Thumb" && vrmVersion != null && vrmVersion.StartsWith("1"))
                {
                    if (seg == "Metacarpal") seg = "Proximal";
                    else if (seg == "Proximal") seg = "Intermediate";
                }
                n = side + " " + f + " " + seg;
                break;
            }
            return System.Array.IndexOf(HumanTrait.BoneName, n) >= 0 ? n : null;
        }

        void OnPreprocessTexture()
        {
            if (!IsTextured(assetPath)) return;
            var ti = assetImporter as TextureImporter;
            if (ti == null) return;
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = true;
            ti.alphaIsTransparency = true;
            ti.isReadable = false;
            ti.textureCompression = TextureImporterCompression.Compressed;
        }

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
            bool textured = IsTextured(assetPath);
            // Texturés : matériaux importés (noms des emplacements) puis remplacés par des toon texturés à la génération des ressources.
            mi.materialImportMode = textured ? ModelImporterMaterialImportMode.ImportStandard : ModelImporterMaterialImportMode.None;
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
                VrmSidecar sc = textured ? LoadSidecar(assetPath) : null;
                if (sc != null && sc.humanBones != null && sc.humanBones.Length > 0)
                {
                    // Correspondance humanoïde exacte du VRM (les noms d'os Blender ne suivent pas les heuristiques d'Unity).
                    var human = new List<HumanBone>(sc.humanBones.Length);
                    foreach (VrmBone b in sc.humanBones)
                    {
                        string u = UnityHumanName(b.human, sc.vrmVersion);
                        if (u == null || string.IsNullOrEmpty(b.bone)) continue;
                        human.Add(new HumanBone { humanName = u, boneName = b.bone, limit = new HumanLimit { useDefaultValues = true } });
                    }
                    HumanDescription hd = mi.humanDescription;
                    hd.human = human.ToArray();
                    mi.humanDescription = hd;
                    context.DependsOnSourceAsset(SidecarPathFor(assetPath));
                }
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

            bool textured = IsTextured(dir + "/");
            int count = 0;
            foreach (string id in ids)
            {
                string outDir = ResourcesRoot + "/" + id;
                EnsureFolder(outDir);
                Dictionary<string, Material> toonMats = textured ? BuildTexturedMaterials(dir, tposePath, outDir) : null;
                GameObject prefab = SavePrefab(model, avatar, outDir + "/" + MixamoClipSet.PrefabName + ".prefab", toonMats);
                string setPath = outDir + "/" + MixamoClipSet.AssetName + ".asset";
                var set = AssetDatabase.LoadAssetAtPath<MixamoClipSet>(setPath);
                bool created = set == null;
                if (created) set = ScriptableObject.CreateInstance<MixamoClipSet>();
                set.Model = prefab;
                set.Avatar = avatar;
                set.Clips = clips;
                set.SourceFolder = dir;
                set.Textured = textured;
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
        /// <summary>
        /// Matériaux toon texturés d'un modèle VRoid d'après <c>&lt;nom&gt;_materials.json</c> (texture de base, couleur, découpe alpha,
        /// double face), enregistrés dans <c>&lt;ressources&gt;/Materials/&lt;nom&gt;.mat</c> (GUID conservé d'une génération à l'autre).
        /// </summary>
        static Dictionary<string, Material> BuildTexturedMaterials(string dir, string tposePath, string outDir)
        {
            var result = new Dictionary<string, Material>();
            VrmSidecar sc = LoadSidecar(tposePath);
            if (sc == null || sc.materials == null)
            {
                Debug.LogWarning("[ShonenClash] Fichier de matériaux absent : " + SidecarPathFor(tposePath));
                return result;
            }
            Shader toon = Shader.Find("ShonenClash/Toon");
            if (toon == null) { Debug.LogWarning("[ShonenClash] Shader ShonenClash/Toon introuvable."); return result; }
            string matDir = outDir + "/Materials";
            EnsureFolder(matDir);
            foreach (VrmMaterial vm in sc.materials)
            {
                if (string.IsNullOrEmpty(vm.name)) continue;
                string safe = string.Concat(vm.name.Split(Path.GetInvalidFileNameChars()));
                string path = matDir + "/" + safe + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool created = m == null;
                if (created) m = new Material(toon);
                else m.shader = toon;
                Texture2D tex = string.IsNullOrEmpty(vm.baseMap) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + vm.baseMap);
                if (!string.IsNullOrEmpty(vm.baseMap) && tex == null) Debug.LogWarning("[ShonenClash] Texture introuvable : " + dir + "/" + vm.baseMap);
                m.SetTexture("_BaseMap", tex);
                Color c = vm.baseColor != null && vm.baseColor.Length >= 3
                    ? new Color(vm.baseColor[0], vm.baseColor[1], vm.baseColor[2], vm.baseColor.Length > 3 ? vm.baseColor[3] : 1f) : Color.white;
                c.a = 1f;
                m.SetColor("_BaseColor", c);
                bool opaque = string.IsNullOrEmpty(vm.alphaMode) || vm.alphaMode.ToUpperInvariant() == "OPAQUE";
                m.SetFloat("_Cutoff", opaque ? 0f : Mathf.Clamp(vm.cutoff > 0f ? vm.cutoff : 0.5f, 0.2f, 0.9f));
                m.SetFloat("_Cull", vm.doubleSided ? 0f : 2f);
                m.SetFloat("_OutlineWidth", 0.018f);
                m.SetColor("_OutlineColor", new Color(0.04f, 0.03f, 0.07f, 1f));
                m.SetColor("_RimColor", new Color(1f, 1f, 1f, 0.25f));
                m.SetFloat("_RimPower", 3.5f);
                if (created) AssetDatabase.CreateAsset(m, path);
                else EditorUtility.SetDirty(m);
                result[vm.name] = m;
            }
            return result;
        }

        static GameObject SavePrefab(GameObject model, Avatar avatar, string path, Dictionary<string, Material> toonMats = null)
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
                    int slots = smr.sharedMesh != null ? Mathf.Max(1, smr.sharedMesh.subMeshCount) : 1;
                    var mats = new Material[slots];
                    if (toonMats != null)
                    {
                        // Texturé : chaque emplacement reçoit le toon texturé du matériau FBX de même nom.
                        Material[] src = smr.sharedMaterials;
                        for (int s = 0; s < slots; s++)
                        {
                            string n = s < src.Length && src[s] != null ? src[s].name : null;
                            if (n == null || !toonMats.TryGetValue(n, out mats[s]))
                                Debug.LogWarning("[ShonenClash] Matériau sans toon texturé : " + smr.name + "[" + s + "] " + n);
                        }
                    }
                    smr.sharedMaterials = mats;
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
