using System.Collections.Generic;
using NUnit.Framework;

namespace RehabLens.Core.Tests
{
  public class RepCounterTests
  {
    private static List<RepEvent> Feed(RepCounter counter, float[] values, double step = 0.1)
    {
      var events = new List<RepEvent>();
      for (var i = 0; i < values.Length; i++)
      {
        var e = counter.Update(values[i], i * step);
        if (e != RepEvent.None)
        {
          events.Add(e);
        }
      }
      return events;
    }

    [Test]
    public void DecreasingMetric_CountsFullCycles()
    {
      // Squat-style: rest >= 155, peak <= 100.
      var counter = new RepCounter(155, 100, 0.5f, 0.4f);
      var cycle = new float[] { 170, 160, 140, 120, 100, 95, 110, 130, 150, 160, 170 };
      var values = new List<float>();
      for (var i = 0; i < 3; i++)
      {
        values.AddRange(cycle);
      }
      Feed(counter, values.ToArray());
      Assert.That(counter.Count, Is.EqualTo(3));
    }

    [Test]
    public void IncreasingMetric_CountsFullCycles()
    {
      // Jumping-jack style: rest <= 50, peak >= 135.
      var counter = new RepCounter(50, 135, 0.3f, 0.4f);
      var events = Feed(counter, new float[] { 20, 40, 80, 120, 140, 160, 120, 60, 30, 70, 150, 40 }, 0.2);
      Assert.That(counter.Count, Is.EqualTo(2));
      Assert.That(events, Has.Member(RepEvent.Completed));
    }

    [Test]
    public void DoesNotCountUntilFirstSeenAtRest()
    {
      var counter = new RepCounter(155, 100, 0.1f, 0.4f);
      // Starts at the bottom of a squat: that half-rep must not count.
      Feed(counter, new float[] { 90, 95, 130, 160, 170 });
      Assert.That(counter.Count, Is.EqualTo(0));
      Assert.That(counter.Phase, Is.EqualTo(RepPhase.Rest));
    }

    [Test]
    public void NoiseInsideTheHysteresisBand_DoesNotCount()
    {
      var counter = new RepCounter(155, 100, 0.1f, 0.4f);
      var events = Feed(counter, new float[] { 170, 154, 156, 153, 157, 150, 160, 101, 156, 102, 158 });
      Assert.That(counter.Count, Is.EqualTo(0));
      Assert.That(events, Has.No.Member(RepEvent.Completed));
    }

    [Test]
    public void ShallowRep_IsReportedAsPartial()
    {
      var counter = new RepCounter(155, 100, 0.1f, 0.4f);
      // Gets to 120 (35/55 = 64% of the way) and comes back up.
      var events = Feed(counter, new float[] { 170, 150, 130, 120, 140, 160 });
      Assert.That(counter.Count, Is.EqualTo(0));
      Assert.That(events, Has.Member(RepEvent.Partial));
    }

    [Test]
    public void TinyDip_IsNeitherRepNorPartial()
    {
      var counter = new RepCounter(155, 100, 0.1f, 0.4f);
      var events = Feed(counter, new float[] { 170, 150, 145, 160 });
      Assert.That(events, Has.No.Member(RepEvent.Partial));
      Assert.That(counter.Count, Is.EqualTo(0));
    }

    [Test]
    public void TooFastCycle_IsIgnored()
    {
      var counter = new RepCounter(155, 100, 1.0f, 0.4f);
      var events = Feed(counter, new float[] { 170, 90, 170 }, 0.1);
      Assert.That(counter.Count, Is.EqualTo(0));
      Assert.That(events, Has.Member(RepEvent.TooFast));
    }
  }
}
