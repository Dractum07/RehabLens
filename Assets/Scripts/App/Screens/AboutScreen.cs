using RehabLens.Core;
using RehabLens.Core.Storage;
using RehabLens.UI;
using TMPro;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>Version, privacy note, device and storage diagnostics, the shareable log, licences and the medical disclaimer.</summary>
  public class AboutScreen : ScreenBase
  {
    private TextMeshProUGUI _version;
    private TextMeshProUGUI _device;
    private TextMeshProUGUI _storage;
    private TextMeshProUGUI _log;

    public override ScreenId Id => ScreenId.About;

    protected override void Build()
    {
      var t = Theme.Current;
      ScreenChrome.TopBar(Root, Strings.T("about.title"), () => App.Nav.Back(), out _);
      var content = ScreenChrome.Body(Root);

      var hero = Ui.Card(content.transform, "Hero", t.surface, 20f, 8f);
      Ui.Label(hero.transform, Strings.T("app.name"), TextStyle.Title);
      _version = Ui.Label(hero.transform, "", TextStyle.Caption);
      Ui.Label(hero.transform, Strings.T("about.body"), TextStyle.Body, t.textMuted);

      var info = Ui.Card(content.transform, "Diagnostics", t.surface, 16f, 6f);
      Ui.Label(info.transform, Strings.T("about.device"), TextStyle.Overline);
      _device = Ui.Label(info.transform, "", TextStyle.Body);
      Ui.Label(info.transform, Strings.T("about.storage"), TextStyle.Overline);
      _storage = Ui.Label(info.transform, "", TextStyle.Body);
      Ui.Label(info.transform, Strings.T("about.log"), TextStyle.Overline);
      _log = Ui.Label(info.transform, "", TextStyle.Caption);
      Ui.Spacer(info.transform, 4f);
      Ui.Button(info.transform, Strings.T("about.shareLog"), ButtonKind.Secondary,
        () => AndroidShare.ShareText(Strings.T("about.log"), AppLog.ReadAll()), Icon.Share);

      var licences = Ui.Card(content.transform, "Licences", t.surface, 16f, 6f);
      Ui.Label(licences.transform, Strings.T("about.licenses"), TextStyle.Overline);
      Ui.Label(licences.transform, Strings.T("about.licenses.body"), TextStyle.Caption);

      var disclaimer = Ui.Card(content.transform, "Disclaimer", Theme.WithAlpha(t.warn, 0.12f), 16f, 6f);
      var row = Ui.HStack(disclaimer.transform, "Row", 12f, 0f, 0f, TextAnchor.UpperLeft);
      Ui.IconView(row.transform, Icon.Info, 22f, t.warn);
      var text = Ui.Label(row.transform, Strings.T("about.disclaimer"), TextStyle.Body);
      Ui.Size(text, -1f, -1f, 1f);
    }

    public override void OnShow()
    {
      _version.text = Strings.F("about.version", Application.version);
      _device.text = $"{SystemInfo.deviceModel}\n{SystemInfo.operatingSystem}\n{SystemInfo.graphicsDeviceType}, {UnityEngine.Screen.width}×{UnityEngine.Screen.height}";
      if (App.History.IsAvailable)
      {
        string sqlite;
        try
        {
          sqlite = SqliteConnection.LibraryVersion;
        }
        catch (System.Exception)
        {
          sqlite = "?";
        }
        _storage.text = $"SQLite {sqlite} · {App.History.Sessions.Count} sessions\n{System.IO.Path.GetFileName(App.History.DatabasePath)}";
      }
      else
      {
        _storage.text = App.History.Error ?? "";
      }
      _log.text = AppLog.FilePath ?? "";
    }
  }
}
