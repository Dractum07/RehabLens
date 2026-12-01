using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace RehabLens.Core.Tests
{
  public class StringsAndVoiceTests
  {
    private static string ScriptsDir => Path.Combine(Application.dataPath, "Scripts");

    [Test]
    public void EveryStringKeyUsedInCode_IsInTheTable()
    {
      var literal = new Regex(@"Strings\.[TF]\(\s*""([a-zA-Z0-9_.]+)""");
      var missing = Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories)
        .Where(path => Path.GetFileName(path) != nameof(StringsAndVoiceTests) + ".cs")
        .SelectMany(path => literal.Matches(File.ReadAllText(path)).Cast<Match>().Select(m => (key: m.Groups[1].Value, file: Path.GetFileName(path))))
        // A key ending in "." is a prefix completed at runtime (checked in ComposedKeys_Exist).
        .Where(x => !x.key.EndsWith(".") && !Strings.Has(x.key))
        .Select(x => $"{x.key} ({x.file})")
        .Distinct()
        .ToList();
      Assert.That(missing, Is.Empty, string.Join("\n", missing));
    }

    [Test]
    public void ComposedKeys_Exist()
    {
      // Keys built at runtime: "ready.issue." + FramingIssue, "onboarding.N.title/body", the
      // ternary-selected ones in the session and intro screens.
      foreach (FramingIssue issue in Enum.GetValues(typeof(FramingIssue)))
      {
        if (issue != FramingIssue.None)
        {
          Assert.That(Strings.Has("ready.issue." + issue), $"ready.issue.{issue}");
        }
      }
      for (var page = 1; page <= 3; page++)
      {
        Assert.That(Strings.Has($"onboarding.{page}.title") && Strings.Has($"onboarding.{page}.body"), $"onboarding page {page}");
      }
      foreach (var key in new[]
               {
                 "ready.body.upper", "ready.body.lying", "ready.body.full", "ready.angle.side", "ready.angle.front", "ready.angle.any",
                 "session.rep.good", "session.rep.check", "summary.complete", "summary.stopped", "summary.saved", "summary.notSaved",
                 "intro.distance.upper", "intro.distance.full", "countdown.resume", "countdown.get", "history.today", "history.week",
                 "history.earlier", "history.detail.front", "history.detail.rear", "onboarding.start", "common.next",
               })
      {
        Assert.That(Strings.Has(key), key);
      }
    }

    [Test]
    public void FormatArguments_MatchPlaceholders()
    {
      Assert.That(Strings.F("result.reps", 8, 10), Is.EqualTo("8/10 reps"));
      Assert.That(Strings.F("home.streak", 3), Is.EqualTo("3-day streak"));
      Assert.That(Strings.T("no.such.key"), Is.EqualTo("no.such.key"));
    }

    [TestCase("pause", VoiceCommand.Pause)]
    [TestCase("Pause.", VoiceCommand.Pause)]
    [TestCase("hold on a second", VoiceCommand.Pause)]
    [TestCase("resume", VoiceCommand.Resume)]
    [TestCase("ok continue", VoiceCommand.Resume)]
    [TestCase("stop", VoiceCommand.Stop)]
    [TestCase("finish", VoiceCommand.Stop)]
    [TestCase("end session", VoiceCommand.Stop)]
    public void VoiceCommands_AreRecognised(string phrase, VoiceCommand expected)
    {
      Assert.That(VoiceCommandParser.Parse(phrase), Is.EqualTo(expected));
    }

    [TestCase("")]
    [TestCase(null)]
    [TestCase("unstoppable")]
    [TestCase("that was a good squat")]
    [TestCase("paused")]
    public void OtherSpeech_IsIgnored(string phrase)
    {
      Assert.That(VoiceCommandParser.Parse(phrase), Is.Null);
    }
  }
}
