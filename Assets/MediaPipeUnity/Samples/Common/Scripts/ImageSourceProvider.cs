// Copyright (c) 2021 homuler
//
// Use of this source code is governed by an MIT-style
// license that can be found in the LICENSE file or at
// https://opensource.org/licenses/MIT.

namespace Mediapipe.Unity.Sample
{
  public static class ImageSourceProvider
  {
    private static WebCamSource _WebCamSource;
    private static StaticImageSource _StaticImageSource;
    private static VideoSource _VideoSource;
    // Registered from outside this assembly (see ArImageSourceRegistrar), so this is typed as
    // the base ImageSource rather than the concrete AR-Foundation-backed type, which lives in
    // Assembly-CSharp and can't be referenced from here without a circular assembly reference.
    private static ImageSource _ArCameraSource;

    public static ImageSource ImageSource { get; private set; }

    public static ImageSourceType CurrentSourceType
    {
      get
      {
        if (ImageSource is WebCamSource)
        {
          return ImageSourceType.WebCamera;
        }
        if (ImageSource is StaticImageSource)
        {
          return ImageSourceType.Image;
        }
        if (ImageSource is VideoSource)
        {
          return ImageSourceType.Video;
        }
        if (ImageSource != null && ImageSource == _ArCameraSource)
        {
          return ImageSourceType.ArCamera;
        }
        return ImageSourceType.Unknown;
      }
    }

    internal static void Initialize(WebCamSource webCamSource, StaticImageSource staticImageSource, VideoSource videoSource)
    {
      _WebCamSource = webCamSource;
      _StaticImageSource = staticImageSource;
      _VideoSource = videoSource;
    }

    public static void SetArCameraSource(ImageSource arCameraSource)
    {
      _ArCameraSource = arCameraSource;
    }

    public static void Switch(ImageSourceType imageSourceType)
    {
      switch (imageSourceType)
      {
        case ImageSourceType.WebCamera:
          {
            ImageSource = _WebCamSource;
            break;
          }
        case ImageSourceType.Image:
          {
            ImageSource = _StaticImageSource;
            break;
          }
        case ImageSourceType.Video:
          {
            ImageSource = _VideoSource;
            break;
          }
        case ImageSourceType.ArCamera:
          {
            if (_ArCameraSource == null)
            {
              throw new System.InvalidOperationException("No AR camera source has been registered yet (ArImageSourceRegistrar must run first).");
            }
            ImageSource = _ArCameraSource;
            break;
          }
        case ImageSourceType.Unknown:
        default:
          {
            throw new System.ArgumentException($"Unsupported source type: {imageSourceType}");
          }
      }
    }
  }
}
