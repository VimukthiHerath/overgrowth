using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Makes the project a shippable game: puts the real level in the build, sets the product details and window, and builds a
// Windows player into Build/Windows (ignored by git). Run Tools/Build - Prepare Game first, then Tools/Build - Windows Player.
public static class BuildGame
{
    const string ScenePath = "Assets/_Project/Scenes/Greybox.unity";
    const string OutputDir = "Build/Windows";
    const string ExeName = "Overgrowth.exe";

    [MenuItem("Tools/Build - Prepare Game")]
    public static void Prepare()
    {
        // The build used to contain only the template's SampleScene, so the game itself was not in it.
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.productName = "OVERGROWTH";
        PlayerSettings.companyName = "SE3032 Group";
        PlayerSettings.bundleVersion = "1.0";
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        PlayerSettings.defaultIsNativeResolution = true;
        PlayerSettings.SplashScreen.show = false;   // go straight to the title screen
        PlayerSettings.visibleInBackground = true;

        AssetDatabase.SaveAssets();
        Debug.Log("BuildGame: build list is " + EditorBuildSettings.scenes.Length + " scene (" + ScenePath + "), product OVERGROWTH 1.0.");
    }

    [MenuItem("Tools/Build - Windows Player")]
    public static void Build()
    {
        Prepare();
        Directory.CreateDirectory(OutputDir);
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(OutputDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary s = report.summary;
        Debug.Log($"BuildGame: {s.result}, {s.totalErrors} errors, {s.totalWarnings} warnings, {s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:F0} s -> {s.outputPath}");
    }
}
