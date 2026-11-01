using System.Collections.Generic;
using UnityEngine;

namespace ShonenClash.Game.Art
{
    /// <summary>
    /// Maillages générés par code (lisibles, donc combinables). Les primitives Unity ne sont pas utilisées pour
    /// ne dépendre ni de leur lisibilité en build ni de GameObjects jetables. Chaque maillage est mis en cache.
    /// Tailles : Cube de côté 1 centré ; Sphere de diamètre 1 centrée ; Frustum/Cone/Cylinder de diamètre 1 (à la base)
    /// et de hauteur 1 posés sur y = 0 ; Crystal de largeur 1 et de hauteur 1 posé sur y = 0.
    /// </summary>
    public static class ArtMeshes
    {
        static Mesh _cube, _sphere, _cone, _cylinder, _quad, _crystal;

        public static Mesh Cube() { if (_cube == null) _cube = BuildCube(); return _cube; }
        public static Mesh Sphere() { if (_sphere == null) _sphere = BuildSphere(14, 9); return _sphere; }
        public static Mesh Cone() { if (_cone == null) _cone = BuildFrustum(0.5f, 0f, 14, true, false, "ArtCone"); return _cone; }
        public static Mesh Cylinder() { if (_cylinder == null) _cylinder = BuildFrustum(0.5f, 0.5f, 14, true, true, "ArtCylinder"); return _cylinder; }
        /// <summary>Pyramide à 4 pans (toit de pagode) : à tourner de 45° pour aligner les arêtes sur les axes.</summary>
        public static Mesh Pyramid() { return BuildFrustumCached(ref _pyramid, 0.5f, 0f, 4, "ArtPyramid"); }
        static Mesh _pyramid;
        /// <summary>Cristal facetté à 5 pans (deux pointes), ombrage plat.</summary>
        public static Mesh Crystal() { if (_crystal == null) _crystal = BuildCrystal(5, 0.3f); return _crystal; }
        /// <summary>Quad face à -Z (comme le Quad d'Unity), 1 x 1, centré, UV 0..1.</summary>
        public static Mesh Quad() { if (_quad == null) _quad = BuildQuad(); return _quad; }

        static Mesh BuildFrustumCached(ref Mesh cache, float rb, float rt, int seg, string name)
        {
            if (cache == null) cache = BuildFrustum(rb, rt, seg, true, false, name);
            return cache;
        }

        // ------------------------------------------------------------------ Construction

        sealed class Data
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            public int Add(Vector3 p, Vector3 n, Vector2 uv)
            {
                V.Add(p); N.Add(n); UV.Add(uv);
                return V.Count - 1;
            }

            public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

            /// <summary>Corrige l'orientation de chaque triangle d'après les normales de sommet (face avant = côté de la normale).</summary>
            public Mesh ToMesh(string name)
            {
                for (int i = 0; i < T.Count; i += 3)
                {
                    Vector3 p0 = V[T[i]], p1 = V[T[i + 1]], p2 = V[T[i + 2]];
                    Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
                    Vector3 avg = N[T[i]] + N[T[i + 1]] + N[T[i + 2]];
                    if (Vector3.Dot(n, avg) < 0f) { int tmp = T[i + 1]; T[i + 1] = T[i + 2]; T[i + 2] = tmp; }
                }
                var mesh = new Mesh { name = name };
                if (V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(V);
                mesh.SetNormals(N);
                mesh.SetUVs(0, UV);
                mesh.SetTriangles(T, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static Mesh BuildCube()
        {
            var d = new Data();
            Vector3[] normals = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (Vector3 n in normals)
            {
                // Deux axes tangents orthogonaux à la normale.
                Vector3 t = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 u = Vector3.Cross(n, t).normalized;
                Vector3 v = Vector3.Cross(n, u).normalized;
                Vector3 c = n * 0.5f;
                int a = d.Add(c - u * 0.5f - v * 0.5f, n, new Vector2(0, 0));
                int b = d.Add(c + u * 0.5f - v * 0.5f, n, new Vector2(1, 0));
                int cc = d.Add(c + u * 0.5f + v * 0.5f, n, new Vector2(1, 1));
                int e = d.Add(c - u * 0.5f + v * 0.5f, n, new Vector2(0, 1));
                d.Quad(a, b, cc, e);
            }
            return d.ToMesh("ArtCube");
        }

        static Mesh BuildSphere(int lon, int lat)
        {
            var d = new Data();
            for (int y = 0; y <= lat; y++)
            {
                float theta = Mathf.PI * y / lat;
                float st = Mathf.Sin(theta), ct = Mathf.Cos(theta);
                for (int x = 0; x <= lon; x++)
                {
                    float phi = 2f * Mathf.PI * x / lon;
                    var n = new Vector3(st * Mathf.Cos(phi), ct, st * Mathf.Sin(phi));
                    d.Add(n * 0.5f, n, new Vector2((float)x / lon, 1f - (float)y / lat));
                }
            }
            int row = lon + 1;
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * row + x;
                    d.Quad(a, a + 1, a + row + 1, a + row);
                }
            return d.ToMesh("ArtSphere");
        }

        /// <summary>Tronc de cône d'axe Y, de y = 0 (rayon rb) à y = 1 (rayon rt). Normales lisses sur le flanc.</summary>
        static Mesh BuildFrustum(float rb, float rt, int seg, bool capBottom, bool capTop, string name)
        {
            var d = new Data();
            float slope = rb - rt; // hauteur 1
            for (int i = 0; i <= seg; i++)
            {
                float a = 2f * Mathf.PI * i / seg;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                var n = new Vector3(c, slope, s).normalized;
                d.Add(new Vector3(c * rb, 0f, s * rb), n, new Vector2((float)i / seg, 0f));
                d.Add(new Vector3(c * rt, 1f, s * rt), n, new Vector2((float)i / seg, 1f));
            }
            for (int i = 0; i < seg; i++)
            {
                int a0 = i * 2;
                d.Quad(a0, a0 + 1, a0 + 3, a0 + 2);
            }
            if (capBottom && rb > 0f) AddCap(d, rb, 0f, Vector3.down, seg);
            if (capTop && rt > 0f) AddCap(d, rt, 1f, Vector3.up, seg);
            return d.ToMesh(name);
        }

        static void AddCap(Data d, float r, float y, Vector3 n, int seg)
        {
            int center = d.Add(new Vector3(0f, y, 0f), n, new Vector2(0.5f, 0.5f));
            int first = d.V.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = 2f * Mathf.PI * i / seg;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                d.Add(new Vector3(c * r, y, s * r), n, new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f));
            }
            for (int i = 0; i < seg; i++) d.Tri(center, first + i, first + i + 1);
        }

