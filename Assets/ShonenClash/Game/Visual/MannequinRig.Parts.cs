using System.Collections.Generic;
using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Pièces du mannequin : tronc (bassin, abdomen, buste + cou), tête (crâne, oreilles, nez), visage (expressions), bras, mains
    /// (poing / main ouverte), jambes, pieds, et tenues (ceintures, col, écharpe, cape, armure, veste, lames, gourde, manteau...).
    /// Toutes les mesures sont des fractions de la taille H (ou du rayon de tête R) : la silhouette suit <see cref="MannequinLook.Height"/>.
    /// </summary>
    public sealed partial class MannequinRig
    {
        static readonly Quaternion Id = Quaternion.identity;

        /// <summary>Bande (ceinture, col, bracelet) : anneau de hauteur <paramref name="height"/> et d'épaisseur <paramref name="thickness"/>.</summary>
        static void Band(MannequinMeshBuilder mb, Vector3 c, float rx, float rz, float height, float thickness, int slot, int lon = 16)
        {
            float m = thickness / Mathf.Max(1e-4f, rx + rz);
            mb.AddTorus(c, 1f, m, rx, rz, height / (2f * m), Id, slot, lon, 5);
        }

        // ------------------------------------------------------------------
        // Tronc
        // ------------------------------------------------------------------

        void BuildPelvis(MannequinMeshBuilder mb, MannequinLook look, Dims d)
        {
            float H = d.H, bw = d.Bw, bd = d.Bd;
            int pants = S(MannequinSlot.Pants);
            mb.AddEllipsoid(new Vector3(0f, 0.004f * H, 0f), new Vector3(0.098f * H * bw, 0.064f * H, 0.068f * H * bd), Id, pants, 12, 6);
            mb.AddEllipsoid(new Vector3(0f, -0.04f * H, 0.004f * H), new Vector3(0.05f * H * bw, 0.04f * H, 0.05f * H * bd), Id, pants, 10, 4);
            AddPelvisExtras(mb, look, d);
        }

        /// <summary>
        /// Tenue autour du bassin, sans le bassin lui-même : ceinture (liseré), ceinture nouée, trois lames, pans de manteau.
        /// Partagée par le mannequin et par les accessoires posés sur les modèles Mixamo (<see cref="CreateKit"/>).
        /// </summary>
        void AddPelvisExtras(MannequinMeshBuilder mb, MannequinLook look, Dims d)
        {
            float H = d.H, bw = d.Bw, bd = d.Bd;
            int acc = S(MannequinSlot.Accent), metal = S(MannequinSlot.Metal);
            float beltY = 0.03f * H, frontZ = 0.073f * H * bd;
            bool sash = look.Has(MannequinAccessory.Sash), blades = look.Has(MannequinAccessory.TripleBlades);
            if (look.Has(MannequinAccessory.Trim) && !sash && !blades)
            {
                Band(mb, new Vector3(0f, beltY, 0f), 0.096f * H * bw, 0.072f * H * bd, 0.026f * H, 0.008f * H, acc);
                mb.AddBox(new Vector3(0f, beltY, frontZ + 0.002f * H), new Vector3(0.032f * H, 0.026f * H, 0.01f * H), Id, metal);
            }
            if (sash)
            {
                Band(mb, new Vector3(0f, beltY, 0f), 0.098f * H * bw, 0.074f * H * bd, 0.036f * H, 0.01f * H, acc);
                var knot = new Vector3(0.022f * H * bw, beltY, frontZ + 0.006f * H);
                mb.AddEllipsoid(knot, new Vector3(0.024f * H, 0.02f * H, 0.014f * H), Id, acc, 8, 4);
                mb.AddStrand(knot, new Vector3(0.15f, -1f, 0.25f), new Vector3(0f, 0f, 0.08f), 0.15f * H, 0.036f * H, 0.008f * H,
                    Vector3.right, acc, 0.8f, 3);
                mb.AddStrand(knot, new Vector3(0.4f, -1f, 0.2f), new Vector3(0f, 0f, 0.08f), 0.12f * H, 0.032f * H, 0.008f * H,
                    Vector3.right, acc, 0.8f, 3);
            }
            if (blades) AddTripleBlades(mb, d);
            if (look.Has(MannequinAccessory.LongCoat))
            {
                int coat = S(MannequinSlot.Outfit);
                for (int s = -1; s <= 1; s += 2)
                {
                    // Pans du dos (évasés) puis pans des côtés ; rien devant, pour ne pas gêner les coups de pied.
                    mb.AddStrand(new Vector3(s * 0.042f * H * bw, beltY, -0.058f * H * bd), new Vector3(s * 0.12f, -1f, -0.22f),
                        new Vector3(0f, 0f, -0.08f), 0.31f * H, 0.078f * H * bw, 0.01f * H, Vector3.right, coat, 1.15f, 4);
                    mb.AddStrand(new Vector3(s * 0.09f * H * bw, beltY, -0.012f * H), new Vector3(s * 0.3f, -1f, -0.05f),
                        Vector3.zero, 0.27f * H, 0.066f * H, 0.01f * H, Vector3.forward, coat, 1.1f, 3);
                }
            }
        }

        void AddTripleBlades(MannequinMeshBuilder mb, Dims d)
        {
            float H = d.H, bw = d.Bw, bd = d.Bd;
            int metal = S(MannequinSlot.Metal), dark = S(MannequinSlot.Dark), acc = S(MannequinSlot.Accent);
            // Ceinture d'étoffe à la couleur d'accent + trois fourreaux inclinés vers l'arrière, côté gauche, poignées vers l'avant.
            Band(mb, new Vector3(0f, 0.03f * H, 0f), 0.1f * H * bw, 0.075f * H * bd, 0.04f * H, 0.01f * H, acc);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.012f * H + i * 0.02f * H;
                Vector3 c = new Vector3(-0.112f * H * bw - i * 0.006f * H, y, -0.03f * H);
                mb.AddBox(c, new Vector3(0.016f * H, 0.3f * H, 0.016f * H), Quaternion.Euler(78f + i * 3f, 0f, 0f), dark);
                mb.AddBox(c + new Vector3(0f, 0.012f * H, 0.15f * H), new Vector3(0.028f * H, 0.012f * H, 0.03f * H), Quaternion.Euler(70f, 0f, 0f), metal);
                mb.AddBox(c + new Vector3(0f, 0.004f * H, 0.118f * H), new Vector3(0.02f * H, 0.02f * H, 0.07f * H), Id, acc);
            }
        }

        void BuildAbdomen(MannequinMeshBuilder mb, MannequinLook look, Dims d)
        {
            float H = d.H, bw = d.Bw, bd = d.Bd;
            int outfit = S(MannequinSlot.Outfit), skin = S(MannequinSlot.Skin);
            // Taille marquée : un peu plus fine au-dessus de la ceinture, s'évase vers les côtes.
            var ys = new[] { -0.04f * H, -0.035f * H, -0.01f * H, 0.035f * H, 0.08f * H, 0.115f * H, 0.135f * H, 0.15f * H };
            var rs = new[] { 0f, 0.075f, 0.085f, 0.079f, 0.085f, 0.092f, 0.084f, 0f };
            mb.AddLathe(Vector3.zero, Id, outfit, ys, rs, H * bw, H * bd * 0.74f, 14);
            if (look.Has(MannequinAccessory.OpenVest))
                mb.AddEllipsoid(new Vector3(0f, 0.06f * H, 0.056f * H * bd), new Vector3(0.034f * H * bw, 0.066f * H, 0.014f * H), Id, skin, 10, 5);
        }

        void BuildChest(MannequinMeshBuilder mb, MannequinLook look, Dims d)
        {
            float H = d.H, bw = d.Bw, bd = d.Bd;
            int outfit = S(MannequinSlot.Outfit), skin = S(MannequinSlot.Skin);
            float top = MannequinProportions.TorsoLength * H;
            // Buste en V : large aux épaules, plus étroit vers la taille.
            var ys = new[] { 0.068f * H, 0.072f * H, 0.1f * H, 0.14f * H, 0.175f * H, 0.2f * H, 0.218f * H, 0.228f * H, 0.235f * H };
            var rs = new[] { 0f, 0.086f, 0.095f, 0.108f, 0.117f, 0.115f, 0.1f, 0.07f, 0f };
            mb.AddLathe(Vector3.zero, Id, outfit, ys, rs, H * bw, H * bd * 0.7f, 14);
            mb.AddEllipsoid(new Vector3(0f, top - 0.012f * H, -0.008f * H), new Vector3(0.088f * H * bw, 0.026f * H, 0.05f * H * bd), Id, outfit, 12, 5);
            for (int s = -1; s <= 1; s += 2)
                mb.AddEllipsoid(new Vector3(s * 0.045f * H * bw, 0.168f * H, 0.052f * H * bd), new Vector3(0.05f * H * bw, 0.038f * H, 0.03f * H), Id, outfit, 10, 5);
            // Cou fin (style anime), qui monte dans la tête.
            mb.AddCapsule(new Vector3(0f, top + 0.022f * H, 0.002f * H), 0.025f * H * Mathf.Lerp(1f, bw, 0.5f), 0.024f * H, 0.085f * H, Id, skin, 10, 2);
            AddChestExtras(mb, look, d);
        }

        void AddChestExtras(MannequinMeshBuilder mb, MannequinLook look, Dims d)
        {
            float H = d.H, bw = d.Bw, bd = d.Bd;
            int acc = S(MannequinSlot.Accent), acc2 = S(MannequinSlot.Accent2), dark = S(MannequinSlot.Dark), metal = S(MannequinSlot.Metal);
            int skin = S(MannequinSlot.Skin), outfit = S(MannequinSlot.Outfit);
            float top = MannequinProportions.TorsoLength * H;
            float chestFront = 0.081f * H * bd;

            if (look.Has(MannequinAccessory.Trim))
                Band(mb, new Vector3(0f, top - 0.006f * H, 0.002f * H), 0.06f * H * bw, 0.052f * H * bd, 0.022f * H, 0.008f * H, acc);

            if (look.Has(MannequinAccessory.OpenVest))
                mb.AddEllipsoid(new Vector3(0f, 0.14f * H, 0.068f * H * bd), new Vector3(0.042f * H * bw, 0.09f * H, 0.016f * H), Id, skin, 10, 5);

            if (look.Has(MannequinAccessory.Armor))
            {
                // Plastron : coque un peu plus large que le buste, ouverte au cou.
                var ys = new[] { 0.075f * H, 0.1f * H, 0.14f * H, 0.175f * H, 0.2f * H, 0.215f * H, 0.222f * H };
                var rs = new[] { 0.095f, 0.103f, 0.116f, 0.125f, 0.124f, 0.11f, 0.08f };
                mb.AddLathe(Vector3.zero, Id, acc, ys, rs, H * bw, H * bd * 0.72f, 14);
                Band(mb, new Vector3(0f, 0.078f * H, 0f), 0.096f * H * bw, 0.07f * H * bd, 0.014f * H, 0.006f * H, acc2);
            }

            if (look.Has(MannequinAccessory.Jacket))
            {
                // Empiècement d'épaules sombre, col montant, fermeture éclair.
                var ys = new[] { 0.165f * H, 0.19f * H, 0.212f * H, 0.226f * H };
                var rs = new[] { 0.117f, 0.12f, 0.106f, 0.076f };
                mb.AddLathe(Vector3.zero, Id, acc, ys, rs, H * bw * 1.03f, H * bd * 0.73f, 14);
                Band(mb, new Vector3(0f, top + 0.004f * H, 0.002f * H), 0.058f * H * bw, 0.05f * H * bd, 0.03f * H, 0.01f * H, outfit);
                mb.AddBox(new Vector3(0f, 0.15f * H, chestFront + 0.002f * H), new Vector3(0.008f * H, 0.15f * H, 0.006f * H), Id, metal);
            }

            if (look.Has(MannequinAccessory.Scarf))
            {
                // Tour de cou épais + nœud + deux pans flottant vers l'arrière.
                Band(mb, new Vector3(0f, top + 0.002f * H, 0.002f * H), 0.064f * H * bw, 0.058f * H * bd, 0.04f * H, 0.022f * H, acc);
                mb.AddEllipsoid(new Vector3(-0.032f * H * bw, top - 0.012f * H, 0.055f * H * bd), new Vector3(0.022f * H, 0.02f * H, 0.016f * H), Id, acc, 8, 4);
                mb.AddStrand(new Vector3(0.018f * H, top - 0.006f * H, -0.05f * H * bd), new Vector3(0.18f, -0.35f, -1f), new Vector3(0f, -0.85f, 0.15f),
                    0.32f * H, 0.056f * H, 0.012f * H, Vector3.right, acc, 0.75f, 4);
                mb.AddStrand(new Vector3(-0.018f * H, top - 0.01f * H, -0.05f * H * bd), new Vector3(-0.22f, -0.45f, -1f), new Vector3(0f, -0.8f, 0.2f),
                    0.26f * H, 0.05f * H, 0.012f * H, Vector3.right, acc, 0.75f, 4);
            }

            if (look.Has(MannequinAccessory.ShortCape))
            {
                mb.AddStrand(new Vector3(0f, top - 0.018f * H, -0.072f * H * bd), new Vector3(0f, -1f, -0.28f), new Vector3(0f, 0f, -0.1f),
                    0.38f * H, 0.24f * H * bw, 0.012f * H, Vector3.right, acc, 1.25f, 4);
                for (int s = -1; s <= 1; s += 2)
                    mb.AddEllipsoid(new Vector3(s * 0.07f * H * bw, top - 0.01f * H, 0.03f * H), new Vector3(0.018f * H, 0.018f * H, 0.012f * H), Id, metal, 8, 4);
            }

            if (look.Has(MannequinAccessory.BladeBack))
            {
                // Grande lame large en travers du dos, garde ronde, poignée tressée ; bandoulière sur le torse.
                var rot = Quaternion.Euler(0f, 0f, -32f);
                Vector3 c = new Vector3(0f, 0.12f * H, -0.1f * H * bd);
                mb.AddBox(c, new Vector3(0.055f * H, 0.44f * H, 0.012f * H), rot, metal);
                mb.AddBox(c + rot * new Vector3(0f, 0.27f * H, 0f), new Vector3(0.026f * H, 0.1f * H, 0.022f * H), rot, dark);
                mb.AddCylinder(c + rot * new Vector3(0f, 0.222f * H, 0f), 0.04f * H, 0.04f * H, 0.012f * H, rot, dark, 10);
                mb.AddBox(new Vector3(0f, 0.15f * H, chestFront + 0.004f * H), new Vector3(0.02f * H, 0.36f * H, 0.008f * H), Quaternion.Euler(0f, 0f, 32f), dark);
            }

            if (look.Has(MannequinAccessory.GourdBack))
            {
                int sand = S(MannequinSlot.Accent2);
                mb.AddEllipsoid(new Vector3(0f, 0.08f * H, -0.118f * H * bd), new Vector3(0.07f * H, 0.092f * H, 0.064f * H), Id, sand, 12, 6);
                mb.AddEllipsoid(new Vector3(0f, 0.195f * H, -0.108f * H * bd), new Vector3(0.042f * H, 0.048f * H, 0.04f * H), Id, sand, 10, 5);
                Band(mb, new Vector3(0f, 0.163f * H, -0.11f * H * bd), 0.036f * H, 0.034f * H, 0.014f * H, 0.006f * H, dark, 10);
                mb.AddBox(new Vector3(0f, 0.15f * H, chestFront + 0.004f * H), new Vector3(0.018f * H, 0.34f * H, 0.008f * H), Quaternion.Euler(0f, 0f, -34f), dark);
            }
        }

        // ------------------------------------------------------------------
        // Tête et visage
        // ------------------------------------------------------------------

        void BuildHead(MannequinMeshBuilder mb, MannequinLook look, Dims d)
        {
            float R = d.R, hw = d.Hw;
            int skin = S(MannequinSlot.Skin);
            Vector3 cr = MannequinFace.CraniumRadii, jr = MannequinFace.JawRadii;
            mb.AddEllipsoid(MannequinFace.CraniumCenter * R, new Vector3(cr.x * hw, cr.y, cr.z) * R, Id, skin, 16, 10);
            mb.AddEllipsoid(MannequinFace.JawCenter * R, new Vector3(jr.x * hw, jr.y, jr.z) * R, Id, skin, 14, 8);
            for (int s = -1; s <= 1; s += 2)
                mb.AddEllipsoid(new Vector3(s * 0.86f * R * hw, 0.86f * R, -0.06f * R), new Vector3(0.1f, 0.19f, 0.12f) * R,
                    Quaternion.Euler(0f, s * -15f, s * -8f), skin, 8, 4);
            float noseZ = MannequinFace.SurfaceZ(0f, 0.66f, hw);
            mb.AddEllipsoid(new Vector3(0f, 0.66f * R, (noseZ - 0.015f) * R), new Vector3(0.045f, 0.075f, 0.06f) * R, Quaternion.Euler(-18f, 0f, 0f), skin, 8, 4);

            BuildHair(mb, look, d);
            AddHeadAccessories(mb, look, d);
        }

        void BuildFace(Transform head, MannequinLook look, Dims d)
        {
            var slots = new MannequinFace.Slots
            {
                Sclera = S(MannequinSlot.Sclera), Iris = S(MannequinSlot.Eyes), Dark = S(MannequinSlot.Dark),
                Brow = S(MannequinSlot.Brow), Mouth = S(MannequinSlot.Mouth),
            };
            var fixedSlots = new[] { slots.Sclera, slots.Iris, slots.Dark, slots.Brow, slots.Mouth };
            _faceMeshes = new Mesh[MannequinFace.ExpressionCount];
            for (int e = 0; e < _faceMeshes.Length; e++)
            {
                var mb = new MannequinMeshBuilder(SlotCount);
                MannequinFace.Build(mb, look, d.R, d.Hw, (MannequinExpression)e, slots);
                _faceMeshes[e] = mb.ToMesh(name + "_Face_" + (MannequinExpression)e, fixedSlots);
                _meshes.Add(_faceMeshes[e]);
            }
            var go = new GameObject("Face");
            go.transform.SetParent(head, false);
            _face = AddRenderer(go, _faceMeshes[0], MaterialsFor(fixedSlots), false);
            _expression = MannequinExpression.Neutral;
        }

        void AddHeadAccessories(MannequinMeshBuilder mb, MannequinLook look, Dims d)
        {
            float R = d.R, hw = d.Hw;
            int acc = S(MannequinSlot.Accent), metal = S(MannequinSlot.Metal);
            Vector3 cc = MannequinFace.CraniumCenter, cr = MannequinFace.CraniumRadii;

            if (look.Has(MannequinAccessory.Headband))
            {
                // Bandeau au niveau du front : anneau qui enserre le crâne ET la calotte de cheveux (sinon caché sur les côtés et
                // derrière), plaque frontale, deux pans noués derrière.
                float y = 1.42f, f = Mathf.Sqrt(1f - Mathf.Pow((y - cc.y) / cr.y, 2f));
                float fh = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((y - HairCapCenter.y) / HairCapRadii.y, 2f)));
                float front = Mathf.Max(cc.z + cr.z * f, HairCapCenter.z + HairCapRadii.z * fh) + 0.05f;
                float back = Mathf.Min(cc.z - cr.z * f, HairCapCenter.z - HairCapRadii.z * fh) - 0.05f;
                float rx = (Mathf.Max(cr.x * f, HairCapRadii.x * fh) * hw + 0.05f) * R, rz = (front - back) * 0.5f * R;
                Vector3 c = new Vector3(0f, y * R, (front + back) * 0.5f * R);
                Band(mb, c, rx, rz, 0.2f * R, 0.05f * R, acc);
                mb.AddBox(new Vector3(0f, y * R, c.z + rz + 0.01f * R), new Vector3(0.62f * R, 0.3f * R, 0.06f * R), Id, metal);
                Vector3 knot = new Vector3(0f, y * R, c.z - rz);
                for (int s = -1; s <= 1; s += 2)
                    mb.AddStrand(knot + new Vector3(s * 0.06f * R, 0f, 0f), new Vector3(s * 0.35f, -0.35f, -1f), new Vector3(0f, -0.9f, 0f),
                        0.95f * R, 0.17f * R, 0.04f * R, Vector3.right, acc, 0.6f, 3);
            }

            if (look.Has(MannequinAccessory.StrawHat))
            {
                int straw = S(MannequinSlot.Accent2);
                var tilt = Quaternion.Euler(-8f, 0f, 0f);
                Vector3 c = new Vector3(0f, 1.6f * R, -0.08f * R);
                mb.AddCylinder(c + tilt * new Vector3(0f, -0.04f * R, 0f), 1.9f * R, 1.9f * R, 0.07f * R, tilt, straw, 18);
                mb.AddEllipsoid(c + tilt * new Vector3(0f, 0.05f * R, 0f), new Vector3(1.04f * R * hw, 0.66f * R, 1.1f * R), tilt, straw, 14, 6);
                Band(mb, c + tilt * new Vector3(0f, 0.1f * R, 0f), 1.02f * R * hw, 1.08f * R, 0.16f * R, 0.04f * R, acc);
            }

            if (look.Has(MannequinAccessory.HairClips))
            {
                int clip = S(MannequinSlot.Accent);
                for (int i = 0; i < 3; i++)
                    mb.AddCapsule(new Vector3(-0.8f * R * hw, (1.66f - i * 0.14f) * R, (0.05f - i * 0.08f) * R), 0.045f * R, 0.045f * R, 0.42f * R,
                        Quaternion.Euler(0f, 0f, 55f), clip, 6, 2);
            }

            bool crown = look.Has(MannequinAccessory.CrystalCrown);
            if (look.Has(MannequinAccessory.Crystal) || crown)
            {
                // Gemme frontale (petite pyramide qui pointe vers l'avant).
                float gz = MannequinFace.SurfaceZ(0f, 1.42f, hw);
                mb.AddCone(new Vector3(0f, 1.42f * R, (gz - 0.03f) * R), 0.11f * R, 0.13f * R, Quaternion.Euler(90f, 0f, 45f), acc, 4);
            }
            if (look.Has(MannequinAccessory.Crystal))
            {
                // Losange flottant au-dessus du crâne.
                var c = new Vector3(0f, 2.75f * R, -0.05f * R);
                mb.AddCone(c, 0.34f * R, 0.62f * R, Quaternion.Euler(0f, 45f, 0f), acc, 4);
                mb.AddCone(c, 0.34f * R, 0.48f * R, Quaternion.Euler(180f, 45f, 0f), acc, 4);
            }
            if (crown)
            {
                for (int i = 0; i < CrownDirs.Length; i++)
                {
                    Vector3 dir = CrownDirs[i].normalized;
                    Vector3 basePos = cc * R + Vector3.Scale(dir, new Vector3(cr.x * hw, cr.y, cr.z) * R) * 0.9f;
                    mb.AddCone(basePos, CrownSizes[i] * 0.22f * R, CrownSizes[i] * R, Quaternion.FromToRotation(Vector3.up, dir), acc, 4);
                }
            }
        }

        static readonly Vector3[] CrownDirs =
        {
            new Vector3(0f, 1f, -0.05f), new Vector3(0.45f, 0.9f, 0f), new Vector3(-0.45f, 0.9f, 0f),
            new Vector3(0.3f, 0.75f, -0.55f), new Vector3(-0.3f, 0.75f, -0.55f),
        };
        static readonly float[] CrownSizes = { 0.95f, 0.7f, 0.7f, 0.6f, 0.6f };

        // ------------------------------------------------------------------
        // Bras et mains
        // ------------------------------------------------------------------

        void BuildUpperArm(MannequinMeshBuilder mb, MannequinLook look, Dims d, bool right)
        {
            float H = d.H, th = d.Th, s = right ? 1f : -1f;
            int slot = S(look.Sleeves == SleeveStyle.None ? MannequinSlot.Skin : MannequinSlot.Outfit);
            // Épaule marquée (deltoïde) puis bras effilé vers le coude (biceps au tiers haut).
            mb.AddEllipsoid(new Vector3(s * 0.006f * H, -0.012f * H, 0f), new Vector3(0.047f * H * th, 0.052f * H, 0.047f * H * th), Id, slot, 10, 5);
            mb.AddLimb(new Vector3(0f, -0.02f * H, 0f), d.UaLen - 0.02f * H, 0.041f * H * th, 0.039f * H * th, 0.031f * H * th, 0.38f, Id, slot, 1f, 10);
            if (look.Sleeves == SleeveStyle.Short)
                Band(mb, new Vector3(0f, -0.8f * d.UaLen, 0f), 0.037f * H * th, 0.037f * H * th, 0.03f * H, 0.008f * H, slot, 10);
            if (look.Has(MannequinAccessory.Armor))
                mb.AddEllipsoid(new Vector3(s * 0.018f * H, 0.006f * H, 0f), new Vector3(0.06f * H * th, 0.03f * H, 0.062f * H * th),
                    Quaternion.Euler(0f, 0f, -s * 22f), S(MannequinSlot.Accent2), 10, 4);
            if (look.Has(MannequinAccessory.Jacket))
                mb.AddEllipsoid(new Vector3(s * 0.006f * H, -0.006f * H, 0f), new Vector3(0.05f * H * th, 0.042f * H, 0.05f * H * th), Id, S(MannequinSlot.Accent), 10, 4);
            if (!right && look.Has(MannequinAccessory.Armband))
            {
                int dark = S(MannequinSlot.Dark);
                float y = -0.45f * d.UaLen;
                Band(mb, new Vector3(0f, y, 0f), 0.042f * H * th, 0.042f * H * th, 0.024f * H, 0.008f * H, dark, 10);
                for (int k = 0; k < 2; k++)
                    mb.AddStrand(new Vector3(s * 0.04f * H * th, y, 0.006f * H * (k * 2 - 1)), new Vector3(s * 0.7f, -1f, 0.25f * (k * 2 - 1)),
                        Vector3.zero, 0.05f * H, 0.018f * H, 0.005f * H, Vector3.forward, dark, 0.6f, 2);
            }
        }

        void BuildForearm(MannequinMeshBuilder mb, MannequinLook look, Dims d, bool right)
        {
            float H = d.H, th = d.Th;
            int slot = S(look.Sleeves == SleeveStyle.Long ? MannequinSlot.Outfit : MannequinSlot.Skin);
            int acc = S(MannequinSlot.Accent);
            // Sphère de coude (pas de trou quand le bras plie) puis avant-bras galbé près du coude, fin au poignet.
            mb.AddEllipsoid(Vector3.zero, new Vector3(0.035f, 0.035f, 0.035f) * (H * th), Id, slot, 10, 5);
            mb.AddLimb(Vector3.zero, d.FaLen * 0.96f, 0.035f * H * th, 0.036f * H * th, 0.025f * H * th, 0.25f, Id, slot, 0.9f, 10);
            if (look.Sleeves == SleeveStyle.Long)
                Band(mb, new Vector3(0f, -0.86f * d.FaLen, 0f), 0.031f * H * th, 0.029f * H * th, 0.03f * H, 0.01f * H, slot, 10);
            if (look.Has(MannequinAccessory.Wristbands))
                Band(mb, new Vector3(0f, -0.8f * d.FaLen, 0f), 0.03f * H * th, 0.028f * H * th, 0.055f * H, 0.012f * H, acc, 10);
            if (look.Has(MannequinAccessory.Gloves))
                Band(mb, new Vector3(0f, -0.93f * d.FaLen, 0f), 0.031f * H * th, 0.029f * H * th, 0.036f * H, 0.012f * H, acc, 10);
        }

        void BuildHands(Transform wrist, MannequinLook look, Dims d, bool right, string meshName)
        {
            int handSlot = S(look.Has(MannequinAccessory.Gloves) ? MannequinSlot.Accent : MannequinSlot.Skin);
            bool blade = right && look.Has(MannequinAccessory.BladeHand);
            var slots = new List<int>(4) { handSlot };
            if (blade)
            {
                AddUnique(slots, S(MannequinSlot.Metal));
                AddUnique(slots, S(MannequinSlot.Dark));
                AddUnique(slots, S(MannequinSlot.Accent));
            }
            int h = right ? 1 : 0;
            var mb = new MannequinMeshBuilder(SlotCount);
            AddFist(mb, d, right, handSlot);
            if (blade) AddHandBlade(mb, d.H);
            _handMeshes[h, 0] = mb.ToMesh(name + "_" + meshName + "_Fist", slots);
            _meshes.Add(_handMeshes[h, 0]);
            if (blade) _handMeshes[h, 1] = _handMeshes[h, 0];
            else
            {
                mb = new MannequinMeshBuilder(SlotCount);
                AddOpenHand(mb, d, right, handSlot);
                _handMeshes[h, 1] = mb.ToMesh(name + "_" + meshName + "_Open", slots);
                _meshes.Add(_handMeshes[h, 1]);
            }
            _handFilters[h] = AddRenderer(wrist.gameObject, _handMeshes[h, 0], MaterialsFor(slots), true);
            _handShapes[h] = MannequinHand.Fist;
        }

        static void AddUnique(List<int> list, int v)
        {
            if (!list.Contains(v)) list.Add(v);
        }

        /// <summary>Poing fermé en trois volumes : dos de la main, rouleau des doigts repliés (côté paume, -Z), pouce posé en travers.</summary>
        static void AddFist(MannequinMeshBuilder mb, Dims d, bool right, int slot)
        {
            float H = d.H, w = d.Th, thumbSide = right ? -1f : 1f;
            mb.AddEllipsoid(new Vector3(0f, -0.028f * H, 0.002f * H), new Vector3(0.03f * H * w, 0.026f * H, 0.018f * H * w), Id, slot, 10, 5);
            mb.AddCapsule(new Vector3(0f, -0.05f * H, -0.004f * H), 0.016f * H * w, 0.017f * H * w, 0.062f * H * w, Quaternion.Euler(0f, 0f, 90f), slot, 8, 2);
            mb.AddCapsule(new Vector3(thumbSide * 0.012f * H * w, -0.038f * H, -0.02f * H * w), 0.0095f * H * w, 0.0095f * H * w, 0.036f * H,
                Quaternion.Euler(0f, 0f, thumbSide * 70f), slot, 8, 2);
        }

        /// <summary>Main ouverte : paume, doigts serrés légèrement courbés, pouce écarté.</summary>
        static void AddOpenHand(MannequinMeshBuilder mb, Dims d, bool right, int slot)
        {
            float H = d.H, w = d.Th, thumbSide = right ? -1f : 1f;
            mb.AddEllipsoid(new Vector3(0f, -0.03f * H, 0f), new Vector3(0.03f * H * w, 0.03f * H, 0.013f * H * w), Id, slot, 10, 5);
            mb.AddEllipsoid(new Vector3(0f, -0.068f * H, -0.004f * H), new Vector3(0.027f * H * w, 0.03f * H, 0.009f * H * w), Quaternion.Euler(12f, 0f, 0f), slot, 10, 4);
            mb.AddCapsule(new Vector3(thumbSide * 0.03f * H * w, -0.028f * H, -0.01f * H), 0.0095f * H * w, 0.0095f * H * w, 0.042f * H,
                Quaternion.Euler(15f, 0f, thumbSide * 50f), slot, 8, 2);
        }

        void AddHandBlade(MannequinMeshBuilder mb, float H)
        {
            var handCenter = new Vector3(0f, -MannequinProportions.HandCenter * H, 0f);
            Vector3 d = new Vector3(0f, -0.9f, 0.45f).normalized;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, d);
            int metal = S(MannequinSlot.Metal), dark = S(MannequinSlot.Dark), acc = S(MannequinSlot.Accent);
            mb.AddBox(handCenter + d * (0.33f * H), new Vector3(0.026f * H, 0.56f * H, 0.008f * H), rot, metal);
            mb.AddBox(handCenter + d * (0.045f * H), new Vector3(0.07f * H, 0.012f * H, 0.024f * H), rot, acc);
            mb.AddBox(handCenter - d * (0.005f * H), new Vector3(0.022f * H, 0.1f * H, 0.022f * H), rot, dark);
        }

        // ------------------------------------------------------------------
        // Jambes et pieds
        // ------------------------------------------------------------------

        void BuildThigh(MannequinMeshBuilder mb, MannequinLook look, Dims d, bool right)
        {
            float H = d.H, th = d.Th;
            int pants = S(MannequinSlot.Pants);
            if (look.Has(MannequinAccessory.WidePants))
                mb.AddLimb(new Vector3(0f, 0.012f * H, 0f), d.ThLen * 0.98f, 0.072f * H * th, 0.076f * H * th, 0.075f * H * th, 0.6f, Id, pants, 0.95f, 10);
            else
                mb.AddLimb(new Vector3(0f, 0.012f * H, 0f), d.ThLen * 0.98f, 0.066f * H * th, 0.06f * H * th, 0.044f * H * th, 0.3f, Id, pants, 0.95f, 10);
            if (look.Has(MannequinAccessory.Shorts))
                Band(mb, new Vector3(0f, -0.86f * d.ThLen, 0f), 0.05f * H * th, 0.048f * H * th, 0.028f * H, 0.012f * H, pants, 12);
        }

        void BuildShin(MannequinMeshBuilder mb, MannequinLook look, Dims d, bool right)
        {
            float H = d.H, th = d.Th;
            int slot = S(look.Has(MannequinAccessory.Shorts) ? MannequinSlot.Skin : MannequinSlot.Pants);
            int shoes = S(MannequinSlot.Shoes), skin = S(MannequinSlot.Skin);
            if (look.Has(MannequinAccessory.WidePants))
            {
                // Hakama : jambe large qui s'évase jusqu'à la cheville, cheville nue dessous.
                mb.AddLimb(new Vector3(0f, 0.012f * H, 0f), d.ShLen * 0.88f, 0.075f * H * th, 0.08f * H * th, 0.088f * H * th, 0.6f, Id, slot, 0.95f, 12);
                mb.AddCapsule(new Vector3(0f, -0.9f * d.ShLen, 0f), 0.026f * H * th, 0.026f * H * th, 0.09f * H, Id, skin, 8, 2);
                return;
            }
            // Sphère de genou + tibia (mollet au tiers haut).
            mb.AddEllipsoid(new Vector3(0f, 0f, 0.004f * H), new Vector3(0.046f, 0.046f, 0.046f) * (H * th), Id, slot, 10, 5);
            mb.AddLimb(Vector3.zero, d.ShLen * 0.97f, 0.045f * H * th, 0.048f * H * th, 0.03f * H * th, 0.3f, Id, slot, 0.95f, 10);
            if (look.Has(MannequinAccessory.Boots))
            {
                mb.AddLimb(new Vector3(0f, -0.5f * d.ShLen, 0f), 0.5f * d.ShLen, 0.048f * H * th, 0.046f * H * th, 0.04f * H * th, 0.4f, Id, shoes, 0.95f, 10);
                Band(mb, new Vector3(0f, -0.5f * d.ShLen, 0f), 0.05f * H * th, 0.048f * H * th, 0.024f * H, 0.012f * H, shoes, 12);
            }
        }

        void BuildFoot(MannequinMeshBuilder mb, MannequinLook look, Dims d, bool right)
        {
            float H = d.H, th = d.Th;
            int shoes = S(MannequinSlot.Shoes), dark = S(MannequinSlot.Dark), skin = S(MannequinSlot.Skin);
            if (look.Has(MannequinAccessory.Sandals))
            {
                // Semelle + pied nu + lanières (orteils visibles).
                mb.AddBox(new Vector3(0f, -0.03f * H, 0.028f * H), new Vector3(0.062f * H * th, 0.012f * H, 0.15f * H), Id, shoes);
                mb.AddEllipsoid(new Vector3(0f, -0.013f * H, 0.03f * H), new Vector3(0.031f * H * th, 0.02f * H, 0.068f * H), Id, skin, 10, 5);
                mb.AddBox(new Vector3(0f, -0.006f * H, 0.052f * H), new Vector3(0.066f * H * th, 0.008f * H, 0.014f * H), Quaternion.Euler(-20f, 0f, 0f), shoes);
                mb.AddBox(new Vector3(0f, 0.001f * H, 0.014f * H), new Vector3(0.066f * H * th, 0.008f * H, 0.012f * H), Quaternion.Euler(-35f, 0f, 0f), shoes);
                Band(mb, new Vector3(0f, 0.006f * H, -0.004f * H), 0.03f * H * th, 0.03f * H * th, 0.01f * H, 0.006f * H, shoes, 10);
                return;
            }
            // Chaussure orientée : tige, bout arrondi, semelle sombre ; botte = tige montante.
            mb.AddEllipsoid(new Vector3(0f, -0.012f * H, 0.03f * H), new Vector3(0.035f * H * th, 0.026f * H, 0.074f * H), Id, shoes, 10, 5);
            mb.AddEllipsoid(new Vector3(0f, -0.018f * H, 0.075f * H), new Vector3(0.034f * H * th, 0.02f * H, 0.036f * H), Id, shoes, 10, 4);
            mb.AddBox(new Vector3(0f, -0.031f * H, 0.028f * H), new Vector3(0.068f * H * th, 0.009f * H, 0.155f * H), Id, dark);
            if (look.Has(MannequinAccessory.Boots))
                mb.AddLimb(new Vector3(0f, 0.05f * H, 0f), 0.06f * H, 0.04f * H * th, 0.041f * H * th, 0.037f * H * th, 0.5f, Id, shoes, 1f, 10);
        }
    }
}
