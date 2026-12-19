using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>
    /// Löst beim Import das Lenkrad aus dem Karosserie-Mesh des Transporters. Ergebnis: eigenes Objekt "SteeringWheel",
    /// Drehpunkt in der Mitte, lokale Z-Achse entlang der Lenksäule zum Fahrer. Positive Z-Drehung = nach rechts.
    /// </summary>
    public sealed class TransporterPostprocessor : AssetPostprocessor
    {
        const string ModelPath = "Assets/Models/Vehicles/Transporter.fbx";

        public override uint GetVersion() => 1;

        void OnPostprocessModel(GameObject root)
        {
            if (assetPath != ModelPath) return;
            var filter = root.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f => f.name == "Body");
            if (filter == null) { Debug.LogError("[Gruenderzeit] Transporter: Body fehlt"); return; }
            var body = filter.sharedMesh;
            var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
            var subs = Enumerable.Range(0, body.subMeshCount)
                .Where(i => i < materials.Length && materials[i] != null && materials[i].name.StartsWith("Lenkrad")).ToArray();
            if (subs.Length == 0) { Debug.LogError("[Gruenderzeit] Transporter: kein Lenkrad-Material"); return; }

            var vertices = body.vertices;
            var normals = body.normals;
            var used = subs.SelectMany(s => body.GetTriangles(s)).Distinct().ToArray();
            var bounds = new Bounds(vertices[used[0]], Vector3.zero);
            foreach (int v in used) bounds.Encapsulate(vertices[v]);
            Vector3 center = bounds.center;

            Vector3 axis = filter.transform.TransformDirection(FlatAxis(used.Select(v => vertices[v] - center).ToArray()));
            axis.x = 0f; // die Lenksäule steht nicht schräg zur Seite
            if (axis.y < 0f) axis = -axis;
            axis = filter.transform.InverseTransformDirection(axis.normalized);
            Vector3 up = Vector3.Cross(axis, filter.transform.InverseTransformDirection(Vector3.right));
            var rotation = Quaternion.LookRotation(axis, up);
            var inverse = Quaternion.Inverse(rotation);

            var map = new Dictionary<int, int>();
            for (int i = 0; i < used.Length; i++) map[used[i]] = i;
            var mesh = new Mesh { name = "SteeringWheel" };
            mesh.indexFormat = used.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = used.Select(v => inverse * (vertices[v] - center)).ToArray();
            if (normals.Length == vertices.Length) mesh.normals = used.Select(v => inverse * normals[v]).ToArray();
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++)
            {
                mesh.SetTriangles(body.GetTriangles(subs[i]).Select(v => map[v]).ToArray(), i);
                body.SetTriangles(new int[0], subs[i]);
            }
            mesh.RecalculateBounds();

            var wheel = new GameObject("SteeringWheel");
            wheel.transform.SetParent(filter.transform, false);
            wheel.transform.localPosition = center;
            wheel.transform.localRotation = rotation;
            wheel.AddComponent<MeshFilter>().sharedMesh = mesh;
            wheel.AddComponent<MeshRenderer>().sharedMaterials = subs.Select(s => materials[s]).ToArray();
            context.AddObjectToAsset("SteeringWheelMesh", mesh);
            Debug.Log($"[Gruenderzeit] Lenkrad: {used.Length} Punkte, Größe {mesh.bounds.size:F3}, Mitte {wheel.transform.position:F3}, Achse {wheel.transform.forward:F3}");
        }

        /// <summary>Richtung der geringsten Ausdehnung: Potenziteration auf (Spur * E - Kovarianz).</summary>
        static Vector3 FlatAxis(Vector3[] points)
        {
            float xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0;
            foreach (var p in points)
            {
                xx += p.x * p.x; yy += p.y * p.y; zz += p.z * p.z;
                xy += p.x * p.y; xz += p.x * p.z; yz += p.y * p.z;
            }
            float trace = xx + yy + zz;
            var axis = new Vector3(0.3f, 0.5f, 0.8f).normalized;
            for (int i = 0; i < 200; i++)
                axis = new Vector3(
                    (trace - xx) * axis.x - xy * axis.y - xz * axis.z,
                    -xy * axis.x + (trace - yy) * axis.y - yz * axis.z,
                    -xz * axis.x - yz * axis.y + (trace - zz) * axis.z).normalized;
            return axis;
        }
    }
}
