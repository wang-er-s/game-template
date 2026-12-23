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
    public sealed class ModuleAudioUiBoundaryAnalyzer : DiagnosticAnalyzer
    {
        private const string ModuleDirectory = "Game/Module";
        private const string AllowRuleId = "module-no-audio-or-ui";

        private static readonly string[] ForbiddenDirectories =
        {
            "Game/Framework/Sound",
            "Game/Framework/UI",
            "Game/Framework/YIUI",
            "Game/YIUIComponent",
            "Game/YIUIGen",
        };

        private static readonly HashSet<string> ForbiddenTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "SoundComponent",
            "AudioSource",
            "AudioClip",
            "AudioListener",
            "AudioMixer",
            "AudioMixerGroup",
            "YIUIRootComponent",
            "YIUIMgrComponent",
            "YIUIPanelComponent",
            "YIUIWindowComponent",
            "YIUIComponent",
            "YIUIImageHelper",
            "YIUIResCacheComponent",
            "Canvas",
            "CanvasGroup",
            "CanvasScaler",
            "Graphic",
            "GraphicRaycaster",
            "Selectable",
            "TMP_Text",
            "TextMeshProUGUI",
            "TextMeshPro",
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(ModuleAudioUiBoundaryAnalyzerRule.Rule);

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
            if (!BoundaryAnalyzerHelper.IsPathInDirectorySegment(tree.FilePath, ModuleDirectory))
            {
                return;
            }

            SyntaxNode root = tree.GetRoot(context.CancellationToken);
            SemanticModel semanticModel = context.SemanticModel;
            BoundaryAnalyzerHelper.AllowCommentIndex allowIndex = BoundaryAnalyzerHelper.AllowCommentIndex.Create(tree, root);
            var reportedSpans = new HashSet<TextSpan>();
            var reportedQualifiedNodes = new HashSet<SyntaxNode>();
            var reportedMemberAccesses = new HashSet<SyntaxNode>();

            foreach (UsingDirectiveSyntax usingDirective in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
            {
                AnalyzeUsingDirective(context, semanticModel, usingDirective, allowIndex, reportedSpans);
            }

            foreach (SyntaxNode node in root.DescendantNodes())
            {
                if (IsInsideUsingDirective(node))
                {
                    continue;
                }

                if (node is QualifiedNameSyntax || node is MemberAccessExpressionSyntax)
                {
                    if (HasReportedAncestor(node, reportedQualifiedNodes))
                    {
                        continue;
                    }

                    if (node.Parent is QualifiedNameSyntax parentQ && HasForbiddenNamespacePrefix(parentQ))
                    {
                        continue;
                    }

                    if (node.Parent is MemberAccessExpressionSyntax parentMa
                        && parentMa.Expression == node
                        && HasForbiddenNamespacePrefix(parentMa))
                    {
                        continue;
                    }

                    var parts = new List<string>(4);
                    if (BoundaryAnalyzerHelper.TryGetNameChain(node, parts)
                        && parts.Count >= 2
                        && StartsWithForbiddenNamespace(parts))
                    {
                        ReportIfNotAllowed(
                            context,
                            node,
                            GetAllowScope(node),
                            allowIndex,
                            reportedSpans,
                            "限定名 '" + node + "'");
                        reportedQualifiedNodes.Add(node);
                        MarkEnclosingMemberAccesses(node, reportedMemberAccesses);
                    }

                    continue;
                }

                if (node is not SimpleNameSyntax simpleName)
                {
                    continue;
                }

                if (HasReportedAncestor(simpleName, reportedQualifiedNodes))
                {
                    continue;
                }

                if (simpleName.Parent is MemberAccessExpressionSyntax parentAccess
                    && parentAccess.Name == simpleName
                    && reportedMemberAccesses.Contains(parentAccess))
                {
                    continue;
                }

                bool insideAttributeName = IsInsideAttributeName(simpleName);
                ISymbol? symbol = GetReferencedSymbol(semanticModel, simpleName);

                if (symbol != null && symbol.Kind != SymbolKind.ErrorType && symbol is not IErrorTypeSymbol)
                {
                    if (IsIgnoredSymbolKind(symbol))
                    {
                        continue;
                    }

                    if (TryMatchForbiddenSymbol(symbol, checkShortTypeName: !insideAttributeName, out string? detail))
                    {
                        ReportIfNotAllowed(
                            context,
                            simpleName,
                            GetAllowScope(simpleName),
                            allowIndex,
                            reportedSpans,
                            detail!);
                        MarkEnclosingMemberAccesses(simpleName, reportedMemberAccesses);
                    }

                    continue;
                }

                // Offline fallback when UnityEngine.UI / UnityEngine.Audio / TMPro / YIUIFramework assemblies are absent.
                if (insideAttributeName)
                {
                    continue;
                }

                string typeName = simpleName.Identifier.ValueText;
                if (ForbiddenTypes.Contains(typeName) && (IsInTypePosition(simpleName) || IsMemberAccessReceiver(simpleName)))
                {
                    ReportIfNotAllowed(
                        context,
                        simpleName,
                        GetAllowScope(simpleName),
                        allowIndex,
                        reportedSpans,
                        "类型 '" + typeName + "'");
                    MarkEnclosingMemberAccesses(simpleName, reportedMemberAccesses);
                }
            }
        }

        private static void AnalyzeUsingDirective(
            SemanticModelAnalysisContext context,
            SemanticModel semanticModel,
            UsingDirectiveSyntax usingDirective,
            BoundaryAnalyzerHelper.AllowCommentIndex allowIndex,
            HashSet<TextSpan> reportedSpans)
        {
            if (usingDirective.Name == null)
            {
                return;
            }

            var parts = new List<string>(4);
            if (BoundaryAnalyzerHelper.TryGetNameChain(usingDirective.Name, parts))
            {
                if (StartsWithForbiddenNamespace(parts))
                {
                    ReportIfNotAllowed(
                        context,
                        usingDirective,
                        usingDirective,
                        allowIndex,
                        reportedSpans,
                        "命名空间 '" + usingDirective.Name + "'");
                    return;
                }

                if (parts.Count > 0 && ForbiddenTypes.Contains(parts[parts.Count - 1]))
                {
                    ReportIfNotAllowed(
                        context,
                        usingDirective,
                        usingDirective,
                        allowIndex,
                        reportedSpans,
                        "using 引用 '" + usingDirective.Name + "'");
                    return;
                }
            }

            SymbolInfo info = semanticModel.GetSymbolInfo(usingDirective.Name);
            ISymbol? symbol = info.Symbol ?? (info.CandidateSymbols.Length > 0 ? info.CandidateSymbols[0] : null);
            if (symbol != null
                && symbol.Kind != SymbolKind.ErrorType
                && symbol is not IErrorTypeSymbol
                && symbol is not INamespaceSymbol
                && TryMatchForbiddenSymbol(symbol, checkShortTypeName: true, out string? detail))
            {
                ReportIfNotAllowed(
                    context,
                    usingDirective,
                    usingDirective,
                    allowIndex,
                    reportedSpans,
                    detail!);
            }
        }

        private static bool TryMatchForbiddenSymbol(ISymbol? symbol, bool checkShortTypeName, out string? detail)
        {
            detail = null;
            if (symbol == null)
            {
                return false;
            }

            if (symbol is IAliasSymbol alias)
            {
                return TryMatchForbiddenSymbol(alias.Target, checkShortTypeName, out detail);
            }

            if (symbol is IArrayTypeSymbol arrayType)
            {
                return TryMatchForbiddenSymbol(arrayType.ElementType, checkShortTypeName, out detail);
            }

            if (symbol is IPointerTypeSymbol pointerType)
            {
                return TryMatchForbiddenSymbol(pointerType.PointedAtType, checkShortTypeName, out detail);
            }

            string ns = BoundaryAnalyzerHelper.GetFullNamespaceName(symbol.ContainingNamespace);
            if (IsForbiddenNamespaceName(ns))
            {
                detail = "命名空间 '" + ns + "' 中的 '" + symbol.Name + "'";
                return true;
            }

            if (BoundaryAnalyzerHelper.TryGetDeclaredForbiddenDirectory(symbol, ForbiddenDirectories, out string? dir))
            {
                detail = "目录 '" + dir + "' 中的 '" + symbol.Name + "'";
                return true;
            }

            if (symbol is ITypeSymbol typeSymbol)
            {
                for (ITypeSymbol? current = typeSymbol; current != null; current = current.BaseType)
                {
                    string baseNs = BoundaryAnalyzerHelper.GetFullNamespaceName(current.ContainingNamespace);
                    if (IsForbiddenNamespaceName(baseNs))
                    {
                        detail = "命名空间 '" + baseNs + "' 中的类型 '" + current.Name + "'";
                        return true;
                    }

                    if (checkShortTypeName && ForbiddenTypes.Contains(current.Name))
                    {
                        detail = "类型 '" + current.Name + "'";
                        return true;
                    }

                    if (BoundaryAnalyzerHelper.TryGetDeclaredForbiddenDirectory(current, ForbiddenDirectories, out string? baseDir))
                    {
                        detail = "目录 '" + baseDir + "' 中的类型 '" + current.Name + "'";
                        return true;
                    }
                }
            }

            if (symbol is IMethodSymbol method && method.ReducedFrom != null)
            {
                if (TryMatchForbiddenSymbol(method.ReducedFrom, checkShortTypeName, out detail))
                {
                    return true;
                }
            }

            if (symbol.ContainingType != null)
            {
                if (TryMatchForbiddenSymbol(symbol.ContainingType, checkShortTypeName, out detail))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsForbiddenNamespaceName(string ns)
        {
            if (string.IsNullOrEmpty(ns))
            {
                return false;
            }

            return string.Equals(ns, "UnityEngine.UI", StringComparison.Ordinal)
                || ns.StartsWith("UnityEngine.UI.", StringComparison.Ordinal)
                || string.Equals(ns, "TMPro", StringComparison.Ordinal)
                || ns.StartsWith("TMPro.", StringComparison.Ordinal)
                || string.Equals(ns, "YIUIFramework", StringComparison.Ordinal)
                || ns.StartsWith("YIUIFramework.", StringComparison.Ordinal);
        }

        private static bool StartsWithForbiddenNamespace(List<string> parts)
        {
            if (parts.Count == 0)
            {
                return false;
            }

            if (string.Equals(parts[0], "TMPro", StringComparison.Ordinal)
                || string.Equals(parts[0], "YIUIFramework", StringComparison.Ordinal))
            {
                return true;
            }

            return parts.Count >= 2
                && string.Equals(parts[0], "UnityEngine", StringComparison.Ordinal)
                && string.Equals(parts[1], "UI", StringComparison.Ordinal);
        }

        private static bool HasForbiddenNamespacePrefix(SyntaxNode node)
        {
            var parts = new List<string>(4);
            return BoundaryAnalyzerHelper.TryGetNameChain(node, parts)
                && parts.Count >= 2
                && StartsWithForbiddenNamespace(parts);
        }

        private static bool IsInsideUsingDirective(SyntaxNode node)
        {
            return node.AncestorsAndSelf().Any(n => n is UsingDirectiveSyntax);
        }

        private static bool IsInsideAttributeName(SyntaxNode node)
        {
            for (SyntaxNode? current = node; current != null; current = current.Parent)
            {
                if (current.Parent is AttributeSyntax attr && attr.Name == current)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsInTypePosition(SimpleNameSyntax simpleName)
        {
            SyntaxNode current = simpleName;
            while (current.Parent != null)
            {
                SyntaxNode parent = current.Parent;
                if (parent is QualifiedNameSyntax qn)
                {
                    if (qn.Right != current)
                    {
                        return false;
                    }

                    current = qn;
                    continue;
                }

                if (parent is AliasQualifiedNameSyntax aqn)
                {
                    if (aqn.Name != current)
                    {
                        return false;
                    }

                    current = aqn;
                    continue;
                }

                if (parent is ArrayTypeSyntax or NullableTypeSyntax or RefTypeSyntax or PointerTypeSyntax)
                {
                    current = parent;
                    continue;
                }

                switch (parent)
                {
                    case VariableDeclarationSyntax vd when vd.Type == current:
                    case ParameterSyntax param when param.Type == current:
                    case MethodDeclarationSyntax md when md.ReturnType == current:
                    case PropertyDeclarationSyntax pd when pd.Type == current:
                    case IndexerDeclarationSyntax id when id.Type == current:
                    case EventDeclarationSyntax ed when ed.Type == current:
                    case DelegateDeclarationSyntax dd when dd.ReturnType == current:
                    case OperatorDeclarationSyntax od when od.ReturnType == current:
                    case ConversionOperatorDeclarationSyntax cod when cod.Type == current:
                    case ForEachStatementSyntax fe when fe.Type == current:
                    case BaseTypeSyntax bt when bt.Type == current:
                    case ObjectCreationExpressionSyntax oc when oc.Type == current:
                    case TypeArgumentListSyntax _:
                    case TypeOfExpressionSyntax to when to.Type == current:
                    case CastExpressionSyntax cast when cast.Type == current:
                    case DefaultExpressionSyntax def when def.Type == current:
                    case TypeConstraintSyntax tc when tc.Type == current:
                    case TypePatternSyntax tp when tp.Type == current:
                    case DeclarationPatternSyntax dp when dp.Type == current:
                    case TupleElementSyntax te when te.Type == current:
                        return true;
                    case BinaryExpressionSyntax bin when bin.Right == current && (bin.IsKind(SyntaxKind.IsExpression) || bin.IsKind(SyntaxKind.AsExpression)):
                        return true;
                    default:
                        return false;
                }
            }

            return false;
        }

        private static bool IsMemberAccessReceiver(SimpleNameSyntax simpleName)
        {
            if (simpleName.Parent is MemberAccessExpressionSyntax ma && ma.Expression == simpleName)
            {
                return true;
            }

            if (simpleName.Parent is MemberAccessExpressionSyntax inner
                && inner.Name == simpleName
                && inner.Parent is MemberAccessExpressionSyntax outer
                && outer.Expression == inner)
            {
                return true;
            }

            if (simpleName.Parent is AliasQualifiedNameSyntax aqn
                && aqn.Name == simpleName
                && aqn.Parent is MemberAccessExpressionSyntax outerAqn
                && outerAqn.Expression == aqn)
            {
                return true;
            }

            return false;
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

        private static bool HasReportedAncestor(SyntaxNode node, HashSet<SyntaxNode> reportedQualifiedNodes)
        {
            for (SyntaxNode? current = node.Parent; current != null; current = current.Parent)
            {
                if (reportedQualifiedNodes.Contains(current))
                {
                    return true;
                }
            }

            return false;
        }

        private static void MarkEnclosingMemberAccesses(SyntaxNode node, HashSet<SyntaxNode> reportedMemberAccesses)
        {
            SyntaxNode current = node;
            while (current.Parent is MemberAccessExpressionSyntax ma && ma.Expression == current)
            {
                reportedMemberAccesses.Add(ma);
                current = ma;
            }
        }

        private static SyntaxNode GetAllowScope(SyntaxNode node)
        {
            return node.AncestorsAndSelf().FirstOrDefault(n => n is StatementSyntax or MemberDeclarationSyntax or UsingDirectiveSyntax)
                ?? node;
        }

        private static void ReportIfNotAllowed(
            SemanticModelAnalysisContext context,
            SyntaxNode reportNode,
            SyntaxNode scopeNode,
            BoundaryAnalyzerHelper.AllowCommentIndex allowIndex,
            HashSet<TextSpan> reportedSpans,
            string detail)
        {
            if (allowIndex.IsAllowed(reportNode, scopeNode, AllowRuleId))
            {
                return;
            }

            Location location = reportNode.GetLocation();
            if (reportedSpans.Add(location.SourceSpan))
            {
                context.ReportDiagnostic(Diagnostic.Create(ModuleAudioUiBoundaryAnalyzerRule.Rule, location, detail));
            }
        }
    }
}
