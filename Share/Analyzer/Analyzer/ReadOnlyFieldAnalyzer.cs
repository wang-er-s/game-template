using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ET.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class ReadOnlyFieldAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(ReadOnlyFieldAnalyzerRule.Rule);

        public override void Initialize(AnalysisContext context)
        {
            if (!AnalyzerGlobalSetting.EnableAnalyzer)
            {
                return;
            }

            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction((analysisContext =>
            {
                if (AnalyzerHelper.IsAssemblyNeedAnalyze(analysisContext.Compilation.AssemblyName, AnalyzeAssembly.All))
                {
                    analysisContext.RegisterSemanticModelAction((this.AnalyzeSemanticModel));
                }
            } ));
        }
        
        private void AnalyzeSemanticModel(SemanticModelAnalysisContext analysisContext)
        {
            foreach (var memberAccessExpressionSyntax in analysisContext.SemanticModel.SyntaxTree.GetRoot().DescendantNodes<AssignmentExpressionSyntax>())
            {
                AnalyzeMemberAccessExpression(analysisContext, memberAccessExpressionSyntax);
            }
        }

        private void AnalyzeMemberAccessExpression(SemanticModelAnalysisContext context, AssignmentExpressionSyntax memberAccessExpressionSyntax)
        {
            // -----筛选出实体类的字段symbol-----
            ISymbol? filedSymbol = context.SemanticModel.GetSymbolInfo(memberAccessExpressionSyntax.Left).Symbol;
            if (filedSymbol is not IFieldSymbol fieldSymbol)
            {
                return;
            }

            if (fieldSymbol.IsStatic)
            {
                return;
            }

            if (!this.CheckIsReadOnlyFieldType(fieldSymbol.ContainingType))
            {
                return;
            }

            // -----筛选出在实体类和实体System外部字段访问-----
            // 实体System包括awakeSystem updateSystem等生命周期类和 componentSystem静态方法类

            ClassDeclarationSyntax? accessFieldClassDeclaretion = memberAccessExpressionSyntax.GetParentClassDeclaration();
            if (accessFieldClassDeclaretion == null)
            {
                return;
            }

            INamedTypeSymbol? accessFieldClassSymbol = context.SemanticModel.GetDeclaredSymbol(accessFieldClassDeclaretion);

            if (accessFieldClassSymbol == null)
            {
                return;
            }

            // 允许类内部访问字段
            if (accessFieldClassSymbol.ToString()== fieldSymbol.ContainingType.ToString() )
            {
                return;
            }
            
            //判断是否在实体类的友元类中
            if (this.CheckIsEntityFriendOf(accessFieldClassSymbol, fieldSymbol.ContainingType))
            {
                return;
            }

            Diagnostic diagnostic = Diagnostic.Create(ReadOnlyFieldAnalyzerRule.Rule, memberAccessExpressionSyntax.Left.GetLocation(),
                fieldSymbol.ContainingType.Name, fieldSymbol.ContainingType.Name);
            context.ReportDiagnostic(diagnostic);
        }

        private bool CheckIsReadOnlyFieldType(INamedTypeSymbol typeSymbol)
        {
            foreach (AttributeData? attributeData in typeSymbol.GetAttributes())
            {
                INamedTypeSymbol? attributeClass = attributeData.AttributeClass;
                if (attributeClass?.ToString() == Definition.ReadOnlyFieldAttribute || attributeClass?.Name == "ReadOnlyFieldAttribute")
                {
                    return true;
                }
            }

            return false;
        }

        private bool CheckIsEntityFriendOf(INamedTypeSymbol accessFieldTypeSymbol, INamedTypeSymbol entityTypeSymbol)
        {
            var attributes = accessFieldTypeSymbol.GetAttributes();
            foreach (AttributeData? attributeData in attributes)
            {
                if (attributeData.AttributeClass?.ToString() != Definition.CanWriteClassAttribute)
                {
                    continue;
                }

                if (attributeData.ConstructorArguments.Length == 0 ||
                    !(attributeData.ConstructorArguments[0].Value is INamedTypeSymbol namedTypeSymbol))
                {
                    continue;
                }

                if (namedTypeSymbol.ToString() == entityTypeSymbol.ToString())
                {
                    return true;
                }
            }

            return false;
        }
    }
}
