using System;

namespace ET
{
    /// <summary>
    /// 时间轮刷新事件处理器 - 监听时间轮事件并触发任务刷新
    /// </summary>
    [ComponentOf(typeof(TaskModule))]
    [Event(SceneType.All)]
    public class TimeWheelTaskRefreshEventHandler : AEvent<Scene, TimeWheelRefreshEvent>
    {
        protected override async ETTask Run(Scene scene, TimeWheelRefreshEvent args)
        {
            Scene root = scene.Root();
            PlayerSaveComponent saveComp = root.GetComponent<PlayerSaveComponent>();
            if (saveComp == null || !saveComp.IsReady)
            {
                await ETTask.CompletedTask;
                return;
            }
            TaskModule taskModule = root.GetComponent<TaskModule>();
            if (taskModule == null)
            {
                await ETTask.CompletedTask;
                return;
            }
            DateTime utcNow = args.TriggerUtcTime == default ? DateTime.UtcNow : args.TriggerUtcTime;
            taskModule.OnCycleRefresh(args.Cycle, utcNow);
            await ETTask.CompletedTask;
        }
    }
}
