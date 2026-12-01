namespace RehabLens.Core
{
  /// <summary>
  ///   Keeps the last frame that had a pose for a short grace period, so one dropped detection
  ///   doesn't blink the skeleton off or restart the getting-ready check. Only for what is shown and
  ///   for framing: the session tracker still gets every frame, including the ones with no pose.
  /// </summary>
  public sealed class PoseHold
  {
    /// <summary>A few frames at 30 fps: long enough for a dropout, too short to look frozen.</summary>
    public const double GraceSeconds = 0.3;

    private readonly PoseFrame _last = new PoseFrame();
    private double _seenAt = double.NegativeInfinity;

    /// <param name="now">Seconds on the caller's clock (the same one passed to <see cref="Current" />).</param>
    public void Observe(PoseFrame frame, double now)
    {
      if (frame.HasPose)
      {
        _last.CopyFrom(frame);
        _seenAt = now;
      }
    }

    /// <summary>The most recent pose if it's still within the grace period, otherwise null.</summary>
    public PoseFrame Current(double now) => now - _seenAt < GraceSeconds ? _last : null;

    public void Clear() => _seenAt = double.NegativeInfinity;
  }
}
