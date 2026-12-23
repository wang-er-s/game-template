using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ET;
using ET.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public class SaveDocumentGeneratorTests
    {
        private static string Root
        {
            get
            {
                DirectoryInfo directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (directory != null && !(File.Exists(Path.Combine(directory.FullName, "Tests/PlayerDataStore.Tests/PlayerDataStore.Tests.csproj")) &&
                    File.Exists(Path.Combine(directory.FullName, Persistence + "SaveAttributes.cs")))) directory = directory.Parent;
                return directory?.FullName ?? throw new InvalidOperationException("Repository root missing");
            }
        }

        private static string Read(string file) => File.ReadAllText(Path.Combine(Root, file));
        private const string Persistence = "Unity/Assets/Scripts/Game/Persistence/";
        private const string Module = "Unity/Assets/Scripts/Game/Module/";
        private const string Fixture = @"
namespace ET {
 public interface IPlayerDocumentCodec<T> { int ModuleId {get;} int SchemaVersion {get;} T CreateDefault(); byte[] Encode(T data); T Decode(byte[] payload); }
 public class ObservableList<T> : global::System.Collections.Generic.List<T> { }
 public class ObservableDictionary<K,V> : global::System.Collections.Generic.Dictionary<K,V> { }
 public enum TimeWheelCycle { Daily }
 public class NoEventModuleDataAttribute : global::System.Attribute { }
 public class ListModuleDataAttribute : global::System.Attribute { }
 public class EventModuleDataAttribute : global::System.Attribute { }
 public class DictionaryModuleDataAttribute : global::System.Attribute { }
}";

        private sealed class Run
        {
            internal GeneratorDriverRunResult Result;
            internal Compilation Compilation;
            internal Diagnostic[] Diagnostics;
        }

        private const string SyntheticGameModuleEnum = @"
namespace ET {
 public enum GameModuleEnum {
  Player = 0, Achievement = 1, SignIn = 2, Rank = 3, Backpack = 4, Task = 5,
  ChapterAchievement = 8, Hunting = 9,
 }
}";

        private static Run Generate(params string[] source) => GenerateCore(false, source);

        private static Run GenerateCore(bool useRealEnum, params string[] source)
        {
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            string[] common = {
                Fixture, Read(Persistence + "SaveAttributes.cs"), Read(Persistence + "Tlv/SaveTlv.cs"),
                Read(Persistence + "Tlv/SaveTlvReader.cs"), Read(Persistence + "Tlv/SaveTlvWriter.cs"),
                useRealEnum ? Read(Module + "Common/GameModuleEnum.cs") : SyntheticGameModuleEnum,
                Read(Module + "Rank/RankProviderType.cs")
            };
            SyntaxTree[] trees = common.Concat(source).Select((s, i) => CSharpSyntaxTree.ParseText(s, parse, "fixture" + i + ".cs")).ToArray();
            string[] platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator);
            MetadataReference[] references = platform.Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) ||
                new[] { "mscorlib.dll", "netstandard.dll" }.Contains(Path.GetFileName(p))).Select(p => MetadataReference.CreateFromFile(p)).ToArray();
            var compilation = CSharpCompilation.Create("SaveContractFixture", trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new SaveDocumentGenerator() }, parseOptions: parse);
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output, out System.Collections.Immutable.ImmutableArray<Diagnostic> diagnostics);
            return new Run { Result = driver.GetRunResult(), Compilation = output, Diagnostics = diagnostics.ToArray() };
        }

        private static string Model(string members, string attributes = "", string declaration = "public class HuntingModuleData", int maxTag = 1) =>
            "namespace ET { [SaveDocument(GameModuleEnum.Hunting, " + maxTag + ")] " + attributes + " " + declaration + " { " + members + " } }";

        private static Run Rejected(string source, string id)
        {
            Run run = Generate(source);
            Diagnostic[] diagnostics = run.Result.Diagnostics.ToArray();
            Assert.That(diagnostics.Any(d => d.Id == id && d.Severity == DiagnosticSeverity.Error), Is.True,
                string.Join("\n", diagnostics.Select(d => d.ToString())));
            foreach (Diagnostic error in diagnostics.Where(d => d.Id == id))
            {
                Assert.That(error.Location.IsInSource, Is.True);
                Assert.That(error.Location.SourceSpan.Length, Is.GreaterThan(0));
            }
            Assert.That(diagnostics.Any(d => d.Id == "CS8785"), Is.False);
            Assert.That(run.Result.Results.Single().Exception, Is.Null);
            Assert.That(run.Result.Results.Single().GeneratedSources, Is.Empty);
            return run;
        }

        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Hunting),SaveObject] public class HuntingModuleData {} }", "PDS001")]
        [TestCase("namespace ET { public class HuntingModuleData { [SaveField(1)] public int A; } }", "PDS001")]
        [TestCase("namespace Other { [ET.SaveDocument(ET.GameModuleEnum.Hunting)] public class HuntingModuleData {} }", "PDS001")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] internal class HuntingModuleData {} }", "PDS001")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] public abstract class HuntingModuleData {} }", "PDS001")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] public static class HuntingModuleData {} }", "PDS001")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] public class HuntingModuleData<T> {} }", "PDS001")]
        [TestCase("namespace ET { public class Base {} [SaveDocument(GameModuleEnum.Hunting)] public class HuntingModuleData : Base {} }", "PDS001")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] public class HuntingModuleData { private HuntingModuleData() {} } }", "PDS001")]
        [TestCase("namespace ET { public class Outer { [SaveDocument(GameModuleEnum.Hunting)] public class HuntingModuleData {} } }", "PDS001")]
        [TestCase("namespace ET { [SaveDocument((GameModuleEnum)1234)] public class HuntingModuleData {} }", "PDS002")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Player)] public class HuntingModuleData {} }", "PDS002")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] public class HuntingModuleData {} [SaveDocument(GameModuleEnum.Hunting)] public class WrongModuleData {} }", "PDS003")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Backpack)] public class BackpackModuleData {} }", "PDS003")]
        [TestCase("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] public class HuntingModuleData {} public class HuntingModuleDocumentCodec {} }", "PDS015")]
        public void StructuralDiagnostics(string source, string id) => Rejected(source, id);

        [TestCase("public class Unmarked { [field:SaveField(1)] public int Value {get;set;} }")]
        [TestCase("public class Unmarked { [field:SaveField(1)] public event global::System.Action Tick; }")]
        [TestCase("public enum E { [SaveField(1)] V }")]
        public void UnmarkedFieldTargetsAndEnumMembersRequireMarker(string declaration)
        {
            Run run = Rejected("namespace ET { " + declaration + " }", "PDS001");
            Assert.That(run.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Diagnostic error = run.Result.Diagnostics.Single();
            Assert.That(error.Id, Is.EqualTo("PDS001"));
            Assert.That(error.Location.SourceTree.GetText().ToString(error.Location.SourceSpan), Is.EqualTo("SaveField(1)"));
        }

        [TestCase("E", true)]
        [TestCase("E", false)]
        [TestCase("State", true)]
        [TestCase("State", false)]
        [TestCase("ObservableList<State>", true)]
        [TestCase("ObservableList<State>", false)]
        public void InvalidEnumBlocksOnlyDependentRoots(string fieldType, bool invalid)
        {
            Run run = Generate(
                Model("[SaveField(1)] public " + fieldType + " Value;"),
                "namespace ET { public enum E { " + (invalid ? "[SaveField(1)] " : "") + "V } }",
                fieldType == "E" ? "" : "namespace ET { [SaveObject(1)] public class State { [SaveField(1)] public E Kind; } }",
                "namespace ET { [SaveDocument(GameModuleEnum.Rank, 1)] public class RankModuleData { [SaveField(1)] public int Score; } }");
            Assert.That(run.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(run.Result.Results.Single().Exception, Is.Null);
            if (invalid)
            {
                Diagnostic error = run.Result.Diagnostics.Single(d => d.Id == "PDS001");
                Assert.That(run.Result.Diagnostics.Select(d => d.Id), Is.EquivalentTo(new[] { "PDS001" }), string.Join("\n", run.Result.Diagnostics));
                Assert.That(error.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                Assert.That(error.Location.SourceTree.GetText().ToString(error.Location.SourceSpan), Is.EqualTo("SaveField(1)"));
            }
            else AssertClean(run);
            Assert.That(run.Result.Results.Single().GeneratedSources.Select(s => s.HintName), Is.EquivalentTo(invalid
                ? new[] { "ET.RankModuleDocumentCodec.g.cs" }
                : new[] { "ET.HuntingModuleDocumentCodec.g.cs", "ET.RankModuleDocumentCodec.g.cs" }));
        }

        [TestCase(false, "[field:SaveField(1)] public event global::System.Action Tick;")]
        [TestCase(true, "[field:SaveField(1)] public event global::System.Action Tick;")]
        [TestCase(false, "[field:SaveField(1)] public int Value {get;set;}")]
        [TestCase(true, "[field:SaveField(1)] public int Value {get;set;}")]
        public void ImplicitStorageFieldsAreRejectedAtAttributeAndBlockRoot(bool valueObject, string member)
        {
            string source = valueObject ? Model("[SaveField(1)] public State Child;") +
                "namespace ET { [SaveObject] public class State { " + member + " } }" : Model(member);
            Run run = Rejected(source, "PDS008");
            Assert.That(run.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            foreach (Diagnostic error in run.Result.Diagnostics.Where(d => d.Id == "PDS008"))
                Assert.That(error.Location.SourceTree.GetText().ToString(error.Location.SourceSpan), Is.EqualTo("SaveField(1)"));
        }

        [TestCase("[SaveField(0)] public int A;", "", "PDS004")]
        [TestCase("[SaveField(65536)] public int A;", "", "PDS004")]
        [TestCase("[SaveField(1)] public int A; [SaveField(1)] public int B;", "", "PDS005")]
        [TestCase("[SaveField(1)] public int A; [SaveField(2)] public int B;", "", "PDS006")]
        [TestCase("[SaveField(1)] private int A;", "", "PDS008")]
        [TestCase("[SaveField(1)] public static int A;", "", "PDS008")]
        [TestCase("[SaveField(1)] public readonly int A;", "", "PDS008")]
        [TestCase("[SaveField(1)] public const int A = 0;", "", "PDS008")]
        [TestCase("[SaveField(1)] public volatile int A;", "", "PDS008")]
        [TestCase("[SaveField(1)] public int A,B;", "", "PDS009")]
        [TestCase("[SaveField(1)] public object A;", "", "PDS010")]
        [TestCase("[SaveField(1)] public global::System.Collections.Generic.List<long> A;", "", "PDS010")]
        [TestCase("[SaveField(1)] public ObservableDictionary<int,long> A;", "", "PDS010")]
        [TestCase("[SaveField(1)] public ObservableList<int> A;", "", "PDS010")]
        [TestCase("[SaveField(1)] public ObservableList<ObservableList<long>> A;", "", "PDS010")]
        [TestCase("[SaveField(1)] public string A;", "", "PDS014")]
        [TestCase("[SaveField(1)] public string A = null;", "", "PDS014")]
        [TestCase("[SaveField(1)] public string A = global::System.DateTime.Now.ToString();", "", "PDS014")]
        public void FieldDiagnostics(string fields, string attributes, string id) => Rejected(Model(fields, attributes), id);

        [TestCase("public enum Invalid : long { A = 0 }", "PDS011")]
        [TestCase("[global::System.Flags] public enum Invalid { A = 1 }", "PDS011")]
        [TestCase("public enum Invalid {}", "PDS011")]
        public void EnumDiagnostics(string enumSource, string id) => Rejected(Model("[SaveField(1)] public Invalid A;") + "namespace ET { " + enumSource + " }", id);

        [Test]
        public void MaxTagValidationEnforcesMonotonicHighWatermark()
        {
            // Omitted maxTag (defaults to 0) when fields exist -> PDS006
            Rejected("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] public class HuntingModuleData { [SaveField(1)] public int A; } }", "PDS006");
            // SaveObject maxTag < highest active tag -> PDS006
            Rejected(Model("[SaveField(1)] public Item Child;") + "namespace ET { [SaveObject(1)] public class Item { [SaveField(2)] public int V; } }", "PDS006");
            // Out-of-range maxTag -> PDS004
            Rejected("namespace ET { [SaveDocument(GameModuleEnum.Hunting, -1)] public class HuntingModuleData {} }", "PDS004");
            Rejected("namespace ET { [SaveDocument(GameModuleEnum.Hunting, 65536)] public class HuntingModuleData {} }", "PDS004");
            Rejected(Model("[SaveField(1)] public Item Child;") + "namespace ET { [SaveObject(-1)] public class Item {} }", "PDS004");
            // Preserved high watermark after deleting highest tag (maxTag > highest active tag) is allowed
            AssertClean(Generate("namespace ET { [SaveDocument(GameModuleEnum.Hunting, 12)] public class HuntingModuleData { [SaveField(1)] public int A; [SaveField(11)] public int B; } }"));
            // Empty document/object with default maxTag = 0 is allowed
            AssertClean(Generate("namespace ET { [SaveDocument(GameModuleEnum.Hunting)] public class HuntingModuleData {} }"));
        }

        [Test]
        public void PartialDuplicatesHavePreciseOtherLocation()
        {
            string source = Model("[SaveField(4)] public int A;", "", "public partial class HuntingModuleData", 4) +
                "namespace ET { public partial class HuntingModuleData { [SaveField(4)] public int B; } }";
            Run run = Generate(source);
            Diagnostic error = run.Result.Diagnostics.First(d => d.Id == "PDS005");
            Assert.That(error.AdditionalLocations.Count, Is.EqualTo(1));
            Assert.That(error.AdditionalLocations[0].IsInSource, Is.True);
            Assert.That(run.Result.Results.Single().GeneratedSources, Is.Empty);
            Assert.That(run.Result.Results.Single().Exception, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ObjectGraphCyclesRejected(bool list)
        {
            string edge = list ? "ObservableList<Node>" : "Node";
            Rejected(Model("[SaveField(1)] public Node A;") + "namespace ET { [SaveObject(1)] public class Node { [SaveField(1)] public " + edge + " Next; } }", "PDS012");
            Rejected(Model("[SaveField(1)] public A Child;") +
                "namespace ET { [SaveObject(1)] public class A { [SaveField(1)] public B Child; } [SaveObject(1)] public class B { [SaveField(1)] public A Child; } }", "PDS012");
        }

        [Test]
        public void ObjectDepthAndFieldCountDiagnostics()
        {
            string fields = string.Join(" ", Enumerable.Range(1, 129).Select(i => "[SaveField(" + i + ")] public int F" + i + ";"));
            Rejected(Model(fields, maxTag: 129), "PDS013");
            string graph = Model("[SaveField(1)] public N2 Child;");
            for (int i = 2; i <= 9; i++) graph += "namespace ET { [SaveObject(1)] public class N" + i + " { " +
                (i < 9 ? "[SaveField(1)] public N" + (i + 1) + " Child;" : "[SaveField(1)] public int Value;") + " } }";
            Rejected(graph, "PDS013");
        }

        [Test]
        public void UnmarkedObjectsAndSpoofedCollectionsRejected()
        {
            Rejected(Model("[SaveField(1)] public Plain A;") + "namespace ET { public class Plain {} }", "PDS010");
            Rejected(Model("[SaveField(1)] public Fake.ObservableList<long> A;") + "namespace Fake { public class ObservableList<T> {} }", "PDS010");
            Rejected(Model("[SaveField(1)] public Fake.ObservableDictionary<long,int> A;") + "namespace Fake { public class ObservableDictionary<K,V> {} }", "PDS010");
            AssertClean(Generate(Model("[SaveField(1)] public Node A;") + "namespace ET { [SaveObject] public class Node {} }"));
        }

        [Test]
        public void PartialAliasesReorderingAndEnumAliasesProduceStableCSharp9()
        {
            string a = "using Alias = ET.ObservableList<long>; namespace ET { [SaveDocument(GameModuleEnum.Hunting, 3)] public partial class HuntingModuleData { [SaveField(3)] public Alias @event; } public partial class HuntingModuleData { [SaveField(1)] public bool B = true; } }";
            string b = "namespace ET { public partial class HuntingModuleData { [SaveField(1)] public bool B = true; } [SaveDocument(GameModuleEnum.Hunting, 3)] public partial class HuntingModuleData { [SaveField(3)] public global::ET.ObservableList<long> @event; } }";
            Run first = Generate(a), second = Generate(b);
            AssertClean(first);
            AssertClean(second);
            Assert.That(first.Result.Results.Single().GeneratedSources.Single().SourceText.ToString(), Is.EqualTo(second.Result.Results.Single().GeneratedSources.Single().SourceText.ToString()));
            string enumSource = Model("[SaveField(1)] public Values V;") + "namespace ET { public enum Values { A = 0, Alias = 0, B = 1 } public class HuntingModuleDocumentCodec<T> {} }";
            AssertClean(Generate(enumSource));
            AssertClean(Generate(Model("[SaveField(1)] public string S = \"default\"; [SaveField(65535)] public int Value;", maxTag: 65535)));
            AssertClean(Generate("namespace ET { [SaveDocument(GameModuleEnum.Player, 1)] public class PlayerModuleData { [SaveField(1)] public int A; } }"));
        }

        [Test]
        public void MultiplePartialObjectsAndDeclarationReorderingProduceIdenticalSources()
        {
            string a = Model("[SaveField(2)] public ObservableList<Z> Zs;", "", "public partial class HuntingModuleData", 2) +
                "namespace ET { public partial class HuntingModuleData { [SaveField(1)] public A Child; } [SaveObject(2)] public partial class Z { [SaveField(2)] public int B; } public partial class Z { [SaveField(1)] public int A; } [SaveObject(1)] public class A { [SaveField(1)] public Z Child; } }";
            string b = "namespace ET { [SaveObject(1)] public class A { [SaveField(1)] public Z Child; } public partial class Z { [SaveField(1)] public int A; } [SaveObject(2)] public partial class Z { [SaveField(2)] public int B; } public partial class HuntingModuleData { [SaveField(1)] public A Child; } }" +
                Model("[SaveField(2)] public global::ET.ObservableList<Z> Zs;", "", "public partial class HuntingModuleData", 2);
            Run first = Generate(a), second = Generate(b);
            AssertClean(first); AssertClean(second);
            Assert.That(first.Result.Results.Single().GeneratedSources.Single().SourceText.ToString(),
                Is.EqualTo(second.Result.Results.Single().GeneratedSources.Single().SourceText.ToString()));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EightObjectLevelsCompileAndNinthIsRejected(bool list)
        {
            string graph = Model("[SaveField(1)] public " + (list ? "ObservableList<N2>" : "N2") + " Child;");
            for (int i = 2; i <= 8; i++) graph += "namespace ET { [SaveObject(1)] public class N" + i + " { " +
                (i < 8 ? "[SaveField(1)] public " + (list ? "ObservableList<N" + (i + 1) + ">" : "N" + (i + 1)) + " Child;" : "[SaveField(1)] public int Value;") + " } }";
            AssertClean(Generate(graph));
            Rejected(graph.Replace("[SaveField(1)] public int Value;", "[SaveField(1)] public N9 Child;") + "namespace ET { [SaveObject] public class N9 {} }", "PDS013");
        }

        private static void AssertClean(Run run)
        {
            Assert.That(run.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(run.Result.Results.Select(r => r.Exception).Where(e => e != null), Is.Empty);
            Assert.That(run.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty,
                string.Join("\n", run.Compilation.GetDiagnostics().Select(d => d.ToString())));
        }

        [Test]
        public void RealProductionSourcesGenerateCleanCodecsAndNoForbiddenDependencies()
        {
            string moduleRoot = Path.Combine(Root, Module);
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            var candidateSources = new List<string>();
            var expectedCodecHints = new List<string>();

            foreach (string file in Directory.EnumerateFiles(moduleRoot, "*.cs", SearchOption.AllDirectories))
            {
                string fileName = Path.GetFileName(file);
                if (fileName.EndsWith("Config.cs", StringComparison.OrdinalIgnoreCase)
                    || fileName.EndsWith("ConfigFactory.cs", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fileName, "GameModuleEnum.cs", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fileName, "RankProviderType.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string text = File.ReadAllText(file);
                SyntaxTree tree = CSharpSyntaxTree.ParseText(text, parse, file);
                bool hasSaveAttr = tree.GetRoot()
                    .DescendantNodes()
                    .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.AttributeSyntax>()
                    .Any(a =>
                    {
                        string attrName = a.Name.ToString();
                        return attrName.EndsWith("SaveDocument", StringComparison.Ordinal)
                            || attrName.EndsWith("SaveDocumentAttribute", StringComparison.Ordinal)
                            || attrName.EndsWith("SaveObject", StringComparison.Ordinal)
                            || attrName.EndsWith("SaveObjectAttribute", StringComparison.Ordinal);
                    });
                if (!hasSaveAttr)
                {
                    continue;
                }

                candidateSources.Add(text);
                foreach (var cls in tree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>())
                {
                    bool isSaveDoc = cls.AttributeLists
                        .SelectMany(al => al.Attributes)
                        .Any(a =>
                        {
                            string attrName = a.Name.ToString();
                            return attrName.EndsWith("SaveDocument", StringComparison.Ordinal)
                                || attrName.EndsWith("SaveDocumentAttribute", StringComparison.Ordinal);
                        });
                    if (isSaveDoc)
                    {
                        string className = cls.Identifier.ValueText;
                        string stem = className.EndsWith("Data", StringComparison.Ordinal)
                            ? className.Substring(0, className.Length - "Data".Length)
                            : className;
                        expectedCodecHints.Add("ET." + stem + "DocumentCodec.g.cs");
                    }
                }
            }

            Assert.That(expectedCodecHints, Is.Not.Empty, "Expected at least one production [SaveDocument] type under Game/Module/.");
            Run run = GenerateCore(true, candidateSources.ToArray());
            AssertClean(run);
            var generated = run.Result.Results.Single().GeneratedSources;
            Assert.That(generated.Select(g => g.HintName).OrderBy(s => s), Is.EqualTo(expectedCodecHints.Distinct().OrderBy(s => s)));
            string generatedPath = typeof(SaveDocumentGeneratorTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(a => a.Key == "CompilerGeneratedFilesOutputPath").Value;
            foreach (var source in generated)
            {
                string text = source.SourceText.ToString();
                Assert.That(text, Is.Not.Empty);
                Assert.That(text, Does.Contain("default: reader.Skip(kind, valueEnd, tag, depth); break;"));
                foreach (string forbidden in new[] { "Preferences", "ToServerData", "UnityEngine", "ES3", "Nino", "MarkDirty", "BindData", "PostData" })
                    Assert.That(text, Does.Not.Contain(forbidden));
                string disk = Path.Combine(generatedPath, "Share.SourceGenerator/ET.Generator.SaveDocumentGenerator", source.HintName);
                Assert.That(File.ReadAllText(disk).TrimStart('\ufeff'), Is.EqualTo(text.TrimStart('\ufeff')));
            }
            foreach (string file in new[] { "Tlv/SaveTlv.cs", "Tlv/SaveTlvReader.cs", "Tlv/SaveTlvWriter.cs" })
                foreach (string forbidden in new[] { "UnityEngine", "ES3", "Nino", "System.Linq", "System.Reflection", "Entity" })
                    Assert.That(Read(Persistence + file), Does.Not.Contain(forbidden));
        }

        [Test]
        public void ProductionSaveDocumentsAndRegistrationsSatisfySchemaInvariants()
        {
            var registrations = PlayerDataModuleCatalog.CreateDefaultRegistrations();
            Assert.That(registrations, Is.Not.Empty, "Expected at least one persistent module registration.");
            Assert.That(registrations.Select(r => r.ModuleId).Distinct().Count(), Is.EqualTo(registrations.Count),
                "Duplicate ModuleId detected in PlayerDataModuleCatalog.CreateDefaultRegistrations().");

            for (int i = 0; i < registrations.Count; i++)
            {
                PlayerDataModuleRegistration reg = registrations[i];
                Assert.That(reg.ModuleId, Is.GreaterThanOrEqualTo(0));
                Assert.That(reg.SchemaVersion, Is.GreaterThanOrEqualTo(1));
                Assert.That(reg.ModuleType, Is.Not.Null);
                Assert.That(reg.DataType, Is.Not.Null);
                if (i > 0)
                {
                    PlayerDataModuleRegistration prev = registrations[i - 1];
                    bool ordered = prev.Sort < reg.Sort || (prev.Sort == reg.Sort && prev.ModuleId < reg.ModuleId);
                    Assert.That(ordered, Is.True,
                        $"Registrations must be sorted by (Sort, ModuleId), but ({prev.Sort},{prev.ModuleId}) preceded ({reg.Sort},{reg.ModuleId}).");
                }
            }

            Assembly prodAssembly = typeof(PlayerModuleData).Assembly;
            Type[] saveDocs = prodAssembly.GetTypes()
                .Where(t => t.IsDefined(typeof(SaveDocumentAttribute), false))
                .ToArray();
            Assert.That(saveDocs, Is.Not.Empty, "Expected at least one [SaveDocument] type in production assembly.");

            foreach (Type docType in saveDocs)
            {
                var docAttr = (SaveDocumentAttribute)docType.GetCustomAttributes(typeof(SaveDocumentAttribute), false)[0];
                Assert.That(Enum.IsDefined(typeof(GameModuleEnum), docAttr.Module), Is.True,
                    $"{docType.FullName} uses undefined GameModuleEnum value {docAttr.Module}.");
                Assert.That((int)docAttr.Module, Is.GreaterThanOrEqualTo(0));
                AssertSaveFieldsInvariant(docType, docAttr.MaxTag);
            }

            foreach (Type objType in prodAssembly.GetTypes().Where(t => t.IsDefined(typeof(SaveObjectAttribute), false)))
            {
                var objAttr = (SaveObjectAttribute)objType.GetCustomAttributes(typeof(SaveObjectAttribute), false)[0];
                AssertSaveFieldsInvariant(objType, objAttr.MaxTag);
            }

            foreach (Type moduleType in prodAssembly.GetTypes().Where(t => t.IsDefined(typeof(GameModuleAttribute), false)))
            {
                var moduleAttr = (GameModuleAttribute)moduleType.GetCustomAttributes(typeof(GameModuleAttribute), false)[0];
                var getSetAttr = (GetSetDataClassAttribute)moduleType.GetCustomAttributes(typeof(GetSetDataClassAttribute), false).FirstOrDefault();
                Type dataType = getSetAttr?.DataType;
                if (dataType != null && dataType.IsDefined(typeof(SaveDocumentAttribute), false))
                {
                    var docAttr = (SaveDocumentAttribute)dataType.GetCustomAttributes(typeof(SaveDocumentAttribute), false)[0];
                    Assert.That(moduleAttr.ModuleID, Is.EqualTo((int)docAttr.Module),
                        $"[GameModule] ID ({moduleAttr.ModuleID}) on {moduleType.Name} must match [SaveDocument] ID ({(int)docAttr.Module}) on {dataType.Name}.");
                    Assert.That(
                        registrations.Any(r => r.ModuleType == moduleType && r.ModuleId == moduleAttr.ModuleID && r.DataType == dataType),
                        Is.True,
                        $"Expected PlayerDataModuleCatalog to register {moduleType.Name} (ModuleId={moduleAttr.ModuleID}, DataType={dataType.Name}).");
                }
                else if (moduleAttr.CodecType != null)
                {
                    Assert.That(
                        registrations.Any(r => r.ModuleType == moduleType && r.ModuleId == moduleAttr.ModuleID),
                        Is.True,
                        $"Expected PlayerDataModuleCatalog to register custom codec module {moduleType.Name} (ModuleId={moduleAttr.ModuleID}).");
                }
            }

            string generatedPath = typeof(SaveDocumentGeneratorTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(a => a.Key == "CompilerGeneratedFilesOutputPath").Value;
            string catalogFile = Path.Combine(generatedPath, "Share.SourceGenerator/ET.Generator.SaveDocumentGenerator/ET.PlayerDataModuleCatalog.g.cs");
            Assert.That(File.Exists(catalogFile), Is.True);
        }

        [Test]
        public void PrivateFixture_FieldFreezeVersionCompatibilityAndMultiModuleRegistration()
        {
            const string v1Source = @"
namespace ET {
    [SaveDocument(GameModuleEnum.Hunting, 3)]
    public class HuntingModuleData {
        [SaveField(1)] public int Level = 1;
        [SaveField(2)] public string LegacyTitle = ""Novice"";
        [SaveField(3)] public long Exp = 10;
    }
}";
            const string v2Source = @"
namespace ET {
    [SaveDocument(GameModuleEnum.Hunting, 4)]
    public class HuntingModuleData {
        [SaveField(1)] public int Level = 1;
        [SaveField(3)] public long Exp = 10;
        [SaveField(4)] public int Prestige = 77;
    }
}";
            Assembly v1Asm = EmitGeneratedAssembly(v1Source, "FixtureCompatV1");
            Assembly v2Asm = EmitGeneratedAssembly(v2Source, "FixtureCompatV2");

            Type v1DataType = v1Asm.GetType("ET.HuntingModuleData", true);
            Type v1CodecType = v1Asm.GetType("ET.HuntingModuleDocumentCodec", true);
            object v1Codec = Activator.CreateInstance(v1CodecType);
            object v1Data = Activator.CreateInstance(v1DataType);
            v1DataType.GetField("Level").SetValue(v1Data, 12);
            v1DataType.GetField("LegacyTitle").SetValue(v1Data, "Master");
            v1DataType.GetField("Exp").SetValue(v1Data, 500L);
            byte[] v1Payload = (byte[])v1CodecType.GetMethod("Encode").Invoke(v1Codec, new[] { v1Data });

            // V1 -> V2: retired tag 2 skipped, existing tags 1 & 3 preserved, new tag 4 uses default 77
            Type v2DataType = v2Asm.GetType("ET.HuntingModuleData", true);
            Type v2CodecType = v2Asm.GetType("ET.HuntingModuleDocumentCodec", true);
            object v2Codec = Activator.CreateInstance(v2CodecType);
            object decodedInV2 = v2CodecType.GetMethod("Decode").Invoke(v2Codec, new object[] { v1Payload });
            Assert.That(v2DataType.GetField("Level").GetValue(decodedInV2), Is.EqualTo(12));
            Assert.That(v2DataType.GetField("Exp").GetValue(decodedInV2), Is.EqualTo(500L));
            Assert.That(v2DataType.GetField("Prestige").GetValue(decodedInV2), Is.EqualTo(77));

            // V2 -> V1: unknown tag 4 skipped forward-compatibly, tag 2 falls back to V1 default
            v2DataType.GetField("Prestige").SetValue(decodedInV2, 999);
            byte[] v2Payload = (byte[])v2CodecType.GetMethod("Encode").Invoke(v2Codec, new[] { decodedInV2 });
            object decodedInV1 = v1CodecType.GetMethod("Decode").Invoke(v1Codec, new object[] { v2Payload });
            Assert.That(v1DataType.GetField("Level").GetValue(decodedInV1), Is.EqualTo(12));
            Assert.That(v1DataType.GetField("Exp").GetValue(decodedInV1), Is.EqualTo(500L));
            Assert.That(v1DataType.GetField("LegacyTitle").GetValue(decodedInV1), Is.EqualTo("Novice"));

            // Frozen field tag ordering on private fixture
            var v2Fields = v2DataType.GetFields()
                .Where(f => f.GetCustomAttributes(false).Any(a => a.GetType().Name == "SaveFieldAttribute"))
                .OrderBy(f => (int)f.GetCustomAttributes(false).Single(a => a.GetType().Name == "SaveFieldAttribute").GetType().GetProperty("Tag").GetValue(
                    f.GetCustomAttributes(false).Single(a => a.GetType().Name == "SaveFieldAttribute")))
                .Select(f => f.Name)
                .ToArray();
            Assert.That(v2Fields, Is.EqualTo(new[] { "Level", "Exp", "Prestige" }));
        }

        [Test]
        public void StandardCollections_IntListStringListStringIntMap_GenerateAndRoundTrip()
        {
            const string modelSource = @"
using System.Collections.Generic;
namespace ET {
    [SaveDocument(GameModuleEnum.Hunting, 3)]
    public class HuntingModuleData {
        [SaveField(1)] public List<int> Ints = new List<int>();
        [SaveField(2)] public List<string> Strings = new List<string>();
        [SaveField(3)] public Dictionary<string, int> Map = new Dictionary<string, int>();
    }
}";
            Assembly asm = EmitGeneratedAssembly(modelSource, "StandardCollectionsCodecAsm");
            Type dataType = asm.GetType("ET.HuntingModuleData", true);
            Type codecType = asm.GetType("ET.HuntingModuleDocumentCodec", true);
            object codec = Activator.CreateInstance(codecType);
            MethodInfo encode = codecType.GetMethod("Encode");
            MethodInfo decode = codecType.GetMethod("Decode");

            // Populated round-trip + canonical ordinal map ordering independent of insertion order
            object srcA = Activator.CreateInstance(dataType);
            var intsA = new List<int> { int.MinValue, -1, 0, 42, int.MaxValue };
            var stringsA = new List<string> { "", "alpha", "中文\U0001F680", "omega" };
            var mapA = new Dictionary<string, int> { ["z"] = -10, [""] = 0, ["中文"] = int.MaxValue, ["A"] = int.MinValue };
            dataType.GetField("Ints").SetValue(srcA, intsA);
            dataType.GetField("Strings").SetValue(srcA, stringsA);
            dataType.GetField("Map").SetValue(srcA, mapA);

            byte[] payloadA = (byte[])encode.Invoke(codec, new[] { srcA });
            object dstA = decode.Invoke(codec, new object[] { payloadA });
            var outInts = (List<int>)dataType.GetField("Ints").GetValue(dstA);
            var outStrings = (List<string>)dataType.GetField("Strings").GetValue(dstA);
            var outMap = (Dictionary<string, int>)dataType.GetField("Map").GetValue(dstA);

            Assert.That(outInts, Is.EqualTo(intsA));
            Assert.That(outInts, Is.Not.SameAs(intsA));
            Assert.That(outStrings, Is.EqualTo(stringsA));
            Assert.That(outStrings, Is.Not.SameAs(stringsA));
            Assert.That(outMap, Is.EquivalentTo(mapA));
            Assert.That(outMap, Is.Not.SameAs(mapA));

            object srcB = Activator.CreateInstance(dataType);
            dataType.GetField("Ints").SetValue(srcB, new List<int>(intsA));
            dataType.GetField("Strings").SetValue(srcB, new List<string>(stringsA));
            dataType.GetField("Map").SetValue(srcB, new Dictionary<string, int> { ["A"] = int.MinValue, ["中文"] = int.MaxValue, [""] = 0, ["z"] = -10 });
            byte[] payloadB = (byte[])encode.Invoke(codec, new[] { srcB });
            Assert.That(payloadB, Is.EqualTo(payloadA), "StringIntMap encoding must be deterministic regardless of insertion order.");

            // Empty collections round-trip
            object emptySrc = Activator.CreateInstance(dataType);
            object emptyDst = decode.Invoke(codec, new object[] { (byte[])encode.Invoke(codec, new[] { emptySrc }) });
            Assert.That((List<int>)dataType.GetField("Ints").GetValue(emptyDst), Is.Empty);
            Assert.That((List<string>)dataType.GetField("Strings").GetValue(emptyDst), Is.Empty);
            Assert.That((Dictionary<string, int>)dataType.GetField("Map").GetValue(emptyDst), Is.Empty);

            // Null collections encode as empty and decode as non-null empty containers
            object nullSrc = Activator.CreateInstance(dataType);
            dataType.GetField("Ints").SetValue(nullSrc, null);
            dataType.GetField("Strings").SetValue(nullSrc, null);
            dataType.GetField("Map").SetValue(nullSrc, null);
            object nullDst = decode.Invoke(codec, new object[] { (byte[])encode.Invoke(codec, new[] { nullSrc }) });
            Assert.That((List<int>)dataType.GetField("Ints").GetValue(nullDst), Is.Not.Null.And.Empty);
            Assert.That((List<string>)dataType.GetField("Strings").GetValue(nullDst), Is.Not.Null.And.Empty);
            Assert.That((Dictionary<string, int>)dataType.GetField("Map").GetValue(nullDst), Is.Not.Null.And.Empty);
        }

        private static Assembly EmitGeneratedAssembly(string source, string assemblyName)
        {
            Run run = Generate(source);
            AssertClean(run);
            var compilation = run.Compilation.WithAssemblyName(assemblyName);
            using var ms = new MemoryStream();
            var emit = compilation.Emit(ms);
            Assert.That(emit.Success, Is.True, string.Join("\n", emit.Diagnostics));
            return Assembly.Load(ms.ToArray());
        }

        private static void AssertSaveFieldsInvariant(Type type, int maxTag)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => f.IsDefined(typeof(SaveFieldAttribute), false))
                .ToArray();
            var seenTags = new HashSet<int>();
            int highestTag = 0;
            foreach (FieldInfo field in fields)
            {
                var attr = (SaveFieldAttribute)field.GetCustomAttributes(typeof(SaveFieldAttribute), false)[0];
                Assert.That(attr.Tag, Is.InRange(1, 65535),
                    $"{type.Name}.{field.Name} has invalid [SaveField({attr.Tag})]; tag must be >= 1 and <= 65535.");
                Assert.That(seenTags.Add(attr.Tag), Is.True,
                    $"{type.Name}.{field.Name} reuses duplicate [SaveField({attr.Tag})].");
                if (attr.Tag > highestTag) highestTag = attr.Tag;
            }

            if (fields.Length > 0)
            {
                Assert.That(maxTag, Is.GreaterThanOrEqualTo(highestTag),
                    $"{type.Name} MaxTag ({maxTag}) must be >= max [SaveField] tag ({highestTag}).");
            }
        }

        [Test]
        public void ModuleCatalogGeneratorDiscoversModulesAndValidatesContracts()
        {
            const string catalogFixture = @"
using System;
using System.Collections.Generic;
namespace ET {
 public enum GameModuleSortEnum { Player = 0, UnLock1 = 1, UnLock2 = 2 }
 public class GameModuleAttribute : Attribute {
  public GameModuleAttribute(int id, int sort, Type codecType = null) {}
 }
 public class GetSetDataClassAttribute : Attribute {
  public GetSetDataClassAttribute(Type dataType) {}
 }
 public sealed class PlayerDataModuleRegistration {}
 public static partial class PlayerDataModuleCatalog {
  public static partial IReadOnlyList<PlayerDataModuleRegistration> CreateDefaultRegistrations();
  private static PlayerDataModuleRegistration Create<TData>(Type moduleType, int moduleId, int sort, IPlayerDocumentCodec<TData> codec) => new PlayerDataModuleRegistration();
 }
}";
            const string validModules = @"
namespace ET {
 [SaveDocument(GameModuleEnum.Rank, 1)] public class RankModuleData { [SaveField(1)] public int Score; }
 [GameModule((int)GameModuleEnum.Rank, (int)GameModuleSortEnum.UnLock2)]
 [GetSetDataClass(typeof(RankModuleData))]
 public sealed class RankModule {}

 public class CustomData {}
 public sealed class CustomCodec : IPlayerDocumentCodec<CustomData> {
  public int ModuleId => (int)GameModuleEnum.Player;
  public int SchemaVersion => 1;
  public CustomData CreateDefault() => new CustomData();
  public byte[] Encode(CustomData d) => new byte[0];
  public CustomData Decode(byte[] b) => new CustomData();
 }
 [GameModule((int)GameModuleEnum.Player, (int)GameModuleSortEnum.Player, codecType: typeof(CustomCodec))]
 [GetSetDataClass(typeof(CustomData))]
 public sealed class PlayerModule {}

 public class PositionalData {}
 public sealed class PositionalCodec : IPlayerDocumentCodec<PositionalData> {
  public int ModuleId => (int)GameModuleEnum.ChapterAchievement;
  public int SchemaVersion => 1;
  public PositionalData CreateDefault() => new PositionalData();
  public byte[] Encode(PositionalData d) => new byte[0];
  public PositionalData Decode(byte[] b) => new PositionalData();
 }
 [GameModule((int)GameModuleEnum.ChapterAchievement, (int)GameModuleSortEnum.UnLock1, typeof(PositionalCodec))]
 [GetSetDataClass(typeof(PositionalData))]
 public sealed class ChapterAchievementModule {}

 [GameModule((int)GameModuleEnum.Task, (int)GameModuleSortEnum.UnLock1)]
 public sealed class NonPersistentModule {}
}";
            Run validRun = Generate(catalogFixture, validModules);
            AssertClean(validRun);
            var catalogSource = validRun.Result.Results.Single().GeneratedSources
                .Single(s => s.HintName == "ET.PlayerDataModuleCatalog.g.cs").SourceText.ToString();
            Assert.That(catalogSource, Does.Contain("Create(typeof(global::ET.PlayerModule), 0, 0, new global::ET.CustomCodec())"));
            Assert.That(catalogSource, Does.Contain("Create(typeof(global::ET.ChapterAchievementModule), 8, 1, new global::ET.PositionalCodec())"));
            Assert.That(catalogSource, Does.Contain("Create(typeof(global::ET.RankModule), 3, 2, new global::ET.RankModuleDocumentCodec())"));
            Assert.That(catalogSource, Does.Not.Contain("NonPersistentModule"));
            Assert.That(catalogSource, Does.Not.Contain("CreateDefaultModuleDescriptors"));
            Assert.That(catalogSource, Does.Not.Contain("StorageScope"));
            Assert.That(catalogSource.IndexOf("PlayerModule", StringComparison.Ordinal),
                Is.LessThan(catalogSource.IndexOf("ChapterAchievementModule", StringComparison.Ordinal)));
            Assert.That(catalogSource.IndexOf("ChapterAchievementModule", StringComparison.Ordinal),
                Is.LessThan(catalogSource.IndexOf("RankModule", StringComparison.Ordinal)));

            // PDS016: codecType alongside [SaveDocument]
            Run conflictRun = Generate(catalogFixture, @"
namespace ET {
 [SaveDocument(GameModuleEnum.Rank, 1)] public class RankModuleData { [SaveField(1)] public int Score; }
 public sealed class ManualCodec : IPlayerDocumentCodec<RankModuleData> {
  public int ModuleId => 3; public int SchemaVersion => 1;
  public RankModuleData CreateDefault() => new RankModuleData();
  public byte[] Encode(RankModuleData d) => new byte[0];
  public RankModuleData Decode(byte[] b) => new RankModuleData();
 }
 [GameModule((int)GameModuleEnum.Rank, 1, codecType: typeof(ManualCodec))]
 [GetSetDataClass(typeof(RankModuleData))]
 public sealed class RankModule {}
}");
            Assert.That(conflictRun.Diagnostics.Select(d => d.Id), Does.Contain("PDS016"));

            // PDS016: invalid codecType (not implementing interface / no parameterless ctor / wrong TData)
            Run badCodecRun = Generate(catalogFixture, @"
namespace ET {
 public class OtherData {}
 public class NotACodec {}
 [GameModule(0, 0, codecType: typeof(NotACodec))]
 [GetSetDataClass(typeof(OtherData))]
 public sealed class BadModule1 {}
 public sealed class NoCtorCodec : IPlayerDocumentCodec<OtherData> {
  public NoCtorCodec(int x) {}
  public int ModuleId => 1; public int SchemaVersion => 1;
  public OtherData CreateDefault() => new OtherData();
  public byte[] Encode(OtherData d) => new byte[0];
  public OtherData Decode(byte[] b) => new OtherData();
 }
 [GameModule(1, 1, codecType: typeof(NoCtorCodec))]
 [GetSetDataClass(typeof(OtherData))]
 public sealed class BadModule2 {}
}");
            Assert.That(badCodecRun.Diagnostics.Count(d => d.Id == "PDS016"), Is.EqualTo(2));

            // PDS017: module ID mismatch between [GameModule] and [SaveDocument]
            Run mismatchRun = Generate(catalogFixture, @"
namespace ET {
 [SaveDocument(GameModuleEnum.Rank, 1)] public class RankModuleData { [SaveField(1)] public int Score; }
 [GameModule((int)GameModuleEnum.Player, 0)]
 [GetSetDataClass(typeof(RankModuleData))]
 public sealed class RankModule {}
}");
            Assert.That(mismatchRun.Diagnostics.Select(d => d.Id), Does.Contain("PDS017"));

            // PDS018: duplicate persistent module ID
            Run duplicateRun = Generate(catalogFixture, @"
namespace ET {
 public class D1 {} public class D2 {}
 public sealed class C1 : IPlayerDocumentCodec<D1> {
  public int ModuleId => 0; public int SchemaVersion => 1;
  public D1 CreateDefault() => new D1(); public byte[] Encode(D1 d) => new byte[0]; public D1 Decode(byte[] b) => new D1();
 }
 public sealed class C2 : IPlayerDocumentCodec<D2> {
  public int ModuleId => 0; public int SchemaVersion => 1;
  public D2 CreateDefault() => new D2(); public byte[] Encode(D2 d) => new byte[0]; public D2 Decode(byte[] b) => new D2();
 }
 [GameModule(0, 0, codecType: typeof(C1))] public sealed class M1 {}
 [GameModule(0, 1, codecType: typeof(C2))] public sealed class M2 {}
}");
            Assert.That(duplicateRun.Diagnostics.Select(d => d.Id), Does.Contain("PDS018"));
        }

        [Test]
        public void ModuleIdentityResolverKeepsDualGeneratorsAlignedAndGuardsOdin()
        {
            const string dualFixture = @"
using System;
using System.Collections.Generic;
namespace ET {
 public class BaseAttribute : Attribute {}
 public class ObservableList<T> : List<T> {}
 public class ObservableDictionary<K, V> : Dictionary<K, V> {}
 public interface IPlayerDocumentCodec<T> { int ModuleId { get; } int SchemaVersion { get; } T CreateDefault(); byte[] Encode(T document); T Decode(byte[] bytes); }
 public interface IPlayerDataStore { void MarkDirty(int moduleId); }
 public enum TimeWheelCycle { None = 0, Daily = 1 }
 public enum GameModuleSortEnum { Player = 0, UnLock1 = 1, UnLock2 = 2 }
 public class GameModuleAttribute : Attribute {
  public GameModuleAttribute(int inModuleID, int inModuleSort, Type codecType = null) {}
 }
 public sealed class PlayerDataModuleRegistration {}
 public static partial class PlayerDataModuleCatalog {
  public static partial IReadOnlyList<PlayerDataModuleRegistration> CreateDefaultRegistrations();
  private static PlayerDataModuleRegistration Create<TData>(Type moduleType, int moduleId, int sort, IPlayerDocumentCodec<TData> codec) => new PlayerDataModuleRegistration();
 }
}";
            const string modules = @"
namespace ET {
 [SaveDocument(GameModuleEnum.Task, 1)]
 public class TaskModuleData {
  [SaveField(1)]
  [NoEventModuleData]
  public int Count;
 }

 [GameModule(inModuleSort: (int)GameModuleSortEnum.UnLock1, inModuleID: (int)GameModuleEnum.Task)]
 [GetSetDataClass(typeof(TaskModuleData))]
 public partial class TaskModule {
  private TaskModuleData taskModuleData;
 }

 [SaveDocument(GameModuleEnum.ChapterAchievement, 1)]
 public class ChapterAchievementModuleData {
  [SaveField(1)]
  [NoEventModuleData]
  public int Level;
 }

 [GameModule((int)GameModuleEnum.ChapterAchievement, (int)GameModuleSortEnum.UnLock2)]
 public partial class ChapterAchievementModule {}

 [GetSetDataClass(typeof(ChapterAchievementModuleData))]
 public partial class ChapterAchievementModule {}

 public partial class ChapterAchievementModule {
  private ChapterAchievementModuleData customData;
 }
}";
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            string[] sources = {
                dualFixture,
                Read(Persistence + "SaveAttributes.cs"),
                Read(Persistence + "Tlv/SaveTlv.cs"),
                Read(Persistence + "Tlv/SaveTlvReader.cs"),
                Read(Persistence + "Tlv/SaveTlvWriter.cs"),
                SyntheticGameModuleEnum,
                Read(Module + "Common/Attribute.cs"),
                modules
            };
            SyntaxTree[] trees = sources.Select((s, i) => CSharpSyntaxTree.ParseText(s, parse, "dual" + i + ".cs")).ToArray();
            string[] platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator);
            MetadataReference[] references = platform.Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) ||
                new[] { "mscorlib.dll", "netstandard.dll" }.Contains(Path.GetFileName(p))).Select(p => MetadataReference.CreateFromFile(p)).ToArray();
            var compilation = CSharpCompilation.Create("DualGeneratorFixture", trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            GeneratorDriver driver = CSharpGeneratorDriver.Create(
                new ISourceGenerator[] { new SaveDocumentGenerator(), new ModuleDataGetSetGenerator() },
                parseOptions: parse);
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output, out System.Collections.Immutable.ImmutableArray<Diagnostic> diagnostics);
            Run run = new Run { Result = driver.GetRunResult(), Compilation = output, Diagnostics = diagnostics.ToArray() };
            AssertClean(run);

            var allGenerated = run.Result.Results.SelectMany(r => r.GeneratedSources).ToArray();
            string catalogSource = allGenerated.Single(s => s.HintName == "ET.PlayerDataModuleCatalog.g.cs").SourceText.ToString();
            string swappedSource = allGenerated.Single(s => s.HintName == "ET.TaskModule.GetSetDataClass.g.cs").SourceText.ToString();
            string splitSource = allGenerated.Single(s => s.HintName == "ET.ChapterAchievementModule.GetSetDataClass.g.cs").SourceText.ToString();

            Assert.That(catalogSource, Does.Contain("Create(typeof(global::ET.TaskModule), 5, 1, new global::ET.TaskModuleDocumentCodec())"));
            Assert.That(swappedSource, Does.Contain("private const int ModuleId = 5;"));
            Assert.That(swappedSource, Does.Contain("this.store.MarkDirty(ModuleId);"));

            Assert.That(catalogSource, Does.Contain("Create(typeof(global::ET.ChapterAchievementModule), 8, 2, new global::ET.ChapterAchievementModuleDocumentCodec())"));
            Assert.That(splitSource, Does.Contain("private const int ModuleId = 8;"));
            Assert.That(splitSource, Does.Contain("this.customData = data;"));

            foreach (string getSetSource in new[] { swappedSource, splitSource })
            {
                Assert.That(getSetSource, Does.Match(@"#if UNITY_EDITOR\r?\n\s*using Sirenix\.OdinInspector;\r?\n#endif"));
                Assert.That(getSetSource, Does.Match(@"#if UNITY_EDITOR\r?\n\s*\[ShowInInspector\]\r?\n#endif"));
            }
        }
    }
}
