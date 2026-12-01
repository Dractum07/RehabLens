using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace RehabLens.UI
{
  /// <summary>
  ///   Exports files the user can actually reach: each file is written to the public
  ///   Downloads/RehabLens folder through MediaStore (API 29+, needs no storage permission or
  ///   FileProvider), then the Android share sheet opens with all of them (ACTION_SEND_MULTIPLE),
  ///   so they can go to email, Drive or a chat app. A copy also goes to
  ///   persistentDataPath/exports for adb. In the Editor only that copy is written.
  /// </summary>
  public static class AndroidShare
  {
    public readonly struct Result
    {
      public readonly bool Shared;
      /// <summary>Where the files are, for the confirmation message.</summary>
      public readonly string Location;

      public Result(bool shared, string location)
      {
        Shared = shared;
        Location = location;
      }
    }

    private const string Folder = "RehabLens";

    public static Result ShareFiles(string subject, params (string name, string content)[] files)
    {
      var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
      var dir = Path.Combine(Application.persistentDataPath, "exports");
      Directory.CreateDirectory(dir);
      var stamped = new List<(string name, byte[] bytes)>();
      foreach (var (name, content) in files)
      {
        var fileName = $"{Path.GetFileNameWithoutExtension(name)}-{stamp}{Path.GetExtension(name)}";
        // UTF-8 with BOM so Excel opens accented characters correctly.
        var bytes = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(content);
        var all = new byte[bytes.Length + body.Length];
        Buffer.BlockCopy(bytes, 0, all, 0, bytes.Length);
        Buffer.BlockCopy(body, 0, all, bytes.Length, body.Length);
        File.WriteAllBytes(Path.Combine(dir, fileName), all);
        stamped.Add((fileName, all));
      }

#if UNITY_ANDROID && !UNITY_EDITOR
      try
      {
        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        using var resolver = activity.Call<AndroidJavaObject>("getContentResolver");
        using var uris = new AndroidJavaObject("java.util.ArrayList");
        foreach (var (name, bytes) in stamped)
        {
          var uri = SaveToDownloads(resolver, name, bytes);
          uris.Call<bool>("add", uri);
          uri.Dispose();
        }

        using var intentClass = new AndroidJavaClass("android.content.Intent");
        using var intent = new AndroidJavaObject("android.content.Intent", intentClass.GetStatic<string>("ACTION_SEND_MULTIPLE"));
        intent.Call<AndroidJavaObject>("setType", "text/csv").Dispose();
        intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_SUBJECT"), subject).Dispose();
        intent.Call<AndroidJavaObject>("putParcelableArrayListExtra", intentClass.GetStatic<string>("EXTRA_STREAM"), uris).Dispose();
        intent.Call<AndroidJavaObject>("addFlags", intentClass.GetStatic<int>("FLAG_GRANT_READ_URI_PERMISSION")).Dispose();
        using var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, subject);
        activity.Call("startActivity", chooser);
        return new Result(true, "Downloads/" + Folder);
      }
      catch (Exception e)
      {
        Debug.LogWarning($"[AndroidShare] Share failed ({e.Message}); files saved to {dir}.");
        return new Result(false, dir);
      }
#else
      Debug.Log($"[AndroidShare] (Editor) export saved to {dir}");
      return new Result(false, dir);
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject SaveToDownloads(AndroidJavaObject resolver, string name, byte[] bytes)
    {
      using var columns = new AndroidJavaClass("android.provider.MediaStore$MediaColumns");
      using var values = new AndroidJavaObject("android.content.ContentValues");
      values.Call("put", columns.GetStatic<string>("DISPLAY_NAME"), name);
      values.Call("put", columns.GetStatic<string>("MIME_TYPE"), "text/csv");
      values.Call("put", columns.GetStatic<string>("RELATIVE_PATH"), "Download/" + Folder);
      using var downloads = new AndroidJavaClass("android.provider.MediaStore$Downloads");
      using var collection = downloads.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI");
      var uri = resolver.Call<AndroidJavaObject>("insert", collection, values);
      if (uri == null)
      {
        throw new IOException("MediaStore refused " + name);
      }
      using (var stream = resolver.Call<AndroidJavaObject>("openOutputStream", uri))
      {
        var signed = new sbyte[bytes.Length];
        Buffer.BlockCopy(bytes, 0, signed, 0, bytes.Length);
        stream.Call("write", signed);
        stream.Call("close");
      }
      return uri;
    }
#endif

    /// <summary>Shares plain text (the log file) through the share sheet; Editor: logs only.</summary>
    public static bool ShareText(string subject, string text)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
      try
      {
        // Intent extras travel through Binder (about 1 MB); keep the most recent part of the log.
        const int max = 300_000;
        if (text.Length > max)
        {
          text = text.Substring(text.Length - max);
        }
        using var intentClass = new AndroidJavaClass("android.content.Intent");
        using var intent = new AndroidJavaObject("android.content.Intent", intentClass.GetStatic<string>("ACTION_SEND"));
        intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
        intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_SUBJECT"), subject).Dispose();
        intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text).Dispose();
        using var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, subject);
        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        activity.Call("startActivity", chooser);
        return true;
      }
      catch (Exception e)
      {
        Debug.LogWarning($"[AndroidShare] Share failed: {e.Message}");
        return false;
      }
#else
      Debug.Log($"[AndroidShare] (Editor) would share {text.Length} characters: {subject}");
      return false;
#endif
    }
  }
}
