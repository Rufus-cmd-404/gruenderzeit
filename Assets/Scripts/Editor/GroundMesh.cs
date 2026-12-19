using System.Collections.Generic;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>Flache Bodenstücke (Straßen, Gehwege, Markierungen), zu einem Mesh zusammengefasst.</summary>
    public sealed class GroundMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int> triangles = new List<int>();

        static Vector3 At(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        static Vector2 Right(Vector2 dir) => new Vector2(dir.y, -dir.x);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>Streifen von a nach b, seitlich um offset nach rechts verschoben.</summary>
        public void Strip(Vector2 a, Vector2 b, float width, float y, float offset = 0f)
        {
            Vector2 r = Right((b - a).normalized);
            Vector2 left = r * (offset - width / 2f), right = r * (offset + width / 2f);
            Quad(At(a + left, y), At(b + left, y), At(b + right, y), At(a + right, y));
        }

        /// <summary>Wie Strip, aber mit sichtbaren Seiten bis zum Boden (Bordstein).</summary>
        public void Kerb(Vector2 a, Vector2 b, float width, float height, float offset)
        {
            Strip(a, b, width, height, offset);
            Vector2 r = Right((b - a).normalized);
            Vector2 left = r * (offset - width / 2f), right = r * (offset + width / 2f);
            Quad(At(b + left, 0f), At(b + left, height), At(a + left, height), At(a + left, 0f));
            Quad(At(a + right, 0f), At(a + right, height), At(b + right, height), At(b + right, 0f));
        }

        public void Disc(Vector2 center, float radius, float y)
        {
            const int steps = 32;
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps, b = (i + 1) * Mathf.PI * 2f / steps;
                int n = vertices.Count;
                vertices.Add(At(center, y));
                vertices.Add(At(center + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius, y));
                vertices.Add(At(center + new Vector2(Mathf.Sin(b), Mathf.Cos(b)) * radius, y));
                triangles.AddRange(new[] { n, n + 1, n + 2 });
            }
        }

        public GameObject Build(string name, Transform parent, Material material, bool collider)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }
}
