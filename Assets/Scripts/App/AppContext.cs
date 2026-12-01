using System.Collections.Generic;
using RehabLens.Core;
using RehabLens.Feedback;
using RehabLens.UI;

namespace RehabLens.App
{
  /// <summary>
  ///   What screens share: the services (history, camera pipeline, audio, voice, haptics), the
  ///   exercise catalogue, app-wide UI (snackbar, dialog, edge glow) and the current selection.
  ///   Created and owned by <see cref="RehabAppController" />.
  /// </summary>
  public sealed class AppContext
  {
    public Navigator Nav;
    public List<ExerciseDefinition> Exercises = new List<ExerciseDefinition>();
    public List<string> LoadErrors = new List<string>();
    public HistoryService History;
    public HapticsService Haptics;
    public FeedbackAudio Audio;
    public CueSpeaker Speaker;
    public ExercisePipeline Pipeline;
    public SkeletonFeedbackGraphic Overlay;
    public DebugOverlay Debug;
    public VoiceCommands Voice;
    public Snackbar Snackbar;
    public Dialog Dialog;
    public EdgeGlow Glow;

    /// <summary>The exercise picked on Home (Intro, Session and Summary use it).</summary>
    public ExerciseDefinition Selected;

    /// <summary>The session just finished (Summary) and whether it was saved.</summary>
    public SessionRecord LastSession;
    public bool LastSessionSaved;

    /// <summary>The session opened from History.</summary>
    public SessionRecord DetailSession;

    public ExerciseDefinition ExerciseById(string id)
    {
      foreach (var e in Exercises)
      {
        if (e.Id == id)
        {
          return e;
        }
      }
      return null;
    }

    public void OpenExercise(ExerciseDefinition exercise)
    {
      Selected = exercise;
      Nav.Show(ScreenId.Intro);
    }

    public void StartSession(ExerciseDefinition exercise)
    {
      Selected = exercise;
      Nav.Show(ScreenId.Session);
    }

    public void Toast(string message) => Snackbar.Show(message);
  }
}
