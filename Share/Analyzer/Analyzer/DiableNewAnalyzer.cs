using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ET.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class DiableNewAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>ImmutableArray.Create(DisableNewAnalyzerRule.Rule);
        
        public override void Initialize(AnalysisContext context)
        {
            if (!AnalyzerGlobalSetting.EnableAnalyzer)
            {
                return;
            }
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            
            context.RegisterSyntaxNodeAction(this.AnalyzeObjectCreationExpression, SyntaxKind.ObjectCreationExpression);
        }

        private void AnalyzeObjectCreationExpression(SyntaxNodeAnalysisContext context)
        {
            if (context.Node is not ObjectCreationExpressionSyntax objectCreationExpressionSyntax)
            {
                return;
            }
            
            var typeSymbol = context.SemanticModel.GetSymbolInfo(objectCreationExpressionSyntax.Type).Symbol as INamedTypeSymbol;
            if (typeSymbol==null)
            {
                return;
            }

            if (typeSymbol.HasAttributeInTypeAndBaseTyes(Definition.DisableNewAttribute))
            {
                // 获取 new 的上下文类
                var containingSymbol = context.SemanticModel.GetEnclosingSymbol(context.Node.SpanStart);

                // 获取 new 所在的类
                var containingType = containingSymbol?.ContainingType;

                // 如果 new 在类的外部被调用，报告错误
                if (containingType == null || !SymbolEqualityComparer.Default.Equals(typeSymbol, containingType))
                {
                    Diagnostic diagnostic = Diagnostic.Create(DisableNewAnalyzerRule.Rule, objectCreationExpressionSyntax?.GetLocation(), typeSymbol);
                    context.ReportDiagnostic(diagnostic);
                }
            }
        }
    }
}

