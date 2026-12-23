using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ET.Tests.PlayMode
{
    public sealed class GameRuntimeTestHost
    {
        public const string EvidenceDirEnvVar = "UNITY_TEMPLATE_EVIDENCE_DIR";

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private readonly List<string> errors = new List<string>();
        private readonly List<string> managedSnapshotDirectories = new List<string>();
        private int warningCount;
        private bool runtimeErrorsAsserted;
        private int assertedErrorCount;
        private bool logHookAttached;
        private bool disposed;

        public string SaveRootDirectory { get; private set; }

        public string EvidenceDirectory { get; private set; }

        public Scene RootScene => Root.Instance != null ? Root.Instance.Scene : null;

        public CurrentScenesComponent CurrentScenes
        {
            get
            {
                Scene root = this.RootScene;
                return root != null && !root.IsDisposed ? root.GetComponent<CurrentScenesComponent>() : null;
            }
        }

        public Scene GameScene => this.CurrentScenes != null && !this.CurrentScenes.IsDisposed ? this.CurrentScenes.Scene : null;

        public YIUIRootComponent YIUIRoot
        {
            get
            {
                Scene scene = this.GameScene;
                return scene != null && !scene.IsDisposed ? scene.GetComponent<YIUIRootComponent>() : null;
            }
        }

        public ResourcesLoaderComponent ResourcesLoader
        {
            get
            {
                Scene scene = this.GameScene;
                return scene != null && !scene.IsDisposed ? scene.GetComponent<ResourcesLoaderComponent>() : null;
            }
        }

        public SoundComponent Sound
        {
            get
            {
                Scene root = this.RootScene;
                return root != null && !root.IsDisposed ? root.GetComponent<SoundComponent>() : null;
            }
        }

        public PlayerSaveComponent SaveComponent
        {
            get
            {
                Scene root = this.RootScene;
                return root != null && !root.IsDisposed ? root.GetComponent<PlayerSaveComponent>() : null;
            }
        }

        public IReadOnlyList<string> Errors => this.errors;

        public int WarningCount => this.warningCount;

        public GameRuntimeTestHost()
            : this(null)
        {
        }

        public GameRuntimeTestHost(string evidenceDirectory)
        {
            this.SaveRootDirectory = CreateTempSaveDirectory();

            string resolvedEvidenceDir = string.IsNullOrWhiteSpace(evidenceDirectory)
                ? Environment.GetEnvironmentVariable(EvidenceDirEnvVar)
                : evidenceDirectory;
            this.EvidenceDirectory = string.IsNullOrWhiteSpace(resolvedEvidenceDir)
                ? null
                : resolvedEvidenceDir.Trim();

            PlayerSaveBridge.SaveDirectoryOverride = this.SaveRootDirectory;
            Application.logMessageReceived += this.OnLogMessageReceived;
            this.logHookAttached = true;
        }

        public static GameRuntimeTestHost Create(string evidenceDirectory = null)
        {
            return new GameRuntimeTestHost(evidenceDirectory);
        }

        public string WriteEvidenceLog(string fileName, string content)
        {
            ValidateEvidenceFileName(fileName);
            string dir = EnsureWritableEvidenceDirectory(this.EvidenceDirectory);
            string fullPath = Path.Combine(dir, fileName);

            try
            {
                File.WriteAllText(fullPath, content ?? string.Empty);
                return fullPath;
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(
                    $"Failed to write evidence log '{fullPath}': {e.Message}"
                    + "\nWhy: 证据日志落盘失败会导致走查结论缺少可追溯记录。"
                    + $"\nFix: 检查证据路径 '{fullPath}' 的写入权限或文件占用后重试。",
                    e);
            }
        }

        public IEnumerator CaptureScreenshot(string fileName, float timeoutSeconds = 5f)
        {
            string fullPath = PrepareScreenshotPath(this.EvidenceDirectory, fileName);
            return CaptureScreenshotRoutine(fullPath, timeoutSeconds);
        }

        public void FlushAndAssertNoRuntimeErrors(string logFileName = "runtime-errors.log")
        {
            this.runtimeErrorsAsserted = true;
            this.assertedErrorCount = this.errors.Count;

            string summary = this.errors.Count == 0
                ? $"Errors: 0\nWarnings: {this.warningCount}\n(none)\n"
                : $"Errors: {this.errors.Count}\nWarnings: {this.warningCount}\n  - " + string.Join("\n  - ", this.errors) + "\n";

            if (!string.IsNullOrWhiteSpace(this.EvidenceDirectory))
            {
                this.WriteEvidenceLog(logFileName, summary);
            }

            if (this.errors.Count > 0)
            {
                Assert.Fail(
                    $"GameRuntimeTestHost detected {this.errors.Count} runtime error(s) (Warnings: {this.warningCount}):\n  - "
                    + string.Join("\n  - ", this.errors)
                    + "\nWhy: 走查或集成测试期间出现 Console Error/Exception/Assert，门禁要求运行态 0 报错。"
                    + "\nFix: 检查上述运行时报错堆栈及落盘日志并修复根因。");
            }
        }

        public string CaptureSaveSnapshot()
        {
            if (this.disposed)
            {
                throw new ObjectDisposedException(nameof(GameRuntimeTestHost));
            }

            if (string.IsNullOrWhiteSpace(this.SaveRootDirectory) || !Directory.Exists(this.SaveRootDirectory))
            {
                throw new InvalidOperationException(
                    $"Save root directory '{this.SaveRootDirectory}' does not exist."
                    + "\nWhy: 临时存档目录不存在，无法采集当前落盘存档快照。"
                    + "\nFix: 确保在 DisposeAndCleanAsync 之前调用 CaptureSaveSnapshot()。");
            }

            string snapshotDir = Path.Combine(
                Path.GetTempPath(),
                "UnityTemplate_SaveSnapshot_" + Guid.NewGuid().ToString("N"));
            CopyDirectoryRecursive(this.SaveRootDirectory, snapshotDir);
            this.managedSnapshotDirectories.Add(snapshotDir);
            return snapshotDir;
        }

        public void RestoreSaveSnapshot(string snapshotDir)
        {
            if (this.disposed)
            {
                throw new ObjectDisposedException(nameof(GameRuntimeTestHost));
            }

            if (string.IsNullOrWhiteSpace(snapshotDir) || !Directory.Exists(snapshotDir))
            {
                throw new DirectoryNotFoundException(
                    $"Save snapshot directory '{snapshotDir}' does not exist."
                    + "\nWhy: 存档快照目录无效或已被清理，无法在启动前恢复存档。"
                    + "\nFix: 在原 Host 清理快照前完成 RestoreSaveSnapshot，或传入有效的快照目录路径。");
            }

            ClearDirectoryContents(this.SaveRootDirectory);
            CopyDirectoryRecursive(snapshotDir, this.SaveRootDirectory);
            PlayerSaveBridge.SaveDirectoryOverride = this.SaveRootDirectory;
        }

        public IEnumerator ColdRestartPreservingSaveAsync(float timeoutSeconds = 15f)
        {
            if (this.disposed)
            {
                Assert.Fail(
                    "GameRuntimeTestHost.ColdRestartPreservingSaveAsync called on a disposed host."
                    + "\nWhy: 已释放的 Host 无法执行冷重启。"
                    + "\nFix: 在 DisposeAndCleanAsync 之前调用 ColdRestartPreservingSaveAsync。");
                yield break;
            }

            string backupDir = Path.Combine(
                Path.GetTempPath(),
                "UnityTemplate_ColdRestartBackup_" + Guid.NewGuid().ToString("N"));
            CopyDirectoryRecursive(this.SaveRootDirectory, backupDir);

            List<string> cleanupErrors = new List<string>();
            bool backupDeleted = false;
            try
            {
                yield return this.TeardownRuntimeAndCleanSaveDirAsync(cleanupErrors, detachLogHook: false);

                if (cleanupErrors.Count > 0)
                {
                    Assert.Fail(
                        "GameRuntimeTestHost.ColdRestartPreservingSaveAsync teardown failed:\n  - "
                        + string.Join("\n  - ", cleanupErrors)
                        + "\nWhy: 冷重启前清场不彻底会导致旧单例或旧节点污染第二次启动。"
                        + "\nFix: 检查 World.Instance.Dispose()、DontDestroyOnLoad 节点销毁与临时存档释放。");
                    yield break;
                }

                string nextSaveDir = CreateTempSaveDirectory();
                CopyDirectoryRecursive(backupDir, nextSaveDir);
                this.SaveRootDirectory = nextSaveDir;
                PlayerSaveBridge.SaveDirectoryOverride = this.SaveRootDirectory;

                TryDeleteDirectory(backupDir);
                backupDeleted = true;
            }
            finally
            {
                if (!backupDeleted)
                {
                    TryDeleteDirectory(backupDir);
                }
            }

            yield return this.BootToGameReady(timeoutSeconds);
        }

        public IEnumerator WaitFrames(int frames)
        {
            int count = Mathf.Max(0, frames);
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        public IEnumerator WaitUntil(Func<bool> predicate, float timeoutSeconds, string description)
        {
            if (predicate == null)
            {
                Assert.Fail(
                    $"GameRuntimeTestHost.WaitUntil received null predicate ({description})."
                    + "\nWhy: 缺少等待条件谓词无法评估是否就绪。"
                    + "\nFix: 传入有效的条件判断委托。");
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + Mathf.Max(0.01f, timeoutSeconds);
            while (true)
            {
                if (predicate())
                {
                    yield break;
                }

                if (Time.realtimeSinceStartup >= deadline)
                {
                    string errorSummary = this.errors.Count > 0
                        ? string.Join("\n  - ", this.errors)
                        : "(none)";
                    Assert.Fail(
                        $"GameRuntimeTestHost.WaitUntil timed out after {timeoutSeconds:0.##}s waiting for {description}. "
                        + $"Errors({this.errors.Count}):\n  - {errorSummary}"
                        + "\nWhy: 目标运行态条件未在超时内达成，可能存在异步卡死、状态未迁移或面板/对象未生效。"
                        + "\nFix: 检查对应状态机、异步任务或运行时错误日志。");
                    yield break;
                }

                yield return null;
            }
        }

        public T FindOpenPanel<T>() where T : Entity
        {
            YIUIRootComponent yiuiRoot = this.YIUIRoot;
            if (yiuiRoot == null || yiuiRoot.IsDisposed || yiuiRoot.ChildrenCount() == 0)
            {
                return null;
            }

            foreach (Entity child in yiuiRoot.Children.Values)
            {
                if (child is YIUIComponent uiBase
                    && !uiBase.IsDisposed
                    && uiBase.ActiveSelf
                    && uiBase.OwnerUIEntity is T panel
                    && !panel.IsDisposed)
                {
                    return panel;
                }
            }

            return null;
        }

        public IEnumerator WaitPanelOpenAsync<T>(float timeoutSeconds = 5f) where T : Entity
        {
            yield return this.WaitUntil(
                () => this.FindOpenPanel<T>() != null,
                timeoutSeconds,
                $"panel '{typeof(T).Name}' to open on YIUIRoot");
        }

        public IEnumerator WaitPanelClosedAsync<T>(float timeoutSeconds = 5f) where T : Entity
        {
            yield return this.WaitUntil(
                () => this.FindOpenPanel<T>() == null,
                timeoutSeconds,
                $"panel '{typeof(T).Name}' to close on YIUIRoot");
        }

        public void ClickButton<TPanel>(string buttonPathOrName) where TPanel : Entity
        {
            if (string.IsNullOrWhiteSpace(buttonPathOrName))
            {
                Assert.Fail(
                    $"GameRuntimeTestHost.ClickButton<{typeof(TPanel).Name}> received empty buttonPathOrName."
                    + "\nWhy: 按钮路径或名称为空，无法定位 UI 按钮。"
                    + "\nFix: 传入面板内按钮的相对路径或节点名称。");
            }

            TPanel panel = this.FindOpenPanel<TPanel>();
            if (panel == null)
            {
                Assert.Fail(
                    $"GameRuntimeTestHost.ClickButton<{typeof(TPanel).Name}>('{buttonPathOrName}') could not find an open panel."
                    + "\nWhy: 目标面板未打开或已关闭，无法触发其内部按钮。"
                    + "\nFix: 先打开目标面板并通过 WaitPanelOpenAsync 等待就绪后再点击按钮。");
            }

            YIUIComponent uiBase = panel.GetParent<YIUIComponent>();
            GameObject panelRoot = uiBase != null && !uiBase.IsDisposed ? uiBase.OwnerGameObject : null;
            if (panelRoot == null)
            {
                Assert.Fail(
                    $"GameRuntimeTestHost.ClickButton<{typeof(TPanel).Name}>('{buttonPathOrName}') found panel without OwnerGameObject."
                    + "\nWhy: 面板实体缺少有效 GameObject，无法定位按钮组件。"
                    + "\nFix: 检查 YIUI 面板生命周期与 Prefab 实例化是否完成。");
            }

            Button button = FindButtonInHierarchy(panelRoot, buttonPathOrName);
            if (button == null)
            {
                Assert.Fail(
                    $"GameRuntimeTestHost.ClickButton<{typeof(TPanel).Name}> could not find Button '{buttonPathOrName}' under '{panelRoot.name}'."
                    + "\nWhy: 面板节点树中不存在目标路径或名称的 Button 组件。"
                    + "\nFix: 核对 Prefab 层级路径/按钮名称是否正确。");
            }

            if (!button.gameObject.activeInHierarchy || !button.interactable)
            {
                Assert.Fail(
                    $"GameRuntimeTestHost.ClickButton<{typeof(TPanel).Name}>('{buttonPathOrName}') cannot click button "
                    + $"(activeInHierarchy={button.gameObject.activeInHierarchy}, interactable={button.interactable})."
                    + "\nWhy: 不可见或不可交互的按钮不应被强行触发。"
                    + "\nFix: 等待按钮处于激活且可交互状态后再点击，或检查面板显隐/禁用逻辑。");
            }

            button.onClick.Invoke();
        }

        internal static string EnsureWritableEvidenceDirectory(string evidenceDirectory)
        {
            if (string.IsNullOrWhiteSpace(evidenceDirectory))
            {
                throw new InvalidOperationException(
                    $"Evidence directory is not configured (set via GameRuntimeTestHost.Create or env '{EvidenceDirEnvVar}')."
                    + "\nWhy: 未配置证据目录无法落盘截图或运行日志。"
                    + $"\nFix: 通过 GameRuntimeTestHost.Create(dir) 或环境变量 {EvidenceDirEnvVar} 指定可写证据目录。");
            }

            if (File.Exists(evidenceDirectory))
            {
                throw new InvalidOperationException(
                    $"Evidence directory path '{evidenceDirectory}' is occupied by a regular file."
                    + "\nWhy: 证据路径被同名普通文件占用，无法创建目录或写入证据。"
                    + $"\nFix: 删除或移走普通文件 '{evidenceDirectory}' 后重试。");
            }

            try
            {
                Directory.CreateDirectory(evidenceDirectory);
                string probePath = Path.Combine(evidenceDirectory, ".write_probe_" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probePath, "ok");
                File.Delete(probePath);
                return evidenceDirectory;
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(
                    $"Evidence directory '{evidenceDirectory}' is not writable: {e.Message}"
                    + "\nWhy: 证据目录不可创建或不可写会导致走查静默丢证。"
                    + $"\nFix: 检查目录权限与路径合法性 '{evidenceDirectory}' 后重试。",
                    e);
            }
        }

        internal static bool IsValidPngFile(string filePath, out string failureReason)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                failureReason = "file does not exist";
                return false;
            }

            try
            {
                using (FileStream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (stream.Length <= PngSignature.Length)
                    {
                        failureReason = $"file size {stream.Length} bytes is too small to be a valid PNG";
                        return false;
                    }

                    byte[] header = new byte[PngSignature.Length];
                    int read = stream.Read(header, 0, header.Length);
                    if (read < PngSignature.Length)
                    {
                        failureReason = $"could only read {read} header bytes";
                        return false;
                    }

                    for (int i = 0; i < PngSignature.Length; i++)
                    {
                        if (header[i] != PngSignature[i])
                        {
                            failureReason = "PNG magic header mismatch";
                            return false;
                        }
                    }
                }

                failureReason = null;
                return true;
            }
            catch (IOException e)
            {
                failureReason = "file is still busy or unreadable: " + e.Message;
                return false;
            }
        }

        internal static IEnumerator WaitForValidPngFile(string fullPath, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + Mathf.Max(0.01f, timeoutSeconds);
            string lastReason = "capture not started";
            while (Time.realtimeSinceStartup < deadline)
            {
                if (IsValidPngFile(fullPath, out lastReason))
                {
                    yield break;
                }

                yield return null;
            }

            if (IsValidPngFile(fullPath, out lastReason))
            {
                yield break;
            }

            Assert.Fail(
                $"Screenshot capture failed or timed out after {timeoutSeconds:0.##}s at '{fullPath}' ({lastReason})."
                + "\nWhy: 截图未在超时内落盘或产出非有效 PNG 文件，无法作为运行态视觉证据。"
                + "\nFix: 检查 GameView 是否可见渲染、目标磁盘是否可写以及截图路径是否被占用。");
        }

        private static string PrepareScreenshotPath(string evidenceDirectory, string fileName)
        {
            ValidateEvidenceFileName(fileName);
            string dir = EnsureWritableEvidenceDirectory(evidenceDirectory);
            string fullPath = Path.Combine(dir, fileName);

            if (Directory.Exists(fullPath))
            {
                throw new InvalidOperationException(
                    $"Screenshot target path '{fullPath}' is an existing directory."
                    + "\nWhy: 目标截图路径被同名目录占用，无法写入 PNG 文件。"
                    + $"\nFix: 清理或更换截图目标路径 '{fullPath}'。");
            }

            if (File.Exists(fullPath))
            {
                try
                {
                    File.Delete(fullPath);
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException(
                        $"Failed to remove stale screenshot '{fullPath}': {e.Message}"
                        + "\nWhy: 无法清理旧截图会导致误把历史截图当成本轮证据。"
                        + $"\nFix: 关闭占用 '{fullPath}' 的进程或手动删除旧文件后重试。",
                        e);
                }
            }

            return fullPath;
        }

        private static IEnumerator CaptureScreenshotRoutine(string fullPath, float timeoutSeconds)
        {
            ScreenCapture.CaptureScreenshot(fullPath);
            yield return WaitForValidPngFile(fullPath, timeoutSeconds);
        }

        private static void ValidateEvidenceFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)
                || fileName.Contains("..")
                || fileName.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
            {
                throw new ArgumentException(
                    $"Invalid evidence file name '{fileName}'."
                    + "\nWhy: 证据文件名不能为空或包含路径分隔符/上级目录跳转。"
                    + "\nFix: 传入纯文件名（如 walkthrough.log 或 01-game-ready.png）。",
                    nameof(fileName));
            }
        }

        public IEnumerator BootToGameReady(float timeoutSeconds = 15f)
        {
            if (Init.Instance != null || Root.Instance != null)
            {
                Assert.Fail(
                    "GameRuntimeTestHost.BootToGameReady detected leftover runtime state before boot "
                    + $"(Init.Instance={(Init.Instance != null ? "Alive" : "Null")}, Root.Instance={(Root.Instance != null ? "Alive" : "Null")})."
                    + "\nWhy: 上一条测试未彻底释放 World 或 Init 节点，会导致本次启动发生单例/节点污染。"
                    + "\nFix: 确保上一条 PlayMode 测试在 TearDown 中完整执行 DisposeAndCleanAsync() 并释放 World.Instance。");
            }

            PlayerSaveBridge.SaveDirectoryOverride = this.SaveRootDirectory;
            SceneManager.LoadScene("Init", LoadSceneMode.Single);

            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                CurrentScenesComponent currentScenes = this.CurrentScenes;
                if (currentScenes != null && !currentScenes.IsDisposed && currentScenes.IsGameReady)
                {
                    yield break;
                }

                yield return null;
            }

            string currentSceneType = this.GameScene != null && !this.GameScene.IsDisposed
                ? this.GameScene.SceneType.ToString()
                : "None";
            string readySceneType = this.CurrentScenes != null && !this.CurrentScenes.IsDisposed
                ? this.CurrentScenes.ReadySceneType.ToString()
                : "None";
            string saveReady = this.SaveComponent != null && !this.SaveComponent.IsDisposed
                ? this.SaveComponent.IsReady.ToString()
                : "Missing";
            string errorSummary = this.errors.Count > 0
                ? string.Join("\n  - ", this.errors)
                : "(none)";

            Assert.Fail(
                $"GameRuntimeTestHost.BootToGameReady timed out after {timeoutSeconds:0.##}s. "
                + $"SceneType={currentSceneType}, ReadySceneType={readySceneType}, PlayerSaveComponent.IsReady={saveReady}, Errors({this.errors.Count}):\n  - {errorSummary}"
                + "\nWhy: 从 Init.unity 经 Entry -> C_Launch -> C_Main -> C_Game 的正式启动链路未在超时内抵达 GameReady。"
                + "\nFix: 检查 Init.StartAsync、YooAsset DefaultPackage、PlayerSessionBootstrap、AfterSceneChanged_Main 与 AfterSceneChanged_Game 的启动阻塞或异常日志。");
        }

        public IEnumerator AwaitTask(ETTask task, float timeoutSeconds = 10f, string operationName = "ETTask")
        {
            if (task == null)
            {
                Assert.Fail(
                    $"GameRuntimeTestHost.AwaitTask received null task ({operationName})."
                    + "\nWhy: 空 ETTask 无法等待完成。"
                    + "\nFix: 检查异步调用返回值是否为有效 ETTask。");
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!task.IsCompleted)
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    Assert.Fail(
                        $"GameRuntimeTestHost.AwaitTask timed out after {timeoutSeconds:0.##}s waiting for {operationName}."
                        + "\nWhy: 异步任务未在超时内完成，可能存在死锁、缺失资源或未唤醒的等待者。"
                        + "\nFix: 检查对应异步链路及运行时错误日志。");
                    yield break;
                }

                yield return null;
            }

            task.GetResult();
        }

        public IEnumerator AwaitTask<T>(ETTask<T> task, Action<T> onResult, float timeoutSeconds = 10f, string operationName = "ETTask<T>")
        {
            if (task == null)
            {
                Assert.Fail(
                    $"GameRuntimeTestHost.AwaitTask<T> received null task ({operationName})."
                    + "\nWhy: 空 ETTask<T> 无法等待完成。"
                    + "\nFix: 检查异步调用返回值是否为有效 ETTask<T>。");
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!task.IsCompleted)
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    Assert.Fail(
                        $"GameRuntimeTestHost.AwaitTask<T> timed out after {timeoutSeconds:0.##}s waiting for {operationName}."
                        + "\nWhy: 异步任务未在超时内完成，可能存在死锁、缺失资源或未唤醒的等待者。"
                        + "\nFix: 检查对应异步链路及运行时错误日志。");
                    yield break;
                }

                yield return null;
            }

            T result = task.GetResult();
            onResult?.Invoke(result);
        }

        public IEnumerator DisposeAndCleanAsync(bool assertNoRuntimeErrors = true)
        {
            if (this.disposed)
            {
                yield break;
            }

            this.disposed = true;
            List<string> cleanupErrors = new List<string>();

            yield return this.TeardownRuntimeAndCleanSaveDirAsync(cleanupErrors, detachLogHook: true);

            for (int i = 0; i < this.managedSnapshotDirectories.Count; i++)
            {
                string snapshotDir = this.managedSnapshotDirectories[i];
                try
                {
                    if (!string.IsNullOrWhiteSpace(snapshotDir) && Directory.Exists(snapshotDir))
                    {
                        Directory.Delete(snapshotDir, true);
                    }
                }
                catch (Exception e)
                {
                    cleanupErrors.Add($"Failed to delete managed save snapshot '{snapshotDir}': {e}");
                }
            }

            this.managedSnapshotDirectories.Clear();

            if (cleanupErrors.Count > 0)
            {
                Assert.Fail(
                    "GameRuntimeTestHost.DisposeAndCleanAsync failed:\n  - " + string.Join("\n  - ", cleanupErrors)
                    + "\nWhy: 测试清理不彻底会污染后续 PlayMode 用例并掩盖真实生命周期泄漏。"
                    + "\nFix: 检查 World.Instance.Dispose()、DontDestroyOnLoad 节点销毁及临时存档目录文件句柄释放。");
            }

            if (assertNoRuntimeErrors)
            {
                bool hasUncheckedErrors = (!this.runtimeErrorsAsserted && this.errors.Count > 0)
                    || (this.runtimeErrorsAsserted && this.errors.Count > this.assertedErrorCount);
                if (hasUncheckedErrors)
                {
                    Assert.Fail(
                        $"GameRuntimeTestHost.DisposeAndCleanAsync detected {this.errors.Count} runtime error(s) (Warnings: {this.warningCount}):\n  - "
                        + string.Join("\n  - ", this.errors)
                        + "\nWhy: 运行态或 teardown 阶段出现 Console Error/Exception/Assert，门禁要求包括清场在内全程 0 报错。"
                        + "\nFix: 检查上述报错堆栈（含 World.Dispose 与对象销毁回调）并修复根因；预期报错的反例测试请显式传 assertNoRuntimeErrors: false。");
                }
            }
        }

        private IEnumerator TeardownRuntimeAndCleanSaveDirAsync(List<string> cleanupErrors, bool detachLogHook)
        {
            try
            {
                try
                {
                    Init[] initObjects = UnityEngine.Object.FindObjectsByType<Init>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    for (int i = 0; i < initObjects.Length; i++)
                    {
                        if (initObjects[i] != null)
                        {
                            initObjects[i].enabled = false;
                        }
                    }

                    try
                    {
                        PlayerSaveBridge.Uninstall();
                    }
                    catch (Exception e)
                    {
                        cleanupErrors.Add("PlayerSaveBridge.Uninstall failed: " + e);
                    }

                    try
                    {
                        World.Instance.Dispose();
                    }
                    catch (Exception e)
                    {
                        cleanupErrors.Add("World.Instance.Dispose failed: " + e);
                    }

                    for (int i = 0; i < initObjects.Length; i++)
                    {
                        if (initObjects[i] != null)
                        {
                            UnityEngine.Object.Destroy(initObjects[i].gameObject);
                        }
                    }

                    DestroyNamedRoot("Global");
                    DestroyNamedRoot("Sound");
                    DestroyNamedRoot(YIUIMgrComponent.UIRootName);
                    DestroyPrefixedRoots("PrefabPool_");
                    DestroyIngameDebugConsole();
                    CleanupI2ResourceManager();
                }
                catch (Exception e)
                {
                    cleanupErrors.Add("Runtime object teardown failed: " + e);
                }

                // Keep Application.logMessageReceived attached through the destroy frame so OnDisable/OnDestroy NREs are captured.
                yield return null;
            }
            finally
            {
                PlayerSaveBridge.SaveDirectoryOverride = null;
                if (detachLogHook && this.logHookAttached)
                {
                    Application.logMessageReceived -= this.OnLogMessageReceived;
                    this.logHookAttached = false;
                }
            }

            try
            {
                if (!string.IsNullOrWhiteSpace(this.SaveRootDirectory) && Directory.Exists(this.SaveRootDirectory))
                {
                    Directory.Delete(this.SaveRootDirectory, true);
                }
            }
            catch (Exception e)
            {
                cleanupErrors.Add($"Failed to delete temporary save directory '{this.SaveRootDirectory}': {e}");
            }

            if (Init.Instance != null)
            {
                cleanupErrors.Add("Init.Instance is still non-null after DisposeAndCleanAsync.");
            }

            if (GameObject.Find("Global") != null)
            {
                cleanupErrors.Add("GameObject 'Global' still exists after DisposeAndCleanAsync.");
            }

            if (GameObject.Find("Sound") != null)
            {
                cleanupErrors.Add("GameObject 'Sound' still exists after DisposeAndCleanAsync.");
            }

            if (GameObject.Find(YIUIMgrComponent.UIRootName) != null)
            {
                cleanupErrors.Add($"GameObject '{YIUIMgrComponent.UIRootName}' still exists after DisposeAndCleanAsync.");
            }

            if (GameObject.Find("IngameDebugConsole") != null)
            {
                cleanupErrors.Add("GameObject 'IngameDebugConsole' still exists after DisposeAndCleanAsync.");
            }

            if (!string.IsNullOrWhiteSpace(this.SaveRootDirectory) && Directory.Exists(this.SaveRootDirectory))
            {
                cleanupErrors.Add($"Temporary save directory '{this.SaveRootDirectory}' still exists after cleanup.");
            }
        }

        private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Warning)
            {
                this.warningCount++;
                return;
            }

            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                this.errors.Add($"[{type}] {condition}");
            }
        }

        internal static GameObject EnsureEditorViewRoot()
        {
            if (GameObject.Find("Global/Scenes") != null)
            {
                return null;
            }

            GameObject global = new GameObject("Global");
            GameObject scenes = new GameObject("Scenes");
            scenes.transform.SetParent(global.transform, false);
            return global;
        }

        private static string CreateTempSaveDirectory()
        {
            string dir = Path.Combine(
                Path.GetTempPath(),
                "UnityTemplate_PlayMode_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void ClearDirectoryContents(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                return;
            }

            foreach (string file in Directory.GetFiles(directory))
            {
                File.Delete(file);
            }

            foreach (string subDir in Directory.GetDirectories(directory))
            {
                Directory.Delete(subDir, true);
            }
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destinationDir)
        {
            Directory.CreateDirectory(destinationDir);
            foreach (string filePath in Directory.GetFiles(sourceDir))
            {
                string destFilePath = Path.Combine(destinationDir, Path.GetFileName(filePath));
                File.Copy(filePath, destFilePath, overwrite: true);
            }

            foreach (string subDirPath in Directory.GetDirectories(sourceDir))
            {
                string destSubDir = Path.Combine(destinationDir, Path.GetFileName(subDirPath));
                CopyDirectoryRecursive(subDirPath, destSubDir);
            }
        }

        private static void TryDeleteDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return;
            }

            try
            {
                Directory.Delete(directory, true);
            }
            catch
            {
                // Best-effort cleanup of internal cold-restart backup directory.
            }
        }

        private static Button FindButtonInHierarchy(GameObject root, string buttonPathOrName)
        {
            Transform direct = root.transform.Find(buttonPathOrName);
            if (direct != null)
            {
                Button directButton = direct.GetComponent<Button>();
                if (directButton != null)
                {
                    return directButton;
                }
            }

            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null && string.Equals(buttons[i].name, buttonPathOrName, StringComparison.Ordinal))
                {
                    return buttons[i];
                }
            }

            return null;
        }

        private static void DestroyNamedRoot(string objectName)
        {
            GameObject go = GameObject.Find(objectName);
            if (go != null)
            {
                UnityEngine.Object.Destroy(go);
            }
        }

        private static void DestroyPrefixedRoots(string prefix)
        {
            Transform[] transforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform t = transforms[i];
                if (t != null && t.parent == null && t.name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    UnityEngine.Object.Destroy(t.gameObject);
                }
            }
        }

        private static void DestroyIngameDebugConsole()
        {
            DestroyNamedRoot("IngameDebugConsole");

            MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour != null && behaviour.GetType().FullName == "IngameDebugConsole.DebugLogManager")
                {
                    UnityEngine.Object.Destroy(behaviour.gameObject);
                }
            }
        }

        private static void CleanupI2ResourceManager()
        {
            SceneManager.sceneLoaded -= I2.Loc.ResourceManager.MyOnLevelWasLoaded;

            Type rmType = typeof(I2.Loc.ResourceManager);
            FieldInfo instanceField = rmType.GetField("mInstance", BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo cacheField = rmType.GetField("mResourcesCache", BindingFlags.Instance | BindingFlags.NonPublic);

            I2.Loc.ResourceManager currentInstance = instanceField != null
                ? instanceField.GetValue(null) as I2.Loc.ResourceManager
                : null;

            I2.Loc.ResourceManager[] allManagers = Resources.FindObjectsOfTypeAll<I2.Loc.ResourceManager>();
            for (int i = 0; i < allManagers.Length; i++)
            {
                I2.Loc.ResourceManager rm = allManagers[i];
                if (rm == null)
                {
                    continue;
                }

                if (rm != currentInstance && (rm.gameObject == null || rm.gameObject.name != "I2ResourceManager"))
                {
                    continue;
                }

                if (cacheField != null && cacheField.GetValue(rm) is IDictionary cache)
                {
                    cache.Clear();
                }

                rm.mBundleManagers?.Clear();
                rm.CancelInvoke();

                if (rm.gameObject != null)
                {
                    UnityEngine.Object.Destroy(rm.gameObject);
                }
            }

            if (instanceField != null)
            {
                instanceField.SetValue(null, null);
            }
        }
    }
}
