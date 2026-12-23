using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ET.Analyzer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ET.Generator
{
    public abstract class BaseGetSetGenerator : ISourceGenerator
    {
        public abstract void Initialize(GeneratorInitializationContext context);

        public void Execute(GeneratorExecutionContext context)
        {
            var receiver = GetSyntaxContextReceiver(context.SyntaxContextReceiver);
            if (receiver == null)
            {
                return;
            }

            ExecuteGeneration(context, receiver);
        }

        protected abstract BaseSyntaxContextReceiver? GetSyntaxContextReceiver(ISyntaxContextReceiver? receiver);
        protected abstract void ExecuteGeneration(GeneratorExecutionContext context, BaseSyntaxContextReceiver receiver);

        protected void ProcessClass(ClassDeclarationSyntax classDeclarationSyntax, 
            HashSet<FieldDeclarationSyntax> fieldDeclarationSyntaxes,
            GeneratorExecutionContext context,
            Action<string, string, ClassDeclarationSyntax, HashSet<FieldDeclarationSyntax>, GeneratorExecutionContext, SemanticModel> generateCallback)
        {
            string className = classDeclarationSyntax.Identifier.Text;
            SemanticModel semanticModel = context.Compilation.GetSemanticModel(classDeclarationSyntax.SyntaxTree);
            INamedTypeSymbol? classTypeSymbol = semanticModel.GetDeclaredSymbol(classDeclarationSyntax) as INamedTypeSymbol;
            
            if (classTypeSymbol == null)
            {
                return;
            }

            if (!classDeclarationSyntax.IsPartial())
            {
                Diagnostic diagnostic = Diagnostic.Create(
                    GetSetGeneratorRule.Rule,
                    classDeclarationSyntax.GetLocation(),
                    classDeclarationSyntax.Identifier.Text);
                context.ReportDiagnostic(diagnostic);
                return;
            }

            string namespaceName = GetNamespaceName(classTypeSymbol);
            if (string.IsNullOrEmpty(namespaceName) || !namespaceName.Contains(Definition.GetSetNameSpace))
            {
                return;
            }

            generateCallback(namespaceName, className, classDeclarationSyntax, fieldDeclarationSyntaxes, context, semanticModel);
        }

        protected string GetNamespaceName(INamedTypeSymbol classTypeSymbol)
        {
            INamespaceSymbol? namespaceSymbol = classTypeSymbol?.ContainingNamespace;
            string? namespaceName = namespaceSymbol?.Name;
            
            while (namespaceSymbol?.ContainingNamespace != null)
            {
                namespaceSymbol = namespaceSymbol.ContainingNamespace;
                if (string.IsNullOrEmpty(namespaceSymbol.Name))
                {
                    break;
                }
                namespaceName = $"{namespaceSymbol.Name}.{namespaceName}";
            }
            
            return namespaceName ?? string.Empty;
        }

        protected string CapitalizeFirstLetter(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;
            
            if (input.StartsWith("_"))
                input = input.Remove(0, 1);
            
            return char.ToUpper(input[0]) + input.Substring(1);
        }

        protected string ExtractXmlDocumentation(FieldDeclarationSyntax fieldDeclaration)
        {
            var leadingTrivia = fieldDeclaration.GetLeadingTrivia();
            
            // 首先查找 XML 文档注释 (///)
            var xmlDocumentationComment = leadingTrivia
                .FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                                         trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));

            if (!xmlDocumentationComment.IsKind(SyntaxKind.None))
            {
                string commentText = xmlDocumentationComment.ToString();
                return FormatXmlDocumentationComment(commentText);
            }

            // 如果没有找到 XML 文档注释，查找普通单行注释 (//)
            var singleLineComment = leadingTrivia
                .FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia));

            if (!singleLineComment.IsKind(SyntaxKind.None))
            {
                string commentText = singleLineComment.ToString();
                return ConvertSingleLineCommentToXml(commentText);
            }

            return "";
        }

        private string FormatXmlDocumentationComment(string commentText)
        {
            if (string.IsNullOrWhiteSpace(commentText))
            {
                return "";
            }

            var lines = commentText.Split(new[] { '\r', '\n' });
            var formattedLines = new List<string>();

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                string processedLine = line.TrimStart();
                
                if (processedLine.StartsWith("///"))
                {
                    formattedLines.Add("        " + processedLine);
                }
                else if (processedLine.StartsWith("<") || processedLine.Contains("<summary>") || processedLine.Contains("</summary>"))
                {
                    formattedLines.Add("        /// " + processedLine.Trim());
                }
            }

            return formattedLines.Count > 0 ? string.Join("\n", formattedLines) : "";
        }

        private string ConvertSingleLineCommentToXml(string commentText)
        {
            if (string.IsNullOrWhiteSpace(commentText))
            {
                return "";
            }

            string content = commentText.TrimStart().Substring(2).Trim();
            
            if (string.IsNullOrEmpty(content))
            {
                return "";
            }

            return $"        /// <summary>\n        /// {content}\n        /// </summary>";
        }
    }
}