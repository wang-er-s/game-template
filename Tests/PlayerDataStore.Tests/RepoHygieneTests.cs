using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    public sealed class RepoHygieneTests
    {
        private static readonly Regex GuidRegex = new Regex(@"^\s*guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

        private static string Root
        {
            get
            {
                DirectoryInfo directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Tests/PlayerDataStore.Tests/PlayerDataStore.Tests.csproj")))
                {
                    directory = directory.Parent;
                }

                return directory?.FullName ?? throw new InvalidOperationException("Repository root not found");
            }
        }

        private static bool IsUnityIgnoredPath(string fullPath, string assetsRoot)
        {
            string relative = Path.GetRelativePath(assetsRoot, fullPath);
            string[] segments = relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < segments.Length; i++)
            {
                string seg = segments[i];
                if (seg.StartsWith(".", StringComparison.Ordinal) || seg.EndsWith("~", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        internal static List<string> FindOrphanedMetaFiles(string assetsRoot)
        {
            var orphans = new List<string>();
            foreach (string metaPath in Directory.EnumerateFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                if (IsUnityIgnoredPath(metaPath, assetsRoot))
                {
                    continue;
                }

                string targetPath = metaPath.Substring(0, metaPath.Length - ".meta".Length);
                if (!File.Exists(targetPath) && !Directory.Exists(targetPath))
                {
                    orphans.Add(metaPath);
                }
            }

            return orphans;
        }

        internal static List<string> FindDuplicateMetaGuids(string assetsRoot)
        {
            var guidToPaths = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string metaPath in Directory.EnumerateFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                if (IsUnityIgnoredPath(metaPath, assetsRoot))
                {
                    continue;
                }

                string content = File.ReadAllText(metaPath);
                Match match = GuidRegex.Match(content);
                if (!match.Success)
                {
                    continue;
                }

                string guid = match.Groups[1].Value;
                if (!guidToPaths.TryGetValue(guid, out List<string> list))
                {
                    list = new List<string>();
                    guidToPaths[guid] = list;
                }

                list.Add(metaPath);
            }

            return guidToPaths
                .Where(kv => kv.Value.Count > 1)
                .Select(kv => $"guid={kv.Key}: {string.Join(", ", kv.Value)}")
                .ToList();
        }

        internal static List<string> FindLooseScriptsInScriptsRoot(string scriptsRoot)
        {
            if (!Directory.Exists(scriptsRoot))
            {
                return new List<string>();
            }

            return Directory.EnumerateFiles(scriptsRoot, "*.cs", SearchOption.TopDirectoryOnly).ToList();
        }

        [Test]
        [Category("Asset")]
        public void UnityAssets_HasNoOrphanedMetaFiles()
        {
            string assetsRoot = Path.Combine(Root, "Unity", "Assets");
            List<string> orphans = FindOrphanedMetaFiles(assetsRoot);
            if (orphans.Count > 0)
            {
                string summary = string.Join(Environment.NewLine, orphans.Select(p => "  " + Path.GetRelativePath(Root, p)));
                Assert.Fail(
                    "Orphaned .meta files found under Unity/Assets/." + Environment.NewLine +
                    "Why: 删除或移动资产/目录后残留的孤立 .meta 会污染 Unity 资产数据库，触发导入警告并可能引起引用错乱。" + Environment.NewLine +
                    "Fix: 删除下列孤立 .meta 文件（今后删除或移动资产时同步删除/移动对应 .meta；参考 AGENTS.md）：" +
                    Environment.NewLine + summary);
            }
        }

        [Test]
        [Category("Asset")]
        public void UnityAssets_HasNoDuplicateMetaGuids()
        {
            string assetsRoot = Path.Combine(Root, "Unity", "Assets");
            List<string> duplicates = FindDuplicateMetaGuids(assetsRoot);
            if (duplicates.Count > 0)
            {
                Assert.Fail(
                    "Duplicate Unity .meta GUIDs found under Unity/Assets/." + Environment.NewLine +
                    "Why: 多个资产共用同一 GUID 会导致 Prefab、Scene 或脚本引用错绑甚至随机丢失。" + Environment.NewLine +
                    "Fix: 切勿复制粘贴或手写 .meta 文件；删除冲突的新 .meta 并让 Unity Editor 自动生成唯一 GUID（参考 AGENTS.md）：" +
                    Environment.NewLine + string.Join(Environment.NewLine, duplicates));
            }
        }

        [Test]
        [Category("Code")]
        public void UnityScriptsRoot_HasNoStrayLooseScripts()
        {
            string scriptsRoot = Path.Combine(Root, "Unity", "Assets", "Scripts");
            List<string> loose = FindLooseScriptsInScriptsRoot(scriptsRoot);
            if (loose.Count > 0)
            {
                string summary = string.Join(Environment.NewLine, loose.Select(p => "  " + Path.GetRelativePath(Root, p)));
                Assert.Fail(
                    "Loose .cs files found directly in Unity/Assets/Scripts/." + Environment.NewLine +
                    "Why: Unity/Assets/Scripts/ 根目录没有 .asmdef，散落脚本会落入默认 Assembly-CSharp，破坏程序集分层、热更新边界与离线测试覆盖。" + Environment.NewLine +
                    "Fix: 将脚本移入明确的 .asmdef 目录（Core/、Loader/、Game/、Editor/、ThirdParty/），或删除临时测试脚本及 .meta（参考 .trellis/spec/framework/core-contracts.md）：" +
                    Environment.NewLine + summary);
            }
        }

        [Test]
        [Category("Code")]
        public void Proof_OrphanedMetaFile_IsDetected()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "repo_hygiene_orphan_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string orphanMeta = Path.Combine(tempDir, "DeletedScript.cs.meta");
                File.WriteAllText(orphanMeta, "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\n");

                List<string> found = FindOrphanedMetaFiles(tempDir);
                Assert.That(found, Contains.Item(orphanMeta));
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Test]
        [Category("Code")]
        public void Proof_DuplicateMetaGuid_IsDetected()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "repo_hygiene_dup_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                File.WriteAllText(Path.Combine(tempDir, "A.cs"), "");
                File.WriteAllText(Path.Combine(tempDir, "A.cs.meta"), "fileFormatVersion: 2\nguid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\n");
                File.WriteAllText(Path.Combine(tempDir, "B.cs"), "");
                File.WriteAllText(Path.Combine(tempDir, "B.cs.meta"), "fileFormatVersion: 2\nguid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\n");

                List<string> found = FindDuplicateMetaGuids(tempDir);
                Assert.That(found.Count, Is.EqualTo(1));
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private static readonly Regex AllowCommentRegex = new Regex(
            @"correct-allow:\s*([a-zA-Z0-9_-]+)\s*\|\s*reason:\s*([^|]+?)\s*\|\s*expires:\s*(\d{4}-\d{2}-\d{2})\s*\|\s*approved:\s*(\S+)",
            RegexOptions.Compiled);

        private static readonly HashSet<string> ExcludedGameInfraDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Framework",
            "Bootstrap",
            "Configs",
            "Persistence",
            "YIUIGen",
        };

        private const string DirectPersistenceGuidance =
            "Why: 业务层绕过 PlayerDataStore 直接读写存档会破坏统一原子落盘、CRC/TLV 校验、版本迁移与损坏恢复。 " +
            "Fix: 改用 [SaveDocument] + PlayerDataStore 持久化数据（参考 .trellis/spec/framework/core-contracts.md）；" +
            "确需豁免请加 // correct-allow: direct-persistence | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string DirectResourcesLoadGuidance =
            "Why: Resources.Load* 会绕过 YooAsset 资源管线与热更分发，拖慢启动并增加常驻包体内存。 " +
            "Fix: 改用 ResourcesLoaderComponent（YooAsset）加载资源，如 scene.GetComponent<ResourcesLoaderComponent>().LoadAsset<T>(location)（参考 .trellis/spec/framework/core-contracts.md）；" +
            "确需豁免请加 // correct-allow: direct-resources-load | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string DirectAudioPlayGuidance =
            "Why: AudioSource.PlayClipAtPoint 会绕过音频通道、静音/音量设置与对象池回收。 " +
            "Fix: 改用 SoundComponent 播放音效（参考 .trellis/spec/framework/core-contracts.md）；" +
            "确需豁免请加 // correct-allow: direct-audio-play | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string RuntimeCanvasUiGuidance =
            "Why: 运行时动态 AddComponent<Canvas>() 手搓占位 UI 会绕过 YIUI 层级、生命周期、自适应与绑定管理。 " +
            "Fix: 通过 YIUI Prefab 与自动生成绑定构建界面（参考 .trellis/spec/ui/yiui-contracts.md）；" +
            "确需豁免请加 // correct-allow: runtime-canvas-ui | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string NoMonoBehaviourGuidance =
            "Why: 业务层新增 MonoBehaviour 会脱离 ET Entity 生命周期与池化管理，破坏逻辑分层与热更维护。 " +
            "Fix: 节点引用复用 PrefabRefCollector，UI 指针交互复用 UIPointerRelay，其余逻辑改为直接继承 ET.Entity 并实现 IAwake/IUpdate/IDestroy（可配合 [ComponentOf]；参考 .trellis/spec/framework/core-contracts.md 与 .trellis/spec/gameplay/architecture.md）；" +
            "确需临时豁免请加 // correct-allow: no-monobehaviour | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string FrameworkMonoBehaviourGuidance =
            "Why: Game/Framework/ 仅允许维护极少数通用 Unity 桥接 MonoBehaviour（Camera2DFitScreen.cs、PrefabRefCollector.cs、UIPointerRelay.cs），避免把业务组件绕道塞进 Framework/。 " +
            "Fix: 节点引用复用 PrefabRefCollector，UI 指针交互复用 UIPointerRelay，其余逻辑放 ET.Entity；确需临时豁免请加 // correct-allow: no-monobehaviour | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string DirectCameraMainGuidance =
            "Why: Camera.main 按 Tag 查找且在多相机场景下易取错相机，违背相机统一管理约定。 " +
            "Fix: 改用 CameraMgrComponent 获取目标相机（参考 .trellis/spec/framework/core-contracts.md）；" +
            "确需豁免请加 // correct-allow: direct-camera-main | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string DirectGameObjectFindGuidance =
            "Why: GameObject.Find / Find*Object*ByType 会全场景遍历且强耦合节点名或全局类型，场景重构易静默失效且开销高。 " +
            "Fix: 改为显式传参、使用 Unit/Component 引用或 Framework Helper（如 GameObjectHelper；参考 .trellis/spec/framework/core-contracts.md）；" +
            "确需豁免请加 // correct-allow: direct-gameobject-find | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string DirectDebugLogGuidance =
            "Why: Debug.Log / Debug.LogFormat 绕过 ET 日志级别与开关控制，真机包易输出噪音日志并产生 GC。 " +
            "Fix: 改用 ET Log（Log.Info / Log.Debug / Log.Warning / Log.Error，或按需保留 Debug.LogWarning / Debug.LogError；参考 .trellis/spec/framework/core-contracts.md）；" +
            "确需豁免请加 // correct-allow: direct-debug-log | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private static readonly string[] AllowedBusinessMonoBehaviourSuffixes =
        {
            "Gameplay/Unit/GoConnectedUnitId.cs",
            "Gameplay/Trigger/TriggerListener.cs",
        };

        private static readonly string[] AllowedFrameworkMonoBehaviourSuffixes =
        {
            "Framework/Camera/Camera2DFitScreen.cs",
            "Framework/Display/PrefabRefCollector.cs",
            "Framework/UI/UIPointerRelay.cs",
        };

        private static readonly string[] AllowedCameraMainSuffixes =
        {
            "Framework/Camera/CameraMgrComponent.cs",
        };

        private static readonly string[] AllowedGameObjectFindSuffixes =
        {
            "Gameplay/Unit/GameObjectHelper.cs",
            "Framework/Sound/SoundComponent.cs",
        };

        private static readonly HashSet<string> AllowedGameTopLevelDirs = new HashSet<string>(StringComparer.Ordinal)
        {
            "Bootstrap",
            "Configs",
            "Framework",
            "Gameplay",
            "Module",
            "Persistence",
            "Scene",
            "YIUIComponent",
            "YIUIGen",
        };

        private static readonly HashSet<string> AllowedResTopLevelDirs = new HashSet<string>(StringComparer.Ordinal)
        {
            "AotDlls",
            "Code",
            "Config",
            "Fonts",
            "I2Localization",
            "LoadAssets",
            "Prefab",
            "RedDot",
            "Scenes",
            "Shaders",
            "YIUI",
        };

        private static readonly HashSet<string> ForbiddenFileMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "WriteAllBytes", "ReadAllBytes", "WriteAllText", "ReadAllText",
            "WriteAllLines", "ReadAllLines", "AppendAllText", "AppendAllLines",
            "WriteAllBytesAsync", "ReadAllBytesAsync", "WriteAllTextAsync", "ReadAllTextAsync",
            "WriteAllLinesAsync", "ReadAllLinesAsync", "AppendAllTextAsync", "AppendAllLinesAsync",
            "Open", "OpenRead", "OpenWrite", "OpenText", "Create", "CreateText",
        };

        private static readonly HashSet<string> ForbiddenResourcesLoadMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "Load", "LoadAsync", "LoadAll",
        };

        private static readonly HashSet<string> ForbiddenSceneFindMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "FindObjectOfType", "FindObjectsOfType", "FindFirstObjectByType", "FindAnyObjectByType",
        };

        private static readonly HashSet<string> ForbiddenDebugLogMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "Log", "LogFormat",
        };

        internal static bool TryParseAllowComment(
            string filePath,
            int lineNumber,
            string line,
            DateTime todayUtc,
            List<string> hits,
            out string allowedRule,
            out int allowMarkerIdx)
        {
            allowedRule = null;
            allowMarkerIdx = line.IndexOf("correct-allow:", StringComparison.Ordinal);
            if (allowMarkerIdx < 0)
            {
                return false;
            }

            Match match = AllowCommentRegex.Match(line);
            if (!match.Success)
            {
                hits.Add(
                    $"{filePath}:{lineNumber} - Malformed exception comment. " +
                    "Why: 缺少必填字段或分隔符会导致豁免无法审计与自动过期。 " +
                    "Fix: 按规范格式补全：// correct-allow: <rule> | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
                return true;
            }

            string rule = match.Groups[1].Value;
            if (!DateTime.TryParseExact(match.Groups[3].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime expires))
            {
                hits.Add(
                    $"{filePath}:{lineNumber} - Invalid expiry date in correct-allow comment. " +
                    "Why: 非法日期会导致自动过期校验失效。 " +
                    "Fix: 将 expires 修正为合法 YYYY-MM-DD 日期，例如 // correct-allow: <rule> | reason: <why> | expires: 2026-12-31 | approved: <human>");
                return true;
            }

            if (expires.Date < todayUtc.Date)
            {
                hits.Add(
                    $"{filePath}:{lineNumber} - Expired correct-allow exception for '{rule}' (expired {expires:yyyy-MM-dd}). " +
                    "Why: 临时豁免已过期，继续保留会使架构违规永久化。 " +
                    $"Fix: 优先按规则修复代码并移除该注释；若确需延期，经人工审批后更新 expires 与 approved（// correct-allow: {rule} | reason: <why> | expires: YYYY-MM-DD | approved: <human>）。");
                return true;
            }

            allowedRule = rule;
            return true;
        }

        private static SyntaxNode ParseCSharpRoot(string filePath, string content)
        {
            SyntaxTree tree = CSharpSyntaxTree.ParseText(content, new CSharpParseOptions(LanguageVersion.CSharp9), filePath);
            return tree.GetRoot();
        }

        private static (Dictionary<int, HashSet<string>> AllowByLine, HashSet<int> StandaloneCommentLines) ParseAllowComments(
            string filePath,
            string content,
            SyntaxNode root,
            DateTime todayUtc,
            List<string> hits)
        {
            string[] lines = content.Replace("\r\n", "\n").Split('\n');
            var allowByLine = new Dictionary<int, HashSet<string>>();
            var standaloneCommentLines = new HashSet<int>();

            foreach (SyntaxTrivia trivia in root.DescendantTrivia())
            {
                if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && !trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
                {
                    continue;
                }

                string text = trivia.ToString();
                if (!text.Contains("correct-allow:", StringComparison.Ordinal))
                {
                    continue;
                }

                int lineNumber = trivia.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                TryParseAllowComment(filePath, lineNumber, text, todayUtc, hits, out string allowedRule, out _);
                if (allowedRule == null)
                {
                    continue;
                }

                if (!allowByLine.TryGetValue(lineNumber, out HashSet<string> rules))
                {
                    rules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    allowByLine[lineNumber] = rules;
                }

                rules.Add(allowedRule);
                if (lineNumber >= 1 && lineNumber <= lines.Length
                    && lines[lineNumber - 1].TrimStart().StartsWith("//", StringComparison.Ordinal))
                {
                    standaloneCommentLines.Add(lineNumber);
                }
            }

            return (allowByLine, standaloneCommentLines);
        }

        private static bool IsAllowedByLineRange(
            int startLine,
            int endLine,
            string ruleId,
            Dictionary<int, HashSet<string>> allowByLine,
            HashSet<int> standaloneCommentLines)
        {
            for (int line = startLine; line <= endLine; line++)
            {
                if (allowByLine.TryGetValue(line, out HashSet<string> rules) && rules.Contains(ruleId))
                {
                    return true;
                }
            }

            if (startLine > 1
                && standaloneCommentLines.Contains(startLine - 1)
                && allowByLine.TryGetValue(startLine - 1, out HashSet<string> prevRules)
                && prevRules.Contains(ruleId))
            {
                return true;
            }

            return false;
        }

        private static bool IsAllowedByNode(
            SyntaxNode node,
            string ruleId,
            Dictionary<int, HashSet<string>> allowByLine,
            HashSet<int> standaloneCommentLines)
        {
            FileLinePositionSpan span = node.GetLocation().GetLineSpan();
            return IsAllowedByLineRange(
                span.StartLinePosition.Line + 1,
                span.EndLinePosition.Line + 1,
                ruleId,
                allowByLine,
                standaloneCommentLines);
        }

        private static bool TryGetNameChain(SyntaxNode node, List<string> parts)
        {
            switch (node)
            {
                case IdentifierNameSyntax id:
                    parts.Add(id.Identifier.ValueText);
                    return true;
                case GenericNameSyntax gen:
                    parts.Add(gen.Identifier.ValueText);
                    return true;
                case AliasQualifiedNameSyntax alias:
                    parts.Add(alias.Name.Identifier.ValueText);
                    return true;
                case QualifiedNameSyntax qualified:
                    return TryGetNameChain(qualified.Left, parts) && TryGetNameChain(qualified.Right, parts);
                case MemberAccessExpressionSyntax memberAccess:
                    return TryGetNameChain(memberAccess.Expression, parts) && TryGetNameChain(memberAccess.Name, parts);
                default:
                    return false;
            }
        }

        private static bool ChainEquals(List<string> parts, params string[] expected)
        {
            if (parts.Count != expected.Length)
            {
                return false;
            }

            for (int i = 0; i < expected.Length; i++)
            {
                if (!string.Equals(parts[i], expected[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsTypeMatching(SyntaxNode typeNode, string shortName, params string[] fullNamespacePrefix)
        {
            var parts = new List<string>(4);
            if (!TryGetNameChain(typeNode, parts))
            {
                return false;
            }

            if (parts.Count == 1 && string.Equals(parts[0], shortName, StringComparison.Ordinal))
            {
                return true;
            }

            if (parts.Count != fullNamespacePrefix.Length + 1)
            {
                return false;
            }

            for (int i = 0; i < fullNamespacePrefix.Length; i++)
            {
                if (!string.Equals(parts[i], fullNamespacePrefix[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return string.Equals(parts[fullNamespacePrefix.Length], shortName, StringComparison.Ordinal);
        }

        private static bool IsWhitelistedBusinessPath(string filePath, string[] allowedSuffixes)
        {
            if (allowedSuffixes == null || allowedSuffixes.Length == 0 || string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            string normalized = filePath.Replace('\\', '/').TrimStart('/');
            foreach (string suffix in allowedSuffixes)
            {
                if (string.Equals(normalized, suffix, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(normalized, "Unity/Assets/Scripts/Game/" + suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static IEnumerable<(string RelPath, string FullPath)> EnumerateGameBusinessLayerFiles()
        {
            string gameRoot = Path.Combine(Root, "Unity", "Assets", "Scripts", "Game");
            if (!Directory.Exists(gameRoot))
            {
                yield break;
            }

            foreach (string file in Directory.EnumerateFiles(gameRoot, "*.cs", SearchOption.AllDirectories))
            {
                string relFromGame = Path.GetRelativePath(gameRoot, file);
                string[] segments = relFromGame.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length > 1 && ExcludedGameInfraDirs.Contains(segments[0]))
                {
                    continue;
                }

                if (segments.Any(seg => seg.StartsWith(".", StringComparison.Ordinal) || seg.EndsWith("~", StringComparison.Ordinal)))
                {
                    continue;
                }

                yield return (Path.GetRelativePath(Root, file), file);
            }
        }

        private static IEnumerable<(string RelPath, string FullPath)> EnumerateGameFrameworkFiles()
        {
            string frameworkRoot = Path.Combine(Root, "Unity", "Assets", "Scripts", "Game", "Framework");
            if (!Directory.Exists(frameworkRoot))
            {
                yield break;
            }

            foreach (string file in Directory.EnumerateFiles(frameworkRoot, "*.cs", SearchOption.AllDirectories))
            {
                string relFromFramework = Path.GetRelativePath(frameworkRoot, file);
                string[] segments = relFromFramework.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                if (segments.Any(seg => seg.StartsWith(".", StringComparison.Ordinal) || seg.EndsWith("~", StringComparison.Ordinal)))
                {
                    continue;
                }

                yield return (Path.GetRelativePath(Root, file), file);
            }
        }

        internal static List<string> FindForbiddenBusinessLayerCalls(string filePath, string content, DateTime todayUtc)
        {
            var hits = new List<string>();
            SyntaxNode root = ParseCSharpRoot(filePath, content);
            var (allowByLine, standaloneCommentLines) = ParseAllowComments(filePath, content, root, todayUtc, hits);
            var reported = new HashSet<(string RuleId, int Line)>();

            void Report(SyntaxNode reportNode, SyntaxNode allowScopeNode, string ruleId, string label, string guidance)
            {
                int line = reportNode.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                if (IsAllowedByNode(allowScopeNode, ruleId, allowByLine, standaloneCommentLines)
                    || !reported.Add((ruleId, line)))
                {
                    return;
                }

                hits.Add($"{filePath}:{line} [{ruleId}] - Forbidden business-layer call '{label}'. {guidance}");
            }

            var chain = new List<string>(4);
            foreach (SyntaxNode node in root.DescendantNodes())
            {
                switch (node)
                {
                    case UsingDirectiveSyntax usingDirective when usingDirective.StaticKeyword.IsKind(SyntaxKind.StaticKeyword):
                        if (IsTypeMatching(usingDirective.Name, "PlayerPrefs", "UnityEngine"))
                        {
                            Report(usingDirective, usingDirective, "direct-persistence", "PlayerPrefs", DirectPersistenceGuidance);
                        }
                        else if (IsTypeMatching(usingDirective.Name, "ES3"))
                        {
                            Report(usingDirective, usingDirective, "direct-persistence", "ES3", DirectPersistenceGuidance);
                        }
                        else if (IsTypeMatching(usingDirective.Name, "File", "System", "IO"))
                        {
                            Report(usingDirective, usingDirective, "direct-persistence", "System.IO.File", DirectPersistenceGuidance);
                        }

                        break;

                    case MemberAccessExpressionSyntax ma:
                    {
                        SyntaxNode scopeNode = ma.Parent is InvocationExpressionSyntax parentInv ? parentInv : ma;
                        string memberName = ma.Name.Identifier.ValueText;

                        if (string.Equals(memberName, "ToServerData", StringComparison.Ordinal))
                        {
                            Report(ma, scopeNode, "direct-persistence", "ToServerData", DirectPersistenceGuidance);
                            break;
                        }

                        chain.Clear();
                        if (!TryGetNameChain(ma.Expression, chain))
                        {
                            break;
                        }

                        if (ChainEquals(chain, "PlayerPrefs") || ChainEquals(chain, "UnityEngine", "PlayerPrefs"))
                        {
                            Report(ma, scopeNode, "direct-persistence", "PlayerPrefs", DirectPersistenceGuidance);
                        }
                        else if (ChainEquals(chain, "ES3"))
                        {
                            Report(ma, scopeNode, "direct-persistence", "ES3", DirectPersistenceGuidance);
                        }
                        else if (string.Equals(memberName, "GetGlobalPreferences", StringComparison.Ordinal)
                            && chain.Count > 0
                            && string.Equals(chain[chain.Count - 1], "Preferences", StringComparison.Ordinal))
                        {
                            Report(ma, scopeNode, "direct-persistence", "Preferences.GetGlobalPreferences", DirectPersistenceGuidance);
                        }
                        else if (ChainEquals(chain, "System", "IO") && string.Equals(memberName, "File", StringComparison.Ordinal))
                        {
                            SyntaxNode fileScope = ma.Parent is MemberAccessExpressionSyntax outerMa
                                ? (outerMa.Parent is InvocationExpressionSyntax outerInv ? outerInv : outerMa)
                                : scopeNode;
                            Report(ma, fileScope, "direct-persistence", "System.IO.File", DirectPersistenceGuidance);
                        }
                        else if (ChainEquals(chain, "File") && ForbiddenFileMethods.Contains(memberName))
                        {
                            Report(ma, scopeNode, "direct-persistence", "File.Read/Write", DirectPersistenceGuidance);
                        }
                        else if ((ChainEquals(chain, "Resources") || ChainEquals(chain, "UnityEngine", "Resources"))
                            && ForbiddenResourcesLoadMethods.Contains(memberName))
                        {
                            Report(ma, scopeNode, "direct-resources-load", "Resources.Load*", DirectResourcesLoadGuidance);
                        }
                        else if ((ChainEquals(chain, "AudioSource") || ChainEquals(chain, "UnityEngine", "AudioSource"))
                            && string.Equals(memberName, "PlayClipAtPoint", StringComparison.Ordinal))
                        {
                            Report(ma, scopeNode, "direct-audio-play", "AudioSource.PlayClipAtPoint", DirectAudioPlayGuidance);
                        }

                        break;
                    }

                    case ObjectCreationExpressionSyntax objCreate:
                        if (IsTypeMatching(objCreate.Type, "FileStream", "System", "IO"))
                        {
                            Report(objCreate, objCreate, "direct-persistence", "FileStream", DirectPersistenceGuidance);
                        }

                        break;

                    case VariableDeclarationSyntax varDecl:
                        if (IsTypeMatching(varDecl.Type, "FileStream", "System", "IO")
                            && !varDecl.DescendantNodes().OfType<ObjectCreationExpressionSyntax>()
                                .Any(c => IsTypeMatching(c.Type, "FileStream", "System", "IO")))
                        {
                            Report(varDecl, varDecl, "direct-persistence", "FileStream", DirectPersistenceGuidance);
                        }

                        break;

                    case QualifiedNameSyntax qualified when qualified.Parent is not QualifiedNameSyntax
                        && qualified.Parent is not ObjectCreationExpressionSyntax
                        && qualified.Parent is not VariableDeclarationSyntax:
                        if (IsTypeMatching(qualified, "FileStream", "System", "IO"))
                        {
                            Report(qualified, qualified, "direct-persistence", "System.IO.FileStream", DirectPersistenceGuidance);
                        }

                        break;

                    case MethodDeclarationSyntax methodDecl:
                        if (string.Equals(methodDecl.Identifier.ValueText, "ToServerData", StringComparison.Ordinal))
                        {
                            Report(methodDecl, methodDecl, "direct-persistence", "ToServerData", DirectPersistenceGuidance);
                        }

                        break;

                    case InvocationExpressionSyntax inv:
                    {
                        SimpleNameSyntax invokedName = inv.Expression switch
                        {
                            MemberAccessExpressionSyntax ma => ma.Name,
                            SimpleNameSyntax sn => sn,
                            _ => null,
                        };

                        if (invokedName == null)
                        {
                            break;
                        }

                        if (inv.Expression is SimpleNameSyntax && string.Equals(invokedName.Identifier.ValueText, "ToServerData", StringComparison.Ordinal))
                        {
                            Report(inv, inv, "direct-persistence", "ToServerData", DirectPersistenceGuidance);
                        }
                        else if (invokedName is GenericNameSyntax genericAdd
                            && string.Equals(genericAdd.Identifier.ValueText, "AddComponent", StringComparison.Ordinal)
                            && genericAdd.TypeArgumentList.Arguments.Count == 1
                            && IsTypeMatching(genericAdd.TypeArgumentList.Arguments[0], "Canvas", "UnityEngine"))
                        {
                            Report(inv, inv, "runtime-canvas-ui", "AddComponent<Canvas>()", RuntimeCanvasUiGuidance);
                        }
                        else if (invokedName is IdentifierNameSyntax idAdd
                            && string.Equals(idAdd.Identifier.ValueText, "AddComponent", StringComparison.Ordinal)
                            && inv.ArgumentList.Arguments.Count == 1
                            && inv.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax typeOfExpr
                            && IsTypeMatching(typeOfExpr.Type, "Canvas", "UnityEngine"))
                        {
                            Report(inv, inv, "runtime-canvas-ui", "AddComponent<Canvas>()", RuntimeCanvasUiGuidance);
                        }

                        break;
                    }
                }
            }

            return hits;
        }

        internal static List<string> FindForbiddenBusinessMonoBehaviours(string filePath, string content, DateTime todayUtc)
        {
            return FindForbiddenMonoBehaviours(filePath, content, todayUtc, AllowedBusinessMonoBehaviourSuffixes, "business layer", NoMonoBehaviourGuidance);
        }

        internal static List<string> FindForbiddenFrameworkMonoBehaviours(string filePath, string content, DateTime todayUtc)
        {
            return FindForbiddenMonoBehaviours(filePath, content, todayUtc, AllowedFrameworkMonoBehaviourSuffixes, "Game/Framework", FrameworkMonoBehaviourGuidance);
        }

        private static List<string> FindForbiddenMonoBehaviours(
            string filePath,
            string content,
            DateTime todayUtc,
            string[] allowedSuffixes,
            string scopeLabel,
            string guidance)
        {
            var hits = new List<string>();
            if (IsWhitelistedBusinessPath(filePath, allowedSuffixes))
            {
                return hits;
            }

            SyntaxNode root = ParseCSharpRoot(filePath, content);
            var (allowByLine, standaloneCommentLines) = ParseAllowComments(filePath, content, root, todayUtc, hits);

            foreach (ClassDeclarationSyntax cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (cls.BaseList == null)
                {
                    continue;
                }

                foreach (BaseTypeSyntax baseType in cls.BaseList.Types)
                {
                    if (!IsTypeMatching(baseType.Type, "MonoBehaviour", "UnityEngine"))
                    {
                        continue;
                    }

                    int startLine = cls.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int endLine = baseType.GetLocation().GetLineSpan().EndLinePosition.Line + 1;
                    if (IsAllowedByLineRange(startLine, endLine, "no-monobehaviour", allowByLine, standaloneCommentLines))
                    {
                        break;
                    }

                    int reportLine = cls.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    hits.Add($"{filePath}:{reportLine} [no-monobehaviour] - Forbidden MonoBehaviour subclass in {scopeLabel}. {guidance}");
                    break;
                }
            }

            return hits;
        }

        internal static List<string> FindForbiddenCameraFindOrDebugLogCalls(string filePath, string content, DateTime todayUtc)
        {
            var hits = new List<string>();
            SyntaxNode root = ParseCSharpRoot(filePath, content);
            var (allowByLine, standaloneCommentLines) = ParseAllowComments(filePath, content, root, todayUtc, hits);
            var reported = new HashSet<(string RuleId, int Line)>();
            bool allowCameraMain = IsWhitelistedBusinessPath(filePath, AllowedCameraMainSuffixes);
            bool allowGameObjectFind = IsWhitelistedBusinessPath(filePath, AllowedGameObjectFindSuffixes);

            void Report(SyntaxNode reportNode, SyntaxNode allowScopeNode, string ruleId, string label, string guidance)
            {
                int line = reportNode.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                if (IsAllowedByNode(allowScopeNode, ruleId, allowByLine, standaloneCommentLines)
                    || !reported.Add((ruleId, line)))
                {
                    return;
                }

                hits.Add($"{filePath}:{line} [{ruleId}] - Forbidden direct call '{label}'. {guidance}");
            }

            var chain = new List<string>(4);
            foreach (SyntaxNode node in root.DescendantNodes())
            {
                if (node is MemberAccessExpressionSyntax ma)
                {
                    if (!allowCameraMain && string.Equals(ma.Name.Identifier.ValueText, "main", StringComparison.Ordinal))
                    {
                        chain.Clear();
                        if (TryGetNameChain(ma.Expression, chain)
                            && (ChainEquals(chain, "Camera") || ChainEquals(chain, "UnityEngine", "Camera")))
                        {
                            Report(ma, ma, "direct-camera-main", "Camera.main", DirectCameraMainGuidance);
                        }
                    }

                    continue;
                }

                if (node is InvocationExpressionSyntax inv)
                {
                    if (inv.Expression is MemberAccessExpressionSyntax invMa)
                    {
                        string memberName = invMa.Name.Identifier.ValueText;
                        chain.Clear();
                        bool hasChain = TryGetNameChain(invMa.Expression, chain);

                        if (!allowGameObjectFind)
                        {
                            if (string.Equals(memberName, "Find", StringComparison.Ordinal)
                                && hasChain
                                && (ChainEquals(chain, "GameObject") || ChainEquals(chain, "UnityEngine", "GameObject")))
                            {
                                Report(inv, inv, "direct-gameobject-find", "GameObject.Find(", DirectGameObjectFindGuidance);
                                continue;
                            }

                            if (ForbiddenSceneFindMethods.Contains(memberName))
                            {
                                Report(inv, inv, "direct-gameobject-find", memberName + "(", DirectGameObjectFindGuidance);
                                continue;
                            }
                        }

                        if (ForbiddenDebugLogMethods.Contains(memberName)
                            && hasChain
                            && (ChainEquals(chain, "Debug") || ChainEquals(chain, "UnityEngine", "Debug")))
                        {
                            Report(inv, inv, "direct-debug-log", $"Debug.{memberName}(", DirectDebugLogGuidance);
                        }
                    }
                    else if (!allowGameObjectFind
                        && inv.Expression is SimpleNameSyntax simpleName
                        && ForbiddenSceneFindMethods.Contains(simpleName.Identifier.ValueText))
                    {
                        Report(inv, inv, "direct-gameobject-find", simpleName.Identifier.ValueText + "(", DirectGameObjectFindGuidance);
                    }
                }
            }

            return hits;
        }

        [Test]
        [Category("Code")]
        public void AllGameBusinessLayers_RespectPersistenceResourceAudioAndUiBoundaries()
        {
            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (var (relPath, fullPath) in EnumerateGameBusinessLayerFiles())
            {
                violations.AddRange(FindForbiddenBusinessLayerCalls(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Game business layer scripts under Unity/Assets/Scripts/Game/ (excluding Framework/Bootstrap/Configs/Persistence/YIUIGen) violated static boundary rules." + Environment.NewLine +
                    "Why: 业务层绕过 PlayerDataStore、ResourcesLoaderComponent（YooAsset）、SoundComponent 或 YIUI 边界会破坏存档、热更资源、音频与 UI 生命周期。" + Environment.NewLine +
                    "Fix: 按下方各条目的推荐 API 替换（参考 .trellis/spec/framework/core-contracts.md），或按 // correct-allow: <rule> | reason: <why> | expires: YYYY-MM-DD | approved: <human> 申请限时豁免：" +
                    Environment.NewLine + string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void AllGameBusinessLayers_DoNotAddNewMonoBehaviours()
        {
            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (var (relPath, fullPath) in EnumerateGameBusinessLayerFiles())
            {
                violations.AddRange(FindForbiddenBusinessMonoBehaviours(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Game business layer scripts under Unity/Assets/Scripts/Game/ (excluding Framework/Bootstrap/Configs/Persistence/YIUIGen) must not add new MonoBehaviour subclasses." + Environment.NewLine +
                    "Why: 业务层新增 MonoBehaviour 会脱离 ET Entity 生命周期与统一框架管理。" + Environment.NewLine +
                    "Fix: 节点引用复用 PrefabRefCollector，UI 指针交互复用 UIPointerRelay，其余逻辑改为直接继承 ET.Entity 并实现 IAwake/IUpdate/IDestroy（参考 .trellis/spec/framework/core-contracts.md 与 .trellis/spec/gameplay/architecture.md）；确需豁免请加 // correct-allow: no-monobehaviour | reason: <why> | expires: YYYY-MM-DD | approved: <human>：" +
                    Environment.NewLine + string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void GameFramework_OnlyAllowsWhitelistedMonoBehaviours()
        {
            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (var (relPath, fullPath) in EnumerateGameFrameworkFiles())
            {
                violations.AddRange(FindForbiddenFrameworkMonoBehaviours(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Scripts under Unity/Assets/Scripts/Game/Framework/ must not add unlisted MonoBehaviour subclasses." + Environment.NewLine +
                    "Why: Game/Framework/ 仅允许保留 Camera2DFitScreen.cs、PrefabRefCollector.cs、UIPointerRelay.cs 三个通用 Unity 桥接组件，防止业务 MonoBehaviour 借道 Framework/ 绕过门禁。" + Environment.NewLine +
                    "Fix: 节点引用复用 PrefabRefCollector，UI 指针交互复用 UIPointerRelay，其余逻辑放 ET.Entity：" +
                    Environment.NewLine + string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void AllGameBusinessLayers_DoNotCallCameraMainGameObjectFindOrDebugLog()
        {
            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (var (relPath, fullPath) in EnumerateGameBusinessLayerFiles().Concat(EnumerateGameFrameworkFiles()))
            {
                violations.AddRange(FindForbiddenCameraFindOrDebugLogCalls(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Game scripts under Unity/Assets/Scripts/Game/ (business layers + Framework/) must not call Camera.main, GameObject.Find(), or Debug.Log()." + Environment.NewLine +
                    "Why: 这些直接调用会绕过相机管理、引入脆弱的全场景查找或在真机泄露未分级日志。" + Environment.NewLine +
                    "Fix: 分别改用 CameraMgrComponent、显式引用/Framework Helper、ET Log（Log.Info/Debug/Warning/Error；参考 .trellis/spec/framework/core-contracts.md）：" +
                    Environment.NewLine + string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        internal static List<string> FindUnexpectedTopLevelDirectories(
            IEnumerable<string> actualDirectoryNames,
            ISet<string> allowedDirectoryNames,
            string rootRelativePath,
            string why,
            string fix)
        {
            var violations = new List<string>();
            foreach (string name in actualDirectoryNames.OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(name) || name.StartsWith(".", StringComparison.Ordinal) || name.EndsWith("~", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!allowedDirectoryNames.Contains(name))
                {
                    violations.Add($"{rootRelativePath}/{name} - Unexpected top-level directory '{name}'. Why: {why} Fix: {fix}");
                }
            }

            return violations;
        }

        [Test]
        [Category("Code")]
        public void GameScripts_TopLevelDirectoriesMatchWhitelist()
        {
            string gameRoot = Path.Combine(Root, "Unity", "Assets", "Scripts", "Game");
            Assert.That(Directory.Exists(gameRoot), Is.True, "Expected Unity/Assets/Scripts/Game directory to exist.");
            string[] actualDirs = Directory.GetDirectories(gameRoot).Select(Path.GetFileName).ToArray();
            List<string> violations = FindUnexpectedTopLevelDirectories(
                actualDirs,
                AllowedGameTopLevelDirs,
                "Unity/Assets/Scripts/Game",
                "Unity/Assets/Scripts/Game/ 顶层目录按架构白名单锁定（9 个目录：Bootstrap、Configs、Framework、Gameplay、Module、Persistence、Scene、YIUIComponent、YIUIGen），私自新增顶层目录会绕过目录边界门禁与归属约定。",
                "将脚本归位到既有 9 个目录（参考 .trellis/spec/gameplay/casual-game-layout.md 与 .trellis/spec/framework/core-contracts.md），切勿在 Game/ 下新建未登记顶层目录。");
            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [Test]
        [Category("Asset")]
        public void ResAssets_TopLevelDirectoriesMatchWhitelist()
        {
            string resRoot = Path.Combine(Root, "Unity", "Assets", "Res");
            Assert.That(Directory.Exists(resRoot), Is.True, "Expected Unity/Assets/Res directory to exist.");
            string[] actualDirs = Directory.GetDirectories(resRoot).Select(Path.GetFileName).ToArray();
            List<string> violations = FindUnexpectedTopLevelDirectories(
                actualDirs,
                AllowedResTopLevelDirs,
                "Unity/Assets/Res",
                "Unity/Assets/Res/ 顶层目录按 YooAsset 收集器与资产布局白名单锁定（11 个目录：AotDlls、Code、Config、Fonts、I2Localization、LoadAssets、Prefab、RedDot、Scenes、Shaders、YIUI），随意新增顶层目录易导致资源漏收集或寻址混乱。",
                "将资源归位到既有 11 个目录（参考 .trellis/spec/gameplay/casual-game-layout.md），不要在 Res/ 下新增未登记顶层目录。");
            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static bool IsPathIgnoredByGit(string repoRoot, string targetFullPath)
        {
            string relPath = Path.GetRelativePath(repoRoot, targetFullPath).Replace('\\', '/');
            var startInfo = new ProcessStartInfo
            {
                FileName = "git",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add("check-ignore");
            startInfo.ArgumentList.Add("--no-index");
            startInfo.ArgumentList.Add("-q");
            startInfo.ArgumentList.Add("--");
            startInfo.ArgumentList.Add(relPath);

            using Process process = Process.Start(startInfo);
            if (process == null)
            {
                throw new InvalidOperationException("Failed to start git process for .gitignore check.");
            }

            process.WaitForExit(10000);
            if (process.ExitCode == 0)
            {
                return true;
            }
            if (process.ExitCode == 1)
            {
                return false;
            }

            string stderr = process.StandardError.ReadToEnd();
            throw new InvalidOperationException($"git check-ignore exited with code {process.ExitCode} for '{relPath}': {stderr}");
        }

        internal static List<string> ValidateTestCsprojProjectReferences(
            string repoRoot,
            string csprojFullPath,
            Func<string, bool> isGitIgnored = null)
        {
            var violations = new List<string>();
            string csprojRel = Path.GetRelativePath(repoRoot, csprojFullPath).Replace('\\', '/');
            string csprojDir = Path.GetDirectoryName(csprojFullPath);
            XDocument doc = XDocument.Load(csprojFullPath);

            foreach (XElement projRef in doc.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
            {
                string include = projRef.Attribute("Include")?.Value?.Trim();
                if (string.IsNullOrEmpty(include))
                {
                    violations.Add(
                        $"{csprojRel} - Empty <ProjectReference Include=\"\" /> entry. " +
                        "Why: 空的项目引用会导致离线测试工程无法解析依赖。 " +
                        "Fix: 删除无效的 <ProjectReference> 或填写正确的相对 .csproj 路径。");
                    continue;
                }

                string targetFullPath = Path.GetFullPath(Path.Combine(csprojDir, include.Replace('\\', Path.DirectorySeparatorChar)));
                string targetRel = Path.GetRelativePath(repoRoot, targetFullPath).Replace('\\', '/');

                if (!File.Exists(targetFullPath))
                {
                    violations.Add(
                        $"{csprojRel} -> {include} (resolved: {targetRel}) - Referenced project file does not exist. " +
                        "Why: 离线测试工程引用了不存在的 .csproj，会导致 CI 或全新克隆仓库编译失败。 " +
                        "Fix: 修正 <ProjectReference Include=\"...\"> 路径或补齐目标 .csproj 文件。");
                    continue;
                }

                bool ignored = isGitIgnored != null
                    ? isGitIgnored(targetFullPath)
                    : IsPathIgnoredByGit(repoRoot, targetFullPath);
                if (ignored)
                {
                    violations.Add(
                        $"{csprojRel} -> {targetRel} - Referenced project file is ignored by .gitignore. " +
                        "Why: 仓库根 .gitignore 默认忽略 *.csproj，被忽略的 <ProjectReference> 目标不会被提交到 Git，其他机器拉取代码后离线测试将直接构建失败。 " +
                        $"Fix: 在根目录 .gitignore 中追加白名单规则 '!{targetRel}' 并提交该 .csproj 文件。");
                }
            }

            return violations;
        }

        [Test]
        [Category("Code")]
        public void TestsCsproj_ProjectReferencesExistAndAreNotGitIgnored()
        {
            string testsRoot = Path.Combine(Root, "Tests");
            Assert.That(Directory.Exists(testsRoot), Is.True, "Expected Tests/ directory to exist.");

            var violations = new List<string>();
            foreach (string csproj in Directory.EnumerateFiles(testsRoot, "*.csproj", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(testsRoot, csproj).Replace('\\', '/');
                if (rel.Split('/').Any(seg => string.Equals(seg, "bin", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(seg, "obj", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                violations.AddRange(ValidateTestCsprojProjectReferences(Root, csproj));
            }

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static readonly (string Pattern, string Reason)[] StaleInstructionPatterns =
        {
            (@"\.cursor[/\\]rules[/\\]", "points to nonexistent .cursor/rules/"),
            (@"Docs[/\\]Battle_", "points to deleted Battle docs"),
            (@"Model_View_Separation\.md", "points to retired Model_View_Separation.md"),
            (@"Assets[/\\]Scripts[/\\](Model|View)[/\\]", "points to retired Model/View directories (merged into Unity/Assets/Scripts/Game/)"),
            (@"Preferences\.GetGlobalPreferences", "recommends banned Preferences persistence API (use PlayerDataStore + [SaveDocument])"),
            (@"\bIServerCacheData\b", "references deleted IServerCacheData interface"),
        };

        internal static List<string> FindStaleInstructionRefs(string filePath, string content)
        {
            var hits = new List<string>();
            string[] lines = content.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                // Skip rows in the enforcement table that explicitly document the banned pattern itself
                if (lines[i].Contains("AgentInstructionFiles_HaveNoBrokenPathsOrRetiredArchitectureRefs", StringComparison.Ordinal)
                    || lines[i].Contains("AllGameBusinessLayers_RespectPersistenceResourceAudioAndUiBoundaries", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var (pattern, reason) in StaleInstructionPatterns)
                {
                    if (Regex.IsMatch(lines[i], pattern))
                    {
                        hits.Add(
                            $"{filePath}:{i + 1} - Stale agent instruction reference ({reason}). " +
                            "Why: 指令文档引用已删除路径或废弃模式会误导贡献者与 AI 写出违规代码。 " +
                            "Fix: 删除或替换为当前有效路径与架构约定（参考 AGENTS.md 与 .trellis/spec/framework/core-contracts.md）。");
                    }
                }
            }

            return hits;
        }

        [Test]
        [Category("Code")]
        public void AgentInstructionFiles_HaveNoBrokenPathsOrRetiredArchitectureRefs()
        {
            string[] removedStaleDocs =
            {
                "Unity/Docs/Battle_Architecture.md",
                "Unity/Docs/Battle_Flowcharts.md",
                "Unity/Docs/Battle_ForgeAbilities.md",
                "Unity/Docs/Battle_ForgeRuntime.md",
                "Unity/Docs/Battle_ForgeSceneValidation.md",
                "Unity/Docs/Battle_Quick_Reference.md",
                "Unity/Docs/Battle_README.md",
                "Unity/Docs/Model_View_Separation.md",
                ".agents/rules/bacis.mdc",
                ".agents/rules/module.mdc",
                ".agents/rules/ui.mdc",
            };

            foreach (string relPath in removedStaleDocs)
            {
                Assert.That(File.Exists(Path.Combine(Root, relPath)), Is.False,
                    $"Stale misleading doc/rule must stay deleted: {relPath}. " +
                    "Why: 已废弃的旧文档/规则文件包含失效路径与退场架构，会误导开发与 AI。 " +
                    "Fix: 删除该文件，并将现行规范维护在 AGENTS.md 或 .trellis/spec/。");
            }

            var filesToCheck = new List<string> { Path.Combine(Root, "AGENTS.md") };
            string rulesDir = Path.Combine(Root, ".agents", "rules");
            if (Directory.Exists(rulesDir))
            {
                filesToCheck.AddRange(Directory.EnumerateFiles(rulesDir, "*.md*", SearchOption.AllDirectories));
            }

            string specDir = Path.Combine(Root, ".trellis", "spec");
            if (Directory.Exists(specDir))
            {
                filesToCheck.AddRange(Directory.EnumerateFiles(specDir, "*.md", SearchOption.AllDirectories));
            }

            var violations = new List<string>();
            foreach (string file in filesToCheck.Where(File.Exists))
            {
                string rel = Path.GetRelativePath(Root, file);
                violations.AddRange(FindStaleInstructionRefs(rel, File.ReadAllText(file)));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Agent instruction files contain stale/broken references." + Environment.NewLine +
                    "Why: 指令文件中的失效路径或废弃 API 会误导后续开发与 AI 生成错误代码。" + Environment.NewLine +
                    "Fix: 更新或删除下列过期引用，使其与 AGENTS.md 及 .trellis/spec/ 保持一致：" +
                    Environment.NewLine + string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void Proof_StaleAgentRuleDoc_IsDetected()
        {
            const string staleRule = @"
如果涉及到Module的功能开发，参考 .cursor\rules\module.mdc
请使用 Preferences.GetGlobalPreferences().SetObject(""k"", data) 保存
UI 脚本放在 Assets/Scripts/View/YIUIComponent/
";
            List<string> hits = FindStaleInstructionRefs(".agents/rules/bacis.mdc", staleRule);
            Assert.That(hits.Count, Is.EqualTo(3), "Expected all 3 stale rule patterns from old bacis/module/ui.mdc to be detected.");
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True, "Expected stale instruction violations to include Why: and Fix: guidance.");
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_DirectPersistenceCall_IsDetected()
        {
            const string badGameplay = @"
namespace ET
{
    public class BadGameplay
    {
        public void Save()
        {
            PlayerPrefs.SetInt(""hp"", 10);
            ES3.Save(""hp"", 10);
            Preferences.GetGlobalPreferences().SetObject(""k"", this);
            System.IO.File.WriteAllText(""a.txt"", ""x"");
            File.ReadAllText(""a.txt"");
            using var fs1 = new FileStream(""b.bin"", FileMode.Create);
            System.IO.FileStream fs2 = new System.IO.FileStream(""c.bin"", FileMode.Open);
            /* PlayerPrefs.SetInt(""ignored_in_block_comment"", 1); */
            string literal = ""new FileStream(\""ignored\"", FileMode.Create)"";
        }
    }
}";
            List<string> hits = FindForbiddenBusinessLayerCalls("Gameplay/BadGameplay.cs", badGameplay, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(7), "Expected all direct persistence calls (including FileStream) to be caught without block-comment/string false positives.");
            Assert.That(hits.All(h => h.Contains("direct-persistence") && h.Contains("Why:") && h.Contains("Fix:")), Is.True, "Expected business-layer persistence violations to include Why: and Fix: guidance.");

            const string badModule = @"
namespace ET
{
    public class BadModule
    {
        public void Save() => Preferences
            .GetGlobalPreferences()
            .SetObject(""k"", this);
    }
}";
            List<string> moduleHits = FindForbiddenBusinessLayerCalls("Module/BadModule.cs", badModule, new DateTime(2026, 6, 1));
            Assert.That(moduleHits.Count, Is.EqualTo(1), "Expected direct Preferences.GetGlobalPreferences call in Module/ (even split across lines) to fail.");
            Assert.That(moduleHits[0], Does.Contain("direct-persistence").And.Contain("Why:").And.Contain("Fix:"));
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_DirectResourcesLoad_IsDetected()
        {
            const string badScene = @"
namespace ET
{
    public class BadScene
    {
        public void Load()
        {
            Resources.Load<GameObject>(""Hero"");
            Resources
                .LoadAsync<AudioClip>(""Bgm"");
            Resources.LoadAll<Sprite>(""Icons"");
            /* Resources.Load<GameObject>(""Commented""); */
            string note = ""Resources.Load<GameObject>(\""Literal\"")"" ;
        }
    }
}";
            List<string> hits = FindForbiddenBusinessLayerCalls("Scene/BadScene.cs", badScene, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(3), "Expected Resources.Load/LoadAsync (including multiline)/LoadAll calls to be caught without comment/string false positives.");
            Assert.That(hits.All(h => h.Contains("LoadAsset<T>(location)") && !h.Contains("LoadAssetAsync<T>(location)")), Is.True, "Expected Fix hint to reference real LoadAsset<T>(location) API.");
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_DirectAudioPlayClipAtPoint_IsDetected()
        {
            const string badAudio = @"
namespace ET
{
    public class BadAudio
    {
        public void Play(AudioClip clip, Vector3 pos)
        {
            AudioSource.PlayClipAtPoint(clip, pos);
        }
    }
}";
            List<string> hits = FindForbiddenBusinessLayerCalls("Gameplay/BadAudio.cs", badAudio, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0], Does.Contain("direct-audio-play"));
            Assert.That(hits[0], Does.Contain("Why:"));
            Assert.That(hits[0], Does.Contain("Fix:"));
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_RuntimeAddComponentCanvas_IsDetected()
        {
            const string badUi = @"
namespace ET
{
    public class BadPlaceholderUI
    {
        public void Build(GameObject go)
        {
            go.AddComponent<Canvas>();
            go.AddComponent(typeof(UnityEngine.Canvas));
            go.AddComponent<CanvasGroup>();
        }
    }
}";
            List<string> hits = FindForbiddenBusinessLayerCalls("YIUIComponent/BadPlaceholderUI.cs", badUi, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(2), "Expected AddComponent<Canvas>() and typeof(Canvas) to fail without flagging CanvasGroup.");
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_AllowComment_RespectsExpiryAndRule()
        {
            const string allowedSource = @"
namespace ET
{
    public class TempBridge
    {
        public void Load()
        {
            Resources.Load<GameObject>(""Temp""); // correct-allow: direct-resources-load | reason: temp migration | expires: 2026-12-31 | approved: alice
            // correct-allow: direct-resources-load | reason: multiline temp migration | expires: 2026-12-31 | approved: alice
            Resources
                .Load<GameObject>(""Temp2"");
        }
    }
}";
            List<string> validHits = FindForbiddenBusinessLayerCalls("Scene/TempBridge.cs", allowedSource, new DateTime(2026, 6, 1));
            Assert.That(validHits, Is.Empty, "Expected valid unexpired same-line and previous-line correct-allow comments to exempt matching rule.");

            List<string> expiredHits = FindForbiddenBusinessLayerCalls("Scene/TempBridge.cs", allowedSource, new DateTime(2027, 1, 1));
            Assert.That(expiredHits.Any(h => h.Contains("Expired correct-allow")), Is.True, "Expected expired correct-allow comment to fail.");
            Assert.That(expiredHits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True, "Expected expired correct-allow error to include Why: and Fix: guidance.");
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_NewMonoBehaviour_IsDetected()
        {
            const string badMono = @"
using UnityEngine;
namespace ET
{
    public class BadMono : MonoBehaviour {}
    public sealed class BadMonoFull
        : UnityEngine.MonoBehaviour {}
    /* public class CommentedMono : MonoBehaviour {} */
    public class AllowedMono : MonoBehaviour {} // correct-allow: no-monobehaviour | reason: temp unity bridge | expires: 2026-12-31 | approved: alice
}";
            List<string> hits = FindForbiddenBusinessMonoBehaviours("Gameplay/BadMono.cs", badMono, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(2), "Expected both non-exempted MonoBehaviour subclasses (including multiline base list) to fail without comment false positives.");
            Assert.That(hits.All(h => h.Contains("no-monobehaviour")), Is.True);
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:") && h.Contains("ET.Entity") && !h.Contains("Awake/Destroy System")), Is.True, "Expected MonoBehaviour violation to guide direct ET.Entity + IAwake/IUpdate/IDestroy.");

            List<string> expiredHits = FindForbiddenBusinessMonoBehaviours("Gameplay/BadMono.cs", badMono, new DateTime(2027, 1, 1));
            Assert.That(expiredHits.Any(h => h.Contains("Expired correct-allow")), Is.True);

            Assert.That(FindForbiddenBusinessMonoBehaviours("Gameplay/Unit/GoConnectedUnitId.cs", badMono, new DateTime(2026, 6, 1)), Is.Empty);
            Assert.That(FindForbiddenBusinessMonoBehaviours("Gameplay/Trigger/TriggerListener.cs", badMono, new DateTime(2026, 6, 1)), Is.Empty);
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_CameraMain_IsDetected()
        {
            const string badCamera = @"
namespace ET
{
    public class BadCamera
    {
        public void Read()
        {
            var c1 = Camera.main;
            var c2 = UnityEngine.Camera
                .main.transform;
            var c3 = Camera.main; // correct-allow: direct-camera-main | reason: temp bridge | expires: 2026-12-31 | approved: alice
            /* var c4 = Camera.main; */
            string s = ""Camera.main"";
        }
    }
}";
            List<string> hits = FindForbiddenCameraFindOrDebugLogCalls("Gameplay/BadCamera.cs", badCamera, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(2), "Expected direct Camera.main calls (including multiline/chained) to be caught without comment/string false positives.");
            Assert.That(hits.All(h => h.Contains("direct-camera-main")), Is.True);
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True, "Expected Camera.main violation to include Why: and Fix: guidance.");
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_GameObjectFind_IsDetected()
        {
            const string badFinder = @"
namespace ET
{
    public class BadFinder
    {
        public void Find()
        {
            var a = GameObject.Find(""Root"");
            var b = UnityEngine.GameObject.Find(""Global"");
            var c = Object.FindObjectOfType<Camera>();
            var d = UnityEngine.Object.FindObjectsOfType<Transform>();
            var e = Object.FindFirstObjectByType<Camera>();
            var f = FindAnyObjectByType<Camera>();
            var g = GameObject.Find(""Temp""); // correct-allow: direct-gameobject-find | reason: temp lookup | expires: 2026-12-31 | approved: alice
            /* var h = GameObject.Find(""Commented""); */
            string s = ""FindFirstObjectByType<Camera>()"";
        }
    }
}";
            List<string> hits = FindForbiddenCameraFindOrDebugLogCalls("Scene/BadFinder.cs", badFinder, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(6), "Expected GameObject.Find and Find*Object*ByType calls to be caught without comment/string false positives.");
            Assert.That(hits.All(h => h.Contains("direct-gameobject-find")), Is.True);

            const string helperWithOtherViolation = @"
namespace ET
{
    public static class GameObjectHelper
    {
        public static void Run()
        {
            var go = GameObject.Find(""HangPoint"");
            var cam = Object.FindFirstObjectByType<Camera>();
            Debug.Log(go);
        }
    }
}";
            List<string> helperHits = FindForbiddenCameraFindOrDebugLogCalls("Gameplay/Unit/GameObjectHelper.cs", helperWithOtherViolation, new DateTime(2026, 6, 1));
            Assert.That(helperHits.Count, Is.EqualTo(1), "Expected GameObjectHelper whitelist to exempt only direct-gameobject-find, not Debug.Log.");
            Assert.That(helperHits[0], Does.Contain("direct-debug-log"));
        }

        [Test]
        [Category("Code")]
        public void Proof_GameBusinessLayer_DebugLog_IsDetected_AndAllowsErrorAndWarning()
        {
            const string badLogging = @"
namespace ET
{
    public class BadLogging
    {
        public void LogAll()
        {
            Debug.Log(""noise"");
            UnityEngine.Debug
                .Log(""more noise"");
            Debug.LogFormat(""fmt {0}"", 1);
            Debug.LogError(""error is allowed"");
            Debug.LogWarning(""warning is allowed"");
            Debug.LogErrorFormat(""error fmt {0}"", 1);
            Debug.LogWarningFormat(""warning fmt {0}"", 1);
            /* Debug.Log(""commented""); */
            string literal = ""Debug.LogFormat(\""ignored\"")"" ;
            Debug.Log(""exempted""); // correct-allow: direct-debug-log | reason: temp diag | expires: 2026-12-31 | approved: alice
        }
    }
}";
            List<string> hits = FindForbiddenCameraFindOrDebugLogCalls("YIUIComponent/BadLogging.cs", badLogging, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(3), "Expected Debug.Log (including multiline) and Debug.LogFormat to fail while LogError/LogWarning/comments/strings remain allowed.");
            Assert.That(hits.All(h => h.Contains("direct-debug-log")), Is.True);
        }

        [Test]
        [Category("Code")]
        public void Proof_LooseScriptInScriptsRoot_IsDetected()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "repo_hygiene_loose_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string looseFile = Path.Combine(tempDir, "Test22.cs");
                File.WriteAllText(looseFile, "public class Test22 {}");

                List<string> found = FindLooseScriptsInScriptsRoot(tempDir);
                Assert.That(found, Contains.Item(looseFile));
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private const string NoPersonalAbsPathGuidance =
            "Why: 源码中硬编码个人绝对路径（如 C:\\Users\\...、/Users/...、/Volumes/...）会导致换机/CI 失效并泄露本机环境信息。 " +
            "Fix: 改为基于 Application.dataPath、Path.GetTempPath() 或环境变量的相对路径推算；" +
            "确需豁免请加 // correct-allow: no-personal-abs-path | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string NoUnlistedInitializeOnLoadGuidance =
            "Why: 未登记的 [InitializeOnLoad] / [InitializeOnLoadMethod] 会在每次域名重载时静默执行，拖慢编译并引入隐式全局副作用。 " +
            "Fix: 改为显式菜单项、按钮或按需调用的工具入口；若确为必需基础设施请审批后加入白名单，" +
            "或临时加 // correct-allow: no-unlisted-initialize-on-load | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private const string IntegrationNoDirectResIoGuidance =
            "Why: PlayMode 集成测试绕过 YooAsset/框架链路直接用 AssetDatabase 或磁盘 I/O 读取运行时资源目录（Assets/Res/、Res/Config 等），会让集成测试脱离真机资源加载链路，掩盖打包/寻址/异步加载缺陷。 " +
            "Fix: 改为经 GameRuntimeTestHost 与 ResourcesLoaderComponent（YooAsset）走真实运行时资源加载；" +
            "确需临时豁免请加 // correct-allow: integration-no-direct-res-io | reason: <why> | expires: YYYY-MM-DD | approved: <human>";

        private static readonly HashSet<string> IntegrationDirectReadFileMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "ReadAllText",
            "ReadAllBytes",
            "ReadAllLines",
            "ReadLines",
            "OpenRead",
            "Open",
            "OpenText",
            "ReadAllTextAsync",
            "ReadAllBytesAsync",
            "ReadAllLinesAsync",
        };

        private static readonly HashSet<string> IntegrationDirectAssetDatabaseMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "LoadAssetAtPath",
            "LoadAllAssetsAtPath",
            "LoadAllAssetRepresentationsAtPath",
            "LoadMainAssetAtPath",
        };

        private static readonly Regex PersonalAbsPathRegex = new Regex(
            @"(?:[A-Za-z]:[\\/]+Users[\\/]|/Users/|/Volumes/)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex HttpUrlSpanRegex = new Regex(
            @"https?://\S+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly string[] AllowedInitializeOnLoadFiles =
        {
            "Unity/Assets/Scripts/Editor/GameConfig/Helper/ISOSelected.cs",
        };

        private static readonly HashSet<string> InitializeOnLoadAttributeNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "InitializeOnLoad",
            "InitializeOnLoadAttribute",
            "InitializeOnLoadMethod",
            "InitializeOnLoadMethodAttribute",
        };

        private static IEnumerable<(string RelPath, string FullPath)> EnumerateWorkspaceCSharpFilesForHygiene()
        {
            string assetsRoot = Path.Combine(Root, "Unity", "Assets");
            string[] roots =
            {
                Path.Combine(assetsRoot, "Editor"),
                Path.Combine(assetsRoot, "Scripts"),
                Path.Combine(assetsRoot, "Tests"),
            };

            foreach (string scanRoot in roots)
            {
                if (!Directory.Exists(scanRoot))
                {
                    continue;
                }

                bool isScriptsRoot = string.Equals(Path.GetFileName(scanRoot), "Scripts", StringComparison.OrdinalIgnoreCase);
                foreach (string file in Directory.EnumerateFiles(scanRoot, "*.cs", SearchOption.AllDirectories))
                {
                    if (IsUnityIgnoredPath(file, assetsRoot))
                    {
                        continue;
                    }

                    if (isScriptsRoot)
                    {
                        string relFromScripts = Path.GetRelativePath(scanRoot, file).Replace('\\', '/');
                        string[] segments = relFromScripts.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                        if (segments.Length > 0 && string.Equals(segments[0], "ThirdParty", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (segments.Length > 1
                            && string.Equals(segments[0], "Game", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(segments[1], "YIUIGen", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                    }

                    yield return (Path.GetRelativePath(Root, file).Replace('\\', '/'), file);
                }
            }
        }

        private static IEnumerable<(string RelPath, string FullPath)> EnumeratePlayModeTestFiles()
        {
            string playModeRoot = Path.Combine(Root, "Unity", "Assets", "Tests", "PlayMode");
            if (!Directory.Exists(playModeRoot))
            {
                yield break;
            }

            foreach (string file in Directory.EnumerateFiles(playModeRoot, "*.cs", SearchOption.AllDirectories))
            {
                if (IsUnityIgnoredPath(file, playModeRoot))
                {
                    continue;
                }

                yield return (Path.GetRelativePath(Root, file).Replace('\\', '/'), file);
            }
        }

        internal static List<string> FindPersonalAbsolutePaths(string filePath, string content, DateTime todayUtc)
        {
            var hits = new List<string>();
            SyntaxNode root = ParseCSharpRoot(filePath, content);
            var (allowByLine, standaloneCommentLines) = ParseAllowComments(filePath, content, root, todayUtc, hits);
            var reportedLines = new HashSet<int>();

            foreach (SyntaxToken token in root.DescendantTokens())
            {
                if (!token.IsKind(SyntaxKind.StringLiteralToken) && !token.IsKind(SyntaxKind.InterpolatedStringTextToken))
                {
                    continue;
                }

                string valueText = token.ValueText;
                if (string.IsNullOrEmpty(valueText))
                {
                    continue;
                }

                MatchCollection matches = PersonalAbsPathRegex.Matches(valueText);
                if (matches.Count == 0)
                {
                    continue;
                }

                MatchCollection urlMatches = HttpUrlSpanRegex.Matches(valueText);
                bool hasPersonalPath = false;
                for (int i = 0; i < matches.Count; i++)
                {
                    Match m = matches[i];
                    if (IsInsideAnyMatch(m.Index, urlMatches))
                    {
                        continue;
                    }

                    hasPersonalPath = true;
                    break;
                }

                if (!hasPersonalPath)
                {
                    continue;
                }

                FileLinePositionSpan span = token.GetLocation().GetLineSpan();
                int startLine = span.StartLinePosition.Line + 1;
                int endLine = span.EndLinePosition.Line + 1;
                SyntaxNode scopeNode = token.Parent?.AncestorsAndSelf().FirstOrDefault(n => n is StatementSyntax || n is MemberDeclarationSyntax) ?? token.Parent;
                if (IsAllowedByLineRange(startLine, endLine, "no-personal-abs-path", allowByLine, standaloneCommentLines)
                    || (scopeNode != null && IsAllowedByNode(scopeNode, "no-personal-abs-path", allowByLine, standaloneCommentLines)))
                {
                    continue;
                }

                if (reportedLines.Add(startLine))
                {
                    hits.Add($"{filePath}:{startLine} contains personal absolute path string literal (no-personal-abs-path). {NoPersonalAbsPathGuidance}");
                }
            }

            return hits;
        }

        private static bool IsInsideAnyMatch(int index, MatchCollection spans)
        {
            for (int i = 0; i < spans.Count; i++)
            {
                Match span = spans[i];
                if (index >= span.Index && index < span.Index + span.Length)
                {
                    return true;
                }
            }

            return false;
        }

        internal static List<string> FindUnlistedInitializeOnLoad(string filePath, string content, DateTime todayUtc)
        {
            var hits = new List<string>();
            string normalized = (filePath ?? string.Empty).Replace('\\', '/').TrimStart('/');
            for (int i = 0; i < AllowedInitializeOnLoadFiles.Length; i++)
            {
                if (string.Equals(normalized, AllowedInitializeOnLoadFiles[i], StringComparison.OrdinalIgnoreCase))
                {
                    return hits;
                }
            }

            SyntaxNode root = ParseCSharpRoot(filePath, content);
            var (allowByLine, standaloneCommentLines) = ParseAllowComments(filePath, content, root, todayUtc, hits);
            var reportedLines = new HashSet<int>();

            foreach (AttributeSyntax attr in root.DescendantNodes().OfType<AttributeSyntax>())
            {
                var parts = new List<string>(3);
                if (!TryGetNameChain(attr.Name, parts))
                {
                    continue;
                }

                bool matched = (parts.Count == 1 && InitializeOnLoadAttributeNames.Contains(parts[0]))
                    || (parts.Count == 2
                        && string.Equals(parts[0], "UnityEditor", StringComparison.Ordinal)
                        && InitializeOnLoadAttributeNames.Contains(parts[1]));
                if (!matched)
                {
                    continue;
                }

                SyntaxNode allowScope = attr.Parent as AttributeListSyntax ?? (SyntaxNode)attr;
                if (IsAllowedByNode(attr, "no-unlisted-initialize-on-load", allowByLine, standaloneCommentLines)
                    || IsAllowedByNode(allowScope, "no-unlisted-initialize-on-load", allowByLine, standaloneCommentLines))
                {
                    continue;
                }

                int line = attr.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                if (reportedLines.Add(line))
                {
                    hits.Add($"{filePath}:{line} uses [{attr.Name}] outside the approved whitelist (no-unlisted-initialize-on-load). {NoUnlistedInitializeOnLoadGuidance}");
                }
            }

            return hits;
        }

        internal static List<string> FindInvalidOrExpiredAllowComments(string filePath, string content, DateTime todayUtc)
        {
            var hits = new List<string>();
            if (!content.Contains("correct-allow:", StringComparison.Ordinal))
            {
                return hits;
            }

            SyntaxNode root = ParseCSharpRoot(filePath, content);
            ParseAllowComments(filePath, content, root, todayUtc, hits);
            return hits;
        }

        internal static List<string> FindForbiddenIntegrationResourceIO(string relPath, string content, DateTime todayUtc)
        {
            var hits = new List<string>();
            SyntaxNode root = ParseCSharpRoot(relPath, content);
            var (allowByLine, standaloneCommentLines) = ParseAllowComments(relPath, content, root, todayUtc, hits);
            var reported = new HashSet<(int Line, string Detail)>();

            void Report(SyntaxNode reportNode, SyntaxNode allowScopeNode, string detail)
            {
                int line = reportNode.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                if (IsAllowedByNode(reportNode, "integration-no-direct-res-io", allowByLine, standaloneCommentLines)
                    || (allowScopeNode != null && IsAllowedByNode(allowScopeNode, "integration-no-direct-res-io", allowByLine, standaloneCommentLines)))
                {
                    return;
                }

                if (reported.Add((line, detail)))
                {
                    hits.Add($"{relPath}:{line} {detail} (integration-no-direct-res-io). {IntegrationNoDirectResIoGuidance}");
                }
            }

            foreach (SyntaxNode node in root.DescendantNodes())
            {
                if (node is InvocationExpressionSyntax invocation && invocation.Expression is MemberAccessExpressionSyntax ma)
                {
                    string methodName = ma.Name.Identifier.ValueText;
                    var receiverParts = new List<string>(4);
                    if (!TryGetNameChain(ma.Expression, receiverParts))
                    {
                        continue;
                    }

                    bool isAssetDatabase = ChainEquals(receiverParts, "AssetDatabase")
                        || ChainEquals(receiverParts, "UnityEditor", "AssetDatabase");
                    if (isAssetDatabase && IntegrationDirectAssetDatabaseMethods.Contains(methodName))
                    {
                        SyntaxNode scope = invocation.AncestorsAndSelf().FirstOrDefault(n => n is StatementSyntax || n is MemberDeclarationSyntax) ?? invocation;
                        Report(invocation, scope, $"calls forbidden editor resource loader 'AssetDatabase.{methodName}' in PlayMode test");
                        continue;
                    }

                    bool isSystemIoFile = ChainEquals(receiverParts, "File")
                        || ChainEquals(receiverParts, "System", "IO", "File");
                    if (isSystemIoFile && IntegrationDirectReadFileMethods.Contains(methodName))
                    {
                        ExpressionSyntax pathArg = invocation.ArgumentList?.Arguments.FirstOrDefault()?.Expression;
                        if (pathArg != null && ExpressionTargetsRuntimeResources(pathArg, BuildLocalValueMap(invocation)))
                        {
                            SyntaxNode scope = invocation.AncestorsAndSelf().FirstOrDefault(n => n is StatementSyntax || n is MemberDeclarationSyntax) ?? invocation;
                            Report(invocation, scope, $"directly reads runtime resource directory via 'File.{methodName}'");
                        }
                    }
                }
                else if (node is ObjectCreationExpressionSyntax creation)
                {
                    bool isStreamReader = IsTypeMatching(creation.Type, "StreamReader", "System", "IO");
                    bool isFileStream = IsTypeMatching(creation.Type, "FileStream", "System", "IO");
                    if (!isStreamReader && !isFileStream)
                    {
                        continue;
                    }

                    ExpressionSyntax pathArg = creation.ArgumentList?.Arguments.FirstOrDefault()?.Expression;
                    if (pathArg != null && ExpressionTargetsRuntimeResources(pathArg, BuildLocalValueMap(creation)))
                    {
                        SyntaxNode scope = creation.AncestorsAndSelf().FirstOrDefault(n => n is StatementSyntax || n is MemberDeclarationSyntax) ?? creation;
                        string typeName = isStreamReader ? "StreamReader" : "FileStream";
                        Report(creation, scope, $"directly reads runtime resource directory via 'new {typeName}(...)'");
                    }
                }
            }

            return hits;
        }

        private static Dictionary<string, List<ExpressionSyntax>> BuildLocalValueMap(SyntaxNode callSite)
        {
            var map = new Dictionary<string, List<ExpressionSyntax>>(StringComparer.Ordinal);

            void AddValue(string name, ExpressionSyntax expr)
            {
                if (string.IsNullOrEmpty(name) || expr == null)
                {
                    return;
                }

                if (!map.TryGetValue(name, out List<ExpressionSyntax> list))
                {
                    list = new List<ExpressionSyntax>();
                    map[name] = list;
                }

                list.Add(expr);
            }

            TypeDeclarationSyntax enclosingType = callSite.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
            if (enclosingType != null)
            {
                foreach (FieldDeclarationSyntax field in enclosingType.Members.OfType<FieldDeclarationSyntax>())
                {
                    foreach (VariableDeclaratorSyntax v in field.Declaration.Variables)
                    {
                        if (v.Initializer?.Value != null)
                        {
                            AddValue(v.Identifier.ValueText, v.Initializer.Value);
                        }
                    }
                }
            }

            SyntaxNode scopeContainer = callSite.Ancestors().FirstOrDefault(n =>
                n is BaseMethodDeclarationSyntax
                or AccessorDeclarationSyntax
                or LocalFunctionStatementSyntax
                or AnonymousFunctionExpressionSyntax);

            if (scopeContainer != null)
            {
                foreach (SyntaxNode node in scopeContainer.DescendantNodes())
                {
                    if (node is VariableDeclaratorSyntax declarator && declarator.Initializer?.Value != null)
                    {
                        AddValue(declarator.Identifier.ValueText, declarator.Initializer.Value);
                    }
                    else if (node is AssignmentExpressionSyntax assign
                        && assign.IsKind(SyntaxKind.SimpleAssignmentExpression)
                        && assign.Left is IdentifierNameSyntax targetId)
                    {
                        AddValue(targetId.Identifier.ValueText, assign.Right);
                    }
                }
            }

            return map;
        }

        private static bool ExpressionTargetsRuntimeResources(
            ExpressionSyntax expression,
            Dictionary<string, List<ExpressionSyntax>> localValues,
            HashSet<string> visited = null)
        {
            if (expression == null)
            {
                return false;
            }

            while (expression is ParenthesizedExpressionSyntax paren)
            {
                expression = paren.Expression;
            }

            if (expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                return StringLiteralTargetsRuntimeResources(literal.Token.ValueText);
            }

            if (expression is InterpolatedStringExpressionSyntax interpolated)
            {
                string combined = string.Concat(interpolated.Contents.OfType<InterpolatedStringTextSyntax>().Select(t => t.TextToken.ValueText));
                if (StringLiteralTargetsRuntimeResources(combined))
                {
                    return true;
                }

                bool hasDataPath = false;
                bool hasResSegment = HasResPathSegment(combined);
                foreach (InterpolationSyntax interp in interpolated.Contents.OfType<InterpolationSyntax>())
                {
                    if (IsUnityAssetsRootExpression(interp.Expression, localValues, visited))
                    {
                        hasDataPath = true;
                    }
                    else if (ExpressionTargetsRuntimeResources(interp.Expression, localValues, visited))
                    {
                        return true;
                    }
                }

                return hasDataPath && hasResSegment;
            }

            if (expression is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.AddExpression))
            {
                if (ExpressionTargetsRuntimeResources(binary.Left, localValues, visited)
                    || ExpressionTargetsRuntimeResources(binary.Right, localValues, visited))
                {
                    return true;
                }

                var parts = new List<ExpressionSyntax>();
                FlattenAddOperands(binary, parts);
                bool hasDataPath = parts.Any(p => IsUnityAssetsRootExpression(p, localValues, visited));
                bool hasResSegment = parts.Any(p => ExpressionContainsResSegment(p, localValues, visited));
                return hasDataPath && hasResSegment;
            }

            if (expression is InvocationExpressionSyntax invocation && invocation.Expression is MemberAccessExpressionSyntax ma)
            {
                string methodName = ma.Name.Identifier.ValueText;
                var receiverParts = new List<string>(4);
                if (TryGetNameChain(ma.Expression, receiverParts)
                    && (ChainEquals(receiverParts, "Path") || ChainEquals(receiverParts, "System", "IO", "Path")))
                {
                    if (string.Equals(methodName, "GetFullPath", StringComparison.Ordinal))
                    {
                        ExpressionSyntax inner = invocation.ArgumentList?.Arguments.FirstOrDefault()?.Expression;
                        return ExpressionTargetsRuntimeResources(inner, localValues, visited);
                    }

                    if (string.Equals(methodName, "Combine", StringComparison.Ordinal) && invocation.ArgumentList != null)
                    {
                        foreach (ArgumentSyntax arg in invocation.ArgumentList.Arguments)
                        {
                            if (ExpressionTargetsRuntimeResources(arg.Expression, localValues, visited)
                                || ExpressionContainsResSegment(arg.Expression, localValues, visited))
                            {
                                return true;
                            }
                        }

                        return false;
                    }
                }
            }

            if (expression is IdentifierNameSyntax id)
            {
                string name = id.Identifier.ValueText;
                if (!localValues.TryGetValue(name, out List<ExpressionSyntax> assignedExprs))
                {
                    return false;
                }

                visited ??= new HashSet<string>(StringComparer.Ordinal);
                if (!visited.Add(name))
                {
                    return false;
                }

                try
                {
                    return assignedExprs.Any(e => ExpressionTargetsRuntimeResources(e, localValues, visited));
                }
                finally
                {
                    visited.Remove(name);
                }
            }

            return false;
        }

        private static void FlattenAddOperands(BinaryExpressionSyntax binary, List<ExpressionSyntax> output)
        {
            if (binary.Left is BinaryExpressionSyntax leftAdd && leftAdd.IsKind(SyntaxKind.AddExpression))
            {
                FlattenAddOperands(leftAdd, output);
            }
            else
            {
                output.Add(binary.Left);
            }

            if (binary.Right is BinaryExpressionSyntax rightAdd && rightAdd.IsKind(SyntaxKind.AddExpression))
            {
                FlattenAddOperands(rightAdd, output);
            }
            else
            {
                output.Add(binary.Right);
            }
        }

        private static bool IsUnityAssetsRootExpression(
            ExpressionSyntax expression,
            Dictionary<string, List<ExpressionSyntax>> localValues,
            HashSet<string> visited)
        {
            if (expression is MemberAccessExpressionSyntax ma)
            {
                var parts = new List<string>(4);
                if (TryGetNameChain(ma, parts)
                    && (ChainEquals(parts, "Application", "dataPath")
                        || ChainEquals(parts, "UnityEngine", "Application", "dataPath")
                        || ChainEquals(parts, "Application", "streamingAssetsPath")
                        || ChainEquals(parts, "UnityEngine", "Application", "streamingAssetsPath")))
                {
                    return true;
                }
            }

            if (expression is IdentifierNameSyntax id && localValues.TryGetValue(id.Identifier.ValueText, out List<ExpressionSyntax> assigned))
            {
                visited ??= new HashSet<string>(StringComparer.Ordinal);
                if (!visited.Add(id.Identifier.ValueText))
                {
                    return false;
                }

                try
                {
                    return assigned.Any(e => IsUnityAssetsRootExpression(e, localValues, visited));
                }
                finally
                {
                    visited.Remove(id.Identifier.ValueText);
                }
            }

            return false;
        }

        private static bool ExpressionContainsResSegment(
            ExpressionSyntax expression,
            Dictionary<string, List<ExpressionSyntax>> localValues,
            HashSet<string> visited)
        {
            if (expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                return HasResPathSegment(literal.Token.ValueText);
            }

            if (expression is IdentifierNameSyntax id && localValues.TryGetValue(id.Identifier.ValueText, out List<ExpressionSyntax> assigned))
            {
                visited ??= new HashSet<string>(StringComparer.Ordinal);
                if (!visited.Add(id.Identifier.ValueText))
                {
                    return false;
                }

                try
                {
                    return assigned.Any(e => ExpressionContainsResSegment(e, localValues, visited));
                }
                finally
                {
                    visited.Remove(id.Identifier.ValueText);
                }
            }

            return false;
        }

        private static bool StringLiteralTargetsRuntimeResources(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string normalized = value.Replace('\\', '/');
            return normalized.IndexOf("Assets/Res/", StringComparison.OrdinalIgnoreCase) >= 0
                || normalized.EndsWith("/Assets/Res", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "Assets/Res", StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith("Res/", StringComparison.OrdinalIgnoreCase)
                || normalized.IndexOf("/Res/", StringComparison.OrdinalIgnoreCase) >= 0
                || normalized.IndexOf("Res/Config", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasResPathSegment(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string normalized = value.Replace('\\', '/').Trim('/');
            if (string.Equals(normalized, "Res", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string[] segments = normalized.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            return segments.Any(s => string.Equals(s, "Res", StringComparison.OrdinalIgnoreCase));
        }

        [Test]
        [Category("Code")]
        public void AllWorkspaceCSharpScripts_HaveNoPersonalAbsolutePaths()
        {
            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (var (relPath, fullPath) in EnumerateWorkspaceCSharpFilesForHygiene())
            {
                violations.AddRange(FindPersonalAbsolutePaths(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Personal absolute path literals detected under Unity/Assets/{Editor,Scripts,Tests}." + Environment.NewLine +
                    string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void AllWorkspaceCSharpScripts_HaveNoUnlistedInitializeOnLoad()
        {
            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (var (relPath, fullPath) in EnumerateWorkspaceCSharpFilesForHygiene())
            {
                violations.AddRange(FindUnlistedInitializeOnLoad(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Unlisted [InitializeOnLoad] / [InitializeOnLoadMethod] attributes detected under Unity/Assets/{Editor,Scripts,Tests}." + Environment.NewLine +
                    string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void AllWorkspaceCSharpScripts_HaveNoExpiredOrMalformedAllowComments()
        {
            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (var (relPath, fullPath) in EnumerateWorkspaceCSharpFilesForHygiene())
            {
                violations.AddRange(FindInvalidOrExpiredAllowComments(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Expired or malformed correct-allow comments detected under Unity/Assets/{Editor,Scripts,Tests}." + Environment.NewLine +
                    string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void AllPlayModeTests_DoNotReadRuntimeResourcesDirectly()
        {
            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (var (relPath, fullPath) in EnumeratePlayModeTestFiles())
            {
                violations.AddRange(FindForbiddenIntegrationResourceIO(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "PlayMode integration tests must not bypass YooAsset by directly reading runtime resources via AssetDatabase or disk I/O." + Environment.NewLine +
                    string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void Proof_NoPersonalAbsolutePaths_DetectsLiteralsAndRespectsUrlsCommentsAndAllow()
        {
            const string sample = @"
namespace ET.Editor
{
    public static class PathSample
    {
        // C:\Users\alice\comment-ignored
        /* /Users/alice/block-comment-ignored */
        public static void Run(string name)
        {
            string win = ""C:\\Users\\alice\\Desktop\\shot.png"";
            string verbatim = @""D:\Users\bob\out.png"";
            string mac = ""/Users/alice/Downloads/ref.png"";
            string vol = ""/Volumes/Work/game"";
            string interp = $""/Users/{name}/out"";
            string okUrlHttps = ""https://example.com/Users/profile"";
            string okUrlHttp = ""http://api.local/Users/42"";
            string allowed = ""/Users/alice/approved""; // correct-allow: no-personal-abs-path | reason: temp fixture | expires: 2026-12-31 | approved: alice
            string expired = ""/Users/alice/expired""; // correct-allow: no-personal-abs-path | reason: old | expires: 2020-01-01 | approved: alice
        }
    }
}";
            List<string> hits = FindPersonalAbsolutePaths("Unity/Assets/Editor/PathSample.cs", sample, new DateTime(2026, 6, 1));
            Assert.That(hits.Count(h => h.Contains("expired")), Is.EqualTo(1), "Expected 1 expired correct-allow comment error.");
            Assert.That(hits.Count(h => !h.Contains("expired") && h.Contains("no-personal-abs-path")), Is.EqualTo(6),
                "Expected 5 unexempted personal paths + 1 expired path to be reported, while URLs/comments/valid allow pass.");
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True);
        }

        [Test]
        [Category("Code")]
        public void Proof_NoUnlistedInitializeOnLoad_DetectsAttributesAndRespectsWhitelistAndAllow()
        {
            const string sample = @"
using UnityEditor;
using UnityEngine;

namespace ET.Editor
{
    [InitializeOnLoad]
    public static class BadBootA
    {
        [UnityEditor.InitializeOnLoadMethod]
        private static void OnLoadA() {}

        [InitializeOnLoadMethodAttribute]
        private static void OnLoadB() {}

        [RuntimeInitializeOnLoadMethod]
        private static void OnRuntimeLoad() {}

        // correct-allow: no-unlisted-initialize-on-load | reason: approved temp | expires: 2026-12-31 | approved: alice
        [InitializeOnLoadMethod]
        private static void AllowedLoad() {}

        // correct-allow: no-unlisted-initialize-on-load | reason: expired | expires: 2020-01-01 | approved: alice
        [UnityEditor.InitializeOnLoadAttribute]
        private static void ExpiredLoad() {}
    }
}";
            List<string> hits = FindUnlistedInitializeOnLoad("Unity/Assets/Editor/BadBootA.cs", sample, new DateTime(2026, 6, 1));
            Assert.That(hits.Count(h => h.Contains("expired")), Is.EqualTo(1), "Expected 1 expired correct-allow comment error.");
            Assert.That(hits.Count(h => !h.Contains("expired") && h.Contains("no-unlisted-initialize-on-load")), Is.EqualTo(4),
                "Expected 3 unexempted + 1 expired InitializeOnLoad attributes to be detected, while RuntimeInitializeOnLoadMethod and valid allow pass.");
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True);

            List<string> whitelistedHits = FindUnlistedInitializeOnLoad(
                "Unity/Assets/Scripts/Editor/GameConfig/Helper/ISOSelected.cs",
                sample,
                new DateTime(2026, 6, 1));
            Assert.That(whitelistedHits, Is.Empty, "Expected whitelisted ISOSelected.cs to be allowed.");
        }

        [Test]
        [Category("Code")]
        public void Proof_ExpiredOrMalformedAllowComments_AreDetectedIncludingModuleAudioUi()
        {
            const string sample = @"
namespace ET
{
    public sealed class AllowSample
    {
        // correct-allow: module-no-audio-or-ui | reason: active bridge | expires: 2026-12-31 | approved: alice
        private int ok;

        // correct-allow: module-no-audio-or-ui | reason: expired bridge | expires: 2020-01-01 | approved: alice
        private int expired;

        // correct-allow: module-no-audio-or-ui
        private int malformed;

        // correct-allow: module-no-audio-or-ui | reason: bad date | expires: 2026-02-30 | approved: alice
        private int badDate;
    }
}";
            List<string> hits = FindInvalidOrExpiredAllowComments(
                "Unity/Assets/Scripts/Game/Module/Sample/AllowSample.cs",
                sample,
                new DateTime(2026, 6, 1));

            Assert.That(hits.Count, Is.EqualTo(3),
                $"Expected 3 allow-comment errors (expired, malformed, invalid date), got {hits.Count}: {string.Join(" | ", hits)}");
            Assert.That(hits.Any(h => h.Contains("Expired correct-allow") && h.Contains("module-no-audio-or-ui")), Is.True);
            Assert.That(hits.Any(h => h.Contains("Malformed exception comment")), Is.True);
            Assert.That(hits.Any(h => h.Contains("Invalid expiry date")), Is.True);
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True);
        }

        [Test]
        [Category("Code")]
        public void Proof_PlayModeIntegration_DirectResourceDiskRead_IsDetected()
        {
            const string badTest = @"
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ET.Tests
{
    public sealed class BadIntegrationTests
    {
        public void BadReads(string tempEvidenceDir, string pngPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(""Assets/Res/Prefabs/Hero.prefab"");
            var all = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(""Assets/Res/Config/items.asset"");

            string rawJson = File.ReadAllText(""Assets/Res/Config/level.json"");
            byte[] rawBytes = File.ReadAllBytes(Application.dataPath + ""/Res/Config/level.bytes"");

            string configPath = Path.Combine(Application.dataPath, ""Res"", ""Config"", ""rules.txt"");
            using var reader = new StreamReader(configPath);

            string resStreamPath = ""Res/Config/table.bin"";
            using var stream = new FileStream(resStreamPath, FileMode.Open, FileAccess.Read);

            // correct-allow: integration-no-direct-res-io | reason: approved fixture | expires: 2026-12-31 | approved: alice
            string allowedRead = File.ReadAllText(""Assets/Res/Config/approved.json"");

            // correct-allow: integration-no-direct-res-io | reason: expired fixture | expires: 2020-01-01 | approved: alice
            string expiredRead = File.ReadAllText(""Assets/Res/Config/expired.json"");

            // Allowed: evidence log, temp save dir, and screenshot verification
            string errorLogPath = Path.Combine(tempEvidenceDir, ""runtime-errors.log"");
            string logText = File.ReadAllText(errorLogPath);
            using var pngStream = new FileStream(pngPath, FileMode.Open, FileAccess.Read);
        }
    }
}";
            List<string> hits = FindForbiddenIntegrationResourceIO(
                "Unity/Assets/Tests/PlayMode/BadIntegrationTests.cs",
                badTest,
                new DateTime(2026, 6, 1));

            Assert.That(hits.Count(h => h.Contains("Expired correct-allow")), Is.EqualTo(1),
                "Expected 1 expired correct-allow failure.");
            Assert.That(hits.Count(h => !h.Contains("Expired correct-allow") && h.Contains("integration-no-direct-res-io")), Is.EqualTo(7),
                $"Expected 7 direct resource I/O violations (6 unexempted + 1 expired), got: {string.Join(" | ", hits)}");
            Assert.That(hits.Any(h => h.Contains("AssetDatabase.LoadAssetAtPath")), Is.True);
            Assert.That(hits.Any(h => h.Contains("AssetDatabase.LoadAllAssetsAtPath")), Is.True);
            Assert.That(hits.Any(h => h.Contains("File.ReadAllText")), Is.True);
            Assert.That(hits.Any(h => h.Contains("File.ReadAllBytes")), Is.True);
            Assert.That(hits.Any(h => h.Contains("StreamReader")), Is.True);
            Assert.That(hits.Any(h => h.Contains("FileStream")), Is.True);
            Assert.That(hits.Any(h => h.Contains("runtime-errors.log") || h.Contains("pngStream")), Is.False);
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True);
        }

        [Test]
        [Category("Code")]
        public void Proof_FrameworkHygiene_MonoBehaviourAndDirectApiWhitelistsAreEnforced()
        {
            DateTime today = new DateTime(2026, 6, 1);

            const string sampleMono = "using UnityEngine; namespace ET { public sealed class CustomRelay : MonoBehaviour {} }";
            List<string> badFrameworkMono = FindForbiddenFrameworkMonoBehaviours("Unity/Assets/Scripts/Game/Framework/Custom/CustomRelay.cs", sampleMono, today);
            Assert.That(badFrameworkMono.Count, Is.EqualTo(1));
            Assert.That(badFrameworkMono[0], Does.Contain("Why:").And.Contain("Fix:").And.Contain("PrefabRefCollector").And.Contain("UIPointerRelay"));

            Assert.That(FindForbiddenFrameworkMonoBehaviours("Unity/Assets/Scripts/Game/Framework/Camera/Camera2DFitScreen.cs", sampleMono, today), Is.Empty);
            Assert.That(FindForbiddenFrameworkMonoBehaviours("Unity/Assets/Scripts/Game/Framework/Display/PrefabRefCollector.cs", sampleMono, today), Is.Empty);
            Assert.That(FindForbiddenFrameworkMonoBehaviours("Unity/Assets/Scripts/Game/Framework/UI/UIPointerRelay.cs", sampleMono, today), Is.Empty);

            // Business MonoBehaviour guidance must point to PrefabRefCollector / UIPointerRelay / ET.Entity, not "move to Framework/"
            List<string> badBusinessMono = FindForbiddenBusinessMonoBehaviours("Unity/Assets/Scripts/Game/Gameplay/BadMono.cs", sampleMono, today);
            Assert.That(badBusinessMono.Count, Is.EqualTo(1));
            Assert.That(badBusinessMono[0], Does.Contain("PrefabRefCollector").And.Contain("UIPointerRelay").And.Not.Contain("移至 Framework"));

            // Framework Camera.main / GameObject.Find / Debug.Log whitelists must be strictly per-file and per-rule
            const string mixedCalls = @"
using UnityEngine;
namespace ET
{
    public sealed class FrameworkProbe
    {
        public void Run()
        {
            var cam = Camera.main;
            var go = GameObject.Find(""/Global"");
            Debug.Log(""noise"");
        }
    }
}";
            List<string> genericFrameworkHits = FindForbiddenCameraFindOrDebugLogCalls("Unity/Assets/Scripts/Game/Framework/Other/Probe.cs", mixedCalls, today);
            Assert.That(genericFrameworkHits.Count, Is.EqualTo(3));

            List<string> cameraMgrHits = FindForbiddenCameraFindOrDebugLogCalls("Unity/Assets/Scripts/Game/Framework/Camera/CameraMgrComponent.cs", mixedCalls, today);
            Assert.That(cameraMgrHits.Count, Is.EqualTo(2), "CameraMgrComponent whitelist may only exempt Camera.main.");
            Assert.That(cameraMgrHits.Any(h => h.Contains("direct-camera-main")), Is.False);

            List<string> soundHits = FindForbiddenCameraFindOrDebugLogCalls("Unity/Assets/Scripts/Game/Framework/Sound/SoundComponent.cs", mixedCalls, today);
            Assert.That(soundHits.Count, Is.EqualTo(2), "SoundComponent whitelist may only exempt GameObject.Find.");
            Assert.That(soundHits.Any(h => h.Contains("direct-gameobject-find")), Is.False);
        }

        [Test]
        [Category("Code")]
        public void Proof_TopLevelDirectoryWhitelistsAndTestProjectReferenceGate_DetectViolations()
        {
            // Game/ and Res/ top-level directory whitelists
            List<string> gameDirHits = FindUnexpectedTopLevelDirectories(
                new[] { "Bootstrap", "Framework", "Gameplay", "SecretHack", ".hidden" },
                AllowedGameTopLevelDirs,
                "Unity/Assets/Scripts/Game",
                "why",
                "fix");
            Assert.That(gameDirHits.Count, Is.EqualTo(1));
            Assert.That(gameDirHits[0], Does.Contain("SecretHack").And.Contain("Why:").And.Contain("Fix:"));

            List<string> resDirHits = FindUnexpectedTopLevelDirectories(
                new[] { "Prefab", "Scenes", "TempDump" },
                AllowedResTopLevelDirs,
                "Unity/Assets/Res",
                "why",
                "fix");
            Assert.That(resDirHits.Count, Is.EqualTo(1));
            Assert.That(resDirHits[0], Does.Contain("TempDump").And.Contain("Why:").And.Contain("Fix:"));

            // Tests/**/*.csproj <ProjectReference> gate (missing file + gitignored file + valid file)
            string tempDir = Path.Combine(Path.GetTempPath(), "UnityTemplateProjRefGate_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string existingRef = Path.Combine(tempDir, "Exists.csproj");
                File.WriteAllText(existingRef, "<Project Sdk=\"Microsoft.NET.Sdk\" />");

                string ignoredRef = Path.Combine(tempDir, "Ignored.csproj");
                File.WriteAllText(ignoredRef, "<Project Sdk=\"Microsoft.NET.Sdk\" />");

                string testCsproj = Path.Combine(tempDir, "Sample.Tests.csproj");
                File.WriteAllText(testCsproj, @"<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <ProjectReference Include=""Exists.csproj"" />
    <ProjectReference Include=""Ignored.csproj"" />
    <ProjectReference Include=""Missing.csproj"" />
  </ItemGroup>
</Project>");

                List<string> refHits = ValidateTestCsprojProjectReferences(
                    tempDir,
                    testCsproj,
                    p => string.Equals(Path.GetFileName(p), "Ignored.csproj", StringComparison.OrdinalIgnoreCase));

                Assert.That(refHits.Count, Is.EqualTo(2), string.Join(" | ", refHits));
                Assert.That(refHits.Any(h => h.Contains("Missing.csproj") && h.Contains("does not exist")), Is.True);
                Assert.That(refHits.Any(h => h.Contains("Ignored.csproj") && h.Contains("ignored by .gitignore")), Is.True);
                Assert.That(refHits.Any(h => h.Contains("Exists.csproj")), Is.False);
                Assert.That(refHits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True);

                // Verify real git check-ignore catches an un-whitelisted Unity *.csproj path while allowing Tests/**/*.csproj
                Assert.That(IsPathIgnoredByGit(Root, Path.Combine(Root, "Unity/Assets/Scripts/Game/Rules/UnlistedRules.csproj")), Is.True);
                Assert.That(IsPathIgnoredByGit(Root, Path.Combine(Root, "Tests/PlayerDataStore.Tests/PlayerDataStore.Tests.csproj")), Is.False);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        private const string ModuleNoGameplayRulesOrCatalogRuleId = "module-no-gameplay-rules-or-catalog";

        internal static List<string> FindForbiddenGameplayRulesOrCatalogInModule(string filePath, string content, DateTime todayUtc)
        {
            var hits = new List<string>();
            string fileName = Path.GetFileName(filePath);
            if (string.IsNullOrEmpty(fileName)
                || !fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                return hits;
            }

            bool isForbidden = fileName.EndsWith("Rules.cs", StringComparison.OrdinalIgnoreCase)
                || fileName.IndexOf("Catalog", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isForbidden)
            {
                return hits;
            }

            string source = content ?? string.Empty;
            SyntaxNode root = ParseCSharpRoot(filePath, source);
            var (allowByLine, _) = ParseAllowComments(filePath, source, root, todayUtc, hits);
            if (allowByLine.Values.Any(rules => rules.Contains(ModuleNoGameplayRulesOrCatalogRuleId)))
            {
                return hits;
            }

            hits.Add(
                $"{filePath} - Forbidden gameplay rules or catalog file inside Game/Module/ ('{fileName}'). " +
                "Why: Game/Module/ 只负责存档数据与持久化状态变更；纯玩法规则与静态配置表借道放进 Module/ 会污染存档层并破坏职责边界。 " +
                "Fix: 静态配置/目录表移至 Unity/Assets/Scripts/Game/Configs/（参考 SampleCatalogConfig.cs）；纯玩法规则移至 Unity/Assets/Scripts/Game/Gameplay/<游戏名>/（若需离线单测可建独立 noEngineReferences: true .asmdef）；确需临时豁免请加 // correct-allow: module-no-gameplay-rules-or-catalog | reason: <why> | expires: YYYY-MM-DD | approved: <human>。");
            return hits;
        }

        [Test]
        [Category("Code")]
        public void GameModuleDirectory_HasNoGameplayRulesOrCatalogFiles()
        {
            string moduleRoot = Path.Combine(Root, "Unity", "Assets", "Scripts", "Game", "Module");
            Assert.That(Directory.Exists(moduleRoot), Is.True, "Expected Unity/Assets/Scripts/Game/Module directory to exist.");

            var violations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;
            foreach (string fullPath in Directory.EnumerateFiles(moduleRoot, "*.cs", SearchOption.AllDirectories))
            {
                string relPath = Path.GetRelativePath(Root, fullPath).Replace('\\', '/');
                violations.AddRange(FindForbiddenGameplayRulesOrCatalogInModule(relPath, File.ReadAllText(fullPath), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Gameplay *Rules.cs or *Catalog*.cs files detected under Unity/Assets/Scripts/Game/Module/." + Environment.NewLine +
                    string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        [Category("Code")]
        public void Proof_ModuleDirectory_RejectsGameplayRulesAndCatalogFiles()
        {
            var today = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
            const string plainCode = "namespace ET.Client { public sealed class Sample { } }";

            // Positive: regular module, module data, and existing template config/algorithm files are allowed
            Assert.That(FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Player/PlayerModule.cs", plainCode, today), Is.Empty);
            Assert.That(FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Player/PlayerModuleData.cs", plainCode, today), Is.Empty);
            Assert.That(FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Achievement/AchievementConfig.cs", plainCode, today), Is.Empty);
            Assert.That(FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Rank/RankAlgorithm.cs", plainCode, today), Is.Empty);

            // Negative: *Rules.cs and *Catalog*.cs (case-insensitive) are rejected with Why: + Fix:
            List<string> rulesHits = FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Shop/Match3Rules.cs", plainCode, today);
            Assert.That(rulesHits.Count, Is.EqualTo(1));
            Assert.That(rulesHits[0], Does.Contain("Match3Rules.cs").And.Contain("Why:").And.Contain("Fix:"));

            List<string> catalogDataHits = FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Shop/ShopCatalogData.cs", plainCode, today);
            Assert.That(catalogDataHits.Count, Is.EqualTo(1));
            Assert.That(catalogDataHits[0], Does.Contain("ShopCatalogData.cs").And.Contain("Why:").And.Contain("Fix:"));

            List<string> lowerCatalogHits = FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Shop/item_catalog.cs", plainCode, today);
            Assert.That(lowerCatalogHits.Count, Is.EqualTo(1));

            // Valid correct-allow exemption passes
            const string allowedCode = @"// correct-allow: module-no-gameplay-rules-or-catalog | reason: legacy migration | expires: 2026-12-31 | approved: alice
namespace ET.Client { public sealed class ShopCatalogData { } }";
            Assert.That(FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Shop/ShopCatalogData.cs", allowedCode, today), Is.Empty);

            // Expired or mismatched correct-allow does not bypass the gate
            const string expiredCode = @"// correct-allow: module-no-gameplay-rules-or-catalog | reason: old | expires: 2020-01-01 | approved: alice
namespace ET.Client { public sealed class Match3Rules { } }";
            List<string> expiredHits = FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Shop/Match3Rules.cs", expiredCode, today);
            Assert.That(expiredHits.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(expiredHits.Any(h => h.Contains("Expired correct-allow")), Is.True);
            Assert.That(expiredHits.Any(h => h.Contains("Forbidden gameplay rules or catalog file")), Is.True);

            const string wrongRuleCode = @"// correct-allow: other-rule | reason: wrong | expires: 2026-12-31 | approved: alice
namespace ET.Client { public sealed class ShopCatalogData { } }";
            List<string> wrongRuleHits = FindForbiddenGameplayRulesOrCatalogInModule("Unity/Assets/Scripts/Game/Module/Shop/ShopCatalogData.cs", wrongRuleCode, today);
            Assert.That(wrongRuleHits.Count, Is.EqualTo(1));
        }
    }
}
