using System;
using System.Collections.Generic;
using UnityEngine;

namespace RehabLens.App
{
  public enum CameraFacing { Rear, Front }

  /// <summary>
  ///   The settings service: user preferences in PlayerPrefs (small per-device values; sessions are
  ///   in the SQLite history). Changed fires after every setter, so views and services react live.
  ///   Values are cached after the first read: the session loop checks some every frame, and each
  ///   PlayerPrefs read is a native call.
  /// </summary>
  public static class UserSettings
  {
    private const string Prefix = "rehablens.settings.";
    private static readonly Dictionary<string, int> Ints = new Dictionary<string, int>();
    private static readonly Dictionary<string, float> Floats = new Dictionary<string, float>();

    public static event Action Changed;

    public static bool Muted
    {
      get => GetBool("muted", false);
      set => SetBool("muted", value);
    }

    /// <summary>0..1, rep ticks and alert sounds.</summary>
    public static float SfxVolume
    {
      get => GetFloat("sfxVolume", 0.8f);
      set => SetFloat("sfxVolume", Mathf.Clamp01(value));
    }

    /// <summary>0..1, spoken counts and corrections (TextToSpeech).</summary>
    public static float VoiceVolume
    {
      get => GetFloat("voiceVolume", 1f);
      set => SetFloat("voiceVolume", Mathf.Clamp01(value));
    }

    public static bool SpeakCounts
    {
      get => GetBool("speakCounts", true);
      set => SetBool("speakCounts", value);
    }

    public static bool SpeakCues
    {
      get => GetBool("speakCues", true);
      set => SetBool("speakCues", value);
    }

    public static bool Vibrate
    {
      get => GetBool("vibrate", true);
      set => SetBool("vibrate", value);
    }

    /// <summary>Show the live joint angle chip during a session.</summary>
    public static bool ShowAngle
    {
      get => GetBool("showAngle", true);
      set => SetBool("showAngle", value);
    }

    /// <summary>Text 25% larger everywhere.</summary>
    public static bool LargeText
    {
      get => GetBool("largeText", false);
      set => SetBool("largeText", value);
    }

    /// <summary>Skip non-essential animation (transitions, confetti, pulses).</summary>
    public static bool ReduceMotion
    {
      get => GetBool("reduceMotion", false);
      set => SetBool("reduceMotion", value);
    }

    /// <summary>Hands-free "pause" / "resume" / "stop" via offline speech recognition. Off by default; needs the microphone.</summary>
    public static bool VoiceCommands
    {
      get => GetBool("voiceCommands", false);
      set => SetBool("voiceCommands", value);
    }

    public static CameraFacing Camera
    {
      get => GetInt("camera", PlayerPrefs.GetInt("rehablens.cameraFacing", 0)) == 1 ? CameraFacing.Front : CameraFacing.Rear;
      set => SetInt("camera", value == CameraFacing.Front ? 1 : 0);
    }

    public static bool OnboardingDone
    {
      get => GetBool("onboardingDone", false);
      set => SetBool("onboardingDone", value);
    }

    /// <summary>The camera permission was requested at least once (to tell "never asked" from "denied for good").</summary>
    public static bool CameraPermissionAsked
    {
      get => GetBool("cameraAsked", false);
      set => SetBool("cameraAsked", value);
    }

    /// <summary>Effective SFX volume (0 when muted).</summary>
    public static float EffectiveSfx => Muted ? 0f : SfxVolume;

    /// <summary>Effective voice volume (0 when muted).</summary>
    public static float EffectiveVoice => Muted ? 0f : VoiceVolume;

    private static bool GetBool(string key, bool fallback) => GetInt(key, fallback ? 1 : 0) == 1;

    private static void SetBool(string key, bool value) => SetInt(key, value ? 1 : 0);

    private static int GetInt(string key, int fallback)
    {
      if (!Ints.TryGetValue(key, out var value))
      {
        value = PlayerPrefs.GetInt(Prefix + key, fallback);
        Ints[key] = value;
      }
      return value;
    }

    private static float GetFloat(string key, float fallback)
    {
      if (!Floats.TryGetValue(key, out var value))
      {
        value = PlayerPrefs.GetFloat(Prefix + key, fallback);
        Floats[key] = value;
      }
      return value;
    }

    private static void SetInt(string key, int value)
    {
      if (PlayerPrefs.HasKey(Prefix + key) && GetInt(key, value) == value)
      {
        return;
      }
      Ints[key] = value;
      PlayerPrefs.SetInt(Prefix + key, value);
      PlayerPrefs.Save();
      Changed?.Invoke();
    }

    private static void SetFloat(string key, float value)
    {
      Floats[key] = value;
      PlayerPrefs.SetFloat(Prefix + key, value);
      PlayerPrefs.Save();
      Changed?.Invoke();
    }
  }
}
