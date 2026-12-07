using NUnit.Framework;
using ShonenClash.Game.Theme;

namespace ShonenClash.Tests.Theme
{
    /// <summary>Encrage du portrait du héros : fond retiré, contour d'encre, deux couleurs seulement en sortie.</summary>
    public class MangaInkerTests
    {
        static readonly Rgb Key = new Rgb(0, 255, 0);

        /// <summary>Image d'essai : fond vert, disque central dont la moitié gauche est sombre et la droite claire.</summary>
        static byte[] Disc(int w, int h, out bool[] inside)
        {
            var px = new byte[w * h * 4];
            inside = new bool[w * h];
            float cx = w / 2f, cy = h / 2f, r = w * 0.3f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    bool inDisc = (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r;
                    inside[i] = inDisc;
                    byte v = (byte)(x < cx ? 30 : 235);
                    px[i * 4] = inDisc ? v : (byte)0;
                    px[i * 4 + 1] = inDisc ? v : (byte)255;
                    px[i * 4 + 2] = inDisc ? v : (byte)0;
                    px[i * 4 + 3] = 255;
                }
            return px;
        }

        [Test]
        public void Background_becomes_transparent_and_silhouette_opaque()
        {
            const int w = 80, h = 80;
            byte[] outPx = MangaInker.Ink(Disc(w, h, out bool[] inside), w, h, Key);
            Assert.AreEqual(0, outPx[(0 * w + 0) * 4 + 3], "coin de fond");
            Assert.AreEqual(255, outPx[(40 * w + 40) * 4 + 3], "centre du disque");
            for (int i = 0; i < w * h; i++)
                if (inside[i]) Assert.AreEqual(255, outPx[i * 4 + 3]);
        }

        [Test]
        public void Output_uses_only_ink_and_paper()
        {
            const int w = 64, h = 64;
            byte[] outPx = MangaInker.Ink(Disc(w, h, out _), w, h, Key);
            for (int i = 0; i < w * h; i++)
            {
                if (outPx[i * 4 + 3] == 0) continue;
                var c = new Rgb(outPx[i * 4], outPx[i * 4 + 1], outPx[i * 4 + 2]);
                Assert.That(c.Equals(MangaPalette.Ink) || c.Equals(MangaPalette.Paper), c.Hex);
            }
        }

        [Test]
        public void Silhouette_gets_an_ink_outline_outside_its_edge()
        {
            const int w = 80, h = 80;
            byte[] outPx = MangaInker.Ink(Disc(w, h, out bool[] inside), w, h, Key);
            // Premier pixel de fond à gauche du disque sur la ligne du centre : encré et opaque.
            int y = 40, x = 0;
            while (!inside[y * w + x + 1]) x++;
            int i = y * w + x;
            Assert.AreEqual(255, outPx[i * 4 + 3]);
            Assert.AreEqual(MangaPalette.Ink.R, outPx[i * 4]);
        }

        [Test]
        public void Shadows_are_inked_and_lights_stay_paper()
        {
            const int w = 120, h = 120;
            byte[] outPx = MangaInker.Ink(Disc(w, h, out _), w, h, Key);
            int dark = (60 * w + 45) * 4, light = (60 * w + 75) * 4;
            Assert.AreEqual(MangaPalette.Ink.R, outPx[dark], "moitié sombre");
            Assert.AreEqual(MangaPalette.Paper.R, outPx[light], "moitié claire");
        }

        [Test]
        public void Halftone_dots_cover_more_when_bigger()
        {
            int small = 0, big = 0;
            for (int y = 0; y < 70; y++)
                for (int x = 0; x < 70; x++)
                {
                    if (MangaInker.Dot(x, y, 0.22f)) small++;
                    if (MangaInker.Dot(x, y, 0.40f)) big++;
                }
            Assert.That(small, Is.GreaterThan(0));
            Assert.That(big, Is.GreaterThan(small * 2));
        }

        [Test]
        public void Rejects_inconsistent_sizes()
        {
            Assert.Throws<System.ArgumentException>(() => MangaInker.Ink(new byte[10], 4, 4, Key));
            Assert.Throws<System.ArgumentNullException>(() => MangaInker.Ink(null, 4, 4, Key));
        }

        [Test]
        public void Opaque_bounds_frame_the_silhouette()
        {
            const int w = 10, h = 8;
            var px = new byte[w * h * 4];
            px[(2 * w + 3) * 4 + 3] = 255;
            px[(6 * w + 7) * 4 + 3] = 255;
            Assert.IsTrue(MangaInker.OpaqueBounds(px, w, h, out int x0, out int y0, out int x1, out int y1));
            Assert.AreEqual(new[] { 3, 2, 7, 6 }, new[] { x0, y0, x1, y1 });
            Assert.IsFalse(MangaInker.OpaqueBounds(new byte[w * h * 4], w, h, out _, out _, out _, out _));
        }
    }
}
