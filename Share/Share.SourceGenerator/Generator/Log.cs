using System.IO;

namespace ET.Generator
{
    public static class Log
    {
        private static readonly string LogFilePath = "E:\\xiuxian22\\MergeBattle\\Share\\Share.SourceGenerator\\Generator\\Log.txt";

        public static void Info(string message)
        {
            string logEntry = $"[{System.DateTime.Now:MM-dd HH:mm:ss}] INFO: {message}";
            File.AppendAllText(LogFilePath, logEntry + System.Environment.NewLine);
        }
    }
}