using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public sealed class PlayerBuildHygieneTests
    {
        private static readonly string[][] PlayerSymbolSets =
        {
            new[] { "UNITY_STANDALONE_WIN" },
            new[] { "UNITY_ANDROID" },
            new[] { "UNITY_IOS" },
        };

        private static readonly string[] ForbiddenEditorRoots =
        {
            "UnityEditor",
            "UnityEditorInternal",
            "Sirenix.OdinInspector.Editor",
            "YooAsset.Editor",
            "HybridCLR.Editor",
        };

        private static readonly string[] RetiredAssemblies =
        {
            "Unity.Model",
            "Unity.ModelView",
            "Unity.Hotfix",
            "Unity.HotfixView",
            "CommandLine",
            "NLog",
            "ES3",
        };

        private static readonly Regex AllowCommentRegex = new Regex(
            @"correct-allow:\s*([a-zA-Z0-9_-]+)\s*\|\s*reason:\s*([^|]+?)\s*\|\s*expires:\s*(\d{4}-\d{2}-\d{2})\s*\|\s*approved:\s*(\S+)",
            RegexOptions.Compiled);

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

        internal static List<string> CheckRuntimeSourceForPlayerBuild(string filePath, string sourceText, DateTime todayUtc)
        {
            var violations = new List<string>();
            string[] lines = sourceText.Replace("\r\n", "\n").Split('\n');

            // Validate any correct-allow exceptions on this file so expired/malformed exceptions always fail
            var allowedLines = new HashSet<int>();
            for (int i = 0; i < lines.Length; i++)
            {
                if (!lines[i].Contains("correct-allow:", StringComparison.Ordinal))
                {
                    continue;
                }

                Match match = AllowCommentRegex.Match(lines[i]);
                if (!match.Success)
                {
                    violations.Add(
                        $"{filePath}:{i + 1} - Malformed exception comment. " +
                        "Why: 缺少必填字段会导致豁免无法审计与自动过期。 " +
                        "Fix: 使用规范格式：// correct-allow: <rule> | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
                    continue;
                }

                string rule = match.Groups[1].Value;
                if (!DateTime.TryParseExact(match.Groups[3].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime expires))
                {
                    violations.Add(
                        $"{filePath}:{i + 1} - Invalid expiry date in correct-allow comment. " +
                        "Why: 非法日期无法执行自动过期检查。 " +
                        "Fix: 将 expires 修改为合法 YYYY-MM-DD 格式，例如 // correct-allow: editor-in-runtime | reason: <why> | expires: 2026-12-31 | approved: <human>");
                    continue;
                }

                if (expires.Date < todayUtc.Date)
                {
                    violations.Add(
                        $"{filePath}:{i + 1} - Expired correct-allow exception for '{rule}' (expired {expires:yyyy-MM-dd}). " +
                        "Why: 临时豁免已过期，不能继续绕过真机打包门禁。 " +
                        $"Fix: 按规则修复代码并删除该注释；若确需延期，经人工审批后更新 expires 与 approved（// correct-allow: {rule} | reason: <why> | expires: YYYY-MM-DD | approved: <human>）。");
                    continue;
                }

                if (string.Equals(rule, "editor-in-runtime", StringComparison.OrdinalIgnoreCase))
                {
                    allowedLines.Add(i + 1);
                }
            }

            foreach (string[] symbols in PlayerSymbolSets)
            {
                var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols);
                SyntaxTree tree = CSharpSyntaxTree.ParseText(sourceText, parseOptions, filePath);
                string symbolLabel = string.Join(",", symbols);

                foreach (Diagnostic diag in tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
                {
                    int line = diag.Location.GetLineSpan().StartLinePosition.Line + 1;
                    violations.Add(
                        $"{filePath}:{line} [{symbolLabel}] - Syntax error in player build: {diag.GetMessage()}. " +
                        "Why: 在非 UNITY_EDITOR 的 Player 条件编译分支下语法不完整，会导致真机/Player 打包编译失败。 " +
                        "Fix: 检查该处 #if UNITY_EDITOR / #else / #endif 分支，确保真机分支语法合法。");
                }

                SyntaxNode root = tree.GetRoot();

                foreach (UsingDirectiveSyntax usingDirective in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
                {
                    string name = usingDirective.Name.ToString();
                    if (MatchesForbiddenEditorRoot(name))
                    {
                        int line = usingDirective.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        if (!allowedLines.Contains(line))
                        {
                            violations.Add(
                                $"{filePath}:{line} [{symbolLabel}] - Unguarded Editor using '{name}' in runtime script. " +
                                "Why: UnityEditor / YooAsset.Editor / HybridCLR.Editor 等编辑器程序集不会打入真机 Player，未隔离会导致 Android/iOS/Standalone 构建失败。 " +
                                "Fix: 用 #if UNITY_EDITOR ... #endif 包裹该 using 及相关代码，或将脚本移至 Unity/Assets/Scripts/Editor/（参考 AGENTS.md）；" +
                                "确需临时豁免请加 // correct-allow: editor-in-runtime | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
                        }
                    }
                }

                foreach (MemberAccessExpressionSyntax access in root.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
                {
                    if (access.Parent is MemberAccessExpressionSyntax)
                    {
                        continue;
                    }

                    string text = access.ToString();
                    if (MatchesForbiddenEditorRoot(text))
                    {
                        int line = access.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        if (!allowedLines.Contains(line))
                        {
                            violations.Add(
                                $"{filePath}:{line} [{symbolLabel}] - Unguarded Editor API '{text}' in runtime script. " +
                                "Why: UnityEditor / YooAsset.Editor / HybridCLR.Editor 等编辑器程序集在真机 Player 中不存在，未隔离会直接导致真机打包失败。 " +
                                "Fix: 用 #if UNITY_EDITOR ... #endif 包裹该调用，或将工具逻辑移至 Unity/Assets/Scripts/Editor/（参考 AGENTS.md）；" +
                                "确需临时豁免请加 // correct-allow: editor-in-runtime | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
                        }
                    }
                }

                foreach (QualifiedNameSyntax qualified in root.DescendantNodes().OfType<QualifiedNameSyntax>())
                {
                    if (qualified.Parent is QualifiedNameSyntax || qualified.Parent is UsingDirectiveSyntax)
                    {
                        continue;
                    }

                    string text = qualified.ToString();
                    if (MatchesForbiddenEditorRoot(text))
                    {
                        int line = qualified.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        if (!allowedLines.Contains(line))
                        {
                            violations.Add(
                                $"{filePath}:{line} [{symbolLabel}] - Unguarded Editor type '{text}' in runtime script. " +
                                "Why: UnityEditor / YooAsset.Editor / HybridCLR.Editor 等编辑器类型在真机 Player 中不存在，未隔离会直接导致真机打包失败。 " +
                                "Fix: 用 #if UNITY_EDITOR ... #endif 包裹该类型引用，或将脚本移至 Unity/Assets/Scripts/Editor/（参考 AGENTS.md）；" +
                                "确需临时豁免请加 // correct-allow: editor-in-runtime | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
                        }
                    }
                }

                foreach (AliasQualifiedNameSyntax aliasQualified in root.DescendantNodes().OfType<AliasQualifiedNameSyntax>())
                {
                    if (aliasQualified.Parent is MemberAccessExpressionSyntax
                        || aliasQualified.Parent is QualifiedNameSyntax
                        || aliasQualified.Parent is UsingDirectiveSyntax)
                    {
                        continue;
                    }

                    string text = aliasQualified.ToString();
                    if (MatchesForbiddenEditorRoot(text))
                    {
                        int line = aliasQualified.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        if (!allowedLines.Contains(line))
                        {
                            violations.Add(
                                $"{filePath}:{line} [{symbolLabel}] - Unguarded Editor global reference '{text}' in runtime script. " +
                                "Why: global::UnityEditor / global::UnityEditorInternal 等编辑器命名空间在真机 Player 中不存在，未隔离会直接导致真机打包失败。 " +
                                "Fix: 用 #if UNITY_EDITOR ... #endif 包裹该引用，或将脚本移至 Unity/Assets/Scripts/Editor/（参考 AGENTS.md）；" +
                                "确需临时豁免请加 // correct-allow: editor-in-runtime | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
                        }
                    }
                }
            }

            return violations.Distinct().ToList();
        }

        private static bool MatchesForbiddenTestHookName(string identifier)
        {
            return !string.IsNullOrEmpty(identifier)
                && (identifier.EndsWith("ForTest", StringComparison.Ordinal)
                    || identifier.StartsWith("Simulated", StringComparison.Ordinal)
                    || identifier.StartsWith("Forced", StringComparison.Ordinal));
        }

        internal static List<string> CheckGameSourceForTestHooksInPlayerBuild(string filePath, string sourceText, DateTime todayUtc)
        {
            var violations = new List<string>();
            string[] lines = sourceText.Replace("\r\n", "\n").Split('\n');
            var allowedLines = new HashSet<int>();
            var standaloneCommentLines = new HashSet<int>();

            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    standaloneCommentLines.Add(i + 1);
                }

                if (!lines[i].Contains("correct-allow:", StringComparison.Ordinal))
                {
                    continue;
                }

                Match match = AllowCommentRegex.Match(lines[i]);
                if (!match.Success)
                {
                    violations.Add(
                        $"{filePath}:{i + 1} - Malformed exception comment. " +
                        "Why: 缺少必填字段会导致豁免无法审计与自动过期。 " +
                        "Fix: 使用规范格式：// correct-allow: <rule> | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
                    continue;
                }

                string rule = match.Groups[1].Value;
                if (!DateTime.TryParseExact(match.Groups[3].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime expires))
                {
                    violations.Add(
                        $"{filePath}:{i + 1} - Invalid expiry date in correct-allow comment. " +
                        "Why: 非法日期无法执行自动过期检查。 " +
                        "Fix: 将 expires 修改为合法 YYYY-MM-DD 格式，例如 // correct-allow: test-hook-in-player | reason: <why> | expires: 2026-12-31 | approved: <human>");
                    continue;
                }

                if (expires.Date < todayUtc.Date)
                {
                    violations.Add(
                        $"{filePath}:{i + 1} - Expired correct-allow exception for '{rule}' (expired {expires:yyyy-MM-dd}). " +
                        "Why: 临时豁免已过期，不能继续绕过真机打包门禁。 " +
                        $"Fix: 用 #if UNITY_EDITOR || UNITY_INCLUDE_TESTS 包裹测试入口并删除该注释；若确需延期，经人工审批后更新 expires 与 approved（// correct-allow: {rule} | reason: <why> | expires: YYYY-MM-DD | approved: <human>）。");
                    continue;
                }

                if (string.Equals(rule, "test-hook-in-player", StringComparison.OrdinalIgnoreCase))
                {
                    allowedLines.Add(i + 1);
                }
            }

            bool IsLineAllowed(int declStartLine, int identLine)
            {
                for (int line = declStartLine; line <= identLine; line++)
                {
                    if (allowedLines.Contains(line))
                    {
                        return true;
                    }
                }

                int cursor = declStartLine - 1;
                while (cursor >= 1 && standaloneCommentLines.Contains(cursor))
                {
                    if (allowedLines.Contains(cursor))
                    {
                        return true;
                    }
                    cursor--;
                }

                return false;
            }

            foreach (string[] symbols in PlayerSymbolSets)
            {
                var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols);
                SyntaxTree tree = CSharpSyntaxTree.ParseText(sourceText, parseOptions, filePath);
                string symbolLabel = string.Join(",", symbols);
                SyntaxNode root = tree.GetRoot();

                void Inspect(SyntaxNode declNode, SyntaxToken identifier, string kind)
                {
                    string name = identifier.ValueText;
                    if (!MatchesForbiddenTestHookName(name))
                    {
                        return;
                    }

                    int declStartLine = declNode.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    int identLine = identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    if (IsLineAllowed(declStartLine, identLine))
                    {
                        return;
                    }

                    violations.Add(
                        $"{filePath}:{identLine} [{symbolLabel}] [test-hook-in-player] - Unguarded test-only {kind} '{name}' exposed in player build. " +
                        "Why: *ForTest / Simulated* / Forced* 测试钩子直接编译进正式 Player 包会污染运行时逻辑、扩大作弊或误触发风险。 " +
                        "Fix: 用 #if UNITY_EDITOR || UNITY_INCLUDE_TESTS ... #endif 包裹该声明，或将测试辅助移至 Unity/Assets/Tests/；" +
                        "确需临时豁免请加 // correct-allow: test-hook-in-player | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
                }

                foreach (SyntaxNode node in root.DescendantNodes())
                {
                    switch (node)
                    {
                        case BaseTypeDeclarationSyntax typeDecl:
                            Inspect(typeDecl, typeDecl.Identifier, "type");
                            break;
                        case DelegateDeclarationSyntax delegateDecl:
                            Inspect(delegateDecl, delegateDecl.Identifier, "delegate");
                            break;
                        case MethodDeclarationSyntax methodDecl:
                            Inspect(methodDecl, methodDecl.Identifier, "method");
                            break;
                        case PropertyDeclarationSyntax propDecl:
                            Inspect(propDecl, propDecl.Identifier, "property");
                            break;
                        case FieldDeclarationSyntax fieldDecl:
                            foreach (VariableDeclaratorSyntax v in fieldDecl.Declaration.Variables)
                            {
                                Inspect(fieldDecl, v.Identifier, "field");
                            }
                            break;
                        case EventFieldDeclarationSyntax eventFieldDecl:
                            foreach (VariableDeclaratorSyntax v in eventFieldDecl.Declaration.Variables)
                            {
                                Inspect(eventFieldDecl, v.Identifier, "event");
                            }
                            break;
                        case EventDeclarationSyntax eventDecl:
                            Inspect(eventDecl, eventDecl.Identifier, "event");
                            break;
                        case EnumMemberDeclarationSyntax enumMember:
                            Inspect(enumMember, enumMember.Identifier, "enum member");
                            break;
                    }
                }
            }

            return violations.Distinct().ToList();
        }

        private static bool MatchesForbiddenEditorRoot(string identifier)
        {
            string normalized = identifier.StartsWith("global::", StringComparison.Ordinal)
                ? identifier.Substring("global::".Length)
                : identifier;

            foreach (string root in ForbiddenEditorRoots)
            {
                if (normalized.Equals(root, StringComparison.Ordinal)
                    || normalized.StartsWith(root + ".", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsEditorOrIgnoredPath(string fullPath, string baseRoot)
        {
            string rel = Path.GetRelativePath(baseRoot, fullPath);
            string[] segments = rel.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string seg in segments)
            {
                if (seg.StartsWith(".", StringComparison.Ordinal)
                    || seg.EndsWith("~", StringComparison.Ordinal)
                    || seg.Equals("Editor", StringComparison.OrdinalIgnoreCase)
                    || seg.Equals("YIUIEditor", StringComparison.OrdinalIgnoreCase)
                    || seg.Equals("I2Localization", StringComparison.OrdinalIgnoreCase)
                    || seg.Equals("UIEffect", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static List<string> FindRetiredAssemblyRefs(string content, string sourceName)
        {
            var hits = new List<string>();
            foreach (string retired in RetiredAssemblies)
            {
                if (Regex.IsMatch(content, $@"(?<![A-Za-z0-9_.]){Regex.Escape(retired)}(?![A-Za-z0-9_])"))
                {
                    hits.Add(
                        $"{sourceName} still references retired assembly '{retired}'. " +
                        "Why: 残留已删除的程序集名会导致 HybridCLR 热更生成失败或 IL2CPP link.xml 裁剪异常。 " +
                        $"Fix: 从 {sourceName} 中删除 '{retired}'，并在 Unity 中重新执行 HybridCLR/Generate/All（参考 AGENTS.md）。");
                }
            }

            return hits;
        }

        [Test]
        public void RuntimeScripts_HaveNoUnguardedEditorReferencesOrSyntaxErrors()
        {
            string[] runtimeRoots =
            {
                Path.Combine(Root, "Unity/Assets/Scripts/Core"),
                Path.Combine(Root, "Unity/Assets/Scripts/Loader"),
                Path.Combine(Root, "Unity/Assets/Scripts/Game"),
                Path.Combine(Root, "Unity/Assets/Scripts/ThirdParty"),
                Path.Combine(Root, "Unity/Assets/Plugins/YIUIFramework"),
            };

            var allViolations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (string dir in runtimeRoots)
            {
                if (!Directory.Exists(dir))
                {
                    continue;
                }

                foreach (string file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
                {
                    if (IsEditorOrIgnoredPath(file, dir))
                    {
                        continue;
                    }

                    string relPath = Path.GetRelativePath(Root, file);
                    string content = File.ReadAllText(file);
                    allViolations.AddRange(CheckRuntimeSourceForPlayerBuild(relPath, content, todayUtc));
                }
            }

            if (allViolations.Count > 0)
            {
                Assert.Fail(
                    "Player-build violations detected in runtime scripts (fails when UNITY_EDITOR is not defined)." + Environment.NewLine +
                    "Why: 真机/Player 构建不包含 UnityEditor 等编辑器程序集，未隔离的编辑器引用或条件编译语法错误会直接导致打包失败。" + Environment.NewLine +
                    "Fix: 用 #if UNITY_EDITOR ... #endif 包裹编辑器代码或移至 Unity/Assets/Scripts/Editor/（参考 AGENTS.md）；" +
                    "确需临时豁免请加 // correct-allow: editor-in-runtime | reason: <why> | expires: YYYY-MM-DD | approved: <human>。" +
                    Environment.NewLine + string.Join(Environment.NewLine, allViolations.Select(v => "  " + v)));
            }
        }

        [Test]
        public void GameScripts_HaveNoUnguardedTestHooksInPlayerBuild()
        {
            string gameRoot = Path.Combine(Root, "Unity/Assets/Scripts/Game");
            Assert.That(Directory.Exists(gameRoot), Is.True, "Expected Unity/Assets/Scripts/Game directory to exist.");

            var allViolations = new List<string>();
            DateTime todayUtc = DateTime.UtcNow;

            foreach (string file in Directory.EnumerateFiles(gameRoot, "*.cs", SearchOption.AllDirectories))
            {
                if (IsEditorOrIgnoredPath(file, gameRoot))
                {
                    continue;
                }

                string relPath = Path.GetRelativePath(Root, file).Replace('\\', '/');
                allViolations.AddRange(CheckGameSourceForTestHooksInPlayerBuild(relPath, File.ReadAllText(file), todayUtc));
            }

            if (allViolations.Count > 0)
            {
                Assert.Fail(
                    "Game scripts under Unity/Assets/Scripts/Game/ exposed test-only symbols (*ForTest / Simulated* / Forced*) in player builds." + Environment.NewLine +
                    "Why: 测试钩子未隔离到 UNITY_EDITOR / UNITY_INCLUDE_TESTS 会进入正式 Player 包并破坏发布隔离契约。" + Environment.NewLine +
                    "Fix: 用 #if UNITY_EDITOR || UNITY_INCLUDE_TESTS ... #endif 包裹相关类型或成员，或移至 Unity/Assets/Tests/；" +
                    "确需临时豁免请加 // correct-allow: test-hook-in-player | reason: <why> | expires: YYYY-MM-DD | approved: <human>。" +
                    Environment.NewLine + string.Join(Environment.NewLine, allViolations.Select(v => "  " + v)));
            }
        }

        internal static List<string> CheckRuntimeAsmdef(string relPath, string jsonContent)
        {
            var violations = new List<string>();
            using JsonDocument doc = JsonDocument.Parse(jsonContent);

            if (doc.RootElement.TryGetProperty("defineConstraints", out JsonElement constraints))
            {
                List<string> items = constraints.EnumerateArray().Select(e => e.GetString()).ToList();
                if (items.Count > 0)
                {
                    violations.Add(
                        $"{relPath} must not set defineConstraints ({string.Join(", ", items)}). " +
                        "Why: 运行时 .asmdef 配置 defineConstraints 会阻断 Player 真机打包与 HybridCLR GenerateAll（历史故障 2a4f4d08）。 " +
                        $"Fix: 将 {relPath} 的 defineConstraints 清空为 []（参考 AGENTS.md）。");
                }
            }

            if (doc.RootElement.TryGetProperty("includePlatforms", out JsonElement platforms))
            {
                List<string> items = platforms.EnumerateArray().Select(e => e.GetString()).ToList();
                if (items.Any(p => string.Equals(p, "Editor", StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add(
                        $"{relPath} is a runtime assembly and must not include Editor in includePlatforms. " +
                        "Why: 运行时程序集被限定或绑定到 Editor 平台会导致真机 Player 构建缺少程序集并阻断 HybridCLR。 " +
                        $"Fix: 从 {relPath} 的 includePlatforms 中移除 \"Editor\"（通常置空 [] 以包含所有运行时平台）。");
                }

                if (items.Count > 0)
                {
                    bool hasAndroid = items.Any(p => string.Equals(p, "Android", StringComparison.OrdinalIgnoreCase));
                    bool hasIos = items.Any(p => string.Equals(p, "iOS", StringComparison.OrdinalIgnoreCase));
                    if (!hasAndroid || !hasIos)
                    {
                        violations.Add(
                            $"{relPath} sets non-empty includePlatforms ({string.Join(", ", items)}) without both \"Android\" and \"iOS\". " +
                            "Why: 运行时程序集配置非空 includePlatforms 却缺少 Android 或 iOS 会隐式排除移动端真机 Player 构建并阻断打包/热更。 " +
                            $"Fix: 将 {relPath} 的 includePlatforms 置空 []，或明确同时包含 \"Android\" 与 \"iOS\"。");
                    }
                }
            }

            if (doc.RootElement.TryGetProperty("excludePlatforms", out JsonElement excludedPlatforms))
            {
                List<string> items = excludedPlatforms.EnumerateArray().Select(e => e.GetString()).ToList();
                bool excludesMobile = items.Any(p =>
                    string.Equals(p, "Android", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(p, "iOS", StringComparison.OrdinalIgnoreCase));
                if (excludesMobile)
                {
                    violations.Add(
                        $"{relPath} is a runtime assembly and must not exclude Android or iOS in excludePlatforms. " +
                        "Why: 运行时程序集在 excludePlatforms 中排除 Android 或 iOS 会导致移动端真机 Player 构建缺失程序集并阻断打包/热更。 " +
                        $"Fix: 从 {relPath} 的 excludePlatforms 中移除 \"Android\" 与 \"iOS\"（通常置空 []）。");
                }
            }

            if (doc.RootElement.TryGetProperty("references", out JsonElement references))
            {
                List<string> editorRefs = references.EnumerateArray()
                    .Select(e => e.GetString())
                    .Where(r => !string.IsNullOrWhiteSpace(r)
                        && (string.Equals(r, "Editor", StringComparison.OrdinalIgnoreCase)
                            || r.EndsWith(".Editor", StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                if (editorRefs.Count > 0)
                {
                    violations.Add(
                        $"{relPath} is a runtime assembly and must not reference editor assemblies ({string.Join(", ", editorRefs)}). " +
                        "Why: 运行时 .asmdef 引用 *.Editor（如 YooAsset.Editor、Unity.Editor、HybridCLR.Editor）会直接阻断真机 Player 构建。 " +
                        $"Fix: 从 {relPath} 的 references 中移除所有 *.Editor 引用，并将编辑器相关逻辑移至 Unity/Assets/Scripts/Editor/。");
                }
            }

            if (doc.RootElement.TryGetProperty("precompiledReferences", out JsonElement precompiledRefs))
            {
                bool hasBlankEntry = precompiledRefs.EnumerateArray()
                    .Select(e => e.GetString())
                    .Any(string.IsNullOrWhiteSpace);
                if (hasBlankEntry)
                {
                    violations.Add(
                        $"{relPath} must not contain blank entries in precompiledReferences. " +
                        "Why: precompiledReferences 含空白项 \"\" 会导致 Unity 程序集解析异常或跨平台构建失败。 " +
                        $"Fix: 清理 {relPath} 的 precompiledReferences，移除空白项（无预编译引用时置空 []）。");
                }
            }

            return violations;
        }

        [Test]
        public void RuntimeAsmdefs_AreNotGatedByEditorConstraints()
        {
            string scriptsRoot = Path.Combine(Root, "Unity", "Assets", "Scripts");
            Assert.That(Directory.Exists(scriptsRoot), Is.True, $"Scripts directory not found: {scriptsRoot}");

            List<string> runtimeAsmdefs = Directory.EnumerateFiles(scriptsRoot, "*.asmdef", SearchOption.AllDirectories)
                .Where(fullPath =>
                {
                    string rel = Path.GetRelativePath(scriptsRoot, fullPath);
                    string[] segments = rel.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                    return !segments.Any(seg =>
                        seg.StartsWith(".", StringComparison.Ordinal)
                        || seg.EndsWith("~", StringComparison.Ordinal)
                        || seg.Equals("Editor", StringComparison.OrdinalIgnoreCase)
                        || seg.Equals("Tests", StringComparison.OrdinalIgnoreCase));
                })
                .Select(fullPath => Path.GetRelativePath(Root, fullPath).Replace('\\', '/'))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();

            Assert.That(runtimeAsmdefs, Is.Not.Empty,
                "No runtime .asmdef files found under Unity/Assets/Scripts/. " +
                "Why: 运行时程序集定义缺失会破坏编译边界与 HybridCLR 配置。 " +
                "Fix: 检查 Unity/Assets/Scripts/ 下的运行时 .asmdef。");

            var violations = new List<string>();
            foreach (string relPath in runtimeAsmdefs)
            {
                string fullPath = Path.Combine(Root, relPath);
                violations.AddRange(CheckRuntimeAsmdef(relPath, File.ReadAllText(fullPath)));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Runtime .asmdef player-build violations detected." + Environment.NewLine +
                    string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        public void HybridClrConfigAndLinkXml_ReferenceOnlyExistingAssemblies()
        {
            string settingsPath = Path.Combine(Root, "Unity/ProjectSettings/HybridCLRSettings.asset");
            string linkXmlPath = Path.Combine(Root, "Unity/Assets/Scripts/Loader/Plugins/HybridCLR/Generated/link.xml");

            string settingsContent = File.ReadAllText(settingsPath);
            string linkXmlContent = File.ReadAllText(linkXmlPath);

            var errors = new List<string>();
            errors.AddRange(FindRetiredAssemblyRefs(settingsContent, "HybridCLRSettings.asset"));
            errors.AddRange(FindRetiredAssemblyRefs(linkXmlContent, "link.xml"));

            // Verify every hotUpdateAssemblies entry matches an existing .asmdef name in Unity/Assets
            var existingAsmdefNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string asmdefPath in Directory.EnumerateFiles(Path.Combine(Root, "Unity/Assets"), "*.asmdef", SearchOption.AllDirectories))
            {
                if (IsEditorOrIgnoredPath(asmdefPath, Path.Combine(Root, "Unity/Assets")))
                {
                    continue;
                }

                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(asmdefPath));
                if (doc.RootElement.TryGetProperty("name", out JsonElement nameProp))
                {
                    string name = nameProp.GetString();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        existingAsmdefNames.Add(name);
                    }
                }
            }

            string[] lines = settingsContent.Replace("\r\n", "\n").Split('\n');
            bool inHotUpdateList = false;
            foreach (string line in lines)
            {
                if (line.TrimStart().StartsWith("hotUpdateAssemblies:", StringComparison.Ordinal))
                {
                    inHotUpdateList = true;
                    continue;
                }

                if (inHotUpdateList)
                {
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("- ", StringComparison.Ordinal))
                    {
                        string asmName = trimmed.Substring(2).Trim();
                        if (!existingAsmdefNames.Contains(asmName))
                        {
                            errors.Add(
                                $"HybridCLRSettings.asset hotUpdateAssemblies references missing .asmdef '{asmName}'. " +
                                "Why: 热更程序集配置指向不存在的 .asmdef 会导致 HybridCLR 热更打包与加载失败。 " +
                                $"Fix: 从 Unity/ProjectSettings/HybridCLRSettings.asset 中删除 '{asmName}' 或修正为实际存在的 .asmdef 名称。");
                        }
                    }
                    else
                    {
                        inHotUpdateList = false;
                    }
                }
            }

            if (errors.Count > 0)
            {
                Assert.Fail(
                    "HybridCLR configuration or link.xml references retired or missing assemblies." + Environment.NewLine +
                    "Why: 残留已删除或不存在的程序集会导致 HybridCLR 热更生成与 IL2CPP 代码裁剪失败。" + Environment.NewLine +
                    "Fix: 从 Unity/ProjectSettings/HybridCLRSettings.asset 与 Unity/Assets/Scripts/Loader/Plugins/HybridCLR/Generated/link.xml 中删除已移除程序集名，并重新运行 HybridCLR/Generate/All。" +
                    Environment.NewLine + string.Join(Environment.NewLine, errors.Select(e => "  " + e)));
            }
        }

        [Test]
        public void Proof_UnguardedUnityEditorUsingInRuntime_IsDetected()
        {
            // Exact replay of commit 2a4f4d08 (UIBindFactory.cs leaked UnityEditor.PackageManager.UI)
            const string badRuntime = @"
using UnityEditor.PackageManager.UI;
namespace ET { public class Sample {} }
";
            List<string> badViolations = CheckRuntimeSourceForPlayerBuild("Runtime/Sample.cs", badRuntime, new DateTime(2026, 12, 19));
            Assert.That(badViolations, Is.Not.Empty, "Expected unguarded using UnityEditor.* to fail player-build hygiene check.");
            Assert.That(badViolations.All(v => v.Contains("Why:") && v.Contains("Fix:")), Is.True, "Expected player-build violations to include Why: and Fix: guidance.");

            const string goodRuntime = @"
#if UNITY_EDITOR
using UnityEditor.PackageManager.UI;
#endif
namespace ET { public class Sample {} }
";
            List<string> goodViolations = CheckRuntimeSourceForPlayerBuild("Runtime/Sample.cs", goodRuntime, new DateTime(2026, 12, 19));
            Assert.That(goodViolations, Is.Empty, "Expected #if UNITY_EDITOR guarded using to pass.");
        }

        [Test]
        [Category("Code")]
        public void Proof_UnguardedUnityEditorUsingAliasInRuntime_IsDetected()
        {
            const string badRuntime = "using E = UnityEditor; class Bad { void F() { E.AssetDatabase.Refresh(); } }";
            List<string> violations = CheckRuntimeSourceForPlayerBuild("Runtime/BadAlias.cs", badRuntime, new DateTime(2026, 12, 19));
            Assert.That(violations, Is.Not.Empty, "Expected unguarded using alias for UnityEditor to fail player-build hygiene check.");
            Assert.That(violations.All(v => v.Contains("Why:") && v.Contains("Fix:")), Is.True,
                "Expected player-build violations to include Why: and Fix: guidance.");
        }

        [Test]
        public void Proof_UnguardedUnityEditorMemberAccessInRuntime_IsDetected()
        {
            const string badRuntime = @"
namespace ET
{
    public static class BadLoader
    {
        public static void Save() => UnityEditor.AssetDatabase.Refresh();
    }
}";
            List<string> violations = CheckRuntimeSourceForPlayerBuild("Runtime/BadLoader.cs", badRuntime, new DateTime(2026, 12, 19));
            Assert.That(violations, Is.Not.Empty, "Expected unguarded UnityEditor.* member access to fail.");
        }

        [Test]
        public void Proof_ExpiredExceptionComment_IsRejected()
        {
            const string expired = @"
using UnityEditor; // correct-allow: editor-in-runtime | reason: temp bridge | expires: 2026-01-01 | approved: alice
namespace ET { public class Sample {} }
";
            List<string> violations = CheckRuntimeSourceForPlayerBuild("Runtime/Sample.cs", expired, new DateTime(2026, 12, 19));
            Assert.That(violations.Any(v => v.Contains("Expired correct-allow")), Is.True, "Expected expired exception comment to fail.");
            Assert.That(violations.All(v => v.Contains("Why:") && v.Contains("Fix:")), Is.True, "Expected expired exception error to include Why: and Fix: guidance.");
        }

        [Test]
        public void Proof_RetiredAssemblyInHybridClrXml_IsDetected()
        {
            const string staleLinkXml = "<linker><assembly fullname=\"Unity.Model\"></assembly></linker>";
            List<string> hits = FindRetiredAssemblyRefs(staleLinkXml, "link.xml");
            Assert.That(hits, Is.Not.Empty, "Expected retired Unity.Model reference in link.xml to fail.");
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True, "Expected retired assembly error to include Why: and Fix: guidance.");
        }

        [Test]
        public void Proof_UnguardedYooAssetHybridClrAndGlobalUnityEditor_AreDetected()
        {
            DateTime today = new DateTime(2026, 12, 19);
            string[] badCases =
            {
                "using YooAsset.Editor;\nnamespace ET { public class Bad {} }",
                "using HybridCLR.Editor.Settings;\nnamespace ET { public class Bad {} }",
                "using global::UnityEditor;\nnamespace ET { public class Bad {} }",
                "using global::UnityEditorInternal;\nnamespace ET { public class Bad {} }",
                "namespace ET { public static class Bad { public static void Run() => global::UnityEditor.AssetDatabase.Refresh(); } }",
                "namespace ET { public static class Bad { public static void Run() => global::UnityEditorInternal.InternalEditorUtility.RepaintAllViews(); } }",
                "namespace ET { public class Bad { public YooAsset.Editor.AssetBundleBuilder Builder; } }",
                "namespace ET { public class Bad { public HybridCLR.Editor.Settings.HybridCLRSettings Settings; } }",
                "namespace ET { public static class Bad { public static string Name() => nameof(global::UnityEditor); } }",
            };

            foreach (string badSource in badCases)
            {
                List<string> violations = CheckRuntimeSourceForPlayerBuild("Runtime/Bad.cs", badSource, today);
                Assert.That(violations, Is.Not.Empty, $"Expected player-build violation for:\n{badSource}");
                Assert.That(violations.All(v => v.Contains("Why:") && v.Contains("Fix:")), Is.True,
                    $"Expected Why: and Fix: in violations for:\n{badSource}");
            }

            const string guardedSource = @"
#if UNITY_EDITOR
using YooAsset.Editor;
using HybridCLR.Editor;
using global::UnityEditor;
using global::UnityEditorInternal;
#endif
namespace ET { public class Safe {} }
";
            Assert.That(CheckRuntimeSourceForPlayerBuild("Runtime/Safe.cs", guardedSource, today), Is.Empty);
        }

        [Test]
        public void Proof_RuntimeAsmdefViolations_AreDetected()
        {
            const string editorRefAsmdef = @"{
                ""name"": ""Unity.Game"",
                ""references"": [""Unity.Core"", ""YooAsset.Editor"", ""Unity.Editor""],
                ""includePlatforms"": [],
                ""excludePlatforms"": [],
                ""precompiledReferences"": [],
                ""defineConstraints"": []
            }";
            List<string> editorRefHits = CheckRuntimeAsmdef("Unity/Assets/Scripts/Game/Unity.Game.asmdef", editorRefAsmdef);
            Assert.That(editorRefHits.Any(v => v.Contains("YooAsset.Editor") && v.Contains("Unity.Editor")), Is.True);
            Assert.That(editorRefHits.All(v => v.Contains("Why:") && v.Contains("Fix:")), Is.True);

            const string blankPrecompiledAsmdef = @"{
                ""name"": ""Unity.Game"",
                ""references"": [""Unity.Core""],
                ""includePlatforms"": [],
                ""excludePlatforms"": [],
                ""precompiledReferences"": [""""],
                ""defineConstraints"": []
            }";
            List<string> blankHits = CheckRuntimeAsmdef("Unity/Assets/Scripts/Game/Unity.Game.asmdef", blankPrecompiledAsmdef);
            Assert.That(blankHits.Any(v => v.Contains("precompiledReferences")), Is.True);
            Assert.That(blankHits.All(v => v.Contains("Why:") && v.Contains("Fix:")), Is.True);

            const string missingIosPlatformAsmdef = @"{
                ""name"": ""Unity.Game"",
                ""references"": [""Unity.Core""],
                ""includePlatforms"": [""Android""],
                ""excludePlatforms"": [],
                ""precompiledReferences"": [],
                ""defineConstraints"": []
            }";
            List<string> missingMobileHits = CheckRuntimeAsmdef("Unity/Assets/Scripts/Game/Unity.Game.asmdef", missingIosPlatformAsmdef);
            Assert.That(missingMobileHits.Any(v => v.Contains("includePlatforms")), Is.True);
            Assert.That(missingMobileHits.All(v => v.Contains("Why:") && v.Contains("Fix:")), Is.True);

            const string validAllPlatformsAsmdef = @"{
                ""name"": ""Unity.Game"",
                ""references"": [""Unity.Core"", ""YooAsset"", ""HybridCLR.Runtime""],
                ""includePlatforms"": [],
                ""excludePlatforms"": [],
                ""precompiledReferences"": [],
                ""defineConstraints"": []
            }";
            Assert.That(CheckRuntimeAsmdef("Unity/Assets/Scripts/Game/Unity.Game.asmdef", validAllPlatformsAsmdef), Is.Empty);

            const string validMobilePlatformsAsmdef = @"{
                ""name"": ""Unity.Game"",
                ""references"": [""Unity.Core""],
                ""includePlatforms"": [""Android"", ""iOS""],
                ""excludePlatforms"": [],
                ""precompiledReferences"": [],
                ""defineConstraints"": []
            }";
            Assert.That(CheckRuntimeAsmdef("Unity/Assets/Scripts/Game/Unity.Game.asmdef", validMobilePlatformsAsmdef), Is.Empty);
        }

        [Test]
        public void Proof_TestHooksInPlayerBuild_AreDetectedAndRespectGuardsAndAllow()
        {
            DateTime today = new DateTime(2026, 12, 19);
            const string badSource = @"
namespace ET
{
    public class HelperForTest {}
    public enum SimulatedMode { Default = 0, ForcedWin = 1 }
    public delegate void ForcedCallback();

    public sealed class GameplayService
    {
        public int SimulatedLatencyMs;
        public bool ForcedDrop { get; set; }
        public event System.Action SimulatedTick;
        public void ResetStateForTest() {}

        // correct-allow: test-hook-in-player | reason: approved qa hook | expires: 2026-12-31 | approved: alice
        public void AllowedHookForTest() {}

        public int ForcedAllowedSameLine; // correct-allow: test-hook-in-player | reason: approved qa hook | expires: 2026-12-31 | approved: alice

        // correct-allow: test-hook-in-player | reason: expired hook | expires: 2026-01-01 | approved: alice
        public void ExpiredHookForTest() {}
    }
}";
            List<string> hits = CheckGameSourceForTestHooksInPlayerBuild("Unity/Assets/Scripts/Game/Gameplay/GameplayService.cs", badSource, today);
            Assert.That(hits.Any(h => h.Contains("HelperForTest")), Is.True);
            Assert.That(hits.Any(h => h.Contains("SimulatedMode")), Is.True);
            Assert.That(hits.Any(h => h.Contains("ForcedWin")), Is.True);
            Assert.That(hits.Any(h => h.Contains("ForcedCallback")), Is.True);
            Assert.That(hits.Any(h => h.Contains("SimulatedLatencyMs")), Is.True);
            Assert.That(hits.Any(h => h.Contains("ForcedDrop")), Is.True);
            Assert.That(hits.Any(h => h.Contains("SimulatedTick")), Is.True);
            Assert.That(hits.Any(h => h.Contains("ResetStateForTest")), Is.True);
            Assert.That(hits.Any(h => h.Contains("ExpiredHookForTest")), Is.True);
            Assert.That(hits.Any(h => h.Contains("Expired correct-allow")), Is.True);
            Assert.That(hits.Any(h => h.Contains("AllowedHookForTest") || h.Contains("ForcedAllowedSameLine")), Is.False,
                "Valid unexpired correct-allow: test-hook-in-player must suppress violations.");
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True,
                "Every test-hook violation must include Why: and Fix: guidance.");

            const string goodSource = @"
namespace ET
{
    public sealed class GameplayService
    {
        public void ForceUpdate() {}
        public void SimulateStep() {}
        public string FormatText() => string.Empty;

#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
        public class InternalFixtureForTest {}
        public int SimulatedClock;
        public bool ForcedSuccess { get; set; }
        public void ResetForTest() {}
#endif
#if UNITY_EDITOR
        public void EditorOnlyForTest() {}
#endif
#if UNITY_INCLUDE_TESTS
        public void TestOnlySimulated() {}
#endif
    }
}";
            List<string> goodHits = CheckGameSourceForTestHooksInPlayerBuild("Unity/Assets/Scripts/Game/Gameplay/GameplayService.cs", goodSource, today);
            Assert.That(goodHits, Is.Empty,
                "Normal names and #if UNITY_EDITOR / #if UNITY_INCLUDE_TESTS guarded test hooks must pass: " + string.Join(" | ", goodHits));
        }
    }
}
