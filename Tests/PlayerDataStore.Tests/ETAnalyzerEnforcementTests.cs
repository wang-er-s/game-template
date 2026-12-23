using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Linq;
using ET.Generator;
using AnalyzerDiagnosticIds = ET.Analyzer.DiagnosticIds;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public sealed class ETAnalyzerEnforcementTests
    {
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

        private const string UnityCoreAssemblyName = "Unity.Core";
        private const string UnityGameAssemblyName = "Unity.Game";

        private static ImmutableArray<DiagnosticAnalyzer> LoadEnabledShareAnalyzers()
        {
            Assembly analyzerAssembly = typeof(ET.Analyzer.StaticFieldDeclarationAnalyzer).Assembly;
            return analyzerAssembly
                .GetTypes()
                .Where(t => !t.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(t))
                .Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t))
                .Where(a => a.SupportedDiagnostics.Any(d => d.IsEnabledByDefault))
                .ToImmutableArray();
        }

        private static readonly Lazy<ImmutableArray<MetadataReference>> CachedMetadataReferences =
            new Lazy<ImmutableArray<MetadataReference>>(() => CreateMetadataReferences().ToImmutableArray());

        private static List<MetadataReference> CreateMetadataReferences()
        {
            string trustedAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty;
            var refs = new List<MetadataReference>();
            foreach (string path in trustedAssemblies.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    continue;
                }

                string fileName = Path.GetFileName(path);
                if (fileName.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
                    || fileName.Equals("netstandard.dll", StringComparison.OrdinalIgnoreCase)
                    || fileName.Equals("mscorlib.dll", StringComparison.OrdinalIgnoreCase))
                {
                    refs.Add(MetadataReference.CreateFromFile(path));
                }
            }

            return refs;
        }

        private const string MinimalEtCoreStub = @"
