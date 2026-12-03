namespace RehabLens.Core
{
  public enum VoiceCommand { Pause, Resume, Stop }

  /// <summary>Maps a recognised phrase to a session command. Whole words only, so "unstoppable" isn't "stop".</summary>
  public static class VoiceCommandParser
  {
    public static VoiceCommand? Parse(string phrase)
    {
      if (string.IsNullOrEmpty(phrase))
      {
        return null;
      }
      var p = " " + phrase.ToLowerInvariant().Replace(',', ' ').Replace('.', ' ').Replace('!', ' ') + " ";
      if (p.Contains(" stop ") || p.Contains(" finish ") || p.Contains(" end session ") || p.Contains(" end the session "))
      {
        return VoiceCommand.Stop;
      }
      if (p.Contains(" resume ") || p.Contains(" continue ") || p.Contains(" go on ") || p.Contains(" unpause "))
      {
        return VoiceCommand.Resume;
      }
      if (p.Contains(" pause ") || p.Contains(" wait ") || p.Contains(" hold on "))
      {
        return VoiceCommand.Pause;
      }
      return null;
    }
  }
}
