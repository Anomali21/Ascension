using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Construit l'exécutable Windows (VR via OpenXR : le casque prend le relais au lancement).
// Menu : Ascension > Build Windows (VR)   |   Ligne de commande : -executeMethod WindowsBuilder.Build
public static class WindowsBuilder
{
    const string OutputPath = "Builds/Windows/Ascension.exe";

    [MenuItem("Ascension/Build Windows (VR)")]
    public static void Build()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[WindowsBuilder] Résultat : {report.summary.result}, {report.summary.totalErrors} erreur(s), sortie : {OutputPath}");

        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