using System;
using System.Runtime.CompilerServices;
namespace ET
{
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public class StaticFieldAttribute : Attribute {}
    public abstract class Entity : IDisposable
    {
        public bool IsDisposed { get; }
        public void Dispose() {}
    }
    public struct EntityRef<T> where T : Entity
    {
        public static implicit operator EntityRef<T>(T t) => default;
        public static implicit operator T(EntityRef<T> r) => default;
    }
    [AsyncMethodBuilder(typeof(ETTaskMethodBuilder))]
    public struct ETTask
    {
        public static ETTask CompletedTask => default;
        public ETTaskAwaiter GetAwaiter() => default;
    }
    [AsyncMethodBuilder(typeof(ETTaskMethodBuilder<>))]
    public struct ETTask<T>
    {
        public ETTaskAwaiter<T> GetAwaiter() => default;
    }
    public struct ETTaskAwaiter : INotifyCompletion
    {
        public bool IsCompleted => true;
        public void OnCompleted(Action continuation) {}
        public void GetResult() {}
    }
    public struct ETTaskAwaiter<T> : INotifyCompletion
    {
        public bool IsCompleted => true;
        public void OnCompleted(Action continuation) {}
        public T GetResult() => default;
    }
    public struct ETTaskMethodBuilder
    {
        public static ETTaskMethodBuilder Create() => default;
        public ETTask Task => default;
        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine {}
        public void SetStateMachine(IAsyncStateMachine stateMachine) {}
        public void SetResult() {}
        public void SetException(Exception exception) {}
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine) where TAwaiter : INotifyCompletion where TStateMachine : IAsyncStateMachine {}
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine) where TAwaiter : ICriticalNotifyCompletion where TStateMachine : IAsyncStateMachine {}
    }
    public struct ETTaskMethodBuilder<T>
    {
        public static ETTaskMethodBuilder<T> Create() => default;
        public ETTask<T> Task => default;
        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine {}
        public void SetStateMachine(IAsyncStateMachine stateMachine) {}
        public void SetResult(T result) {}
        public void SetException(Exception exception) {}
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine) where TAwaiter : INotifyCompletion where TStateMachine : IAsyncStateMachine {}
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine) where TAwaiter : ICriticalNotifyCompletion where TStateMachine : IAsyncStateMachine {}
    }
}
";

        private static Task<ImmutableArray<Diagnostic>> RunShareAnalyzersOnSyntheticUnityGameAsync(string sourceCode)
        {
            return RunShareAnalyzersOnSyntheticUnityGameAsync(("Subject.cs", sourceCode));
        }

        private static Task<ImmutableArray<Diagnostic>> RunShareAnalyzersOnSyntheticUnityGameAsync(
            params (string Path, string Source)[] files)
        {
            return RunShareAnalyzersOnSyntheticUnityGameAsync(null, files);
        }

        private static async Task<ImmutableArray<Diagnostic>> RunShareAnalyzersOnSyntheticUnityGameAsync(
            IEnumerable<MetadataReference> extraReferences,
            params (string Path, string Source)[] files)
        {
            var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            var trees = new List<SyntaxTree>(files.Length + 1)
            {
                CSharpSyntaxTree.ParseText(MinimalEtCoreStub, parseOptions, "Stub.cs"),
            };

            foreach (var (path, source) in files)
            {
                trees.Add(CSharpSyntaxTree.ParseText(source, parseOptions, path));
            }

            IEnumerable<MetadataReference> references = extraReferences == null
                ? CachedMetadataReferences.Value
                : CachedMetadataReferences.Value.Concat(extraReferences);

            var compilation = CSharpCompilation.Create(
                UnityGameAssemblyName,
                trees,
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            ImmutableArray<DiagnosticAnalyzer> analyzers = LoadEnabledShareAnalyzers();
            var withAnalyzers = compilation.WithAnalyzers(analyzers);
            return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
        }

        private static MetadataReference CompileInMemoryAssemblyReference(string assemblyName, string sourceCode)
        {
            var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            var compilation = CSharpCompilation.Create(
                assemblyName,
                new[] { CSharpSyntaxTree.ParseText(sourceCode, parseOptions, assemblyName + ".cs") },
                CachedMetadataReferences.Value,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            using var ms = new MemoryStream();
            var emit = compilation.Emit(ms);
            Assert.That(emit.Success, Is.True, $"Failed to compile synthetic assembly {assemblyName}: {string.Join("\n", emit.Diagnostics)}");
            return MetadataReference.CreateFromImage(ms.ToArray());
        }

        [Test]
        public async Task LinkedUnityGameSources_PassAllEnabledShareAnalyzers()
        {
            string testDir = Path.Combine(Root, "Tests", "PlayerDataStore.Tests");
            string csprojPath = Path.Combine(testDir, "PlayerDataStore.Tests.csproj");
            XDocument doc = XDocument.Load(csprojPath);

            static List<string> ExpandCsprojGlob(string baseDirForRel, string pattern)
            {
                var matched = new List<string>();
                if (pattern.Contains("**"))
                {
                    int starIdx = pattern.IndexOf("**", StringComparison.Ordinal);
                    string baseRel = pattern.Substring(0, starIdx);
                    string searchPattern = Path.GetFileName(pattern);
                    if (string.IsNullOrEmpty(searchPattern)) searchPattern = "*.cs";
                    string baseDir = Path.GetFullPath(Path.Combine(baseDirForRel, baseRel));
                    if (Directory.Exists(baseDir))
                    {
                        matched.AddRange(Directory.GetFiles(baseDir, searchPattern, SearchOption.AllDirectories));
                    }
                }
                else if (pattern.Contains("*"))
                {
                    string dirRel = Path.GetDirectoryName(pattern);
                    string searchPattern = Path.GetFileName(pattern);
                    string fullDir = Path.GetFullPath(Path.Combine(baseDirForRel, dirRel));
                    if (Directory.Exists(fullDir))
                    {
                        matched.AddRange(Directory.GetFiles(fullDir, searchPattern, SearchOption.TopDirectoryOnly));
                    }
                }
                else
                {
                    matched.Add(Path.GetFullPath(Path.Combine(baseDirForRel, pattern)));
                }
                return matched;
            }

            var unityFiles = new List<string>();
            foreach (XElement compile in doc.Descendants().Where(e => e.Name.LocalName == "Compile"))
            {
                string include = compile.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(include) || !include.StartsWith("..\\..\\Unity\\", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                List<string> included = ExpandCsprojGlob(testDir, include);
                string excludeAttr = compile.Attribute("Exclude")?.Value;
                if (!string.IsNullOrWhiteSpace(excludeAttr))
                {
                    var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string rawEx in excludeAttr.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        foreach (string exPath in ExpandCsprojGlob(testDir, rawEx.Trim()))
                        {
                            excluded.Add(exPath);
                        }
                    }

                    included.RemoveAll(f => excluded.Contains(f));
                }

                unityFiles.AddRange(included);
            }

            string[] stubFiles =
            {
                Path.Combine(testDir, "Stage3AStubs.cs"),
                Path.Combine(testDir, "Stage3BStubs.cs"),
                Path.Combine(testDir, "Stage4AStubs.cs"),
            };

            var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            var trees = new List<SyntaxTree>();
            var unityFileSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string gameRoot = Path.GetFullPath(Path.Combine(Root, "Unity/Assets/Scripts/Game")) + Path.DirectorySeparatorChar;
            string coreRoot = Path.GetFullPath(Path.Combine(Root, "Unity/Assets/Scripts/Core")) + Path.DirectorySeparatorChar;

            foreach (string file in unityFiles.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (file.StartsWith(gameRoot, StringComparison.OrdinalIgnoreCase)
                    || file.StartsWith(coreRoot, StringComparison.OrdinalIgnoreCase))
                {
                    unityFileSet.Add(file);
                }

                trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(file), parseOptions, file));
            }

            foreach (string stub in stubFiles)
            {
                trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(stub), parseOptions, stub));
            }

            Compilation compilation = CSharpCompilation.Create(
                UnityGameAssemblyName,
                trees,
                CreateMetadataReferences(),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            // Run Share.SourceGenerator first so generated partial members exist before analyzers inspect Unity.Game
            ISourceGenerator[] generators =
            {
                new SaveDocumentGenerator(),
                new ModuleDataGetSetGenerator(),
            };
            CSharpGeneratorDriver.Create(generators, parseOptions: parseOptions)
                .RunGeneratorsAndUpdateCompilation(compilation, out Compilation updatedCompilation, out _);

            ImmutableArray<DiagnosticAnalyzer> analyzers = LoadEnabledShareAnalyzers();
            var withAnalyzers = updatedCompilation.WithAnalyzers(analyzers);
            ImmutableArray<Diagnostic> diagnostics = await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);

            List<Diagnostic> errors = diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Where(d =>
                {
                    string path = d.Location.SourceTree?.FilePath;
                    return string.IsNullOrEmpty(path) || unityFileSet.Contains(path);
                })
                .ToList();

            if (errors.Count > 0)
            {
                string summary = string.Join(Environment.NewLine, errors.Select(d =>
                {
                    FileLinePositionSpan span = d.Location.GetLineSpan();
                    string loc = string.IsNullOrEmpty(span.Path)
                        ? "<compilation>"
                        : $"{Path.GetRelativePath(Root, span.Path)}:{span.StartLinePosition.Line + 1}";
                    return $"  [{d.Id}] {loc} - {d.GetMessage()}";
                }));

                Assert.Fail(
                    "Share.Analyzer reported Unity.Game violations offline." + Environment.NewLine +
                    "Why: Unity 编译会启用 Share.Analyzer.dll，下列 ET Roslyn 分析器错误会直接阻断 Unity 编译，并可能引发热更残留或 Entity 生命周期缺陷。" + Environment.NewLine +
                    "Fix: 按诊断码修复（参考 .trellis/spec/framework/core-contracts.md）：" + Environment.NewLine +
                    "  - ET0015: 静态字段添加 [StaticField]（供热更重载清理）" + Environment.NewLine +
                    "  - ET0002: 禁止在实体类外部直接访问实体字段，改用方法/属性封装或按 ET System 约定访问" + Environment.NewLine +
                    "  - ET0020: Entity 成员字段持有实体改用 EntityRef<T> 并判空" + Environment.NewLine +
                    "  - ET0010: Entity 禁止声明委托字段，改用接口或事件" + Environment.NewLine +
                    "  - ET0021: 禁止 async void；统一改返回 async ETTask（调用方 await，即发即忘调用处使用 .NoContext()）" + Environment.NewLine +
                    "  - ET0022: Entity 异步方法跨 await 后禁止直接访问 this/self，须在 await 前存 EntityRef<T> 并在恢复后解包判空" + Environment.NewLine +
                    summary);
            }
        }

        [Test]
        public async Task AllUnityGameAndCoreSources_PassShareAnalyzersOffline()
        {
            string coreRoot = Path.GetFullPath(Path.Combine(Root, "Unity", "Assets", "Scripts", "Core"));
            string gameRoot = Path.GetFullPath(Path.Combine(Root, "Unity", "Assets", "Scripts", "Game"));
            string thirdPartyRoot = Path.GetFullPath(Path.Combine(Root, "Unity", "Assets", "Scripts", "ThirdParty"));

            Assert.That(Directory.Exists(coreRoot), Is.True, $"Core scripts directory not found: {coreRoot}");
            Assert.That(Directory.Exists(gameRoot), Is.True, $"Game scripts directory not found: {gameRoot}");

            string[] coreFiles = Directory.GetFiles(coreRoot, "*.cs", SearchOption.AllDirectories);
            string[] gameFiles = Directory.GetFiles(gameRoot, "*.cs", SearchOption.AllDirectories);
            string[] thirdPartyFiles = Directory.Exists(thirdPartyRoot)
                ? Directory.GetFiles(thirdPartyRoot, "*.cs", SearchOption.AllDirectories)
                : Array.Empty<string>();

            Assert.That(coreFiles.Length, Is.GreaterThan(0), "Expected Unity/Assets/Scripts/Core to contain C# sources.");
            Assert.That(gameFiles.Length, Is.GreaterThan(0), "Expected Unity/Assets/Scripts/Game to contain C# sources.");

            // Compile with UNITY_5_3_OR_NEWER and UNITY_EDITOR so editor-guarded static properties and Unity runtime paths are also verified offline.
            var parseOptions = new CSharpParseOptions(
                LanguageVersion.CSharp9,
                preprocessorSymbols: new[] { "UNITY_5_3_OR_NEWER", "UNITY_EDITOR" });

            var baseRefs = new List<MetadataReference>(CachedMetadataReferences.Value);
            var compilationOptions = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true);

            var thirdPartyTrees = thirdPartyFiles
                .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parseOptions, f))
                .ToList();
            var thirdPartyCompilation = CSharpCompilation.Create("Unity.ThirdParty", thirdPartyTrees, baseRefs, compilationOptions);

            var coreRefs = new List<MetadataReference>(baseRefs) { thirdPartyCompilation.ToMetadataReference() };
            var coreTrees = coreFiles
                .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parseOptions, f))
                .ToList();
            var coreCompilation = CSharpCompilation.Create(UnityCoreAssemblyName, coreTrees, coreRefs, compilationOptions);

            var gameRefs = new List<MetadataReference>(coreRefs) { coreCompilation.ToMetadataReference() };
            var gameTrees = gameFiles
                .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parseOptions, f))
                .ToList();
            Compilation gameCompilation = CSharpCompilation.Create(UnityGameAssemblyName, gameTrees, gameRefs, compilationOptions);

            Assert.That(gameCompilation.SyntaxTrees.Count(), Is.EqualTo(gameFiles.Length),
                "Offline full-Game Share.Analyzer scan must include every .cs file under Unity/Assets/Scripts/Game/.");

            ISourceGenerator[] generators =
            {
                new SaveDocumentGenerator(),
                new ModuleDataGetSetGenerator(),
            };
            CSharpGeneratorDriver.Create(generators, parseOptions: parseOptions)
                .RunGeneratorsAndUpdateCompilation(gameCompilation, out Compilation updatedGameCompilation, out _);

            ImmutableArray<DiagnosticAnalyzer> analyzers = LoadEnabledShareAnalyzers();
            HashSet<string> supportedIds = analyzers
                .SelectMany(a => a.SupportedDiagnostics)
                .Select(d => d.Id)
                .ToHashSet(StringComparer.Ordinal);
            Assert.That(supportedIds, Does.Contain(AnalyzerDiagnosticIds.UIPanelSaveWriteAnalyzerRuleId),
                "Expected ET0034 (UIPanelSaveWriteAnalyzer) to be loaded and enabled.");
            Assert.That(supportedIds, Does.Contain(AnalyzerDiagnosticIds.FrameworkBusinessDependencyAnalyzerRuleId),
                "Expected ET0035 (FrameworkBusinessDependencyAnalyzer) to be loaded and enabled.");
            Assert.That(supportedIds, Does.Contain(AnalyzerDiagnosticIds.ModuleAudioUiBoundaryAnalyzerRuleId),
                "Expected ET0036 (ModuleAudioUiBoundaryAnalyzer) to be loaded and enabled.");
            Assert.That(supportedIds, Does.Contain(AnalyzerDiagnosticIds.ResourceLoaderBoundaryAnalyzerRuleId),
                "Expected ET0037 (ResourceLoaderBoundaryAnalyzer) to be loaded and enabled.");

            var coreDiagnostics = await coreCompilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
            var gameDiagnostics = await updatedGameCompilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);

            List<Diagnostic> errors = coreDiagnostics
                .Concat(gameDiagnostics)
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .ToList();

            if (errors.Count > 0)
            {
                string summary = string.Join(Environment.NewLine, errors.Select(d =>
                {
                    FileLinePositionSpan span = d.Location.GetLineSpan();
                    string loc = string.IsNullOrEmpty(span.Path)
                        ? "<compilation>"
                        : $"{Path.GetRelativePath(Root, span.Path)}:{span.StartLinePosition.Line + 1}";
                    return $"  [{d.Id}] {loc} - {d.GetMessage()}";
                }));

                Assert.Fail(
                    $"Offline Share.Analyzer full scan ({gameFiles.Length} Game files, {coreFiles.Length} Core files) reported violations." + Environment.NewLine +
                    "Why: 离线全量扫描覆盖全部 Unity/Assets/Scripts/Game 与 Core 源码（无需向 .csproj 手动 link 文件），下列 ET 分析器错误在 Unity 编译中同样会报错或埋下热更/Entity 生命周期隐患。" + Environment.NewLine +
                    "Fix: 按各诊断码给出的 Why/Fix 提示修复对应源码。" + Environment.NewLine +
                    summary);
            }
        }

        [Test]
        public async Task Proof_MissingStaticFieldAttribute_FailsWithET0015()
        {
            const string code = @"
using System.Collections.Generic;
namespace ET
{
    public static class BadHolder
    {
        private static int missingField = 1;
        public static string MissingAutoPropPrivateSet { get; private set; }
        public static int MissingAutoPropGetSet { get; set; }
        public static List<int> MissingAutoPropGetInit { get; } = new List<int>();

        public const int AllowedConst = 42;
        [StaticField]
        public static int AllowedMarkedProp { get; set; }
        [StaticField]
        private static int allowedField = 2;
        public static bool AllowedComputedExpr => allowedField > 0;
        public static int AllowedManualGet { get { return allowedField; } }
        public static int Read() => missingField;
    }
}";
            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(code);
            var et0015 = diagnostics.Where(d => d.Id == AnalyzerDiagnosticIds.StaticFieldDeclarationAnalyzerRule).ToList();
            Assert.That(et0015.Count, Is.EqualTo(4),
                $"Expected exactly 4 ET0015 diagnostics (1 field + 3 auto-properties), got: {string.Join("; ", et0015.Select(d => d.GetMessage()))}");
            Assert.That(et0015.Any(d => d.GetMessage().Contains("missingField")), Is.True);
            Assert.That(et0015.Any(d => d.GetMessage().Contains("MissingAutoPropPrivateSet")), Is.True);
            Assert.That(et0015.Any(d => d.GetMessage().Contains("MissingAutoPropGetSet")), Is.True);
            Assert.That(et0015.Any(d => d.GetMessage().Contains("MissingAutoPropGetInit")), Is.True);
            Assert.That(et0015.Any(d => d.GetMessage().Contains("Allowed")), Is.False,
                "Computed properties, consts, and [StaticField]-marked members must never trigger ET0015.");
        }

        [Test]
        public async Task Proof_StaticReadOnlyDeeplyImmutableCollections_ET0015()
        {
            const string code = @"
using System.Collections.Generic;
using System.Collections.Immutable;

namespace ET
{
    public readonly struct ImmutableReadonlyStruct
    {
        public readonly int Id;
        public readonly string Name;

        public ImmutableReadonlyStruct(int id, string name)
        {
            this.Id = id;
            this.Name = name;
        }
    }

    public sealed class MutableClass
    {
        public int Value;
    }

    public static class StaticCollectionHolder
    {
        // Allowed: static readonly deeply immutable collections
        private static readonly ImmutableArray<int> AllowedIntArray = ImmutableArray.Create(1, 2, 3);
        private static readonly ImmutableArray<ImmutableReadonlyStruct> AllowedStructArray = ImmutableArray<ImmutableReadonlyStruct>.Empty;
        private static readonly ImmutableDictionary<string, int> AllowedDict = ImmutableDictionary<string, int>.Empty;

        // Disallowed: mutable / shallow-readonly / non-readonly static collections
        private static readonly IReadOnlyList<int> BadReadOnlyList = new List<int>();
        private static readonly int[] BadIntArray = new[] { 1, 2 };
        private static readonly ImmutableArray<MutableClass> BadMutableElementArray = ImmutableArray<MutableClass>.Empty;
        private static ImmutableArray<int> BadNonReadonlyImmutableArray = ImmutableArray<int>.Empty;

        public static int Touch() => AllowedIntArray.Length + AllowedStructArray.Length + AllowedDict.Count
            + BadReadOnlyList.Count + BadIntArray.Length + BadMutableElementArray.Length + BadNonReadonlyImmutableArray.Length;
    }
}";
            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(code);
            var et0015 = diagnostics.Where(d => d.Id == AnalyzerDiagnosticIds.StaticFieldDeclarationAnalyzerRule).ToList();
            Assert.That(et0015.Count, Is.EqualTo(4),
                $"Expected exactly 4 ET0015 diagnostics for mutable/non-readonly collections, got: {string.Join("; ", et0015.Select(d => d.GetMessage()))}");
            Assert.That(et0015.Any(d => d.GetMessage().Contains("BadReadOnlyList")), Is.True);
            Assert.That(et0015.Any(d => d.GetMessage().Contains("BadIntArray")), Is.True);
            Assert.That(et0015.Any(d => d.GetMessage().Contains("BadMutableElementArray")), Is.True);
            Assert.That(et0015.Any(d => d.GetMessage().Contains("BadNonReadonlyImmutableArray")), Is.True);
            Assert.That(et0015.Any(d => d.GetMessage().Contains("Allowed")), Is.False,
                "Deeply immutable static readonly collections must produce zero ET0015 diagnostics.");
        }

        [Test]
        public async Task Proof_EntityAccessAcrossAwait_ET0022()
        {
            const string code = @"
namespace ET
{
    public class SampleEntity : Entity
    {
        private int count;
        private static int staticCount;

        private ETTask LoadAsync() => ETTask.CompletedTask;
        private void Touch() {}

        public async ETTask BadExplicitThis()
        {
            await this.LoadAsync();
            this.count = 1;
        }

        public async ETTask BadImplicitMember()
        {
            await LoadAsync();
            Touch();
        }

        public async ETTask BadLocalFunctionInInstance()
        {
            async ETTask Inner()
            {
                await ETTask.CompletedTask;
                this.count = 2;
            }
            await Inner();
        }

        public async ETTask BadLoopCrossIteration()
        {
            for (int i = 0; i < 3; i++)
            {
                await this.LoadAsync();
            }
        }

        public async ETTask GoodEntityRef()
        {
            EntityRef<SampleEntity> selfRef = this;
            await this.LoadAsync();
            SampleEntity self = selfRef;
            if (self == null || self.IsDisposed) return;
            self.count = 3;
            self.Touch();
        }

        public async ETTask GoodTailAwait()
        {
            await this.LoadAsync();
        }

        public async ETTask GoodStaticAccessAfterAwait()
        {
            await this.LoadAsync();
            staticCount++;
        }
    }

    public static class SampleEntitySystem
    {
        public static async ETTask BadExtensionSelf(this SampleEntity self)
        {
            await ETTask.CompletedTask;
            _ = self.IsDisposed;
        }

        public static async ETTask BadExtensionLocalFunction(this SampleEntity self)
        {
            async ETTask WaitTimeout()
            {
                await ETTask.CompletedTask;
                _ = self.IsDisposed;
            }
            await WaitTimeout();
        }

        public static async ETTask GoodExtensionEntityRef(this SampleEntity self)
        {
            EntityRef<SampleEntity> selfRef = self;
            await ETTask.CompletedTask;
            self = selfRef;
            if (self == null || self.IsDisposed) return;
            _ = self.IsDisposed;
        }
    }

    public class NonEntityWorker
    {
        private int value;
        public async ETTask AllowedInNonEntity()
        {
            await ETTask.CompletedTask;
            this.value = 1;
        }
    }
}";
            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(code);
            var et0022 = diagnostics.Where(d => d.Id == AnalyzerDiagnosticIds.EntityAccessAcrossAwaitAnalyzerRuleId).ToList();

            string GetContainingMethodName(Diagnostic d)
            {
                SyntaxNode node = d.Location.SourceTree.GetRoot().FindNode(d.Location.SourceSpan);
                MethodDeclarationSyntax method = node.FirstAncestorOrSelf<MethodDeclarationSyntax>();
                return method?.Identifier.Text ?? "<unknown>";
            }

            var flaggedMethods = et0022.Select(GetContainingMethodName).Distinct().OrderBy(n => n).ToList();
            Assert.That(flaggedMethods, Is.EquivalentTo(
                new[]
                {
                    "BadExplicitThis",
                    "BadImplicitMember",
                    "BadLocalFunctionInInstance",
                    "BadLoopCrossIteration",
                    "BadExtensionSelf",
                    "BadExtensionLocalFunction",
                }),
                $"Unexpected ET0022 method hits: {string.Join(", ", et0022.Select(d => $"{GetContainingMethodName(d)}:{d.Location.GetLineSpan().StartLinePosition.Line + 1} ({d.GetMessage()})"))}");
            Assert.That(et0022.All(d => d.Severity == DiagnosticSeverity.Error), Is.True);
            Assert.That(et0022.All(d => d.GetMessage().Contains("Why:") && d.GetMessage().Contains("Fix:")), Is.True);
        }

        [Test]
        public async Task Proof_EntityAccessAcrossAwait_BareLocalsAndParams_ET0022()
        {
            const string code = @"
using System.Collections.Generic;

namespace ET
{
    public class Scene : Entity
    {
        public T GetComponent<T>() where T : Entity => default;
    }

    public class SampleComp : Entity
    {
        public void Touch() {}
        public void Apply(int v) {}
        public ETTask LoadAsync() => ETTask.CompletedTask;
    }

    public static class BareEntityFlowTests
    {
        private static ETTask<int> LoadIntAsync() => default;
        private static ETTask<SampleComp> LoadCompAsync() => default;
        private static void ConsumeBare(SampleComp comp) {}
        private static void ConsumeRef(EntityRef<SampleComp> compRef) {}

        public static async ETTask BadSceneParamAcrossAwait(Scene scene)
        {
            await ETTask.CompletedTask;
            _ = scene.GetComponent<SampleComp>();
        }

        public static async ETTask BadBareLocalAcrossAwait(Scene scene)
        {
            SampleComp comp = scene.GetComponent<SampleComp>();
            await ETTask.CompletedTask;
            comp.Touch();
        }

        public static async ETTask BadBareLocalPassedToMethod(Scene scene)
        {
            SampleComp comp = scene.GetComponent<SampleComp>();
            await ETTask.CompletedTask;
            ConsumeBare(comp);
        }

        public static async ETTask BadCaptureEntityRefAfterAwait(Scene scene)
        {
            SampleComp comp = scene.GetComponent<SampleComp>();
            await ETTask.CompletedTask;
            EntityRef<SampleComp> lateRef = comp;
            _ = lateRef;
        }

        public static async ETTask BadIsDisposedAfterAwait(Scene scene)
        {
            SampleComp comp = scene.GetComponent<SampleComp>();
            await ETTask.CompletedTask;
            if (comp != null && !comp.IsDisposed)
            {
                return;
            }
        }

        public static async ETTask BadBareLocalAcrossLoopAwait(Scene scene)
        {
            SampleComp comp = scene.GetComponent<SampleComp>();
            for (int i = 0; i < 3; i++)
            {
                await comp.LoadAsync();
            }
        }

        public static async ETTask BadBareLocalReceiverBeforeArgAwait(Scene scene)
        {
            SampleComp comp = scene.GetComponent<SampleComp>();
            comp.Apply(await LoadIntAsync());
        }

        public static async ETTask GoodSceneParamRestoredFromRef(Scene scene)
        {
            EntityRef<Scene> sceneRef = scene;
            await ETTask.CompletedTask;
            scene = sceneRef;
            if (scene == null || scene.IsDisposed) return;
            _ = scene.GetComponent<SampleComp>();
        }

        public static async ETTask GoodFreshLocalAssignedAfterAwait(EntityRef<Scene> sceneRef)
        {
            SampleComp comp = await LoadCompAsync();
            comp.Touch();
            Scene scene = sceneRef;
            if (scene != null && !scene.IsDisposed)
            {
                _ = scene.GetComponent<SampleComp>();
            }
        }

        public static async ETTask GoodNullAndSafeRefChecks(Scene scene)
        {
            SampleComp comp = scene.GetComponent<SampleComp>();
            await ETTask.CompletedTask;
            bool isNull = comp == null || scene is null;
            bool same = object.ReferenceEquals(comp, scene);
            ConsumeRef(comp);
            _ = isNull && same;
        }

        public static async ETTask GoodForeachRebindsItem(List<SampleComp> list)
        {
            foreach (SampleComp item in list)
            {
                await item.LoadAsync();
            }
        }
    }
}";
            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(code);
            var et0022 = diagnostics.Where(d => d.Id == AnalyzerDiagnosticIds.EntityAccessAcrossAwaitAnalyzerRuleId).ToList();

            string GetContainingMethodName(Diagnostic d)
            {
                SyntaxNode node = d.Location.SourceTree.GetRoot().FindNode(d.Location.SourceSpan);
                MethodDeclarationSyntax method = node.FirstAncestorOrSelf<MethodDeclarationSyntax>();
                return method?.Identifier.Text ?? "<unknown>";
            }

            var flaggedMethods = et0022.Select(GetContainingMethodName).Distinct().OrderBy(n => n).ToList();
            Assert.That(flaggedMethods, Is.EquivalentTo(
                new[]
                {
                    "BadSceneParamAcrossAwait",
                    "BadBareLocalAcrossAwait",
                    "BadBareLocalPassedToMethod",
                    "BadCaptureEntityRefAfterAwait",
                    "BadIsDisposedAfterAwait",
                    "BadBareLocalAcrossLoopAwait",
                    "BadBareLocalReceiverBeforeArgAwait",
                }),
                $"Unexpected ET0022 bare local/param hits: {string.Join(", ", et0022.Select(d => $"{GetContainingMethodName(d)}:{d.Location.GetLineSpan().StartLinePosition.Line + 1} ({d.GetMessage()})"))}");
            Assert.That(et0022.All(d => d.Severity == DiagnosticSeverity.Error), Is.True);
            Assert.That(et0022.All(d => d.GetMessage().Contains("Why:") && d.GetMessage().Contains("Fix:")), Is.True);
        }

        [Test]
        public async Task Proof_EntityDelegateField_FailsWithET0010()
        {
            const string badCode = @"
using System;
namespace ET
{
    public class BadEntity : Entity
    {
        public Func<int> callback;
    }
}";
            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(badCode);
            Assert.That(diagnostics.Any(d => d.Id == AnalyzerDiagnosticIds.DelegateAnalyzerRuleId), Is.True,
                "Expected ET0010 for delegate field inside Entity (past mistake from 1a4145bb).");
        }

        [Test]
        public async Task Proof_AsyncVoidMethod_FailsWithET0021()
        {
            const string badCode = @"
namespace ET
{
    public class BadAsync
    {
        public async void RunBad() { await ETTask.CompletedTask; }
    }
}";
            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(badCode);
            Assert.That(diagnostics.Any(d => d.Id == AnalyzerDiagnosticIds.AsyncMethodReturnTypeAnalyzerRuleId), Is.True,
                "Expected ET0021 for async void method (past mistake in stale ui.mdc).");
        }

        private static bool IsAsyncVoid(SyntaxTokenList modifiers, TypeSyntax returnType)
        {
            return modifiers.Any(m => m.IsKind(SyntaxKind.AsyncKeyword))
                && returnType is PredefinedTypeSyntax predefined
                && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword);
        }

        private static bool HasValueReturnStatement(BlockSyntax block)
        {
            foreach (SyntaxNode node in block.DescendantNodes(n => n == block || (n is not LocalFunctionStatementSyntax && n is not AnonymousFunctionExpressionSyntax)))
            {
                if (node is ReturnStatementSyntax ret && ret.Expression != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTaskLikeTypeName(TypeSyntax typeSyntax)
        {
            string name = typeSyntax switch
            {
                GenericNameSyntax g => g.Identifier.Text,
                IdentifierNameSyntax id => id.Identifier.Text,
                QualifiedNameSyntax q => q.Right.Identifier.Text,
                _ => string.Empty,
            };

            return name is "ETTask" or "Task" or "ValueTask" or "UniTask" or "IAsyncResult";
        }

        private static bool IsSyntacticallyTaskReturningDelegateType(TypeSyntax typeSyntax)
        {
            if (typeSyntax is QualifiedNameSyntax qualified)
            {
                typeSyntax = qualified.Right;
            }

            if (typeSyntax is GenericNameSyntax generic
                && generic.Identifier.Text == "Func"
                && generic.TypeArgumentList.Arguments.Count >= 1)
            {
                TypeSyntax returnTypeArg = generic.TypeArgumentList.Arguments[generic.TypeArgumentList.Arguments.Count - 1];
                return IsTaskLikeTypeName(returnTypeArg);
            }

            return false;
        }

        private static bool IsSyntacticallyTaskReturningDelegateTarget(AnonymousFunctionExpressionSyntax anon)
        {
            SyntaxNode current = anon;
            while (current.Parent is ParenthesizedExpressionSyntax)
            {
                current = current.Parent;
            }

            SyntaxNode parent = current.Parent;
            switch (parent)
            {
                case CastExpressionSyntax cast:
                    return IsSyntacticallyTaskReturningDelegateType(cast.Type);

                case EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax varDecl } }:
                    return IsSyntacticallyTaskReturningDelegateType(varDecl.Type);

                case ArgumentSyntax { Parent: ArgumentListSyntax { Parent: ObjectCreationExpressionSyntax objCreate } }:
                    return IsSyntacticallyTaskReturningDelegateType(objCreate.Type);

                case ReturnStatementSyntax:
                case ArrowExpressionClauseSyntax:
                {
                    SyntaxNode enclosing = parent.FirstAncestorOrSelf<SyntaxNode>(
                        n => n is MethodDeclarationSyntax or LocalFunctionStatementSyntax or PropertyDeclarationSyntax);
                    TypeSyntax returnType = enclosing switch
                    {
                        MethodDeclarationSyntax m => m.ReturnType,
                        LocalFunctionStatementSyntax lf => lf.ReturnType,
                        PropertyDeclarationSyntax p => p.Type,
                        _ => null,
                    };
                    return returnType != null && IsSyntacticallyTaskReturningDelegateType(returnType);
                }

                default:
                    return false;
            }
        }

        private static bool IsAsyncVoidAnonymousFunction(AnonymousFunctionExpressionSyntax anon, Func<SemanticModel> getSemanticModel)
        {
            if (!anon.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword))
            {
                return false;
            }

            // C# forbids `return <expr>;` inside an async void delegate, so any value-returning block targets a task-returning delegate.
            if (anon.Block != null && HasValueReturnStatement(anon.Block))
            {
                return false;
            }

            SemanticModel semanticModel = getSemanticModel();
            if (semanticModel != null)
            {
                ITypeSymbol convertedType = semanticModel.GetTypeInfo(anon).ConvertedType;
                if (convertedType is INamedTypeSymbol { TypeKind: TypeKind.Delegate, DelegateInvokeMethod: IMethodSymbol invoke })
                {
                    return invoke.ReturnsVoid;
                }
            }

            if (IsSyntacticallyTaskReturningDelegateTarget(anon))
            {
                return false;
            }

            return true;
        }

        internal static List<string> FindAsyncVoidDeclarations(string filePath, string content, DateTime todayUtc)
        {
            var hits = new List<string>();
            string[] lines = content.Replace("\r\n", "\n").Split('\n');
            var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            SyntaxTree tree = CSharpSyntaxTree.ParseText(content, parseOptions, filePath);
            SyntaxNode root = tree.GetRoot();
            SemanticModel cachedSemanticModel = null;
            bool triedSemanticModel = false;

            SemanticModel GetSemanticModel()
            {
                if (!triedSemanticModel)
                {
                    triedSemanticModel = true;
                    var stubTree = CSharpSyntaxTree.ParseText(MinimalEtCoreStub, parseOptions, "Stub.cs");
                    var compilation = CSharpCompilation.Create(
                        "AsyncVoidCheck",
                        new[] { stubTree, tree },
                        CachedMetadataReferences.Value,
                        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
                    cachedSemanticModel = compilation.GetSemanticModel(tree);
                }

                return cachedSemanticModel;
            }

            void ReportWithAllowCheck(SyntaxToken asyncToken, string kind, string name)
            {
                int lineIndex = asyncToken.GetLocation().GetLineSpan().StartLinePosition.Line;
                int lineNumber = lineIndex + 1;

                int allowLineIndex = -1;
                if (lineIndex >= 0 && lineIndex < lines.Length && lines[lineIndex].Contains("correct-allow:", StringComparison.Ordinal))
                {
                    allowLineIndex = lineIndex;
                }
                else if (lineIndex > 0 && lines[lineIndex - 1].TrimStart().StartsWith("//", StringComparison.Ordinal)
                    && lines[lineIndex - 1].Contains("correct-allow:", StringComparison.Ordinal))
                {
                    allowLineIndex = lineIndex - 1;
                }

                if (allowLineIndex >= 0)
                {
                    RepoHygieneTests.TryParseAllowComment(filePath, allowLineIndex + 1, lines[allowLineIndex], todayUtc, hits, out string allowedRule, out _);
                    if (string.Equals(allowedRule, "async-void", StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }

                hits.Add(
                    $"{filePath}:{lineNumber} [async-void] - Forbidden async void {kind} '{name}'. " +
                    "Why: async void 会吞掉未捕获异常、无法被调用方 await，且脱离 ET Entity 生命周期容易在实体销毁后继续执行。 " +
                    "Fix: 统一改返回 async ETTask（调用方 await，即发即忘调用处使用 .NoContext()）；委托回调避免写 async () => { ... }，改为同步触发具名 async ETTask 方法加 .NoContext()；跨 await 使用 EntityRef<T> 判空（参考 .trellis/spec/framework/core-contracts.md）；" +
                    "确需临时豁免请加 // correct-allow: async-void | reason: <why> | expires: YYYY-MM-DD | approved: <human>");
            }

            void CheckDeclaration(SyntaxTokenList modifiers, TypeSyntax returnType, string kind, string name)
            {
                if (!IsAsyncVoid(modifiers, returnType))
                {
                    return;
                }

                ReportWithAllowCheck(modifiers.First(m => m.IsKind(SyntaxKind.AsyncKeyword)), kind, name);
            }

            foreach (SyntaxNode node in root.DescendantNodes())
            {
                if (node is MethodDeclarationSyntax method)
                {
                    CheckDeclaration(method.Modifiers, method.ReturnType, "method", method.Identifier.Text);
                }
                else if (node is LocalFunctionStatementSyntax localFunc)
                {
                    CheckDeclaration(localFunc.Modifiers, localFunc.ReturnType, "local function", localFunc.Identifier.Text);
                }
                else if (node is AnonymousFunctionExpressionSyntax anon && IsAsyncVoidAnonymousFunction(anon, GetSemanticModel))
                {
                    string kind = anon is AnonymousMethodExpressionSyntax ? "anonymous method" : "lambda";
                    string name = anon is AnonymousMethodExpressionSyntax ? "async delegate" : "async () =>";
                    ReportWithAllowCheck(anon.AsyncKeyword, kind, name);
                }
            }

            return hits;
        }

        [Test]
        public void AllUnityGameSources_HaveNoAsyncVoidMethods()
        {
            string gameRoot = Path.Combine(Root, "Unity", "Assets", "Scripts", "Game");
            Assert.That(Directory.Exists(gameRoot), Is.True, $"Game scripts directory not found: {gameRoot}");

            DateTime todayUtc = DateTime.UtcNow;
            var violations = new List<string>();
            foreach (string file in Directory.EnumerateFiles(gameRoot, "*.cs", SearchOption.AllDirectories))
            {
                string relPath = Path.GetRelativePath(Root, file);
                violations.AddRange(FindAsyncVoidDeclarations(relPath, File.ReadAllText(file), todayUtc));
            }

            if (violations.Count > 0)
            {
                Assert.Fail(
                    "Unity/Assets/Scripts/Game/ must not declare async void methods or local functions." + Environment.NewLine +
                    "Why: async void 会吞掉异常且脱离 ET Entity 生命周期，容易在对象销毁后继续执行导致崩溃或脏状态。" + Environment.NewLine +
                    "Fix: 统一改返回 async ETTask（调用方 await，即发即忘调用处使用 .NoContext()）；跨 await 用 EntityRef<T> 判空（参考 .trellis/spec/framework/core-contracts.md）；" +
                    "确需豁免请加 // correct-allow: async-void | reason: <why> | expires: YYYY-MM-DD | approved: <human>。" +
                    Environment.NewLine + string.Join(Environment.NewLine, violations.Select(v => "  " + v)));
            }
        }

        [Test]
        public void Proof_AsyncVoidSyntaxScan_DetectsMethodAndLocalFunction()
        {
            const string badCode = @"
namespace ET
{
    public class BadAsyncContainer
    {
        public async void RunBadMethod()
        {
            await ETTask.CompletedTask;
        }

        public async ETTask RunGoodMethod()
        {
            async void RunBadLocal()
            {
                await ETTask.CompletedTask;
            }

            async ETTask RunGoodLocal()
            {
                await ETTask.CompletedTask;
            }

            RunBadLocal();
            await RunGoodLocal();
        }

        public async void RunAllowedMethod() // correct-allow: async-void | reason: unity lifecycle bridge | expires: 2026-12-31 | approved: alice
        {
            await ETTask.CompletedTask;
        }
    }
}";
            List<string> hits = FindAsyncVoidDeclarations("Gameplay/BadAsyncContainer.cs", badCode, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(2), "Expected both async void method and local function to be detected while allowing ETTask and unexpired correct-allow.");
            Assert.That(hits.Any(h => h.Contains("method 'RunBadMethod'")), Is.True);
            Assert.That(hits.Any(h => h.Contains("local function 'RunBadLocal'")), Is.True);
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True, "Expected async-void violations to include Why: and Fix: guidance.");

            List<string> expiredHits = FindAsyncVoidDeclarations("Gameplay/BadAsyncContainer.cs", badCode, new DateTime(2027, 1, 1));
            Assert.That(expiredHits.Any(h => h.Contains("Expired correct-allow")), Is.True, "Expected expired correct-allow: async-void to fail.");
            Assert.That(expiredHits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True, "Expected expired correct-allow error to include Why: and Fix: guidance.");
        }

        [Test]
        public void Proof_AsyncVoidSyntaxScan_DetectsAsyncVoidLambdaAndAllowsETTaskDelegate()
        {
            const string code = @"
using System;
namespace ET
{
    public class BadLambdaContainer
    {
        private void RegisterTask(Func<ETTask> callback) {}
        private void RegisterAction(Action callback) {}

        public void Wire(dynamic btn)
        {
            btn.onClick.AddListener(async () => { await ETTask.CompletedTask; });
            Action a = async () => { await ETTask.CompletedTask; };
            Action<int> b = async x => { await ETTask.CompletedTask; };
            Action c = async delegate { await ETTask.CompletedTask; };
            RegisterAction(async () => { await ETTask.CompletedTask; });

            Func<ETTask> goodFunc = async () => { await ETTask.CompletedTask; };
            RegisterTask(async () => { await ETTask.CompletedTask; });
            var goodReturning = new UnknownCache(async () =>
            {
                await ETTask.CompletedTask;
                return 1;
            });

            btn.onClick.AddListener(async () => { await ETTask.CompletedTask; }); // correct-allow: async-void | reason: legacy button bridge | expires: 2026-12-31 | approved: alice
        }
    }
}";
            List<string> hits = FindAsyncVoidDeclarations("YIUIComponent/BadLambdaContainer.cs", code, new DateTime(2026, 6, 1));
            Assert.That(hits.Count, Is.EqualTo(5),
                $"Expected 5 async-void lambda/anonymous-method violations, got {hits.Count}: {string.Join(" | ", hits)}");
            Assert.That(hits.Count(h => h.Contains("lambda 'async () =>'")), Is.EqualTo(4));
            Assert.That(hits.Count(h => h.Contains("anonymous method 'async delegate'")), Is.EqualTo(1));
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True);

            List<string> expiredHits = FindAsyncVoidDeclarations("YIUIComponent/BadLambdaContainer.cs", code, new DateTime(2027, 1, 1));
            Assert.That(expiredHits.Any(h => h.Contains("Expired correct-allow")), Is.True,
                "Expected expired correct-allow on async lambda to fail.");
        }

        [Test]
        public async Task Proof_RawEntityFieldInEntity_FailsWithET0020()
        {
            const string badCode = @"
namespace ET
{
    public class ChildEntity : Entity {}
    public class ParentEntity : Entity
    {
        public ChildEntity rawChild;
    }
}";
            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(badCode);
            Assert.That(diagnostics.Any(d => d.Id == AnalyzerDiagnosticIds.EntityFieldDeclarationInEntityAnalyzerRuleId), Is.True,
                "Expected ET0020 for raw Entity field inside Entity (must use EntityRef<T>).");
        }

        [Test]
        public async Task Proof_AsyncVoidLambdaAndAnonymousMethod_FailsWithET0021()
        {
            const string code = @"
using System;
using System.Threading.Tasks;

namespace ET
{
    public class LambdaAsyncSample
    {
        private void Register(Action cb) { }

        public void Test()
        {
            Action badSimple = async () => { await ETTask.CompletedTask; };
            Action<int> badParam = async x => { await ETTask.CompletedTask; };
            Action badAnon = async delegate { await ETTask.CompletedTask; };
            Register(async () => { await ETTask.CompletedTask; });

            Func<ETTask> goodEtTask = async () => { await ETTask.CompletedTask; };
            Func<Task> goodTask = async () => { await Task.CompletedTask; };
            Action goodSync = () => { };
        }
    }
}";
            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(code);
            List<Diagnostic> et0021 = diagnostics
                .Where(d => d.Id == AnalyzerDiagnosticIds.AsyncMethodReturnTypeAnalyzerRuleId)
                .ToList();

            Assert.That(et0021.Count, Is.EqualTo(4),
                $"Expected 4 ET0021 diagnostics for async void lambdas/anonymous methods, got {et0021.Count}: " +
                string.Join(" | ", et0021.Select(d => $"{d.Location.GetLineSpan().StartLinePosition.Line + 1}:{d.GetMessage()}")));
        }

        [Test]
        public async Task Proof_UIPanelSaveWrite_FailsWithET0034_AndAllowsReadAndModuleMethods()
        {
            const string persistenceStubs = @"
using System;
using System.Collections.Generic;

namespace ET
{
    public sealed class SaveDocumentAttribute : Attribute { }
    public sealed class SaveObjectAttribute : Attribute { }
    public sealed class GetSetDataClassAttribute : Attribute { }
    public interface ISaveDocument { }

    public interface IPlayerDataStore
    {
        bool TryGetDocumentData<TData>(int moduleId, out TData data);
        bool IsNew(int moduleId);
        void MarkDirty(int moduleId);
    }

    public sealed class PlayerDataStore : IPlayerDataStore
    {
        public bool TryGetDocumentData<TData>(int moduleId, out TData data) { data = default; return true; }
        public bool IsNew(int moduleId) => false;
        public void MarkDirty(int moduleId) { }
        public bool FlushAll() => true;
    }

    public sealed class PlayerSaveComponent : Entity
    {
        public bool IsReady => true;
        public void SaveAll() { }
        public bool TryFlushNow() => true;
    }
}";
            const string moduleData = @"
using System.Collections.Generic;

namespace ET
{
    [SaveObject]
    public sealed class HeroSaveData
    {
        public int Level;
    }

    [SaveDocument]
    public sealed class PlayerModuleData
    {
        public int Gold;
        public List<int> Items = new List<int>();
        public Dictionary<string, int> Flags = new Dictionary<string, int>();
        public HeroSaveData Hero = new HeroSaveData();
    }

    public sealed class PlainModuleData
    {
        public int Score;
    }

    [GetSetDataClass]
    public partial class PlayerModule : Entity
    {
        private PlayerModuleData data = new PlayerModuleData();
        public void ClaimReward() { }
        public bool TryPurchase(int id) => true;
        public void SetName(string name) { }
        public HeroSaveData GetHero() => this.data.Hero;
    }
}";
            const string generatedModuleProps = @"
using System.Collections.Generic;

namespace ET
{
    public partial class PlayerModule
    {
        public int Gold { get => this.data.Gold; set => this.data.Gold = value; }
        public List<int> Items => this.data.Items;
        public Dictionary<string, int> Flags => this.data.Flags;
    }
}";
            const string badUiPanel = @"
using System.Collections.Generic;

namespace ET
{
    public sealed class UiLocalState
    {
        public int SelectedIndex;
        public List<int> LocalIds = new List<int>();
    }

    public sealed class UIShopPanelComponent : Entity
    {
        private void Mutate(ref int v) { v++; }

        public void BadWrites(
            IPlayerDataStore store,
            PlayerDataStore concreteStore,
            PlayerSaveComponent saveComp,
            PlayerModuleData data,
            PlainModuleData plainData,
            PlayerModule module)
        {
            store.MarkDirty(1);
            concreteStore.FlushAll();
            store.TryGetDocumentData<PlayerModuleData>(1, out _);
            saveComp.SaveAll();
            saveComp.TryFlushNow();

            data.Gold = 100;
            data.Gold += 5;
            data.Gold++;
            Mutate(ref data.Gold);
            data.Items.Add(1);
            data.Items.Clear();
            data.Hero.Level = 99;
            plainData.Score = 10;

            module.Gold = 200;
            module.Items.Remove(1);
        }

        public int GoodReadsAndNormalCalls(
            IPlayerDataStore store,
            PlayerSaveComponent saveComp,
            PlayerModuleData data,
            PlainModuleData plainData,
            PlayerModule module,
            UiLocalState uiState)
        {
            bool ready = saveComp.IsReady && store.IsNew(1);
            int total = data.Gold + data.Items.Count + data.Hero.Level + plainData.Score + module.Gold + module.Items.Count;
            module.ClaimReward();
            module.TryPurchase(1);
            uiState.SelectedIndex = 2;
            uiState.LocalIds.Add(9);
            return ready ? total : 0;
        }
    }
}";
            const string gameplayWrites = @"
namespace ET
{
    public sealed class BattleSettlement : Entity
    {
        public void BadGameplayWrites(IPlayerDataStore store, PlayerSaveComponent saveComp, PlayerModuleData data, PlayerModule module)
        {
            data.Gold = 50;
            module.Gold = 60;
            module.Gold++;
            module.Items.Add(2);
            data.Flags[""win""] = 1;
            store.MarkDirty(1);
            saveComp.SaveAll();
        }

        public bool GoodGameplayCalls(PlayerSaveComponent saveComp, PlayerModuleData data, PlayerModule module)
        {
            int g = data.Gold + module.Gold;
            module.ClaimReward();
            module.SetName(""hero"");
            return g >= 0 && saveComp.TryFlushNow();
        }
    }
}";
            const string sceneWrites = @"
namespace ET
{
    public sealed class GameSceneFlow
    {
        public bool GoodSceneFlush(PlayerSaveComponent saveComp, PlayerModule module)
        {
            module.ClaimReward();
            return saveComp.TryFlushNow();
        }

        public void BadSceneWrite(PlayerModule module)
        {
            module.Gold = 1;
        }
    }
}";
            const string nonUiAllowed = @"
namespace ET
{
    public sealed class PlayerModuleLogic
    {
        public void MutateAllowed(IPlayerDataStore store, PlayerSaveComponent saveComp, PlayerModuleData data, PlayerModule module)
        {
            data.Gold = 10;
            data.Items.Add(1);
            module.Gold = 20;
            store.MarkDirty(1);
            saveComp.TryFlushNow();
        }
    }
}";

            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(
                ("Unity/Assets/Scripts/Game/Persistence/SaveStubs.cs", persistenceStubs),
                ("Unity/Assets/Scripts/Game/Module/Player/PlayerModuleData.cs", moduleData),
                ("ET.PlayerModule.GetSetDataClass.g.cs", generatedModuleProps),
                ("Unity/Assets/Scripts/Game/YIUIComponent/Shop/UIShopPanelComponent.cs", badUiPanel),
                ("Unity/Assets/Scripts/Game/Gameplay/Battle/BattleSettlement.cs", gameplayWrites),
                ("Unity/Assets/Scripts/Game/Scene/GameSceneFlow.cs", sceneWrites),
                ("Unity/Assets/Scripts/Game/Module/Player/PlayerModuleLogic.cs", nonUiAllowed));

            List<Diagnostic> et0034 = diagnostics
                .Where(d => d.Id == AnalyzerDiagnosticIds.UIPanelSaveWriteAnalyzerRuleId)
                .ToList();

            List<Diagnostic> uiViolations = et0034.Where(d => d.Location.GetLineSpan().Path.Contains("UIShopPanelComponent.cs")).ToList();
            List<Diagnostic> gameplayViolations = et0034.Where(d => d.Location.GetLineSpan().Path.Contains("BattleSettlement.cs")).ToList();
            List<Diagnostic> sceneViolations = et0034.Where(d => d.Location.GetLineSpan().Path.Contains("GameSceneFlow.cs")).ToList();

            Assert.That(uiViolations.Count, Is.EqualTo(15),
                $"Expected 15 ET0034 violations in UIShopPanelComponent.BadWrites, got {uiViolations.Count}: " +
                string.Join(" | ", uiViolations.Select(d => $"{d.Location.GetLineSpan().StartLinePosition.Line + 1} {d.GetMessage()}")));
            Assert.That(uiViolations.Any(d => d.GetMessage().Contains("直接调用持久化接口 PlayerSaveComponent.TryFlushNow()")), Is.True,
                "UI panel calling PlayerSaveComponent.TryFlushNow() must trigger ET0034.");

            Assert.That(gameplayViolations.Count, Is.EqualTo(7),
                $"Expected 7 ET0034 violations in BattleSettlement.BadGameplayWrites, got {gameplayViolations.Count}: " +
                string.Join(" | ", gameplayViolations.Select(d => $"{d.Location.GetLineSpan().StartLinePosition.Line + 1} {d.GetMessage()}")));
            Assert.That(gameplayViolations.Any(d => d.GetMessage().Contains("直接调用持久化接口 PlayerSaveComponent.TryFlushNow()")), Is.False,
                "Gameplay calling PlayerSaveComponent.TryFlushNow() must be allowed.");

            Assert.That(sceneViolations.Count, Is.EqualTo(1),
                $"Expected 1 ET0034 violation in GameSceneFlow.BadSceneWrite, got {sceneViolations.Count}.");
            Assert.That(sceneViolations.Any(d => d.GetMessage().Contains("直接调用持久化接口 PlayerSaveComponent.TryFlushNow()")), Is.False,
                "Scene calling PlayerSaveComponent.TryFlushNow() must be allowed.");

            Assert.That(et0034.Any(d => d.Location.GetLineSpan().Path.Contains("PlayerModuleLogic.cs")), Is.False,
                "Game/Module/ files must remain exempt from ET0034.");
            Assert.That(et0034.All(d => d.GetMessage().Contains("Why:") && d.GetMessage().Contains("Fix:")), Is.True);
        }

        [Test]
        public async Task Proof_FrameworkBusinessDependency_FailsWithET0035_AndAllowsValidReferences()
        {
            const string coreCode = @"
namespace ET
{
    public sealed class CoreService { }
    public partial class SplitEntity : Entity { }
}";
            const string frameworkGood = @"
using System.Collections.Generic;

namespace ET
{
    public sealed class FrameworkHub : Entity
    {
        public CoreService Core;
        public List<int> Values = new List<int>();
    }

    public sealed class GoodFrameworkPeer
    {
        public FrameworkHub Hub;
        public CoreService Core;
    }
}";
            const string gameplayCode = @"
namespace ET
{
    public sealed class BattleSystem : Entity { }

    public static class BattleExtensions
    {
        public static void TriggerBattle(this FrameworkHub hub) { }
    }

    public sealed class GoodGameplayConsumer
    {
        public FrameworkHub Hub;
    }
}";
            const string moduleCode = @"
namespace ET
{
    public sealed class PlayerModule : Entity { }
    public partial class SplitEntity
    {
        public int ModuleTag;
    }
}";
            const string uiCompCode = @"
namespace ET
{
    public sealed class UIShopPanelComponent : Entity { }
}";
            const string uiGenCode = @"
namespace ET
{
    public class UIShopPanelBase : Entity { }
}";
            const string badFramework = @"
using System.Collections.Generic;
using ShopAlias = ET.UIShopPanelComponent;

namespace ET
{
    public sealed class BadFrameworkConsumer
    {
        public BattleSystem Battle;
        public List<PlayerModule> Modules;
        public ShopAlias ShopPanel;
        public UIShopPanelBase ShopBase;
        public SplitEntity Split;

        public void Run(FrameworkHub hub)
        {
            hub.TriggerBattle();
        }
    }
}";

            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(
                ("Unity/Assets/Scripts/Core/CoreService.cs", coreCode),
                ("Unity/Assets/Scripts/Game/Framework/Core/FrameworkHub.cs", frameworkGood),
                ("Unity/Assets/Scripts/Game/Gameplay/BattleSystem.cs", gameplayCode),
                ("Unity/Assets/Scripts/Game/Module/Player/PlayerModule.cs", moduleCode),
                ("Unity/Assets/Scripts/Game/YIUIComponent/Shop/UIShopPanelComponent.cs", uiCompCode),
                ("Unity/Assets/Scripts/Game/YIUIGen/Shop/UIShopPanelBase.cs", uiGenCode),
                ("Unity/Assets/Scripts/Game/Framework/Bad/BadFrameworkConsumer.cs", badFramework));

            List<Diagnostic> et0035 = diagnostics
                .Where(d => d.Id == AnalyzerDiagnosticIds.FrameworkBusinessDependencyAnalyzerRuleId)
                .ToList();

            Assert.That(et0035.All(d => d.Location.GetLineSpan().Path.Contains("BadFrameworkConsumer.cs")), Is.True,
                "Only BadFrameworkConsumer.cs under Game/Framework/ should trigger ET0035; got: " +
                string.Join(" | ", et0035.Select(d => $"{d.Location.GetLineSpan().Path}:{d.GetMessage()}")));
            Assert.That(et0035.Any(d => d.GetMessage().Contains("Game/Gameplay") && d.GetMessage().Contains("BattleSystem")), Is.True);
            Assert.That(et0035.Any(d => d.GetMessage().Contains("Game/Gameplay") && d.GetMessage().Contains("TriggerBattle")), Is.True);
            Assert.That(et0035.Any(d => d.GetMessage().Contains("Game/Module") && d.GetMessage().Contains("PlayerModule")), Is.True);
            Assert.That(et0035.Any(d => d.GetMessage().Contains("Game/Module") && d.GetMessage().Contains("SplitEntity")), Is.True);
            Assert.That(et0035.Any(d => d.GetMessage().Contains("Game/YIUIComponent") && d.GetMessage().Contains("UIShopPanelComponent")), Is.True);
            Assert.That(et0035.Any(d => d.GetMessage().Contains("Game/YIUIGen") && d.GetMessage().Contains("UIShopPanelBase")), Is.True);
            Assert.That(et0035.All(d => d.GetMessage().Contains("Why:") && d.GetMessage().Contains("Fix:")), Is.True);
        }

        [Test]
        public async Task Proof_FrameworkBusinessDependency_RulesSourceAndExternalBusinessAssembly_ET0035()
        {
            MetadataReference unityEngineRef = CompileInMemoryAssemblyReference(
                "UnityEngine",
                "namespace UnityEngine { public class GameObject {} }");
            MetadataReference unityCoreRef = CompileInMemoryAssemblyReference(
                "Unity.Core",
                "namespace ET { public static class CoreUtility { public static int Identity(int x) => x; } }");
            MetadataReference myGameRulesRef = CompileInMemoryAssemblyReference(
                "MyGameRules",
                "namespace MyGame.Rules { public static class ExternalRuleBook { public static int MaxScore => 999; } }");

            const string rulesSource = @"
namespace ET
{
    public static class DamageFormula
    {
        public static int Calc(int atk) => atk * 2;
    }
}";
            const string frameworkHelper = @"
namespace ET
{
    public static class FrameworkHelper
    {
        public static int Clamp(int value) => value < 0 ? 0 : value;
    }
}";
            const string goodFrameworkConsumer = @"
using UnityEngine;

namespace ET
{
    public sealed class GoodFrameworkEngineAndCoreConsumer
    {
        public GameObject Go;
        public int Compute(int value) => FrameworkHelper.Clamp(CoreUtility.Identity(value));
    }
}";
            const string badFrameworkConsumer = @"
using MyGame.Rules;

namespace ET
{
    public sealed class BadFrameworkRulesConsumer
    {
        public int EvalSourceRule(int atk) => DamageFormula.Calc(atk);
        public int EvalExternalRule() => ExternalRuleBook.MaxScore;
    }
}";

            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(
                new[] { unityEngineRef, unityCoreRef, myGameRulesRef },
                ("Unity/Assets/Scripts/Game/Rules/DamageFormula.cs", rulesSource),
                ("Unity/Assets/Scripts/Game/Framework/Core/FrameworkHelper.cs", frameworkHelper),
                ("Unity/Assets/Scripts/Game/Framework/Good/GoodFrameworkEngineAndCoreConsumer.cs", goodFrameworkConsumer),
                ("Unity/Assets/Scripts/Game/Framework/Bad/BadFrameworkRulesConsumer.cs", badFrameworkConsumer));

            List<Diagnostic> et0035 = diagnostics
                .Where(d => d.Id == AnalyzerDiagnosticIds.FrameworkBusinessDependencyAnalyzerRuleId)
                .ToList();

            Assert.That(et0035.All(d => d.Location.GetLineSpan().Path.Contains("BadFrameworkRulesConsumer.cs")), Is.True,
                "GoodFrameworkEngineAndCoreConsumer referencing UnityEngine / Unity.Core / Game/Framework must have zero ET0035; got: " +
                string.Join(" | ", et0035.Select(d => $"{d.Location.GetLineSpan().Path}:{d.GetMessage()}")));
            Assert.That(et0035.Any(d => d.GetMessage().Contains("Game/Rules") && d.GetMessage().Contains("DamageFormula")), Is.True,
                "Game/Framework referencing Game/Rules source must trigger ET0035.");
            Assert.That(et0035.Any(d => d.GetMessage().Contains("MyGameRules") && d.GetMessage().Contains("ExternalRuleBook")), Is.True,
                "Game/Framework referencing external business assembly MyGameRules must trigger ET0035.");
            Assert.That(et0035.All(d => d.GetMessage().Contains("Why:") && d.GetMessage().Contains("Fix:")), Is.True);
        }

        [Test]
        public async Task Proof_ModuleAudioUiBoundary_FailsWithET0036_AndRespectsCleanAndAllow()
        {
            const string soundFramework = @"
namespace ET
{
    public sealed class SoundComponent : Entity { }
    public sealed class CustomAudioHub : Entity { }
}";
            const string badModule = @"
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.UI.Image;
using UiTmp = TMPro.TMP_Text;
using YIUIFramework.Editor;
using Sirenix.OdinInspector;

namespace ET
{
    public sealed class BadAudioUiModule : ScriptableObject
    {
        [SerializeField] private string text;
        private SoundComponent sound;
        private CustomAudioHub customAudio;
        private AudioClip clip;
        private Canvas canvas;
        private YIUIRootComponent uiRoot;
        private TMP_Text label;

        // correct-allow: module-no-audio-or-ui | reason: temp bridge | expires: 2026-12-31 | approved: alice
        private AudioSource allowedAudio;

        private AudioSource disallowedAudio;

        [Button(""Rebuild"")]
        public void Touch()
        {
            UnityEngine.UI.Button btn = null;
            YIUIImageHelper.SetImageSprite(null, null, null);
        }
    }
}";
            const string cleanModule = @"
using UnityEngine;
using Sirenix.OdinInspector;

namespace ET
{
    public sealed class CleanConfig : ScriptableObject
    {
        [SerializeField] private string text;

        [Button(""Rebuild"")]
        public void Rebuild()
        {
            string Button = ""label"";
            string Image = ""icon"";
            string Text = text;
        }
    }
}";
            const string gameplayAllowed = @"
using UnityEngine.UI;

namespace ET
{
    public sealed class GameplayAudioUser
    {
        private SoundComponent sound;
        private CustomAudioHub hub;
        private AudioSource source;
    }
}";

            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(
                ("Unity/Assets/Scripts/Game/Framework/Sound/SoundComponent.cs", soundFramework),
                ("Unity/Assets/Scripts/Game/Module/Bad/BadAudioUiModule.cs", badModule),
                ("Unity/Assets/Scripts/Game/Module/Clean/CleanConfig.cs", cleanModule),
                ("Unity/Assets/Scripts/Game/Gameplay/GameplayAudioUser.cs", gameplayAllowed));

            List<Diagnostic> et0036 = diagnostics
                .Where(d => d.Id == AnalyzerDiagnosticIds.ModuleAudioUiBoundaryAnalyzerRuleId)
                .ToList();

            Assert.That(et0036.All(d => d.Location.GetLineSpan().Path.Contains("BadAudioUiModule.cs")), Is.True,
                "CleanConfig.cs and GameplayAudioUser.cs must not trigger ET0036; got: " +
                string.Join(" | ", et0036.Select(d => $"{d.Location.GetLineSpan().Path}:{d.Location.GetLineSpan().StartLinePosition.Line + 1} {d.GetMessage()}")));

            Assert.That(et0036.Any(d => d.GetMessage().Contains("UnityEngine.UI")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("TMPro")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("YIUIFramework")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("SoundComponent")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("CustomAudioHub")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("AudioClip")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("Canvas")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("YIUIRootComponent")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("TMP_Text")), Is.True);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("YIUIImageHelper")), Is.True);
            Assert.That(et0036.Count(d => d.GetMessage().Contains("AudioSource")), Is.EqualTo(1),
                "Valid correct-allow on allowedAudio must suppress ET0036 while disallowedAudio still fails.");
            Assert.That(et0036.Any(d => d.GetMessage().Contains("ScriptableObject") || d.GetMessage().Contains("SerializeField")), Is.False);
            Assert.That(et0036.Any(d => d.GetMessage().Contains("Rebuild")), Is.False);
            Assert.That(et0036.All(d => d.GetMessage().Contains("Why:") && d.GetMessage().Contains("Fix:")), Is.True);
        }

        [Test]
        public async Task Proof_ResourceLoaderBoundary_FailsWithET0037_AndRespectsSceneLoaderAndAllow()
        {
            const string stubs = @"
using System;

namespace UnityEngine
{
    public class Object {}
    public class GameObject : Object {}
    public class Sprite : Object {}
    public class Texture : Object {}
    public class Texture2D : Texture {}
    namespace UI
    {
        public class Image {}
        public class RawImage {}
    }
}

namespace ET
{
    public class Scene : Entity
    {
        public T GetComponent<T>() where T : Entity => default;
        public T AddComponent<T>() where T : Entity => default;
    }

    public sealed class Root
    {
        public static Root Instance { get; } = new Root();
        public Scene Scene { get; } = new Scene();
    }

    public sealed class ResourcesLoaderComponent : Entity
    {
        public ETTask<T> LoadAssetAsync<T>(string path) where T : UnityEngine.Object => default;
    }

    public static class ResourceTestExtensions
    {
        public static Scene Root(this Entity self) => ET.Root.Instance.Scene;
        public static Scene Scene(this Entity self) => new Scene();
        public static ETTask<T> LoadAsset<T>(this ResourcesLoaderComponent self, string path) where T : UnityEngine.Object => default;
        public static ETTask<T> LoadAssetProgress<T>(this ResourcesLoaderComponent self, string path) where T : UnityEngine.Object => default;
        public static ETTask SetSpriteAsync(this Entity view, UnityEngine.UI.Image image, string path) => ETTask.CompletedTask;
        public static ETTask SetRawImageAsync(this Entity view, UnityEngine.UI.RawImage image, string path) => ETTask.CompletedTask;
    }
}";
            const string gameplayCode = @"
using UnityEngine;

namespace ET
{
    public sealed class GameplayLoaderUser : Entity
    {
        public void BadRootLoads()
        {
            _ = this.Root().GetComponent<ResourcesLoaderComponent>();
            Scene root = this.Root();
            _ = root.GetComponent<ResourcesLoaderComponent>();
            _ = ET.Root.Instance.Scene.GetComponent<ResourcesLoaderComponent>();
            _ = this.Root().AddComponent<ResourcesLoaderComponent>();
        }

        public void GoodSceneLoads()
        {
            ResourcesLoaderComponent sceneLoader = this.Scene().GetComponent<ResourcesLoaderComponent>();
            _ = sceneLoader.LoadAsset<Sprite>(""icon"");
            _ = sceneLoader.LoadAsset<GameObject>(""prefab"");

            // correct-allow: resource-loader-boundary | reason: test allow | expires: 2026-12-31 | approved: alice
            _ = this.Root().GetComponent<ResourcesLoaderComponent>();
        }
    }
}";
            const string uiCode = @"
using UnityEngine;
using UnityEngine.UI;

namespace ET
{
    public sealed class UITestPanelComponent : Entity
    {
        public void BadUiLoads()
        {
            _ = this.Root().GetComponent<ResourcesLoaderComponent>();
            ResourcesLoaderComponent sceneLoader = this.Scene().GetComponent<ResourcesLoaderComponent>();
            _ = sceneLoader.LoadAsset<Sprite>(""icon"");
            _ = sceneLoader.LoadAssetAsync<Texture2D>(""bg"");
            _ = sceneLoader.LoadAssetProgress<Texture>(""tex"");
        }

        public void GoodUiLoads(Image image, RawImage rawImage)
        {
            _ = this.SetSpriteAsync(image, ""icon"");
            _ = this.SetRawImageAsync(rawImage, ""bg"");
            ResourcesLoaderComponent sceneLoader = this.Scene().GetComponent<ResourcesLoaderComponent>();
            _ = sceneLoader.LoadAsset<GameObject>(""item_prefab"");
        }
    }
}";
            const string bootstrapCode = @"
namespace ET
{
    public static class BootstrapLoaderAllowed
    {
        public static void Init()
        {
            _ = Root.Instance.Scene.AddComponent<ResourcesLoaderComponent>();
            _ = Root.Instance.Scene.GetComponent<ResourcesLoaderComponent>();
        }
    }
}";

            ImmutableArray<Diagnostic> diagnostics = await RunShareAnalyzersOnSyntheticUnityGameAsync(
                ("Unity/Assets/Scripts/Game/Framework/Resource/Stubs.cs", stubs),
                ("Unity/Assets/Scripts/Game/Gameplay/Unit/GameplayLoaderUser.cs", gameplayCode),
                ("Unity/Assets/Scripts/Game/YIUIComponent/Test/UITestPanelComponent.cs", uiCode),
                ("Unity/Assets/Scripts/Game/Bootstrap/BootstrapLoaderAllowed.cs", bootstrapCode));

            List<Diagnostic> et0037 = diagnostics
                .Where(d => d.Id == AnalyzerDiagnosticIds.ResourceLoaderBoundaryAnalyzerRuleId)
                .ToList();

            List<Diagnostic> gameplayHits = et0037.Where(d => d.Location.GetLineSpan().Path.Contains("GameplayLoaderUser.cs")).ToList();
            List<Diagnostic> uiHits = et0037.Where(d => d.Location.GetLineSpan().Path.Contains("UITestPanelComponent.cs")).ToList();

            Assert.That(gameplayHits.Count, Is.EqualTo(4),
                $"Expected 4 ET0037 hits in GameplayLoaderUser.BadRootLoads, got {gameplayHits.Count}: " +
                string.Join(" | ", gameplayHits.Select(d => $"{d.Location.GetLineSpan().StartLinePosition.Line + 1} {d.GetMessage()}")));

            Assert.That(uiHits.Count, Is.EqualTo(4),
                $"Expected 4 ET0037 hits in UITestPanelComponent.BadUiLoads, got {uiHits.Count}: " +
                string.Join(" | ", uiHits.Select(d => $"{d.Location.GetLineSpan().StartLinePosition.Line + 1} {d.GetMessage()}")));

            Assert.That(et0037.Any(d => d.Location.GetLineSpan().Path.Contains("BootstrapLoaderAllowed.cs")), Is.False,
                "Bootstrap must not trigger ET0037.");
            Assert.That(et0037.All(d => d.Severity == DiagnosticSeverity.Error), Is.True);
            Assert.That(et0037.All(d => d.GetMessage().Contains("Why:") && d.GetMessage().Contains("Fix:")), Is.True);
        }
    }
}
