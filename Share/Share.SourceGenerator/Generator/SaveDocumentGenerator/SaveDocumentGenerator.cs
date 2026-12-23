using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ET.Generator
{
    [Generator(LanguageNames.CSharp)]
    public sealed class SaveDocumentGenerator : ISourceGenerator
    {
        private sealed class Receiver : ISyntaxContextReceiver
        {
            internal readonly HashSet<INamedTypeSymbol> Types = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            internal readonly Dictionary<INamedTypeSymbol, List<AttributeSyntax>> UnsupportedFields = new Dictionary<INamedTypeSymbol, List<AttributeSyntax>>(SymbolEqualityComparer.Default);
            public void OnVisitSyntaxNode(GeneratorSyntaxContext context)
            {
                if (!(context.Node is AttributeSyntax attribute) || !(attribute.Parent?.Parent is MemberDeclarationSyntax member)) return;
                if (!(member is BaseTypeDeclarationSyntax || member is BaseFieldDeclarationSyntax || member is PropertyDeclarationSyntax || member is EnumMemberDeclarationSyntax)) return;
                BaseTypeDeclarationSyntax? type = member as BaseTypeDeclarationSyntax ?? member.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault();
                if (type == null || !(context.SemanticModel.GetDeclaredSymbol(type) is INamedTypeSymbol symbol)) return;
                this.Types.Add(symbol);
                if (member is PropertyDeclarationSyntax || member is EventFieldDeclarationSyntax)
                {
                    if (!this.UnsupportedFields.TryGetValue(symbol, out List<AttributeSyntax>? attributes))
                        this.UnsupportedFields.Add(symbol, attributes = new List<AttributeSyntax>());
                    attributes.Add(attribute);
                }
            }
        }

        private sealed class Field
        {
            internal IFieldSymbol Symbol = null!;
            internal int Tag;
            internal int Kind;
            internal string Fallback = "";
        }

        private sealed class Edge
        {
            internal Node Target = null!;
            internal Location Location = Location.None;
        }

        private sealed class Node
        {
            internal INamedTypeSymbol Symbol = null!;
            internal AttributeData? Document;
            internal AttributeData? Marker;
            internal int MaxTag;
            internal bool Valid = true;
            internal int Module;
            internal string ModuleName = "";
            internal readonly List<Field> Fields = new List<Field>();
            internal readonly List<Edge> Edges = new List<Edge>();
        }

        private sealed class CatalogEntry
        {
            internal INamedTypeSymbol Module = null!;
            internal int ModuleId;
            internal int Sort;
            internal string CodecExpression = "";
            internal Location Location = Location.None;
        }

        public void Initialize(GeneratorInitializationContext context)
        {
            context.RegisterForSyntaxNotifications(() => new Receiver());
        }

        private static Location At(AttributeData attribute, ISymbol owner)
        {
            return attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? owner.Locations.FirstOrDefault() ?? Location.None;
        }

        private static AttributeData? Attribute(ISymbol symbol, INamedTypeSymbol? type)
        {
            return type == null ? null : symbol.GetAttributes().FirstOrDefault(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, type));
        }

        private static int ArgInt(AttributeData attribute, int index, int fallback = int.MinValue)
        {
            return attribute.ConstructorArguments.Length > index && attribute.ConstructorArguments[index].Value is int value ? value : fallback;
        }

        private static void Error(GeneratorExecutionContext context, Node node, int id, Location location, string reason, Location? other = null)
        {
            node.Valid = false;
            var descriptor = new DiagnosticDescriptor("PDS" + id.ToString("000"), "Invalid save contract", "{0}", "Persistence", DiagnosticSeverity.Error, true);
            context.ReportDiagnostic(Diagnostic.Create(descriptor, location,
                other == null ? null : new[] { other }, null, node.Symbol.ToDisplayString() + ": " + reason));
        }

        private static void ReportCatalogError(GeneratorExecutionContext context, INamedTypeSymbol owner, int id, Location location, string reason, Location? other = null)
        {
            var descriptor = new DiagnosticDescriptor("PDS" + id.ToString("000"), "Invalid save catalog contract", "{0}", "Persistence", DiagnosticSeverity.Error, true);
            context.ReportDiagnostic(Diagnostic.Create(descriptor, location,
                other == null ? null : new[] { other }, null, owner.ToDisplayString() + ": " + reason));
        }

        public void Execute(GeneratorExecutionContext context)
        {
            INamedTypeSymbol? document = context.Compilation.GetTypeByMetadataName("ET.SaveDocumentAttribute");
            INamedTypeSymbol? valueObject = context.Compilation.GetTypeByMetadataName("ET.SaveObjectAttribute");
            INamedTypeSymbol? saveField = context.Compilation.GetTypeByMetadataName("ET.SaveFieldAttribute");
            if (document == null || valueObject == null || saveField == null || !(context.SyntaxContextReceiver is Receiver receiver)) return;
            INamedTypeSymbol? list = context.Compilation.GetTypeByMetadataName("ET.ObservableList`1");
            INamedTypeSymbol? flags = context.Compilation.GetTypeByMetadataName("System.FlagsAttribute");
            INamedTypeSymbol? dictionary = context.Compilation.GetTypeByMetadataName("ET.ObservableDictionary`2");
            INamedTypeSymbol? genericList = context.Compilation.GetTypeByMetadataName("System.Collections.Generic.List`1");
            INamedTypeSymbol? genericDictionary = context.Compilation.GetTypeByMetadataName("System.Collections.Generic.Dictionary`2");
            INamedTypeSymbol? modules = context.Compilation.GetTypeByMetadataName("ET.GameModuleEnum");
            var moduleValues = modules?.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue && f.ConstantValue is int)
                .OrderBy(f => f.Name, StringComparer.Ordinal).ToArray() ?? Array.Empty<IFieldSymbol>();
            var nodes = new Dictionary<INamedTypeSymbol, Node>(SymbolEqualityComparer.Default);
            var invalidEnums = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            foreach (INamedTypeSymbol symbol in receiver.Types.OrderBy(t => t.ToDisplayString(), StringComparer.Ordinal))
            {
                AttributeData? root = Attribute(symbol, document);
                AttributeData? obj = Attribute(symbol, valueObject);
                AttributeSyntax[] unsupported = receiver.UnsupportedFields.TryGetValue(symbol, out List<AttributeSyntax>? attributes)
                    ? attributes.Where(a => SymbolEqualityComparer.Default.Equals(context.Compilation.GetSemanticModel(a.SyntaxTree).GetSymbolInfo(a).Symbol?.ContainingType, saveField)).ToArray()
                    : Array.Empty<AttributeSyntax>();
                bool annotated = unsupported.Length != 0 || symbol.GetMembers().OfType<IFieldSymbol>().Any(f => Attribute(f, saveField) != null);
                bool enumeration = symbol.TypeKind == TypeKind.Enum;
                if (enumeration)
                {
                    foreach (IFieldSymbol member in symbol.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsImplicitlyDeclared))
                    {
                        AttributeData? enumMarker = Attribute(member, saveField);
                        if (enumMarker == null) continue;
                        invalidEnums.Add(symbol);
                        var invalid = new Node { Symbol = symbol };
                        Error(context, invalid, 1, At(enumMarker, member), "save field attributes are not allowed on enum members");
                    }
                    continue;
                }
                if (root == null && obj == null && !annotated) continue;
                var node = new Node { Symbol = symbol, Document = root, Marker = root ?? obj };
                nodes.Add(symbol, node);
                AttributeData? marker = root ?? obj ?? symbol.GetMembers().OfType<IFieldSymbol>().Select(f => Attribute(f, saveField)).FirstOrDefault(a => a != null);
                Location location = marker != null ? At(marker, symbol) : unsupported.FirstOrDefault()?.GetLocation() ?? symbol.Locations.FirstOrDefault() ?? Location.None;
                bool ordinary = symbol.DeclaringSyntaxReferences.All(r => r.GetSyntax() is ClassDeclarationSyntax);
                if ((root == null && obj == null) || (root != null && obj != null) || !ordinary || symbol.TypeKind != TypeKind.Class ||
                    symbol.ContainingNamespace.ToDisplayString() != "ET" || symbol.ContainingType != null || symbol.DeclaredAccessibility != Accessibility.Public ||
                    symbol.IsAbstract || symbol.IsStatic || symbol.Arity != 0 || symbol.BaseType?.SpecialType != SpecialType.System_Object ||
                    !symbol.InstanceConstructors.Any(c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public))
                    Error(context, node, 1, location, "requires exactly one marker on a top-level public ordinary ET class with a public parameterless constructor");
                if (root != null || obj != null)
                    foreach (AttributeSyntax attribute in unsupported)
                        Error(context, node, 8, attribute.GetLocation(), "save fields must be public mutable instance fields");
                if (root != null)
                {
                    node.Module = ArgInt(root, 0);
                    node.MaxTag = ArgInt(root, 1, 0);
                    IFieldSymbol? module = moduleValues.FirstOrDefault(f => (int)f.ConstantValue! == node.Module && symbol.Name == f.Name + "ModuleData");
                    if (module == null) Error(context, node, 2, At(root, symbol), "module must be declared and match XModuleData");
                    else node.ModuleName = module.Name;
                    if (moduleValues.Any(f => f.Name == "Backpack" && (int)f.ConstantValue! == node.Module))
                        Error(context, node, 3, At(root, symbol), "module number is reserved for a retained codec");
                    string codec = "ET." + (module?.Name ?? symbol.Name.Replace("ModuleData", "")) + "ModuleDocumentCodec";
                    if (context.Compilation.GetTypeByMetadataName(codec) != null)
                        Error(context, node, 15, At(root, symbol), "non-generic codec already exists: " + codec);
                }
                else if (obj != null)
                {
                    node.MaxTag = ArgInt(obj, 0, 0);
                }
            }
            foreach (var group in nodes.Values.Where(n => n.Document != null).GroupBy(n => n.Module).Where(g => g.Count() > 1))
            {
                Node[] duplicates = group.ToArray();
                foreach (Node node in duplicates)
                {
                    Node other = duplicates.First(n => n != node);
                    Error(context, node, 3, At(node.Document!, node.Symbol), "duplicate module number; other root " + other.Symbol.ToDisplayString(), At(other.Document!, other.Symbol));
                }
            }
            foreach (Node node in nodes.Values)
            {
                var active = new Dictionary<int, Location>();
                if (node.Marker != null && (node.MaxTag < 0 || node.MaxTag > ushort.MaxValue))
                {
                    Error(context, node, 4, At(node.Marker, node.Symbol), "maxTag outside 0..65535");
                }
                foreach (IFieldSymbol member in node.Symbol.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsImplicitlyDeclared))
                {
                    AttributeData? attribute = Attribute(member, saveField);
                    if (attribute == null) continue;
                    int tag = ArgInt(attribute, 0);
                    Location location = At(attribute, member);
                    var field = new Field { Symbol = member, Tag = tag };
                    node.Fields.Add(field);
                    if (tag < 1 || tag > ushort.MaxValue) Error(context, node, 4, location, "active tag outside 1..65535");
                    if (active.TryGetValue(tag, out Location? other)) Error(context, node, 5, location, "duplicate active tag " + tag, other);
                    else active.Add(tag, location);
                    if (member.DeclaredAccessibility != Accessibility.Public || member.IsStatic || member.IsReadOnly || member.IsConst || member.IsVolatile || member.IsFixedSizeBuffer)
                        Error(context, node, 8, location, "save fields must be public mutable instance fields");
                    if (member.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is VariableDeclaratorSyntax variable && variable.Parent is VariableDeclarationSyntax declaration && declaration.Variables.Count != 1))
                        Error(context, node, 9, location, "save field requires a single variable declaration");
                    switch (member.Type.SpecialType)
                    {
                        case SpecialType.System_Int32: field.Kind = 1; break;
                        case SpecialType.System_Int64: field.Kind = 2; break;
                        case SpecialType.System_Boolean: field.Kind = 3; break;
                        case SpecialType.System_String:
                            field.Kind = 4;
                            VariableDeclaratorSyntax? syntax = member.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<VariableDeclaratorSyntax>().FirstOrDefault();
                            Optional<object?> constant = syntax?.Initializer == null ? default : context.Compilation.GetSemanticModel(syntax.SyntaxTree).GetConstantValue(syntax.Initializer.Value);
                            if (!constant.HasValue || !(constant.Value is string text)) Error(context, node, 14, location, "string requires a non-null constant initializer");
                            else field.Fallback = SymbolDisplay.FormatLiteral(text, true);
                            break;
                        default:
                            if (member.Type is INamedTypeSymbol named && named.TypeKind == TypeKind.Enum)
                            {
                                field.Kind = 5;
                                if (invalidEnums.Contains(named)) node.Valid = false;
                                else if (named.EnumUnderlyingType?.SpecialType != SpecialType.System_Int32 || Attribute(named, flags) != null || !named.GetMembers().OfType<IFieldSymbol>().Any(f => f.HasConstantValue))
                                    Error(context, node, 11, location, "enum must have int storage, constants, and no Flags");
                            }
                            else if (member.Type is INamedTypeSymbol collection && SymbolEqualityComparer.Default.Equals(collection.OriginalDefinition, list) && collection.TypeArguments[0].SpecialType == SpecialType.System_Int64)
                                field.Kind = 6;
                            else if (member.Type is INamedTypeSymbol intList && SymbolEqualityComparer.Default.Equals(intList.OriginalDefinition, genericList) && intList.TypeArguments[0].SpecialType == SpecialType.System_Int32)
                                field.Kind = 10;
                            else if (member.Type is INamedTypeSymbol stringList && SymbolEqualityComparer.Default.Equals(stringList.OriginalDefinition, genericList) && stringList.TypeArguments[0].SpecialType == SpecialType.System_String)
                                field.Kind = 11;
                            else if (member.Type is INamedTypeSymbol stringIntMap && SymbolEqualityComparer.Default.Equals(stringIntMap.OriginalDefinition, genericDictionary) &&
                                stringIntMap.TypeArguments[0].SpecialType == SpecialType.System_String && stringIntMap.TypeArguments[1].SpecialType == SpecialType.System_Int32)
                                field.Kind = 12;
                            else
                            {
                                ITypeSymbol target = member.Type;
                                bool objectList = member.Type is INamedTypeSymbol container && SymbolEqualityComparer.Default.Equals(container.OriginalDefinition, list);
                                if (objectList) target = ((INamedTypeSymbol)member.Type).TypeArguments[0];
                                if (member.Type is INamedTypeSymbol map && SymbolEqualityComparer.Default.Equals(map.OriginalDefinition, dictionary) &&
                                    map.TypeArguments[0].SpecialType == SpecialType.System_Int64 && map.TypeArguments[1].SpecialType == SpecialType.System_Int32)
                                    field.Kind = 7;
                                else if (target is INamedTypeSymbol objectType && nodes.TryGetValue(objectType, out Node? child) && Attribute(objectType, valueObject) != null)
                                {
                                    field.Kind = objectList ? 9 : 8;
                                    node.Edges.Add(new Edge { Target = child, Location = location });
                                }
                                else Error(context, node, 10, location, "unsupported field shape");
                            }
                            break;
                    }
                }
                node.Fields.Sort((a, b) => a.Tag.CompareTo(b.Tag));
                if (node.Marker != null && node.Fields.Count > 0)
                {
                    Field highest = node.Fields[node.Fields.Count - 1];
                    if (highest.Tag >= 1 && highest.Tag <= ushort.MaxValue && node.MaxTag >= 0 && node.MaxTag <= ushort.MaxValue && node.MaxTag < highest.Tag)
                    {
                        Error(context, node, 6, At(node.Marker, node.Symbol),
                            "maxTag (" + node.MaxTag + ") must be >= highest active tag (" + highest.Tag + ")",
                            At(Attribute(highest.Symbol, saveField)!, highest.Symbol));
                    }
                }
                if (node.Fields.Count > 128) Error(context, node, 13, At(Attribute(node.Fields[128].Symbol, saveField)!, node.Fields[128].Symbol), "more than 128 active fields");
            }
            var colors = new Dictionary<Node, int>();
            foreach (Node node in nodes.Values) Visit(context, node, colors);
            var depths = new Dictionary<Node, int>();
            foreach (Node node in nodes.Values)
                if (Depth(node, new HashSet<Node>(), depths) > 8)
                    Error(context, node, 13, node.Edges.First(e => Depth(e.Target, new HashSet<Node>(), depths) >= 8).Location, "object path exceeds 8 levels");
            foreach (Node node in nodes.Values.Where(n => n.Document != null && Valid(n, new HashSet<Node>())))
                context.AddSource("ET." + node.ModuleName + "ModuleDocumentCodec.g.cs", SourceText.From(Emit(node), Encoding.UTF8));
            EmitCatalog(context, receiver, nodes);
        }

        private static void EmitCatalog(GeneratorExecutionContext context, Receiver receiver, Dictionary<INamedTypeSymbol, Node> nodes)
        {
            INamedTypeSymbol? catalogType = context.Compilation.GetTypeByMetadataName("ET.PlayerDataModuleCatalog");
            if (catalogType == null || !SymbolEqualityComparer.Default.Equals(catalogType.ContainingAssembly, context.Compilation.Assembly)) return;
            INamedTypeSymbol? gameModuleAttr = context.Compilation.GetTypeByMetadataName("ET.GameModuleAttribute");
            INamedTypeSymbol? codecInterface = context.Compilation.GetTypeByMetadataName("ET.IPlayerDocumentCodec`1");
            if (gameModuleAttr == null || codecInterface == null) return;

            var entries = new List<CatalogEntry>();
            var moduleIds = new Dictionary<int, CatalogEntry>();
            bool valid = true;

            foreach (INamedTypeSymbol symbol in receiver.Types.OrderBy(t => TypeName(t), StringComparer.Ordinal))
            {
                if (!ModuleIdentityResolver.TryResolveGameModule(context.Compilation, symbol, out ModuleIdentityInfo identity)) continue;
                int moduleId = identity.ModuleId;
                int sort = identity.Sort;
                AttributeData moduleMarker = identity.GameModuleAttribute;

                Location location = At(moduleMarker, symbol);
                INamedTypeSymbol? dataType = identity.DataType;
                Node? docNode = dataType != null && nodes.TryGetValue(dataType, out Node? found) && found.Document != null ? found : null;

                int codecArgIndex = 2;
                if (moduleMarker.AttributeConstructor != null)
                {
                    for (int i = 0; i < moduleMarker.AttributeConstructor.Parameters.Length; i++)
                    {
                        if (moduleMarker.AttributeConstructor.Parameters[i].Name == "codecType")
                        {
                            codecArgIndex = i;
                            break;
                        }
                    }
                }
                bool hasExplicitCodec = moduleMarker.ConstructorArguments.Length > codecArgIndex && moduleMarker.ConstructorArguments[codecArgIndex].Value != null;
                string? codecExpr = null;

                if (hasExplicitCodec)
                {
                    INamedTypeSymbol? codecType = moduleMarker.ConstructorArguments[codecArgIndex].Value as INamedTypeSymbol;
                    if (docNode != null)
                    {
                        valid = false;
                        ReportCatalogError(context, symbol, 16, location, "cannot specify codecType when data type already has [SaveDocument]");
                        continue;
                    }
                    if (!IsValidExplicitCodec(context, codecType, codecInterface, dataType, out string reason))
                    {
                        valid = false;
                        ReportCatalogError(context, symbol, 16, location, reason);
                        continue;
                    }
                    codecExpr = "new " + TypeName(codecType!) + "()";
                }
                else if (docNode != null)
                {
                    if (docNode.Module != moduleId)
                    {
                        valid = false;
                        ReportCatalogError(context, symbol, 17, location,
                            "GameModule module ID (" + moduleId + ") does not match [SaveDocument] module ID (" + docNode.Module + ")");
                        continue;
                    }
                    if (!Valid(docNode, new HashSet<Node>()))
                    {
                        valid = false;
                        continue;
                    }
                    codecExpr = "new global::ET." + docNode.ModuleName + "ModuleDocumentCodec()";
                }
                else
                {
                    continue;
                }

                var entry = new CatalogEntry
                {
                    Module = symbol,
                    ModuleId = moduleId,
                    Sort = sort,
                    CodecExpression = codecExpr,
                    Location = location,
                };
                if (moduleIds.TryGetValue(moduleId, out CatalogEntry? existing))
                {
                    valid = false;
                    ReportCatalogError(context, symbol, 18, location, "duplicate persistent GameModule module ID " + moduleId, existing.Location);
                    continue;
                }
                moduleIds.Add(moduleId, entry);
                entries.Add(entry);
            }

            if (!valid) return;

            var code = new StringBuilder();
            code.AppendLine("// <auto-generated/>");
            code.AppendLine("namespace ET {");
            code.AppendLine("public static partial class PlayerDataModuleCatalog {");
            code.AppendLine("public static partial global::System.Collections.Generic.IReadOnlyList<global::ET.PlayerDataModuleRegistration> CreateDefaultRegistrations() {");
            code.AppendLine("return global::System.Array.AsReadOnly(new global::ET.PlayerDataModuleRegistration[] {");
            foreach (CatalogEntry entry in entries.OrderBy(e => e.Sort).ThenBy(e => e.ModuleId))
            {
                code.AppendLine("Create(typeof(" + TypeName(entry.Module) + "), " + entry.ModuleId + ", " + entry.Sort + ", " + entry.CodecExpression + "),");
            }
            code.AppendLine("}); }");
            code.AppendLine("} }");
            context.AddSource("ET.PlayerDataModuleCatalog.g.cs", SourceText.From(code.ToString(), Encoding.UTF8));
        }

        private static bool IsValidExplicitCodec(
            GeneratorExecutionContext context,
            INamedTypeSymbol? codecType,
            INamedTypeSymbol codecInterface,
            INamedTypeSymbol? dataType,
            out string reason)
        {
            if (codecType == null || codecType.TypeKind != TypeKind.Class || codecType.IsAbstract || codecType.IsGenericType || codecType.IsUnboundGenericType)
            {
                reason = "codecType must be a non-abstract non-generic class";
                return false;
            }
            bool hasCtor = codecType.InstanceConstructors.Any(c =>
                c.Parameters.Length == 0 &&
                (c.DeclaredAccessibility == Accessibility.Public ||
                 (c.DeclaredAccessibility == Accessibility.Internal && SymbolEqualityComparer.Default.Equals(c.ContainingAssembly, context.Compilation.Assembly))));
            if (!hasCtor)
            {
                reason = "codecType " + codecType.ToDisplayString() + " must declare an accessible parameterless constructor";
                return false;
            }
            INamedTypeSymbol[] implemented = codecType.AllInterfaces
                .Where(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, codecInterface))
                .ToArray();
            if (implemented.Length != 1)
            {
                reason = "codecType " + codecType.ToDisplayString() + " must implement IPlayerDocumentCodec<TData> exactly once";
                return false;
            }
            if (dataType != null && !SymbolEqualityComparer.Default.Equals(implemented[0].TypeArguments[0], dataType))
            {
                reason = "codecType " + codecType.ToDisplayString() + " data type does not match [GetSetDataClass] " + dataType.ToDisplayString();
                return false;
            }
            reason = "";
            return true;
        }

        private static void Visit(GeneratorExecutionContext context, Node node, Dictionary<Node, int> colors)
        {
            if (colors.ContainsKey(node)) return;
            colors[node] = 1;
            foreach (Edge edge in node.Edges)
            {
                if (colors.TryGetValue(edge.Target, out int color) && color == 1) Error(context, node, 12, edge.Location, "cyclic object dependency");
                else Visit(context, edge.Target, colors);
            }
            colors[node] = 2;
        }

        private static int Depth(Node node, HashSet<Node> path, Dictionary<Node, int> depths)
        {
            if (depths.TryGetValue(node, out int known)) return known;
            if (!path.Add(node)) return 0;
            int depth = 1;
            foreach (Edge edge in node.Edges) depth = Math.Max(depth, 1 + Depth(edge.Target, path, depths));
            path.Remove(node);
            depths[node] = depth;
            return depth;
        }

        private static bool Valid(Node node, HashSet<Node> seen)
        {
            if (!node.Valid) return false;
            if (!seen.Add(node)) return true;
            return node.Edges.All(e => Valid(e.Target, seen));
        }

        private static string TypeName(ITypeSymbol symbol) => symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        private static string Member(IFieldSymbol symbol) => "@" + symbol.Name;
        private static IEnumerable<int> EnumValues(IFieldSymbol field) => ((INamedTypeSymbol)field.Type).GetMembers().OfType<IFieldSymbol>()
            .Where(f => f.HasConstantValue).Select(f => (int)f.ConstantValue!).Distinct().OrderBy(v => v);

        private static string Emit(Node node)
        {
            string type = TypeName(node.Symbol);
            string owner = SymbolDisplay.FormatLiteral(node.Symbol.ToDisplayString(), true);
            var code = new StringBuilder();
            code.AppendLine("// <auto-generated/>");
            code.AppendLine("namespace ET {");
            code.AppendLine("public sealed class " + node.ModuleName + "ModuleDocumentCodec : global::ET.IPlayerDocumentCodec<" + type + "> {");
            code.AppendLine("public " + node.ModuleName + "ModuleDocumentCodec() { }");
            code.AppendLine("public int ModuleId => (int)global::ET.GameModuleEnum.@" + node.ModuleName + ";");
            code.AppendLine("public int SchemaVersion => 1;");
            code.AppendLine("public " + type + " CreateDefault() => new " + type + "();");
            code.AppendLine("public byte[] Encode(" + type + " data) {");
            code.AppendLine("if (data == null) throw new global::System.ArgumentNullException(nameof(data));");
            code.AppendLine("var writer = new global::ET.SaveTlvWriter(" + owner + "); Write(writer, data, 1); return writer.ToArray(); }");
            code.AppendLine("public " + type + " Decode(byte[] payload) { var reader = new global::ET.SaveTlvReader(payload, " + owner + "); return Read" + node.Symbol.Name + "(reader, reader.Length, 1); }");
            var reachable = new List<Node>();
            Collect(node, new HashSet<Node>(), reachable);
            foreach (Node current in reachable.OrderBy(n => TypeName(n.Symbol), StringComparer.Ordinal)) EmitObject(code, current, owner);
            code.AppendLine("} }");
            return code.ToString();
        }

        private static void Collect(Node node, HashSet<Node> seen, List<Node> output)
        {
            if (!seen.Add(node)) return;
            output.Add(node);
            foreach (Edge edge in node.Edges) Collect(edge.Target, seen, output);
        }

        private static void EmitObject(StringBuilder code, Node node, string owner)
        {
            string type = TypeName(node.Symbol);
            string write = node.Document != null ? "Write" : "Write" + node.Symbol.Name;
            code.AppendLine("private static void " + write + "(global::ET.SaveTlvWriter writer, " + type + " data, int depth) {");
            code.AppendLine("global::ET.SaveTlv.CheckDepth(" + owner + ", depth); if (data == null) throw global::ET.SaveTlv.Error(" + owner + ", 0, \"null object\"); writer.EnterObject(depth);");
            foreach (Field field in node.Fields)
            {
                string member = "data." + Member(field.Symbol);
                string tag = field.Tag.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (field.Kind == 5)
                {
                    code.AppendLine("switch ((int)" + member + ") {");
                    foreach (int value in EnumValues(field.Symbol)) code.AppendLine("case " + value.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": break;");
                    code.AppendLine("default: throw global::ET.SaveTlv.Error(" + owner + ", " + tag + ", \"invalid enum\"); }");
                    code.AppendLine("writer.WriteI32(" + tag + ", (int)" + member + ", global::ET.SaveKind.Enum32);");
                }
                else if (field.Kind == 8 || field.Kind == 9)
                {
                    var target = field.Kind == 8 ? field.Symbol.Type : ((INamedTypeSymbol)field.Symbol.Type).TypeArguments[0];
                    code.AppendLine("{");
                    if (field.Kind == 8)
                    {
                        code.AppendLine("if (" + member + " == null) throw global::ET.SaveTlv.Error(" + owner + ", " + tag + ", \"null object\");");
                        code.AppendLine("int start = writer.BeginField(" + tag + ", global::ET.SaveKind.Object); Write" + target.Name + "(writer, " + member + ", depth + 1); writer.EndField(start);");
                    }
                    else
                    {
                        code.AppendLine("int count = " + member + " == null ? 0 : " + member + ".Count; int start = writer.BeginObjectList(" + tag + ", count);");
                        code.AppendLine("for (int i = 0; i < count; i++) { if (" + member + "[i] == null) throw global::ET.SaveTlv.Error(" + owner + ", " + tag + ", \"null object item\"); int item = writer.BeginObjectItem(" + tag + "); Write" + target.Name + "(writer, " + member + "[i], depth + 1); writer.EndField(item); } writer.EndField(start);");
                    }
                    code.AppendLine("}");
                }
                else
                {
                    string method = new[] { "", "WriteI32", "WriteI64", "WriteBool", "WriteUtf8", "", "WriteLongList", "WriteLongIntMap", "", "", "WriteIntList", "WriteStringList", "WriteStringIntMap" }[field.Kind];
                    code.AppendLine("writer." + method + "(" + tag + ", " + member + (field.Kind == 4 ? " ?? " + field.Fallback : "") + ");");
                }
            }
            code.AppendLine("writer.LeaveObject(); }");
            code.AppendLine("private static " + type + " Read" + node.Symbol.Name + "(global::ET.SaveTlvReader reader, int end, int depth) {");
            code.AppendLine("global::ET.SaveTlv.CheckDepth(" + owner + ", depth); var data = new " + type + "(); int lastTag = 0, fieldCount = 0;");
            code.AppendLine("while (reader.Position < end) { global::ET.SaveKind kind; int valueEnd; int tag = reader.ReadHeader(end, depth, ref lastTag, ref fieldCount, out kind, out valueEnd); switch (tag) {");
            foreach (Field field in node.Fields)
            {
                string tag = field.Tag.ToString(System.Globalization.CultureInfo.InvariantCulture);
                string kind = new[] { "", "I32", "I64", "Bool", "Utf8", "Enum32", "LongList", "LongIntMap", "Object", "ObjectList", "IntList", "StringList", "StringIntMap" }[field.Kind];
                string member = "data." + Member(field.Symbol);
                code.AppendLine("case " + tag + ": { reader.ExpectKind(kind, global::ET.SaveKind." + kind + ", tag);");
                if (field.Kind == 5)
                {
                    code.AppendLine("int value = reader.ReadI32(valueEnd, tag); switch (value) {");
                    foreach (int value in EnumValues(field.Symbol)) code.AppendLine("case " + value.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": break;");
                    code.AppendLine("default: throw global::ET.SaveTlv.Error(" + owner + ", tag, \"invalid enum\"); }");
                    code.AppendLine(member + " = (" + TypeName(field.Symbol.Type) + ")value;");
                }
                else if (field.Kind == 8) code.AppendLine(member + " = Read" + field.Symbol.Type.Name + "(reader, valueEnd, depth + 1);");
                else if (field.Kind == 9)
                {
                    ITypeSymbol target = ((INamedTypeSymbol)field.Symbol.Type).TypeArguments[0];
                    code.AppendLine("int count = reader.ReadObjectListCount(valueEnd, tag); var items = new " + TypeName(field.Symbol.Type) + "(); for (int i = 0; i < count; i++) { int itemEnd = reader.ReadObjectEnd(valueEnd, tag); items.Add(Read" + target.Name + "(reader, itemEnd, depth + 1)); } " + member + " = items;");
                }
                else code.AppendLine(member + " = reader.Read" + kind + "(valueEnd, tag);");
                code.AppendLine("break; }");
            }
            code.AppendLine("default: reader.Skip(kind, valueEnd, tag, depth); break; } if (reader.Position != valueEnd) throw global::ET.SaveTlv.Error(" + owner + ", tag, \"unconsumed value\"); } return data; }");
        }
    }
}
