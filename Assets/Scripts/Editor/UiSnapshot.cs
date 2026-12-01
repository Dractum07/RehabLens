using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RehabLens.App;
using RehabLens.Core;
using RehabLens.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using AppContext = RehabLens.App.AppContext;

namespace RehabLens.EditorTools
{
  /// <summary>
  ///   Renders every screen and designed state of the generated app scene to PNGs, at phone
  ///   (1080x2400), tablet (1600x2560) and phone-with-larger-text sizes, so layouts can be checked
  ///   without a device. Uses a throwaway history database with sample sessions and a grey stand-in
  ///   for the camera image. Nothing is saved to the scene or the user's data.
  ///   Unity.exe -batchmode -projectPath . -executeMethod RehabLens.EditorTools.UiSnapshot.CaptureFromCommandLine -snapshotDir &lt;dir&gt;
  /// </summary>
  public static class UiSnapshot
  {
    private const string ScenePath = "Assets/Scenes/ARPoseTracking.unity";

    private readonly struct Variant
    {
      public readonly string Name;
      public readonly int Width;
      public readonly int Height;
      public readonly bool LargeText;

      public Variant(string name, int width, int height, bool largeText)
      {
        Name = name;
        Width = width;
        Height = height;
        LargeText = largeText;
      }
    }

    private static readonly Variant[] Variants =
    {
      new Variant("phone", 1080, 2400, false),
      new Variant("tablet", 1600, 2560, false),
      new Variant("phone_large_text", 1080, 2400, true),
    };

    [MenuItem("RehabLens/Capture UI Snapshots")]
    private static void CaptureFromMenu()
    {
      if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
      {
        return;
      }
      var dir = Path.Combine(Path.GetTempPath(), "RehabLensSnapshots");
      Capture(dir);
      EditorUtility.RevealInFinder(dir);
    }

