using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Coiffures : une calotte (crâne chevelu, front dégagé) + des mèches effilées et courbées (<see cref="MannequinMeshBuilder.AddStrand"/>).
    /// Chaque mèche est décrite par 13 nombres, en rayons de tête R :
    /// direction de la racine sur la calotte (3), direction de pousse (3), courbure (3, en longueurs de mèche), longueur, largeur,
    /// épaisseur, largeur au bout (0 = pointe). Les pointes s'allongent avec <see cref="MannequinLook.HairScale"/>, les mèches de front à peine.
    /// </summary>
    public sealed partial class MannequinRig
    {
        static readonly Vector3 HairCapCenter = new Vector3(0f, 1.13f, -0.1f);
        static readonly Vector3 HairCapRadii = new Vector3(0.95f, 0.97f, 1.0f);

        void BuildHair(MannequinMeshBuilder mb, MannequinLook look, Dims d)
        {
            if (look.Hair == HairStyle.None) return;
            float R = d.R, hw = d.Hw, hs = look.HairScale;
            int hair = S(MannequinSlot.Hair);
            float[] spikes, bangs;
            float capScale = 1f;
            switch (look.Hair)
            {
                case HairStyle.Wild: spikes = WildSpikes; bangs = WildBangs; break;
                case HairStyle.Flame: spikes = FlameSpikes; bangs = FlameBangs; break;
                case HairStyle.Swept: spikes = SweptSpikes; bangs = SweptBangs; break;
                case HairStyle.Shaggy: spikes = ShaggySpikes; bangs = ShaggyBangs; break;
                case HairStyle.Messy: spikes = MessySpikes; bangs = MessyBangs; break;
                case HairStyle.Long: spikes = LongStrands; bangs = LongBangs; break;
                case HairStyle.Crop: spikes = CropTufts; bangs = null; capScale = 0.97f; break;
                case HairStyle.Block: spikes = BlockTufts; bangs = BlockBangs; capScale = 0.99f; break;
                default: spikes = SpikySpikes; bangs = SpikyBangs; break;
            }
            Vector3 capC = HairCapCenter * R;
            Vector3 capR = new Vector3(HairCapRadii.x * hw, HairCapRadii.y, HairCapRadii.z) * (R * capScale);
            mb.AddEllipsoid(capC, capR, Id, hair, 16, 8);

            // Sous un chapeau, les mèches du dessus traverseraient la calotte du chapeau : on ne garde que le pourtour.
            bool hat = look.Has(MannequinAccessory.StrawHat);
            AddLocks(mb, spikes, capC, capR, R, hs, hair, hat);
            if (bangs != null) AddLocks(mb, bangs, capC, capR, R, Mathf.Lerp(1f, hs, 0.25f), hair, false);
        }

        static void AddLocks(MannequinMeshBuilder mb, float[] data, Vector3 capC, Vector3 capR, float R, float lenScale, int slot, bool skipTop)
        {
            for (int o = 0; o + 12 < data.Length; o += 13)
            {
                Vector3 rd = new Vector3(data[o], data[o + 1], data[o + 2]).normalized;
                if (skipTop && rd.y > 0.62f) continue;
                Vector3 root = capC + Vector3.Scale(rd, capR) * 0.86f;
                Vector3 grow = new Vector3(data[o + 3], data[o + 4], data[o + 5]);
                Vector3 bend = new Vector3(data[o + 6], data[o + 7], data[o + 8]);
                float len = data[o + 9] * R * lenScale, w = data[o + 10] * R, dep = data[o + 11] * R, tip = data[o + 12];
                // Largeur tangente au crâne, épaisseur dans l'axe radial : pointes plates bien lisibles de profil comme de face.
                Vector3 side = Vector3.Cross(rd, grow.normalized);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                mb.AddStrand(root, grow, bend, len, w, dep, side, slot, tip, 4);
            }
        }

        // ---------------- Grandes pointes rayonnantes + trois mèches de front --------------
        static readonly float[] WildSpikes =
        {
            0f, 1f, 0.25f,      0.05f, 1f, 0.35f,     0f, 0f, -0.2f,    1.0f, 0.44f, 0.24f, 0f,
            -0.55f, 0.85f, 0.1f, -0.75f, 0.85f, 0.05f, 0f, -0.15f, 0f,   1.05f, 0.44f, 0.24f, 0f,
            0.55f, 0.85f, 0.1f,  0.75f, 0.85f, 0.05f,  0f, -0.15f, 0f,   1.05f, 0.44f, 0.24f, 0f,
            -0.9f, 0.4f, -0.1f,  -1f, 0.3f, -0.15f,    0f, -0.2f, 0f,    0.85f, 0.4f, 0.22f, 0f,
            0.9f, 0.4f, -0.1f,   1f, 0.3f, -0.15f,     0f, -0.2f, 0f,    0.85f, 0.4f, 0.22f, 0f,
            0f, 0.75f, -0.65f,   0f, 0.6f, -0.9f,      0f, 0f, 0f,       0.95f, 0.44f, 0.24f, 0f,
            -0.5f, 0.5f, -0.75f, -0.6f, 0.3f, -0.9f,   0f, -0.2f, 0f,    0.85f, 0.4f, 0.22f, 0f,
            0.5f, 0.5f, -0.75f,  0.6f, 0.3f, -0.9f,    0f, -0.2f, 0f,    0.85f, 0.4f, 0.22f, 0f,
            0f, 0.2f, -1f,       0f, -0.15f, -1f,      0f, -0.3f, 0f,    0.7f, 0.38f, 0.2f, 0f,
        };
        static readonly float[] WildBangs =
        {
            0f, 0.72f, 0.7f,     0.02f, 0.25f, 1f,     0f, -1.2f, -0.2f,  0.62f, 0.3f, 0.16f, 0f,
            -0.33f, 0.68f, 0.65f, -0.2f, 0.2f, 1f,     -0.15f, -1.1f, -0.2f, 0.58f, 0.28f, 0.16f, 0f,
            0.33f, 0.68f, 0.65f,  0.2f, 0.2f, 1f,      0.15f, -1.1f, -0.2f,  0.55f, 0.28f, 0.16f, 0f,
        };

        // ---------------- Flamme dressée, front dégagé (pointe frontale en V) ----------------
        static readonly float[] FlameSpikes =
        {
            0f, 1f, 0.2f,        0f, 1f, 0.12f,        0f, 0f, -0.1f,    1.5f, 0.46f, 0.26f, 0f,
            -0.3f, 0.95f, 0.05f, -0.2f, 1f, 0f,        0f, 0f, 0f,       1.35f, 0.42f, 0.24f, 0f,
            0.3f, 0.95f, 0.05f,  0.2f, 1f, 0f,         0f, 0f, 0f,       1.35f, 0.42f, 0.24f, 0f,
            -0.55f, 0.8f, -0.1f, -0.38f, 1f, -0.1f,    0f, 0f, 0f,       1.1f, 0.4f, 0.24f, 0f,
            0.55f, 0.8f, -0.1f,  0.38f, 1f, -0.1f,     0f, 0f, 0f,       1.1f, 0.4f, 0.24f, 0f,
            0f, 0.85f, -0.5f,    0f, 1f, -0.3f,        0f, 0f, 0f,       1.3f, 0.44f, 0.26f, 0f,
            -0.35f, 0.7f, -0.6f, -0.22f, 1f, -0.35f,   0f, 0f, 0f,       1.05f, 0.4f, 0.24f, 0f,
            0.35f, 0.7f, -0.6f,  0.22f, 1f, -0.35f,    0f, 0f, 0f,       1.05f, 0.4f, 0.24f, 0f,
            -0.85f, 0.45f, -0.2f, -0.6f, 0.9f, -0.2f,  0f, 0f, 0f,       0.75f, 0.36f, 0.22f, 0f,
            0.85f, 0.45f, -0.2f,  0.6f, 0.9f, -0.2f,   0f, 0f, 0f,       0.75f, 0.36f, 0.22f, 0f,
        };
        static readonly float[] FlameBangs =
        {
            0f, 0.66f, 0.75f,    0f, -0.55f, 0.6f,     0f, 0f, 0f,       0.3f, 0.32f, 0.12f, 0f,
        };

        // ---------------- Pointes rabattues vers l'arrière + frange asymétrique ----------------
        static readonly float[] SweptSpikes =
        {
            0f, 1f, 0.3f,        0f, 0.7f, -0.7f,      0f, 0.1f, -0.2f,  1.05f, 0.44f, 0.24f, 0f,
            -0.45f, 0.9f, 0.15f, -0.38f, 0.55f, -0.75f, 0f, 0f, -0.1f,   1.0f, 0.42f, 0.24f, 0f,
            0.45f, 0.9f, 0.15f,  0.38f, 0.55f, -0.75f,  0f, 0f, -0.1f,   1.0f, 0.42f, 0.24f, 0f,
            0f, 0.8f, -0.5f,     0f, 0.35f, -1f,       0f, 0f, 0f,       1.0f, 0.44f, 0.24f, 0f,
            -0.75f, 0.6f, -0.3f, -0.6f, 0.2f, -0.85f,  0f, -0.1f, 0f,    0.9f, 0.4f, 0.22f, 0f,
            0.75f, 0.6f, -0.3f,  0.6f, 0.2f, -0.85f,   0f, -0.1f, 0f,    0.9f, 0.4f, 0.22f, 0f,
            -0.35f, 0.4f, -0.85f, -0.3f, -0.1f, -1f,   0f, -0.2f, 0f,    0.8f, 0.38f, 0.22f, 0f,
            0.35f, 0.4f, -0.85f,  0.3f, -0.1f, -1f,    0f, -0.2f, 0f,    0.8f, 0.38f, 0.22f, 0f,
            -0.95f, 0.25f, -0.05f, -0.45f, -0.7f, 0.3f, 0f, -0.2f, 0f,   0.55f, 0.26f, 0.16f, 0f,
            0.95f, 0.25f, -0.05f,  0.45f, -0.7f, 0.3f,  0f, -0.2f, 0f,   0.55f, 0.26f, 0.16f, 0f,
        };
        static readonly float[] SweptBangs =
        {
            0.15f, 0.75f, 0.65f, 0.3f, 0.2f, 1f,       0.2f, -1.25f, -0.2f, 0.78f, 0.32f, 0.16f, 0f,
            0.42f, 0.7f, 0.58f,  0.35f, 0.15f, 1f,     0.15f, -1.1f, -0.2f, 0.62f, 0.27f, 0.15f, 0f,
            -0.25f, 0.75f, 0.62f, -0.45f, 0.35f, 1f,   -0.3f, -0.7f, -0.2f, 0.45f, 0.25f, 0.14f, 0f,
        };

        // ---------------- Pointes moyennes tout autour + mèches de front (Spiky) ----------------
        static readonly float[] SpikySpikes =
        {
            0f, 1f, 0.15f,       0f, 1f, 0.25f,        0f, -0.1f, 0f,    0.75f, 0.4f, 0.22f, 0f,
            -0.5f, 0.85f, 0.25f, -0.62f, 0.8f, 0.35f,  0f, -0.2f, 0f,    0.7f, 0.38f, 0.22f, 0f,
            0.5f, 0.85f, 0.25f,  0.62f, 0.8f, 0.35f,   0f, -0.2f, 0f,    0.7f, 0.38f, 0.22f, 0f,
            -0.85f, 0.5f, 0f,    -1f, 0.5f, 0f,        0f, -0.25f, 0f,   0.7f, 0.36f, 0.22f, 0f,
            0.85f, 0.5f, 0f,     1f, 0.5f, 0f,         0f, -0.25f, 0f,   0.7f, 0.36f, 0.22f, 0f,
            -0.45f, 0.8f, -0.4f, -0.5f, 0.75f, -0.55f, 0f, -0.2f, 0f,    0.75f, 0.38f, 0.22f, 0f,
            0.45f, 0.8f, -0.4f,  0.5f, 0.75f, -0.55f,  0f, -0.2f, 0f,    0.75f, 0.38f, 0.22f, 0f,
            0f, 0.7f, -0.7f,     0f, 0.6f, -0.9f,      0f, -0.2f, 0f,    0.75f, 0.4f, 0.22f, 0f,
            -0.75f, 0.3f, -0.55f, -0.85f, 0.1f, -0.7f, 0f, -0.3f, 0f,    0.6f, 0.34f, 0.2f, 0f,
            0.75f, 0.3f, -0.55f,  0.85f, 0.1f, -0.7f,  0f, -0.3f, 0f,    0.6f, 0.34f, 0.2f, 0f,
            0f, 0.2f, -1f,       0f, -0.2f, -1f,       0f, -0.3f, 0f,    0.55f, 0.34f, 0.2f, 0f,
        };
        static readonly float[] SpikyBangs =
        {
            -0.35f, 0.7f, 0.62f, -0.3f, 0.15f, 1f,     -0.2f, -1.1f, -0.2f, 0.55f, 0.27f, 0.15f, 0f,
            0f, 0.72f, 0.7f,     0f, 0.2f, 1f,         0f, -1.15f, -0.2f,   0.55f, 0.27f, 0.15f, 0f,
            0.35f, 0.7f, 0.62f,  0.3f, 0.15f, 1f,      0.2f, -1.1f, -0.2f,  0.55f, 0.27f, 0.15f, 0f,
            -0.7f, 0.55f, 0.4f,  -0.5f, -0.6f, 0.6f,   0f, -0.4f, 0f,       0.5f, 0.26f, 0.15f, 0f,
            0.7f, 0.55f, 0.4f,   0.5f, -0.6f, 0.6f,    0f, -0.4f, 0f,       0.5f, 0.26f, 0.15f, 0f,
        };

        // ---------------- Hérissé mi-long, inégal (Shaggy) ----------------
        static readonly float[] ShaggySpikes =
        {
            0f, 1f, 0.2f,        0.1f, 1f, 0.3f,       0f, -0.1f, 0f,    0.8f, 0.4f, 0.22f, 0f,
            -0.45f, 0.9f, 0.2f,  -0.65f, 0.8f, 0.25f,  0f, -0.15f, 0f,   0.85f, 0.4f, 0.22f, 0f,
            0.45f, 0.9f, 0.2f,   0.7f, 0.85f, 0.2f,    0f, -0.15f, 0f,   0.9f, 0.4f, 0.22f, 0f,
            -0.85f, 0.5f, -0.05f, -1f, 0.4f, -0.1f,    0f, -0.2f, 0f,    0.7f, 0.36f, 0.2f, 0f,
            0.85f, 0.5f, -0.05f,  1f, 0.45f, -0.05f,   0f, -0.2f, 0f,    0.75f, 0.36f, 0.2f, 0f,
            -0.3f, 0.85f, -0.45f, -0.4f, 0.8f, -0.6f,  0f, -0.2f, 0f,    0.8f, 0.4f, 0.22f, 0f,
            0.35f, 0.85f, -0.45f, 0.45f, 0.75f, -0.6f, 0f, -0.2f, 0f,    0.75f, 0.4f, 0.22f, 0f,
            0f, 0.55f, -0.85f,   0f, 0.3f, -1f,        0f, -0.3f, 0f,    0.7f, 0.4f, 0.22f, 0f,
            -0.6f, 0.35f, -0.7f, -0.7f, 0f, -0.8f,     0f, -0.3f, 0f,    0.6f, 0.34f, 0.2f, 0f,
            0.6f, 0.35f, -0.7f,  0.7f, 0f, -0.8f,      0f, -0.3f, 0f,    0.6f, 0.34f, 0.2f, 0f,
        };
        static readonly float[] ShaggyBangs =
        {
            -0.3f, 0.72f, 0.65f, -0.22f, 0.2f, 1f,     -0.1f, -1.25f, -0.2f, 0.62f, 0.29f, 0.15f, 0f,
            0.05f, 0.75f, 0.68f, 0.05f, 0.2f, 1f,      0f, -1.3f, -0.2f,     0.68f, 0.29f, 0.15f, 0f,
            0.38f, 0.7f, 0.6f,   0.3f, 0.15f, 1f,      0.15f, -1.1f, -0.2f,  0.58f, 0.27f, 0.15f, 0f,
        };

        // ---------------- Court en bataille : petites mèches qui retombent (Messy) ----------------
        static readonly float[] MessySpikes =
        {
            -0.85f, 0.35f, 0.1f, -0.8f, -0.5f, 0.2f,   0f, -0.2f, 0f,    0.45f, 0.3f, 0.16f, 0f,
            0.85f, 0.35f, 0.1f,  0.8f, -0.5f, 0.2f,    0f, -0.2f, 0f,    0.45f, 0.3f, 0.16f, 0f,
            -0.7f, 0.4f, -0.55f, -0.7f, -0.4f, -0.6f,  0f, -0.2f, 0f,    0.45f, 0.3f, 0.16f, 0f,
            0.7f, 0.4f, -0.55f,  0.7f, -0.4f, -0.6f,   0f, -0.2f, 0f,    0.45f, 0.3f, 0.16f, 0f,
            0f, 0.4f, -0.9f,     0f, -0.5f, -0.9f,     0f, -0.2f, 0f,    0.45f, 0.32f, 0.16f, 0f,
            -0.45f, 0.85f, 0.3f, -0.7f, 0.5f, 0.4f,    0f, -0.4f, 0f,    0.45f, 0.3f, 0.16f, 0f,
            0.45f, 0.85f, 0.3f,  0.7f, 0.5f, 0.4f,     0f, -0.4f, 0f,    0.45f, 0.3f, 0.16f, 0f,
            0f, 0.95f, -0.2f,    0f, 0.8f, -0.5f,      0f, -0.3f, 0f,    0.42f, 0.32f, 0.16f, 0f,
            -0.4f, 0.75f, -0.5f, -0.5f, 0.5f, -0.7f,   0f, -0.3f, 0f,    0.42f, 0.3f, 0.16f, 0f,
            0.4f, 0.75f, -0.5f,  0.5f, 0.5f, -0.7f,    0f, -0.3f, 0f,    0.42f, 0.3f, 0.16f, 0f,
        };
        static readonly float[] MessyBangs =
        {
            -0.3f, 0.72f, 0.65f, -0.3f, 0.1f, 1f,      0f, -1f, -0.2f,   0.45f, 0.27f, 0.14f, 0f,
            0.05f, 0.75f, 0.68f, 0.1f, 0.1f, 1f,       0f, -1f, -0.2f,   0.48f, 0.27f, 0.14f, 0f,
            0.38f, 0.7f, 0.6f,   0.4f, 0.1f, 1f,       0f, -1f, -0.2f,   0.42f, 0.27f, 0.14f, 0f,
        };

        // ---------------- Longs cheveux lisses : nappes dans le dos, mèches latérales, mèche entre les yeux ----------------
        static readonly float[] LongStrands =
        {
            -0.5f, 0.6f, -0.7f,  -0.15f, -1f, -0.3f,   0f, 0f, -0.1f,    2.4f, 0.62f, 0.16f, 0.45f,
            0f, 0.65f, -0.8f,    0f, -1f, -0.3f,       0f, 0f, -0.1f,    2.6f, 0.66f, 0.16f, 0.45f,
            0.5f, 0.6f, -0.7f,   0.15f, -1f, -0.3f,    0f, 0f, -0.1f,    2.4f, 0.62f, 0.16f, 0.45f,
            -0.8f, 0.5f, -0.35f, -0.25f, -1f, -0.15f,  0f, 0f, 0f,       2.1f, 0.52f, 0.16f, 0.4f,
            0.8f, 0.5f, -0.35f,  0.25f, -1f, -0.15f,   0f, 0f, 0f,       2.1f, 0.52f, 0.16f, 0.4f,
            -0.88f, 0.45f, 0.3f, -0.08f, -1f, 0.15f,   0f, 0f, 0f,       1.6f, 0.3f, 0.14f, 0.3f,
            0.88f, 0.45f, 0.3f,  0.08f, -1f, 0.15f,    0f, 0f, 0f,       1.6f, 0.3f, 0.14f, 0.3f,
        };
        static readonly float[] LongBangs =
        {
            0f, 0.7f, 0.7f,      0.05f, -0.35f, 1f,    0f, -1.3f, -0.15f, 0.9f, 0.16f, 0.1f, 0f,
            -0.45f, 0.7f, 0.6f,  -0.3f, -0.1f, 1f,     -0.1f, -1f, -0.2f, 0.65f, 0.32f, 0.14f, 0f,
            0.45f, 0.7f, 0.6f,   0.3f, -0.1f, 1f,      0.1f, -1f, -0.2f,  0.65f, 0.32f, 0.14f, 0f,
        };

        // ---------------- Très court : quelques épis (Crop) ----------------
        static readonly float[] CropTufts =
        {
            0f, 1f, 0.3f,        0f, 1f, 0.3f,         0f, 0f, -0.2f,    0.32f, 0.3f, 0.18f, 0f,
            -0.4f, 0.9f, 0.2f,   -0.4f, 0.9f, 0.2f,    0f, 0f, -0.1f,    0.3f, 0.3f, 0.18f, 0f,
            0.4f, 0.9f, 0.2f,    0.4f, 0.9f, 0.2f,     0f, 0f, -0.1f,    0.3f, 0.3f, 0.18f, 0f,
            0f, 0.9f, -0.3f,     0f, 0.9f, -0.5f,      0f, 0f, 0f,       0.3f, 0.3f, 0.18f, 0f,
            -0.4f, 0.8f, -0.35f, -0.5f, 0.8f, -0.4f,   0f, 0f, 0f,       0.28f, 0.28f, 0.16f, 0f,
            0.4f, 0.8f, -0.35f,  0.5f, 0.8f, -0.4f,    0f, 0f, 0f,       0.28f, 0.28f, 0.16f, 0f,
            0f, 0.85f, 0.55f,    0f, 0.6f, 0.8f,       0f, 0f, 0f,       0.28f, 0.3f, 0.16f, 0f,
        };

        // ---------------- Calotte dense (Block, coiffure par défaut) ----------------
        static readonly float[] BlockTufts =
        {
            0f, 1f, 0.2f,        0f, 1f, 0.1f,         0f, -0.2f, -0.2f, 0.42f, 0.36f, 0.2f, 0f,
            -0.5f, 0.85f, 0f,    -0.6f, 0.8f, -0.1f,   0f, -0.3f, 0f,    0.4f, 0.34f, 0.2f, 0f,
            0.5f, 0.85f, 0f,     0.6f, 0.8f, -0.1f,    0f, -0.3f, 0f,    0.4f, 0.34f, 0.2f, 0f,
            0f, 0.6f, -0.8f,     0f, 0.2f, -1f,        0f, -0.3f, 0f,    0.42f, 0.36f, 0.2f, 0f,
        };
        static readonly float[] BlockBangs =
        {
            -0.25f, 0.72f, 0.65f, -0.2f, 0.15f, 1f,    0f, -1f, -0.2f,   0.42f, 0.3f, 0.15f, 0f,
            0.25f, 0.72f, 0.65f,  0.2f, 0.15f, 1f,     0f, -1f, -0.2f,   0.42f, 0.3f, 0.15f, 0f,
        };
    }
}
