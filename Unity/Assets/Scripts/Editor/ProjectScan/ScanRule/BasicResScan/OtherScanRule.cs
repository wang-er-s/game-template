using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Video;

namespace ET
{
    public class VideoSizeLimitScanRule : ScanRuleWithDir
    {
        public override string RuleId { get; } = "Video_SizeLimit";
        public override string Menu { get; } = $"{nameof(BasicResCheckMenu)}";
        public override RulePriority Priority { get; } = RulePriority.Medium;
        public override void Scan()
        {
            int limit = int.Parse(Value); ;
            InternalScanObject<VideoClip>("t:VideoClip", (clip, path) =>
            {
                if (clip.width > limit && clip.height > limit)
                {
                    ScanResult.Add(new object[] { path, new KeyValue("视频的宽高", new float2(clip.width, clip.height)) });
                }
            });
        }
    }
}