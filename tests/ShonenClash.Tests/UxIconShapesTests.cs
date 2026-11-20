using System;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Pictogrammes des boutons de combat dessinés par code (Core/Ux/IconShapes).</summary>
    public class UxIconShapesTests
    {
        const int Size = 64;

        static float Fill(byte[] mask)
        {
            long sum = 0;
            for (int i = 0; i < mask.Length; i++) sum += mask[i];
            return sum / (255f * mask.Length);
        }

        [Test]
        public void EveryIcon_IsVisible_ButLeavesRoomAroundIt()
        {
            foreach (ActionIcon icon in Enum.GetValues(typeof(ActionIcon)))
            {
                byte[] mask = IconShapes.Rasterize(icon, Size);
                Assert.That(mask.Length, Is.EqualTo(Size * Size));
                Assert.That(Fill(mask), Is.InRange(0.08f, 0.60f), icon + " : trop vide ou trop plein pour se lire");
            }
        }

        [Test]
        public void EveryIcon_HasATransparentBorder_SoItNeverBleedsIntoItsNeighbourInTheAtlas()
        {
            foreach (ActionIcon icon in Enum.GetValues(typeof(ActionIcon)))
            {
                byte[] mask = IconShapes.Rasterize(icon, Size);
                for (int i = 0; i < Size; i++)
                {
                    Assert.That(mask[i], Is.EqualTo(0), icon + " bas");
                    Assert.That(mask[(Size - 1) * Size + i], Is.EqualTo(0), icon + " haut");
                    Assert.That(mask[i * Size], Is.EqualTo(0), icon + " gauche");
                    Assert.That(mask[i * Size + Size - 1], Is.EqualTo(0), icon + " droite");
                }
            }
        }

        [Test]
        public void EveryIcon_IsRoughlyCentred()
        {
            foreach (ActionIcon icon in Enum.GetValues(typeof(ActionIcon)))
            {
                byte[] mask = IconShapes.Rasterize(icon, Size);
                double sx = 0, sy = 0, total = 0;
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int a = mask[y * Size + x];
                        sx += a * (x + 0.5); sy += a * (y + 0.5); total += a;
                    }
                Assert.That(sx / total, Is.EqualTo(Size * 0.5).Within(Size * 0.16), icon + " : décalé horizontalement");
                Assert.That(sy / total, Is.EqualTo(Size * 0.5).Within(Size * 0.16), icon + " : décalé verticalement");
            }
        }

        [Test]
        public void Icons_AreAllDifferentFromEachOther()
        {
            Array icons = Enum.GetValues(typeof(ActionIcon));
            var masks = new byte[icons.Length][];
            for (int i = 0; i < icons.Length; i++) masks[i] = IconShapes.Rasterize((ActionIcon)icons.GetValue(i), Size);
            for (int a = 0; a < icons.Length; a++)
                for (int b = a + 1; b < icons.Length; b++)
                {
                    int diff = 0;
                    for (int i = 0; i < masks[a].Length; i++) if (Math.Abs(masks[a][i] - masks[b][i]) > 96) diff++;
                    Assert.That(diff, Is.GreaterThan(Size * Size / 20), icons.GetValue(a) + " ressemble trop à " + icons.GetValue(b));
                }
        }

        [Test]
        public void Rasterize_IsDeterministic_AndScales()
        {
            Assert.That(IconShapes.Rasterize(ActionIcon.Fist, Size), Is.EqualTo(IconShapes.Rasterize(ActionIcon.Fist, Size)));
            Assert.That(Fill(IconShapes.Rasterize(ActionIcon.Shield, 128)), Is.EqualTo(Fill(IconShapes.Rasterize(ActionIcon.Shield, 64))).Within(0.03f));
            Assert.Throws<ArgumentOutOfRangeException>(() => IconShapes.Rasterize(ActionIcon.Star, 4));
        }

        [Test]
        public void Shapes_HaveTheExpectedLandmarks()
        {
            // Étoile : pleine au centre et sur ses axes, creuse sur les diagonales.
            Assert.That(IconShapes.Coverage(ActionIcon.Star, 0f, 0f), Is.EqualTo(1f));
            Assert.That(IconShapes.Coverage(ActionIcon.Star, 0.9f, 0f), Is.EqualTo(1f));
            Assert.That(IconShapes.Coverage(ActionIcon.Star, 0.5f, 0.5f), Is.EqualTo(0f));
            // Bouclier : contour plein, intérieur plus léger, rien au-dessus ni sous la pointe.
            Assert.That(IconShapes.Coverage(ActionIcon.Shield, 0.65f, 0.5f), Is.EqualTo(1f));
            Assert.That(IconShapes.Coverage(ActionIcon.Shield, 0.35f, 0.3f), Is.InRange(0.2f, 0.6f));
            Assert.That(IconShapes.Coverage(ActionIcon.Shield, 0f, 0.95f), Is.EqualTo(0f));
            Assert.That(IconShapes.Coverage(ActionIcon.Shield, 0.6f, -0.8f), Is.EqualTo(0f));
            // Zone : noyau plein, vide entre le noyau et la première onde.
            Assert.That(IconShapes.Coverage(ActionIcon.Zone, 0f, 0f), Is.EqualTo(1f));
            Assert.That(IconShapes.Coverage(ActionIcon.Zone, 0.35f, 0f), Is.EqualTo(0f));
            Assert.That(IconShapes.Coverage(ActionIcon.Zone, 0.53f, 0f), Is.EqualTo(1f));
            // Projectile : la boule est à droite, la traînée à gauche.
            Assert.That(IconShapes.Coverage(ActionIcon.Projectile, 0.4f, 0f), Is.EqualTo(1f));
            Assert.That(IconShapes.Coverage(ActionIcon.Projectile, -0.5f, 0f), Is.EqualTo(1f));
            Assert.That(IconShapes.Coverage(ActionIcon.Projectile, -0.5f, 0.6f), Is.EqualTo(0f));
            // Hors du cadre : toujours vide.
            Assert.That(IconShapes.Coverage(ActionIcon.Fist, 1.2f, 0f), Is.EqualTo(0f));
        }

        [Test]
        public void EveryTechniqueKind_HasItsOwnIcon()
        {
            Assert.That(IconShapes.ForTechnique(TechniqueKind.Projectile), Is.EqualTo(ActionIcon.Projectile));
            Assert.That(IconShapes.ForTechnique(TechniqueKind.Zone), Is.EqualTo(ActionIcon.Zone));
            Assert.That(IconShapes.ForTechnique(TechniqueKind.Rush), Is.EqualTo(ActionIcon.Rush));
        }
    }
}
