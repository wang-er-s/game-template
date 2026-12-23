using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class AudioProcessor : AssetPostprocessor
{
    private void OnPostprocessAudio(AudioClip audio)
    {
        if (!CommonAssetProcessor.FirstImport(assetImporter)) return;
        FormatAudio(assetImporter as AudioImporter, audio);
    }

    class AudioSettingAndName
    {
        public string Name;
        public AudioImporterSampleSettings Settings;

        public AudioSettingAndName(string name, AudioImporterSampleSettings settings)
        {
            Name = name;
            Settings = settings;
        }
    }

    public static void FormatAudio(AudioImporter importer, AudioClip audioClip = null)
    {
        importer.forceToMono = true;
        if (audioClip == null)
            audioClip = AssetDatabase.LoadAssetAtPath<AudioClip>(importer.assetPath);
        if (audioClip == null)
        {
            throw new Exception($"Audio Clip {importer.assetPath} 不存在");
        }

        var settings = new List<AudioSettingAndName>();
        settings.Add(new (BuildTargetGroup.Android.ToString(), importer.GetOverrideSampleSettings(BuildTargetGroup.Android.ToString())));
        settings.Add(new (BuildTargetGroup.iOS.ToString(), importer.GetOverrideSampleSettings(BuildTargetGroup.iOS.ToString())));
        settings.Add(new (BuildTargetGroup.WebGL.ToString(), importer.GetOverrideSampleSettings(BuildTargetGroup.WebGL.ToString())));
        

        // 大于10s 表示 BGM/环境音,音效不会弄这么长
        if (audioClip.length >= 10)
        {
            //播放音频的时候流式加载，好处是文件不占用内存，坏处是加载的时候对IO、CPU都会有开销。即使没有加载音频文件，也会占有一个200KB的空间。
            // Vorbis / MP3: 有压缩，比PCM质量有下降，配合 Quality 值进行压缩。适合中等长度声音。
            foreach (var setting in settings)
            {
                setting.Settings.loadType = AudioClipLoadType.Streaming;
                setting.Settings.compressionFormat = AudioCompressionFormat.Vorbis;
                setting.Settings.quality = 0.65f;
            }

            importer.loadInBackground = false;
        }
        // 3-10s 表示中断音效
        if (audioClip.length >= 2 && audioClip.length < 10)
        {
            foreach (var setting in settings)
            {
                setting.Settings.loadType = AudioClipLoadType.CompressedInMemory;
                setting.Settings.compressionFormat = AudioCompressionFormat.Vorbis;
                setting.Settings.quality = 0.7f;
            }
            importer.loadInBackground = false;
        }
        // 段音效
        if (audioClip.length < 2)
        {
            importer.loadInBackground = true;
            foreach (var setting in settings)
            {
                setting.Settings.loadType = AudioClipLoadType.DecompressOnLoad;
                setting.Settings.compressionFormat = AudioCompressionFormat.Vorbis;
                if (setting.Name == BuildTargetGroup.iOS.ToString())
                {
                    setting.Settings.compressionFormat = AudioCompressionFormat.ADPCM;
                }
                setting.Settings.quality = 0.7f;
            }
        }

        foreach (var setting in settings)
        {
            if (setting.Name == BuildTargetGroup.WebGL.ToString())
            {
                setting.Settings.compressionFormat = AudioCompressionFormat.AAC;
            }
            importer.SetOverrideSampleSettings(setting.Name, setting.Settings);
        }
        importer.SaveAndReimport();
    }
}