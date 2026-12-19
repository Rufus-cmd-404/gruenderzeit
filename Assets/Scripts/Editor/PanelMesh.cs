using System.Collections.Generic;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>
    /// Baut flache Bedienteile (Blenden, Knöpfe, Ringe, Skalenstriche) zu einem Mesh zusammen.
    /// Achsen der Blende: x nach rechts, y nach oben, z vom Betrachter weg. "front" ist also meist negativ.
    /// </summary>
    public sealed class PanelMesh
    {
        const int CornerSteps = 8;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int> triangles = new List<int>();

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>Umriss eines abgerundeten Rechtecks im Uhrzeigersinn.</summary>
        static Vector3[] Outline(float x, float y, float w, float h, float r, float z)
        {
            r = Mathf.Max(0f, Mathf.Min(r, Mathf.Min(w, h) / 2f));
            var points = new List<Vector3>();
            for (int corner = 0; corner < 4; corner++) // oben rechts, unten rechts, unten links, oben links
            {
                float cx = x + (corner < 2 ? 1 : -1) * (w / 2f - r), cy = y + (corner == 0 || corner == 3 ? 1 : -1) * (h / 2f - r);
                for (int s = 0; s <= CornerSteps; s++)
                {
                    float a = (corner * 90f + 90f * s / CornerSteps) * Mathf.Deg2Rad;
                    points.Add(new Vector3(cx + Mathf.Sin(a) * r, cy + Mathf.Cos(a) * r, z));
                }
            }
            return points.ToArray();
        }

        void Band(Vector3[] front, Vector3[] back)
        {
            for (int i = 0; i < front.Length; i++)
            {
                int n = (i + 1) % front.Length;
                Quad(front[i], back[i], back[n], front[n]);
            }
        }

        /// <summary>Platte mit runden Ecken und Fase.</summary>
        public PanelMesh Plate(float x, float y, float w, float h, float radius, float front, float back, float bevel = 0.0015f)
        {
            var rim = Outline(x, y, w, h, radius, front + bevel);
            var face = Outline(x, y, w - 2 * bevel, h - 2 * bevel, radius - bevel, front);
            Band(rim, Outline(x, y, w, h, radius, back));
            Band(face, rim);
            var center = new Vector3(x, y, front);
            for (int i = 0; i < face.Length; i++) Quad(center, face[i], face[(i + 1) % face.Length], center);
            return this;
        }

        public PanelMesh Disc(float x, float y, float r, float front, float back, float bevel = 0.0015f) =>
            Plate(x, y, 2 * r, 2 * r, r, front, back, bevel);

        /// <summary>Rahmen: außen w x h, Stegbreite t.</summary>
        public PanelMesh Frame(float x, float y, float w, float h, float radius, float t, float front, float back)
        {
            var outer = Outline(x, y, w, h, radius, front);
            var inner = Outline(x, y, w - 2 * t, h - 2 * t, radius - t, front);
            Band(outer, Outline(x, y, w, h, radius, back));
            Band(inner, outer);
            Band(Outline(x, y, w - 2 * t, h - 2 * t, radius - t, back), inner); // Innenwand zeigt nach innen
            return this;
        }

        public PanelMesh Ring(float x, float y, float r, float t, float front, float back) => Frame(x, y, 2 * r, 2 * r, r, t, front, back);

        /// <summary>Strich auf einer Skala. angle: Grad im Uhrzeigersinn, 0 = oben.</summary>
        public PanelMesh Tick(float x, float y, float angle, float from, float to, float width, float z)
        {
            var q = Quaternion.Euler(0f, 0f, -angle);
            var c = new Vector3(x, y, z);
            Quad(c + q * new Vector3(-width / 2, from), c + q * new Vector3(-width / 2, to), c + q * new Vector3(width / 2, to), c + q * new Vector3(width / 2, from));
            return this;
        }

        public PanelMesh Scale(float x, float y, float sweep, int parts, int majorEvery, float outer, float z)
        {
            for (int i = 0; i <= parts; i++)
            {
                bool major = i % majorEvery == 0;
                Tick(x, y, Mathf.Lerp(-sweep, sweep, i / (float)parts), outer * (major ? 0.82f : 0.9f), outer, major ? 0.0018f : 0.0009f, z);
            }
            return this;
        }

        public GameObject Build(string name, Transform parent, Material material)
        {
            var mesh = new Mesh { name = name };
            mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
