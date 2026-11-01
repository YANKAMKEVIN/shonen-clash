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
