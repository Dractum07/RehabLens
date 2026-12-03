using UnityEngine;

namespace RehabLens.Feedback
{
  /// <summary>
  ///   Every app sound, synthesised once at startup with AudioClip.Create: no audio files to license
  ///   or import. Short sine/square tones with a fast attack and exponential decay, so they stay
  ///   clean through a phone speaker. The fault alert is deliberately low and buzzy, unlike the
  ///   bright rep tick.
  /// </summary>
  public sealed class SoundBank
  {
    private const int SampleRate = 44100;

    public AudioClip RepTick { get; }
    public AudioClip RepMilestone { get; }
    public AudioClip SetComplete { get; }
    public AudioClip CountdownBeep { get; }
    public AudioClip Go { get; }
    public AudioClip HoldTick { get; }
    public AudioClip HoldFinalTick { get; }
    public AudioClip Alert { get; }
    public AudioClip Corrected { get; }
    public AudioClip PoseLost { get; }

    public SoundBank()
    {
      RepTick = Tones("rep_tick", 0.9f, (1800f, 0.035f, false));
      RepMilestone = Tones("rep_milestone", 0.9f, (1400f, 0.06f, false), (2100f, 0.09f, false));
      SetComplete = Tones("set_complete", 0.9f, (1047f, 0.11f, false), (1319f, 0.11f, false), (1568f, 0.11f, false), (2093f, 0.25f, false));
      CountdownBeep = Tones("countdown", 0.8f, (880f, 0.14f, false));
      Go = Tones("go", 0.9f, (1320f, 0.3f, false));
      HoldTick = Tones("hold_tick", 0.7f, (1000f, 0.09f, false));
      HoldFinalTick = Tones("hold_final", 0.8f, (1200f, 0.06f, false));
      Alert = Tones("alert", 0.9f, (220f, 0.14f, true), (0f, 0.05f, false), (277f, 0.18f, true));
      Corrected = Tones("corrected", 0.45f, (880f, 0.08f, false), (1320f, 0.14f, false));
      PoseLost = Tones("pose_lost", 0.8f, (660f, 0.15f, false), (440f, 0.22f, false));
    }

    /// <summary>A sequence of (frequency Hz, seconds, square wave?) notes; frequency 0 is a gap.</summary>
    private static AudioClip Tones(string name, float gain, params (float freq, float seconds, bool square)[] notes)
    {
      var total = 0;
      foreach (var n in notes)
      {
        total += Mathf.CeilToInt(n.seconds * SampleRate);
      }
      var data = new float[total];
      var offset = 0;
      foreach (var (freq, seconds, square) in notes)
      {
        var count = Mathf.CeilToInt(seconds * SampleRate);
        if (freq > 0f)
        {
          var attack = Mathf.Min(count, (int)(0.004f * SampleRate));
          for (var i = 0; i < count; i++)
          {
            var t = (float)i / SampleRate;
            var phase = 2f * Mathf.PI * freq * t;
            var wave = square
              ? Mathf.Sin(phase) + 0.33f * Mathf.Sin(3f * phase) + 0.2f * Mathf.Sin(5f * phase) // soft square: odd harmonics
              : Mathf.Sin(phase);
            var envelope = (i < attack ? (float)i / attack : 1f) * Mathf.Exp(-4f * i / count);
            data[offset + i] = gain * 0.7f * wave * envelope;
          }
        }
        offset += count;
      }
      var clip = AudioClip.Create(name, total, 1, SampleRate, false);
      clip.SetData(data, 0);
      return clip;
    }
  }
}
