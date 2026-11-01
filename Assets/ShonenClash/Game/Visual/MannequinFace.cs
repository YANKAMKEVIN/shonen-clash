using System.Collections.Generic;
using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>Expressions du visage. Une par maillage plat préconstruit ; le rig échange le maillage (aucune allocation).</summary>
    public enum MannequinExpression
    {
        /// <summary>Yeux ouverts, sourcils légèrement froncés, bouche fermée.</summary>
        Neutral = 0,
        /// <summary>Concentré (attaque) : paupières mi-closes, sourcils en V, dents serrées.</summary>
        Focus,
        /// <summary>Cri (frappe lourde, ultime) : yeux grands ouverts, petites pupilles, bouche grande ouverte.</summary>
        Shout,
        /// <summary>Grimace (coup reçu) : yeux plissés en chevrons, sourcils relevés au centre, dents serrées.</summary>
        Pain,
        /// <summary>K.O. : yeux fermés, sourcils tombants, bouche entrouverte.</summary>
        KO,
        /// <summary>Victoire : yeux plissés de joie, grand sourire.</summary>
        Smile,
        /// <summary>Clignement (yeux fermés, reste neutre).</summary>
        Blink,
    }

    /// <summary>
    /// Forme de la tête (partagée par le maillage de la tête et par le visage) et construction des expressions : yeux en amande
    /// (blanc + iris + pupille + reflet + trait de cils), sourcils, bouche, marques. Tout est fait de polygones plats dont les sommets
    /// sont projetés sur la surface analytique de la tête, juste devant la peau (pas de texture). Unités : rayon de tête R.
    /// </summary>
    public static class MannequinFace
    {
        public const int ExpressionCount = 7;

        // --- Forme de la tête (en R) : crâne + mâchoire qui avance un peu (menton pointu, visage en V vu de face). ---
        public static readonly Vector3 CraniumCenter = new Vector3(0f, 1.06f, -0.04f);
        public static readonly Vector3 CraniumRadii = new Vector3(0.9f, 1.0f, 0.96f);
        public static readonly Vector3 JawCenter = new Vector3(0f, 0.6f, 0.13f);
        public static readonly Vector3 JawRadii = new Vector3(0.6f, 0.55f, 0.66f);

        const float EyeY = 0.9f, EyeX = 0.35f, EyeHalfW = 0.17f;
        const float MouthY = 0.4f;

        /// <summary>Profondeur (z, en R) de la peau au point (x, y) du visage ; <paramref name="hw"/> = élargissement de la tête.</summary>
        public static float SurfaceZ(float x, float y, float hw)
        {
            float z = -1f;
            z = Mathf.Max(z, EllipsoidZ(x, y, CraniumCenter, new Vector3(CraniumRadii.x * hw, CraniumRadii.y, CraniumRadii.z)));
            z = Mathf.Max(z, EllipsoidZ(x, y, JawCenter, new Vector3(JawRadii.x * hw, JawRadii.y, JawRadii.z)));
            return z;
        }

        static float EllipsoidZ(float x, float y, Vector3 c, Vector3 r)
        {
            float dx = (x - c.x) / r.x, dy = (y - c.y) / r.y;
            float q = 1f - dx * dx - dy * dy;
            return q <= 0f ? -1f : c.z + r.z * Mathf.Sqrt(q);
        }

        // ------------------------------------------------------------------
        // Construction d'une expression
        // ------------------------------------------------------------------

        /// <summary>Emplacements de matériau utilisés par le visage (sous-maillages fixes, dans cet ordre).</summary>
        public struct Slots
        {
            public int Sclera, Iris, Dark, Brow, Mouth;
        }

        struct Ctx
        {
            public MannequinMeshBuilder Mb;
            public float R, Hw;
            public Slots S;
        }

        static readonly List<Vector3> _ring = new List<Vector3>(48);
        static readonly List<Vector3> _left = new List<Vector3>(32);
        static readonly List<Vector3> _right = new List<Vector3>(32);
        static readonly List<Vector2> _pts = new List<Vector2>(48);

        /// <summary>Ajoute au constructeur les traits de l'expression demandée (repère de la tête, pivot au cou).</summary>
        public static void Build(MannequinMeshBuilder mb, MannequinLook look, float R, float hw, MannequinExpression e, Slots slots)
        {
            var c = new Ctx { Mb = mb, R = R, Hw = hw, S = slots };

            // Paramètres par expression.
            float open = 1f, tilt = 0.03f, irisScale = 1f, pupilScale = 1f;
            int closed = 0;            // 0 ouvert, 1 fermé (arc bas), 2 joie (arc haut), 3 chevrons
            float browAngle = 8f, browY = 1.24f;
            int mouth = 0;             // 0 trait, 1 dents serrées, 2 cri, 3 grimace large, 4 entrouverte, 5 sourire
            switch (e)
            {
                case MannequinExpression.Focus: open = 0.62f; browAngle = 22f; browY = 1.19f; mouth = 1; break;
                case MannequinExpression.Shout: open = 1.12f; irisScale = 0.82f; pupilScale = 0.6f; browAngle = 27f; browY = 1.2f; mouth = 2; break;
                case MannequinExpression.Pain: closed = 3; browAngle = -20f; browY = 1.26f; mouth = 3; break;
                case MannequinExpression.KO: closed = 1; browAngle = -10f; browY = 1.22f; mouth = 4; break;
                case MannequinExpression.Smile: closed = 2; browAngle = -4f; browY = 1.3f; mouth = 5; break;
                case MannequinExpression.Blink: closed = 1; break;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                if (look.Has(MannequinFaceMark.EyeRings)) EyeRing(ref c, side, tilt);
                if (closed == 0) OpenEye(ref c, side, open, tilt, irisScale, pupilScale);
                else ClosedEye(ref c, side, closed, tilt);
                Brow(ref c, side, browAngle, browY);
                if (look.Has(MannequinFaceMark.Whiskers)) Whiskers(ref c, side);
            }
            if (look.Has(MannequinFaceMark.Scar)) Scar(ref c);
            Mouth(ref c, mouth);
        }

        // --- Projection sur la peau -----------------------------------------

        static Vector3 P(ref Ctx c, float x, float y, float layer)
        {
            return new Vector3(x * c.R, y * c.R, (SurfaceZ(x, y, c.Hw) + layer) * c.R);
        }

        /// <summary>Polygone convexe (points 2D en R, ordre quelconque mais contour) projeté et rempli.</summary>
        static void Fill(ref Ctx c, List<Vector2> pts, float layer, int slot)
        {
            if (pts.Count < 3) return;
            // Sens trigonométrique imposé (face vers +Z).
            float area = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i], b = pts[(i + 1) % pts.Count];
                area += a.x * b.y - b.x * a.y;
            }
            Vector2 ctr = Vector2.zero;
            for (int i = 0; i < pts.Count; i++) ctr += pts[i];
            ctr /= pts.Count;
            _ring.Clear();
            if (area >= 0f) for (int i = 0; i < pts.Count; i++) _ring.Add(P(ref c, pts[i].x, pts[i].y, layer));
            else for (int i = pts.Count - 1; i >= 0; i--) _ring.Add(P(ref c, pts[i].x, pts[i].y, layer));
            c.Mb.AddFan(P(ref c, ctr.x, ctr.y, layer), _ring, slot);
        }

        /// <summary>Trait d'épaisseur variable le long d'une polyligne 2D (épaisseur w0 au début, w1 à la fin).</summary>
        static void Stroke(ref Ctx c, List<Vector2> pts, float w0, float w1, float layer, int slot, bool closedLoop = false)
        {
            int n = pts.Count;
            if (n < 2) return;
            if (closedLoop)
            {
                // Boucle toujours dans le sens trigonométrique : les deux yeux (miroir l'un de l'autre) se tracent pareil aux coins vifs.
                float area = 0f;
                for (int i = 0; i < n; i++) { Vector2 a = pts[i], b = pts[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
                if (area < 0f) pts.Reverse();
            }
            _left.Clear(); _right.Clear();
            int count = closedLoop ? n + 1 : n;
            for (int k = 0; k < count; k++)
            {
                int i = k % n;
                Vector2 prev = closedLoop ? pts[(i - 1 + n) % n] : pts[Mathf.Max(0, i - 1)];
                Vector2 next = closedLoop ? pts[(i + 1) % n] : pts[Mathf.Min(n - 1, i + 1)];
                Vector2 t = (next - prev).normalized;
                Vector2 nrm = new Vector2(-t.y, t.x);
                float w = Mathf.Lerp(w0, w1, (float)k / (count - 1)) * 0.5f;
                Vector2 l = pts[i] + nrm * w, r = pts[i] - nrm * w;
                _left.Add(P(ref c, l.x, l.y, layer));
                _right.Add(P(ref c, r.x, r.y, layer));
            }
            c.Mb.AddStrip(_left, _right, slot);
        }

        // --- Yeux --------------------------------------------------------------

        /// <summary>Bords de l'amande de l'œil droit (+x) au paramètre s (0 = coin intérieur, 1 = coin extérieur).</summary>
        static void Almond(float s, float open, float tilt, out float x, out float top, out float bot)
        {
            x = EyeX - EyeHalfW + 2f * EyeHalfW * s;
            float lift = tilt * (s - 0.5f) * 2f;
            float sn = Mathf.Max(0f, Mathf.Sin(Mathf.PI * s));   // sin(π) est un flottant négatif minuscule : Pow donnerait NaN
            // Paupière haute plus bombée côté extérieur (forme en amande), basse plus plate.
            float skew = Mathf.Lerp(0.85f, 1.1f, s);
            top = EyeY + lift + 0.13f * open * Mathf.Pow(sn, 0.65f) * skew;
            bot = EyeY + lift - 0.075f * Mathf.Pow(sn, 0.9f);
        }

        static void OpenEye(ref Ctx c, int side, float open, float tilt, float irisScale, float pupilScale)
        {
            const int N = 10;
            // Blanc de l'œil.
            _pts.Clear();
            for (int i = 0; i <= N; i++) { Almond((float)i / N, open, tilt, out float x, out _, out float b); _pts.Add(new Vector2(side * x, b)); }
            for (int i = N - 1; i >= 1; i--) { Almond((float)i / N, open, tilt, out float x, out float t, out _); _pts.Add(new Vector2(side * x, t)); }
            Fill(ref c, _pts, 0.014f, c.S.Sclera);

            // Iris, pupille et reflet, rognés par l'amande.
            Vector2 ic = new Vector2(side * (EyeX - 0.012f), EyeY - 0.005f);
            Ellipse(ref c, side, ic, 0.088f * irisScale, 0.115f * irisScale, open, tilt, 0.022f, c.S.Iris);
            Ellipse(ref c, side, ic + new Vector2(0f, 0.008f), 0.042f * pupilScale, 0.062f * pupilScale, open, tilt, 0.03f, c.S.Dark);
            Ellipse(ref c, side, ic + new Vector2(side * 0.03f, 0.042f), 0.022f, 0.022f, open, tilt, 0.038f, c.S.Sclera);

            // Trait de cils sur la paupière haute, plus épais vers l'extérieur, avec une petite pointe au coin
            // (départ un cran après le coin intérieur, où la paupière monte trop vite pour un trait épais).
            _pts.Clear();
            for (int i = 1; i <= N; i++) { Almond((float)i / N, open, tilt, out float x, out float t, out _); _pts.Add(new Vector2(side * x, t)); }
            Almond(1f, open, tilt, out float xo, out float to, out _);
            _pts.Add(new Vector2(side * (xo + 0.05f), to + 0.03f));
            Stroke(ref c, _pts, 0.026f, 0.05f, 0.042f, c.S.Dark);
            // Cils bas : trait fin sur la moitié extérieure.
            _pts.Clear();
            for (int i = N / 2; i <= N; i++) { Almond((float)i / N, open, tilt, out float x, out _, out float b); _pts.Add(new Vector2(side * x, b)); }
            Stroke(ref c, _pts, 0.008f, 0.02f, 0.04f, c.S.Dark);
        }

        /// <summary>Ellipse rognée verticalement par l'ouverture de l'amande.</summary>
        static void Ellipse(ref Ctx c, int side, Vector2 center, float rx, float ry, float open, float tilt, float layer, int slot)
        {
            const int N = 14;
            _pts.Clear();
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                float x = center.x + Mathf.Cos(a) * rx, y = center.y + Mathf.Sin(a) * ry;
                // Paramètre s de l'amande sous ce x (œil droit : x positif).
                float s = Mathf.Clamp01((side * x - (EyeX - EyeHalfW)) / (2f * EyeHalfW));
                Almond(Mathf.Clamp(s, 0.04f, 0.96f), open, tilt, out float ax, out float top, out float bot);
                x = side * Mathf.Clamp(side * x, EyeX - EyeHalfW + 0.01f, EyeX + EyeHalfW - 0.01f);
                y = Mathf.Clamp(y, bot + 0.004f, Mathf.Max(bot + 0.008f, top - 0.004f));
                _pts.Add(new Vector2(x, y));
            }
            Fill(ref c, _pts, layer, slot);
        }

        static void ClosedEye(ref Ctx c, int side, int kind, float tilt)
        {
            const int N = 8;
            _pts.Clear();
            if (kind == 3)
            {
                // Chevrons « > < » pointés vers le nez.
                float xo = EyeX + EyeHalfW * 0.9f, xi = EyeX - EyeHalfW * 0.55f;
                _pts.Add(new Vector2(side * xo, EyeY + 0.075f));
                _pts.Add(new Vector2(side * xi, EyeY + 0.005f));
                _pts.Add(new Vector2(side * xo, EyeY - 0.06f));
                Stroke(ref c, _pts, 0.045f, 0.035f, 0.03f, c.S.Dark);
                return;
            }
            for (int i = 0; i <= N; i++)
            {
                float s = (float)i / N;
                float x = EyeX - EyeHalfW + 2f * EyeHalfW * s;
                float lift = tilt * (s - 0.5f) * 2f;
                float sn = Mathf.Sin(Mathf.PI * s);
                float y = kind == 2 ? EyeY - 0.02f + 0.075f * sn + lift   // arc de joie (∩)
                                    : EyeY - 0.015f - 0.035f * sn + lift; // paupières closes (∪ léger)
                _pts.Add(new Vector2(side * x, y));
            }
            Stroke(ref c, _pts, 0.03f, 0.045f, 0.03f, c.S.Dark);
        }

        static void EyeRing(ref Ctx c, int side, float tilt)
        {
            const int N = 10;
            _pts.Clear();
            // Coins arrondis (on saute les pointes de l'amande) : un trait épais sur un coin vif se replierait sur lui-même.
            for (int i = 1; i <= N - 1; i++) { Almond((float)i / N, 1.05f, tilt, out float x, out _, out float b); _pts.Add(new Vector2(side * x, b - 0.02f)); }
            for (int i = N - 1; i >= 1; i--) { Almond((float)i / N, 1.05f, tilt, out float x, out float t, out _); _pts.Add(new Vector2(side * x, t + 0.02f)); }
            for (int i = 0; i < _pts.Count; i++)
                if (i == 0 || i == N - 2 || i == N - 1 || i == _pts.Count - 1) _pts[i] += new Vector2(side * (i == 0 || i == _pts.Count - 1 ? -0.025f : 0.025f), 0f);
            Stroke(ref c, _pts, 0.06f, 0.06f, 0.008f, c.S.Dark, true);
        }

        // --- Sourcils, marques -------------------------------------------------

        static void Brow(ref Ctx c, int side, float angle, float y)
        {
            const float Xin = 0.15f, Xout = 0.55f;
            float rise = Mathf.Tan(angle * Mathf.Deg2Rad) * (Xout - Xin);
            _pts.Clear();
            const int N = 5;
            for (int i = 0; i <= N; i++)
            {
                float s = (float)i / N;
                float x = Mathf.Lerp(Xin, Xout, s);
                float yy = y - rise * 0.5f + rise * s + 0.025f * Mathf.Sin(Mathf.PI * s);
                _pts.Add(new Vector2(side * x, yy));
            }
            Stroke(ref c, _pts, 0.065f, 0.028f, 0.02f, c.S.Brow);
        }

        static void Whiskers(ref Ctx c, int side)
        {
            for (int k = 0; k < 3; k++)
            {
                _pts.Clear();
                float y = 0.66f - k * 0.055f;
                _pts.Add(new Vector2(side * 0.4f, y + 0.012f * (1 - k)));
                _pts.Add(new Vector2(side * 0.6f, y + 0.02f - 0.025f * k));
                Stroke(ref c, _pts, 0.02f, 0.012f, 0.012f, c.S.Dark);
            }
        }

        static void Scar(ref Ctx c)
        {
            // Sous l'œil gauche du personnage (x négatif) : trait + deux points de suture.
            _pts.Clear();
            _pts.Add(new Vector2(-0.27f, 0.7f));
            _pts.Add(new Vector2(-0.43f, 0.69f));
            Stroke(ref c, _pts, 0.022f, 0.02f, 0.012f, c.S.Mouth);
            for (int k = 0; k < 2; k++)
            {
                _pts.Clear();
                float x = -0.31f - k * 0.08f;
                _pts.Add(new Vector2(x, 0.725f));
                _pts.Add(new Vector2(x - 0.01f, 0.665f));
                Stroke(ref c, _pts, 0.014f, 0.014f, 0.014f, c.S.Mouth);
            }
        }

        // --- Bouche ------------------------------------------------------------

        static void Mouth(ref Ctx c, int kind)
        {
            const int N = 10;
            switch (kind)
            {
                case 0: // trait discret, coins à peine relevés
                    _pts.Clear();
                    for (int i = 0; i <= 4; i++)
                    {
                        float s = i / 4f;
                        _pts.Add(new Vector2(Mathf.Lerp(-0.07f, 0.07f, s), MouthY + 0.008f * Mathf.Abs(s * 2f - 1f)));
                    }
                    Stroke(ref c, _pts, 0.022f, 0.022f, 0.014f, c.S.Mouth);
                    break;
                case 1: // dents serrées (concentration)
                    Rounded(ref c, 0f, MouthY, 0.085f, 0.032f, 0.014f, c.S.Mouth);
                    Rounded(ref c, 0f, MouthY, 0.07f, 0.02f, 0.022f, c.S.Sclera);
                    _pts.Clear(); _pts.Add(new Vector2(-0.07f, MouthY)); _pts.Add(new Vector2(0.07f, MouthY));
                    Stroke(ref c, _pts, 0.008f, 0.008f, 0.03f, c.S.Mouth);
                    break;
                case 3: // grimace large, un coin tiré
                    Rounded(ref c, 0.01f, MouthY - 0.005f, 0.12f, 0.042f, 0.014f, c.S.Mouth);
                    Rounded(ref c, 0.01f, MouthY - 0.005f, 0.105f, 0.03f, 0.022f, c.S.Sclera);
                    _pts.Clear(); _pts.Add(new Vector2(-0.1f, MouthY - 0.012f)); _pts.Add(new Vector2(0.12f, MouthY + 0.002f));
                    Stroke(ref c, _pts, 0.009f, 0.009f, 0.03f, c.S.Mouth);
                    break;
                case 4: // entrouverte (K.O.)
                    _pts.Clear();
                    for (int i = 0; i < N; i++)
                    {
                        float a = i * Mathf.PI * 2f / N;
                        _pts.Add(new Vector2(Mathf.Cos(a) * 0.045f, MouthY - 0.01f + Mathf.Sin(a) * 0.035f));
                    }
                    Fill(ref c, _pts, 0.014f, c.S.Mouth);
                    break;
                case 2: // cri : grande ouverture, rangée de dents en haut
                case 5: // sourire : bouche en D, dents en haut
                {
                    bool shout = kind == 2;
                    float w = shout ? 0.13f : 0.13f, h = shout ? 0.17f : 0.11f;
                    float top = MouthY + (shout ? 0.035f : 0.03f);
                    float cornerLift = shout ? -0.01f : 0.03f;
                    _pts.Clear();
                    // Bord haut (de gauche à droite), puis arc bas.
                    for (int i = 0; i <= 4; i++)
                    {
                        float s = i / 4f, x = Mathf.Lerp(-w, w, s);
                        _pts.Add(new Vector2(x, top + cornerLift * Mathf.Abs(s * 2f - 1f) - (shout ? 0f : 0.01f * Mathf.Sin(Mathf.PI * s))));
                    }
                    for (int i = 1; i < N; i++)
                    {
                        float a = Mathf.PI * i / N;
                        float x = Mathf.Cos(a) * w * (shout ? 0.82f : 0.95f);
                        _pts.Add(new Vector2(x, top - Mathf.Sin(a) * h + (shout ? 0f : cornerLift * (1f - Mathf.Sin(a)))));
                    }
                    Fill(ref c, _pts, 0.014f, c.S.Mouth);
                    // Dents du haut.
                    _pts.Clear();
                    float tw = w * 0.85f;
                    _pts.Add(new Vector2(-tw, top - 0.004f + cornerLift * 0.8f));
                    _pts.Add(new Vector2(tw, top - 0.004f + cornerLift * 0.8f));
                    _pts.Add(new Vector2(tw * 0.85f, top - 0.04f + cornerLift * 0.5f));
                    _pts.Add(new Vector2(-tw * 0.85f, top - 0.04f + cornerLift * 0.5f));
                    Fill(ref c, _pts, 0.022f, c.S.Sclera);
                    break;
                }
            }
        }

        static void Rounded(ref Ctx c, float cx, float cy, float hw, float hh, float layer, int slot)
        {
            const int N = 12;
            _pts.Clear();
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                // Superellipse : coins arrondis mais côtés presque droits.
                float x = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.5f) * hw;
                float y = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 0.5f) * hh;
                _pts.Add(new Vector2(cx + x, cy + y));
            }
            Fill(ref c, _pts, layer, slot);
        }
    }
}
