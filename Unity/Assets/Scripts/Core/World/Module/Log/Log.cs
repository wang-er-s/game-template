using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ET
{
    public enum LogLevel
    {
        Msg,
        Warning,
        Error,
        None,
    }
    
    public partial class Log
    {
        [StaticField]
        public static LogLevel LogLevel = LogLevel.Msg;
        [StaticField]
        public static bool EnableSaveToFile = false;
        [StaticField]
        internal static bool EnableTime = true;
        [StaticField]
        internal static bool EnableStack = true;
        [StaticField]
        internal static string LogFileDir = "";
        [StaticField]
        internal static string LogFileName = "";
        [StaticField]
        internal static string Prefix = "> ";
        [StaticField]
        internal static StreamWriter LogFileWriter = (StreamWriter)null;
        [StaticField]
        internal static bool UseUnityEngine = true;

        static Log()
        {
            if (Log.UseUnityEngine)
                Log.LogFileDir = Application.persistentDataPath + "/DebugerLog/";
            else
                Log.LogFileDir = AppDomain.CurrentDomain.BaseDirectory + "/DebugerLog/";
        }

        public static void Error(string inString)
        {
            Log.Internal_LogError(inString);
            Log.LogToFile(inString);
        }

        public static void Warning(string inString)
        {
            Log.Internal_LogWarning(inString);
            Log.LogToFile(inString);
        }

        public static void Info(string inString)
        {
            Log.Internal_Log(inString);
            Log.LogToFile(inString);
        }
        
        [Conditional("DEBUG")]
        public static void Debug(string inString)
        {
            Log.Internal_Log(inString);
            Log.LogToFile(inString);
        }

        private static void Internal_Log(string msg, UnityEngine.Object context = null)
        {
            if (UseUnityEngine)
                UnityEngine.Debug.Log(msg, context);
            else
                Console.WriteLine(msg);
        }

        private static void Internal_LogWarning(string msg, UnityEngine.Object context = null)
        {
            if (UseUnityEngine)
                UnityEngine.Debug.LogWarning(msg, context);
            else
                Console.WriteLine(msg);
        }

        private static void Internal_LogError(string msg, UnityEngine.Object context = null)
        {
            if (UseUnityEngine)
            {
#if UNITY_EDITOR
                msg = Msg2LinkStackMsg(msg);
#endif 
                UnityEngine.Debug.LogError(msg, context);
            }
            else
                Console.WriteLine(msg);
        }
        
        private static string Msg2LinkStackMsg(string msg)
        {
            msg = Regex.Replace(msg,@"at (.*?) in (.*?\.cs):(\w+)", match =>
            {
                string path = match.Groups[2].Value;
                string line = match.Groups[3].Value;
                return $"{match.Groups[1].Value}\n<a href=\"{path}\" line=\"{line}\">{path}:{line}</a>";
            });
            return msg;
        }

        internal static void Msg(UnityEngine.Object content, string tag, string methodName, params object[] msgs)
        {
            if (LogLevel > LogLevel.Msg)
                return;
            string logText = Log.GetLogText(tag, methodName, msgs);
            Log.Internal_Log(Log.Prefix + logText, content);
            Log.LogToFile("[M]" + logText);
        }

        internal static void Error(
            UnityEngine.Object content,
            string tag,
            string methodName,
            params object[] msgs)
        {
            if (LogLevel > LogLevel.Error)
                return;
            string logText = Log.GetLogText(tag, methodName, msgs);
            Log.Internal_LogError(Log.Prefix + logText, content);
            Log.LogToFile("[E]" + logText);
        }

        internal static void Warning(
            UnityEngine.Object content,
            string tag,
            string methodName,
            params object[] msgs)
        {
            if (LogLevel > LogLevel.Warning)
                return;
            string logText = Log.GetLogText(tag, methodName, msgs);
            Log.Internal_LogWarning(Log.Prefix + logText, content);
            Log.LogToFile("[W]" + logText);
        }


        public static void Assert(bool condition, string message = "", UnityEngine.Object context = null)
        {
            if (condition)
                return;
            Log.LogToFile("[A]" + message);
        }

        private static string GetLogText(string tag, string methodName, params object[] msgs)
        {
            StringBuilder stringBuilder = new StringBuilder();
            if (Log.EnableTime)
            {
                DateTime now = DateTime.Now;
                stringBuilder.Append(now.ToString("HH:mm:ss.fff")).Append(" ");
            }

            if (!string.IsNullOrEmpty(tag) && !string.IsNullOrEmpty(methodName))
                stringBuilder.Append(tag).Append("::").Append(methodName).Append("()--->");
            foreach (object msg in msgs)
                stringBuilder.Append(msg).Append('\t');
            return stringBuilder.ToString();
        }

        internal static string CheckLogFileDir()
        {
            if (string.IsNullOrEmpty(Log.LogFileDir))
            {
                try
                {
                    Log.LogFileDir = !Log.UseUnityEngine
                        ? AppDomain.CurrentDomain.BaseDirectory + "/DebugerLog/"
                        : Application.persistentDataPath + "/DebugerLog/";
                }
                catch (Exception ex)
                {
                    Log.Internal_LogError("Debugger::CheckLogFileDir() " + ex.Message + ex.StackTrace);
                    return "";
                }
            }

            try
            {
                if (!Directory.Exists(Log.LogFileDir))
                    Directory.CreateDirectory(Log.LogFileDir);
            }
            catch (Exception ex)
            {
                Log.Internal_LogError("Debugger::CheckLogFileDir() " + ex.Message + ex.StackTrace);
                return "";
            }

            return Log.LogFileDir;
        }

        internal static string GenLogFileName() => DateTime.Now.GetDateTimeFormats('s')[0].ToString().Replace("-", "_")
            .Replace(":", "_").Replace(" ", "") + ".log";

        private static void LogToFile(string message, bool enableStack = false)
        {
            if (!Log.EnableSaveToFile)
                return;
            if (Log.LogFileWriter == null)
            {
                Log.LogFileName = Log.GenLogFileName();
                Log.LogFileDir = Log.CheckLogFileDir();
                if (string.IsNullOrEmpty(Log.LogFileDir))
                    return;
                string path = Log.LogFileDir + Log.LogFileName;
                try
                {
                    Log.LogFileWriter = File.AppendText(path);
                    Log.LogFileWriter.AutoFlush = true;
                }
                catch (Exception ex)
                {
                    Log.LogFileWriter = (StreamWriter)null;
                    Log.Internal_LogError("Debugger::LogToFile() " + ex.Message + ex.StackTrace);
                    return;
                }
            }

            if (Log.LogFileWriter == null)
                return;
            try
            {
                Log.LogFileWriter.WriteLine(message);
                if ((enableStack || Log.EnableStack) && Log.UseUnityEngine)
                    Log.LogFileWriter.WriteLine(StackTraceUtility.ExtractStackTrace());
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError(e);
            }
        }
    }
}