using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Clips Mixamo connus du jeu (nom du clip = partie après le <c>@</c> du fichier FBX, voir
    /// <c>Editor/CharacterImportSettings.cs</c>). L'ordre sert d'index dans <see cref="MixamoClipSet.Clips"/>.
    /// </summary>
    public enum MixamoClip
    {
        Idle = 0,
        Walk,
        Run,
        Punch1,
        Punch2,
        Kick,
        Heavy,
        Block,
        Hit,
        Knockdown,
        GetUp,
        Victory,
        Death,
        /// <summary>Relevée depuis le ventre (suite naturelle du Knockdown). Absent → <see cref="GetUp"/>.</summary>
        GetUpStomach,
        /// <summary>Esquive de boxe en retrait (dash latéral / arrière). Absent → <see cref="Run"/> accéléré.</summary>
        Dodge,
        /// <summary>Provocation de boxe. Absent → première moitié de <see cref="Victory"/>.</summary>
        Taunt,
    }

    /// <summary>
    /// Personnage Mixamo prêt à jouer : prefab du modèle (maillage + squelette humanoïde + Animator sans contrôleur), avatar
    /// et un clip par <see cref="MixamoClip"/>. Généré par l'éditeur (<c>CharacterImportSettings.BuildCharacterResources</c>,
    /// appelé par <c>BuildScript.Setup</c> et après chaque import de FBX) dans
    /// <c>Assets/ShonenClash/Resources/Characters/&lt;id&gt;/ClipSet.asset</c>, chargé au runtime par
    /// <see cref="CharacterVisualFactory"/> via <c>Resources.Load</c>. Les références (prefab, clips) embarquent les FBX dans le build.
    /// </summary>
    public sealed class MixamoClipSet : ScriptableObject
    {
        public const int ClipCount = 16;
        /// <summary>Dossier sous <c>Resources</c> : <c>Characters/&lt;id&gt;/</c>.</summary>
        public const string ResourcesFolder = "Characters";
        /// <summary>Nom de l'asset de clips dans le dossier du personnage.</summary>
        public const string AssetName = "ClipSet";
        /// <summary>Nom du prefab du modèle dans le dossier du personnage.</summary>
        public const string PrefabName = "Model";

        /// <summary>Noms des clips, dans l'ordre de <see cref="MixamoClip"/> (sans allocation, contrairement à Enum.GetNames).</summary>
        public static readonly string[] ClipNames =
        {
            "Idle", "Walk", "Run", "Punch1", "Punch2", "Kick", "Heavy", "Block", "Hit", "Knockdown", "GetUp", "Victory", "Death",
            "GetUpStomach", "Dodge", "Taunt",
        };

        [Tooltip("Prefab du modèle (Animator humanoïde sans contrôleur, SkinnedMeshRenderer).")]
        public GameObject Model;
        [Tooltip("Avatar humanoïde du T-pose (repli si le prefab n'en porte pas).")]
        public Avatar Avatar;
        [Tooltip("Un clip par MixamoClip, dans l'ordre de l'énumération.")]
        public AnimationClip[] Clips = new AnimationClip[ClipCount];
        [Tooltip("Dossier d'import d'origine (information).")]
        public string SourceFolder;
        [Tooltip("Modèle texturé (VRoid) : il garde ses matériaux toon texturés, pas de palette ni de tête posée.")]
        public bool Textured;

        /// <summary>Clip demandé, ou null s'il manque.</summary>
        public AnimationClip Get(MixamoClip clip)
        {
            int i = (int)clip;
            return Clips != null && i >= 0 && i < Clips.Length ? Clips[i] : null;
        }

        /// <summary>Utilisable : un modèle et au moins le clip de repos.</summary>
        public bool IsUsable => Model != null && Get(MixamoClip.Idle) != null;

        /// <summary>Chemin <c>Resources.Load</c> du jeu de clips d'un personnage.</summary>
        public static string ResourcePath(string characterId) => ResourcesFolder + "/" + characterId + "/" + AssetName;
    }
}
