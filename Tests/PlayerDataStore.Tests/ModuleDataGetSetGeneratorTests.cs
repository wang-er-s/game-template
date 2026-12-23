using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Reflection;
using ET.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public class ModuleDataGetSetGeneratorTests
    {
        private const string ModuleDir = "Unity/Assets/Scripts/Game/Module/";

        private static string RepoRoot
        {
            get
            {
                DirectoryInfo directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Tests/PlayerDataStore.Tests/PlayerDataStore.Tests.csproj")))
                {
                    directory = directory.Parent;
                }

                return directory?.FullName ?? throw new InvalidOperationException("Repository root missing");
            }
        }

        private static string ReadRepoFile(string relativePath) => File.ReadAllText(Path.Combine(RepoRoot, relativePath));

        private const string RuntimeStubs = @"
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;

namespace ET
{
    public class BaseAttribute : Attribute { }
    public interface IPlayerDataStore { void MarkDirty(int moduleId); }
    public struct UnRegister
    {
        private readonly Action action;
        public UnRegister(Action action) { this.action = action; }
        public void Invoke() { this.action?.Invoke(); }
    }
    public interface IObservable { void ForceTrigger(); }
    public sealed class Scene { }
    public sealed class Root
    {
        public static Root Instance { get; } = new Root();
        public Scene ActivateScene() => new Scene();
    }
    public struct ModuleDataChange<T>
    {
        public int ModuleDataType;
        public T OldValue;
        public T NewValue;
        public ModuleDataChange(int moduleDataType, T oldValue, T newValue)
        {
            this.ModuleDataType = moduleDataType;
            this.OldValue = oldValue;
            this.NewValue = newValue;
        }
    }
    public sealed class ModuleDataWatcherComponent
    {
        public static ModuleDataWatcherComponent Instance { get; } = new ModuleDataWatcherComponent();
        public readonly List<(int EventId, object OldValue, object NewValue)> RecordedEvents = new List<(int, object, object)>();
        public readonly List<(int EventId, NotifyCollectionChangedAction Action, int Count)> RecordedCollectionEvents = new List<(int, NotifyCollectionChangedAction, int)>();

        public void Run<T>(Scene scene, ModuleDataChange<T> change)
        {
            this.RecordedEvents.Add((change.ModuleDataType, change.OldValue, change.NewValue));
        }

        public void PostCollectionChanged(ICollection collection, NotifyCollectionChangedAction type, int eventName)
        {
            this.RecordedCollectionEvents.Add((eventName, type, collection.Count));
        }
    }
    public sealed class ObservableList<T> : List<T>, IObservable
    {
        private Action dataChanged;
        private Action<NotifyCollectionChangedAction, T, T> collectionChanged;
        public int ForceTriggerCount;

        public UnRegister AddDataChangedListener(Action listener)
        {
            this.dataChanged += listener;
            return new UnRegister(() => this.dataChanged -= listener);
        }

        public UnRegister AddListener(Action<NotifyCollectionChangedAction, T, T> listener)
        {
            this.collectionChanged += listener;
            return new UnRegister(() => this.collectionChanged -= listener);
        }

        public new void Add(T item)
        {
            base.Add(item);
            this.dataChanged?.Invoke();
            this.collectionChanged?.Invoke(NotifyCollectionChangedAction.Add, item, default);
        }

        public void ForceTrigger()
        {
            this.ForceTriggerCount++;
            this.collectionChanged?.Invoke(NotifyCollectionChangedAction.Reset, default, default);
        }
    }
    public sealed class ObservableDictionary<TKey, TValue> : Dictionary<TKey, TValue>, IObservable
    {
        private Action dataChanged;
        private Action<NotifyCollectionChangedAction, TKey, TValue> collectionChanged;
        public int ForceTriggerCount;

        public UnRegister AddDataChangedListener(Action listener)
        {
            this.dataChanged += listener;
            return new UnRegister(() => this.dataChanged -= listener);
        }

        public UnRegister AddListener(Action<NotifyCollectionChangedAction, TKey, TValue> listener)
        {
            this.collectionChanged += listener;
            return new UnRegister(() => this.collectionChanged -= listener);
        }

        public void SetItem(TKey key, TValue value)
        {
            this[key] = value;
            this.dataChanged?.Invoke();
            this.collectionChanged?.Invoke(NotifyCollectionChangedAction.Add, key, value);
        }

        public void ForceTrigger()
        {
            this.ForceTriggerCount++;
            this.collectionChanged?.Invoke(NotifyCollectionChangedAction.Reset, default, default);
        }
    }
    public enum GameModuleEnum { Sample = 7 }
    public enum GameModuleSortEnum { Default = 1 }
    public sealed class GameModuleAttribute : Attribute
    {
        public GameModuleAttribute(int inModuleID, int inModuleSort, Type codecType = null) { }
    }
}";

        private const string SampleModuleSource = @"
using System.Collections.Generic;

namespace ET
{
    public sealed class SampleModuleData
    {
        [EventModuleData]
        public int Level;

        [NoEventModuleData]
        public string InternalTag;

        [ListModuleData]
        public ObservableList<int> Scores = new ObservableList<int>();

        [DictionaryModuleData]
        public ObservableDictionary<int, string> Labels = new ObservableDictionary<int, string>();
    }

    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(SampleModuleData))]
    public partial class SampleModule
    {
        private SampleModuleData sampleModuleData;

        public void SetLevel(int value) => this.Level = value;
        public void SetLevelSilent(int value)
        {
            this.unEventLevel = true;
            try
            {
                this.Level = value;
            }
            finally
            {
                this.unEventLevel = false;
            }
        }
        public void SetInternalTag(string value) => this.InternalTag = value;
    }

    public sealed class RecordingStore : IPlayerDataStore
    {
        public readonly List<int> DirtyModuleIds = new List<int>();
        public void MarkDirty(int moduleId) => this.DirtyModuleIds.Add(moduleId);
    }
}";

        private sealed class GeneratorRun
        {
            internal GeneratorDriverRunResult Result;
            internal Compilation OutputCompilation;
            internal Diagnostic[] GeneratorDiagnostics;
        }

        private static GeneratorRun RunGenerator(params string[] extraSources)
        {
            CSharpParseOptions parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            string[] sources = new[]
            {
                RuntimeStubs,
                ReadRepoFile(ModuleDir + "Common/Attribute.cs"),
            }.Concat(extraSources).ToArray();

            SyntaxTree[] trees = sources
                .Select((src, idx) => CSharpSyntaxTree.ParseText(src, parseOptions, "src" + idx + ".cs"))
                .ToArray();

            string[] trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator);
            MetadataReference[] references = trustedAssemblies
                .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) ||
                            Path.GetFileName(p) == "mscorlib.dll" ||
                            Path.GetFileName(p) == "netstandard.dll")
                .Select(p => MetadataReference.CreateFromFile(p))
                .ToArray();

            CSharpCompilation compilation = CSharpCompilation.Create(
                "ModuleDataGetSetFixture_" + Guid.NewGuid().ToString("N"),
                trees,
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            GeneratorDriver driver = CSharpGeneratorDriver.Create(
                new ISourceGenerator[] { new ModuleDataGetSetGenerator() },
                parseOptions: parseOptions);
            driver = driver.RunGeneratorsAndUpdateCompilation(
                compilation,
                out Compilation outputCompilation,
                out System.Collections.Immutable.ImmutableArray<Diagnostic> generatorDiagnostics);

            return new GeneratorRun
            {
                Result = driver.GetRunResult(),
                OutputCompilation = outputCompilation,
                GeneratorDiagnostics = generatorDiagnostics.ToArray(),
            };
        }

        private static Assembly EmitAssembly(GeneratorRun run)
        {
            Assert.That(run.GeneratorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Diagnostic[] compileErrors = run.OutputCompilation.GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .ToArray();
            Assert.That(compileErrors, Is.Empty, string.Join("\n", compileErrors.Select(d => d.ToString())));

            using MemoryStream stream = new MemoryStream();
            var emitResult = run.OutputCompilation.Emit(stream);
            Assert.That(emitResult.Success, Is.True, string.Join("\n", emitResult.Diagnostics.Select(d => d.ToString())));
            return Assembly.Load(stream.ToArray());
        }

        [Test]
        public void GeneratesCleanPropertiesEventsAndOmitsResetCycleData()
        {
            GeneratorRun run = RunGenerator(SampleModuleSource);

            Diagnostic[] diagnostics = run.OutputCompilation.GetDiagnostics().ToArray();
            Assert.That(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(diagnostics.Any(d => d.Id == "CS1522"), Is.False, "Should not emit empty switch warnings");

            var generated = run.Result.Results.Single().GeneratedSources;
            string moduleSource = generated.Single(s => s.HintName == "ET.SampleModule.GetSetDataClass.g.cs").SourceText.ToString();
            string eventsSource = generated.Single(s => s.HintName == "ET.ModuleDataEvents.g.cs").SourceText.ToString();

            Assert.That(moduleSource, Does.Not.Contain("ResetCycleData"));
            Assert.That(moduleSource, Does.Contain("private const int ModuleId = 7;"));
            Assert.That(moduleSource, Does.Contain("ModuleDataWatcherComponent.Instance.PostCollectionChanged(Scores, type, ModuleDataEvents.SampleModule_Scores);"));
            Assert.That(moduleSource, Does.Contain("ModuleDataWatcherComponent.Instance.PostCollectionChanged(Labels, type, ModuleDataEvents.SampleModule_Labels);"));
            Assert.That(moduleSource, Does.Contain("((IObservable)this.Scores).ForceTrigger();"));
            Assert.That(moduleSource, Does.Contain("((IObservable)this.Labels).ForceTrigger();"));

            Assert.That(eventsSource, Does.Contain("public const int SampleModule_Level ="));
            Assert.That(eventsSource, Does.Contain("public const int SampleModule_Scores ="));
            Assert.That(eventsSource, Does.Contain("public const int SampleModule_Labels ="));
            Assert.That(eventsSource, Does.Not.Contain("SampleModule_InternalTag"));
            Assert.That(eventsSource, Does.Contain("\"SampleModule_Level\", typeof(int)"));
            Assert.That(eventsSource, Does.Contain("\"SampleModule_Scores\", typeof(ICollection)"));
            Assert.That(eventsSource, Does.Contain("\"SampleModule_Labels\", typeof(ICollection)"));
        }

        [Test]
        public void GeneratedSettersPostDataAndCollectionBindingsBehaveAsContracted()
        {
            GeneratorRun run = RunGenerator(SampleModuleSource);
            Assembly assembly = EmitAssembly(run);

            Type moduleType = assembly.GetType("ET.SampleModule", true);
            Type dataType = assembly.GetType("ET.SampleModuleData", true);
            Type storeType = assembly.GetType("ET.RecordingStore", true);
            Type eventsType = assembly.GetType("ET.ModuleDataEvents", true);
            Type watcherType = assembly.GetType("ET.ModuleDataWatcherComponent", true);

            object module = Activator.CreateInstance(moduleType);
            object data = Activator.CreateInstance(dataType);
            object store = Activator.CreateInstance(storeType);
            object watcher = watcherType.GetProperty("Instance").GetValue(null);

            int levelEventId = (int)eventsType.GetField("SampleModule_Level").GetRawConstantValue();
            int scoresEventId = (int)eventsType.GetField("SampleModule_Scores").GetRawConstantValue();
            int labelsEventId = (int)eventsType.GetField("SampleModule_Labels").GetRawConstantValue();

            moduleType.GetMethod("BindData").Invoke(module, new[] { data, store });

            // 1. EventModuleData setter marks dirty, dispatches event, skips duplicate value, respects unEvent flag.
            moduleType.GetMethod("SetLevel").Invoke(module, new object[] { 10 });
            moduleType.GetMethod("SetLevel").Invoke(module, new object[] { 10 });
            moduleType.GetMethod("SetLevelSilent").Invoke(module, new object[] { 20 });

            // 2. NoEventModuleData setter marks dirty without emitting an event.
            moduleType.GetMethod("SetInternalTag").Invoke(module, new object[] { "v1" });
            moduleType.GetMethod("SetInternalTag").Invoke(module, new object[] { "v1" });

            // 3. Collection mutations trigger MarkDirty and PostCollectionChanged.
            object scores = dataType.GetField("Scores").GetValue(data);
            object labels = dataType.GetField("Labels").GetValue(data);
            scores.GetType().GetMethod("Add").Invoke(scores, new object[] { 42 });
            labels.GetType().GetMethod("SetItem").Invoke(labels, new object[] { 1, "one" });

            var dirtyIds = (List<int>)storeType.GetField("DirtyModuleIds").GetValue(store);
            var scalarEvents = (List<(int EventId, object OldValue, object NewValue)>)watcherType.GetField("RecordedEvents").GetValue(watcher);
            var collectionEvents = (List<(int EventId, NotifyCollectionChangedAction Action, int Count)>)watcherType.GetField("RecordedCollectionEvents").GetValue(watcher);

            Assert.That(dirtyIds, Is.EqualTo(new[] { 7, 7, 7, 7, 7 }));
            Assert.That(scalarEvents, Is.EqualTo(new[] { (levelEventId, (object)0, (object)10) }));
            Assert.That(collectionEvents, Is.EqualTo(new[]
            {
                (scoresEventId, NotifyCollectionChangedAction.Add, 1),
                (labelsEventId, NotifyCollectionChangedAction.Add, 1),
            }));

            // 4. PostData dispatches current scalar value and ForceTriggers both observable collections.
            scalarEvents.Clear();
            collectionEvents.Clear();
            moduleType.GetMethod("PostData").Invoke(module, null);

            Assert.That(scalarEvents, Is.EqualTo(new[] { (levelEventId, (object)20, (object)20) }));
            Assert.That(collectionEvents, Is.EqualTo(new[]
            {
                (scoresEventId, NotifyCollectionChangedAction.Reset, 1),
                (labelsEventId, NotifyCollectionChangedAction.Reset, 1),
            }));
            Assert.That((int)scores.GetType().GetField("ForceTriggerCount").GetValue(scores), Is.EqualTo(1));
            Assert.That((int)labels.GetType().GetField("ForceTriggerCount").GetValue(labels), Is.EqualTo(1));

            // 5. UnbindData detaches collection listeners so further mutations neither mark dirty nor emit events.
            dirtyIds.Clear();
            collectionEvents.Clear();
            moduleType.GetMethod("UnbindData").Invoke(module, null);
            scores.GetType().GetMethod("Add").Invoke(scores, new object[] { 99 });
            labels.GetType().GetMethod("SetItem").Invoke(labels, new object[] { 2, "two" });

            Assert.That(dirtyIds, Is.Empty);
            Assert.That(collectionEvents, Is.Empty);
        }

        [Test]
        public void Proof_NonPartialGetSetDataClass_FailsWithET1002()
        {
            const string badSource = @"
namespace ET
{
    public sealed class BrokenModuleData { [EventModuleData] public int Count; }

    [GetSetDataClass(typeof(BrokenModuleData))]
    public class BrokenModule
    {
        private BrokenModuleData brokenModuleData;
    }
}";
            GeneratorRun run = RunGenerator(badSource);
            Assert.That(run.GeneratorDiagnostics.Any(d => d.Id == DiagnosticIds.GetSetGeneratorRuleId && d.Severity == DiagnosticSeverity.Error), Is.True,
                "Expected ET1002 error when [GetSetDataClass] is placed on a non-partial class.");
        }

        [Test]
        public void Proof_MissingModuleDataType_FailsWithET1005()
        {
            const string badSource = @"
namespace ET
{
    [GetSetDataClass(typeof(string))]
    public partial class GhostModule
    {
    }
}";
            GeneratorRun run = RunGenerator(badSource);
            Assert.That(run.GeneratorDiagnostics.Any(d => d.Id == DiagnosticIds.GetSetDataTypeNotFoundRuleId && d.Severity == DiagnosticSeverity.Error), Is.True,
                "Expected ET1005 error when [GetSetDataClass] points to a type with no source ModuleData declaration.");
        }

        [Test]
        public void Proof_MissingBackingDataField_FailsWithET1006()
        {
            const string badSource = @"
namespace ET
{
    public sealed class MissingFieldModuleData { [EventModuleData] public int Count; }

    [GetSetDataClass(typeof(MissingFieldModuleData))]
    public partial class MissingFieldModule
    {
    }
}";
            GeneratorRun run = RunGenerator(badSource);
            Assert.That(run.GeneratorDiagnostics.Any(d => d.Id == DiagnosticIds.GetSetDataFieldNotFoundRuleId && d.Severity == DiagnosticSeverity.Error), Is.True,
                "Expected ET1006 error when [GetSetDataClass] module omits its backing *ModuleData field.");
        }

        [Test]
        public void ModuleDataGetSetGenerator_CamelCaseFieldPostData_CompilesWithoutCS0103()
        {
            const string camelSource = @"
namespace ET
{
    public sealed class CamelModuleData
    {
        [EventModuleData]
        public int score;
    }

    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(CamelModuleData))]
    public partial class CamelModule
    {
        private CamelModuleData camelModuleData;
    }
}";
            GeneratorRun run = RunGenerator(camelSource);
            Assert.That(run.GeneratorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);

            Diagnostic[] compileErrors = run.OutputCompilation.GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .ToArray();
            Assert.That(compileErrors, Is.Empty, string.Join("\n", compileErrors.Select(d => d.ToString())));

            string moduleSource = run.Result.Results.Single().GeneratedSources
                .Single(s => s.HintName == "ET.CamelModule.GetSetDataClass.g.cs")
                .SourceText.ToString();
            Assert.That(moduleSource, Does.Contain("this.camelModuleData.score"));
            Assert.That(EmitAssembly(run), Is.Not.Null);
        }

        [Test]
        public void ModuleDataGetSetGenerator_MissingGameModuleAttribute_ReportsET1007Error()
        {
            const string missingGameModuleSource = @"
namespace ET
{
    public sealed class MissingGameModuleData
    {
        [EventModuleData]
        public int Count;
    }

    [GetSetDataClass(typeof(MissingGameModuleData))]
    public partial class MissingGameModule
    {
        private MissingGameModuleData missingGameModuleData;
    }
}";
            GeneratorRun run = RunGenerator(missingGameModuleSource);
            Assert.That(
                run.GeneratorDiagnostics.Any(d => d.Id == DiagnosticIds.GetSetDataGameModuleMissingRuleId && d.Severity == DiagnosticSeverity.Error),
                Is.True,
                "Expected ET1007 error when [GetSetDataClass] module is missing [GameModule].");

            var generatedSources = run.Result.Results.Single().GeneratedSources;
            Assert.That(generatedSources.Any(s => s.HintName == "ET.MissingGameModule.GetSetDataClass.g.cs"), Is.False,
                "Generator must not emit a fallback partial class with ModuleId = 0 when [GameModule] is missing.");
            Assert.That(generatedSources.Any(s => s.SourceText.ToString().Contains("ModuleId = 0")), Is.False);
        }

        [Test]
        public void ModuleDataGetSetGenerator_EventPatternContainingUppercaseT_PreservesTypeName()
        {
            const string patternSource = @"
namespace ET
{
    public readonly struct TaskChanged<T>
    {
        public readonly int EventId;
        public readonly T OldValue;
        public readonly T NewValue;

        public TaskChanged(int eventId, T oldValue, T newValue)
        {
            this.EventId = eventId;
            this.OldValue = oldValue;
            this.NewValue = newValue;
        }
    }

    public static class TaskEventSink
    {
        public static void Dispatch<T>(TaskChanged<T> evt) { }
    }

    public sealed class PatternModuleData
    {
        [EventModuleData(eventPattern: ""TaskEventSink.Dispatch(new TaskChanged<T>(#event_name, oldValue, value));"")]
        public int Progress;
    }

    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(PatternModuleData))]
    public partial class PatternModule
    {
        private PatternModuleData patternModuleData;
    }
}";
            GeneratorRun run = RunGenerator(patternSource);
            Assert.That(run.GeneratorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);

            Diagnostic[] compileErrors = run.OutputCompilation.GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .ToArray();
            Assert.That(compileErrors, Is.Empty, string.Join("\n", compileErrors.Select(d => d.ToString())));

            string moduleSource = run.Result.Results.Single().GeneratedSources
                .Single(s => s.HintName == "ET.PatternModule.GetSetDataClass.g.cs")
                .SourceText.ToString();
            Assert.That(moduleSource, Does.Contain("new TaskChanged<int>("));
            Assert.That(moduleSource, Does.Not.Contain("intaskChanged"));
            Assert.That(EmitAssembly(run), Is.Not.Null);
        }

        [Test]
        public void ModuleDataGetSetGenerator_PartialModuleDataAcrossFiles_MergesAllFields()
        {
            const string part1Source = @"
using System.Collections.Generic;

namespace ET
{
    public partial class SplitModuleData
    {
        [EventModuleData]
        public int FirstScore;
    }

    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(SplitModuleData))]
    public partial class SplitModule
    {
        private SplitModuleData splitModuleData;

        public void SetFirstScore(int value) => this.FirstScore = value;
        public void SetSecondTag(string value) => this.SecondTag = value;
    }

    public sealed class SplitStore : IPlayerDataStore
    {
        public readonly List<int> DirtyModuleIds = new List<int>();
        public void MarkDirty(int moduleId) => this.DirtyModuleIds.Add(moduleId);
    }
}";

            const string part2Source = @"
namespace ET
{
    public partial class SplitModuleData
    {
        [NoEventModuleData]
        public string SecondTag;

        [ListModuleData]
        public ObservableList<int> ExtraScores = new ObservableList<int>();
    }
}";

            GeneratorRun run = RunGenerator(part1Source, part2Source);
            var generated = run.Result.Results.Single().GeneratedSources;
            string moduleSource = generated.Single(s => s.HintName == "ET.SplitModule.GetSetDataClass.g.cs").SourceText.ToString();
            string eventsSource = generated.Single(s => s.HintName == "ET.ModuleDataEvents.g.cs").SourceText.ToString();

            Assert.That(moduleSource, Does.Contain("FirstScore"));
            Assert.That(moduleSource, Does.Contain("SecondTag"));
            Assert.That(moduleSource, Does.Contain("ExtraScores"));
            Assert.That(eventsSource, Does.Contain("public const int SplitModule_FirstScore ="));
            Assert.That(eventsSource, Does.Contain("public const int SplitModule_ExtraScores ="));

            Assembly assembly = EmitAssembly(run);
            Type moduleType = assembly.GetType("ET.SplitModule", true);
            Type dataType = assembly.GetType("ET.SplitModuleData", true);
            Type storeType = assembly.GetType("ET.SplitStore", true);
            Type watcherType = assembly.GetType("ET.ModuleDataWatcherComponent", true);

            object module = Activator.CreateInstance(moduleType);
            object data = Activator.CreateInstance(dataType);
            object store = Activator.CreateInstance(storeType);
            object watcher = watcherType.GetProperty("Instance").GetValue(null);

            moduleType.GetMethod("BindData").Invoke(module, new[] { data, store });
            moduleType.GetMethod("SetFirstScore").Invoke(module, new object[] { 12 });
            moduleType.GetMethod("SetSecondTag").Invoke(module, new object[] { "part2" });

            object extraScores = dataType.GetField("ExtraScores").GetValue(data);
            extraScores.GetType().GetMethod("Add").Invoke(extraScores, new object[] { 77 });

            var dirtyIds = (List<int>)storeType.GetField("DirtyModuleIds").GetValue(store);
            var scalarEvents = (List<(int EventId, object OldValue, object NewValue)>)watcherType.GetField("RecordedEvents").GetValue(watcher);
            var collectionEvents = (List<(int EventId, NotifyCollectionChangedAction Action, int Count)>)watcherType.GetField("RecordedCollectionEvents").GetValue(watcher);

            Assert.That(dataType.GetField("FirstScore").GetValue(data), Is.EqualTo(12));
            Assert.That(dataType.GetField("SecondTag").GetValue(data), Is.EqualTo("part2"));
            Assert.That(dirtyIds, Is.EqualTo(new[] { 7, 7, 7 }));
            Assert.That(scalarEvents.Count, Is.EqualTo(1));
            Assert.That(collectionEvents.Count, Is.EqualTo(1));
        }

        [Test]
        public void ModuleDataGetSetGenerator_MultiVariableFieldDeclaration_GeneratesAllProperties()
        {
            const string multiVarSource = @"
using System.Collections.Generic;

namespace ET
{
    public sealed class MultiVarModuleData
    {
        [EventModuleData]
        public int first, second;

        [NoEventModuleData]
        public string tagA, tagB;

        [ListModuleData]
        public ObservableList<int> listA = new ObservableList<int>(), listB = new ObservableList<int>();
    }

    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(MultiVarModuleData))]
    public partial class MultiVarModule
    {
        private MultiVarModuleData multiVarModuleData;

        public void SetFirst(int value) => this.First = value;
        public void SetSecond(int value) => this.Second = value;
        public void SetTagA(string value) => this.TagA = value;
        public void SetTagB(string value) => this.TagB = value;
    }

    public sealed class MultiVarStore : IPlayerDataStore
    {
        public readonly List<int> DirtyModuleIds = new List<int>();
        public void MarkDirty(int moduleId) => this.DirtyModuleIds.Add(moduleId);
    }
}";

            GeneratorRun run = RunGenerator(multiVarSource);
            var generated = run.Result.Results.Single().GeneratedSources;
            string moduleSource = generated.Single(s => s.HintName == "ET.MultiVarModule.GetSetDataClass.g.cs").SourceText.ToString();
            string eventsSource = generated.Single(s => s.HintName == "ET.ModuleDataEvents.g.cs").SourceText.ToString();

            Assert.That(eventsSource, Does.Contain("public const int MultiVarModule_First ="));
            Assert.That(eventsSource, Does.Contain("public const int MultiVarModule_Second ="));
            Assert.That(eventsSource, Does.Contain("public const int MultiVarModule_ListA ="));
            Assert.That(eventsSource, Does.Contain("public const int MultiVarModule_ListB ="));
            Assert.That(moduleSource, Does.Contain("this.multiVarModuleData.first"));
            Assert.That(moduleSource, Does.Contain("this.multiVarModuleData.second"));

            Assembly assembly = EmitAssembly(run);
            Type moduleType = assembly.GetType("ET.MultiVarModule", true);
            Type dataType = assembly.GetType("ET.MultiVarModuleData", true);
            Type storeType = assembly.GetType("ET.MultiVarStore", true);
            Type eventsType = assembly.GetType("ET.ModuleDataEvents", true);
            Type watcherType = assembly.GetType("ET.ModuleDataWatcherComponent", true);

            object module = Activator.CreateInstance(moduleType);
            object data = Activator.CreateInstance(dataType);
            object store = Activator.CreateInstance(storeType);
            object watcher = watcherType.GetProperty("Instance").GetValue(null);

            int firstEventId = (int)eventsType.GetField("MultiVarModule_First").GetRawConstantValue();
            int secondEventId = (int)eventsType.GetField("MultiVarModule_Second").GetRawConstantValue();
            int listAEventId = (int)eventsType.GetField("MultiVarModule_ListA").GetRawConstantValue();
            int listBEventId = (int)eventsType.GetField("MultiVarModule_ListB").GetRawConstantValue();

            moduleType.GetMethod("BindData").Invoke(module, new[] { data, store });
            moduleType.GetMethod("SetFirst").Invoke(module, new object[] { 1 });
            moduleType.GetMethod("SetSecond").Invoke(module, new object[] { 2 });
            moduleType.GetMethod("SetTagA").Invoke(module, new object[] { "a" });
            moduleType.GetMethod("SetTagB").Invoke(module, new object[] { "b" });

            object listA = dataType.GetField("listA").GetValue(data);
            object listB = dataType.GetField("listB").GetValue(data);
            listA.GetType().GetMethod("Add").Invoke(listA, new object[] { 10 });
            listB.GetType().GetMethod("Add").Invoke(listB, new object[] { 20 });

            var scalarEvents = (List<(int EventId, object OldValue, object NewValue)>)watcherType.GetField("RecordedEvents").GetValue(watcher);
            var collectionEvents = (List<(int EventId, NotifyCollectionChangedAction Action, int Count)>)watcherType.GetField("RecordedCollectionEvents").GetValue(watcher);

            Assert.That(dataType.GetField("first").GetValue(data), Is.EqualTo(1));
            Assert.That(dataType.GetField("second").GetValue(data), Is.EqualTo(2));
            Assert.That(dataType.GetField("tagA").GetValue(data), Is.EqualTo("a"));
            Assert.That(dataType.GetField("tagB").GetValue(data), Is.EqualTo("b"));
            Assert.That(scalarEvents, Is.EqualTo(new[]
            {
                (firstEventId, (object)0, (object)1),
                (secondEventId, (object)0, (object)2),
            }));
            Assert.That(collectionEvents, Is.EqualTo(new[]
            {
                (listAEventId, NotifyCollectionChangedAction.Add, 1),
                (listBEventId, NotifyCollectionChangedAction.Add, 1),
            }));
        }

        [Test]
        public void ModuleDataGetSetGenerator_CrossNamespaceSameNameTypes_StayIsolated()
        {
            const string crossNsSource = @"
namespace Alpha
{
    public sealed class SharedModuleData
    {
        [ET.EventModuleData]
        public int AlphaOnly;
    }
}

namespace Beta
{
    public sealed class SharedModuleData
    {
        [ET.EventModuleData]
        public int BetaOnly;
    }
}

namespace ET
{
    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(Alpha.SharedModuleData))]
    public partial class AlphaConsumerModule
    {
        private Alpha.SharedModuleData data;
    }

    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(Beta.SharedModuleData))]
    public partial class BetaConsumerModule
    {
        private Beta.SharedModuleData data;
    }
}";

            GeneratorRun run = RunGenerator(crossNsSource);
            var generated = run.Result.Results.Single().GeneratedSources;
            string alphaSource = generated.Single(s => s.HintName == "ET.AlphaConsumerModule.GetSetDataClass.g.cs").SourceText.ToString();
            string betaSource = generated.Single(s => s.HintName == "ET.BetaConsumerModule.GetSetDataClass.g.cs").SourceText.ToString();

            Assert.That(alphaSource, Does.Contain("AlphaOnly"));
            Assert.That(alphaSource, Does.Not.Contain("BetaOnly"));
            Assert.That(alphaSource, Does.Contain("global::Alpha.SharedModuleData"));
            Assert.That(betaSource, Does.Contain("BetaOnly"));
            Assert.That(betaSource, Does.Not.Contain("AlphaOnly"));
            Assert.That(betaSource, Does.Contain("global::Beta.SharedModuleData"));
            Assert.That(EmitAssembly(run), Is.Not.Null);

            // Metadata type (System.String) must NOT fall back to a same-named source class in another namespace.
            const string fakeStringSource = @"
