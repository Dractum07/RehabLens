using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

namespace RehabLens.EditorTools
{
  /// <summary>
  ///   Compiles the player scripts for Android without building an APK, so code behind
  ///   <c>#if UNITY_ANDROID &amp;&amp; !UNITY_EDITOR</c> (e.g. CueSpeaker's TextToSpeech bridge) gets
  ///   type-checked without a phone. Headless:
  ///   Unity.exe -batchmode -projectPath . -executeMethod RehabLens.EditorTools.PlayerScriptCompileCheck.CompileAndroid -quit
  /// </summary>
  public static class PlayerScriptCompileCheck
  {
    [MenuItem("RehabLens/Check Android Player Scripts Compile")]
    private static void CompileFromMenu()
    {
      var ok = Compile();
      EditorUtility.DisplayDialog("Android player scripts", ok ? "Compiled without errors." : "Compilation failed; see the Console.", "OK");
    }

    public static void CompileAndroid()
    {
      EditorApplication.Exit(Compile() ? 0 : 1);
    }

    private static bool Compile()
    {
      var output = Path.Combine("Temp", "RehabLensPlayerScriptCheck");
      var settings = new ScriptCompilationSettings
      {
        target = BuildTarget.Android,
        group = BuildTargetGroup.Android,
        options = ScriptCompilationOptions.None,
      };
      var result = PlayerBuildInterface.CompilePlayerScripts(settings, output);
      var ok = result.assemblies != null && result.assemblies.Count > 0 && result.assemblies.Contains("Assembly-CSharp.dll");
      Debug.Log($"[{nameof(PlayerScriptCompileCheck)}] Android player scripts: {(ok ? "OK" : "FAILED")} ({result.assemblies?.Count ?? 0} assemblies)");
      return ok;
    }
  }
}
