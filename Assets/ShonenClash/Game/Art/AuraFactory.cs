using UnityEngine;

namespace ShonenClash.Game.Art
{
    /// <summary>
    /// Pose une aura d'énergie (sphère ou capsule additive, shader ShonenClash/Aura) autour d'un corps ou d'un projectile.
    /// </summary>
    public static class AuraFactory
    {
        /// <summary>
        /// Crée une enveloppe sphérique enfant de <paramref name="parent"/>. <paramref name="localScale"/> est le diamètre
        /// (par exemple (1.5, 2.4, 1.5) autour d'une capsule de 2 m). L'objet est actif ; le désactiver pour couper l'aura.
        /// Le matériau est propre à l'aura et détruit avec elle.
        /// </summary>
        public static Renderer Attach(Transform parent, Color color, float intensity, Vector3 localPosition, Vector3 localScale, Material fallbackLit = null)
        {
            var go = new GameObject("Aura");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = ArtMeshes.Sphere();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = ToonMaterials.Aura(color, intensity, fallbackLit);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            go.AddComponent<OwnedMaterial>();
            return r;
        }

        /// <summary>Change la couleur d'énergie et l'intensité d'une aura créée par <see cref="Attach"/>.</summary>
        public static void SetEnergy(Renderer aura, Color color, float intensity)
        {
            if (aura == null) return;
            Material m = aura.sharedMaterial;
            if (m == null) return;
            if (m.HasProperty(ToonMaterials.ColorId)) m.SetColor(ToonMaterials.ColorId, color);
            if (m.HasProperty(ToonMaterials.IntensityId)) m.SetFloat(ToonMaterials.IntensityId, intensity);
        }

        /// <summary>Détruit le matériau unique du renderer avec son GameObject.</summary>
        sealed class OwnedMaterial : MonoBehaviour
        {
            void OnDestroy()
            {
                var r = GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null) Destroy(r.sharedMaterial);
            }
        }
    }
}