namespace Fake
{
    public sealed class String
    {
        [ET.EventModuleData]
        public int Bogus;
    }
}

namespace ET
{
    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(string))]
    public partial class FakeStringModule
    {
        private string data;
    }
}";
            GeneratorRun fakeStringRun = RunGenerator(fakeStringSource);
            Assert.That(
                fakeStringRun.GeneratorDiagnostics.Any(d => d.Id == DiagnosticIds.GetSetDataTypeNotFoundRuleId && d.Severity == DiagnosticSeverity.Error),
                Is.True,
                "Expected ET1005 error instead of falling back by simple class name to Fake.String.");
            Assert.That(
                fakeStringRun.Result.Results.Single().GeneratedSources.Any(s => s.HintName == "ET.FakeStringModule.GetSetDataClass.g.cs"),
                Is.False);

            // Backing field with same simple name from wrong namespace must NOT match.
            const string wrongFieldNsSource = @"
namespace Alpha
{
    public sealed class SharedModuleData
    {
        [ET.EventModuleData]
        public int AlphaOnly;
    }
}

namespace Beta
{
    public sealed class SharedModuleData
    {
        [ET.EventModuleData]
        public int BetaOnly;
    }
}

namespace ET
{
    using Beta;

    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(Alpha.SharedModuleData))]
    public partial class WrongFieldNsModule
    {
        private SharedModuleData sharedModuleData;
    }
}";
            GeneratorRun wrongFieldRun = RunGenerator(wrongFieldNsSource);
            Assert.That(
                wrongFieldRun.GeneratorDiagnostics.Any(d => d.Id == DiagnosticIds.GetSetDataFieldNotFoundRuleId && d.Severity == DiagnosticSeverity.Error),
                Is.True,
                "Expected ET1006 error when backing field uses same simple name from another namespace.");
            Assert.That(
                wrongFieldRun.Result.Results.Single().GeneratedSources.Any(s => s.HintName == "ET.WrongFieldNsModule.GetSetDataClass.g.cs"),
                Is.False);
        }

        [Test]
        public void ModuleDataGetSetGenerator_CollectionAddListener_ChecksBindGenerationAgainstStaleCallbacks()
        {
            GeneratorRun run = RunGenerator(SampleModuleSource);
            string moduleSource = run.Result.Results.Single().GeneratedSources
                .Single(s => s.HintName == "ET.SampleModule.GetSetDataClass.g.cs")
                .SourceText.ToString();

            int generationGuardCount = moduleSource
                .Split(new[] { "if (generation != this.bindGeneration)" }, StringSplitOptions.None)
                .Length - 1;
            Assert.That(generationGuardCount, Is.EqualTo(4),
                "Expected bindGeneration guards in both AddDataChangedListener and AddListener for Scores and Labels.");

            Assembly assembly = EmitAssembly(run);
            Type moduleType = assembly.GetType("ET.SampleModule", true);
            Type dataType = assembly.GetType("ET.SampleModuleData", true);
            Type storeType = assembly.GetType("ET.RecordingStore", true);
            Type watcherType = assembly.GetType("ET.ModuleDataWatcherComponent", true);

            object module = Activator.CreateInstance(moduleType);
            object data1 = Activator.CreateInstance(dataType);
            object data2 = Activator.CreateInstance(dataType);
            object data3 = Activator.CreateInstance(dataType);
            object store1 = Activator.CreateInstance(storeType);
            object store2 = Activator.CreateInstance(storeType);
            object watcher = watcherType.GetProperty("Instance").GetValue(null);
            var collectionEvents = (List<(int EventId, NotifyCollectionChangedAction Action, int Count)>)watcherType.GetField("RecordedCollectionEvents").GetValue(watcher);

            // 1. Pre-registered listener calls UnbindData mid-dispatch; stale generated AddListener in multicast snapshot must not fire.
            object scores1 = dataType.GetField("Scores").GetValue(data1);
            bool unbindTriggered = false;
            Action<NotifyCollectionChangedAction, int, int> unbindOnDispatch = (action, oldItem, newItem) =>
            {
                if (!unbindTriggered)
                {
                    unbindTriggered = true;
                    moduleType.GetMethod("UnbindData").Invoke(module, null);
                }
            };
            scores1.GetType().GetMethod("AddListener").Invoke(scores1, new object[] { unbindOnDispatch });

            moduleType.GetMethod("BindData").Invoke(module, new[] { data1, store1 });
            collectionEvents.Clear();
            scores1.GetType().GetMethod("Add").Invoke(scores1, new object[] { 123 });
            Assert.That(unbindTriggered, Is.True);
            Assert.That(collectionEvents, Is.Empty, "Stale AddListener callback after UnbindData must be ignored by bindGeneration guard.");

            // 2. Pre-registered listener rebinds to data3/store2 mid-dispatch; stale data2 callback must not fire, while active data3 binding works.
            object scores2 = dataType.GetField("Scores").GetValue(data2);
            bool rebindTriggered = false;
            Action<NotifyCollectionChangedAction, int, int> rebindOnDispatch = (action, oldItem, newItem) =>
            {
                if (!rebindTriggered)
                {
                    rebindTriggered = true;
                    moduleType.GetMethod("BindData").Invoke(module, new[] { data3, store2 });
                }
            };
            scores2.GetType().GetMethod("AddListener").Invoke(scores2, new object[] { rebindOnDispatch });

            moduleType.GetMethod("BindData").Invoke(module, new[] { data2, store1 });
            collectionEvents.Clear();
            scores2.GetType().GetMethod("Add").Invoke(scores2, new object[] { 456 });
            Assert.That(rebindTriggered, Is.True);
            Assert.That(collectionEvents, Is.Empty, "Stale AddListener callback after re-BindData must be ignored by bindGeneration guard.");

            object scores3 = dataType.GetField("Scores").GetValue(data3);
            scores3.GetType().GetMethod("Add").Invoke(scores3, new object[] { 789 });
            Assert.That(collectionEvents.Count, Is.EqualTo(1));
        }

        [Test]
        public void ModuleDataGetSetGenerator_ZeroAttributeFieldsModuleData_EmitsLifecycleMembersCleanly()
        {
            const string zeroAttrSource = @"
using System.Collections.Generic;

namespace ET
{
    public sealed class ZeroAttrModuleData
    {
        public int PlainValue;
    }

    [GameModule((int)GameModuleEnum.Sample, (int)GameModuleSortEnum.Default)]
    [GetSetDataClass(typeof(ZeroAttrModuleData))]
    public partial class ZeroAttrModule
    {
        private ZeroAttrModuleData zeroAttrModuleData;
    }

    public sealed class ZeroAttrStore : IPlayerDataStore
    {
        public readonly List<int> DirtyModuleIds = new List<int>();
        public void MarkDirty(int moduleId) => this.DirtyModuleIds.Add(moduleId);
    }
}";

            GeneratorRun run = RunGenerator(zeroAttrSource);
            Diagnostic[] diagnostics = run.OutputCompilation.GetDiagnostics().ToArray();
            Assert.That(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(diagnostics.Any(d => d.Id == "CS0219"), Is.False, "Should not emit unused local variable warnings when no observable collections exist.");

            var generated = run.Result.Results.Single().GeneratedSources;
            string moduleSource = generated.Single(s => s.HintName == "ET.ZeroAttrModule.GetSetDataClass.g.cs").SourceText.ToString();
            Assert.That(moduleSource, Does.Contain("private const int ModuleId = 7;"));
            Assert.That(moduleSource, Does.Contain("BindData("));
            Assert.That(moduleSource, Does.Contain("UnbindData()"));
            Assert.That(moduleSource, Does.Contain("MarkDirty()"));
            Assert.That(moduleSource, Does.Contain("PostData()"));
            Assert.That(generated.Any(s => s.HintName == "ET.ModuleDataEvents.g.cs"), Is.False);

            Assembly assembly = EmitAssembly(run);
            Type moduleType = assembly.GetType("ET.ZeroAttrModule", true);
            Type dataType = assembly.GetType("ET.ZeroAttrModuleData", true);
            Type storeType = assembly.GetType("ET.ZeroAttrStore", true);

            object module = Activator.CreateInstance(moduleType);
            object data = Activator.CreateInstance(dataType);
            object store = Activator.CreateInstance(storeType);

            moduleType.GetMethod("BindData").Invoke(module, new[] { data, store });
            moduleType.GetMethod("MarkDirty").Invoke(module, null);
            moduleType.GetMethod("PostData").Invoke(module, null);
            moduleType.GetMethod("UnbindData").Invoke(module, null);
            moduleType.GetMethod("MarkDirty").Invoke(module, null);

            var dirtyIds = (List<int>)storeType.GetField("DirtyModuleIds").GetValue(store);
            Assert.That(dirtyIds, Is.EqualTo(new[] { 7 }));
        }
    }
}
