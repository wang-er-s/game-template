using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AIBridge.Editor;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace ET.Editor.GameRebuild
{
    public sealed class WalkthroughRunResult
    {
        public bool Success { get; set; }
        public string EvidenceDirectory { get; set; }
        public int PassedCount { get; set; }
        public int FailedCount { get; set; }
        public string Summary { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class WalkthroughEvidenceRunner
    {
        public const string EvidenceDirEnvVar = "UNITY_TEMPLATE_EVIDENCE_DIR";

        public static void ValidateEvidenceDirectory(string evidenceDir)
        {
            if (string.IsNullOrWhiteSpace(evidenceDir))
            {
                throw new InvalidOperationException(
                    "Evidence directory path is null or empty."
                    + "\nWhy: 走查证据目录为空会导致截图与运行日志无法落盘。"
                    + "\nFix: 传入有效的证据目录路径或合法的 ticketSlug 与 round。");
            }

            if (File.Exists(evidenceDir))
            {
                throw new InvalidOperationException(
                    $"Evidence directory path '{evidenceDir}' is occupied by an existing regular file."
                    + "\nWhy: 目标证据路径被同名普通文件占用，无法作为目录写入截图与运行日志。"
                    + $"\nFix: 删除或移走占用的普通文件 '{evidenceDir}' 后重试。");
            }

            try
            {
                Directory.CreateDirectory(evidenceDir);
                string probePath = Path.Combine(evidenceDir, ".write_probe_" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probePath, "ok");
                File.Delete(probePath);
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(
                    $"Evidence directory '{evidenceDir}' cannot be created or written: {e.Message}"
                    + "\nWhy: 证据目录不可创建或不可写会导致走查静默丢证。"
                    + $"\nFix: 检查目录权限与路径合法性 '{evidenceDir}' 后重试。",
                    e);
            }
        }

        public static Vector2Int ValidateGameViewPrecheck(int expectedWidth = 0, int expectedHeight = 0)
        {
            if (expectedWidth < 0 || expectedHeight < 0 || (expectedWidth == 0) != (expectedHeight == 0))
            {
                throw new InvalidOperationException(
                    $"Invalid expected GameView resolution {expectedWidth}x{expectedHeight}."
                    + "\nWhy: 期望分辨率必须同时为 0（不校验具体尺寸）或同时为正整数。"
                    + "\nFix: 传入 (0, 0) 或同时指定合法的 expectedWidth 与 expectedHeight。");
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                throw new InvalidOperationException(
                    $"Unity Editor is busy (isCompiling={EditorApplication.isCompiling}, isUpdating={EditorApplication.isUpdating})."
                    + "\nWhy: 在脚本编译或资源刷新期间启动走查或截屏会导致域名重载中断与无效画面。"
                    + "\nFix: 等待 Editor 编译与资源导入完全结束后再执行走查。");
            }

            // Use ScreenshotHelper.Backend.TryGetSize synchronously to avoid blocking the main thread on CaptureGameView's frame-waiting IEnumerator or writing temp screenshots.
            if (!ScreenshotHelper.Backend.TryGetSize(out int actualWidth, out int actualHeight, out string error)
                || actualWidth <= 0
                || actualHeight <= 0)
            {
                throw new InvalidOperationException(
                    $"GameView screenshot precheck failed: {(string.IsNullOrEmpty(error) ? "invalid GameView size" : error)} (actual={actualWidth}x{actualHeight})."
                    + "\nWhy: GameView 未打开或不可渲染会导致走查截图失败或产出无效空图。"
                    + "\nFix: 在 Unity Editor 中打开可见的 GameView 窗口并确认其分辨率有效后重试。");
            }

            if (expectedWidth > 0 && expectedHeight > 0 && (actualWidth != expectedWidth || actualHeight != expectedHeight))
            {
                throw new InvalidOperationException(
                    $"GameView resolution mismatch: actual={actualWidth}x{actualHeight}, expected={expectedWidth}x{expectedHeight}."
                    + "\nWhy: 走查截图分辨率与目标逻辑分辨率基准不一致，无法进行 1:1 视觉验收。"
                    + $"\nFix: 在 Unity Editor GameView 中手动切换分辨率预设为 {expectedWidth}x{expectedHeight} 后重试。");
            }

            return new Vector2Int(actualWidth, actualHeight);
        }

        public static void RunPlayModeWalkthrough(
            string ticketSlug,
            string round,
            string[] testNames,
            int expectedWidth = 0,
            int expectedHeight = 0,
            Action<WalkthroughRunResult> onFinished = null)
        {
            ValidatePathSegment(ticketSlug, nameof(ticketSlug));
            ValidatePathSegment(round, nameof(round));

            if (testNames == null || testNames.Length == 0)
            {
                throw new ArgumentException(
                    "testNames must contain at least one PlayMode test name."
                    + "\nWhy: 未指定走查用例无法执行定向 PlayMode 验收。"
                    + "\nFix: 传入至少一个 PlayMode Integration 测试全名。",
                    nameof(testNames));
            }

            string evidenceDir = ResolveEvidenceDirectory(ticketSlug, round);
            ValidateEvidenceDirectory(evidenceDir);
            ValidateGameViewPrecheck(expectedWidth, expectedHeight);

            string previousEvidenceDir = Environment.GetEnvironmentVariable(EvidenceDirEnvVar);
            Environment.SetEnvironmentVariable(EvidenceDirEnvVar, evidenceDir);

            TestRunnerApi api = ScriptableObject.CreateInstance<TestRunnerApi>();
            WalkthroughCallbacks callbacks = ScriptableObject.CreateInstance<WalkthroughCallbacks>();
            callbacks.Initialize(api, evidenceDir, previousEvidenceDir, onFinished);
            api.RegisterCallbacks(callbacks);

            try
            {
                api.Execute(new ExecutionSettings(new Filter
                {
                    testMode = TestMode.PlayMode,
                    categoryNames = new[] { "Integration" },
                    testNames = testNames
                }));
            }
            catch
            {
                try
                {
                    api.UnregisterCallbacks(callbacks);
                    UnityEngine.Object.DestroyImmediate(callbacks);
                    UnityEngine.Object.DestroyImmediate(api);
                }
                finally
                {
                    Environment.SetEnvironmentVariable(EvidenceDirEnvVar, previousEvidenceDir);
                }

                throw;
            }
        }

        private static string ResolveEvidenceDirectory(string ticketSlug, string round)
        {
            DirectoryInfo unityRoot = Directory.GetParent(Application.dataPath);
            DirectoryInfo repoRoot = unityRoot?.Parent;
            if (repoRoot == null)
            {
                throw new InvalidOperationException(
                    $"Cannot resolve repository root from Application.dataPath '{Application.dataPath}'."
                    + "\nWhy: 无法从 Unity 工程路径推算仓库根目录。"
                    + "\nFix: 确认工程位于 <repoRoot>/Unity/Assets 结构下。");
            }

            return Path.Combine(repoRoot.FullName, ".agents", "rebuild", "rebuild-evidence", ticketSlug, round);
        }

        private static void ValidatePathSegment(string segment, string paramName)
        {
            if (string.IsNullOrWhiteSpace(segment)
                || segment.Contains("..")
                || segment.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
            {
                throw new ArgumentException(
                    $"Invalid path segment '{segment}' for {paramName}."
                    + "\nWhy: 非法路径段会导致证据目录越界或创建失败。"
                    + $"\nFix: 为 {paramName} 传入不含路径分隔符与 '..' 的普通目录名。",
                    paramName);
            }
        }

        // Inherit ScriptableObject so TestRunnerApi callbacks and env-var cleanup survive PlayMode domain reload.
        private sealed class WalkthroughCallbacks : ScriptableObject, ICallbacks
        {
            [SerializeField] private TestRunnerApi api;
            [SerializeField] private string evidenceDirectory;
            [SerializeField] private string previousEvidenceDirectory;
            [SerializeField] private bool hadPreviousEvidenceDirectory;

            [NonSerialized] private Action<WalkthroughRunResult> onComplete;

            public void Initialize(
                TestRunnerApi runnerApi,
                string evidenceDir,
                string previousEvidenceDir,
                Action<WalkthroughRunResult> onFinished)
            {
                this.api = runnerApi;
                this.evidenceDirectory = evidenceDir;
                this.previousEvidenceDirectory = previousEvidenceDir ?? string.Empty;
                this.hadPreviousEvidenceDirectory = previousEvidenceDir != null;
                this.onComplete = onFinished;
            }

            public void RunStarted(ITestAdaptor testsToRun)
            {
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                int passed = result != null ? result.PassCount : 0;
                int failed = result != null ? result.FailCount : 0;
                var failureLines = new List<string>();
                if (result != null)
                {
                    CollectFailures(result, failureLines);
                }

                bool success = result != null
                    && result.TestStatus == TestStatus.Passed
                    && failed == 0
                    && passed > 0;

                string errorMessage = null;
                if (!success)
                {
                    if (failureLines.Count > 0)
                    {
                        errorMessage = string.Join("\n", failureLines);
                    }
                    else if (passed == 0)
                    {
                        errorMessage = "No matching PlayMode Integration tests executed.";
                    }
                    else
                    {
                        errorMessage = $"Test run finished with status {result?.TestStatus}.";
                    }
                }

                var sb = new StringBuilder();
                sb.Append($"[WalkthroughEvidenceRunner] {(success ? "PASSED" : "FAILED")} ");
                sb.Append($"(passed={passed}, failed={failed}, evidenceDir='{this.evidenceDirectory}')");
                if (!string.IsNullOrEmpty(errorMessage))
                {
                    sb.Append("\n").Append(errorMessage);
                }

                var runResult = new WalkthroughRunResult
                {
                    Success = success,
                    EvidenceDirectory = this.evidenceDirectory,
                    PassedCount = passed,
                    FailedCount = failed,
                    Summary = sb.ToString(),
                    ErrorMessage = errorMessage
                };

                Action<WalkthroughRunResult> callback = this.onComplete;
                string restoreValue = this.hadPreviousEvidenceDirectory ? this.previousEvidenceDirectory : null;

                try
                {
                    if (this.api != null)
                    {
                        this.api.UnregisterCallbacks(this);
                        UnityEngine.Object.DestroyImmediate(this.api);
                    }
                }
                finally
                {
                    Environment.SetEnvironmentVariable(EvidenceDirEnvVar, restoreValue);
                    UnityEngine.Object.DestroyImmediate(this);
                }

                if (!runResult.Success)
                {
                    Debug.LogError(runResult.Summary);
                }

                callback?.Invoke(runResult);
            }

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
            }

            private static void CollectFailures(ITestResultAdaptor node, List<string> failures)
            {
                if (!node.HasChildren)
                {
                    if (node.TestStatus == TestStatus.Failed)
                    {
                        failures.Add($"  - {node.FullName}: {node.Message}");
                    }

                    return;
                }

                foreach (ITestResultAdaptor child in node.Children)
                {
                    CollectFailures(child, failures);
                }
            }
        }
    }
}
