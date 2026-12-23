using System;
using System.Collections.Generic;
using System.Linq;
using ET.Analyzer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ET.Generator
{
    public static class GetSetGeneratorShared
    {
        public static bool IsAttributeOfType(AttributeSyntax attribute, SemanticModel semanticModel, string attributeTypeName)
        {
            var symbolInfo = semanticModel.GetSymbolInfo(attribute);
            if (symbolInfo.Symbol is IMethodSymbol constructor)
            {
                var attributeClass = constructor.ContainingType;
                return IsAttributeType(attributeClass, attributeTypeName);
            }
            return false;
        }

        private static bool IsAttributeType(INamedTypeSymbol typeSymbol, string targetTypeName)
        {
            var current = typeSymbol;
            while (current != null)
            {
                if (current.Name == targetTypeName)
                {
                    return true;
                }
                if (current.Name == "Attribute")
                {
                    return false;
                }
                current = current.BaseType;
            }
            return false;
        }

        public static bool ValidateNamespace(INamedTypeSymbol classTypeSymbol, string requiredNamespace)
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

            return namespaceName != null && namespaceName.Contains(requiredNamespace);
        }
    }

    public abstract class BaseSyntaxContextReceiver : ISyntaxContextReceiver
    {
        public Dictionary<ClassDeclarationSyntax, HashSet<FieldDeclarationSyntax>> FieldDeclarations { get; } = new();

        protected abstract string AttributeTypeName { get; }

        public void OnVisitSyntaxNode(GeneratorSyntaxContext context)
        {
            if (context.Node is not FieldDeclarationSyntax fieldDeclarationSyntax)
            {
                return;
            }

            if (fieldDeclarationSyntax.AttributeLists.Count == 0)
            {
                return;
            }

            var parentClass = fieldDeclarationSyntax.GetParentClassDeclaration();
            if (parentClass == null)
            {
                return;
            }

            var classTypeSymbol = context.SemanticModel.GetDeclaredSymbol(parentClass) as INamedTypeSymbol;
            if (classTypeSymbol == null)
            {
                return;
            }

            if (!GetSetGeneratorShared.ValidateNamespace(classTypeSymbol, Definition.GetSetNameSpace))
            {
                return;
            }

            bool hasTargetAttribute = false;
            foreach (var attributeListSyntax in fieldDeclarationSyntax.AttributeLists)
            {
                foreach (var attribute in attributeListSyntax.Attributes)
                {
                    if (GetSetGeneratorShared.IsAttributeOfType(attribute, context.SemanticModel, AttributeTypeName))
                    {
                        hasTargetAttribute = true;
                        break;
                    }
                }
                if (hasTargetAttribute)
                {
                    break;
                }
            }

            if (!hasTargetAttribute)
            {
                return;
            }

            if (!FieldDeclarations.ContainsKey(parentClass))
            {
                FieldDeclarations[parentClass] = new HashSet<FieldDeclarationSyntax>();
            }

            FieldDeclarations[parentClass].Add(fieldDeclarationSyntax);
        }
    }
}

public static class SyntaxExtensions
{
    public static ClassDeclarationSyntax? GetParentClassDeclaration(this SyntaxNode node)
    {
        return node.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault();
    }

    public static bool IsPartial(this ClassDeclarationSyntax classDeclaration)
    {
        return classDeclaration.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword));
    }
}