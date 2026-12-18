using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>Batchmode: -executeMethod Gruenderzeit.EditorTools.BuildScript.BuildWindows</summary>
    public static class BuildScript
    {
        [MenuItem("Gründerzeit/Windows-Build erstellen")]
        public static void BuildWindows()
        {
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/Windows/Gruenderzeit.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[Gruenderzeit] Build {report.summary.result}: {options.locationPathName}");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
