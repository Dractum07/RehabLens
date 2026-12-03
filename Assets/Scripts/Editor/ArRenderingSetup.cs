using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;

namespace RehabLens.EditorTools
{
  /// <summary>
  ///   Fixes the "Waiting for the camera to start..." hang on ARCore phones. With Vulkan as the
  ///   Android graphics API under URP, ARCoreSessionSubsystem.Update throws every frame
  ///   ("ARCommandBufferSupportRendererFeature must be added to the current renderer") unless
  ///   that feature is on the renderer, so ARCore never produces a camera frame. This:
  ///   1. adds ARCommandBufferSupportRendererFeature to every URP renderer in the project, so
  ///      Vulkan works if it is ever used, and
  ///   2. puts OpenGLES3 first for Android (Vulkan second). GLES3 is ARCore's long-standing
  ///      path, and the MediaPipe GPU image path in RehabPoseLandmarkerRunner only runs on GLES3.
  ///   Run by ArPoseSceneBuilder, or via menu RehabLens > Fix AR Rendering Setup.
  /// </summary>
  public static class ArRenderingSetup
  {
    [MenuItem("RehabLens/Fix AR Rendering Setup")]
    private static void ApplyFromMenu()
    {
      Apply();
      EditorUtility.DisplayDialog("AR rendering setup", "Done. See the Console for what changed.", "OK");
    }

    public static void Apply()
    {
      EnsureCommandBufferFeature();
      EnsureAndroidGraphicsApis();
      EnsureLowLatencyAudio();
      AssetDatabase.SaveAssets();
    }

    /// <summary>Project Settings > Audio > DSP Buffer Size = Best latency (256), so rep ticks feel instant.</summary>
    private static void EnsureLowLatencyAudio()
    {
      var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
      if (assets == null || assets.Length == 0)
      {
        return;
      }
      var so = new SerializedObject(assets[0]);
      var buffer = so.FindProperty("m_DSPBufferSize");
      if (buffer != null && buffer.intValue != 256)
      {
        Debug.Log($"[{nameof(ArRenderingSetup)}] Audio DSP buffer {buffer.intValue} -> 256 (Best latency)");
        buffer.intValue = 256;
        so.ApplyModifiedPropertiesWithoutUndo();
      }
    }

    private static void EnsureCommandBufferFeature()
    {
      foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }))
      {
        var path = AssetDatabase.GUIDToAssetPath(guid);
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
        if (data == null || data.rendererFeatures.Any(f => f is ARCommandBufferSupportRendererFeature))
        {
          continue;
        }

        // Same steps as URP's renderer-data inspector "Add Renderer Feature" button: a sub-asset,
        // plus matching entries in m_RendererFeatures and m_RendererFeatureMap.
        var feature = ScriptableObject.CreateInstance<ARCommandBufferSupportRendererFeature>();
        feature.name = nameof(ARCommandBufferSupportRendererFeature);
        AssetDatabase.AddObjectToAsset(feature, data);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

        var so = new SerializedObject(data);
        var features = so.FindProperty("m_RendererFeatures");
        var map = so.FindProperty("m_RendererFeatureMap");
        features.arraySize++;
        features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
        map.arraySize++;
        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        Debug.Log($"[{nameof(ArRenderingSetup)}] Added {nameof(ARCommandBufferSupportRendererFeature)} to {path}");
      }
    }

    private static void EnsureAndroidGraphicsApis()
    {
      var wanted = new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan };
      var current = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
      if (!PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android) && current.SequenceEqual(wanted))
      {
        return;
      }
      PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
      PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, wanted);
      Debug.Log($"[{nameof(ArRenderingSetup)}] Android graphics APIs: {string.Join(", ", current)} -> {string.Join(", ", wanted)}");
    }
  }
}
