#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace ShonenClash.EditorTools
{
    /// <summary>
    /// Ajoute au manifeste Android généré les permissions du PvP local (Wi-Fi, multicast pour la découverte LAN).
    /// Passe par le projet Gradle généré plutôt que par un manifeste personnalisé complet, plus fragile à maintenir.
    /// </summary>
    public sealed class AndroidManifestPermissions : IPostGenerateGradleAndroidProject
    {
        static readonly string[] Permissions =
        {
            "android.permission.INTERNET",
            "android.permission.ACCESS_WIFI_STATE",
            "android.permission.CHANGE_WIFI_MULTICAST_STATE",
            "android.permission.ACCESS_NETWORK_STATE",
        };

        public int callbackOrder => 10;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) { Debug.LogWarning("[ShonenClash] Manifeste introuvable : " + manifest); return; }
            string xml = File.ReadAllText(manifest);
            int added = 0;
            foreach (string p in Permissions)
            {
                if (xml.Contains("\"" + p + "\"")) continue;
                int idx = xml.IndexOf("<application");
                if (idx < 0) break;
                xml = xml.Insert(idx, $"<uses-permission android:name=\"{p}\" />\n    ");
                added++;
            }
            if (added > 0) { File.WriteAllText(manifest, xml); Debug.Log($"[ShonenClash] {added} permission(s) ajoutée(s) au manifeste Android"); }
        }
    }
}
#endif
