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
    public sealed class ResourceLoaderBoundaryAnalyzer : DiagnosticAnalyzer
    {
        private const string GameplayDirectory = "Game/Gameplay";
        private const string UiComponentDirectory = "Game/YIUIComponent";
        private const string AllowRuleId = "resource-loader-boundary";
        private const string ResourcesLoaderComponentName = "ResourcesLoaderComponent";

        private static readonly HashSet<string> ComponentAcquireMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "GetComponent",
            "AddComponent",
        };

        private static readonly HashSet<string> ForbiddenUiImageLoadMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "LoadAsset",
            "LoadAssetAsync",
            "LoadAssetProgress",
            "LoadAssetSync",
            "LoadAllAssets",
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(ResourceLoaderBoundaryAnalyzerRule.Rule);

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
                if (AnalyzerHelper.IsAssemblyNeedAnalyze(analysisContext.Compilation.AssemblyName, AnalyzeAssembly.All))
                {
                    analysisContext.RegisterSemanticModelAction(this.AnalyzeSemanticModel);
                }
            });
        }

        private void AnalyzeSemanticModel(SemanticModelAnalysisContext context)
        {
            SyntaxTree tree = context.SemanticModel.SyntaxTree;
            bool isGameplay = BoundaryAnalyzerHelper.IsPathInDirectorySegment(tree.FilePath, GameplayDirectory);
            bool isUi = BoundaryAnalyzerHelper.IsPathInDirectorySegment(tree.FilePath, UiComponentDirectory);
            if (!isGameplay && !isUi)
            {
                return;
            }

            SyntaxNode root = tree.GetRoot(context.CancellationToken);
            SemanticModel semanticModel = context.SemanticModel;
            BoundaryAnalyzerHelper.AllowCommentIndex allowIndex = BoundaryAnalyzerHelper.AllowCommentIndex.Create(tree, root);
            var reportedSpans = new HashSet<TextSpan>();

            foreach (InvocationExpressionSyntax invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                IMethodSymbol? methodSymbol = GetInvokedMethodSymbol(semanticModel, invocation);
                if (methodSymbol == null)
                {
                    continue;
                }

                if (IsAcquiringResourcesLoaderComponent(methodSymbol, invocation, semanticModel))
                {
                    ExpressionSyntax? receiver = GetReceiverExpression(invocation);
                    if (receiver != null && IsRootSceneExpression(receiver, invocation.SpanStart, semanticModel, 0))
                    {
                        ReportIfNotAllowed(
                            context,
                            invocation,
                            allowIndex,
                            reportedSpans,
                            "禁止从 Root 场景获取 ResourcesLoaderComponent（" + invocation.ToString().Trim() + "）",
                            "Root 级 ResourcesLoaderComponent 随进程常驻，在玩法或 UI 层挂靠资源会导致切场景或关界面后句柄永不释放。",
                            "Gameplay 请改为 this.Scene().GetComponent<ResourcesLoaderComponent>()；UI 动态换图请改为 this.SetSpriteAsync(...) / this.SetRawImageAsync(...)，非贴图 Prefab 请使用 this.Scene().GetComponent<ResourcesLoaderComponent>()。");
                        continue;
                    }
                }

                if (isUi && TryMatchUiDirectImageLoad(methodSymbol, out string assetTypeName))
                {
                    ReportIfNotAllowed(
                        context,
                        invocation,
                        allowIndex,
                        reportedSpans,
                        "Game/YIUIComponent/ 禁止直接调用 ResourcesLoaderComponent." + methodSymbol.Name + "<" + assetTypeName + ">()",
                        "UI 直接通过 ResourcesLoaderComponent 加载 Sprite/Texture 会绕过面板销毁自动释放与并发加载防竞态保护。",
                        "改为调用 this.SetSpriteAsync(image, path, ...) 或 this.SetRawImageAsync(rawImage, path, ...)。");
                }
            }
        }

        private static bool IsAcquiringResourcesLoaderComponent(
            IMethodSymbol methodSymbol,
            InvocationExpressionSyntax invocation,
            SemanticModel semanticModel)
        {
            if (!ComponentAcquireMethods.Contains(methodSymbol.Name))
            {
                return false;
            }

            if (methodSymbol.TypeArguments.Length > 0 && IsResourcesLoaderType(methodSymbol.TypeArguments[0]))
            {
                return true;
            }

            if (invocation.ArgumentList.Arguments.Count > 0
                && invocation.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax typeOfExpr)
            {
                ITypeSymbol? argType = semanticModel.GetTypeInfo(typeOfExpr.Type).Type;
                if (IsResourcesLoaderType(argType))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryMatchUiDirectImageLoad(IMethodSymbol methodSymbol, out string assetTypeName)
        {
            assetTypeName = string.Empty;
            if (!ForbiddenUiImageLoadMethods.Contains(methodSymbol.Name) || methodSymbol.TypeArguments.Length == 0)
            {
                return false;
            }

            if (!IsResourcesLoaderMethod(methodSymbol))
            {
                return false;
            }

            ITypeSymbol assetType = methodSymbol.TypeArguments[0];
            if (!IsSpriteOrTextureType(assetType))
            {
                return false;
            }

            assetTypeName = assetType.Name;
            return true;
        }

        private static bool IsResourcesLoaderMethod(IMethodSymbol methodSymbol)
        {
            if (IsResourcesLoaderType(methodSymbol.ContainingType))
            {
                return true;
            }

            if (methodSymbol.IsExtensionMethod)
            {
                if (IsResourcesLoaderType(methodSymbol.ReceiverType))
                {
                    return true;
                }

                IMethodSymbol reducedOrOrig = methodSymbol.ReducedFrom ?? methodSymbol;
                if (reducedOrOrig.Parameters.Length > 0 && IsResourcesLoaderType(reducedOrOrig.Parameters[0].Type))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsResourcesLoaderType(ITypeSymbol? type)
        {
            for (ITypeSymbol? current = type; current != null; current = current.BaseType)
            {
                if (string.Equals(current.Name, ResourcesLoaderComponentName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSpriteOrTextureType(ITypeSymbol? type)
        {
            for (ITypeSymbol? current = type; current != null; current = current.BaseType)
            {
                string ns = BoundaryAnalyzerHelper.GetFullNamespaceName(current.ContainingNamespace);
                if (string.Equals(ns, "UnityEngine", StringComparison.Ordinal)
                    && (string.Equals(current.Name, "Sprite", StringComparison.Ordinal)
                        || string.Equals(current.Name, "Texture", StringComparison.Ordinal)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsRootSceneExpression(
            ExpressionSyntax expression,
            int usagePosition,
            SemanticModel semanticModel,
            int depth)
        {
            if (depth > 3)
            {
                return false;
            }

            expression = UnwrapExpression(expression);

            if (expression is InvocationExpressionSyntax inv)
            {
                IMethodSymbol? sym = GetInvokedMethodSymbol(semanticModel, inv);
                if (sym != null && string.Equals(sym.Name, "Root", StringComparison.Ordinal))
                {
                    return true;
                }

                if (inv.Expression is MemberAccessExpressionSyntax ma
                    && string.Equals(ma.Name.Identifier.ValueText, "Root", StringComparison.Ordinal))
                {
                    return true;
                }

                return false;
            }

            if (expression is MemberAccessExpressionSyntax memberAccess)
            {
                if (string.Equals(memberAccess.Name.Identifier.ValueText, "Scene", StringComparison.Ordinal)
                    && IsRootInstanceExpression(memberAccess.Expression, semanticModel))
                {
                    return true;
                }

                return false;
            }

            if (expression is ConditionalAccessExpressionSyntax condAccess)
            {
                if (condAccess.WhenNotNull is MemberBindingExpressionSyntax binding
                    && string.Equals(binding.Name.Identifier.ValueText, "Scene", StringComparison.Ordinal)
                    && IsRootInstanceExpression(condAccess.Expression, semanticModel))
                {
                    return true;
                }

                return false;
            }

            if (expression is MemberBindingExpressionSyntax memberBinding
                && string.Equals(memberBinding.Name.Identifier.ValueText, "Scene", StringComparison.Ordinal)
                && memberBinding.Parent is ConditionalAccessExpressionSyntax innerCond
                && innerCond.Parent is ConditionalAccessExpressionSyntax outerCond
                && IsRootInstanceExpression(outerCond.Expression, semanticModel))
            {
                return true;
            }

            if (expression is IdentifierNameSyntax id)
            {
                ISymbol? sym = semanticModel.GetSymbolInfo(id).Symbol;
                if (sym is ILocalSymbol || sym is IParameterSymbol)
                {
                    ExpressionSyntax? latestValue = FindLatestAssignedExpression(sym, id, usagePosition, semanticModel);
                    if (latestValue != null)
                    {
                        return IsRootSceneExpression(latestValue, latestValue.SpanStart, semanticModel, depth + 1);
                    }
                }
            }

            return false;
        }

        private static bool IsRootInstanceExpression(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            expression = UnwrapExpression(expression);
            ITypeSymbol? type = semanticModel.GetTypeInfo(expression).Type;
            if (type != null && string.Equals(type.Name, "Root", StringComparison.Ordinal))
            {
                return true;
            }

            if (expression is MemberAccessExpressionSyntax ma
                && string.Equals(ma.Name.Identifier.ValueText, "Instance", StringComparison.Ordinal)
                && ma.Expression is IdentifierNameSyntax id
                && string.Equals(id.Identifier.ValueText, "Root", StringComparison.Ordinal))
            {
                return true;
            }

            return false;
        }

        private static ExpressionSyntax? FindLatestAssignedExpression(
            ISymbol variable,
            SyntaxNode referenceNode,
            int usagePosition,
            SemanticModel semanticModel)
        {
            SyntaxNode? scope = referenceNode.Ancestors().FirstOrDefault(
                n => n is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax);
            if (scope == null)
            {
                return null;
            }

            ExpressionSyntax? bestExpr = null;
            int bestPos = -1;

            if (variable is ILocalSymbol)
            {
                foreach (SyntaxReference syntaxRef in variable.DeclaringSyntaxReferences)
                {
                    if (syntaxRef.GetSyntax() is VariableDeclaratorSyntax declarator
                        && declarator.Initializer != null
                        && declarator.SpanStart < usagePosition)
                    {
                        bestExpr = declarator.Initializer.Value;
                        bestPos = declarator.SpanStart;
                    }
                }
            }

            foreach (AssignmentExpressionSyntax assign in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                if (!assign.IsKind(SyntaxKind.SimpleAssignmentExpression) || assign.SpanStart >= usagePosition)
                {
                    continue;
                }

                if (assign.Left is IdentifierNameSyntax leftId
                    && SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(leftId).Symbol, variable)
                    && assign.SpanStart > bestPos)
                {
                    bestExpr = assign.Right;
                    bestPos = assign.SpanStart;
                }
            }

            return bestExpr;
        }

        private static ExpressionSyntax? GetReceiverExpression(InvocationExpressionSyntax invocation)
        {
            if (invocation.Expression is MemberAccessExpressionSyntax memberAccess)
            {
                return memberAccess.Expression;
            }

            if (invocation.Expression is MemberBindingExpressionSyntax)
            {
                SyntaxNode? current = invocation.Parent;
                while (current is MemberAccessExpressionSyntax or InvocationExpressionSyntax)
                {
                    current = current.Parent;
                }

                if (current is ConditionalAccessExpressionSyntax condAccess)
                {
                    return condAccess.Expression;
                }
            }

            return null;
        }

        private static ExpressionSyntax UnwrapExpression(ExpressionSyntax expression)
        {
            while (true)
            {
                switch (expression)
                {
                    case ParenthesizedExpressionSyntax paren:
                        expression = paren.Expression;
                        continue;
                    case CastExpressionSyntax cast:
                        expression = cast.Expression;
                        continue;
                    case PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                        expression = postfix.Operand;
                        continue;
                    default:
                        return expression;
                }
            }
        }

        private static IMethodSymbol? GetInvokedMethodSymbol(SemanticModel semanticModel, InvocationExpressionSyntax invocation)
        {
            SymbolInfo info = semanticModel.GetSymbolInfo(invocation);
            if (info.Symbol is IMethodSymbol method)
            {
                return method;
            }

            for (int i = 0; i < info.CandidateSymbols.Length; i++)
            {
                if (info.CandidateSymbols[i] is IMethodSymbol candidate)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static SyntaxNode GetAllowScope(SyntaxNode node)
        {
            return node.AncestorsAndSelf().FirstOrDefault(n => n is StatementSyntax or MemberDeclarationSyntax)
                ?? node;
        }

        private static void ReportIfNotAllowed(
            SemanticModelAnalysisContext context,
            SyntaxNode reportNode,
            BoundaryAnalyzerHelper.AllowCommentIndex allowIndex,
            HashSet<TextSpan> reportedSpans,
            string detail,
            string why,
            string fix)
        {
            SyntaxNode scopeNode = GetAllowScope(reportNode);
            if (allowIndex.IsAllowed(reportNode, scopeNode, AllowRuleId))
            {
                return;
            }

            Location location = reportNode.GetLocation();
            if (reportedSpans.Add(location.SourceSpan))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    ResourceLoaderBoundaryAnalyzerRule.Rule,
                    location,
                    detail,
                    why,
                    fix));
            }
        }
    }
}
