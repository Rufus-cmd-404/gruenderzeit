using System.Collections;
using System.Globalization;
using System.IO;
using Gruenderzeit.Gameplay;
using UnityEngine;

namespace Gruenderzeit.UI
{
    /// <summary>
    /// Prüfwerkzeug für die gebaute EXE: Gruenderzeit.exe -autoshot Ordner [-shots "name:x,z,yaw;..."]
    /// Fotografiert Ansichten, Handy und Menü samt UI und beendet das Spiel. Ohne -autoshot inaktiv.
    /// </summary>
    public sealed class AutoCapture : MonoBehaviour
    {
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string dir = Arg("-autoshot");
            if (dir == null) return;
            Application.runInBackground = true;
            new GameObject("AutoCapture").AddComponent<AutoCapture>().dir = dir;
        }

        static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            var game = GameManager.Instance;
            var player = FindFirstObjectByType<PlayerController>();
            yield return new WaitForSeconds(2f);
            yield return Shot("start");
            foreach (var shot in (Arg("-shots") ?? "").Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var p = shot.Split(':');
                var v = System.Array.ConvertAll(p[1].Split(','), s => float.Parse(s, CultureInfo.InvariantCulture));
                player.Teleport(new Vector3(v[0], 0.1f, v[1]), v[2]);
                yield return new WaitForSeconds(0.5f);
                yield return Shot(p[0]);
            }
            game.Show(game.Sim.AcceptJob(game.Sim.State.Jobs.Offers[0].Id));
            game.SetPhoneOpen(true);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("phone");
            game.SetPaused(true);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("menu");
            game.SetPaused(false);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autohall") >= 0) yield return Hall(game, player);
            Application.Quit();
        }

        /// <summary>Kauft die Halle und fotografiert sie vor und nach der Renovierung.</summary>
        IEnumerator Hall(GameManager game, PlayerController player)
        {
            const string id = "hall_first";
            player.Teleport(new Vector3(1f, 0.1f, -17f), 170f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("hall_sale");
            game.Sim.State.Finance.Earn(1000000, "reason.job", "test", game.Sim.State.Clock);
            game.Show(game.Sim.BuyProperty(id));
            player.Teleport(new Vector3(0f, 0.1f, -25f), 180f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("hall_old");
            foreach (var w in game.Data.Properties.Find(id).Work)
                for (int i = 0; i < w.Count; i++) game.Sim.Work(id, w.Kind, i, w.ToolId, w.Seconds);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("hall_new");
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }
    }
}
