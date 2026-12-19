using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Gruenderzeit.EditorTools
{
    /// <summary>
    /// Rendert Ansichten der Testszene als PNG (zur Kontrolle ohne Spielstart).
    /// Batchmode (ohne -nographics): -executeMethod Gruenderzeit.EditorTools.SceneScreenshot.Capture
    ///   -shots "name:x,y,z:lx,ly,lz;name2:..." -outDir Pfad
    /// </summary>
    public static class SceneScreenshot
    {
        public static void Capture()
        {
            string shots = Arg("-shots"), outDir = Arg("-outDir") ?? "Screenshots";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/Scenes/TestGround.unity");
            var go = new GameObject("ScreenshotCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render(); // Aufwärmbild: das erste Bild hat noch keine fertige Beleuchtung
            foreach (var shot in shots.Split(';'))
            {
                var p = shot.Split(':');
                go.transform.position = Vec(p[1]);
                go.transform.LookAt(Vec(p[2]));
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                File.WriteAllBytes(Path.Combine(outDir, p[0] + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            RenderTexture.active = null;
            EditorApplication.Exit(0);
        }

        static Vector3 Vec(string s)
        {
            var v = s.Split(',');
            float F(int i) => float.Parse(v[i], CultureInfo.InvariantCulture);
            return new Vector3(F(0), F(1), F(2));
        }

        static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
