using System;
using System.Collections;
using Mediapipe.Unity.Sample;
using RehabLens.AR;
using RehabLens.Feedback;
using RehabLens.Pose;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace RehabLens.App
{
  /// <summary>Where camera start-up is, for the session screen's designed states.</summary>
  public enum StartupStage { LoadingModel, CheckingAr, InstallingAr, NeedsPermission, StartingCamera }

  /// <summary>Why the camera couldn't start.</summary>
  public enum PipelineFailure { None, Timeout, ArUnsupported, NoFrontCamera, PermissionDenied }

  /// <summary>
  ///   Owns the camera + pose-inference lifecycle so it exists only on the exercise screen:
  ///   StartPipeline() enables the camera (ARCore session for the rear camera, WebCamTexture for
  ///   the front one, since ARCore only offers the front camera with face tracking) and starts
  ///   inference; StopPipeline() stops inference, disables the AR session / WebCamTexture (which
  ///   releases the camera), and hides the preview and skeleton, so Home and History never show a
  ///   stale pose. Also does the lighting check that used to be Level 2's calibration panel.
  /// </summary>
  public class ExercisePipeline : MonoBehaviour
  {
    public enum Status { Idle, Starting, Running, Failed }

    [SerializeField] private RehabPoseLandmarkerRunner _runner;
    [SerializeField] private ARSession _arSession;
    [SerializeField] private ArImageSourceRegistrar _arSource;
    [SerializeField] private Mediapipe.Unity.Screen _screen;
    [SerializeField] private SkeletonFeedbackGraphic _overlay;
    [SerializeField] private float _startTimeoutSeconds = 25f;

    private int _generation;
    private float _startedAt;
    private ARSessionState _lastLoggedState = (ARSessionState)(-1);

    public Status CurrentStatus { get; private set; } = Status.Idle;
    public CameraFacing Facing { get; private set; } = CameraFacing.Rear;
    public PipelineFailure Failure { get; private set; }

    /// <summary>The AR session state when the rear camera failed (for the log and the error text).</summary>
    public string FailureDetail { get; private set; }
    public RehabPoseLandmarkerRunner Runner => _runner;

    /// <summary>Inference is running on a live camera feed.</summary>
    public bool IsRunning => CurrentStatus == Status.Running;

    private void Awake()
    {
      // Nothing runs until an exercise screen asks for it (the scene also saves these disabled).
      if (_arSession != null)
      {
        _arSession.enabled = false;
      }
      SetPreviewVisible(false);
    }

    public void StartPipeline(CameraFacing facing)
    {
      StopPipeline();
      Facing = facing;
      CurrentStatus = Status.Starting;
      Failure = PipelineFailure.None;
      FailureDetail = null;
      _startedAt = Time.unscaledTime;
      StartCoroutine(StartRoutine(++_generation));
    }

    public void StopPipeline()
    {
      _generation++;
      StopAllCoroutines();
      if (_runner != null)
      {
        _runner.Stop();
      }
      if (_arSession != null)
      {
        _arSession.enabled = false;
      }
      SetPreviewVisible(false);
      CurrentStatus = Status.Idle;
    }

    public void SwitchCamera() => StartPipeline(Facing == CameraFacing.Rear ? CameraFacing.Front : CameraFacing.Rear);

    private IEnumerator StartRoutine(int generation)
    {
      yield return new WaitUntil(() => _runner.BootstrapReady);
      if (generation != _generation)
      {
        yield break;
      }

      if (Facing == CameraFacing.Rear)
      {
        _arSession.enabled = true;
        ImageSourceProvider.Switch(ImageSourceType.ArCamera);
      }
      else
      {
        _arSession.enabled = false;
        yield return RequestCameraPermission();
        if (!HasCameraPermission())
        {
          Fail(PipelineFailure.PermissionDenied);
          yield break;
        }
        var index = Array.FindIndex(WebCamTexture.devices, d => d.isFrontFacing);
        if (index < 0)
        {
          Fail(PipelineFailure.NoFrontCamera);
          yield break;
        }
        ImageSourceProvider.Switch(ImageSourceType.WebCamera);
        ImageSourceProvider.ImageSource.SelectSource(index);
      }

      _runner.Play();
      yield return new WaitUntil(() => _runner.IsRunning);
      if (generation == _generation)
      {
        CurrentStatus = Status.Running;
        SetPreviewVisible(true);
      }
    }

    private void Update()
    {
      if (CurrentStatus != Status.Starting)
      {
        return;
      }
      if (Facing == CameraFacing.Rear && _runner != null && _runner.BootstrapReady && ARSession.state == ARSessionState.Unsupported)
      {
        // No point waiting for the timeout: ARCore says it will never run on this phone.
        Fail(PipelineFailure.ArUnsupported);
      }
      else if (Time.unscaledTime - _startedAt > _startTimeoutSeconds)
      {
        Fail(PipelineFailure.Timeout, Facing == CameraFacing.Rear ? ARSession.state.ToString() : null);
      }
    }

    private void Fail(PipelineFailure failure, string detail = null)
    {
      Debug.LogWarning($"[{nameof(ExercisePipeline)}] Camera failed: {failure} {detail}");
      StopPipeline();
      CurrentStatus = Status.Failed;
      Failure = failure;
      FailureDetail = detail;
    }

    /// <summary>Where start-up is (while <see cref="CurrentStatus" /> is Starting).</summary>
    public StartupStage Stage
    {
      get
      {
        if (_runner == null || !_runner.BootstrapReady)
        {
          return StartupStage.LoadingModel;
        }
        if (Facing == CameraFacing.Front)
        {
          return StartupStage.StartingCamera;
        }
        var state = ARSession.state;
        if (state != _lastLoggedState)
        {
          _lastLoggedState = state;
          Debug.Log($"[{nameof(ExercisePipeline)}] AR session state: {state}, not tracking reason: {ARSession.notTrackingReason}");
        }
        if (state >= ARSessionState.Ready && !HasCameraPermission())
        {
          return StartupStage.NeedsPermission;
        }
        switch (state)
        {
          case ARSessionState.NeedsInstall:
          case ARSessionState.Installing:
            return StartupStage.InstallingAr;
          case ARSessionState.None:
          case ARSessionState.CheckingAvailability:
            return StartupStage.CheckingAr;
          default:
            return StartupStage.StartingCamera;
        }
      }
    }

    /// <summary>Grid-sampled average luma (0..1) of the current camera frame; -1 if unavailable.</summary>
    public float SampleBrightness(int gridSize = 8)
    {
      if (!IsRunning)
      {
        return -1f;
      }
      if (Facing == CameraFacing.Rear && _arSource != null && _arSource.Source != null)
      {
        return _arSource.Source.SampleAverageBrightness(gridSize);
      }
      if (ImageSourceProvider.ImageSource?.GetCurrentTexture() is WebCamTexture webCam && webCam.width > 16)
      {
        var total = 0f;
        for (var gy = 0; gy < gridSize; gy++)
        {
          for (var gx = 0; gx < gridSize; gx++)
          {
            var c = webCam.GetPixel((int)(webCam.width * (gx + 0.5f) / gridSize), (int)(webCam.height * (gy + 0.5f) / gridSize));
            total += (0.299f * c.r) + (0.587f * c.g) + (0.114f * c.b);
          }
        }
        return total / (gridSize * gridSize);
      }
      return -1f;
    }

    private void SetPreviewVisible(bool visible)
    {
      if (_overlay != null && !visible)
      {
        _overlay.Hide();
      }
      if (_screen != null)
      {
        _screen.gameObject.SetActive(visible);
      }
    }

    private static bool HasCameraPermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      return UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera);
#else
      return true;
#endif
    }

    private static IEnumerator RequestCameraPermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      if (HasCameraPermission())
      {
        yield break;
      }
      UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);
      var deadline = Time.unscaledTime + 30f;
      // The permission dialog pauses the app; wait until it's answered (or give up).
      while (!HasCameraPermission() && Time.unscaledTime < deadline)
      {
        yield return null;
      }
#else
      yield break;
#endif
    }
  }
}
