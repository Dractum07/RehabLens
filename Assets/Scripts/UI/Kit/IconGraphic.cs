using UnityEngine;

namespace RehabLens.UI
{
  public enum Icon
  {
    None, Back, Close, ChevronRight, Settings, History, Play, Pause, Stop, CameraFlip, Check, CheckCircle, Warning, Error, Info,
    Trophy, Flame, Trash, Share, Sun, Person, Distance, SideView, FrontView, Volume, VolumeOff, Vibrate, Mic, TextSize, Database,
    Help, Camera, Clock, Repeat, Target, Lock, Phone,
  }

  /// <summary>Line icons drawn as vectors on a 24-unit grid with 2-unit strokes (Material-style), tinted by the Graphic colour.</summary>
  public class IconGraphic : VectorGraphic
  {
    [SerializeField] private Icon _icon;
    [SerializeField] private float _stroke = 2f;

    public Icon Icon
    {
      get => _icon;
      set
      {
        if (_icon != value)
        {
          _icon = value;
          SetVerticesDirty();
        }
      }
    }

    protected override void Awake()
    {
      base.Awake();
      raycastTarget = false;
    }

    protected override void Draw()
    {
      var w = _stroke;
      switch (_icon)
      {
        case Icon.Back:
          Polyline(null, w, 15f, 5f, 8f, 12f, 15f, 19f);
          break;
        case Icon.Close:
          Line(6f, 6f, 18f, 18f, w);
          Line(18f, 6f, 6f, 18f, w);
          break;
        case Icon.ChevronRight:
          Polyline(null, w, 9f, 5f, 16f, 12f, 9f, 19f);
          break;
        case Icon.Settings:
          Ring(12f, 12f, 6.2f, w);
          Ring(12f, 12f, 2.2f, w);
          for (var k = 0; k < 8; k++)
          {
            var a = k * Mathf.PI / 4f;
            Line(12f + Mathf.Cos(a) * 7f, 12f + Mathf.Sin(a) * 7f, 12f + Mathf.Cos(a) * 9.6f, 12f + Mathf.Sin(a) * 9.6f, w + 0.6f);
          }
          break;
        case Icon.History:
        case Icon.Clock:
          Ring(12f, 12f, 8.5f, w);
          Polyline(null, w, 12f, 7f, 12f, 12f, 15.5f, 14f);
          break;
        case Icon.Play:
          Triangle(8f, 5f, 19f, 12f, 8f, 19f);
          break;
        case Icon.Pause:
          Rect(7f, 5f, 10.5f, 19f);
          Rect(13.5f, 5f, 17f, 19f);
          break;
        case Icon.Stop:
          Rect(6.5f, 6.5f, 17.5f, 17.5f);
          break;
        case Icon.CameraFlip:
          Camera(w);
          Arc(12f, 13f, 3.2f, 20f, 200f, w * 0.8f);
          Triangle(7.4f, 12.2f, 10.2f, 12.2f, 8.8f, 14.6f);
          break;
        case Icon.Camera:
          Camera(w);
          Ring(12f, 13f, 3.2f, w);
          break;
        case Icon.Check:
          Polyline(null, w + 0.4f, 5f, 12.5f, 10f, 17.5f, 19.5f, 7f);
          break;
        case Icon.CheckCircle:
          Disc(12f, 12f, 10f);
          Polyline(Color.black * 0.85f, w + 0.2f, 7.5f, 12.5f, 10.8f, 15.8f, 16.8f, 9f);
          break;
        case Icon.Warning:
          Polyline(null, w, 12f, 3.5f, 21.5f, 20f, 2.5f, 20f, 12f, 3.5f);
          Line(12f, 9.5f, 12f, 14f, w);
          Disc(12f, 17f, 1.25f);
          break;
        case Icon.Error:
          Ring(12f, 12f, 9f, w);
          Line(8.5f, 8.5f, 15.5f, 15.5f, w);
          Line(15.5f, 8.5f, 8.5f, 15.5f, w);
          break;
        case Icon.Info:
          Ring(12f, 12f, 9f, w);
          Line(12f, 11f, 12f, 16.5f, w);
          Disc(12f, 7.8f, 1.25f);
          break;
        case Icon.Help:
          Ring(12f, 12f, 9f, w);
          Arc(12f, 9.5f, 2.6f, -60f, 180f, w);
          Line(13.3f, 11.7f, 12f, 13.3f, w);
          Disc(12f, 16.6f, 1.2f);
          break;
        case Icon.Trophy:
          Polyline(null, w, 7f, 4f, 17f, 4f, 17f, 10f);
          Arc(12f, 10f, 5f, 180f, 360f, w);
          Line(7f, 4f, 7f, 10f, w);
          Arc(6f, 7f, 2.6f, 90f, 270f, w * 0.8f);
          Arc(18f, 7f, 2.6f, -90f, 90f, w * 0.8f);
          Line(12f, 15f, 12f, 18.5f, w);
          Line(8f, 20f, 16f, 20f, w);
          break;
        case Icon.Flame:
          Triangle(12f, 2.5f, 19f, 14f, 5f, 14f);
          Disc(12f, 15f, 7f);
          Disc(12f, 16.5f, 3.2f, Color.black * 0.6f);
          break;
        case Icon.Trash:
          Line(4.5f, 6.5f, 19.5f, 6.5f, w);
          Polyline(null, w, 9f, 6.5f, 9.5f, 4f, 14.5f, 4f, 15f, 6.5f);
          Polyline(null, w, 6.5f, 6.5f, 7.5f, 20f, 16.5f, 20f, 17.5f, 6.5f);
          Line(10.5f, 10f, 10.5f, 16.5f, w * 0.8f);
          Line(13.5f, 10f, 13.5f, 16.5f, w * 0.8f);
          break;
        case Icon.Share:
          Disc(18f, 5.5f, 2.6f);
          Disc(6f, 12f, 2.6f);
          Disc(18f, 18.5f, 2.6f);
          Line(6f, 12f, 18f, 5.5f, w * 0.8f);
          Line(6f, 12f, 18f, 18.5f, w * 0.8f);
          break;
        case Icon.Sun:
          Ring(12f, 12f, 4f, w);
          for (var k = 0; k < 8; k++)
          {
            var a = k * Mathf.PI / 4f;
            Line(12f + Mathf.Cos(a) * 7f, 12f + Mathf.Sin(a) * 7f, 12f + Mathf.Cos(a) * 9.5f, 12f + Mathf.Sin(a) * 9.5f, w);
          }
          break;
        case Icon.Person:
          Disc(12f, 4.5f, 2.4f);
          Line(12f, 8f, 12f, 14.5f, w);
          Line(12f, 9.5f, 6.5f, 12.5f, w);
          Line(12f, 9.5f, 17.5f, 12.5f, w);
          Line(12f, 14.5f, 8.5f, 21f, w);
          Line(12f, 14.5f, 15.5f, 21f, w);
          break;
        case Icon.Distance:
          Line(3f, 12f, 21f, 12f, w);
          Polyline(null, w, 6.5f, 8.5f, 3f, 12f, 6.5f, 15.5f);
          Polyline(null, w, 17.5f, 8.5f, 21f, 12f, 17.5f, 15.5f);
          break;
        case Icon.SideView:
          Disc(13f, 4.5f, 2.4f);
          Line(12f, 8f, 12f, 14.5f, w);
          Line(12f, 9.5f, 16.5f, 13f, w);
          Line(12f, 14.5f, 15f, 17.5f, w);
          Line(15f, 17.5f, 13f, 21f, w);
          Line(12f, 14.5f, 10f, 21f, w);
          break;
        case Icon.FrontView:
          goto case Icon.Person;
        case Icon.Volume:
          Speaker(w);
          Arc(13f, 12f, 4f, -50f, 50f, w);
          Arc(13f, 12f, 7.5f, -50f, 50f, w);
          break;
        case Icon.VolumeOff:
          Speaker(w);
          Line(15f, 9f, 21f, 15f, w);
          Line(21f, 9f, 15f, 15f, w);
          break;
        case Icon.Vibrate:
          Polyline(null, w, 8f, 4f, 16f, 4f, 16f, 20f, 8f, 20f, 8f, 4f);
          Line(4.5f, 8f, 4.5f, 16f, w);
          Line(19.5f, 8f, 19.5f, 16f, w);
          break;
        case Icon.Phone:
          Polyline(null, w, 8f, 3f, 16f, 3f, 16f, 21f, 8f, 21f, 8f, 3f);
          Line(11f, 18f, 13f, 18f, w);
          break;
        case Icon.Mic:
          Line(12f, 5f, 12f, 12f, 5f);
          Arc(12f, 11.5f, 5.5f, 180f, 360f, w);
          Line(12f, 17f, 12f, 21f, w);
          Line(8.5f, 21f, 15.5f, 21f, w);
          break;
        case Icon.TextSize:
          Polyline(null, w, 3f, 20f, 8f, 6f, 13f, 20f);
          Line(5f, 15f, 11f, 15f, w);
          Polyline(null, w * 0.8f, 13.5f, 20f, 17.5f, 11f, 21.5f, 20f);
          break;
        case Icon.Database:
          Arc(12f, 6f, 7f, 0f, 360f, w);
          Line(5f, 6f, 5f, 18f, w);
          Line(19f, 6f, 19f, 18f, w);
          Arc(12f, 12f, 7f, 180f, 360f, w);
          Arc(12f, 18f, 7f, 180f, 360f, w);
          break;
        case Icon.Repeat:
          Arc(12f, 12f, 7f, 30f, 300f, w);
          Triangle(16.5f, 4f, 21f, 7.5f, 16f, 9f);
          break;
        case Icon.Target:
          Ring(12f, 12f, 9f, w);
          Ring(12f, 12f, 5f, w);
          Disc(12f, 12f, 1.6f);
          break;
        case Icon.Lock:
          Rect(5f, 11f, 19f, 21f);
          Arc(12f, 11f, 4.5f, 0f, 180f, w);
          break;
      }
    }

    private void Camera(float w)
    {
      Polyline(null, w, 3f, 8f, 3f, 19f, 21f, 19f, 21f, 8f, 3f, 8f);
      Polyline(null, w, 8f, 8f, 9.5f, 5f, 14.5f, 5f, 16f, 8f);
    }

    private void Speaker(float w)
    {
      Rect(3f, 9f, 7f, 15f);
      Triangle(7f, 9f, 12f, 4.5f, 12f, 19.5f);
      Triangle(7f, 9f, 12f, 19.5f, 7f, 15f);
    }
  }
}
