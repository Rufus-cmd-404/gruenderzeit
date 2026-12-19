using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>
    /// Rendert Prefabs als Kacheln mit Maßen zur Auswahl. Batchmode (ohne -nographics):
    /// -executeMethod Gruenderzeit.EditorTools.PrefabPreview.Run -folder Assets/ThirdParty/X -outDir Pfad
    /// </summary>
    public static class PrefabPreview
    {
        public static void Run()
        {
            var args = System.Environment.GetCommandLineArgs();
            string Arg(string n) => args[System.Array.IndexOf(args, n) + 1];
            string outDir = Arg("-outDir");
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.7f);
            cam.fieldOfView = 35f;
            cam.farClipPlane = 2000f;
            var rt = new RenderTexture(320, 240, 24);
            cam.targetTexture = rt;
            cam.Render();

            var lines = new List<string>();
            int n = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", Arg("-folder").Split(';')).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
            {
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var renderers = go.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var b = renderers[0].bounds;
                    foreach (var r in renderers) b.Encapsulate(r.bounds);
                    float dist = b.extents.magnitude / Mathf.Sin(17f * Mathf.Deg2Rad);
                    cam.transform.position = b.center + new Vector3(0.7f, 0.45f, -1f).normalized * dist;
                    cam.transform.LookAt(b.center);
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    File.WriteAllBytes($"{outDir}/{n:000}.png", tex.EncodeToPNG());
                    int tris = go.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).Sum(f => (int)(f.sharedMesh.GetIndexCount(0) / 3));
                    var shaders = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.shader.name).Distinct();
                    lines.Add($"{n:000}\t{Path.GetFileNameWithoutExtension(path)}\t{b.size.x:0.0}x{b.size.y:0.0}x{b.size.z:0.0}\tmin {b.min.x:0.0},{b.min.y:0.0},{b.min.z:0.0}\t{tris}\t{string.Join(",", shaders)}\tcol:{go.GetComponentsInChildren<Collider>().Length}\t{path}");
                    n++;
                }
                Object.DestroyImmediate(go);
            }
            File.WriteAllLines(outDir + "/index.tsv", lines);
            EditorApplication.Exit(0);
        }
    }
}
