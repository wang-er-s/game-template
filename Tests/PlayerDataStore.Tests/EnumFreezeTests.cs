using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ET;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public class EnumFreezeTests
    {
        private static readonly Dictionary<string, int> TemplateBaselineValues = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Player"] = 0,
            ["Achievement"] = 1,
            ["SignIn"] = 2,
            ["Rank"] = 3,
            ["Backpack"] = 4,
            ["Task"] = 5,
        };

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

        internal static List<string> ValidateGameModuleEnumSource(string filePath, string sourceText)
        {
            var violations = new List<string>();
            SyntaxTree tree = CSharpSyntaxTree.ParseText(sourceText, new CSharpParseOptions(LanguageVersion.CSharp9), filePath);
            EnumDeclarationSyntax enumDecl = tree.GetRoot()
                .DescendantNodes()
                .OfType<EnumDeclarationSyntax>()
                .FirstOrDefault(e => string.Equals(e.Identifier.ValueText, "GameModuleEnum", StringComparison.Ordinal));

            if (enumDecl == null)
            {
                violations.Add(
                    $"{filePath}:1 - Missing enum GameModuleEnum declaration. " +
                    "Why: 存档系统依赖 GameModuleEnum 提供稳定的模块持久化编号。 " +
                    "Fix: 在 Unity/Assets/Scripts/Game/Module/Common/GameModuleEnum.cs 中定义 public enum GameModuleEnum 并为每个成员显式赋值。");
                return violations;
            }

            CSharpCompilation compilation = CSharpCompilation.Create(
                "GameModuleEnumCheck",
                new[] { tree },
                new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) },
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            SemanticModel model = compilation.GetSemanticModel(tree);

            var valueToFirstName = new Dictionary<long, string>();
            foreach (EnumMemberDeclarationSyntax member in enumDecl.Members)
            {
                string name = member.Identifier.ValueText;
                int line = member.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

                if (member.EqualsValue == null)
                {
                    violations.Add(
                        $"{filePath}:{line} - GameModuleEnum.{name} is missing an explicit integer assignment. " +
                        "Why: 未显式赋值的枚举成员在增删前面成员时会发生编号漂移，破坏老存档模块文件映射。 " +
                        $"Fix: 为 GameModuleEnum.{name} 显式指定唯一非负整数值（如 {name} = <unused_id>）。");
                }

                IFieldSymbol fieldSymbol = model.GetDeclaredSymbol(member);
                if (fieldSymbol == null || !fieldSymbol.HasConstantValue || fieldSymbol.ConstantValue == null)
                {
                    continue;
                }

                long numericValue = Convert.ToInt64(fieldSymbol.ConstantValue);
                if (numericValue < 0)
                {
                    violations.Add(
                        $"{filePath}:{line} - GameModuleEnum.{name} = {numericValue} must be non-negative. " +
                        "Why: 负数模块 ID 不符合存档槽位与文件名编号契约。 " +
                        $"Fix: 将 GameModuleEnum.{name} 改为非负且未占用的整数值。");
                }

                if (valueToFirstName.TryGetValue(numericValue, out string existingName))
                {
                    violations.Add(
                        $"{filePath}:{line} - GameModuleEnum.{name} duplicates numeric value {numericValue} already assigned to {existingName}. " +
                        "Why: 重复数值别名会导致多个模块映射到同一存档文档并互相覆盖。 " +
                        $"Fix: 为 GameModuleEnum.{name} 分配一个新的未占用非负整数值，勿与 {existingName} 复用。");
                }
                else
                {
                    valueToFirstName[numericValue] = name;
                }

                if (TemplateBaselineValues.TryGetValue(name, out int expectedBaseline) && numericValue != expectedBaseline)
                {
                    violations.Add(
                        $"{filePath}:{line} - GameModuleEnum.{name} drifted from baseline {expectedBaseline} to {numericValue}. " +
                        "Why: 玩家存档 TLV 持久化依赖既有 GameModuleEnum 显式整数值，重排或修改已有枚举值会破坏老存档反序列化。 " +
                        $"Fix: 恢复 GameModuleEnum.{name} = {expectedBaseline}；新增模块请追加新的未占用非负整数值。");
                }
            }

            return violations;
        }

        [Test]
        public void GameModuleEnum_HasExplicitNonNegativeUniqueValuesAndPreservesPresentBaselines()
        {
            const string relPath = "Unity/Assets/Scripts/Game/Module/Common/GameModuleEnum.cs";
            string fullPath = Path.Combine(Root, relPath);
            Assert.That(File.Exists(fullPath), Is.True, $"Missing {relPath}");

            List<string> sourceViolations = ValidateGameModuleEnumSource(relPath, File.ReadAllText(fullPath));
            Assert.That(sourceViolations, Is.Empty, string.Join(Environment.NewLine, sourceViolations));

            // Runtime reflection cross-check on compiled GameModuleEnum
            string[] names = Enum.GetNames(typeof(GameModuleEnum));
            var seenValues = new Dictionary<int, string>();
            foreach (string name in names)
            {
                int value = Convert.ToInt32(Enum.Parse(typeof(GameModuleEnum), name));
                Assert.That(value, Is.GreaterThanOrEqualTo(0),
                    $"GameModuleEnum.{name} = {value} must be non-negative. Why: 负数模块编号非法。 Fix: 修改为非负整数。");
                Assert.That(seenValues.ContainsKey(value), Is.False,
                    $"GameModuleEnum.{name} duplicates value {value}. Why: 重复枚举值会造成存档槽位冲突。 Fix: 分配唯一整数值。");
                seenValues[value] = name;

                if (TemplateBaselineValues.TryGetValue(name, out int expected))
                {
                    Assert.That(value, Is.EqualTo(expected),
                        $"GameModuleEnum.{name} value must remain {expected} (actual {value}). " +
                        "Why: 修改已有模板枚举值会破坏老存档反序列化。 " +
                        $"Fix: 恢复 GameModuleEnum.{name} = {expected}。");
                }
            }
        }

        [Test]
        public void Proof_GameModuleEnumValidator_AllowsNewOrRemovedModules_AndRejectsInvalidValues()
        {
            const string validExtended = @"
namespace ET
{
    public enum GameModuleEnum
    {
        Player = 0,
        Backpack = 4,
        NewMiniGame = 6,
        SeasonPass = 10,
    }
}";
            Assert.That(ValidateGameModuleEnumSource("GameModuleEnum.cs", validExtended), Is.Empty,
                "Adding new explicit non-negative modules or omitting unused baseline modules must be allowed.");

            const string invalidSource = @"
namespace ET
{
    public enum GameModuleEnum
    {
        Player = 99,
        ImplicitMember,
        NegativeMember = -1,
        DuplicateMember = 99,
    }
}";
            List<string> hits = ValidateGameModuleEnumSource("GameModuleEnum.cs", invalidSource);
            Assert.That(hits.Any(h => h.Contains("drifted from baseline")), Is.True);
            Assert.That(hits.Any(h => h.Contains("missing an explicit integer assignment")), Is.True);
            Assert.That(hits.Any(h => h.Contains("must be non-negative")), Is.True);
            Assert.That(hits.Any(h => h.Contains("duplicates numeric value")), Is.True);
            Assert.That(hits.All(h => h.Contains("Why:") && h.Contains("Fix:")), Is.True);
        }
    }
}
