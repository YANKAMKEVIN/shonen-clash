namespace ShonenClash.EditorTools
{
    /// <summary>
    /// Table des modèles de personnages : dossier sous <c>Assets/ShonenClash/Characters/Import/</c>, nom de base des fichiers
    /// (<c>&lt;nom&gt;_TPose.fbx</c>) et ids de roster qui le portent. C# pur (sans UnityEngine) : lue par
    /// <see cref="CharacterImportSettings"/> et vérifiée hors Unity par <c>tests/ShonenClash.Tests/CharacterModelsTests.cs</c>
    /// (chaque id du roster a un modèle, les fichiers existent, le JSON d'un VRoid a la correspondance humanoïde minimale).
    ///
    /// Passer un personnage sur un vrai modèle VRoid = convertir le VRM avec <c>tools/vrm-to-fbx.py</c> vers
    /// <c>Import/VRoid/&lt;id&gt;/</c>, puis changer SA ligne : <c>("vegeta", "vegeta", …)</c> → <c>("VRoid/vegeta", "vegeta", …)</c>.
    /// Tant que la ligne n'est pas changée, le personnage garde son modèle actuel (Mixamo hybride) : c'est le repli.
    /// </summary>
    public static class CharacterModels
    {
        /// <summary>Préfixe des dossiers de modèles texturés (VRoid convertis).</summary>
        public const string VroidPrefix = "VRoid/";

        public static bool IsVroid(string folder) =>
            folder != null && folder.StartsWith(VroidPrefix, System.StringComparison.Ordinal);

        public static readonly (string folder, string baseName, string[] ids)[] All =
        {
            // Héros : modèle VRoid de Kevin (tools/vrm-to-fbx.py sur ~/dev/shonen-clash-vrm/kevin_hoshino.vrm). Le Y Bot reste la
            // source des clips partagés (Import/YBot/YBot@*.fbx) mais n'est plus un personnage.
            ("VRoid/kevin", "kevin", new[] { "kevin" }),
            // Modèles provisoires (lot 3 : remplacés par les modèles originaux des champions, dossiers renommés).
            ("VRoid/goku", "goku", new[] { "sora" }),
            // Personnages Mixamo de la bibliothèque (T-pose seule : les clips humanoïdes du Y Bot sont partagés), en attendant
            // leur modèle VRoid : remplacer "<id>" par "VRoid/<id>" dans le dossier quand Import/VRoid/<id>/ existe.
            ("vegeta", "vegeta", new[] { "odai" }),
            ("naruto", "naruto", new[] { "mio" }),
            ("gaara", "gaara", new[] { "tessa" }),
            ("ichigo", "ichigo", new[] { "ren" }),
            ("byakuya", "byakuya", new[] { "liora" }),
            ("luffy", "luffy", new[] { "brakka" }),
            ("zoro", "zoro", new[] { "ilan" }),
            ("gardien_noyau", "gardien_noyau", new[] { "gardien_noyau" }),
            ("ombre_noyau", "ombre_noyau", new[] { "ombre_noyau" }),
            // Modèle d'essai de la chaîne VRoid (substitution -shonen-model kevin=vroid_seed), hors roster.
            ("VRoid/seed", "seed", new[] { "vroid_seed" }),
        };
    }
}
