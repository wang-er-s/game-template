using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ET.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class StaticFieldDeclarationAnalyzer : DiagnosticAnalyzer
    {
        
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>ImmutableArray.Create(StaticFieldDeclarationAnalyzerRule.Rule);
        
        public override void Initialize(AnalysisContext context)
        {
            if (!AnalyzerGlobalSetting.EnableAnalyzer)
            {
                return;
            }
            
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(this.Analyzer, SymbolKind.NamedType);
        }
        
        private void Analyzer(SymbolAnalysisContext context)
        {
            if (!AnalyzerHelper.IsAssemblyNeedAnalyze(context.Compilation.AssemblyName, AnalyzeAssembly.All))
            {
                return;
            }

            if (!(context.Symbol is INamedTypeSymbol namedTypeSymbol))
            {
                return;
            }

            foreach (ISymbol? memberSymbol in namedTypeSymbol.GetMembers())
            {
                if (memberSymbol is IFieldSymbol { IsConst: false, IsStatic: true } fieldSymbol)
                {
                    if (!fieldSymbol.IsImplicitlyDeclared)
                    {
                        if (!HasStaticFieldAttribute(fieldSymbol) && !IsDeeplyImmutableStaticReadOnlyCollection(fieldSymbol))
                        {
                            ReportDiagnostic(fieldSymbol);
                        }
                    }
                    else if (fieldSymbol.AssociatedSymbol is IPropertySymbol propertySymbol)
                    {
                        if (!HasStaticFieldAttribute(fieldSymbol) && !HasStaticFieldAttribute(propertySymbol)
                            && !IsDeeplyImmutableStaticReadOnlyCollection(fieldSymbol))
                        {
                            ReportDiagnostic(propertySymbol);
                        }
                    }
                }
            }

            bool HasStaticFieldAttribute(ISymbol symbol)
            {
                return symbol.GetAttributes().Any(x => x.AttributeClass?.ToString() == Definition.StaticFieldAttribute);
            }

            void ReportDiagnostic(ISymbol symbol)
            {
                foreach (SyntaxReference? declaringSyntaxReference in symbol.DeclaringSyntaxReferences)
                {
                    Diagnostic diagnostic = Diagnostic.Create(StaticFieldDeclarationAnalyzerRule.Rule, declaringSyntaxReference.GetSyntax()?.GetLocation(), symbol.Name);
                    context.ReportDiagnostic(diagnostic);
                }
            }
        }

        private static bool IsDeeplyImmutableStaticReadOnlyCollection(IFieldSymbol fieldSymbol)
        {
            if (!fieldSymbol.IsStatic || !fieldSymbol.IsReadOnly)
            {
                return false;
            }

            if (fieldSymbol.Type is not INamedTypeSymbol namedType || !IsAllowedImmutableCollectionType(namedType))
            {
                return false;
            }

            var visited = new List<ISymbol>();
            return AreAllTypeArgumentsDeeplyImmutable(namedType, visited);
        }

        private static bool IsAllowedImmutableCollectionType(INamedTypeSymbol namedType)
        {
            if (namedType.ContainingType != null
                || namedType.ContainingNamespace?.ToDisplayString() != "System.Collections.Immutable")
            {
                return false;
            }

            return (namedType.Name, namedType.Arity) switch
            {
                ("ImmutableArray", 1) => true,
                ("ImmutableList", 1) => true,
                ("ImmutableHashSet", 1) => true,
                ("ImmutableSortedSet", 1) => true,
                ("ImmutableDictionary", 2) => true,
                ("ImmutableSortedDictionary", 2) => true,
                _ => false,
            };
        }

        private static bool AreAllTypeArgumentsDeeplyImmutable(INamedTypeSymbol namedType, List<ISymbol> visited)
        {
            if (namedType.TypeArguments.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < namedType.TypeArguments.Length; i++)
            {
                if (!IsDeeplyImmutableType(namedType.TypeArguments[i], visited))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsDeeplyImmutableType(ITypeSymbol? type, List<ISymbol> visited)
        {
            if (type == null || type.TypeKind == TypeKind.Error || type is ITypeParameterSymbol)
            {
                return false;
            }

            if (type is not INamedTypeSymbol namedType)
            {
                return false;
            }

            switch (namedType.SpecialType)
            {
                case SpecialType.System_Boolean:
                case SpecialType.System_Char:
                case SpecialType.System_SByte:
                case SpecialType.System_Byte:
                case SpecialType.System_Int16:
                case SpecialType.System_UInt16:
                case SpecialType.System_Int32:
                case SpecialType.System_UInt32:
                case SpecialType.System_Int64:
                case SpecialType.System_UInt64:
                case SpecialType.System_Single:
                case SpecialType.System_Double:
                case SpecialType.System_IntPtr:
                case SpecialType.System_UIntPtr:
                case SpecialType.System_Decimal:
                case SpecialType.System_String:
                case SpecialType.System_DateTime:
                    return true;
            }

            if (namedType.ContainingType == null
                && namedType.Arity == 0
                && namedType.ContainingNamespace?.ToDisplayString() == "System"
                && (namedType.Name == "DateTimeOffset" || namedType.Name == "TimeSpan" || namedType.Name == "Guid"))
            {
                return true;
            }

            if (namedType.TypeKind == TypeKind.Enum)
            {
                return true;
            }

            if (namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            {
                return namedType.TypeArguments.Length == 1 && IsDeeplyImmutableType(namedType.TypeArguments[0], visited);
            }

            if (IsAllowedImmutableCollectionType(namedType))
            {
                return AreAllTypeArgumentsDeeplyImmutable(namedType, visited);
            }

            bool isReadOnlyStruct = namedType.TypeKind == TypeKind.Struct && namedType.IsReadOnly;
            bool isSealedClass = namedType.TypeKind == TypeKind.Class && namedType.IsSealed && !namedType.IsAbstract;
            if (!isReadOnlyStruct && !isSealedClass)
            {
                return false;
            }

            for (int i = 0; i < visited.Count; i++)
            {
                if (SymbolEqualityComparer.Default.Equals(visited[i], namedType))
                {
                    return true;
                }
            }

            visited.Add(namedType);

            for (INamedTypeSymbol? current = namedType;
                 current != null && current.SpecialType != SpecialType.System_Object && current.SpecialType != SpecialType.System_ValueType;
                 current = current.BaseType)
            {
                foreach (ISymbol member in current.GetMembers())
                {
                    if (member is IFieldSymbol field && !field.IsStatic && !field.IsConst)
                    {
                        if (!field.IsReadOnly || !IsDeeplyImmutableType(field.Type, visited))
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }
        
    }
}

