using System.ComponentModel;
using System.IO;

namespace YooAsset.Editor
{
    /// <summary>
    /// 以收集器路径作为资源包名
    /// 注意：收集的所有文件打进一个资源包
    /// </summary>
    [DisplayName("YIUI")]
    public class YIUIFilterRule : IAssetFilterRule
    {
        public bool IsCollectAsset(AssetFilterRuleData data)
        {
            // 收集在Prefabs路径下的资源
            if (Path.GetExtension(data.AssetPath) == ".prefab")
            {
                return data.AssetPath.Contains("/Prefabs/");
            }

            return false;
        }

        public string FindAssetType => "Prefab";
    }
}
