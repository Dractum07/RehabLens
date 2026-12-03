using System;
using System.Collections.Generic;
using UnityEngine;

namespace RehabLens.Feedback
{
  /// <summary>
  ///   Level 4's audio cues: speaks form corrections and rep counts through Android's built-in
  ///   TextToSpeech over JNI (no plugin, no audio assets). Each cue has a cooldown so a fault that
  ///   flickers on and off isn't repeated every second. In the Editor, or if TTS isn't available
  ///   on the device, cues are only logged; the on-screen text cue still shows either way.
  ///
  ///   Needs the TTS_SERVICE &lt;queries&gt; entry in Assets/Plugins/Android/AndroidManifest.xml:
  ///   on API 30+ package visibility rules hide the TTS engine from the app without it.
  /// </summary>
  public class CueSpeaker : MonoBehaviour
  {
    [SerializeField] private float _sameCueCooldownSeconds = 4f;
    [SerializeField] private float _minGapBetweenCuesSeconds = 1.5f;
    [SerializeField] private float _speechRate = 1.05f;

    private readonly Dictionary<string, float> _lastSpokenAt = new Dictionary<string, float>();
    private float _lastCueAt = float.NegativeInfinity;

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidTts _tts;
#endif

    /// <summary>False until the device's TTS engine has initialised (always false in the Editor).</summary>
    public bool VoiceAvailable
    {
      get
      {
#if UNITY_ANDROID && !UNITY_EDITOR
        return _tts != null && _tts.Ready;
#else
        return false;
#endif
      }
    }

    private void Awake()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      try
      {
        _tts = new AndroidTts(_speechRate);
      }
      catch (Exception e)
      {
        Debug.LogWarning($"[CueSpeaker] TextToSpeech unavailable, falling back to text-only cues: {e.Message}");
        _tts = null;
      }
#endif
    }

