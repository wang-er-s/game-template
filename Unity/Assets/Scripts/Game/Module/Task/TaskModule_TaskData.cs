namespace ET
{
    public partial class TaskModule
    {
        private ObservableList<long> GetFinishTaskList(TimeWheelCycle cycle)
        {
            switch (cycle)
            {
                case TimeWheelCycle.Daily:
                    return this.taskModuleData.DailyFinishTask;
                case TimeWheelCycle.Weekly:
                    return this.taskModuleData.WeeklyFinishTask;
                case TimeWheelCycle.Monthly:
                    return this.taskModuleData.MonthlyFinishTask;
                default:
                    return this.taskModuleData.OtherFinishTask;
            }
        }

        private bool CheckTaskFinish(long id)
        {
            return this.CheckTaskFinish(TaskConfigFactory.Instance.Get(id));
        }

        private void AddFinishTask(long id)
        {
            this.AddFinishTask(TaskConfigFactory.Instance.Get(id));
        }

        private void AddFinishTask(TaskConfig task)
        {
            this.GetFinishTaskList(task.RefreshCycle).TryAddSingle(task.Id);
        }

        private void RemoveFinishTask(TaskConfig task)
        {
            this.GetFinishTaskList(task.RefreshCycle).TryRemove(task.Id);
        }

        private bool CheckTaskFinish(TaskConfig task)
        {
            return this.GetFinishTaskList(task.RefreshCycle).Contains(task.Id);
        }
    }
}
