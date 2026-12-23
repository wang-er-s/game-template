using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ET.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class UIPanelSaveWriteAnalyzer : DiagnosticAnalyzer
    {
        private const string GameDirectory = "Game";
        private const string UiComponentDirectory = "Game/YIUIComponent";
        private const string ModuleDirectory = "Game/Module";

        private static readonly string[] ExemptDirectories =
        {
            "Game/Module",
            "Game/Persistence",
            "Game/Bootstrap",
            "Game/Framework",
            "Game/Configs",
        };

        private static readonly HashSet<string> PersistenceStoreTypeNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "PlayerDataStore",
            "IPlayerDataStore",
            "PlayerSaveComponent",
            "LocalSaveFileIO",
        };

        private static readonly HashSet<string> ForbiddenPersistenceExactMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "MarkDirty",
            "FlushAll",
            "Flush",
            "FlushIfReady",
            "TryFlushNow",
            "TryGetDocumentData",
            "GetOrCreateDocument",
            "Activate",
            "Deactivate",
            "OnFlushTimerTick",
        };

        private static readonly string[] ForbiddenPersistencePrefixes =
        {
            "Save",
            "Write",
            "Delete",
            "Set",
            "Flush",
            "TrySave",
            "TryWrite",
            "TryDelete",
        };

        private static readonly HashSet<string> ForbiddenCollectionMutationMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "Add",
            "AddRange",
            "Remove",
            "RemoveAt",
            "RemoveAll",
            "RemoveRange",
            "Clear",
            "Insert",
            "InsertRange",
            "Replace",
            "TryAdd",
            "SetItem",
            "Push",
            "Pop",
            "Enqueue",
            "Dequeue",
            "UnionWith",
            "IntersectWith",
            "ExceptWith",
            "SymmetricExceptWith",
            "Sort",
            "Reverse",
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(UIPanelSaveWriteAnalyzerRule.Rule);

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
                if (AnalyzerHelper.IsAssemblyNeedAnalyze(analysisContext.Compilation.AssemblyName, AnalyzeAssembly.AllHotfix))
                {
                    analysisContext.RegisterSemanticModelAction(this.AnalyzeSemanticModel);
                }
            });
        }

        private void AnalyzeSemanticModel(SemanticModelAnalysisContext context)
        {
            SyntaxTree tree = context.SemanticModel.SyntaxTree;
            if (!BoundaryAnalyzerHelper.IsPathInDirectorySegment(tree.FilePath, GameDirectory)
                || BoundaryAnalyzerHelper.IsPathInAnyDirectorySegment(tree.FilePath, ExemptDirectories, out _))
            {
                return;
            }

            bool isUiComponent = BoundaryAnalyzerHelper.IsPathInDirectorySegment(tree.FilePath, UiComponentDirectory);
            SyntaxNode root = tree.GetRoot(context.CancellationToken);
            SemanticModel semanticModel = context.SemanticModel;

            foreach (SyntaxNode node in root.DescendantNodes())
            {
                switch (node)
                {
                    case InvocationExpressionSyntax invocation:
                        AnalyzeInvocation(context, semanticModel, invocation, isUiComponent);
                        break;
                    case AssignmentExpressionSyntax assignment:
                        if (TryDescribeWritablePersistentTarget(assignment.Left, semanticModel, out string assignTarget))
                        {
                            Report(context, assignment.GetLocation(), "直接写入存档成员 " + assignTarget);
                        }
                        break;
                    case PrefixUnaryExpressionSyntax prefixUnary
                        when prefixUnary.IsKind(SyntaxKind.PreIncrementExpression) || prefixUnary.IsKind(SyntaxKind.PreDecrementExpression):
                        if (TryDescribeWritablePersistentTarget(prefixUnary.Operand, semanticModel, out string prefixTarget))
                        {
                            Report(context, prefixUnary.GetLocation(), "直接自增/自减存档成员 " + prefixTarget);
                        }
                        break;
                    case PostfixUnaryExpressionSyntax postfixUnary
                        when postfixUnary.IsKind(SyntaxKind.PostIncrementExpression) || postfixUnary.IsKind(SyntaxKind.PostDecrementExpression):
                        if (TryDescribeWritablePersistentTarget(postfixUnary.Operand, semanticModel, out string postfixTarget))
                        {
                            Report(context, postfixUnary.GetLocation(), "直接自增/自减存档成员 " + postfixTarget);
                        }
                        break;
                    case ArgumentSyntax argument
                        when argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword) || argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword):
                        if (TryDescribeWritablePersistentTarget(argument.Expression, semanticModel, out string refArgTarget))
                        {
                            Report(context, argument.GetLocation(), "通过 " + argument.RefKindKeyword.ValueText + " 传递存档成员 " + refArgTarget);
                        }
                        break;
                    case RefExpressionSyntax refExpression:
                        if (TryDescribeWritablePersistentTarget(refExpression.Expression, semanticModel, out string refExprTarget))
                        {
                            Report(context, refExpression.GetLocation(), "获取存档成员引用 " + refExprTarget);
                        }
                        break;
                }
            }
        }

        private static void AnalyzeInvocation(
            SemanticModelAnalysisContext context,
            SemanticModel semanticModel,
            InvocationExpressionSyntax invocation,
            bool isUiComponent)
        {
            IMethodSymbol? methodSymbol = GetInvokedMethodSymbol(semanticModel, invocation);
            if (methodSymbol != null
                && IsPersistenceStoreType(methodSymbol.ContainingType)
                && IsForbiddenPersistenceWriteMethod(methodSymbol.Name))
            {
                if (!isUiComponent
                    && string.Equals(methodSymbol.ContainingType?.Name, "PlayerSaveComponent", StringComparison.Ordinal)
                    && string.Equals(methodSymbol.Name, "TryFlushNow", StringComparison.Ordinal))
                {
                    return;
                }

                string ownerName = methodSymbol.ContainingType?.Name ?? "Persistence";
                Report(context, invocation.GetLocation(), "直接调用持久化接口 " + ownerName + "." + methodSymbol.Name + "()");
                return;
            }

            if (invocation.Expression is MemberAccessExpressionSyntax memberAccess)
            {
                string methodName = memberAccess.Name.Identifier.ValueText;
                if (ForbiddenCollectionMutationMethods.Contains(methodName)
                    && TryDescribePersistentCollectionTarget(memberAccess.Expression, semanticModel, out string collectionTarget, 0))
                {
                    Report(context, invocation.GetLocation(), "直接修改存档集合 " + collectionTarget + "." + methodName + "()");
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

        private static bool IsPersistenceStoreType(ITypeSymbol? type)
        {
            if (type == null)
            {
                return false;
            }

            for (ITypeSymbol? current = type; current != null; current = current.BaseType)
            {
                if (PersistenceStoreTypeNames.Contains(current.Name))
                {
                    return true;
                }
            }

            foreach (INamedTypeSymbol iface in type.AllInterfaces)
            {
                if (PersistenceStoreTypeNames.Contains(iface.Name))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsForbiddenPersistenceWriteMethod(string methodName)
        {
            if (ForbiddenPersistenceExactMethods.Contains(methodName))
            {
                return true;
            }

            for (int i = 0; i < ForbiddenPersistencePrefixes.Length; i++)
            {
                if (methodName.StartsWith(ForbiddenPersistencePrefixes[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryDescribeWritablePersistentTarget(
            ExpressionSyntax expression,
            SemanticModel semanticModel,
            out string description)
        {
            expression = UnwrapParentheses(expression);

            if (expression is ElementAccessExpressionSyntax elementAccess)
            {
                ISymbol? indexerSymbol = semanticModel.GetSymbolInfo(elementAccess).Symbol;
                if (indexerSymbol is IPropertySymbol indexerProp
                    && (IsPersistentDataType(indexerProp.ContainingType) || IsGeneratedPersistentProperty(indexerProp)))
                {
                    description = indexerProp.ContainingType.Name + "[]";
                    return true;
                }

                if (TryDescribePersistentCollectionTarget(elementAccess.Expression, semanticModel, out string collectionDesc, 0))
                {
                    description = collectionDesc + "[]";
                    return true;
                }

                description = string.Empty;
                return false;
            }

            ISymbol? symbol = semanticModel.GetSymbolInfo(expression).Symbol;
            if (symbol is IFieldSymbol field && IsPersistentDataType(field.ContainingType))
            {
                description = field.ContainingType.Name + "." + field.Name;
                return true;
            }

            if (symbol is IPropertySymbol prop)
            {
                if (IsPersistentDataType(prop.ContainingType) || IsGeneratedPersistentProperty(prop))
                {
                    description = prop.ContainingType.Name + "." + prop.Name;
                    return true;
                }
            }

            if (expression is MemberAccessExpressionSyntax memberAccess)
            {
                ITypeSymbol? receiverType = semanticModel.GetTypeInfo(memberAccess.Expression).Type;
                if (receiverType != null && receiverType.IsValueType
                    && TryDescribeWritablePersistentTarget(memberAccess.Expression, semanticModel, out string parentDesc))
                {
                    description = parentDesc + "." + memberAccess.Name.Identifier.ValueText;
                    return true;
                }
            }

            description = string.Empty;
            return false;
        }

        private static bool TryDescribePersistentCollectionTarget(
            ExpressionSyntax expression,
            SemanticModel semanticModel,
            out string description,
            int depth)
        {
            if (depth > 3)
            {
                description = string.Empty;
                return false;
            }

            expression = UnwrapParentheses(expression);

            if (expression is ElementAccessExpressionSyntax elementAccess)
            {
                if (TryDescribePersistentCollectionTarget(elementAccess.Expression, semanticModel, out string innerDesc, depth + 1))
                {
                    description = innerDesc + "[]";
                    return true;
                }
            }

            ISymbol? symbol = semanticModel.GetSymbolInfo(expression).Symbol;
            if (symbol is IFieldSymbol field && IsPersistentDataType(field.ContainingType))
            {
                description = field.ContainingType.Name + "." + field.Name;
                return true;
            }

            if (symbol is IPropertySymbol prop
                && (IsPersistentDataType(prop.ContainingType) || IsGeneratedPersistentProperty(prop)))
            {
                description = prop.ContainingType.Name + "." + prop.Name;
                return true;
            }

            if (symbol is ILocalSymbol local)
            {
                foreach (SyntaxReference syntaxRef in local.DeclaringSyntaxReferences)
                {
                    if (syntaxRef.GetSyntax() is VariableDeclaratorSyntax declarator
                        && declarator.Initializer?.Value != null
                        && TryDescribePersistentCollectionTarget(declarator.Initializer.Value, semanticModel, out description, depth + 1))
                    {
                        return true;
                    }
                }
            }

            ITypeSymbol? expressionType = semanticModel.GetTypeInfo(expression).Type;
            if (IsPersistentDataType(expressionType))
            {
                description = expressionType!.Name;
                return true;
            }

            description = string.Empty;
            return false;
        }

        private static bool IsPersistentDataType(ITypeSymbol? type)
        {
            if (type == null)
            {
                return false;
            }

            for (ITypeSymbol? current = type; current != null; current = current.BaseType)
            {
                if (HasAttributeByName(current, "SaveDocumentAttribute")
                    || HasAttributeByName(current, "SaveObjectAttribute"))
                {
                    return true;
                }

                if (current.Name.EndsWith("ModuleData", StringComparison.Ordinal)
                    && IsDeclaredInModuleDirectory(current))
                {
                    return true;
                }
            }

            foreach (INamedTypeSymbol iface in type.AllInterfaces)
            {
                if (string.Equals(iface.Name, "ISaveDocument", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsGeneratedPersistentProperty(IPropertySymbol property)
        {
            bool hasGetSetClassAttr = property.ContainingType != null
                && HasAttributeByName(property.ContainingType, "GetSetDataClassAttribute");

            foreach (SyntaxReference syntaxRef in property.DeclaringSyntaxReferences)
            {
                string path = BoundaryAnalyzerHelper.NormalizePath(syntaxRef.SyntaxTree.FilePath);
                if (path.EndsWith(".GetSetDataClass.g.cs", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (hasGetSetClassAttr && path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsDeclaredInModuleDirectory(ITypeSymbol type)
        {
            ITypeSymbol target = type.OriginalDefinition;
            foreach (SyntaxReference syntaxRef in target.DeclaringSyntaxReferences)
            {
                if (BoundaryAnalyzerHelper.IsPathInDirectorySegment(syntaxRef.SyntaxTree.FilePath, ModuleDirectory))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasAttributeByName(ISymbol symbol, string attributeName)
        {
            foreach (AttributeData attribute in symbol.GetAttributes())
            {
                INamedTypeSymbol? attrClass = attribute.AttributeClass;
                if (attrClass != null && string.Equals(attrClass.Name, attributeName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static ExpressionSyntax UnwrapParentheses(ExpressionSyntax expression)
        {
            while (expression is ParenthesizedExpressionSyntax paren)
            {
                expression = paren.Expression;
            }

            return expression;
        }

        private static void Report(SemanticModelAnalysisContext context, Location location, string detail)
        {
            context.ReportDiagnostic(Diagnostic.Create(UIPanelSaveWriteAnalyzerRule.Rule, location, detail));
        }
    }
}
