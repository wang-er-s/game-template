using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace ET.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class FrameworkBusinessDependencyAnalyzer : DiagnosticAnalyzer
    {
        private const string FrameworkDirectory = "Game/Framework";

        private static readonly string[] AllowedGameDirectories =
        {
            "Game/Framework",
            "Game/Persistence",
            "Game/Configs",
        };

        private static readonly HashSet<string> AllowedExternalAssemblyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "mscorlib",
            "netstandard",
            "System",
            "UnityEngine",
            "UnityEditor",
            "Unity.Core",
            "Unity.Loader",
            "Unity.ThirdParty",
            "Unity.TextMeshPro",
            "Unity.Mathematics",
            "Unity.InputSystem",
            "Unity.Burst",
            "Unity.Collections",
            "Unity.Jobs",
            "Unity.Timeline",
            "Unity.Addressables",
            "Unity.ResourceManager",
            "Unity.Localization",
            "Unity.Profiling.Core",
            "Unity.Cinemachine",
            "YIUIFramework",
            "YooAsset",
            "CatJson",
            "UIEffect",
            "IngameDebugConsole.Runtime",
            "DemiLib",
            "ICSharpCode.SharpZipLib",
            "com.bbbirder.directattribute",
        };

        private static readonly string[] AllowedExternalAssemblyPrefixes =
        {
            "System.",
            "UnityEngine.",
            "UnityEditor.",
            "Unity.RenderPipelines.",
            "Unity.2D.",
            "Unity.VisualScripting.",
            "Unity.Services.",
            "Unity.Networking.",
            "YIUIFramework.",
            "YooAsset.",
            "DOTween",
            "Sirenix.",
            "spine-",
            "MemoryPack",
            "Newtonsoft.",
            "NLog",
            "LitJson",
            "I2",
            "BBBirder.",
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(FrameworkBusinessDependencyAnalyzerRule.Rule);

        public override void Initialize(AnalysisContext context)
        {
            if (!AnalyzerGlobalSetting.EnableAnalyzer)
            {
                return;
            }

            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(analysisContext =>
            {
                if (AnalyzerHelper.IsAssemblyNeedAnalyze(analysisContext.Compilation.AssemblyName, AnalyzeAssembly.UnityGame))
                {
                    analysisContext.RegisterSemanticModelAction(this.AnalyzeSemanticModel);
                }
            });
        }

        private void AnalyzeSemanticModel(SemanticModelAnalysisContext context)
        {
            SyntaxTree tree = context.SemanticModel.SyntaxTree;
            if (!BoundaryAnalyzerHelper.IsPathInDirectorySegment(tree.FilePath, FrameworkDirectory))
            {
                return;
            }

            SyntaxNode root = tree.GetRoot(context.CancellationToken);
            SemanticModel semanticModel = context.SemanticModel;
            IAssemblySymbol currentAssembly = semanticModel.Compilation.Assembly;
            var reportedSpans = new HashSet<TextSpan>();
            var reportedMemberAccesses = new HashSet<SyntaxNode>();

            foreach (SyntaxNode node in root.DescendantNodes())
            {
                if (node is BaseTypeDeclarationSyntax typeDecl)
                {
                    INamedTypeSymbol? declaredType = semanticModel.GetDeclaredSymbol(typeDecl);
                    if (TryFindForbiddenSymbol(declaredType, currentAssembly, out string? forbiddenDir, out string? displayName))
                    {
                        ReportOnce(context, typeDecl.Identifier.GetLocation(), reportedSpans, forbiddenDir!, displayName!);
                    }

                    continue;
                }

                if (node is ImplicitObjectCreationExpressionSyntax implicitNew)
                {
                    ITypeSymbol? createdType = semanticModel.GetTypeInfo(implicitNew).Type;
                    if (TryFindForbiddenSymbol(createdType, currentAssembly, out string? forbiddenDir, out string? displayName))
                    {
                        ReportOnce(context, implicitNew.GetLocation(), reportedSpans, forbiddenDir!, displayName!);
                    }

                    continue;
                }

                if (node is not SimpleNameSyntax simpleName)
                {
                    continue;
                }

                if (simpleName is IdentifierNameSyntax id && id.IsVar)
                {
                    ITypeSymbol? inferredType = semanticModel.GetTypeInfo(id).Type;
                    if (inferredType != null
                        && !IsVarInitializerExplicitlyNamingForbiddenType(id, semanticModel, currentAssembly)
                        && TryFindForbiddenSymbol(inferredType, currentAssembly, out string? varDir, out string? varDisplay))
                    {
                        ReportOnce(context, id.GetLocation(), reportedSpans, varDir!, varDisplay!);
                    }

                    continue;
                }

                if (simpleName.Parent is MemberAccessExpressionSyntax parentMa
                    && parentMa.Name == simpleName
                    && reportedMemberAccesses.Contains(parentMa))
                {
                    continue;
                }

                ISymbol? symbol = GetReferencedSymbol(semanticModel, simpleName);
                if (symbol == null || IsIgnoredSymbolKind(symbol))
                {
                    continue;
                }

                if (TryFindForbiddenSymbol(symbol, currentAssembly, out string? matchedDir, out string? matchedName))
                {
                    ReportOnce(context, simpleName.GetLocation(), reportedSpans, matchedDir!, matchedName!);
                    MarkEnclosingMemberAccesses(simpleName, reportedMemberAccesses);
                }
            }
        }

        private static bool IsVarInitializerExplicitlyNamingForbiddenType(
            IdentifierNameSyntax varId,
            SemanticModel semanticModel,
            IAssemblySymbol currentAssembly)
        {
            if (varId.Parent is not VariableDeclarationSyntax varDecl)
            {
                return false;
            }

            foreach (VariableDeclaratorSyntax declarator in varDecl.Variables)
            {
                if (declarator.Initializer?.Value == null)
                {
                    continue;
                }

                foreach (SimpleNameSyntax innerName in declarator.Initializer.Value.DescendantNodesAndSelf().OfType<SimpleNameSyntax>())
                {
                    ISymbol? innerSymbol = GetReferencedSymbol(semanticModel, innerName);
                    if (innerSymbol != null
                        && !IsIgnoredSymbolKind(innerSymbol)
                        && TryFindForbiddenSymbol(innerSymbol, currentAssembly, out _, out _))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void MarkEnclosingMemberAccesses(SimpleNameSyntax node, HashSet<SyntaxNode> reportedMemberAccesses)
        {
            SyntaxNode current = node;
            while (current.Parent is MemberAccessExpressionSyntax ma && ma.Expression == current)
            {
                reportedMemberAccesses.Add(ma);
                current = ma;
            }
        }

        private static ISymbol? GetReferencedSymbol(SemanticModel semanticModel, SimpleNameSyntax simpleName)
        {
            IAliasSymbol? aliasSymbol = semanticModel.GetAliasInfo(simpleName);
            if (aliasSymbol != null)
            {
                return aliasSymbol.Target;
            }

            SymbolInfo info = semanticModel.GetSymbolInfo(simpleName);
            if (info.Symbol != null)
            {
                return info.Symbol;
            }

            return info.CandidateSymbols.Length > 0 ? info.CandidateSymbols[0] : null;
        }

        private static bool IsIgnoredSymbolKind(ISymbol symbol)
        {
            return symbol is INamespaceSymbol
                or ILocalSymbol
                or IParameterSymbol
                or ILabelSymbol
                or IRangeVariableSymbol
                or ITypeParameterSymbol;
        }

        private static bool TryFindForbiddenSymbol(
            ISymbol? symbol,
            IAssemblySymbol currentAssembly,
            out string? forbiddenDir,
            out string? displayName)
        {
            forbiddenDir = null;
            displayName = null;
            if (symbol == null)
            {
                return false;
            }

            if (symbol is IAliasSymbol alias)
            {
                return TryFindForbiddenSymbol(alias.Target, currentAssembly, out forbiddenDir, out displayName);
            }

            if (symbol is IArrayTypeSymbol arrayType)
            {
                return TryFindForbiddenSymbol(arrayType.ElementType, currentAssembly, out forbiddenDir, out displayName);
            }

            if (symbol is IPointerTypeSymbol pointerType)
            {
                return TryFindForbiddenSymbol(pointerType.PointedAtType, currentAssembly, out forbiddenDir, out displayName);
            }

            if (TryGetForbiddenSourceDirectory(symbol, out forbiddenDir))
            {
                displayName = FormatSymbolName(symbol);
                return true;
            }

            if (TryGetForbiddenExternalAssembly(symbol, currentAssembly, out forbiddenDir))
            {
                displayName = FormatSymbolName(symbol);
                return true;
            }

            if (symbol is IMethodSymbol method)
            {
                if (method.ReducedFrom != null
                    && TryFindForbiddenSymbol(method.ReducedFrom, currentAssembly, out forbiddenDir, out displayName))
                {
                    return true;
                }

                if (method.ContainingType != null
                    && TryFindForbiddenSymbol(method.ContainingType, currentAssembly, out forbiddenDir, out displayName))
                {
                    return true;
                }
            }

            if (symbol.ContainingType != null
                && TryFindForbiddenSymbol(symbol.ContainingType, currentAssembly, out forbiddenDir, out displayName))
            {
                return true;
            }

            return false;
        }

        private static bool TryGetForbiddenSourceDirectory(ISymbol symbol, out string? forbiddenDir)
        {
            if (CheckSourceReferences(symbol, out forbiddenDir))
            {
                return true;
            }

            ISymbol original = symbol.OriginalDefinition;
            if (!SymbolEqualityComparer.Default.Equals(original, symbol)
                && CheckSourceReferences(original, out forbiddenDir))
            {
                return true;
            }

            forbiddenDir = null;
            return false;
        }

        private static bool CheckSourceReferences(ISymbol symbol, out string? forbiddenDir)
        {
            foreach (SyntaxReference syntaxRef in symbol.DeclaringSyntaxReferences)
            {
                if (TryExtractNonWhitelistedGameDirectory(syntaxRef.SyntaxTree.FilePath, out forbiddenDir))
                {
                    return true;
                }
            }

            forbiddenDir = null;
            return false;
        }

        private static bool TryExtractNonWhitelistedGameDirectory(string? filePath, out string? forbiddenDir)
        {
            forbiddenDir = null;
            string normalized = BoundaryAnalyzerHelper.NormalizePath(filePath);
            if (normalized.Length == 0)
            {
                return false;
            }

            string? remainder = null;
            const string infixMarker = "/Assets/Scripts/Game/";
            const string prefixMarker = "Assets/Scripts/Game/";
            int infixIndex = normalized.IndexOf(infixMarker, StringComparison.OrdinalIgnoreCase);
            if (infixIndex >= 0)
            {
                remainder = normalized.Substring(infixIndex + infixMarker.Length);
            }
            else if (normalized.StartsWith(prefixMarker, StringComparison.OrdinalIgnoreCase))
            {
                remainder = normalized.Substring(prefixMarker.Length);
            }
            else if (normalized.StartsWith("Game/", StringComparison.OrdinalIgnoreCase))
            {
                remainder = normalized.Substring("Game/".Length);
            }

            if (remainder == null)
            {
                return false;
            }

            int slashIndex = remainder.IndexOf('/');
            string subDir = slashIndex > 0 ? "Game/" + remainder.Substring(0, slashIndex) : "Game";
            for (int i = 0; i < AllowedGameDirectories.Length; i++)
            {
                if (string.Equals(subDir, AllowedGameDirectories[i], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            forbiddenDir = subDir;
            return true;
        }

        private static bool TryGetForbiddenExternalAssembly(
            ISymbol symbol,
            IAssemblySymbol currentAssembly,
            out string? forbiddenAssembly)
        {
            forbiddenAssembly = null;
            if (!symbol.DeclaringSyntaxReferences.IsEmpty
                || !symbol.OriginalDefinition.DeclaringSyntaxReferences.IsEmpty)
            {
                return false;
            }

            IAssemblySymbol? containingAssembly = symbol.ContainingAssembly;
            if (containingAssembly == null
                || SymbolEqualityComparer.Default.Equals(containingAssembly, currentAssembly))
            {
                return false;
            }

            string assemblyName = containingAssembly.Name;
            if (string.IsNullOrEmpty(assemblyName) || IsAllowedExternalAssembly(assemblyName))
            {
                return false;
            }

            forbiddenAssembly = "程序集 " + assemblyName;
            return true;
        }

        private static bool IsAllowedExternalAssembly(string assemblyName)
        {
            if (AllowedExternalAssemblyNames.Contains(assemblyName))
            {
                return true;
            }

            for (int i = 0; i < AllowedExternalAssemblyPrefixes.Length; i++)
            {
                if (assemblyName.StartsWith(AllowedExternalAssemblyPrefixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string FormatSymbolName(ISymbol symbol)
        {
            if (symbol.ContainingType != null && symbol is not ITypeSymbol)
            {
                return symbol.ContainingType.Name + "." + symbol.Name;
            }

            return symbol.Name;
        }

        private static void ReportOnce(
            SemanticModelAnalysisContext context,
            Location location,
            HashSet<TextSpan> reportedSpans,
            string forbiddenDir,
            string displayName)
        {
            if (reportedSpans.Add(location.SourceSpan))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    FrameworkBusinessDependencyAnalyzerRule.Rule,
                    location,
                    forbiddenDir,
                    displayName));
            }
        }
    }
}
