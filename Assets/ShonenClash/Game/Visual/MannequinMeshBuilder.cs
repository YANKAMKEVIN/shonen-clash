using System.Collections.Generic;
using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Assemble des formes simples (boîtes, ellipsoïdes, capsules, cônes, tores) en UN maillage avec un sous-maillage par
    /// emplacement de matériau. Permet de porter cheveux, accessoires, ceinture... par le même Renderer que le segment du corps
    /// (budget : un Renderer par segment). Tout est généré au démarrage, rien pendant le jeu.
    /// Winding vérifié : sens horaire vu de l'extérieur (convention Unity).
    /// </summary>
    public sealed class MannequinMeshBuilder
    {
        readonly List<Vector3> _vertices = new List<Vector3>(256);
        readonly List<int>[] _triangles;

        public MannequinMeshBuilder(int slotCount)
        {
            _triangles = new List<int>[slotCount];
            for (int i = 0; i < slotCount; i++) _triangles[i] = new List<int>(128);
        }

        public int VertexCount => _vertices.Count;
        public int TriangleCount(int slot) => _triangles[slot].Count / 3;
        public bool IsEmpty
        {
            get
            {
                for (int i = 0; i < _triangles.Length; i++) if (_triangles[i].Count > 0) return false;
                return true;
            }
        }

        public IReadOnlyList<Vector3> Vertices => _vertices;
        public IReadOnlyList<int> Triangles(int slot) => _triangles[slot];

        static readonly int[] Degenerate = { 0, 0, 0 };

        static readonly Vector3[] BoxN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        static readonly Vector3[] BoxU = { Vector3.up, Vector3.forward, Vector3.forward, Vector3.right, Vector3.right, Vector3.up };
        static readonly Vector3[] BoxV = { Vector3.forward, Vector3.up, Vector3.right, Vector3.forward, Vector3.up, Vector3.right };

        /// <summary>Boîte aux arêtes vives (faces plates). <paramref name="size"/> = dimensions complètes.</summary>
        public void AddBox(Vector3 center, Vector3 size, Quaternion rot, int slot)
        {
            Vector3 h = size * 0.5f;
            var tris = _triangles[slot];
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = BoxN[f], u = BoxU[f], v = BoxV[f];
                Vector3 c = Vector3.Scale(n, h);
                Vector3 du = Vector3.Scale(u, h), dv = Vector3.Scale(v, h);
                int b = _vertices.Count;
                _vertices.Add(center + rot * (c - du - dv));
                _vertices.Add(center + rot * (c + du - dv));
                _vertices.Add(center + rot * (c - du + dv));
                _vertices.Add(center + rot * (c + du + dv));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }
        }

        /// <summary>
        /// Surface de révolution autour de Y. Profil = anneaux du bas vers le haut ; rayon = <c>radii[i]</c> mis à l'échelle par (rx, rz).
        /// Deux anneaux identiques consécutifs créent une arête vive (sommets non partagés).
        /// </summary>
        public void AddLathe(Vector3 center, Quaternion rot, int slot, float[] ys, float[] radii, float rx, float rz, int lon)
        {
            var tris = _triangles[slot];
            int rings = ys.Length;
            int b = _vertices.Count;
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < lon; j++)
                {
                    float a = (float)j / lon * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * radii[i] * rx, ys[i], Mathf.Sin(a) * radii[i] * rz);
                    _vertices.Add(center + rot * p);
                }
            }
            for (int i = 0; i < rings - 1; i++)
            {
                for (int j = 0; j < lon; j++)
                {
                    int j1 = (j + 1) % lon;
                    int a = b + i * lon + j, bb = b + i * lon + j1;
                    int c = b + (i + 1) * lon + j, d = b + (i + 1) * lon + j1;
                    tris.Add(a); tris.Add(c); tris.Add(bb);
                    tris.Add(bb); tris.Add(c); tris.Add(d);
                }
            }
        }

        /// <summary>Ellipsoïde de demi-axes <paramref name="radii"/>.</summary>
        public void AddEllipsoid(Vector3 center, Vector3 radii, Quaternion rot, int slot, int lon = 10, int lat = 6)
        {
            int rings = lat + 1;
            var ys = new float[rings];
            var rs = new float[rings];
            for (int i = 0; i < rings; i++)
            {
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, (float)i / lat);
                ys[i] = Mathf.Sin(phi) * radii.y;
                rs[i] = Mathf.Cos(phi);
            }
            AddLathe(center, rot, slot, ys, rs, radii.x, radii.z, lon);
        }

        /// <summary>Capsule d'axe Y : section elliptique (rx, rz), longueur totale <paramref name="length"/>, calottes arrondies.</summary>
        public void AddCapsule(Vector3 center, float rx, float rz, float length, Quaternion rot, int slot, int lon = 10, int capRings = 3)
        {
            float cap = Mathf.Min(Mathf.Max(rx, rz), length * 0.5f);
            float half = length * 0.5f;
            int rings = capRings * 2 + 2;
            var ys = new float[rings];
            var rs = new float[rings];
            int k = 0;
            for (int i = 0; i <= capRings; i++)
            {
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, 0f, (float)i / capRings);
                ys[k] = -(half - cap) + Mathf.Sin(phi) * cap;
                rs[k] = Mathf.Cos(phi);
                k++;
            }
            for (int i = 0; i <= capRings; i++)
            {
                float phi = Mathf.Lerp(0f, Mathf.PI * 0.5f, (float)i / capRings);
                ys[k] = (half - cap) + Mathf.Sin(phi) * cap;
                rs[k] = Mathf.Cos(phi);
                k++;
            }
            AddLathe(center, rot, slot, ys, rs, rx, rz, lon);
        }

        /// <summary>Cylindre d'axe Y à arêtes vives (chapeau, disque).</summary>
        public void AddCylinder(Vector3 center, float rx, float rz, float height, Quaternion rot, int slot, int lon = 12)
        {
            float h = height * 0.5f;
            AddLathe(center, rot, slot,
                new[] { -h, -h, -h, h, h, h },
                new[] { 0f, 1f, 1f, 1f, 1f, 0f }, rx, rz, lon);
        }

        /// <summary>Cône (pointe) d'axe Y, base en y = 0, facettes plates. Sert aux pointes de cheveux.</summary>
        public void AddCone(Vector3 baseCenter, float radius, float height, Quaternion rot, int slot, int sides = 5)
        {
            var tris = _triangles[slot];
            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2f, a1 = (float)(i + 1) / sides * Mathf.PI * 2f;
                int b = _vertices.Count;
                _vertices.Add(baseCenter + rot * new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius));
                _vertices.Add(baseCenter + rot * new Vector3(0f, height, 0f));
                _vertices.Add(baseCenter + rot * new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            }
        }

        /// <summary>Tore d'axe Y (bandeau, ceinture, col). <paramref name="rx"/>/<paramref name="rz"/> ovalisent la bague, <paramref name="flatten"/> l'aplatit en hauteur.</summary>
        public void AddTorus(Vector3 center, float major, float minor, float rx, float rz, float flatten, Quaternion rot, int slot, int lon = 14, int seg = 5)
        {
            int rings = seg + 1;
            var ys = new float[rings];
            var rs = new float[rings];
            for (int i = 0; i < rings; i++)
            {
                float phi = (float)i / seg * Mathf.PI * 2f;
                rs[i] = major + minor * Mathf.Cos(phi);
                ys[i] = minor * Mathf.Sin(phi) * flatten;
            }
            AddLathe(center, rot, slot, ys, rs, rx, rz, lon);
        }

        /// <summary>
        /// Membre effilé (lathe) pendu sous <paramref name="top"/> le long de -Y local : rayon <paramref name="rTop"/> en haut,
        /// <paramref name="rMid"/> à <paramref name="midT"/> (0 = haut, 1 = bas) — le galbe du muscle —, <paramref name="rBot"/> en bas,
        /// extrémités arrondies. <paramref name="zScale"/> aplatit la section (profondeur / largeur).
        /// </summary>
        public void AddLimb(Vector3 top, float length, float rTop, float rMid, float rBot, float midT, Quaternion rot, int slot,
            float zScale = 1f, int lon = 10)
        {
            midT = Mathf.Clamp(midT, 0.1f, 0.9f);
            // Profil du bas vers le haut (sens attendu par AddLathe) : calotte basse, corps, calotte haute.
            var ys = new float[11];
            var rs = new float[11];
            int k = 0;
            for (int i = 0; i < 3; i++)
            {
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, -Mathf.PI * 0.12f, i / 2f);
                ys[k] = -length + Mathf.Sin(phi) * rBot * 0.8f;
                rs[k] = Mathf.Cos(phi) * rBot;
                k++;
            }
            ys[k] = -length; rs[k] = rBot; k++;
            ys[k] = -length * Mathf.Lerp(1f, midT, 0.5f); rs[k] = Mathf.Lerp(rBot, rMid, 0.75f); k++;
            ys[k] = -length * midT; rs[k] = rMid; k++;
            ys[k] = -length * midT * 0.5f; rs[k] = Mathf.Lerp(rTop, rMid, 0.6f); k++;
            ys[k] = 0f; rs[k] = rTop; k++;
            for (int i = 0; i < 3; i++)
            {
                float phi = Mathf.Lerp(Mathf.PI * 0.12f, Mathf.PI * 0.5f, i / 2f);
                ys[k] = Mathf.Sin(phi) * rTop * 0.8f;
                rs[k] = Mathf.Cos(phi) * rTop;
                k++;
            }
            AddLathe(top, rot, slot, ys, rs, 1f, zScale, lon);
        }

        /// <summary>
        /// Mèche / pointe effilée et courbée (cheveux, pans d'écharpe, cape) : axe = courbe quadratique
        /// racine + dir·L·t + bend·L·t², section en losange (<paramref name="width"/> le long de <paramref name="sideHint"/>,
        /// <paramref name="depth"/> perpendiculairement). <paramref name="tipScale"/> = largeur au bout (0 = pointe, 1 = sans effilement).
        /// Facettes plates (sommets non partagés) : rendu cel net. Le pied, enfoui dans la calotte, n'est pas fermé.
        /// </summary>
        public void AddStrand(Vector3 root, Vector3 dir, Vector3 bend, float length, float width, float depth, Vector3 sideHint,
            int slot, float tipScale = 0f, int segs = 4)
        {
            if (segs < 1) segs = 1;
            var tris = _triangles[slot];
            dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.up;
            const int Sides = 4;
            Vector3 prevC = root;
            Vector3[] prev = null;
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                Vector3 c = root + (dir * t + bend * (t * t)) * length;
                Vector3 tan = (dir + bend * (2f * t)).normalized;
                Vector3 side = sideHint - Vector3.Dot(sideHint, tan) * tan;
                if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(tan, Vector3.forward);
                if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(tan, Vector3.right);
                side.Normalize();
                Vector3 nrm = Vector3.Cross(tan, side);
                // Légère bosse près du pied puis effilement vers le bout.
                float s = Mathf.Lerp(1f, tipScale, Mathf.Pow(t, 0.85f)) * (1f + 0.15f * Mathf.Sin(t * Mathf.PI) * (1f - t));
                var ring = new Vector3[Sides];
                if (i == segs && tipScale <= 0.001f)
                    for (int j = 0; j < Sides; j++) ring[j] = c;
                else
                    for (int j = 0; j < Sides; j++)
                    {
                        float a = j * Mathf.PI * 0.5f;
                        ring[j] = c + side * (Mathf.Cos(a) * width * 0.5f * s) + nrm * (Mathf.Sin(a) * depth * 0.5f * s);
                    }
                if (prev != null)
                {
                    Vector3 mid = (prevC + c) * 0.5f;
                    for (int j = 0; j < Sides; j++)
                    {
                        int j1 = (j + 1) % Sides;
                        AddTriOutward(prev[j], prev[j1], ring[j], mid, tris);
                        AddTriOutward(prev[j1], ring[j1], ring[j], mid, tris);
                    }
                }
                prev = ring;
                prevC = c;
            }
            // Bout plat fermé si la mèche ne finit pas en pointe (pans d'écharpe, cape).
            if (tipScale > 0.001f)
            {
                Vector3 inner = prevC - (dir + bend * 2f).normalized * (depth * 0.5f);
                AddTriOutward(prev[0], prev[1], prev[2], inner, tris);
                AddTriOutward(prev[0], prev[2], prev[3], inner, tris);
            }
        }

        /// <summary>Triangle à facette plate, retourné si besoin pour que sa normale s'éloigne de <paramref name="inside"/>.</summary>
        void AddTriOutward(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, List<int> tris)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) return;
            // Unity : sens horaire vu de l'extérieur, soit une normale Cross(b-a, c-a) dirigée vers l'extérieur.
            bool flip = Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f;
            int i0 = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(flip ? c : b);
            _vertices.Add(flip ? b : c);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
        }

        /// <summary>
        /// Polygone convexe plat (éventail depuis <paramref name="center"/>). <paramref name="ring"/> est donné dans le sens trigonométrique
        /// vu de face depuis +Z (x croissant = droite du personnage) : la face est alors tournée vers +Z (visage).
        /// </summary>
        public void AddFan(Vector3 center, IList<Vector3> ring, int slot)
        {
            var tris = _triangles[slot];
            int n = ring.Count;
            if (n < 3) return;
            int c = _vertices.Count;
            _vertices.Add(center);
            for (int i = 0; i < n; i++) _vertices.Add(ring[i]);
            for (int i = 0; i < n; i++)
            {
                tris.Add(c);
                tris.Add(c + 1 + i);
                tris.Add(c + 1 + (i + 1) % n);
            }
        }

        /// <summary>
        /// Bande plate tournée vers +Z le long d'une polyligne : <paramref name="left"/>[i] / <paramref name="right"/>[i] sont les bords
        /// (gauche = côté +normale 2D de la tangente). Sert aux traits du visage (cils, sourcils, bouche fermée, yeux fermés).
        /// </summary>
        public void AddStrip(IList<Vector3> left, IList<Vector3> right, int slot)
        {
            var tris = _triangles[slot];
            int n = Mathf.Min(left.Count, right.Count);
            for (int i = 0; i < n - 1; i++)
            {
                int b = _vertices.Count;
                _vertices.Add(right[i]); _vertices.Add(right[i + 1]); _vertices.Add(left[i]); _vertices.Add(left[i + 1]);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }
        }

        /// <summary>
        /// Comme <see cref="ToMesh(string, List{int})"/>, mais avec une liste d'emplacements imposée (sous-maillages vides permis) :
        /// plusieurs maillages interchangeables sur un même Renderer (expressions, mains) partagent ainsi le même tableau de matériaux.
        /// </summary>
        public Mesh ToMesh(string name, IList<int> fixedSlots)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.subMeshCount = Mathf.Max(1, fixedSlots.Count);
            for (int i = 0; i < fixedSlots.Count; i++)
            {
                // Sous-maillage vide (ex. iris d'une expression aux yeux fermés) : un triangle dégénéré, invisible, le garde valide.
                if (_triangles[fixedSlots[i]].Count == 0 && _vertices.Count > 0) mesh.SetTriangles(Degenerate, i);
                else mesh.SetTriangles(_triangles[fixedSlots[i]], i);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Construit le maillage ; <paramref name="usedSlots"/> liste, dans l'ordre des sous-maillages, les emplacements non vides.</summary>
        public Mesh ToMesh(string name, List<int> usedSlots)
        {
            usedSlots.Clear();
            for (int s = 0; s < _triangles.Length; s++) if (_triangles[s].Count > 0) usedSlots.Add(s);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.subMeshCount = Mathf.Max(1, usedSlots.Count);
            for (int i = 0; i < usedSlots.Count; i++) mesh.SetTriangles(_triangles[usedSlots[i]], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
