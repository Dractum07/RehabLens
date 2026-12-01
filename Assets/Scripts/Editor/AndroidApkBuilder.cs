using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RehabLens.EditorTools
{
  /// <summary>
  ///   Headless APK build of the scenes enabled in Build Settings, to Builds/RehabLens.apk
  ///   (git-ignored). Install with: adb install -r Builds/RehabLens.apk
  ///   Unity.exe -batchmode -buildTarget Android -projectPath . -executeMethod RehabLens.EditorTools.AndroidApkBuilder.BuildFromCommandLine -quit
  /// </summary>
  public static class AndroidApkBuilder
  {
    public const string OutputPath = "Builds/RehabLens.apk";

    public static void BuildFromCommandLine()
    {
      var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
      var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
      {
        scenes = scenes,
        locationPathName = OutputPath,
        target = BuildTarget.Android,
        targetGroup = BuildTargetGroup.Android,
        options = BuildOptions.None,
      });
      var summary = report.summary;
      Debug.Log($"[{nameof(AndroidApkBuilder)}] {summary.result}: {OutputPath}, {summary.totalSize / (1024f * 1024f):0.0} MB, " +
        $"{summary.totalErrors} errors, {summary.totalTime:mm\\:ss}, scenes: {string.Join(", ", scenes)}");
      EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
  }
}
