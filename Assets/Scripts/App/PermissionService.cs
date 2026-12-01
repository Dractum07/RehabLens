using System;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace RehabLens.App
{
  public enum PermissionState { Granted, NotAsked, Denied, DeniedForever }

  /// <summary>
  ///   Runtime permission flow (camera, and the microphone for optional voice commands):
  ///   explain → ask → granted / denied (ask again) / denied for good (send the user to the app's
  ///   system settings). Results arrive through callbacks, never by polling a paused app.
  /// </summary>
  public static class PermissionService
  {
    public const string Camera = "android.permission.CAMERA";
    public const string Microphone = "android.permission.RECORD_AUDIO";

    public static bool Has(string permission)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      return Permission.HasUserAuthorizedPermission(permission);
#else
      return true;
#endif
    }

    public static PermissionState State(string permission)
    {
      if (Has(permission))
      {
        return PermissionState.Granted;
      }
      if (permission == Camera && !UserSettings.CameraPermissionAsked)
      {
        return PermissionState.NotAsked;
      }
#if UNITY_ANDROID && !UNITY_EDITOR
      // After a denial Android says the rationale should be shown; after "don't ask again" (or two
      // denials on Android 11+) it says not, and the dialog no longer appears.
      return ShouldShowRationale(permission) ? PermissionState.Denied : PermissionState.DeniedForever;
#else
      return PermissionState.Denied;
#endif
    }

    /// <summary>Shows the system dialog; <paramref name="done" /> gets the resulting state.</summary>
    public static void Request(string permission, Action<PermissionState> done)
    {
      if (Has(permission))
      {
        done?.Invoke(PermissionState.Granted);
        return;
      }
      if (permission == Camera)
      {
        UserSettings.CameraPermissionAsked = true;
      }
#if UNITY_ANDROID && !UNITY_EDITOR
      var callbacks = new PermissionCallbacks();
      // These fire on the Android UI thread; the handlers touch Unity objects, so hop to the main thread.
      callbacks.PermissionGranted += _ => MainThread.Post(() => done?.Invoke(PermissionState.Granted));
      callbacks.PermissionDenied += _ => MainThread.Post(() => done?.Invoke(PermissionState.Denied));
#pragma warning disable CS0618 // Still raised by Unity 6 when "don't ask again" applies.
      callbacks.PermissionDeniedAndDontAskAgain += _ => MainThread.Post(() => done?.Invoke(PermissionState.DeniedForever));
#pragma warning restore CS0618
      Permission.RequestUserPermission(permission, callbacks);
#else
      done?.Invoke(PermissionState.Granted);
#endif
    }

    /// <summary>Opens this app's page in system settings (where a permanently denied permission can be allowed).</summary>
    public static void OpenAppSettings()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      try
      {
        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        var package = activity.Call<string>("getPackageName");
        using var uriClass = new AndroidJavaClass("android.net.Uri");
        using var uri = uriClass.CallStatic<AndroidJavaObject>("parse", "package:" + package);
        using var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS", uri);
        intent.Call<AndroidJavaObject>("addFlags", 0x10000000).Dispose(); // FLAG_ACTIVITY_NEW_TASK
        activity.Call("startActivity", intent);
      }
      catch (Exception e)
      {
        Debug.LogWarning("[PermissionService] Couldn't open app settings: " + e.Message);
      }
#else
      Debug.Log("[PermissionService] (Editor) would open the app's system settings.");
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static bool ShouldShowRationale(string permission)
    {
      try
      {
        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        return activity.Call<bool>("shouldShowRequestPermissionRationale", permission);
      }
      catch (Exception)
      {
        return true;
      }
    }
#endif
  }
}
