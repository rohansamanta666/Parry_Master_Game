using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Release Web build of the fight (menu: Tools > Build Web Release; batch mode: -executeMethod WebBuild.Build).
// Output: Builds/Web with index.html, Build/ and TemplateData/, ready for static hosting such as GitHub Pages.
// Gzip + Decompression Fallback: the build decompresses itself in the browser, so the host does not need
// to send Content-Encoding headers (GitHub Pages cannot be configured to).
public static class WebBuild
{
    const string OutputFolder = "Builds/Web";
    const string ArenaScene = "Assets/Scenes/Arena.unity";

    [MenuItem("Tools/Build Web Release")]
    public static void Build()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.defaultWebScreenWidth = 960;  // 16:9, like the camera view the arena is laid out for
        PlayerSettings.defaultWebScreenHeight = 540;

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ArenaScene },  // Arena is the first (and only) scene
            locationPathName = OutputFolder,
            target = BuildTarget.WebGL,
            options = BuildOptions.None     // release: not a development build
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        Debug.Log($"WebBuild: {summary.result}, {summary.totalSize / (1024f * 1024f):F1} MB, " +
                  $"{summary.totalErrors} errors, {summary.totalTime.TotalSeconds:F0} s -> {OutputFolder}");

        if (Application.isBatchMode)
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
