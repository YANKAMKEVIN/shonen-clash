using System;
using NUnit.Framework;
using ShonenClash.Game.Audio;

namespace ShonenClash.Tests
{
    /// <summary>Banque d'effets synthétisés : chaque <see cref="SfxId"/> a une recette saine (Game/Audio, C# pur).</summary>
    public class SfxRecipesTests
    {
        [Test]
        public void EveryId_HasARecipe_WithBoundedSamples()
        {
            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
            {
                float[] samples = SfxRecipes.Build(id);
                Assert.That(samples, Is.Not.Null.And.Not.Empty, id.ToString());
                float peak = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    Assert.That(float.IsNaN(samples[i]), Is.False, id + " : échantillon invalide");
                    peak = Math.Max(peak, Math.Abs(samples[i]));
                }
                Assert.That(peak, Is.GreaterThan(0.05f), id + " : effet muet");
                Assert.That(peak, Is.LessThanOrEqualTo(1.0001f), id + " : saturation");
            }
        }

        [Test]
        public void DeniedTap_IsShortAndQuieterThanAHit()
        {
            float[] denied = SfxRecipes.Build(SfxId.UiDenied);
            Assert.That(denied.Length, Is.LessThan(SfxSynth.SampleRate / 4), "moins d'un quart de seconde");
            Assert.That(Peak(denied), Is.LessThan(Peak(SfxRecipes.Build(SfxId.LightHit1))));
        }

        static float Peak(float[] s)
        {
            float p = 0f;
            for (int i = 0; i < s.Length; i++) p = Math.Max(p, Math.Abs(s[i]));
            return p;
        }
    }
}
