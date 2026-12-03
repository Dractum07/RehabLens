using System;
using System.Collections.Concurrent;
using RehabLens.Core;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>
  ///   Optional hands-free control during a session: "pause", "resume"/"continue", "stop"/"finish".
  ///   Uses Android's SpeechRecognizer with offline recognition preferred (on-device recognizer on
  ///   Android 12+ when available), restarted after every result so it keeps listening while a
  ///   session is on screen. Off by default; the microphone permission is requested only when the
  ///   user turns it on. Recognizer callbacks arrive on the Android UI thread and are handed to
  ///   Unity's main thread through a queue. Restarts after real errors back off exponentially and
  ///   give up after several in a row, so a missing language pack can't loop (and beep) forever.
  /// </summary>
  public class VoiceCommands : MonoBehaviour
  {
    // SpeechRecognizer errors that only mean "nothing (recognisable) was said": restart at once.
    private const int ErrorSpeechTimeout = 6;
    private const int ErrorNoMatch = 7;
    private const int MaxConsecutiveFailures = 6;

    private readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();
    private bool _wanted;
    private int _failures;
    private float _restartAt = -1f;

    public event Action<VoiceCommand> CommandHeard;

    /// <summary>Listening right now (the mic is open).</summary>
    public bool IsListening { get; private set; }

    /// <summary>Why it isn't listening (null when fine).</summary>
    public string Problem { get; private set; }

    /// <summary>Starts listening if the setting is on and the microphone is allowed.</summary>
    public void StartListening()
    {
      _wanted = true;
      _failures = 0;
      _restartAt = -1f;
      if (!UserSettings.VoiceCommands)
      {
        return;
      }
      if (!PermissionService.Has(PermissionService.Microphone))
      {
        Problem = Strings.T("voice.noMic");
        return;
      }
#if UNITY_ANDROID && !UNITY_EDITOR
      Android.Start(this);
#endif
    }

    public void StopListening()
    {
      _wanted = false;
      IsListening = false;
      _restartAt = -1f;
#if UNITY_ANDROID && !UNITY_EDITOR
      Android.Stop();
#endif
    }

    private void Update()
    {
      while (_mainThread.TryDequeue(out var action))
      {
        action();
      }
      if (_restartAt >= 0f && Time.unscaledTime >= _restartAt)
      {
        _restartAt = -1f;
        if (Wanted)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
          Android.Start(this);
#endif
        }
      }
    }

    /// <summary>The recognizer finished a listening round (0 = with results, else its error code): schedule the next one.</summary>
    internal void OnRecognizerStopped(int error)
    {
      IsListening = false;
      if (!Wanted)
      {
        return;
      }
      var benign = error == 0 || error == ErrorSpeechTimeout || error == ErrorNoMatch;
      _failures = benign ? 0 : _failures + 1;
      if (_failures >= MaxConsecutiveFailures)
      {
        Problem = Strings.T("voice.unavailable");
        Debug.LogWarning($"[VoiceCommands] Recognizer failed {_failures} times in a row (last error {error}); voice commands off for this session.");
        return;
      }
      _restartAt = Time.unscaledTime + (benign ? 0.25f : Mathf.Min(8f, 0.5f * (1 << _failures)));
    }

    private void OnDisable() => StopListening();

    private void OnApplicationPause(bool paused)
    {
      if (paused)
      {
        var wanted = _wanted;
        StopListening();
        _wanted = wanted;
      }
      else if (_wanted)
      {
        StartListening();
      }
    }

    internal void Post(Action action) => _mainThread.Enqueue(action);

    internal void OnHeard(string phrase)
    {
      var command = VoiceCommandParser.Parse(phrase);
      Debug.Log($"[VoiceCommands] Heard \"{phrase}\" -> {(command.HasValue ? command.ToString() : "ignored")}");
      if (command.HasValue)
      {
        CommandHeard?.Invoke(command.Value);
      }
    }

    internal void SetState(bool listening, string problem)
    {
      IsListening = listening;
      Problem = problem;
    }

    internal bool Wanted => _wanted && UserSettings.VoiceCommands;

