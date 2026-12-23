using UnityEditor;

namespace AIBridge.Editor
{
    /// <summary>
    /// Web Console 本地服务的配置（EditorPrefs 持久化）。
    /// </summary>
    public static class AIBridgeWebConsoleSettings
    {
        private const string PortKey = "AIBridge.WebConsole.Port";
        public const int DefaultPort = 27183;

        public static int Port
        {
            get
            {
                var port = EditorPrefs.GetInt(PortKey, DefaultPort);
                return System.Math.Max(1024, System.Math.Min(65535, port));
            }
            set
            {
                var normalized = System.Math.Max(1024, System.Math.Min(65535, value));
                EditorPrefs.SetInt(PortKey, normalized);
            }
        }

        public static void Reset()
        {
            EditorPrefs.DeleteKey(PortKey);
        }
    }
}
