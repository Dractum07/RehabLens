using System.IO;
using System.Linq;
using Mediapipe.Unity.Sample;
using Mediapipe.Unity.Sample.PoseLandmarkDetection;
using RehabLens.App;
using RehabLens.AR;
using RehabLens.Feedback;
using RehabLens.Pose;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace RehabLens.EditorTools
{
  /// <summary>
  ///   Generates the RehabLens app scene. Level 2 (LEVEL2_SETUP_GUIDE.md Steps 0-1): duplicates
  ///   the sample's AppSettings/Bootstrap for the AR path and assembles
  ///   Assets/Scenes/ARPoseTracking.unity from a copy of the verified Level 1 sample scene.
  ///   Levels 3-5: swaps the sample runner for RehabPoseLandmarkerRunner (same pipeline, but it
  ///   publishes landmarks), and adds the feedback overlay, voice cues and the app root
  ///   (RehabAppController), which builds every screen in code at runtime from the UI Theme. The
  ///   main canvas is switched to a portrait 1080x2400 reference (match 0.5). The original sample
  ///   scene/assets are only read, never modified.
  ///
  ///   Differences from the guide's manual steps, on purpose:
  ///   - The sample's existing Main Camera becomes the XR Origin's camera (instead of a fresh
  ///     XR Origin camera), so the Main Canvas's Screen Space - Camera reference stays intact.
  ///   - No ARCameraBackground: the project's URP renderer has no AR background renderer
  ///     feature, and the MediaPipe Screen already displays the same AR texture the landmarks
  ///     are computed from.
  ///
  ///   Menu: RehabLens > Build AR Pose Tracking Scene. Headless:
  ///   Unity.exe -batchmode -projectPath . -executeMethod RehabLens.EditorTools.ArPoseSceneBuilder.BuildFromCommandLine -quit
  /// </summary>
  public static class ArPoseSceneBuilder
  {
    private const string SampleScenePath = "Assets/MediaPipeUnity/Samples/Scenes/Pose Landmark Detection/Pose Landmark Detection.unity";
    private const string SampleAppSettingsPath = "Assets/MediaPipeUnity/Samples/Scenes/AppSettings.asset";
    private const string SampleBootstrapPath = "Assets/MediaPipeUnity/Samples/Resources/Bootstrap.prefab";

    private const string ArAssetsFolder = "Assets/Settings/AR";
    private const string ArAppSettingsPath = ArAssetsFolder + "/ARCameraAppSettings.asset";
    private const string ArBootstrapPath = ArAssetsFolder + "/ARBootstrap.prefab";
    private const string ArScenePath = "Assets/Scenes/ARPoseTracking.unity";

    [MenuItem("RehabLens/Build AR Pose Tracking Scene")]
    private static void BuildFromMenu()
    {
      var exists = File.Exists(ArScenePath) || File.Exists(ArAppSettingsPath) || File.Exists(ArBootstrapPath);
      if (exists && !EditorUtility.DisplayDialog("Rebuild AR scene?",
            $"This overwrites {ArScenePath}, {ArAppSettingsPath} and {ArBootstrapPath}. Any manual edits to them will be lost.",
            "Overwrite", "Cancel"))
      {
        return;
      }

      if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
      {
        return;
      }

      Build();
      EditorUtility.DisplayDialog("AR scene built",
        $"Created {ArScenePath} and added it as the first scene in Build Settings.",
        "OK");
    }

    public static void BuildFromCommandLine()
    {
      try
      {
        Build();
        EditorApplication.Exit(0);
      }
      catch (System.Exception e)
      {
        Debug.LogException(e);
        EditorApplication.Exit(1);
      }
    }

    private static void Build()
    {
      ArRenderingSetup.Apply();
      var appSettings = CreateArAppSettings();
      var bootstrapPrefab = CreateArBootstrap(appSettings);
      BuildScene(bootstrapPrefab);
      AddSceneToBuildSettings();
      AssetDatabase.SaveAssets();
      Debug.Log($"[{nameof(ArPoseSceneBuilder)}] Built {ArScenePath}");
    }

    // Step 0 --------------------------------------------------------------------------------

    private static AppSettings CreateArAppSettings()
    {
      EnsureFolder(ArAssetsFolder);
      CopyAssetOverwriting(SampleAppSettingsPath, ArAppSettingsPath);

      var appSettings = AssetDatabase.LoadAssetAtPath<AppSettings>(ArAppSettingsPath);
      var so = new SerializedObject(appSettings);
      so.FindProperty("_defaultImageSource").intValue = (int)ImageSourceType.ArCamera;
      so.ApplyModifiedPropertiesWithoutUndo();
      EditorUtility.SetDirty(appSettings);
      return appSettings;
    }

    private static GameObject CreateArBootstrap(AppSettings appSettings)
    {
      CopyAssetOverwriting(SampleBootstrapPath, ArBootstrapPath);

      var root = PrefabUtility.LoadPrefabContents(ArBootstrapPath);
      try
      {
        var so = new SerializedObject(root.GetComponent<Bootstrap>());
        so.FindProperty("_appSettings").objectReferenceValue = appSettings;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, ArBootstrapPath);
      }
      finally
      {
        PrefabUtility.UnloadPrefabContents(root);
      }
      return AssetDatabase.LoadAssetAtPath<GameObject>(ArBootstrapPath);
    }

    // Step 1 + Levels 3-5 ---------------------------------------------------------------------

    private static void BuildScene(GameObject bootstrapPrefab)
    {
      CopyAssetOverwriting(SampleScenePath, ArScenePath);
      var scene = EditorSceneManager.OpenScene(ArScenePath, OpenSceneMode.Single);

      var runner = ReplaceSampleRunner(bootstrapPrefab, out var screen, out var annotationLayer);

      var cameraObj = GameObject.FindWithTag("MainCamera");
      if (cameraObj == null)
      {
        throw new System.InvalidOperationException("Main Camera is missing in the copied sample scene.");
      }

      // AR Session, saved disabled: ExercisePipeline enables it only on the exercise screen, so
      // the camera isn't held open on Home/History.
      var arSessionObj = new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));
      var arSession = arSessionObj.GetComponent<ARSession>();
      arSession.enabled = false;

      // XR Origin, re-using the sample's Main Camera (the Main Canvas renders through it).
      var origin = new GameObject("XR Origin", typeof(XROrigin));
      var offset = new GameObject("Camera Offset");
      offset.transform.SetParent(origin.transform, false);
      cameraObj.transform.SetParent(offset.transform, true);

      var xrOrigin = origin.GetComponent<XROrigin>();
      xrOrigin.Camera = cameraObj.GetComponent<Camera>();
      xrOrigin.CameraFloorOffsetObject = offset;

      var cameraManager = cameraObj.AddComponent<ARCameraManager>();
      cameraManager.requestedFacingDirection = CameraFacingDirection.World;

      var registrar = origin.AddComponent<ArImageSourceRegistrar>();
      SetField(registrar, "_arCameraManager", cameraManager);

      var canvas = screen.GetComponentInParent<Canvas>().rootCanvas;
      HideSampleChrome(canvas, screen);

      // The sample's skeleton is 3D meshes/LineRenderers (not UI), so UI panels can't cover it;
      // RehabLens draws its own UI skeleton (SkeletonFeedbackGraphic) instead.
      annotationLayer.SetActive(false);

      // Fill the screen with the camera image (crop, don't letterbox): AutoFit "Expand" scales the
      // rotated preview until it covers its parent. The overlay is inside the same rect, so the
      // landmark mapping stays exact whatever gets cropped.
      var autoFit = screen.GetComponent<Mediapipe.Unity.AutoFit>();
      if (autoFit != null)
      {
        var fitSo = new SerializedObject(autoFit);
        fitSo.FindProperty("_fitMode").enumValueIndex = (int)Mediapipe.Unity.AutoFit.FitMode.Expand;
        fitSo.ApplyModifiedPropertiesWithoutUndo();
      }

      var overlay = BuildOverlay(screen);
      var pipeline = BuildPipeline(runner, arSession, registrar, screen, overlay);
      BuildApp(canvas, pipeline, overlay);

      EditorSceneManager.MarkSceneDirty(scene);
      EditorSceneManager.SaveScene(scene);
    }

    private static RehabPoseLandmarkerRunner ReplaceSampleRunner(GameObject bootstrapPrefab, out Mediapipe.Unity.Screen screen, out GameObject annotationLayer)
    {
      var sampleRunner = Object.FindFirstObjectByType<PoseLandmarkerRunner>();
      if (sampleRunner == null)
      {
        throw new System.InvalidOperationException("PoseLandmarkerRunner not found in the copied sample scene.");
      }
      var sampleSo = new SerializedObject(sampleRunner);
      screen = sampleSo.FindProperty("screen").objectReferenceValue as Mediapipe.Unity.Screen;
      var annotationController = sampleSo.FindProperty("_poseLandmarkerResultAnnotationController").objectReferenceValue as Component;
      var runningMode = sampleSo.FindProperty("runningMode").intValue;
      if (screen == null || annotationController == null)
      {
        throw new System.InvalidOperationException("The sample runner's Screen or annotation controller reference is missing.");
      }

      var solution = sampleRunner.gameObject;
      Object.DestroyImmediate(sampleRunner);
      var runner = solution.AddComponent<RehabPoseLandmarkerRunner>();
      var so = new SerializedObject(runner);
      so.FindProperty("screen").objectReferenceValue = screen;
      so.FindProperty("_bootstrapPrefab").objectReferenceValue = bootstrapPrefab;
      so.FindProperty("runningMode").intValue = runningMode;
      so.ApplyModifiedPropertiesWithoutUndo();
      annotationLayer = annotationController.gameObject;
      return runner;
    }

    /// <summary>
    ///   The sample's header/footer hold its title and modal buttons (config window etc.). Those
    ///   buttons pause the runner and the config window looks up the sample's PoseLandmarkerRunner
    ///   type, which this scene no longer has, so they're switched off; RehabLens has its own UI.
    /// </summary>
    private static void HideSampleChrome(Canvas canvas, Mediapipe.Unity.Screen screen)
    {
      foreach (var button in canvas.GetComponentsInChildren<Mediapipe.Unity.Sample.UI.ModalButton>(true))
      {
        button.gameObject.SetActive(false);
      }
      foreach (var name in new[] { "Header", "Footer" })
      {
        var chrome = canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        if (chrome != null && !screen.transform.IsChildOf(chrome))
        {
          chrome.gameObject.SetActive(false);
        }
      }
    }

    private static ExercisePipeline BuildPipeline(RehabPoseLandmarkerRunner runner, ARSession arSession, ArImageSourceRegistrar registrar,
      Mediapipe.Unity.Screen screen, SkeletonFeedbackGraphic overlay)
    {
      var go = new GameObject("Exercise Pipeline", typeof(ExercisePipeline));
      var pipeline = go.GetComponent<ExercisePipeline>();
      SetField(pipeline, "_runner", runner);
      SetField(pipeline, "_arSession", arSession);
      SetField(pipeline, "_arSource", registrar);
      SetField(pipeline, "_screen", screen);
      SetField(pipeline, "_overlay", overlay);
      return pipeline;
    }

    private static SkeletonFeedbackGraphic BuildOverlay(Mediapipe.Unity.Screen screen)
    {
      var go = new GameObject("RehabLens Feedback Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkeletonFeedbackGraphic));
      go.layer = screen.gameObject.layer;
      go.transform.SetParent(screen.transform, false);
      go.transform.SetAsLastSibling();
      Stretch(go);
      return go.GetComponent<SkeletonFeedbackGraphic>();
    }

    private static void BuildApp(Canvas canvas, ExercisePipeline pipeline, SkeletonFeedbackGraphic overlay)
    {
      ConfigureCanvas(canvas);
      var uiRoot = new GameObject("RehabLens UI", typeof(RectTransform));
      uiRoot.layer = canvas.gameObject.layer;
      uiRoot.transform.SetParent(canvas.transform, false);
      uiRoot.transform.SetAsLastSibling();
      Stretch(uiRoot);

      var app = new GameObject("RehabLens App", typeof(RehabAppController), typeof(CueSpeaker), typeof(FeedbackAudio), typeof(DebugOverlay),
        typeof(VoiceCommands));
      var controller = app.GetComponent<RehabAppController>();
      SetField(controller, "_pipeline", pipeline);
      SetField(controller, "_catalog", DefaultExercises.EnsureAssets(overwrite: false));
      SetField(controller, "_overlay", overlay);
      SetField(controller, "_speaker", app.GetComponent<CueSpeaker>());
      SetField(controller, "_audio", app.GetComponent<FeedbackAudio>());
      SetField(controller, "_debug", app.GetComponent<DebugOverlay>());
      SetField(controller, "_theme", UiAssetsSetup.EnsureTheme());
      SetField(controller, "_uiRoot", uiRoot.transform);
    }

    /// <summary>Portrait reference 1080x2400, matching width and height equally, so layouts hold on phones and tablets.</summary>
    private static void ConfigureCanvas(Canvas canvas)
    {
      var scaler = canvas.GetComponent<CanvasScaler>();
      if (scaler == null)
      {
        scaler = canvas.gameObject.AddComponent<CanvasScaler>();
      }
      scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
      scaler.referenceResolution = new Vector2(1080f, 2400f);
      scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
      scaler.matchWidthOrHeight = 0.5f;
      scaler.referencePixelsPerUnit = 100f;
      EditorUtility.SetDirty(scaler);
    }

    private static void AddSceneToBuildSettings()
    {
      var scenes = EditorBuildSettings.scenes.Where(s => s.path != ArScenePath).ToList();
      scenes.Insert(0, new EditorBuildSettingsScene(ArScenePath, true));
      EditorBuildSettings.scenes = scenes.ToArray();
    }

    // Helpers ---------------------------------------------------------------------------------

    private static void Stretch(GameObject go) => SetAnchors(go, Vector2.zero, Vector2.one);

    private static void SetAnchors(GameObject go, Vector2 min, Vector2 max)
    {
      var rect = (RectTransform)go.transform;
      rect.anchorMin = min;
      rect.anchorMax = max;
      rect.offsetMin = Vector2.zero;
      rect.offsetMax = Vector2.zero;
    }

    private static void SetField(Object target, string field, Object value)
    {
      var so = new SerializedObject(target);
      var prop = so.FindProperty(field) ?? throw new System.MissingFieldException(target.GetType().Name, field);
      prop.objectReferenceValue = value;
      so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CopyAssetOverwriting(string from, string to)
    {
      if (File.Exists(to))
      {
        AssetDatabase.DeleteAsset(to);
      }
      if (!AssetDatabase.CopyAsset(from, to))
      {
        throw new IOException($"Failed to copy {from} to {to}");
      }
    }

    private static void EnsureFolder(string path)
    {
      if (!AssetDatabase.IsValidFolder(path))
      {
        var parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
      }
    }
  }
}
