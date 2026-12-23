using IngameDebugConsole;

namespace ET
{
    public static class GMCommand
    {
        private const string AddItemCommand = "添加物品";

        public static void Register()
        {
            // Remove first: DebugLogConsole.AddCommand has an index bug on duplicate overwrite.
            DebugLogConsole.RemoveCommand(AddItemCommand);
            DebugLogConsole.AddCommand<long, int>(AddItemCommand, "", AddItem);
        }

        private static void AddItem(long itemConfigId, int count)
        {
            PlayerSaveComponent saveComp = Root.Instance.Scene.GetComponent<PlayerSaveComponent>();
            if (saveComp == null || !saveComp.IsReady)
            {
                Log.Error("GM command blocked: PlayerSaveComponent is not ready.");
                return;
            }
            BackpackModule backpackModule = Root.Instance.Scene.GetComponent<BackpackModule>();
            if (backpackModule == null)
            {
                Log.Error("GM command blocked: BackpackModule is missing.");
                return;
            }
            backpackModule.UpdateByConfigId(itemConfigId, count);
        }
    }
}
