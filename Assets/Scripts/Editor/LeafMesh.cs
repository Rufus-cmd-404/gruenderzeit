using System.Collections.Generic;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>Halme und Blätter als echtes Mesh: Gras, Schilfstauden, Hecken. Mehrere Grüntöne als Submeshes.</summary>
    public sealed class LeafMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<int>[] triangles;

        public LeafMesh(int tones)
        {
            triangles = new List<int>[tones];
            for (int i = 0; i < tones; i++) triangles[i] = new List<int>();
        }

        int Add(Vector3 p, Vector3 n)
        {
            vertices.Add(p);
            normals.Add(n.normalized);
            return vertices.Count - 1;
        }

        /// <summary>Gebogener Halm mit Spitze. out: waagerechte Neigungsrichtung.</summary>
        public void Blade(Vector3 foot, Vector3 lean, float height, float width, float bend, int tone)
        {
            Vector3 side = Vector3.Cross(Vector3.up, lean).normalized * width / 2f, n = Vector3.up * 1.5f - lean * 0.4f;
            Vector3 mid = foot + Vector3.up * height * 0.6f + lean * bend * 0.35f, tip = foot + Vector3.up * height + lean * bend;
            int a = Add(foot - side, n), b = Add(foot + side, n), c = Add(mid - side * 0.8f, n), d = Add(mid + side * 0.8f, n), e = Add(tip, n);
            triangles[tone].AddRange(new[] { a, c, b, b, c, d, c, e, d });
        }

        public void Tuft(System.Random random, Vector3 center, int blades, float height, float radius, float width, int tones)
        {
            for (int i = 0; i < blades; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f, r = (float)random.NextDouble();
                var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                float h = height * (0.6f + 0.5f * (float)random.NextDouble());
                Blade(center + dir * r * radius, dir, h, width, h * (0.15f + 0.6f * r), random.Next(tones));
            }
        }

        /// <summary>Blatt als Raute, normal: Richtung nach außen.</summary>
        public void Leaf(Vector3 center, Vector3 normal, Vector3 direction, float length, int tone)
        {
            Vector3 side = Vector3.Cross(normal, direction).normalized * length * 0.28f, along = direction.normalized * length / 2f;
            int a = Add(center - along, normal), b = Add(center - side, normal), c = Add(center + along, normal), d = Add(center + side, normal);
            triangles[tone].AddRange(new[] { a, b, c, a, c, d });
        }

        public GameObject Build(string name, Transform parent, Material[] materials, bool shadows)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = triangles.Length };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
