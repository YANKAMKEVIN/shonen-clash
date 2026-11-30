using System;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Table de frame data (GDD 9.3) générée depuis Roster, FighterStats et TechniqueDef : démarrage, actif,
    /// récupération (en images à 60 i/s), dégâts, coût. Régénérer docs/tech/frame-data.md :
    /// <c>dotnet test --filter FullyQualifiedName~FrameDataTable</c> (test Explicit).
    /// </summary>
    public static class FrameData
    {
        static string F(float seconds) => ((int)Math.Round(seconds * 60f, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);
        static string N(float v) => v.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');

        static string Kind(TechniqueKind k) => k == TechniqueKind.Projectile ? "tir" : k == TechniqueKind.Zone ? "zone" : "ruée";

        public static string Build()
        {
            var sb = new StringBuilder();
            sb.Append("# Frame data\n\n");
            sb.Append("Généré par `tests/ShonenClash.Tests/FrameDataTable.cs` depuis `Roster`, `FighterStats` et `TechniqueDef` : ne pas modifier à la main.\n");
            sb.Append("Régénérer : `dotnet test tests/ShonenClash.Tests --filter FullyQualifiedName~FrameDataTable`.\n\n");
            sb.Append("Images à 60 i/s (1 image = 16,7 ms). Dém. = démarrage, Act. = actif, Réc. = récupération. ");
            sb.Append("Coût = énergie réellement dépensée (coût de la technique × facteur du personnage). ");
            sb.Append("Portée en mètres (zone : rayon ; tir : distance maximale).\n");

            var common = new FighterStats();
            sb.Append("\n## Commun à tous\n\n| Action | Dém. | Act. | Réc. | Dégâts | Note |\n|---|---|---|---|---|---|\n");
            sb.Append($"| Saisie (ATK + GARDE) | {F(common.GrabStartup)} | {F(common.GrabActive)} | {F(common.GrabRecovery)} (ratée {F(common.GrabWhiffRecovery)}) | {N(common.GrabDamage)} | imblocable, projette, portée {N(common.GrabRange)} m |\n");
            sb.Append($"| Esquive parfaite | — | {F(common.PerfectDodgeWindow)} | — | — | dash latéral ; l'attaquant est déséquilibré {F(common.PerfectDodgeStagger)} images |\n");
            sb.Append($"| Garde parfaite | — | {F(common.PerfectGuardWindow)} | — | — | l'attaquant est étourdi {F(common.PerfectGuardStagger)} images |\n");

            foreach (CharacterData c in Roster.All)
            {
                FighterStats s = c.Stats;
                sb.Append($"\n## {c.DisplayName} (`{c.Id}`{(c.IsBoss ? ", boss" : "")})\n\n");
                sb.Append($"{c.Archetype}, {N(s.MaxHp)} PV, marche {N(s.MoveSpeed)} m/s, dash {N(s.DashSpeed)} m/s ({F(s.DashDuration)} images), portée {N(s.AttackReach)} m, hitstun {F(s.HitstunDuration)} images.\n\n");
                sb.Append("| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |\n|---|---|---|---|---|---|---|---|\n");
                for (int i = 0; i < s.LightChain.Length; i++)
                {
                    AttackStep st = s.LightChain[i];
                    sb.Append($"| Léger {i + 1} | coup | {F(st.Startup)} | {F(st.Active)} | {F(st.Recovery)} | {N(st.Damage)} | — | {N(s.AttackReach)} |\n");
                }
                AttackStep h = s.HeavyAttack;
                sb.Append($"| Lourd | coup | {F(h.Startup)} | {F(h.Active)} | {F(h.Recovery)} | {N(h.Damage)} | — | {N(s.AttackReach)} |\n");
                foreach (TechniqueDef t in new[] { c.Technique1, c.Technique2, c.Technique3, c.Ultimate })
                {
                    if (t == null) continue;
                    string cost = t.IsUltimate ? "3 barres" : N(t.EnergyCost * s.TechniqueCostFactor);
                    sb.Append($"| {t.DisplayName}{(t.IsUltimate ? " (ultime)" : "")} | {Kind(t.Kind)} | {F(t.Startup)} | {F(t.Active)} | {F(t.Recovery)} | {N(t.Damage)} | {cost} | {N(t.Range)} |\n");
                }
            }
            return sb.ToString();
        }

        /// <summary>Racine du dépôt (dossier qui contient Assets/), en remontant depuis le dossier des tests.</summary>
        public static string RepoRoot()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets"))) dir = dir.Parent;
            return dir?.FullName;
        }
    }

    public class FrameDataTests
    {
        [Test]
        public void Table_covers_every_character_and_move()
        {
            string md = FrameData.Build();
            foreach (CharacterData c in Roster.All)
            {
                Assert.That(md, Does.Contain($"`{c.Id}`"), c.Id);
                Assert.That(md, Does.Contain($"| {c.Ultimate.DisplayName} (ultime) |"), c.Id);
            }
            Assert.That(md, Does.Contain("| Léger 1 | coup | 7 | 5 | 16 | 25 |"), "valeurs par défaut du Polyvalent en images");
        }

        [Test]
        public void Committed_table_is_up_to_date()
        {
            string path = Path.Combine(FrameData.RepoRoot(), "docs", "tech", "frame-data.md");
            Assert.That(File.Exists(path), Is.True, path);
            Assert.That(File.ReadAllText(path).Replace("\r\n", "\n"), Is.EqualTo(FrameData.Build()),
                "docs/tech/frame-data.md est en retard sur les réglages : le régénérer (test Explicit FrameDataTable).");
        }
    }

    [Explicit("Régénère docs/tech/frame-data.md")]
    public class FrameDataTable
    {
        [Test]
        public void Write_docs_tech_frame_data()
        {
            string path = Path.Combine(FrameData.RepoRoot(), "docs", "tech", "frame-data.md");
            File.WriteAllText(path, FrameData.Build(), new UTF8Encoding(false));
            TestContext.Out.WriteLine("écrit : " + path);
        }
    }
}