#if UNITY_ANDROID && !UNITY_EDITOR
    private static class Android
    {
      private static AndroidJavaObject _recognizer;
      private static AndroidJavaObject _intent;
      private static VoiceCommands _owner;

      public static void Start(VoiceCommands owner)
      {
        _owner = owner;
        RunOnUiThread(() =>
        {
          try
          {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var recognizerClass = new AndroidJavaClass("android.speech.SpeechRecognizer");
            if (_recognizer == null)
            {
              if (!recognizerClass.CallStatic<bool>("isRecognitionAvailable", activity))
              {
                owner.Post(() => owner.SetState(false, Strings.T("voice.unavailable")));
                return;
              }
              var onDevice = false;
              using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
              {
                if (version.GetStatic<int>("SDK_INT") >= 31)
                {
                  onDevice = recognizerClass.CallStatic<bool>("isOnDeviceRecognitionAvailable", activity);
                }
              }
              _recognizer = recognizerClass.CallStatic<AndroidJavaObject>(onDevice ? "createOnDeviceSpeechRecognizer" : "createSpeechRecognizer", activity);
              _recognizer.Call("setRecognitionListener", new Listener());
              _intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH");
              _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form").Dispose();
              _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PREFER_OFFLINE", true).Dispose();
              _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.MAX_RESULTS", 3).Dispose();
              _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PARTIAL_RESULTS", false).Dispose();
            }
            _recognizer.Call("startListening", _intent);
            owner.Post(() => owner.SetState(true, null));
          }
          catch (Exception e)
          {
            owner.Post(() => owner.SetState(false, Strings.T("voice.unavailable")));
            Debug.LogWarning("[VoiceCommands] " + e.Message);
          }
        });
      }

      public static void Stop()
      {
        RunOnUiThread(() =>
        {
          try
          {
            _recognizer?.Call("cancel");
            _recognizer?.Call("destroy");
          }
          catch (Exception e)
          {
            Debug.LogWarning("[VoiceCommands] " + e.Message);
          }
          _recognizer?.Dispose();
          _recognizer = null;
          _intent?.Dispose();
          _intent = null;
        });
      }

      private static void RunOnUiThread(Action action)
      {
        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        activity.Call("runOnUiThread", new AndroidJavaRunnable(action));
      }

      private sealed class Listener : AndroidJavaProxy
      {
        private const int ErrorInsufficientPermissions = 9;

        public Listener() : base("android.speech.RecognitionListener")
        {
        }

        public void onReadyForSpeech(AndroidJavaObject bundle)
        {
        }

        public void onBeginningOfSpeech()
        {
        }

        public void onRmsChanged(float rms)
        {
        }

        public void onBufferReceived(AndroidJavaObject buffer)
        {
        }

        public void onEndOfSpeech()
        {
        }

        public void onPartialResults(AndroidJavaObject bundle)
        {
        }

        public void onEvent(int type, AndroidJavaObject bundle)
        {
        }

        public void onError(int error)
        {
          var owner = _owner;
          if (error == ErrorInsufficientPermissions)
          {
            owner?.Post(() => owner.SetState(false, Strings.T("voice.noMic")));
            return;
          }
          if (error != ErrorSpeechTimeout && error != ErrorNoMatch)
          {
            Debug.Log($"[VoiceCommands] Recognizer error {error}.");
          }
          owner?.Post(() => owner.OnRecognizerStopped(error));
        }

        public void onResults(AndroidJavaObject bundle)
        {
          var owner = _owner;
          try
          {
            using var list = bundle.Call<AndroidJavaObject>("getStringArrayList", "results_recognition");
            var count = list != null ? list.Call<int>("size") : 0;
            for (var i = 0; i < count; i++)
            {
              // ArrayList.get returns Object; JNI needs the exact signature, so convert explicitly.
              using var item = list.Call<AndroidJavaObject>("get", i);
              var phrase = item?.Call<string>("toString");
              if (VoiceCommandParser.Parse(phrase).HasValue)
              {
                owner?.Post(() => owner.OnHeard(phrase));
                break;
              }
            }
          }
          catch (Exception e)
          {
            Debug.LogWarning("[VoiceCommands] " + e.Message);
          }
          owner?.Post(() => owner.OnRecognizerStopped(0));
        }
      }
    }
#endif
  }
}
