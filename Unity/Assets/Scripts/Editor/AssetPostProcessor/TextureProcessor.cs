using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public class TextureProcessor : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!CommonAssetProcessor.FirstImport(assetImporter)) return;
        FormatTexture(assetImporter as TextureImporter, reimport: false);
    }

    private static bool NeedRW(TextureImporter importer)
    {
        if (importer.assetPath.Contains("Res/Images"))
        {
            var name = Path.GetFileNameWithoutExtension(importer.assetPath);
            if (Regex.Match(name, @"Color\d+").Success)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Need4x4(TextureImporter importer)
    {
        if (importer.assetPath.Contains("Res/FillColorRes"))
        {
            var name = Path.GetFileNameWithoutExtension(importer.assetPath);
            if (Regex.Match(name, @"Color\d+").Success)
            {
                return true;
            }
        }

        return false;
    }

    class TextureSettingAndName
    {
        public string Name;

        public TextureImporterPlatformSettings Settings;

        public TextureSettingAndName(string name, TextureImporterPlatformSettings settings)
        {
            Name = name;
            Settings = settings;
        }
    }

    public static void FormatTexture(TextureImporter importer, bool reimport = true)
    {
        importer.isReadable = NeedRW(importer);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.anisoLevel = 1;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = false;
        if (CommonAssetProcessor.IsUI(importer.assetPath))
        {
            importer.mipmapEnabled = false;
            importer.textureType = TextureImporterType.Sprite;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.spriteImportMode = SpriteImportMode.Single;
        }

        importer.npotScale = TextureImporterNPOTScale.None;
        var settings = new List<TextureSettingAndName>();
        settings.Add(new(BuildTargetGroup.Android.ToString(), importer.GetPlatformTextureSettings(BuildTargetGroup.Android.ToString())));
        settings.Add(new(BuildTargetGroup.iOS.ToString(), importer.GetPlatformTextureSettings(BuildTargetGroup.iOS.ToString())));
        settings.Add(new(BuildTargetGroup.WebGL.ToString(), importer.GetPlatformTextureSettings(BuildTargetGroup.WebGL.ToString())));

        foreach (var setting in settings)
        {
            setting.Settings.overridden = true;
        }

        if (Need4x4(importer))
        {
            foreach (var setting in settings)
            {
                setting.Settings.format = TextureImporterFormat.ASTC_4x4;
            }
        }
        else
        {
            foreach (var setting in settings)
            {
                setting.Settings.format = TextureImporterFormat.ASTC_6x6;
            }
        }

        foreach (var setting in settings)
        {
            importer.SetPlatformTextureSettings(setting.Settings);
        }

        if (reimport)
        {
            importer.SaveAndReimport();
        }
    }
}