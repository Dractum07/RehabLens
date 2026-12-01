using UnityEngine;

namespace RehabLens.App
{
  /// <summary>
  ///   A full-screen page. Built once in code from the UI kit (<see cref="Build" />), then shown and
  ///   hidden by the <see cref="Navigator" />. <see cref="OnShow" /> refreshes content from the
  ///   services, so screens never hold stale data.
  /// </summary>
  [RequireComponent(typeof(CanvasGroup))]
  public abstract class ScreenBase : MonoBehaviour
  {
    protected AppContext App { get; private set; }

    public abstract ScreenId Id { get; }

    /// <summary>True when the camera preview should show through (no opaque app background).</summary>
    public virtual bool Transparent => false;

    public CanvasGroup Group { get; private set; }

    public RectTransform Root => (RectTransform)transform;

    public void Init(AppContext app)
    {
      App = app;
      Group = GetComponent<CanvasGroup>();
      Build();
    }

    protected abstract void Build();

    public virtual void OnShow()
    {
    }

    public virtual void OnHide()
    {
    }

    /// <summary>Android back: return true if the screen handled it (e.g. closed a sub-view or asked to confirm).</summary>
    public virtual bool HandleBack() => false;
  }
}
