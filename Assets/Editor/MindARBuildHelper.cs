using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class MindARBuildHelper
{
    [MenuItem("Tools/MindAR/Build WebGL (Brotli for Vercel)")]
    public static void BuildWebGLBrotli()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.template = "PROJECT:MindAR";

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/ZapparARScene.unity" },
            locationPathName = @"C:\Users\Candra Giri Kusuma J\Downloads\Builds",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[MindARBuildHelper] Build result: {report.summary.result}, errors: {report.summary.totalErrors}, warnings: {report.summary.totalWarnings}, time: {report.summary.totalTime}");
        if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode)
        {
            EditorApplication.Exit(1);
        }
    }
}
