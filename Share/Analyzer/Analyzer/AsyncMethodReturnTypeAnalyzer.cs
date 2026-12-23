using System;
using System.Collections.Immutable;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ET.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class AsyncMethodReturnTypeAnalyzer: DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(AsyncMethodReturnTypeAnalyzerRule.Rule);
        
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
                if (AnalyzerHelper.IsAssemblyNeedAnalyze(analysisContext.Compilation.AssemblyName, AnalyzeAssembly.AllModelHotfix))
                {
                    analysisContext.RegisterSyntaxNodeAction(
                        this.Analyzer,
                        SyntaxKind.MethodDeclaration,
                        SyntaxKind.LocalFunctionStatement,
                        SyntaxKind.SimpleLambdaExpression,
                        SyntaxKind.ParenthesizedLambdaExpression,
                        SyntaxKind.AnonymousMethodExpression);
                }
            });
        }

        private void Analyzer(SyntaxNodeAnalysisContext context)
        {
            if (context.Node is AnonymousFunctionExpressionSyntax anonymousFunction)
            {
                if (!anonymousFunction.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword))
                {
                    return;
                }

                TypeInfo typeInfo = context.SemanticModel.GetTypeInfo(anonymousFunction);
                INamedTypeSymbol? delegateType = (typeInfo.ConvertedType ?? typeInfo.Type) as INamedTypeSymbol;
                bool returnsVoid = false;
                if (delegateType?.DelegateInvokeMethod != null)
                {
                    returnsVoid = delegateType.DelegateInvokeMethod.ReturnsVoid;
                }
                else if (context.SemanticModel.GetSymbolInfo(anonymousFunction).Symbol is IMethodSymbol lambdaSymbol)
                {
                    returnsVoid = lambdaSymbol.IsAsync && lambdaSymbol.ReturnsVoid;
                }

                if (returnsVoid)
                {
                    Diagnostic diagnostic = Diagnostic.Create(AsyncMethodReturnTypeAnalyzerRule.Rule, anonymousFunction.GetLocation());
                    context.ReportDiagnostic(diagnostic);
                }

                return;
            }

            IMethodSymbol? methodSymbol = null;
            
            if (context.Node is MethodDeclarationSyntax methodDeclarationSyntax)
            {
                methodSymbol = context.SemanticModel.GetDeclaredSymbol(methodDeclarationSyntax);
            }
            else if (context.Node is LocalFunctionStatementSyntax localFunctionStatementSyntax)
            {
                methodSymbol = context.SemanticModel.GetDeclaredSymbol(localFunctionStatementSyntax) as IMethodSymbol;

            }
            if (methodSymbol==null)
            {
                return;
            }
            
            if (methodSymbol.IsAsync && methodSymbol.ReturnsVoid)
            {
                Diagnostic diagnostic = Diagnostic.Create(AsyncMethodReturnTypeAnalyzerRule.Rule, context.Node.GetLocation());
                context.ReportDiagnostic(diagnostic);
            }
        }
    }
}

