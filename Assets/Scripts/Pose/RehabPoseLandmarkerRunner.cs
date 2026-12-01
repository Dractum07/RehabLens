using System.Collections;
using Mediapipe.Tasks.Vision.PoseLandmarker;
using Mediapipe.Unity;
using Mediapipe.Unity.Sample;
using Mediapipe.Unity.Sample.PoseLandmarkDetection;
using RehabLens.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RehabLens.Pose
{
  /// <summary>
  ///   The sample's PoseLandmarkerRunner detection loop, reworked for RehabLens:
  ///   - Results are published as a <see cref="PoseFrame" /> the app polls from the main thread;
  ///     the sample's 3D annotation skeleton is no longer drawn (it isn't UI, so UI panels couldn't
  ///     hide it, and it froze on screen when tracking paused). SkeletonFeedbackGraphic draws instead.
  ///   - It never starts by itself: Start() only waits for Bootstrap, and ExercisePipeline calls
  ///     Play()/Stop() when the exercise screen opens/closes, so inference and the camera run only there.
  ///   The sample runner keeps its result callback private, hence a copy; the sample stays untouched.
  /// </summary>
  public class RehabPoseLandmarkerRunner : VisionTaskApiRunner<PoseLandmarker>
  {
    // Asks MediaPipe for up to this many people, then PoseSelector publishes exactly one: the
    // largest/closest, locked on while plausible. With 1, MediaPipe alone picks the most confident
    // detection, which can be a small person in the background. Costs extra landmark inference
    // only while a second person is actually in view.
    [SerializeField, Range(1, 3)] private int _maxCandidatePoses = 2;

    private readonly PoseSelector _selector = new PoseSelector();
    private Vector3[][] _candidatePoints;
    private float[][] _candidateVisibility;
    private float[] _candidateSizes;
    private Vector2[] _candidateCentres;

    private Mediapipe.Unity.Experimental.TextureFramePool _textureFramePool;

    private readonly object _frameLock = new object();
    private readonly PoseFrame _latestFrame = new PoseFrame();
    private long _latestVersion;
    private int _imageWidth = 1;
    private int _imageHeight = 1;

    public readonly PoseLandmarkDetectionConfig config = new PoseLandmarkDetectionConfig();

    /// <summary>True once Bootstrap has finished (MediaPipe, GPU resources, image sources ready).</summary>
    public bool BootstrapReady { get; private set; }

    /// <summary>Play() has been called and Stop() hasn't since.</summary>
    public bool HasStarted
    {
      get => _hasStarted;
      private set => _hasStarted = value;
    }

    // Read by the LIVE_STREAM callback on MediaPipe's worker thread.
    private volatile bool _hasStarted;

    /// <summary>True once the image source is playing and detection has started.</summary>
    public bool IsRunning { get; private set; }

    public bool IsPaused => isPaused;

    /// <summary>The runner's clock (ms), the same one result timestamps use: now - frame timestamp = inference latency.</summary>
    public long NowMillisec => GetCurrentTimestampMillisec();

    /// <summary>Results published since Play (for the debug view's pose rate).</summary>
    public long ResultCount => System.Threading.Interlocked.Read(ref _resultCount);

    private long _resultCount;

    /// <summary>
    ///   Copies the newest result into <paramref name="destination" /> if there's been one since
    ///   <paramref name="lastSeenVersion" />. Safe to call every frame from the main thread.
    /// </summary>
    public bool TryGetLatestFrame(PoseFrame destination, ref long lastSeenVersion)
    {
      lock (_frameLock)
      {
        if (_latestVersion == lastSeenVersion)
        {
          return false;
        }
        destination.CopyFrom(_latestFrame);
        lastSeenVersion = _latestVersion;
        return true;
      }
    }

    protected override IEnumerator Start()
    {
      bootstrap = FindBootstrap();
      yield return new WaitUntil(() => bootstrap.isFinished);
      BootstrapReady = true;
    }

    public override void Play()
    {
      if (HasStarted)
      {
        Stop();
      }
      // base.Play() also calls Stop() when it has run before; with HasStarted still false that's a
      // no-op here (the previous run was already stopped above or by the pipeline).
      base.Play();
      HasStarted = true;
    }

    public override void Pause()
    {
      if (IsRunning)
      {
        base.Pause();
      }
    }

    public override void Resume()
    {
      if (IsRunning)
      {
        base.Resume();
      }
    }

    public override void Stop()
    {
      if (!HasStarted)
      {
        return;
      }
      HasStarted = false;
      IsRunning = false;
      base.Stop();
      _textureFramePool?.Dispose();
      _textureFramePool = null;
      ClearLatestFrame();
    }

    /// <summary>Publishes an empty frame so consumers drop the last pose instead of showing it frozen.</summary>
    private void ClearLatestFrame()
    {
      lock (_frameLock)
      {
        _latestFrame.HasPose = false;
        _latestFrame.HasScreen = false;
        _latestVersion++;
      }
    }

    protected override IEnumerator Run()
    {
      config.NumPoses = Mathf.Clamp(_maxCandidatePoses, 1, 3);
      AllocateCandidateBuffers(config.NumPoses);
      lock (_frameLock)
      {
        _selector.Reset();
      }
      Debug.Log($"[{nameof(RehabPoseLandmarkerRunner)}] Delegate = {config.Delegate}, Model = {config.ModelName}, Running Mode = {config.RunningMode}, NumPoses = {config.NumPoses}");

      yield return AssetLoader.PrepareAssetAsync(config.ModelPath);

      var options = config.GetPoseLandmarkerOptions(config.RunningMode == Mediapipe.Tasks.Vision.Core.RunningMode.LIVE_STREAM ? OnPoseLandmarkDetectionOutput : null);
      taskApi = PoseLandmarker.CreateFromOptions(options, GpuManager.GpuResources);
      var imageSource = ImageSourceProvider.ImageSource;

      yield return imageSource.Play();

      if (!imageSource.isPrepared)
      {
        Debug.LogError($"[{nameof(RehabPoseLandmarkerRunner)}] Failed to start ImageSource, exiting...");
        yield break;
      }

      _imageWidth = imageSource.textureWidth;
      _imageHeight = imageSource.textureHeight;

      // Use RGBA32 as the input format.
      _textureFramePool = new Mediapipe.Unity.Experimental.TextureFramePool(imageSource.textureWidth, imageSource.textureHeight, TextureFormat.RGBA32, 10);

      // NOTE: The screen will be resized later (AutoFit), keeping the aspect ratio.
      screen.Initialize(imageSource);

      var transformationOptions = imageSource.GetTransformationOptions();
      var flipHorizontally = transformationOptions.flipHorizontally;
      var flipVertically = transformationOptions.flipVertically;

      // Always rotationDegrees 0, as in the sample (https://github.com/homuler/MediaPipeUnityPlugin/issues/1196).
      var imageProcessingOptions = new Mediapipe.Tasks.Vision.Core.ImageProcessingOptions(rotationDegrees: 0);

      AsyncGPUReadbackRequest req = default;
      var waitUntilReqDone = new WaitUntil(() => req.done);
      var waitWhilePaused = new WaitWhile(() => isPaused);
      var waitForEndOfFrame = new WaitForEndOfFrame();
      var result = PoseLandmarkerResult.Alloc(options.numPoses, options.outputSegmentationMasks);

      var canUseGpuImage = SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 && GpuManager.GpuResources != null;
      using var glContext = canUseGpuImage ? GpuManager.GetGlContext() : null;

      IsRunning = true;

      while (true)
      {
        if (isPaused)
        {
          yield return waitWhilePaused;
        }

        if (!_textureFramePool.TryGetTextureFrame(out var textureFrame))
        {
          yield return waitForEndOfFrame;
          continue;
        }

        Mediapipe.Image image;
        switch (config.ImageReadMode)
        {
          case ImageReadMode.GPU:
            if (!canUseGpuImage)
            {
              throw new System.Exception("ImageReadMode.GPU is not supported");
            }
            textureFrame.ReadTextureOnGPU(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            image = textureFrame.BuildGPUImage(glContext);
            yield return waitForEndOfFrame;
            break;
          case ImageReadMode.CPU:
            yield return waitForEndOfFrame;
            textureFrame.ReadTextureOnCPU(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            image = textureFrame.BuildCPUImage();
            textureFrame.Release();
            break;
          case ImageReadMode.CPUAsync:
          default:
            req = textureFrame.ReadTextureAsync(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            yield return waitUntilReqDone;

            if (req.hasError)
            {
              Debug.LogWarning("Failed to read texture from the image source");
              // Back to the pool: ten leaked frames would empty it and freeze tracking for good.
              textureFrame.Release();
              continue;
            }
            image = textureFrame.BuildCPUImage();
            textureFrame.Release();
            break;
        }

        switch (taskApi.runningMode)
        {
          case Mediapipe.Tasks.Vision.Core.RunningMode.IMAGE:
          case Mediapipe.Tasks.Vision.Core.RunningMode.VIDEO:
            var timestamp = GetCurrentTimestampMillisec();
            var detected = taskApi.runningMode == Mediapipe.Tasks.Vision.Core.RunningMode.IMAGE
              ? taskApi.TryDetect(image, imageProcessingOptions, ref result)
              : taskApi.TryDetectForVideo(image, timestamp, imageProcessingOptions, ref result);
            Publish(detected ? result : default, timestamp);
            DisposeAllMasks(result);
            break;
          case Mediapipe.Tasks.Vision.Core.RunningMode.LIVE_STREAM:
            taskApi.DetectAsync(image, GetCurrentTimestampMillisec(), imageProcessingOptions);
            break;
        }
      }
    }

    // Called on a MediaPipe worker thread in LIVE_STREAM mode.
    private void OnPoseLandmarkDetectionOutput(PoseLandmarkerResult result, Mediapipe.Image image, long timestamp)
    {
      Publish(result, timestamp);
      DisposeAllMasks(result);
    }

    // The result's lists are reused by MediaPipe after the callback returns, so copy now.
    private void Publish(PoseLandmarkerResult result, long timestampMillisec)
    {
      lock (_frameLock)
      {
        if (!HasStarted)
        {
          // A late callback after Stop() must not resurrect the cleared pose.
          return;
        }

        var frame = _latestFrame;
        frame.Timestamp = timestampMillisec / 1000.0;
        frame.ImageWidth = _imageWidth;
        frame.ImageHeight = _imageHeight;
        frame.HasScreen = false;

        var selected = SelectCandidate(result, frame.Timestamp);
        frame.HasPose = selected >= 0;

        if (selected >= 0)
        {
          var points = _candidatePoints[selected];
          var visibility = _candidateVisibility[selected];
          var hasWorld = result.poseWorldLandmarks != null && result.poseWorldLandmarks.Count > selected
            && result.poseWorldLandmarks[selected].landmarks != null && result.poseWorldLandmarks[selected].landmarks.Count >= PoseLandmarks.Count;
          for (var i = 0; i < PoseLandmarks.Count; i++)
          {
            var n = points[i];
            frame.Image[i] = n;
            frame.Visibility[i] = visibility[i];
            if (hasWorld)
            {
              var w = result.poseWorldLandmarks[selected].landmarks[i];
              frame.World[i] = new Vector3(w.x, w.y, w.z);
            }
            else
            {
              // Fall back to aspect-corrected image coordinates (z shares x's scale in MediaPipe).
              frame.World[i] = new Vector3(n.x * _imageWidth, n.y * _imageHeight, n.z * _imageWidth);
            }
          }
        }

        _latestVersion++;
        System.Threading.Interlocked.Increment(ref _resultCount);
      }
    }

    private void AllocateCandidateBuffers(int count)
    {
      lock (_frameLock)
      {
        if (_candidatePoints != null && _candidatePoints.Length == count)
        {
          return;
        }
        _candidatePoints = new Vector3[count][];
        _candidateVisibility = new float[count][];
        for (var c = 0; c < count; c++)
        {
          _candidatePoints[c] = new Vector3[PoseLandmarks.Count];
          _candidateVisibility[c] = new float[PoseLandmarks.Count];
        }
        _candidateSizes = new float[count];
        _candidateCentres = new Vector2[count];
      }
    }

    /// <summary>Copies every candidate into the buffers and returns the one to track (-1 = none). Under _frameLock.</summary>
    private int SelectCandidate(PoseLandmarkerResult result, double time)
    {
      if (_candidatePoints == null)
      {
        return -1;
      }
      if (result.poseLandmarks == null)
      {
        // Still lets the selector time out its lock while nobody is in view.
        return _selector.Select(_candidateSizes, _candidateCentres, 0, time);
      }
      var count = Mathf.Min(result.poseLandmarks.Count, _candidatePoints.Length);
      var aspect = _imageHeight > 0 ? (float)_imageWidth / _imageHeight : 1f;
      for (var c = 0; c < count; c++)
      {
        var landmarks = result.poseLandmarks[c].landmarks;
        if (landmarks == null || landmarks.Count < PoseLandmarks.Count)
        {
          _candidateSizes[c] = 0f;
          continue;
        }
        var points = _candidatePoints[c];
        var visibility = _candidateVisibility[c];
        for (var i = 0; i < PoseLandmarks.Count; i++)
        {
          var n = landmarks[i];
          points[i] = new Vector3(n.x, n.y, n.z);
          visibility[i] = n.visibility ?? 1f;
        }
        _candidateSizes[c] = _selector.Measure(points, visibility, aspect, out var size, out var centre) ? size : 0f;
        _candidateCentres[c] = centre;
      }
      return _selector.Select(_candidateSizes, _candidateCentres, count, time);
    }

    private static void DisposeAllMasks(PoseLandmarkerResult result)
    {
      if (result.segmentationMasks != null)
      {
        foreach (var mask in result.segmentationMasks)
        {
          mask.Dispose();
        }
      }
    }
  }
}
