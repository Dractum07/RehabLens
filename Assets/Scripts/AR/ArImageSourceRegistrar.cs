using UnityEngine;
using UnityEngine.XR.ARFoundation;
using Mediapipe.Unity.Sample;

namespace RehabLens.AR
{
  /// <summary>
  ///   Scene glue: builds the ArCameraImageSource from this scene's ARCameraManager and hands
  ///   it to ImageSourceProvider before Bootstrap (instantiated later, at runtime, from a
  ///   prefab reference on the Runner) reads AppSettings.defaultImageSource. Runs in Awake so
  ///   it's guaranteed to complete before any runtime-instantiated object's Start/OnEnable.
  /// </summary>
  public class ArImageSourceRegistrar : MonoBehaviour
  {
    [SerializeField] private ARCameraManager _arCameraManager;

    /// <summary>
    ///   The source this registrar built, exposed so ExercisePipeline can sample its live
    ///   texture (via SampleAverageBrightness) for the lighting check.
    /// </summary>
    public ArCameraImageSource Source { get; private set; }

    private void Awake()
    {
      if (_arCameraManager == null)
      {
        Debug.LogError($"{nameof(ArImageSourceRegistrar)} has no ARCameraManager assigned.");
        return;
      }

      _arCameraManager.requestedFacingDirection = CameraFacingDirection.World;
      Source = new ArCameraImageSource(_arCameraManager);
      ImageSourceProvider.SetArCameraSource(Source);
    }
  }
}
