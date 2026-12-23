namespace ET
{
    public interface IModule
    {
        ETTask<bool> InitData(IPlayerDataStore store);
        ETTask AfterInitData();
    }
}