using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace RehabLens.App
{
  /// <summary>
  ///   Runs callbacks on Unity's main thread. Android Java callbacks (permission results, speech
  ///   recognition, TTS init) arrive on the Android UI thread, where touching Unity objects fails;
  ///   they post here instead. Created by <see cref="RehabAppController" />.
  /// </summary>
  public class MainThread : MonoBehaviour
  {
    private static readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();

    /// <summary>Queues <paramref name="action" /> for the next frame on the main thread. Safe from any thread (touches no Unity API).</summary>
    public static void Post(Action action)
    {
      if (action != null)
      {
        Queue.Enqueue(action);
      }
    }

    private void Update()
    {
      while (Queue.TryDequeue(out var action))
      {
        try
        {
          action();
        }
        catch (Exception e)
        {
          Debug.LogException(e);
        }
      }
    }
  }
}
