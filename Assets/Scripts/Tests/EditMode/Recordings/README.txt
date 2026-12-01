Landmark recordings for replay tests (RecordingReplayTests). Binary .rlrec files (see LandmarkRecording.cs).

1. On the phone, start an exercise, tap the exercise name in the session title bar 5 times to open the
   debug panel, tap "Record landmarks", do the set, then tap "Stop & save" (leaving the exercise also saves).
2. Pull the files:
     adb pull /sdcard/Android/data/<package>/files/recordings
3. In Unity: RehabLens > Label Recordings > "Import .rlrec…". Enter the reps you actually did (for Plank:
   the seconds held in good form), optionally the cues that should be flagged (e.g. "knees out"), a short
   note (what you did, camera position, lighting), and Save label.
4. Each labelled file in this folder becomes an EditMode test:
     Window > General > Test Runner > EditMode > RecordingReplayTests
   Unlabelled files (expected count -1) are reported as ignored.

Tuning loop: "Replay with current thresholds" in the window shows what the app counts now. Adjust the
exercise asset (Assets/RehabLens/Exercises/<id>.asset) in the Inspector, replay again, then run the tests.