    public static void CaptureFromCommandLine()
    {
      try
      {
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, "-snapshotDir");
        Capture(i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Path.GetTempPath(), "RehabLensSnapshots"));
        EditorApplication.Exit(0);
      }
      catch (Exception e)
      {
        Debug.LogException(e);
        EditorApplication.Exit(1);
      }
    }

    private static void Capture(string dir)
    {
      foreach (var variant in Variants)
      {
        CaptureVariant(Path.Combine(dir, variant.Name), variant);
      }
      Debug.Log($"[UiSnapshot] Wrote snapshots to {dir}");
    }

    private static void CaptureVariant(string dir, Variant v)
    {
      Directory.CreateDirectory(dir);
      EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
      var controller = UnityEngine.Object.FindFirstObjectByType<RehabAppController>();
      if (controller == null)
      {
        throw new InvalidOperationException("RehabLens app not found; run the scene builder first.");
      }
      var uiRoot = (RectTransform)new SerializedObject(controller).FindProperty("_uiRoot").objectReferenceValue;
      var canvas = uiRoot.GetComponentInParent<Canvas>().rootCanvas;
      var camera = canvas.worldCamera;
      var scaler = canvas.GetComponent<CanvasScaler>();
      if (scaler != null)
      {
        scaler.enabled = false;
      }
      // CanvasScaler with match 0.5: scale = geometric mean of the width and height ratios.
      canvas.scaleFactor = Mathf.Sqrt(v.Width / 1080f * (v.Height / 2400f));
      var mediapipeScreen = UnityEngine.Object.FindFirstObjectByType<Mediapipe.Unity.Screen>();
      if (mediapipeScreen != null)
      {
        mediapipeScreen.gameObject.SetActive(false);
      }
      var rt = RenderTexture.GetTemporary(v.Width, v.Height, 24, RenderTextureFormat.ARGB32);
      camera.targetTexture = rt;
      camera.Render(); // sizes the canvas for this resolution

      var data = Path.Combine(Path.GetTempPath(), "RehabLensSnapshotData_" + Guid.NewGuid().ToString("N"));
      Directory.CreateDirectory(data);
      // Built with the setting already on, as the app does at launch.
      var largeTextWas = UserSettings.LargeText;
      UserSettings.LargeText = v.LargeText;
      var app = controller.Initialize(data);
      try
      {
        UiAnimator.ReduceMotion = true;
        var stand = CameraStandIn(canvas, uiRoot);
        stand.SetActive(false);
        AddSampleSessions(app);
        var squat = app.ExerciseById("squat");
        var plank = app.ExerciseById("plank");
        var n = 0;
        void Shot(string name) => Render(camera, canvas, rt, Path.Combine(dir, $"{++n:00}_{name}.png"));

        app.Nav.Reset(ScreenId.Onboarding);
        var onboarding = app.Nav.Get<OnboardingScreen>(ScreenId.Onboarding);
        for (var page = 0; page < 3; page++)
        {
          onboarding.PreviewPage(page);
          Shot($"onboarding_{page + 1}");
        }

        app.Nav.Reset(ScreenId.Home);
        Shot("home");
        app.Selected = squat;
        app.Nav.Show(ScreenId.Intro);
        Shot("intro_squat");

        // Session states over the camera stand-in (no pipeline in the Editor: shown directly).
        stand.SetActive(true);
        var session = app.Nav.Get<SessionScreen>(ScreenId.Session);
        ShowOnly(app, session, transparent: true);
        foreach (var state in new[] { "permission", "starting", "unsupported", "ready", "countdown", "active", "fault", "paused" })
        {
          session.PreviewForSnapshot(state);
          app.Glow.Clear();
          if (state == "fault")
          {
            app.Glow.color = Theme.WithAlpha(Theme.Current.bad, 1f);
            app.Glow.SetVerticesDirty();
          }
          Shot("session_" + state);
        }
        app.Glow.Clear();
        app.Selected = plank;
        session.PreviewForSnapshot("active");
        Shot("session_hold_plank");
        stand.SetActive(false);
        session.gameObject.SetActive(false);

        app.LastSession = app.History.Sessions.Last(s => s.exerciseId == "squat");
        app.LastSessionSaved = true;
        app.Nav.Reset(ScreenId.Home);
        app.Nav.Show(ScreenId.Summary);
        app.Nav.Get<SummaryScreen>(ScreenId.Summary).PreviewSelectRep(2);
        Shot("summary");

        app.Nav.Reset(ScreenId.Home);
        app.Nav.Show(ScreenId.History);
        Shot("history");
        app.DetailSession = app.LastSession;
        app.Nav.Show(ScreenId.HistoryDetail);
        app.Nav.Get<HistoryDetailScreen>(ScreenId.HistoryDetail).PreviewSelectRep(3);
        Shot("history_detail");
        app.Nav.Back();
        app.Snackbar.Show(Strings.T("history.deleted"), Strings.T("common.undo"), () => { });
        Shot("history_undo_snackbar");
        app.Snackbar.gameObject.SetActive(false);
        app.Dialog.Show(Strings.T("history.clear.title"), Strings.T("history.clear.body"), Strings.T("history.clear.ok"), ButtonKind.Danger, null);
        Shot("history_clear_confirm");
        app.Dialog.Cancel();

        app.Nav.Reset(ScreenId.Home);
        app.Nav.Show(ScreenId.Settings);
        Shot("settings");
        ScrollToBottom(app.Nav.CurrentScreen);
        Shot("settings_bottom");
        app.Nav.Show(ScreenId.About);
        Shot("about");

        app.History.Clear();
        app.Nav.Reset(ScreenId.Home);
        app.Nav.Show(ScreenId.History);
        Shot("history_empty");
      }
      finally
      {
        camera.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        app.History.Dispose();
        UiAnimator.ReduceMotion = false;
        UserSettings.LargeText = largeTextWas;
        ScaledText.Scale = 1f;
        try
        {
          Directory.Delete(data, true);
        }
        catch (IOException)
        {
        }
      }
    }

    /// <summary>A grey "camera image" with a figure where the person would be, behind the UI.</summary>
    private static GameObject CameraStandIn(Canvas canvas, RectTransform uiRoot)
    {
      var root = Ui.Fill(Ui.Rect(canvas.transform, "Camera Stand-in"));
      root.SetSiblingIndex(uiRoot.GetSiblingIndex());
      var image = root.gameObject.AddComponent<Image>();
      image.color = new Color(0.30f, 0.33f, 0.36f);
      var floor = Ui.Box(root, "Floor", new Color(0.22f, 0.24f, 0.26f));
      floor.rectTransform.anchorMin = Vector2.zero;
      floor.rectTransform.anchorMax = new Vector2(1f, 0.3f);
      floor.rectTransform.offsetMin = floor.rectTransform.offsetMax = Vector2.zero;
      var person = Ui.Rect(root, "Person").gameObject.AddComponent<StickFigureGraphic>();
      person.rectTransform.anchorMin = new Vector2(0.15f, 0.27f);
      person.rectTransform.anchorMax = new Vector2(0.85f, 0.85f);
      person.rectTransform.offsetMin = person.rectTransform.offsetMax = Vector2.zero;
      person.ExerciseId = "squat";
      person.Phase = 0.6f;
      person.color = new Color(0.15f, 0.9f, 0.45f);
      return root.gameObject;
    }

    private static void ShowOnly(AppContext app, ScreenBase screen, bool transparent)
    {
      foreach (var other in screen.transform.parent.GetComponentsInChildren<ScreenBase>(true))
      {
        other.gameObject.SetActive(other == screen);
      }
      screen.Group.alpha = 1f;
      ((RectTransform)screen.transform).anchoredPosition = Vector2.zero;
      var background = screen.transform.root.GetComponentsInChildren<Transform>(true).First(t => t.name == "App Background");
      background.gameObject.SetActive(!transparent);
    }

    private static void ScrollToBottom(ScreenBase screen)
    {
      var scroll = screen.GetComponentInChildren<ScrollRect>();
      if (scroll != null)
      {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        scroll.verticalNormalizedPosition = 0f;
        var content = scroll.content;
        var overflow = Mathf.Max(0f, content.rect.height - ((RectTransform)scroll.transform).rect.height);
        content.anchoredPosition = new Vector2(0f, overflow);
      }
    }

    private static void AddSampleSessions(AppContext app)
    {
      var random = new System.Random(3);
      var plan = new[]
      {
        ("squat", -9, 7, false), ("pushup", -6, 6, false), ("plank", -4, 0, true), ("squat", -3, 8, false), ("bicep_curl", -2, 10, false),
        ("lunge", -1, 6, false), ("squat", 0, 10, false),
      };
      var now = DateTime.Now;
      for (var i = 0; i < plan.Length; i++)
      {
        var (id, days, reps, hold) = plan[i];
        var exercise = app.ExerciseById(id);
        var start = now.AddDays(days).AddMinutes(-40 + i);
        var good = hold ? 0 : Math.Max(0, reps - random.Next(0, 3));
        var record = new SessionRecord
        {
          sessionId = "sample" + i,
          exerciseId = id,
          exerciseName = exercise?.DisplayName ?? id,
          mode = hold ? "Hold" : "Reps",
          startTime = SessionRecord.ToIso(start),
          endTime = SessionRecord.ToIso(start.AddMinutes(2)),
          status = hold || reps >= (exercise?.TargetReps ?? 10) ? SessionStatus.Completed : SessionStatus.StoppedEarly,
          targetReps = hold ? 0 : exercise?.TargetReps ?? 10,
          targetSeconds = hold ? exercise?.TargetHoldSeconds ?? 30f : 0f,
          completedReps = hold ? 0 : reps,
          goodReps = good,
          partialReps = hold ? 0 : random.Next(0, 2),
          heldSeconds = hold ? 30f : 0f,
          timeInPositionSeconds = hold ? 34f : 0f,
          durationSec = 70 + 9 * i,
          formPercent = hold ? 88f : reps > 0 ? 100f * good / reps : 0f,
          reps = Enumerable.Range(1, hold ? 0 : reps).Select(k => new SessionRepEntry
          {
            index = k,
            side = -1,
            time = 2.4f * k,
            duration = 2f + (float)random.NextDouble(),
            formScore = k == 3 ? 42f : 55f + 45f * (float)random.NextDouble(),
            faults = k == 3 ? new[] { "Push your knees out, in line with your toes." } : Array.Empty<string>(),
            minAngle = 88f + k,
            maxAngle = 172f,
          }).ToArray(),
          faultCounts = hold ? Array.Empty<SessionErrorCount>() : new[]
          {
            new SessionErrorCount { message = "Push your knees out, in line with your toes.", count = 2 },
            new SessionErrorCount { message = "Keep your chest up.", count = 1 },
          },
          camera = "rear",
          appVersion = Application.version,
        };
        app.History.Save(record);
      }
    }

    private static void Render(Camera camera, Canvas canvas, RenderTexture rt, string path)
    {
      // Layout depends on text sizes, which depend on widths: settle it twice.
      for (var pass = 0; pass < 2; pass++)
      {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
        foreach (var text in canvas.GetComponentsInChildren<TMP_Text>())
        {
          text.ForceMeshUpdate();
        }
      }
      Canvas.ForceUpdateCanvases();
      camera.Render();
      var active = RenderTexture.active;
      RenderTexture.active = rt;
      var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
      tex.ReadPixels(new UnityEngine.Rect(0, 0, rt.width, rt.height), 0, 0);
      tex.Apply();
      RenderTexture.active = active;
      File.WriteAllBytes(path, tex.EncodeToPNG());
      UnityEngine.Object.DestroyImmediate(tex);
    }
  }
}
