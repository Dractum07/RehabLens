using System;
using System.IO;
using System.Linq;
using RehabLens.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace RehabLens.EditorTools
{
  /// <summary>
  ///   Creates the UI's assets: imports TextMesh Pro's Essential Resources (TMP Settings + fallback
  ///   font) if missing, generates dynamic SDF font assets from the bundled Inter Regular/Bold
  ///   (SIL OFL, Assets/RehabLens/UI/Fonts) and the Theme asset that references them.
  ///   Menu: RehabLens > UI > Set Up UI Assets. Headless (run before the scene builder, since the
  ///   TMP import needs its own asset refresh):
  ///   Unity.exe -batchmode -projectPath . -executeMethod RehabLens.EditorTools.UiAssetsSetup.SetupFromCommandLine
  /// </summary>
  public static class UiAssetsSetup
  {
    public const string Folder = "Assets/RehabLens/UI";
    public const string ThemePath = Folder + "/Theme.asset";
    private const string FontFolder = Folder + "/Fonts";
    private const string RegularTtf = FontFolder + "/Inter-Regular.ttf";
    private const string BoldTtf = FontFolder + "/Inter-Bold.ttf";
    private const string RegularAsset = FontFolder + "/Inter-Regular SDF.asset";
    private const string BoldAsset = FontFolder + "/Inter-Bold SDF.asset";
    private const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

    // Pre-rendered so the first frames don't stall on glyph generation; anything else is added on demand.
    private const string Preload = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~°·–—…“”‘’×←→✓";

    [MenuItem("RehabLens/UI/Set Up UI Assets")]
    private static void SetupFromMenu()
    {
      EnsureTmpEssentials();
      var theme = EnsureTheme();
      Selection.activeObject = theme;
      EditorGUIUtility.PingObject(theme);
    }

    public static void SetupFromCommandLine()
    {
      try
      {
        EnsureTmpEssentials();
        EnsureTheme();
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
      }
      catch (Exception e)
      {
        Debug.LogException(e);
        EditorApplication.Exit(1);
      }
    }

    public static bool HasTmpEssentials => AssetDatabase.FindAssets("t:TMP_Settings").Length > 0;

    public static void EnsureTmpEssentials()
    {
      if (HasTmpEssentials)
      {
        return;
      }
      Debug.Log("[UiAssetsSetup] Importing TMP Essential Resources");
      AssetDatabase.ImportPackage(TmpEssentials, false);
      AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
      if (!HasTmpEssentials)
      {
        Debug.LogWarning("[UiAssetsSetup] TMP Essential Resources not found after import; run Window > TextMeshPro > Import TMP Essential Resources.");
      }
    }

    /// <summary>The Theme asset (created with the Inter fonts if missing).</summary>
    public static Theme EnsureTheme()
    {
      EnsureFolder(Folder);
      var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
      if (theme == null)
      {
        theme = ScriptableObject.CreateInstance<Theme>();
        AssetDatabase.CreateAsset(theme, ThemePath);
      }
      var regular = EnsureFont(RegularTtf, RegularAsset);
      var bold = EnsureFont(BoldTtf, BoldAsset);
      if (regular != null && bold != null)
      {
        // <b> and Bold styles use the real bold face instead of synthetic emboldening.
        var weights = regular.fontWeightTable;
        if (weights != null && weights.Length > 7 && weights[7].regularTypeface != bold)
        {
          weights[7].regularTypeface = bold;
          EditorUtility.SetDirty(regular);
        }
      }
      if (theme.font != regular || theme.boldFont != bold)
      {
        theme.font = regular;
        theme.boldFont = bold;
        EditorUtility.SetDirty(theme);
      }
      AssetDatabase.SaveAssets();
      return theme;
    }

    private static TMP_FontAsset EnsureFont(string ttfPath, string assetPath)
    {
      var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
      if (existing != null)
      {
        return existing;
      }
      if (!HasTmpEssentials)
      {
        // CreateFontAsset reads TMP Settings; in batch mode the package import above lands only after this call.
        Debug.LogWarning("[UiAssetsSetup] TMP Essential Resources missing; run this again after they import.");
        return null;
      }
      var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
      if (font == null)
      {
        Debug.LogWarning($"[UiAssetsSetup] {ttfPath} is missing; the UI falls back to TMP's default font.");
        return null;
      }
      var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
      asset.name = Path.GetFileNameWithoutExtension(assetPath);
      AssetDatabase.CreateAsset(asset, assetPath);
      foreach (var texture in asset.atlasTextures.Where(t => t != null))
      {
        texture.name = asset.name + " Atlas";
        AssetDatabase.AddObjectToAsset(texture, asset);
      }
      asset.material.name = asset.name + " Material";
      AssetDatabase.AddObjectToAsset(asset.material, asset);
      asset.TryAddCharacters(Preload, out var missing);
      if (!string.IsNullOrEmpty(missing))
      {
        Debug.Log($"[UiAssetsSetup] {asset.name}: not in the font: {missing}");
      }
      // Preloading can open extra atlas pages; they must be sub-assets too, or they're lost on reload.
      foreach (var texture in asset.atlasTextures.Where(t => t != null && !AssetDatabase.Contains(t)))
      {
        texture.name = asset.name + " Atlas";
        AssetDatabase.AddObjectToAsset(texture, asset);
      }
      var fallback = TMP_Settings.defaultFontAsset;
      if (fallback != null && fallback != asset)
      {
        asset.fallbackFontAssetTable ??= new System.Collections.Generic.List<TMP_FontAsset>();
        asset.fallbackFontAssetTable.Add(fallback);
      }
      EditorUtility.SetDirty(asset);
      AssetDatabase.SaveAssets();
      Debug.Log($"[UiAssetsSetup] Created {assetPath}");
      return asset;
    }

    private static void EnsureFolder(string path)
    {
      if (AssetDatabase.IsValidFolder(path))
      {
        return;
      }
      var parent = Path.GetDirectoryName(path).Replace('\\', '/');
      EnsureFolder(parent);
      AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
  }
}
