namespace ET
{
    [Invoke(TimerInvokeType.TimeWheelTimer)]
    public class TimeWheelTimerHandler : ATimer<TimeWheelComponent>
    {
        protected override void Run(TimeWheelComponent timeWheel)
        {
            if (timeWheel == null || timeWheel.IsDisposed || !timeWheel.IsRunning)
            {
                return;
            }
            timeWheel.AlignNow();
        }
    }
}
