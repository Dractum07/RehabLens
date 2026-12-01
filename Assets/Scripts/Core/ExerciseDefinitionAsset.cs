using System;
using UnityEngine;

namespace RehabLens.Core
{
  /// <summary>
  ///   One exercise, edited in the Inspector (Assets/RehabLens/Exercises/*.asset). Thresholds,
  ///   gates, form rules and cues all live here. Validated whenever it's edited: problems show as
  ///   a Console error naming the field. Create or reset the defaults with
  ///   RehabLens > Exercises > Create Missing Exercise Assets / Reset All To Defaults.
  /// </summary>
  [CreateAssetMenu(menuName = "RehabLens/Exercise Definition", fileName = "NewExercise")]
  public class ExerciseDefinitionAsset : ScriptableObject
  {
    public ExerciseConfig config = new ExerciseConfig();

    /// <summary>Compiles the config (throws FormatException with the offending field on invalid data).</summary>
    public ExerciseDefinition Compile() => ExerciseDefinition.Compile(config);

    /// <summary>Validation message, or null when the config is valid.</summary>
    public string Validate()
    {
      try
      {
        Compile();
        return null;
      }
      catch (FormatException e)
      {
        return e.Message;
      }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
      var problem = Validate();
      if (problem != null)
      {
        Debug.LogError($"[ExerciseDefinitionAsset] {name}: {problem}", this);
      }
    }
#endif
  }
}
