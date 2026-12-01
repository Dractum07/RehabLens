using NUnit.Framework;

namespace RehabLens.Core.Tests
{
  public class PoseHoldTests
  {
    [Test]
    public void OneDroppedDetection_KeepsTheLastPose()
    {
      var hold = new PoseHold();
      var frame = TestPoses.Visible();
      hold.Observe(frame, 10.0);
      frame.HasPose = false;
      hold.Observe(frame, 10.033);

      Assert.That(hold.Current(10.033), Is.Not.Null);
      Assert.That(hold.Current(10.033).HasPose, Is.True, "the kept copy isn't overwritten by the empty frame");
    }

    [Test]
    public void ALongerLoss_DropsThePose()
    {
      var hold = new PoseHold();
      hold.Observe(TestPoses.Visible(), 10.0);

      Assert.That(hold.Current(10.0 + PoseHold.GraceSeconds + 0.01), Is.Null);
    }

    [Test]
    public void NothingSeen_OrCleared_HasNoPose()
    {
      var hold = new PoseHold();
      Assert.That(hold.Current(0.0), Is.Null);

      hold.Observe(TestPoses.Visible(), 1.0);
      hold.Clear();
      Assert.That(hold.Current(1.0), Is.Null);
    }
  }
}
