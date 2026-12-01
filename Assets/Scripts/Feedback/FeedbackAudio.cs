using RehabLens.App;
using UnityEngine;
using UnityEngine.Audio;

namespace RehabLens.Feedback
{
  /// <summary>
  ///   Plays the app's sound effects with PlayOneShot from pre-generated clips (SoundBank), on two
  ///   sources: SFX (rep ticks, countdown, plank beeps, chimes) and Alerts (form faults, pose lost).
  ///   Alerts take priority: for a moment after an alert, counting sounds are skipped so the warning
  ///   is never masked. Volumes and mute come from UserSettings.
  ///
  ///   Optional AudioMixer routing: assign SFX / Voice groups (and a mixer with exposed parameters
  ///   "SfxVolume" / "VoiceVolume", in dB) in the Inspector. Unity offers no public API to create
  ///   mixer assets from script, so the generated scene uses per-source volumes until one is
  ///   assigned. Spoken cues use Android TextToSpeech, whose volume CueSpeaker sets per utterance.
  /// </summary>
  public class FeedbackAudio : MonoBehaviour
  {
    [SerializeField] private AudioSource _sfxSource;
    [SerializeField] private AudioSource _alertSource;
    [SerializeField] private AudioMixer _mixer;
    [SerializeField] private AudioMixerGroup _sfxGroup;
    [SerializeField] private AudioMixerGroup _voiceGroup;
    [SerializeField] private float _alertPrioritySeconds = 0.8f;

    private SoundBank _bank;
    private float _lastAlertAt = float.NegativeInfinity;

    /// <summary>An alert played within the priority window; counting sounds/speech should wait.</summary>
    public bool AlertRecentlyPlayed => Time.unscaledTime - _lastAlertAt < _alertPrioritySeconds;

    public AudioMixerGroup VoiceGroup => _voiceGroup;

    private void Awake()
    {
      _sfxSource = _sfxSource != null ? _sfxSource : CreateSource("SFX");
      _alertSource = _alertSource != null ? _alertSource : CreateSource("Alerts");
      if (_sfxGroup != null)
      {
        _sfxSource.outputAudioMixerGroup = _sfxGroup;
        _alertSource.outputAudioMixerGroup = _sfxGroup;
      }
      _bank = new SoundBank();
      UserSettings.Changed += ApplySettings;
      ApplySettings();
    }

    private void OnDestroy()
    {
      UserSettings.Changed -= ApplySettings;
    }

    private AudioSource CreateSource(string name)
    {
      var source = gameObject.AddComponent<AudioSource>();
      source.playOnAwake = false;
      source.spatialBlend = 0f;
      source.priority = name == "Alerts" ? 0 : 64;
      return source;
    }

    private void ApplySettings()
    {
      var sfx = UserSettings.EffectiveSfx;
      if (_mixer != null)
      {
        _mixer.SetFloat("SfxVolume", LinearToDecibels(sfx));
        _mixer.SetFloat("VoiceVolume", LinearToDecibels(UserSettings.EffectiveVoice));
        _sfxSource.volume = 1f;
        _alertSource.volume = 1f;
      }
      else
      {
        _sfxSource.volume = sfx;
        _alertSource.volume = sfx;
      }
    }

    private static float LinearToDecibels(float linear) => linear <= 0.0001f ? -80f : 20f * Mathf.Log10(linear);

    /// <summary>A tick per rep; every 5th rep gets a distinct two-note sound. Skipped right after an alert.</summary>
    public void PlayRepTick(int repNumber)
    {
      if (AlertRecentlyPlayed)
      {
        return;
      }
      _sfxSource.PlayOneShot(repNumber > 0 && repNumber % 5 == 0 ? _bank.RepMilestone : _bank.RepTick);
    }

    public void PlaySetComplete() => _sfxSource.PlayOneShot(_bank.SetComplete);

    public void PlayCountdownBeep() => _sfxSource.PlayOneShot(_bank.CountdownBeep);

    public void PlayGo() => _sfxSource.PlayOneShot(_bank.Go);

    /// <param name="final">The last-5-seconds tick (higher, shorter) instead of the 10-second beep.</param>
    public void PlayHoldTick(bool final) => _sfxSource.PlayOneShot(final ? _bank.HoldFinalTick : _bank.HoldTick);

    /// <summary>The form-fault alert. Interrupts any other alert sound.</summary>
    public void PlayAlert()
    {
      _alertSource.Stop();
      _alertSource.PlayOneShot(_bank.Alert);
      _lastAlertAt = Time.unscaledTime;
    }

    /// <summary>Soft chime when a fault is corrected (or the person is back in view).</summary>
    public void PlayCorrected() => _sfxSource.PlayOneShot(_bank.Corrected);

    public void PlayPoseLost()
    {
      _alertSource.Stop();
      _alertSource.PlayOneShot(_bank.PoseLost);
      _lastAlertAt = Time.unscaledTime;
    }
  }
}
