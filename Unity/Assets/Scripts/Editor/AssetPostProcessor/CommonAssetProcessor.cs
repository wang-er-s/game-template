using System.Collections.Generic;
using System.IO;
using UnityEditor;

public class CommonAssetProcessor : AssetPostprocessor
{
    #region 命名规则

    public static bool IsUI(string path)
    {
        var lowerPath = path.ToLower();
        return lowerPath.Contains("/ui/") || lowerPath.Contains("/res/yiui/") || lowerPath.Contains("res/_uiload/");
    }

    public static bool IsNormal(string path)
    {
        return path.ToLower().EndsWith("_n");
    }

    public static bool AnimationHasScale(string path)
    {
        return Path.GetFileNameWithoutExtension(path).ToLower().EndsWith("_scale");
    }

    public static bool ReadWrite(string path)
    {
        return Path.GetFileNameWithoutExtension(path).ToLower().EndsWith("_rw");
    }

    public static bool HasExtraUv(string path)
    {
        return Path.GetFileNameWithoutExtension(path).ToLower().EndsWith("_uv1");
    }

    public static bool HasVertexColor(string path)
    {
        return Path.GetFileNameWithoutExtension(path).ToLower().EndsWith("_vc");
    }

    public static bool FirstImport(AssetImporter importer)
    {
        if (Ignore(importer.assetPath)) return false;
        return importer.importSettingsMissing;
    }

    private static bool Ignore(string path)
    {
        if (path.Contains("Assets/Res/"))
        {
            return false;
        }

        if (path.Contains("Assets/Art/"))
        {
            return false;
        }

        return true;
    }

    #endregion

    // [MenuItem("Assets/格式化资源", false)]
    private static void FormatModel()
    {
        List<ModelImporter> modelImporters = new List<ModelImporter>();
        var objs = Selection.objects;
        foreach (var o in objs)
        {
            string path = AssetDatabase.GetAssetPath(o);
            modelImporters.AddRange(GetImporterByPath<ModelImporter>(path));
        }

        List<TextureImporter> textureImporters = new List<TextureImporter>();
        foreach (var o in objs)
        {
            string path = AssetDatabase.GetAssetPath(o);
            textureImporters.AddRange(GetImporterByPath<TextureImporter>(path));
        }

        List<AudioImporter> audioImporters = new List<AudioImporter>();
        foreach (var o in objs)
        {
            string path = AssetDatabase.GetAssetPath(o);
            audioImporters.AddRange(GetImporterByPath<AudioImporter>(path));
        }

        int totalCount = modelImporters.Count + textureImporters.Count + audioImporters.Count;
        float index = 0;
        foreach (var modelImporter in modelImporters)
        {
            index++;
            EditorUtility.DisplayProgressBar("正在格式化资源", modelImporter.assetPath, index / totalCount);
            ModelProcessor.FormatModel(modelImporter);
        }

        foreach (var importer in textureImporters)
        {
            index++;
            EditorUtility.DisplayProgressBar("正在格式化资源", importer.assetPath, index / totalCount);
            TextureProcessor.FormatTexture(importer);
        }

        foreach (var importer in audioImporters)
        {
            index++;
            EditorUtility.DisplayProgressBar("正在格式化资源", importer.assetPath, index / totalCount);
            AudioProcessor.FormatAudio(importer);
        }

        EditorUtility.ClearProgressBar();
    }

    private static List<T> GetImporterByPath<T>(string path) where T : AssetImporter
    {
        List<T> result = new List<T>();
        // 如果是单个文件的话
        if (File.Exists(path))
        {
            AssetImporter importer = AssetImporter.GetAtPath(path);
            if (importer is T res)
            {
                result.Add(res);
                return result;
            }
        }

        // 如果是文件夹的话
        if (Directory.Exists(path))
        {
            var filePaths = Directory.GetFiles(path, "*", SearchOption.AllDirectories);
            foreach (var filePath in filePaths)
            {
                if (filePath.EndsWith(".meta")) continue;
                AssetImporter importer = AssetImporter.GetAtPath(filePath);
                if (importer is T res)
                {
                    result.Add(res);
                }
            }

            return result;
        }

        return result;
    }
}