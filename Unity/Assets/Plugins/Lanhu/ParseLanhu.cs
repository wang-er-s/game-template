using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
using YIUIFramework;
using ET;

public class ParseLanhu : OdinEditorWindow
{
    [MenuItem("Tools/解析蓝湖")]
    public static void OpenWindow()
    {
        GetWindow<ParseLanhu>("解析蓝湖").Show();
    }

    public Transform root;
    public Vector2Int screenSize = new Vector2Int(720, 1280);
    public string jsonPath;
    public List<string> assetImgPaths;
    public List<string> outerImgPaths;

    public void Copy()
    {
        List<(GameObject, Vector3)> copyGoList = new();
        var copyGos = Selection.gameObjects;
        foreach (var copyGo in copyGos)
        {
            copyGoList.Add((copyGo, copyGo.transform.position - copyGo.transform.parent.position));
        }
        // foreach (var (copyGo, copyPos) in copyGoList)
        // {
        //     var go = Instantiate(copyGo, parent);
        //     go.name = copyGo.name;
        //     go.transform.position = parent.position + copyPos;
        // }
    }

    [Button("解析", ButtonSizes.Large)]
    public void Parse()
    {
        string json = File.ReadAllText(jsonPath);
        var data = SerializeHelper.FromJson<List<Item>>(json);

        while (root.childCount > 0)
        {
            DestroyImmediate(root.GetChild(0).gameObject);
        }

        foreach (var imgDir in assetImgPaths)
        {
            if (!Directory.Exists(imgDir))
            {
                Directory.CreateDirectory(imgDir);
            }
        }

        AssetDatabase.Refresh();

        for (int i = 0; i < data.Count; i++)
        {
            var item = data[i];
            GameObject go = null;
            if (item.type == LayerType.Image)
            {
                var img = CreateCustomImage(item, root);
                go = img.gameObject;
                if (img.sprite != null)
                {
                    go.name = img.sprite.name;
                }
            }
            else if (item.type == LayerType.Text)
            {
                go = CreateCustomText(item, root).gameObject;
            }
        }

        // root.position = new Vector3(screenSize.x / -2, 0, 0);
    }

    private CustomTextMeshProUGUI CreateCustomText(Item item, Transform parent)
    {
        var text = new GameObject(item.name).AddComponent<CustomTextMeshProUGUI>();
        text.transform.SetParent(parent);
        text.rectTransform.anchoredPosition =
                new Vector3(screenSize.x / -2 + item.pos.x + item.size.x / 2, screenSize.y / 2 - (item.pos.y + item.size.y / 2), 0);
        text.rectTransform.sizeDelta = new Vector2(item.size.x, item.size.y);
        text.text = item.text;
        ColorUtility.TryParseHtmlString(item.color, out var color);
        text.color = color;
        text.fontSize = item.font_size;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.raycastTarget = false;
        ColorUtility.TryParseHtmlString(item.outline_color, out var outlineColor);
        Color32 color32 = outlineColor;
        color32.a = (byte)(item.outline_alpha / 100f * 255);
        text.GetType().GetField("customOutLineColor", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(text, color32);
        text.GetType().GetField("customOutLineWidth", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(text, item.outline_width / 10f);
        return text;
    }

    private CustomImage CreateCustomImage(Item item, Transform parent)
    {
        var image = new GameObject(item.name).AddComponent<CustomImage>();
        image.transform.SetParent(parent);
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = new Vector2(item.size.x, item.size.y);
        image.rectTransform.anchoredPosition = new Vector3(screenSize.x / -2 + (item.pos.x + item.size.x / 2),
            screenSize.y / 2 - (item.pos.y + item.size.y / 2), 0);
        for (int i = 0; i < assetImgPaths.Count; i++)
        {
            var innerPath = assetImgPaths[i];
            var pngFiles = Directory.GetFiles(innerPath, $"{item.image_name}.png", SearchOption.AllDirectories);
            var jpgFiles = Directory.GetFiles(innerPath, $"{item.image_name}.jpg", SearchOption.AllDirectories);
            var innerPngImgPath = pngFiles.Length > 0 ? pngFiles[0] : Path.Combine(innerPath, $"{item.image_name}.png");
            var innerJpgImgPath = jpgFiles.Length > 0 ? jpgFiles[0] : Path.Combine(innerPath, $"{item.image_name}.jpg");
            if (outerImgPaths.Count > i && !string.IsNullOrEmpty(outerImgPaths[i]))
            {
                var outerPath = outerImgPaths[i];
                var outerPngFiles = Directory.GetFiles(outerPath, $"{item.image_name}.png", SearchOption.AllDirectories);
                var outerJpgFiles = Directory.GetFiles(outerPath, $"{item.image_name}.jpg", SearchOption.AllDirectories);
                var outerPngImgPath = outerPngFiles.Length > 0 ? outerPngFiles[0] : "";
                var outerJpgImgPath = outerJpgFiles.Length > 0 ? outerJpgFiles[0] : "";
                if (File.Exists(outerPngImgPath))
                {
                    File.Copy(outerPngImgPath, innerPngImgPath, true);
                    bool isNew = !File.Exists(innerPngImgPath + ".meta");
                    AssetDatabase.Refresh();
                    if (isNew)
                    {
                        ProcessSliceImage(innerPngImgPath, item);
                    }
                }

                if (File.Exists(outerJpgImgPath))
                {
                    File.Copy(outerJpgImgPath, innerJpgImgPath, true);
                    bool isNew = !File.Exists(innerJpgImgPath + ".meta");
                    AssetDatabase.Refresh();
                    if (isNew)
                    {
                        ProcessSliceImage(innerJpgImgPath, item);
                    }
                }
            }

            if (File.Exists(innerPngImgPath))
            {
                image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(innerPngImgPath);
            }
            else if (File.Exists(innerJpgImgPath))
            {
                image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(innerJpgImgPath);
            }

            if (image.sprite != null && image.sprite.border != Vector4.zero)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
            }
        }

        if (image.sprite == null)
        {
            Debug.LogError($"图片路径不存在: {item.image_name}");
        }

        return image;
    }

    private void ProcessSliceImage(string innerPath, Item item)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(innerPath);
        if (texture.width >= item.size.x && texture.height >= item.size.y)
        {
            return;
        }

        Vector4 border = new Vector4(0, 0, 0, 0);
        if (texture.width < item.size.x)
        {
            border.x = texture.width / 2;
            border.z = texture.width / 2;
        }

        if (texture.height < item.size.y)
        {
            border.y = texture.height / 2;
            border.w = texture.height / 2;
        }

        var importer = AssetImporter.GetAtPath(innerPath) as TextureImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteBorder = border;
        importer.SaveAndReimport();
        AssetDatabase.Refresh();
    }

    public enum LayerType
    {
        Image,
        Text
    }

    public class V2
    {
        public float x;
        public float y;
    }

    private class Item
    {
        public string name;
        public V2 pos;
        public V2 size;
        public bool transparent;
        public LayerType type;
        public string image_name;
        public string text;
        public string color;
        public float color_alpha;
        public float font_size;
        public string font_family;
        public string outline_color;
        public float outline_width;
        public float outline_alpha;
    }
}
