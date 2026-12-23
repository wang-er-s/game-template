using System;
using System.Collections.Generic;

namespace ET
{
    [SaveDocument(GameModuleEnum.Player, 17)]
    public class PlayerModuleData
    {
        [NoEventModuleData]
        public string UserId;

        [NoEventModuleData]
        public string PersonaId;

        /// <summary>
        /// GM权限标志（不信任存档，恒为 false）
        /// </summary>
        [EventModuleData]
        public bool Gm = false;

        /// <summary>
        /// 安装时间（UTC Ticks）
        /// </summary>
        [NoEventModuleData]
        [SaveField(2)]
        public long RegisterTimeUtcTicks;

        /// <summary>
        /// 上次登录时间（UTC Ticks）
        /// </summary>
        [NoEventModuleData]
        [SaveField(3)]
        public long LastLoginTimeUtcTicks;

        /// <summary>
        /// 连续登录天数
        /// </summary>
        [EventModuleData]
        [SaveField(4)]
        public int ContinueLoginDays;

        /// <summary>
        /// 累计登陆天数
        /// </summary>
        [EventModuleData]
        [SaveField(5)]
        public int LoginDays;

        /// <summary>
        /// 是否首次登录游戏
        /// </summary>
        [NoEventModuleData]
        [SaveField(6)]
        public bool IsFirstGame;

        [EventModuleData]
        [SaveField(1)]
        public string Name = "Player";
        // tags 7-12 retired

        [EventModuleData]
        [SaveField(13)]
        public int MusicVolumePercent = 100;

        [EventModuleData]
        [SaveField(14)]
        public int SoundVolumePercent = 100;

        [EventModuleData]
        [SaveField(15)]
        public bool MusicMute = false;

        [EventModuleData]
        [SaveField(16)]
        public bool SoundMute = false;

        [EventModuleData]
        [SaveField(17)]
        public string Language = "";
    }
}
