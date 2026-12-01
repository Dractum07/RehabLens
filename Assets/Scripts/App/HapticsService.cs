using System;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>
  ///   Distinct vibration patterns (Android VibrationEffect, API 26+): a light tick per rep, a
  ///   double buzz for a form fault, a long pulse when the set is complete. Respects the Vibrate
  ///   setting. Falls back to Handheld.Vibrate if the Vibrator service can't be reached.
  /// </summary>
  public sealed class HapticsService : IDisposable
  {
#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject _vibrator;
    private AndroidJavaClass _effect;
    private bool _failed;
#endif

    public void Tick() => Play(new long[] { 0, 18 }, new[] { 0, 90 });

    public void Fault() => Play(new long[] { 0, 70, 80, 70 }, new[] { 0, 255, 0, 255 });

    public void Success() => Play(new long[] { 0, 220, 90, 120 }, new[] { 0, 200, 0, 255 });

    private void Play(long[] timings, int[] amplitudes)
    {
      if (!UserSettings.Vibrate)
      {
        return;
      }
#if UNITY_ANDROID && !UNITY_EDITOR
      if (!_failed)
      {
        try
        {
          if (_vibrator == null)
          {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            _effect = new AndroidJavaClass("android.os.VibrationEffect");
          }
          if (_vibrator != null && _vibrator.Call<bool>("hasVibrator"))
          {
            using var effect = _effect.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, -1);
            _vibrator.Call("vibrate", effect);
            return;
          }
        }
        catch (Exception e)
        {
          _failed = true;
          Debug.LogWarning("[HapticsService] Vibrator unavailable, using Handheld.Vibrate: " + e.Message);
        }
      }
      Handheld.Vibrate();
#endif
    }

    public void Dispose()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      _vibrator?.Dispose();
      _effect?.Dispose();
      _vibrator = null;
      _effect = null;
#endif
    }
  }
}
