using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RehabLens.Core.Tests
{
  /// <summary>Validates the shipped exercise assets and the config compiler's error handling.</summary>
  public class ExerciseConfigTests
  {
    private static readonly string[] RequiredExercises =
    {
      "Squats", "Push-ups", "Lunges", "Plank", "Bicep Curls", "Shoulder Press", "Jumping Jacks", "Sit-ups", "Mountain Climbers", "High Knees",
    };

    [Test]
    public void AllTenExercisesLoadWithoutErrors()
    {
      var errors = new List<string>();
      var exercises = TestCatalog.LoadAll(errors);
      Assert.That(errors, Is.Empty, string.Join("\n", errors));
      Assert.That(exercises.Select(e => e.DisplayName), Is.EquivalentTo(RequiredExercises));
      Assert.That(exercises.Select(e => e.Id).Distinct().Count(), Is.EqualTo(exercises.Count));
      Assert.That(exercises.Select(e => e.Order), Is.Ordered);
    }

    [Test]
    public void EveryCatalogAssetValidates()
    {
      foreach (var asset in TestCatalog.Asset().exercises)
      {
        Assert.That(asset, Is.Not.Null, "catalog has an empty slot");
        Assert.That(asset.Validate(), Is.Null, asset.name);
      }
    }

    [Test]
    public void ShippedConfigsHaveSaneSettings()
    {
      foreach (var e in TestCatalog.LoadAll())
      {
        Assert.That(e.Instructions, Is.Not.Empty, e.Id);
        Assert.That(e.KeyCues, Is.Not.Empty, e.Id);
        Assert.That(e.CameraHint, Is.Not.Empty, e.Id);
        Assert.That(e.Segments, Is.Not.Empty, e.Id);
        if (e.Mode == ExerciseMode.Reps)
        {
          Assert.That(e.TargetReps, Is.GreaterThan(0), e.Id);
          Assert.That(e.PartialCue, Is.Not.Empty, e.Id);
          if (e.Primary.Type == MetricType.Angle)
          {
            Assert.That(e.RestThreshold, Is.InRange(0f, 180f), e.Id);
            Assert.That(e.PeakThreshold, Is.InRange(0f, 180f), e.Id);
            Assert.That(Math.Abs(e.RestThreshold - e.PeakThreshold), Is.GreaterThanOrEqualTo(25f), $"{e.Id}: hysteresis band too narrow");
          }
        }
        else
        {
          Assert.That(e.TargetHoldSeconds, Is.GreaterThan(0f), e.Id);
          Assert.That(e.PositionChecks, Is.Not.Empty, e.Id);
        }
        foreach (var rule in e.FormRules)
        {
          Assert.That(rule.Highlight, Is.Not.Empty, $"{e.Id}/{rule.Id}");
          Assert.That(rule.MinDurationSeconds, Is.GreaterThan(0f), $"{e.Id}/{rule.Id}: faults must persist before being reported");
        }
      }
    }

    [Test]
    public void ExpectedModes()
    {
      var byId = TestCatalog.LoadAll().ToDictionary(e => e.Id);
      Assert.That(byId["plank"].Mode, Is.EqualTo(ExerciseMode.Hold));
      Assert.That(byId["mountain_climber"].PerSide, Is.True);
      Assert.That(byId["high_knees"].PerSide, Is.True);
      Assert.That(byId["bicep_curl"].Framing, Is.EqualTo(FramingMode.UpperBody));
      Assert.That(byId["pushup"].Framing, Is.EqualTo(FramingMode.Lying));
      Assert.That(byId["squat"].PerSide, Is.False);
    }

    [Test]
    public void ValidConfigCompiles()
    {
      var def = TestConfigs.Compile(TestConfigs.SquatLike());
      Assert.That(def.Primary.Joints, Is.EqualTo(new[] { PoseLandmark.LeftHip, PoseLandmark.LeftKnee, PoseLandmark.LeftAnkle }));
      Assert.That(def.Primary.MirroredJoints, Is.EqualTo(new[] { PoseLandmark.RightHip, PoseLandmark.RightKnee, PoseLandmark.RightAnkle }));
    }

    private static void ExpectError(Action<ExerciseConfig> breakIt, string expectedFragment)
    {
      var config = TestConfigs.SquatLike();
      breakIt(config);
      var e = Assert.Throws<FormatException>(() => ExerciseDefinition.Compile(config));
      Assert.That(e.Message, Does.Contain(expectedFragment));
    }

    [Test]
    public void InvalidConfigsFailWithAUsefulMessage()
    {
      ExpectError(c => c.primary.joints = new[] { PoseLandmark.LeftKnee }, "exactly 3");
      ExpectError(c => c.primary.side = (MetricSide)99, "side");
      ExpectError(c => c.mode = (ExerciseMode)7, "mode");
      ExpectError(c => c.rep.peakThreshold = c.rep.restThreshold, "must differ");
      ExpectError(c => c.rep.partialFraction = 1.5f, "partialFraction");
      ExpectError(c => c.id = "", "id is required");
      ExpectError(c => c.formRules[0].cue = " ", "cue is required");
      ExpectError(c => c.formRules = new[] { c.formRules[0], c.formRules[0] }, "duplicate rule id");
      ExpectError(c => c.formRules[0].min = 200, "min must be <= max");
    }

    [Test]
    public void PerSideRequiresBothSides()
    {
      var config = TestConfigs.SquatLike();
      config.rep.perSide = true;
      Assert.Throws<FormatException>(() => ExerciseDefinition.Compile(config));
      config.primary.side = MetricSide.Average;
      Assert.DoesNotThrow(() => ExerciseDefinition.Compile(config));
    }

    [Test]
    public void RightSideRule_HighlightsTheRightSide()
    {
      var config = TestConfigs.SquatLike();
      config.formRules = new[]
      {
        TestConfigs.Rule("r", TestConfigs.Angle(PoseLandmark.LeftShoulder, PoseLandmark.LeftElbow, PoseLandmark.LeftWrist, MetricSide.Right),
          0, 90, RulePhase.Any, "c", 0.4f, PoseLandmark.LeftElbow),
      };
      var rule = ExerciseDefinition.Compile(config).FormRules.Single();
      Assert.That(rule.Highlight, Is.EqualTo(new[] { PoseLandmark.RightElbow }));
      Assert.That(rule.Range.Metric.JointsFor(false), Is.EqualTo(new[] { PoseLandmark.RightShoulder, PoseLandmark.RightElbow, PoseLandmark.RightWrist }));
    }

    [Test]
    public void CatalogSkipsInvalidAndDuplicateExercises()
    {
      var catalog = UnityEngine.ScriptableObject.CreateInstance<ExerciseCatalog>();
      var good = UnityEngine.ScriptableObject.CreateInstance<ExerciseDefinitionAsset>();
      good.config = TestConfigs.SquatLike();
      var duplicate = UnityEngine.ScriptableObject.CreateInstance<ExerciseDefinitionAsset>();
      duplicate.config = TestConfigs.SquatLike();
      var broken = UnityEngine.ScriptableObject.CreateInstance<ExerciseDefinitionAsset>();
      broken.config = TestConfigs.SquatLike();
      broken.config.id = "broken";
      broken.config.primary.joints = new PoseLandmark[0];
      catalog.exercises.AddRange(new[] { good, duplicate, broken, null });

      UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
      var errors = new List<string>();
      var loaded = catalog.LoadAll(errors);
      UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
      Assert.That(loaded.Select(e => e.Id), Is.EqualTo(new[] { "t_squat" }));
      Assert.That(errors, Has.Count.EqualTo(2));
    }
  }
}
