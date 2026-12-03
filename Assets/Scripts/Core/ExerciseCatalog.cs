using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RehabLens.Core
{
  /// <summary>
  ///   The list of exercises the app offers, referenced directly by the scene (no Resources
  ///   folders or string paths). Add a new exercise by creating an ExerciseDefinitionAsset and
  ///   adding it here.
  /// </summary>
  [CreateAssetMenu(menuName = "RehabLens/Exercise Catalog", fileName = "ExerciseCatalog")]
  public class ExerciseCatalog : ScriptableObject
  {
    public List<ExerciseDefinitionAsset> exercises = new List<ExerciseDefinitionAsset>();

    /// <summary>
    ///   Valid exercises sorted by order. Invalid or duplicate ones are skipped and described in
    ///   <paramref name="errors" /> so the UI can show them instead of hiding them.
    /// </summary>
    public List<ExerciseDefinition> LoadAll(List<string> errors = null)
    {
      var definitions = new List<ExerciseDefinition>();
      var ids = new HashSet<string>();
      foreach (var asset in exercises)
      {
        if (asset == null)
        {
          continue;
        }
        try
        {
          var definition = asset.Compile();
          if (!ids.Add(definition.Id))
          {
            Report(errors, $"{asset.name}: duplicate exercise id '{definition.Id}', skipped.");
            continue;
          }
          definitions.Add(definition);
        }
        catch (FormatException e)
        {
          Report(errors, $"{asset.name}: {e.Message}");
        }
      }
      return definitions.OrderBy(d => d.Order).ThenBy(d => d.DisplayName, StringComparer.Ordinal).ToList();
    }

    private static void Report(List<string> errors, string message)
    {
      Debug.LogError($"[ExerciseCatalog] {message}");
      errors?.Add(message);
    }
  }
}
