using NUnit.Framework;
using UnityEngine;

namespace RehabLens.Core.Tests
{
  public class PoseSmoothingTests
  {
    [Test]
    public void OneEuro_ReducesJitterOnAStillJoint()
    {
      var filter = new OneEuroFilter();
      var random = new System.Random(1);
      float rawVariance = 0f, filteredVariance = 0f;
      for (var i = 0; i < 300; i++)
      {
        var noise = (float)(random.NextDouble() - 0.5) * 0.02f;
        var filtered = filter.Filter(0.5f + noise, i / 30.0, 1.2f, 1.5f, 1f);
        if (i > 30)
        {
          rawVariance += noise * noise;
          filteredVariance += (filtered - 0.5f) * (filtered - 0.5f);
        }
      }
      Assert.That(filteredVariance, Is.LessThan(rawVariance * 0.3f));
    }

    [Test]
    public void OneEuro_FollowsFastMovementClosely()
    {
      var filter = new OneEuroFilter();
      float last = 0f;
      // A joint sweeping 1 image-height per second.
      for (var i = 0; i <= 30; i++)
      {
        last = filter.Filter(i / 30f, i / 30.0, 1.2f, 1.5f, 1f);
      }
      Assert.That(1f - last, Is.LessThan(0.12f), "lag behind a 1 unit/s sweep");
    }

    [Test]
    public void PoseSmoother_RestartsAfterATrackingGap()
    {
      var smoother = new PoseSmoother();
      var frame = TestPoses.Visible(0);
      frame.Image[0] = new Vector3(0.2f, 0.2f, 0f);
      smoother.Apply(frame);
      frame.Timestamp = 2.0;
      frame.Image[0] = new Vector3(0.8f, 0.8f, 0f);
      smoother.Apply(frame);
      Assert.That(frame.Image[0].x, Is.EqualTo(0.8f).Within(1e-4f), "after a 2 s gap the new position is taken as-is");
    }

    [Test]
    public void Selector_PrefersTheLargestPerson()
    {
      var selector = new PoseSelector();
      var sizes = new[] { 0.2f, 0.7f };
      var centres = new[] { new Vector2(0.2f, 0.5f), new Vector2(0.6f, 0.5f) };
      Assert.That(selector.Select(sizes, centres, 2, 0.0), Is.EqualTo(1));
    }

    [Test]
    public void Selector_StaysLockedOnTheTrackedPerson()
    {
      var selector = new PoseSelector();
      var centres = new[] { new Vector2(0.6f, 0.5f), new Vector2(0.2f, 0.5f) };
      Assert.That(selector.Select(new[] { 0.7f, 0f }, centres, 2, 0.0), Is.EqualTo(0));
      // A slightly bigger bystander appears; the locked user is still a plausible size.
      Assert.That(selector.Select(new[] { 0.65f, 0.75f }, centres, 2, 0.1), Is.EqualTo(0));
      // The user leaves for longer than the lock timeout: switch to whoever is there.
      Assert.That(selector.Select(new[] { 0f, 0f }, centres, 2, 0.2), Is.EqualTo(-1));
      Assert.That(selector.Select(new[] { 0f, 0.75f }, centres, 2, 2.0), Is.EqualTo(1));
    }
  }
}
