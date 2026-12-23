using UnityEditor;

namespace ET
{
    public interface ISOSelected
    {
        void OnSelected();
    }
    
    public static class SOSelectedExecutor
    { 
        [InitializeOnLoadMethod]
        public static void Execute()
        {
            Selection.selectionChanged -= DoSelected;
            Selection.selectionChanged += DoSelected;
            DoSelected();
        }
        
        private static void DoSelected()
        {
            if (Selection.activeObject is ISOSelected so)
            {
                so.OnSelected();
            }
        }
    }
}