        /// <summary>Cristal : pointe basse en y = 0, anneau en y = mid, pointe haute en y = 1. Facettes à normales plates.</summary>
        static Mesh BuildCrystal(int sides, float mid)
        {
            var d = new Data();
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides;
                ring[i] = new Vector3(Mathf.Cos(a) * 0.5f, mid, Mathf.Sin(a) * 0.5f);
            }
            var top = new Vector3(0f, 1f, 0f);
            var bottom = new Vector3(0f, 0f, 0f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 p0 = ring[i], p1 = ring[(i + 1) % sides];
                Vector3 nt = Vector3.Cross(p1 - p0, top - p0).normalized;
                if (Vector3.Dot(nt, p0 + p1 - 2f * new Vector3(0, mid, 0)) < 0f) nt = -nt;
                int a = d.Add(p0, nt, new Vector2(0, 0));
                int b = d.Add(p1, nt, new Vector2(1, 0));
                int c = d.Add(top, nt, new Vector2(0.5f, 1));
                d.Tri(a, b, c);
                Vector3 nb = Vector3.Cross(p1 - p0, bottom - p0).normalized;
                if (Vector3.Dot(nb, p0 + p1 - 2f * new Vector3(0, mid, 0)) < 0f) nb = -nb;
                int a2 = d.Add(p0, nb, new Vector2(0, 0));
                int b2 = d.Add(p1, nb, new Vector2(1, 0));
                int c2 = d.Add(bottom, nb, new Vector2(0.5f, 0));
                d.Tri(a2, b2, c2);
            }
            return d.ToMesh("ArtCrystal");
        }

        static Mesh BuildQuad()
        {
            var d = new Data();
            Vector3 n = Vector3.back;
            int a = d.Add(new Vector3(-0.5f, -0.5f, 0f), n, new Vector2(0, 0));
            int b = d.Add(new Vector3(0.5f, -0.5f, 0f), n, new Vector2(1, 0));
            int c = d.Add(new Vector3(0.5f, 0.5f, 0f), n, new Vector2(1, 1));
            int e = d.Add(new Vector3(-0.5f, 0.5f, 0f), n, new Vector2(0, 1));
            d.Quad(a, b, c, e);
            return d.ToMesh("ArtQuad");
        }

        // ------------------------------------------------------------------ Maillages paramétrés (non mis en cache)

        /// <summary>Anneau plat horizontal (y = 0) de rayon intérieur et extérieur donnés, normales vers le haut.</summary>
        public static Mesh CreateAnnulus(float inner, float outer, int segments, string name = "ArtAnnulus")
        {
            var d = new Data();
            for (int i = 0; i <= segments; i++)
            {
                float a = 2f * Mathf.PI * i / segments;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float u = (float)i / segments;
                d.Add(new Vector3(c * inner, 0f, s * inner), Vector3.up, new Vector2(u, 0f));
                d.Add(new Vector3(c * outer, 0f, s * outer), Vector3.up, new Vector2(u, 1f));
            }
            for (int i = 0; i < segments; i++)
            {
                int a0 = i * 2;
                d.Quad(a0, a0 + 1, a0 + 3, a0 + 2);
            }
            return d.ToMesh(name);
        }

        /// <summary>
        /// Tube ouvert d'axe Z, de z = 0 à z = 1, rayon 0.5. UV.x = tour (0..1), UV.y = position le long de l'axe (0..1).
        /// Format attendu par le shader ShonenClash/EnergyBeam.
        /// </summary>
        public static Mesh CreateTube(int sides, string name = "ArtTube")
        {
            var d = new Data();
            for (int i = 0; i <= sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                var n = new Vector3(c, s, 0f);
                d.Add(new Vector3(c * 0.5f, s * 0.5f, 0f), n, new Vector2((float)i / sides, 0f));
                d.Add(new Vector3(c * 0.5f, s * 0.5f, 1f), n, new Vector2((float)i / sides, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int a0 = i * 2;
                d.Quad(a0, a0 + 1, a0 + 3, a0 + 2);
            }
            return d.ToMesh(name);
        }
    }
}
