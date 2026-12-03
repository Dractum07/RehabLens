using System;
using System.IO;
using System.Linq;
using RehabLens.Core;
using UnityEditor;
using UnityEngine;

namespace RehabLens.EditorTools
{
  /// <summary>
  ///   Labels binary landmark recordings (.rlrec) for the replay tests: pick a recording, enter the
  ///   reps really done (or seconds held) and the cues that should be flagged, Replay to see what
  ///   the current thresholds count, Save. The tuning loop is record on the phone → import here →
  ///   label → replay → adjust the exercise asset in the Inspector → replay again.
  ///   Menu: RehabLens > Label Recordings.
  /// </summary>
  public class RecordingLabelWindow : EditorWindow
  {
    private const string RecordingsFolder = "Assets/Scripts/Tests/EditMode/Recordings";

    private string[] _files = Array.Empty<string>();
    private int _selected = -1;
    private LandmarkRecording _recording;
    private string _faultsText = "";
    private string _replayResult = "";
    private Vector2 _listScroll;
    private Vector2 _detailScroll;

    [MenuItem("RehabLens/Label Recordings")]
    private static void Open() => GetWindow<RecordingLabelWindow>("Label Recordings").Refresh();

    private void OnEnable() => Refresh();

    private void Refresh()
    {
      Directory.CreateDirectory(RecordingsFolder);
      _files = Directory.GetFiles(RecordingsFolder, "*" + LandmarkRecording.Extension).OrderBy(p => p).ToArray();
      if (_selected >= _files.Length)
      {
        _selected = -1;
        _recording = null;
      }
    }

    private void OnGUI()
    {
      using (new EditorGUILayout.HorizontalScope())
      {
        if (GUILayout.Button("Import .rlrec…", GUILayout.Width(120)))
        {
          Import();
        }
        if (GUILayout.Button("Refresh", GUILayout.Width(80)))
        {
          Refresh();
        }
        if (GUILayout.Button("Open folder", GUILayout.Width(100)))
        {
          EditorUtility.RevealInFinder(RecordingsFolder);
        }
      }
      EditorGUILayout.HelpBox("Pull recordings from the phone with:\nadb pull /sdcard/Android/data/<package>/files/recordings", MessageType.None);

      using (new EditorGUILayout.HorizontalScope())
      {
        using (var scroll = new EditorGUILayout.ScrollViewScope(_listScroll, GUILayout.Width(240)))
        {
          _listScroll = scroll.scrollPosition;
          for (var i = 0; i < _files.Length; i++)
          {
            var name = Path.GetFileNameWithoutExtension(_files[i]);
            if (GUILayout.Toggle(i == _selected, name, "Button") && i != _selected)
            {
              Select(i);
            }
          }
          if (_files.Length == 0)
          {
            GUILayout.Label("No recordings yet.", EditorStyles.miniLabel);
          }
        }
        using (var scroll = new EditorGUILayout.ScrollViewScope(_detailScroll))
        {
          _detailScroll = scroll.scrollPosition;
          DrawDetail();
        }
      }
    }

    private void Select(int index)
    {
      _selected = index;
      _replayResult = "";
      try
      {
        _recording = LandmarkRecording.LoadFile(_files[index]);
        _faultsText = string.Join(", ", _recording.expectedFaults ?? Array.Empty<string>());
      }
      catch (Exception e) when (e is IOException || e is InvalidDataException)
      {
        _recording = null;
        _replayResult = "Couldn't read this file: " + e.Message;
      }
    }

    private void DrawDetail()
    {
      if (_recording == null)
      {
        GUILayout.Label(string.IsNullOrEmpty(_replayResult) ? "Select a recording." : _replayResult);
        return;
      }
      var r = _recording;
      EditorGUILayout.LabelField("Exercise", r.exerciseId);
      EditorGUILayout.LabelField("Recorded", $"{r.recordedAtUtc} on {r.device} (app {r.appVersion})");
      EditorGUILayout.LabelField("Frames", $"{r.frames.Count} ({r.DurationSeconds:0.0} s), image {r.imageWidth}x{r.imageHeight}, screen {r.screenWidth}x{r.screenHeight}");
      EditorGUILayout.Space();

      var exercise = FindExercise(r.exerciseId);
      var unit = exercise != null && exercise.Mode == ExerciseMode.Hold ? "Seconds held in good form" : "Reps actually done";
      r.expectedReps = EditorGUILayout.IntField(new GUIContent(unit, "-1 = not labelled (the test is skipped)"), r.expectedReps);
      _faultsText = EditorGUILayout.TextField(new GUIContent("Expected faults", "Comma-separated parts of cues that should be flagged, e.g. knees out"), _faultsText);
      EditorGUILayout.LabelField("Notes (what you did, camera position, lighting)");
      r.notes = EditorGUILayout.TextArea(r.notes ?? "", GUILayout.MinHeight(60));

      using (new EditorGUILayout.HorizontalScope())
      {
        if (GUILayout.Button("Save label"))
        {
          r.expectedFaults = _faultsText.Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).ToArray();
          r.Save(_files[_selected]);
          AssetDatabase.Refresh();
          ShowNotification(new GUIContent("Saved"));
        }
        using (new EditorGUI.DisabledScope(exercise == null))
        {
          if (GUILayout.Button("Replay with current thresholds"))
          {
            _replayResult = Replay(r, exercise);
          }
        }
      }
      if (exercise == null)
      {
        EditorGUILayout.HelpBox($"No exercise '{r.exerciseId}' in the catalogue.", MessageType.Warning);
      }
      if (!string.IsNullOrEmpty(_replayResult))
      {
        EditorGUILayout.HelpBox(_replayResult, MessageType.Info);
      }
    }

    private static ExerciseDefinition FindExercise(string id)
    {
      var catalog = AssetDatabase.LoadAssetAtPath<ExerciseCatalog>(DefaultExercises.CatalogPath);
      return catalog != null ? catalog.LoadAll().FirstOrDefault(e => e.Id == id) : null;
    }

    private static string Replay(LandmarkRecording r, ExerciseDefinition exercise)
    {
      var tracker = r.Replay(exercise);
      var counted = exercise.Mode == ExerciseMode.Hold ? $"{tracker.HoldSeconds:0.0} s held (in position {tracker.TimeInPositionSeconds:0.0} s)"
        : $"{tracker.Reps} reps ({tracker.GoodReps} clean, {tracker.PartialReps} incomplete)";
      var faults = tracker.FaultCounts.Count == 0 ? "none" : string.Join("\n  ", tracker.FaultCounts.Select(kv => $"{kv.Key} ×{kv.Value}"));
      var verdict = r.IsLabelled
        ? Math.Abs((exercise.Mode == ExerciseMode.Hold ? Mathf.FloorToInt(tracker.HoldSeconds) : tracker.Reps) - r.expectedReps) <= 1 ? "PASS (±1)" : "FAIL"
        : "not labelled";
      return $"Counted: {counted}\nForm: {tracker.AccuracyPercent:0}%\nFlagged:\n  {faults}\nTest: {verdict}";
    }

    private void Import()
    {
      var path = EditorUtility.OpenFilePanel("Import recording", "", "rlrec");
      if (string.IsNullOrEmpty(path))
      {
        return;
      }
      var target = Path.Combine(RecordingsFolder, Path.GetFileName(path));
      File.Copy(path, target, overwrite: true);
      AssetDatabase.Refresh();
      Refresh();
      Select(Array.IndexOf(_files, _files.FirstOrDefault(f => Path.GetFileName(f) == Path.GetFileName(target))));
    }
  }
}
