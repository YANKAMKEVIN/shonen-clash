using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.EditorTools;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Garde-fou de la table <see cref="CharacterModels.All"/> : quand une ligne passe sur un modèle VRoid
    /// (<c>"VRoid/&lt;id&gt;"</c>), les fichiers produits par <c>tools/vrm-to-fbx.py</c> doivent être là, sinon l'import Unity
    /// garderait silencieusement l'ancien modèle (simple avertissement dans la console).
    /// </summary>
    public class CharacterModelsTests
    {
        const string ImportDir = "Assets/ShonenClash/Characters/Import";

        /// <summary>Os humanoïdes obligatoires pour un avatar Unity, en noms VRM.</summary>
        static readonly string[] RequiredHumanBones =
        {
            "hips", "spine", "head",
            "leftUpperArm", "leftLowerArm", "leftHand", "rightUpperArm", "rightLowerArm", "rightHand",
            "leftUpperLeg", "leftLowerLeg", "leftFoot", "rightUpperLeg", "rightLowerLeg", "rightFoot",
        };

        static string RepoRoot()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "ShonenClash"))) dir = dir.Parent;
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return dir.FullName;
        }

        static string FolderPath(string folder) => Path.Combine(RepoRoot(), ImportDir, folder);

        [Test]
        public void Every_roster_character_has_exactly_one_model_entry()
        {
            var owner = new Dictionary<string, string>();
            foreach (var (folder, _, ids) in CharacterModels.All)
                foreach (string id in ids)
                {
                    Assert.That(owner.ContainsKey(id), Is.False, $"id {id} porté par {(owner.ContainsKey(id) ? owner[id] : "")} et {folder}");
                    owner[id] = folder;
                }
            foreach (CharacterData c in Roster.All)
                Assert.That(owner.ContainsKey(c.Id), Is.True, $"{c.Id} n'a pas de modèle dans CharacterModels.All");
            foreach (string id in owner.Keys)
                Assert.That(Roster.TryGet(id, out _) || id == "vroid_seed", Is.True, $"id hors roster : {id}");
        }

        [Test]
        public void Every_entry_points_to_an_existing_tpose()
        {
            foreach (var (folder, baseName, _) in CharacterModels.All)
            {
                string tpose = Path.Combine(FolderPath(folder), baseName + "_TPose.fbx");
                Assert.That(File.Exists(tpose), Is.True, $"T-pose introuvable : {ImportDir}/{folder}/{baseName}_TPose.fbx");
            }
        }

        [Test]
        public void Vroid_entries_have_a_usable_materials_sidecar()
        {
            int vroid = 0;
            foreach (var (folder, baseName, _) in CharacterModels.All)
            {
                if (!CharacterModels.IsVroid(folder)) continue;
                vroid++;
                string dir = FolderPath(folder);
                string json = Path.Combine(dir, baseName + "_materials.json");
                Assert.That(File.Exists(json), Is.True, $"{folder} : {baseName}_materials.json manquant (relancer tools/vrm-to-fbx.py)");

                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(json));
                JsonElement root = doc.RootElement;
                var humans = new HashSet<string>();
                foreach (JsonElement b in root.GetProperty("humanBones").EnumerateArray())
                    if (!string.IsNullOrEmpty(b.GetProperty("bone").GetString())) humans.Add(b.GetProperty("human").GetString());
                foreach (string required in RequiredHumanBones)
                    Assert.That(humans, Does.Contain(required), $"{folder} : os humanoïde {required} absent du JSON");

                JsonElement mats = root.GetProperty("materials");
                Assert.That(mats.GetArrayLength(), Is.GreaterThan(0), $"{folder} : aucun matériau");
                foreach (JsonElement m in mats.EnumerateArray())
                {
                    Assert.That(m.GetProperty("name").GetString(), Is.Not.Empty, $"{folder} : matériau sans nom");
                    if (m.TryGetProperty("baseMap", out JsonElement map) && map.ValueKind == JsonValueKind.String)
                        Assert.That(File.Exists(Path.Combine(dir, map.GetString())), Is.True, $"{folder} : texture {map.GetString()} manquante");
                }
            }
            Assert.That(vroid, Is.GreaterThanOrEqualTo(3), "kevin, goku et seed sont des modèles VRoid");
        }

        [Test]
        public void IsVroid_matches_the_textured_import_folder()
        {
            Assert.That(CharacterModels.IsVroid("VRoid/goku"), Is.True);
            Assert.That(CharacterModels.IsVroid("vegeta"), Is.False);
            Assert.That(CharacterModels.IsVroid("vroid/goku"), Is.False, "même casse que le dossier Import/VRoid/");
            Assert.That(CharacterModels.IsVroid(null), Is.False);
        }
    }
}