    private void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      _tts?.Dispose();
      _tts = null;
#endif
    }

    /// <summary>A form correction: rate-limited per message and against other cues.</summary>
    /// <returns>Whether it was spoken (or would have been, in the Editor).</returns>
    public bool SpeakCue(string text)
    {
      if (string.IsNullOrWhiteSpace(text))
      {
        return false;
      }
      var now = Time.unscaledTime;
      if (now - _lastCueAt < _minGapBetweenCuesSeconds)
      {
        return false;
      }
      if (_lastSpokenAt.TryGetValue(text, out var last) && now - last < _sameCueCooldownSeconds)
      {
        return false;
      }
      _lastSpokenAt[text] = now;
      _lastCueAt = now;
      Speak(text, true);
      return true;
    }

    /// <summary>Speaks immediately with no rate limiting (rep counts, countdown, "session complete").</summary>
    public void SpeakNow(string text, bool interrupt = true) => Speak(text, interrupt);

    /// <summary>0..1 TextToSpeech volume for following utterances; 0 skips speaking (muted).</summary>
    public float Volume { get; set; } = 1f;

    /// <summary>When the last utterance was started (counts are skipped right after a correction).</summary>
    public float LastSpokeAt { get; private set; } = float.NegativeInfinity;

    private void Speak(string text, bool interrupt)
    {
      if (Volume <= 0f || string.IsNullOrWhiteSpace(text))
      {
        return;
      }
      LastSpokeAt = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
      if (_tts != null && _tts.Ready)
      {
        _tts.Speak(text, interrupt, Volume);
        return;
      }
#endif
      Debug.Log($"[CueSpeaker] (voice) {text}");
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private sealed class AndroidTts : IDisposable
    {
      private const int QueueFlush = 0;
      private const int QueueAdd = 1;
      private const int Success = 0;

      private sealed class InitListener : AndroidJavaProxy
      {
        private readonly AndroidTts _owner;

        public InitListener(AndroidTts owner) : base("android.speech.tts.TextToSpeech$OnInitListener") => _owner = owner;

        // Invoked on the Android UI thread.
        public void onInit(int status) => _owner.OnInit(status);
      }

      private readonly float _speechRate;
      private AndroidJavaObject _tts;
      private IntPtr _speakMethod;
      private volatile bool _initialised;
      private volatile bool _initSucceeded;
      private bool _configured;
      private int _utteranceCounter;

      public AndroidTts(float speechRate)
      {
        _speechRate = speechRate;
        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        _tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, new InitListener(this));
        // Resolved explicitly by signature: speak(CharSequence, int, Bundle, String) is called with raw
        // JNI so the Bundle (per-utterance volume) and the CharSequence parameter match exactly.
        _speakMethod = AndroidJNI.GetMethodID(_tts.GetRawClass(), "speak", "(Ljava/lang/CharSequence;ILandroid/os/Bundle;Ljava/lang/String;)I");
        if (ClearJavaException() || _speakMethod == IntPtr.Zero)
        {
          Dispose();
          throw new InvalidOperationException("TextToSpeech.speak(CharSequence, int, Bundle, String) not found");
        }
      }

      /// <summary>
      ///   Raw AndroidJNI calls (unlike AndroidJavaObject.Call) leave a thrown Java exception
      ///   pending, and the next JNI call with one pending aborts the app; clear it here.
      /// </summary>
      private static bool ClearJavaException()
      {
        if (AndroidJNI.ExceptionOccurred() == IntPtr.Zero)
        {
          return false;
        }
        AndroidJNI.ExceptionDescribe();
        AndroidJNI.ExceptionClear();
        return true;
      }

      public bool Ready
      {
        get
        {
          if (!_initialised || !_initSucceeded || _tts == null)
          {
            return false;
          }
          if (!_configured)
          {
            // Done on the Unity thread rather than in onInit (which runs on the UI thread).
            _configured = true;
            try
            {
              _tts.Call<int>("setSpeechRate", _speechRate);
              // The cues are English text. On a phone set to another language the default voice
              // would read them with that language's pronunciation, so switch to English then.
              using var localeClass = new AndroidJavaClass("java.util.Locale");
              using var current = localeClass.CallStatic<AndroidJavaObject>("getDefault");
              if (current.Call<string>("getLanguage") != "en")
              {
                using var english = localeClass.GetStatic<AndroidJavaObject>("ENGLISH");
                _tts.Call<int>("setLanguage", english);
              }
            }
            catch (AndroidJavaException e)
            {
              Debug.LogWarning($"[CueSpeaker] Couldn't configure TextToSpeech: {e.Message}");
            }
          }
          return true;
        }
      }

      private void OnInit(int status)
      {
        _initSucceeded = status == Success;
        _initialised = true;
        if (!_initSucceeded)
        {
          Debug.LogWarning($"[CueSpeaker] TextToSpeech init failed with status {status}; cues will be text-only.");
        }
      }

      public void Speak(string text, bool interrupt, float volume)
      {
        // TextToSpeech.Engine.KEY_PARAM_VOLUME ("volume", 0..1) applies to this utterance only.
        using var bundle = new AndroidJavaObject("android.os.Bundle");
        bundle.Call("putFloat", "volume", Mathf.Clamp01(volume));
        var jText = AndroidJNI.NewStringUTF(text);
        var jId = AndroidJNI.NewStringUTF("rehablens-" + (++_utteranceCounter));
        try
        {
          var args = new jvalue[4];
          args[0].l = jText;
          args[1].i = interrupt ? QueueFlush : QueueAdd;
          args[2].l = bundle.GetRawObject();
          args[3].l = jId;
          AndroidJNI.CallIntMethod(_tts.GetRawObject(), _speakMethod, args);
          if (ClearJavaException())
          {
            Debug.LogWarning("[CueSpeaker] TextToSpeech.speak threw; see logcat.");
          }
        }
        finally
        {
          AndroidJNI.DeleteLocalRef(jText);
          AndroidJNI.DeleteLocalRef(jId);
        }
      }

      public void Dispose()
      {
        if (_tts != null)
        {
          _tts.Call("shutdown");
          _tts.Dispose();
          _tts = null;
        }
      }
    }
#endif
  }
}
