using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace RehabLens.Core
{
  /// <summary>One recorded frame: flattened landmark arrays.</summary>
  public class RecordedFrame
  {
    public double t;
    public bool hasPose;
    public bool hasScreen;
    /// <summary>33 × (x, y, z) world landmarks.</summary>
    public float[] w;
    /// <summary>33 × (x, y, z) normalized image landmarks.</summary>
    public float[] i;
    /// <summary>33 visibilities.</summary>
    public float[] v;
    /// <summary>33 × (x, y) upright screen positions, when hasScreen.</summary>
    public float[] s;
  }

  /// <summary>
  ///   A landmark recording made with the in-app debug recorder: exactly the frames the session
  ///   tracker saw (after smoothing and screen projection), so replaying it reproduces the app's
  ///   counting. Stored in the binary .rlrec format (see <see cref="Write" />). To turn one into a
  ///   regression test, label it in the Editor (RehabLens > Label Recordings) and keep it in
  ///   Assets/Scripts/Tests/EditMode/Recordings/.
  /// </summary>
  public class LandmarkRecording
  {
    public const string Extension = ".rlrec";
    private static readonly byte[] Magic = { (byte)'R', (byte)'L', (byte)'R', (byte)'E', (byte)'C' };
    public const int FormatVersion = 1;

    public string exerciseId = "";
    public string device = "";
    public string appVersion = "";
    public string recordedAtUtc = "";
    public int imageWidth;
    public int imageHeight;
    public int screenWidth;
    public int screenHeight;
    /// <summary>Fill in after recording: how many reps were really done, or seconds held for Hold exercises (-1 = not labelled).</summary>
    public int expectedReps = -1;
    /// <summary>Fill in after recording: cues (or parts of them) that should have been flagged.</summary>
    public string[] expectedFaults = Array.Empty<string>();
    public string notes = "";
    public List<RecordedFrame> frames = new List<RecordedFrame>();

    public bool IsLabelled => expectedReps >= 0;

    public double DurationSeconds => frames.Count > 1 ? frames[frames.Count - 1].t - frames[0].t : 0.0;

    public void Add(PoseFrame frame)
    {
      var f = new RecordedFrame
      {
        t = frame.Timestamp,
        hasPose = frame.HasPose,
        hasScreen = frame.HasScreen,
        w = new float[PoseLandmarks.Count * 3],
        i = new float[PoseLandmarks.Count * 3],
        v = new float[PoseLandmarks.Count],
        s = frame.HasScreen ? new float[PoseLandmarks.Count * 2] : Array.Empty<float>(),
      };
      for (var k = 0; k < PoseLandmarks.Count; k++)
      {
        f.w[k * 3] = frame.World[k].x;
        f.w[k * 3 + 1] = frame.World[k].y;
        f.w[k * 3 + 2] = frame.World[k].z;
        f.i[k * 3] = frame.Image[k].x;
        f.i[k * 3 + 1] = frame.Image[k].y;
        f.i[k * 3 + 2] = frame.Image[k].z;
        f.v[k] = frame.Visibility[k];
        if (frame.HasScreen)
        {
          f.s[k * 2] = frame.Screen[k].x;
          f.s[k * 2 + 1] = frame.Screen[k].y;
        }
      }
      frames.Add(f);
      imageWidth = frame.ImageWidth;
      imageHeight = frame.ImageHeight;
    }

    /// <summary>Writes recorded frame <paramref name="index" /> into <paramref name="frame" />.</summary>
    public void Load(int index, PoseFrame frame)
    {
      var f = frames[index];
      frame.Timestamp = f.t;
      frame.HasPose = f.hasPose;
      frame.HasScreen = f.hasScreen && f.s != null && f.s.Length >= PoseLandmarks.Count * 2;
      frame.ImageWidth = Math.Max(1, imageWidth);
      frame.ImageHeight = Math.Max(1, imageHeight);
      for (var k = 0; k < PoseLandmarks.Count; k++)
      {
        frame.World[k] = new Vector3(f.w[k * 3], f.w[k * 3 + 1], f.w[k * 3 + 2]);
        frame.Image[k] = new Vector3(f.i[k * 3], f.i[k * 3 + 1], f.i[k * 3 + 2]);
        frame.Visibility[k] = f.v[k];
        frame.Screen[k] = frame.HasScreen ? new Vector2(f.s[k * 2], f.s[k * 2 + 1]) : Vector2.zero;
      }
    }

    /// <summary>Runs a fresh tracker for <paramref name="exercise" /> over every frame.</summary>
    public ExerciseSessionTracker Replay(ExerciseDefinition exercise, Action<TrackerEvent> onEvent = null)
    {
      var tracker = new ExerciseSessionTracker(exercise);
      if (onEvent != null)
      {
        tracker.EventRaised += onEvent;
      }
      var frame = new PoseFrame();
      for (var k = 0; k < frames.Count; k++)
      {
        Load(k, frame);
        tracker.Update(frame);
      }
      return tracker;
    }

    // .rlrec format, little-endian (BinaryWriter):
    //   "RLREC" magic, int32 format version (1)
    //   header strings (BinaryWriter length-prefixed UTF-8): exerciseId, device, appVersion, recordedAtUtc, notes
    //   int32 imageWidth, imageHeight, screenWidth, screenHeight, expectedReps
    //   int32 expectedFaults count, then each string
    //   int32 frame count, then per frame:
    //     double t, byte flags (1 = hasPose, 2 = hasScreen),
    //     99 floats world, 99 floats image, 33 floats visibility, and 66 floats screen if hasScreen.

    public void Write(Stream stream)
    {
      using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
      writer.Write(Magic);
      writer.Write(FormatVersion);
      writer.Write(exerciseId ?? "");
      writer.Write(device ?? "");
      writer.Write(appVersion ?? "");
      writer.Write(recordedAtUtc ?? "");
      writer.Write(notes ?? "");
      writer.Write(imageWidth);
      writer.Write(imageHeight);
      writer.Write(screenWidth);
      writer.Write(screenHeight);
      writer.Write(expectedReps);
      var faults = expectedFaults ?? Array.Empty<string>();
      writer.Write(faults.Length);
      foreach (var fault in faults)
      {
        writer.Write(fault ?? "");
      }
      writer.Write(frames.Count);
      foreach (var f in frames)
      {
        var hasScreen = f.hasScreen && f.s != null && f.s.Length >= PoseLandmarks.Count * 2;
        writer.Write(f.t);
        writer.Write((byte)((f.hasPose ? 1 : 0) | (hasScreen ? 2 : 0)));
        WriteFloats(writer, f.w, PoseLandmarks.Count * 3);
        WriteFloats(writer, f.i, PoseLandmarks.Count * 3);
        WriteFloats(writer, f.v, PoseLandmarks.Count);
        if (hasScreen)
        {
          WriteFloats(writer, f.s, PoseLandmarks.Count * 2);
        }
      }
    }

    public static LandmarkRecording Read(Stream stream)
    {
      using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
      var magic = reader.ReadBytes(Magic.Length);
      if (magic.Length != Magic.Length || magic[0] != Magic[0] || magic[1] != Magic[1] || magic[2] != Magic[2] || magic[3] != Magic[3] || magic[4] != Magic[4])
      {
        throw new InvalidDataException("Not a RehabLens recording (.rlrec)");
      }
      var version = reader.ReadInt32();
      if (version != FormatVersion)
      {
        throw new InvalidDataException($"Unsupported .rlrec version {version}");
      }
      var r = new LandmarkRecording
      {
        exerciseId = reader.ReadString(),
        device = reader.ReadString(),
        appVersion = reader.ReadString(),
        recordedAtUtc = reader.ReadString(),
        notes = reader.ReadString(),
        imageWidth = reader.ReadInt32(),
        imageHeight = reader.ReadInt32(),
        screenWidth = reader.ReadInt32(),
        screenHeight = reader.ReadInt32(),
        expectedReps = reader.ReadInt32(),
      };
      var faultCount = Checked(reader.ReadInt32(), 10_000);
      r.expectedFaults = new string[faultCount];
      for (var k = 0; k < faultCount; k++)
      {
        r.expectedFaults[k] = reader.ReadString();
      }
      var frameCount = Checked(reader.ReadInt32(), 10_000_000);
      r.frames = new List<RecordedFrame>(frameCount);
      for (var k = 0; k < frameCount; k++)
      {
        var t = reader.ReadDouble();
        var flags = reader.ReadByte();
        var f = new RecordedFrame
        {
          t = t,
          hasPose = (flags & 1) != 0,
          hasScreen = (flags & 2) != 0,
          w = ReadFloats(reader, PoseLandmarks.Count * 3),
          i = ReadFloats(reader, PoseLandmarks.Count * 3),
          v = ReadFloats(reader, PoseLandmarks.Count),
        };
        f.s = f.hasScreen ? ReadFloats(reader, PoseLandmarks.Count * 2) : Array.Empty<float>();
        r.frames.Add(f);
      }
      return r;
    }

    public void Save(string path)
    {
      var directory = Path.GetDirectoryName(path);
      if (!string.IsNullOrEmpty(directory))
      {
        Directory.CreateDirectory(directory);
      }
      // Write-then-swap so relabelling a file can't leave half of it on disk.
      var temp = path + ".tmp";
      using (var stream = File.Create(temp))
      {
        Write(stream);
      }
      if (File.Exists(path))
      {
        File.Replace(temp, path, null);
      }
      else
      {
        File.Move(temp, path);
      }
    }

    public static LandmarkRecording LoadFile(string path)
    {
      using var stream = File.OpenRead(path);
      return Read(stream);
    }

    private static int Checked(int count, int max)
    {
      if (count < 0 || count > max)
      {
        throw new InvalidDataException($"Corrupt .rlrec (count {count})");
      }
      return count;
    }

    private static void WriteFloats(BinaryWriter writer, float[] values, int count)
    {
      for (var k = 0; k < count; k++)
      {
        writer.Write(values != null && k < values.Length ? values[k] : 0f);
      }
    }

    private static float[] ReadFloats(BinaryReader reader, int count)
    {
      var values = new float[count];
      for (var k = 0; k < count; k++)
      {
        values[k] = reader.ReadSingle();
      }
      return values;
    }
  }
}
