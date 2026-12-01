using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Mediapipe.Unity;

namespace RehabLens.AR
{
  /// <summary>
  ///   Feeds MediaPipe's existing WebCamTexture-oriented pipeline (see WebCamSource) from an
  ///   AR Foundation ARCameraManager instead, so the sample's ImageSource-based runners work
  ///   unmodified against a live AR camera feed.
  /// </summary>
  public class ArCameraImageSource : ImageSource
  {
    private readonly ARCameraManager _cameraManager;
    private Texture2D _texture;
    private bool _isPlaying;

    public ArCameraImageSource(ARCameraManager cameraManager)
    {
      _cameraManager = cameraManager != null ? cameraManager : throw new ArgumentNullException(nameof(cameraManager));

      // Subscribed from construction; frames only arrive while ExercisePipeline has the AR session
      // enabled, and Pause()/Stop() unsubscribe when the exercise screen closes.
      _cameraManager.frameReceived += OnFrameReceived;
      _isPlaying = true;
    }

    public override string sourceName => "ARCamera (rear)";
    public override string[] sourceCandidateNames => new[] { sourceName };

    public override ResolutionStruct[] availableResolutions =>
      isPrepared ? new[] { new ResolutionStruct(_texture.width, _texture.height, 0) } : new ResolutionStruct[0];

    public override int textureWidth => !isPrepared ? 0 : _texture.width;
    public override int textureHeight => !isPrepared ? 0 : _texture.height;

    public override bool isFrontFacing => false;
    public override bool isPrepared => _texture != null;
    public override bool isPlaying => _isPlaying;

    // Android back-camera sensors are natively landscape; on a portrait-held/propped device
    // this is a 90-degree compensation. Revisit if on-device testing shows rotated landmarks.
    public override RotationAngle rotation
    {
      get
      {
        switch (UnityEngine.Screen.orientation)
        {
          case ScreenOrientation.LandscapeLeft:
            return RotationAngle.Rotation0;
          case ScreenOrientation.LandscapeRight:
            return RotationAngle.Rotation180;
          case ScreenOrientation.PortraitUpsideDown:
            return RotationAngle.Rotation270;
          default:
            return RotationAngle.Rotation90;
        }
      }
    }

    public override void SelectSource(int sourceId)
    {
      // Only one AR camera source is exposed; nothing to select between.
    }

    public override IEnumerator Play()
    {
      if (!_isPlaying)
      {
        _cameraManager.frameReceived += OnFrameReceived;
        _isPlaying = true;
      }

      const int timeoutFrames = 600;
      var count = 0;
      while (!isPrepared && count++ < timeoutFrames)
      {
        yield return null;
      }

      if (!isPrepared)
      {
        throw new TimeoutException("Timed out waiting for the first AR camera frame");
      }

      resolution = new ResolutionStruct(_texture.width, _texture.height, 0);
    }

    public override IEnumerator Resume()
    {
      if (!_isPlaying)
      {
        _cameraManager.frameReceived += OnFrameReceived;
        _isPlaying = true;
      }
      yield break;
    }

    public override void Pause()
    {
      if (_isPlaying)
      {
        _cameraManager.frameReceived -= OnFrameReceived;
        _isPlaying = false;
      }
    }

    public override void Stop()
    {
      Pause();
      if (_texture != null)
      {
        UnityEngine.Object.Destroy(_texture);
        _texture = null;
      }
    }

    public override Texture GetCurrentTexture() => _texture;

    /// <summary>
    ///   Cheap grid-sampled average luma (0..1) of the current frame, for ExercisePipeline's
    ///   lighting check. Avoids a full GetPixels() read every check.
    /// </summary>
    public float SampleAverageBrightness(int gridSize = 8)
    {
      if (!isPrepared)
      {
        return 0f;
      }

      var total = 0f;
      var samples = 0;
      for (var gy = 0; gy < gridSize; gy++)
      {
        var y = _texture.height * (gy + 0.5f) / gridSize;
        for (var gx = 0; gx < gridSize; gx++)
        {
          var x = _texture.width * (gx + 0.5f) / gridSize;
          var pixel = _texture.GetPixel((int)x, (int)y);
          total += (0.299f * pixel.r) + (0.587f * pixel.g) + (0.114f * pixel.b);
          samples++;
        }
      }

      return samples > 0 ? total / samples : 0f;
    }

    private void OnFrameReceived(ARCameraFrameEventArgs args)
    {
      if (!_cameraManager.TryAcquireLatestCpuImage(out var cpuImage))
      {
        return;
      }

      using (cpuImage)
      {
        if (_texture == null || _texture.width != cpuImage.width || _texture.height != cpuImage.height)
        {
          if (_texture != null)
          {
            UnityEngine.Object.Destroy(_texture);
          }
          _texture = new Texture2D(cpuImage.width, cpuImage.height, TextureFormat.RGBA32, false);
        }

        // XRCpuImage rows run top-to-bottom while Texture2D expects bottom-to-top (OpenGL
        // convention). MirrorX reverses the row order, which corrects that. (MirrorY reverses the
        // pixels *within* each row; using it here left the rows unflipped and mirrored the
        // columns, a net 180-degree rotation, which showed up on-device as an upside-down feed.)
        var conversionParams = new XRCpuImage.ConversionParams(cpuImage, TextureFormat.RGBA32, XRCpuImage.Transformation.MirrorX);
        cpuImage.Convert(conversionParams, _texture.GetRawTextureData<byte>());
        _texture.Apply(false);
      }
    }
  }
}
