using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ET.Analyzer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ET.Generator
{
    [Generator(LanguageNames.CSharp)]
    public class ModuleDataGetSetGenerator : BaseGetSetGenerator
    {
        private record struct EventName(string Name, string FieldType, string className);

        private record struct GetSetField(
            FieldDeclarationSyntax syntax,
            VariableDeclaratorSyntax variable,
            IFieldSymbol fieldSymbol,
            AttributeSyntax attribute);

        public override void Initialize(GeneratorInitializationContext context)
        {
            context.RegisterForSyntaxNotifications(() => ModuleDataGetSetSyntaxContextReceiver.Create());
        }

        protected override BaseSyntaxContextReceiver? GetSyntaxContextReceiver(ISyntaxContextReceiver? receiver)
        {
            // 创建一个虚拟的 BaseSyntaxContextReceiver 来满足基类要求
            return new DummyBaseSyntaxContextReceiver();
        }

        protected override void ExecuteGeneration(GeneratorExecutionContext context, BaseSyntaxContextReceiver receiver)
        {
            // 直接从 context.SyntaxContextReceiver 获取我们的 receiver
            var moduleDataReceiver = context.SyntaxContextReceiver as ModuleDataGetSetSyntaxContextReceiver;
            if (moduleDataReceiver == null)
            {
                return;
            }

            // 收集所有的事件模式用于生成 ModuleDataEvents 类
            var allEventName = new HashSet<EventName>();

            // 处理带有 GetSetDataClassAttribute 的类
            if (moduleDataReceiver.ClassWithGetSetDataAttribute.Count > 0)
            {
                var processedSymbols = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
                foreach (var classInfo in moduleDataReceiver.ClassWithGetSetDataAttribute)
                {
                    var semanticModel = context.Compilation.GetSemanticModel(classInfo.classDeclaration.SyntaxTree);
                    if (semanticModel.GetDeclaredSymbol(classInfo.classDeclaration) is not INamedTypeSymbol classTypeSymbol)
                    {
                        continue;
                    }

                    if (!processedSymbols.Add(classTypeSymbol))
                    {
                        continue;
                    }

                    ProcessGetSetDataClass(classInfo, classTypeSymbol, context, allEventName);
                }
            }

            // 生成 ModuleDataEvents 类
            GenerateModuleDataEventsClass(context, allEventName);
        }

        // 虚拟的 BaseSyntaxContextReceiver 实现
        private class DummyBaseSyntaxContextReceiver : BaseSyntaxContextReceiver
        {
            protected override string AttributeTypeName => "Dummy";
        }

        /// <summary>
        /// 生成 ModuleDataEvents 类
        /// </summary>
        private void GenerateModuleDataEventsClass(GeneratorExecutionContext context, HashSet<EventName> allEventName)
        {
            if (allEventName.Count == 0)
            {
                return;
            }

            var eventsClassBuilder = new StringBuilder();
            eventsClassBuilder.AppendLine("using System;");
            eventsClassBuilder.AppendLine("using System.Collections;");
            eventsClassBuilder.AppendLine("using System.Collections.Generic;");
            eventsClassBuilder.AppendLine("namespace ET");
            eventsClassBuilder.AppendLine("{");
            eventsClassBuilder.AppendLine("/// <summary>");
            eventsClassBuilder.AppendLine("/// ModuleData 事件常量类");
            eventsClassBuilder.AppendLine("/// </summary>");
            eventsClassBuilder.AppendLine("public partial class ModuleDataEvents");
            eventsClassBuilder.AppendLine("{");

            foreach (var eventName in allEventName)
            {
                eventsClassBuilder.AppendLine($"/// {eventName.FieldType.Replace("<", "[").Replace(">", "]")};");
                eventsClassBuilder.AppendLine(
                    $"public const int {eventName.Name} = {eventName.Name.GetIntHashCode()};");
                eventsClassBuilder.AppendLine();
            }

            eventsClassBuilder.AppendLine("private static Dictionary<string, Type> Event2Types = new ()");
            eventsClassBuilder.AppendLine("{");
            foreach (var eventName in allEventName)
            {
                if (eventName.FieldType.Contains("<") && eventName.FieldType.Contains(">"))
                {
                    eventsClassBuilder.AppendLine($"{{ \"{eventName.Name}\" , typeof(ICollection) }},");
                }
                else
                {
                    eventsClassBuilder.AppendLine($"{{ \"{eventName.Name}\" , typeof({eventName.FieldType}) }},");
                }
            }

            eventsClassBuilder.AppendLine("};");

            eventsClassBuilder.AppendLine("}");
            eventsClassBuilder.AppendLine("}");

            string eventsClassCode = eventsClassBuilder.ToString();
            string eventsFileName = "ET.ModuleDataEvents.g.cs";

            context.AddSource(eventsFileName, CodeFormater.FormatCSharpCode(eventsClassCode));
        }

        /// <summary>
        /// 处理带有 GetSetDataClassAttribute 的类
        /// </summary>
        private void ProcessGetSetDataClass(
            (ClassDeclarationSyntax classDeclaration, AttributeSyntax attribute) classInfo,
            INamedTypeSymbol classTypeSymbol,
            GeneratorExecutionContext context, HashSet<EventName> allEventName)
        {
            if (!classInfo.classDeclaration.IsPartial())
            {
                context.ReportDiagnostic(Diagnostic.Create(GetSetGeneratorRule.Rule, classInfo.classDeclaration.Identifier.GetLocation()));
                return;
            }

            var compilation = context.Compilation;

            INamedTypeSymbol? dataTypeSymbol = ModuleIdentityResolver.ResolveGetSetDataType(compilation, classTypeSymbol);
            if (dataTypeSymbol == null)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    GetSetDataTypeNotFoundRule.Rule,
                    classInfo.attribute.GetLocation(),
                    classTypeSymbol.Name));
                return;
            }

            string dataTypeName = dataTypeSymbol.Name;

            var dataTypeClassDeclarations = dataTypeSymbol.DeclaringSyntaxReferences
                .Select(r => r.GetSyntax())
                .OfType<ClassDeclarationSyntax>()
                .ToList();
            if (dataTypeClassDeclarations.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    GetSetDataTypeNotFoundRule.Rule,
                    classInfo.attribute.GetLocation(),
                    classTypeSymbol.Name));
                return;
            }

            string? resolvedDataFieldName = FindDataFieldName(classTypeSymbol, dataTypeSymbol);
            if (string.IsNullOrEmpty(resolvedDataFieldName))
            {
                string suggestedFieldName = char.ToLower(dataTypeName[0]) + dataTypeName.Substring(1);
                context.ReportDiagnostic(Diagnostic.Create(
                    GetSetDataFieldNotFoundRule.Rule,
                    classInfo.classDeclaration.Identifier.GetLocation(),
                    classTypeSymbol.Name,
                    dataTypeName,
                    suggestedFieldName));
                return;
            }

            if (!ModuleIdentityResolver.TryResolveGameModule(compilation, classTypeSymbol, out ModuleIdentityInfo moduleIdentity))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    GetSetDataGameModuleMissingRule.Rule,
                    classInfo.classDeclaration.Identifier.GetLocation(),
                    classTypeSymbol.Name));
                return;
            }

            // 获取 DataType 全部 partial 声明中带有 BaseModuleDataGetSetAttribute 的字段
            var fieldsToGenerate = GetFieldsWithEventModuleDataAttribute(dataTypeClassDeclarations, compilation);

            // 生成属性到目标类
            GeneratePropertiesForGetSetDataClass(classTypeSymbol, dataTypeSymbol,
                moduleIdentity.ModuleId, resolvedDataFieldName!, fieldsToGenerate, context, allEventName);
        }

        /// <summary>
        /// 为带有 GetSetDataClassAttribute 的类生成属性
        /// </summary>
        private void GeneratePropertiesForGetSetDataClass(
            INamedTypeSymbol classTypeSymbol,
            INamedTypeSymbol dataTypeSymbol,
            int moduleId,
            string dataFieldName,
            List<GetSetField> fieldsToGenerate,
            GeneratorExecutionContext context,
            HashSet<EventName> allEventName)
        {
            string className = classTypeSymbol.Name;
            string namespaceName = GetNamespaceName(classTypeSymbol);
            string dataTypeFullName = dataTypeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

            StringBuilder generatedProperties = new StringBuilder();
            List<GetSetField> normalFields = new List<GetSetField>();
            List<GetSetField> observableFields = new List<GetSetField>();

            // 为每个字段生成属性
            foreach (var field in fieldsToGenerate)
            {
                string fieldName = field.fieldSymbol.Type.ToString();
                if (fieldName.Contains("ObservableList") || fieldName.Contains("ObservableDictionary"))
                {
                    observableFields.Add(field);
                }
                else
                {
                    normalFields.Add(field);
                }
            }

            StringBuilder generatedFields = new StringBuilder();
            generatedFields.AppendLine($"private const int ModuleId = {moduleId};");
            generatedFields.AppendLine("private IPlayerDataStore store;");
            generatedFields.AppendLine("private int bindGeneration;");
            StringBuilder postDataFunc = new StringBuilder("public void PostData(){");
            StringBuilder markDirtyFunc = new StringBuilder("public void MarkDirty(){");
            StringBuilder bindDataFunc = new StringBuilder($"public void BindData({dataTypeFullName} data, IPlayerDataStore store){{");
            StringBuilder unbindDataFunc = new StringBuilder("public void UnbindData(){");
            markDirtyFunc.AppendLine();
            markDirtyFunc.AppendLine("if (this.store != null)");
            markDirtyFunc.AppendLine("{");
            markDirtyFunc.AppendLine("    this.store.MarkDirty(ModuleId);");
            markDirtyFunc.AppendLine("}");
            bindDataFunc.AppendLine();
            bindDataFunc.AppendLine("this.UnbindData();");
            bindDataFunc.AppendLine("this.store = store;");
            bindDataFunc.AppendLine($"this.{dataFieldName} = data;");
            if (observableFields.Count > 0)
            {
                bindDataFunc.AppendLine($"if (this.{dataFieldName} != null)");
                bindDataFunc.AppendLine("{");
                bindDataFunc.AppendLine("    int generation = this.bindGeneration;");
            }
            unbindDataFunc.AppendLine();
            unbindDataFunc.AppendLine("this.OnUnbindData();");
            unbindDataFunc.AppendLine("this.bindGeneration++;");
            unbindDataFunc.AppendLine("this.store = null;");
            postDataFunc.AppendLine();
            foreach (var field in normalFields)
            {
                string fieldName = field.variable.Identifier.Text;
                string propertyName = CapitalizeFirstLetter(fieldName);

                // 获取数据类的语义模型（修复报错）
                var dataClassSemanticModel = context.Compilation.GetSemanticModel(field.syntax.SyntaxTree);

                // 获取字段属性的参数
                var moduleDataGetSetStruct = ModuleDataGetSetDefine.GetPattern(dataClassSemanticModel, field.attribute);

                // 计算返回类型
                string returnType =
                    ModuleDataTypeExpressionCalculator.CalculateReturnType(moduleDataGetSetStruct.ReturnType,
                        field.fieldSymbol);

                // 生成 get 模式（访问数据字段）
                string getPattern =
                    ModuleDataTypeExpressionCalculator.CalcGetExpression(moduleDataGetSetStruct.GetPattern,
                        field.fieldSymbol, fieldName, dataFieldName);

                // 生成 set 模式（设置数据字段）  
                string setPattern = ModuleDataTypeExpressionCalculator.CalcSetExpression(
                    moduleDataGetSetStruct.SetPattern, field.fieldSymbol, fieldName, dataFieldName, className);

                // 提取XML文档注释
                string xmlDocumentation = ExtractXmlDocumentation(field.syntax);

                // 处理事件相关逻辑
                string eventPattern = "";
                string disableEventCheck = "";
                string eventName = className + "_" + propertyName;

                if (moduleDataGetSetStruct.GenerateEvent && !string.IsNullOrEmpty(moduleDataGetSetStruct.EventPattern))
                {
                    eventPattern = ModuleDataTypeExpressionCalculator.CalcEventExpression(
                        moduleDataGetSetStruct.EventPattern, field.fieldSymbol, propertyName,
                        "ModuleDataEvents." + eventName);

                    // 收集事件模式用于生成 ModuleDataEvents 类
                    allEventName.Add(new EventName(eventName, returnType, className));

                    if (moduleDataGetSetStruct.CanDisableEvent &&
                        !string.IsNullOrEmpty(moduleDataGetSetStruct.DisableEventFieldPattern))
                    {
                        string disableEventFieldName = ModuleDataTypeExpressionCalculator.CalcDisableEventFieldName(
                            moduleDataGetSetStruct.DisableEventFieldPattern, field.fieldSymbol, fieldName);
                        disableEventCheck = $"if ({disableEventFieldName}) return;";
                    }

                    string postValueExpr = $"this.{dataFieldName}.{fieldName}";
                    postDataFunc.AppendLine(
                        Regex.Replace(eventPattern, @"\b(?:oldValue|value)\b", _ => postValueExpr));
                }

                // 获取并处理模板
                string template = ModuleDataGetSetDefine.GetTemplate(moduleDataGetSetStruct.GenerateEvent,
                    moduleDataGetSetStruct.IsPrivateGet, moduleDataGetSetStruct.IsPrivateSet);

                if (string.IsNullOrEmpty(template))
                {
                    continue;
                }

                string propertyCode = template
                    .Replace("$fieldName$", fieldName)
                    .Replace("$dataFieldName$", dataFieldName)
                    .Replace("$propertyName$", propertyName)
                    .Replace("$returnType$", returnType)
                    .Replace("$getPattern$", getPattern)
                    .Replace("$setPattern$", setPattern)
                    .Replace("$eventPattern$", eventPattern)
                    .Replace("$disableEventCheck$", disableEventCheck)
                    .Replace("$fieldType$", field.fieldSymbol.Type.ToString())
                    .Replace("$xmlDocumentation$", xmlDocumentation);

                if (!moduleDataGetSetStruct.IsPrivateSet)
                {
                    propertyCode = propertyCode.Replace("private set", "set");
                }

                if (moduleDataGetSetStruct.GenerateEvent && moduleDataGetSetStruct.CanDisableEvent)
                {
                    string disableEventFieldName = ModuleDataTypeExpressionCalculator.CalcDisableEventFieldName(
                        moduleDataGetSetStruct.DisableEventFieldPattern, field.fieldSymbol, fieldName);
                    propertyCode += "\nprivate bool " + disableEventFieldName + " = false;\n";
                }

                generatedProperties.AppendLine(propertyCode);
            }

            // 生成ObservableList属性
            foreach (var field in observableFields)
            {
                string fieldName = field.variable.Identifier.Text;
                string propertyName = CapitalizeFirstLetter(fieldName);

                // 获取数据类的语义模型（修复报错）
                var dataClassSemanticModel = context.Compilation.GetSemanticModel(field.syntax.SyntaxTree);

                // 获取字段属性的参数
                var moduleDataGetSetStruct = ModuleDataGetSetDefine.GetPattern(dataClassSemanticModel, field.attribute);

                // 计算返回类型
                string returnType =
                    ModuleDataTypeExpressionCalculator.CalculateReturnType(moduleDataGetSetStruct.ReturnType,
                        field.fieldSymbol);

                // 生成 get 模式（访问数据字段）
                string getPattern =
                    ModuleDataTypeExpressionCalculator.CalcGetExpression(moduleDataGetSetStruct.GetPattern,
                        field.fieldSymbol, fieldName, dataFieldName);

                // 提取XML文档注释
                string xmlDocumentation = ExtractXmlDocumentation(field.syntax);

                // 处理事件相关逻辑
                string eventName = className + "_" + propertyName;

                generatedFields.AppendLine($"private UnRegister? _dataChangedUnRegister_{fieldName};");
                unbindDataFunc.AppendLine($"if (this._dataChangedUnRegister_{fieldName}.HasValue)");
                unbindDataFunc.AppendLine("{");
                unbindDataFunc.AppendLine($"    this._dataChangedUnRegister_{fieldName}.Value.Invoke();");
                unbindDataFunc.AppendLine($"    this._dataChangedUnRegister_{fieldName} = null;");
                unbindDataFunc.AppendLine("}");
                bindDataFunc.AppendLine($"if (this.{dataFieldName}.{fieldName} != null)");
                bindDataFunc.AppendLine("{");
                bindDataFunc.AppendLine($"    this._dataChangedUnRegister_{fieldName} = this.{dataFieldName}.{fieldName}.AddDataChangedListener(() =>");
                bindDataFunc.AppendLine("    {");
                bindDataFunc.AppendLine("        if (generation != this.bindGeneration) return;");
                bindDataFunc.AppendLine("        if (!object.ReferenceEquals(this.store, store)) return;");
                bindDataFunc.AppendLine("        this.MarkDirty();");
                bindDataFunc.AppendLine("    });");
                bindDataFunc.AppendLine("}");

                if (moduleDataGetSetStruct.GenerateEvent && !string.IsNullOrEmpty(moduleDataGetSetStruct.EventPattern))
                {
                    string eventPattern = ModuleDataTypeExpressionCalculator.CalcEventExpression(
                        moduleDataGetSetStruct.EventPattern, field.fieldSymbol, propertyName,
                        "ModuleDataEvents." + eventName);

                    string disableEvent = "";

                    if (moduleDataGetSetStruct.CanDisableEvent &&
                        !string.IsNullOrEmpty(moduleDataGetSetStruct.DisableEventFieldPattern))
                    {
                        string disableEventFieldName = ModuleDataTypeExpressionCalculator.CalcDisableEventFieldName(
                            moduleDataGetSetStruct.DisableEventFieldPattern, field.fieldSymbol, fieldName);
                        disableEvent = $"if ({disableEventFieldName}) return;";
                    }

                    // 收集事件模式用于生成 ModuleDataEvents 类
                    allEventName.Add(new EventName(eventName, returnType, className));

                    generatedFields.AppendLine($"private UnRegister? _collectionChangedUnRegister_{fieldName};");
                    unbindDataFunc.AppendLine($"if (this._collectionChangedUnRegister_{fieldName}.HasValue)");
                    unbindDataFunc.AppendLine("{");
                    unbindDataFunc.AppendLine($"    this._collectionChangedUnRegister_{fieldName}.Value.Invoke();");
                    unbindDataFunc.AppendLine($"    this._collectionChangedUnRegister_{fieldName} = null;");
                    unbindDataFunc.AppendLine("}");

                    bindDataFunc.AppendLine($"if (this.{dataFieldName}.{fieldName} != null)");
                    bindDataFunc.AppendLine("{");
                    bindDataFunc.AppendLine($"    this._collectionChangedUnRegister_{fieldName} = this.{dataFieldName}.{fieldName}.AddListener((type, _, _) =>");
                    bindDataFunc.AppendLine("    {");
                    bindDataFunc.AppendLine("        if (generation != this.bindGeneration) return;");
                    bindDataFunc.AppendLine("        if (!object.ReferenceEquals(this.store, store)) return;");
                    if (!string.IsNullOrEmpty(disableEvent))
                    {
                        bindDataFunc.AppendLine("        " + disableEvent);
                    }
                    bindDataFunc.AppendLine("        " + eventPattern.Replace("value", propertyName));
                    bindDataFunc.AppendLine("    });");
                    bindDataFunc.AppendLine("}");
                    postDataFunc.AppendLine($"((IObservable)this.{propertyName}).ForceTrigger();");
                }

                // 获取并处理模板，列表不生成set和event
                string template = ModuleDataGetSetDefine.GetListTemplate(moduleDataGetSetStruct.IsPrivateGet);

                string propertyCode = template
                    .Replace("$propertyName$", propertyName)
                    .Replace("$returnType$", returnType)
                    .Replace("$getPattern$", getPattern)
                    .Replace("$xmlDocumentation$", xmlDocumentation);

                if (!moduleDataGetSetStruct.IsPrivateSet)
                {
                    propertyCode = propertyCode.Replace("private set", "set");
                }

                if (moduleDataGetSetStruct.GenerateEvent && moduleDataGetSetStruct.CanDisableEvent)
                {
                    string disableEventFieldName = ModuleDataTypeExpressionCalculator.CalcDisableEventFieldName(
                        moduleDataGetSetStruct.DisableEventFieldPattern, field.fieldSymbol, fieldName);
                    propertyCode += "\nprivate bool " + disableEventFieldName + " = false;\n";
                }

                generatedProperties.AppendLine(propertyCode);
            }

            if (observableFields.Count > 0)
            {
                bindDataFunc.AppendLine("}");
            }
            postDataFunc.AppendLine("}");
            markDirtyFunc.AppendLine("}");
            bindDataFunc.AppendLine("}");
            unbindDataFunc.AppendLine("}");

            // 即使 Data 类无 [BaseModuleDataGetSetAttribute] 字段，也生成 BindData/UnbindData/MarkDirty/PostData 生命周期成员
            string code = $$"""
                            using System;
                            using System.Collections;
                            using System.Collections.Generic;
                            #if UNITY_EDITOR
                            using Sirenix.OdinInspector;
                            #endif
                            using ET;
                            namespace {{namespaceName}}
                            {
                                public partial class {{className}}
                                {
                            {{generatedFields}}
                            {{generatedProperties}}

                            {{postDataFunc}}

                            {{markDirtyFunc}}

                            partial void OnUnbindData();

                            {{bindDataFunc}}

                            {{unbindDataFunc}}
                                }
                            }
                            """;

            string fileName = $"{namespaceName}.{className}.GetSetDataClass.g.cs";
            context.AddSource(fileName, CodeFormater.FormatCSharpCode(code));
        }

        private static string? FindDataFieldName(INamedTypeSymbol classTypeSymbol, INamedTypeSymbol dataTypeSymbol)
        {
            foreach (IFieldSymbol field in classTypeSymbol.GetMembers().OfType<IFieldSymbol>())
            {
                if (SymbolEqualityComparer.Default.Equals(field.Type, dataTypeSymbol))
                {
                    return field.Name;
                }
            }

            return null;
        }

        /// <summary>
        /// 获取类全部 partial 声明中带有 BaseModuleDataGetSetAttribute 的字段
        /// </summary>
        private List<GetSetField> GetFieldsWithEventModuleDataAttribute(
            IEnumerable<ClassDeclarationSyntax> classDeclarations,
            Compilation compilation)
        {
            var fields = new List<GetSetField>();
            var seenFields = new HashSet<IFieldSymbol>(SymbolEqualityComparer.Default);

            foreach (var classDeclaration in classDeclarations)
            {
                var semanticModel = compilation.GetSemanticModel(classDeclaration.SyntaxTree);

                foreach (var member in classDeclaration.Members)
                {
                    if (member is not FieldDeclarationSyntax fieldDeclaration)
                    {
                        continue;
                    }

                    AttributeSyntax? eventModuleDataAttribute = null;
                    foreach (var attributeList in fieldDeclaration.AttributeLists)
                    {
                        foreach (var attribute in attributeList.Attributes)
                        {
                            if (GetSetGeneratorShared.IsAttributeOfType(attribute, semanticModel,
                                    "BaseModuleDataGetSetAttribute"))
                            {
                                eventModuleDataAttribute = attribute;
                                break;
                            }
                        }

                        if (eventModuleDataAttribute != null) break;
                    }

                    if (eventModuleDataAttribute == null)
                    {
                        continue;
                    }

                    foreach (var variable in fieldDeclaration.Declaration.Variables)
                    {
                        if (semanticModel.GetDeclaredSymbol(variable) is IFieldSymbol fieldSymbol &&
                            seenFields.Add(fieldSymbol))
                        {
                            fields.Add(new GetSetField(fieldDeclaration, variable, fieldSymbol, eventModuleDataAttribute));
                        }
                    }
                }
            }

            return fields;
        }
    }

    class ModuleDataGetSetSyntaxContextReceiver : ISyntaxContextReceiver
    {
        // 新增：收集带有 GetSetDataClassAttribute 的类
        public List<(ClassDeclarationSyntax classDeclaration, AttributeSyntax attribute)> ClassWithGetSetDataAttribute
        {
            get;
        } = new();

        internal static ISyntaxContextReceiver Create()
        {
            return new ModuleDataGetSetSyntaxContextReceiver();
        }

        ModuleDataGetSetSyntaxContextReceiver()
        {
        }

        public void OnVisitSyntaxNode(GeneratorSyntaxContext context)
        {
            // 收集带有 GetSetDataClassAttribute 的类
            if (context.Node is ClassDeclarationSyntax classDeclaration)
            {
                CollectClassesWithGetSetDataClassAttribute(classDeclaration, context.SemanticModel);
            }
        }

        private void CollectClassesWithGetSetDataClassAttribute(ClassDeclarationSyntax classDeclaration,
            SemanticModel semanticModel)
        {
            foreach (var attributeList in classDeclaration.AttributeLists)
            {
                foreach (var attribute in attributeList.Attributes)
                {
                    if (GetSetGeneratorShared.IsAttributeOfType(attribute, semanticModel, "GetSetDataClassAttribute"))
                    {
                        ClassWithGetSetDataAttribute.Add((classDeclaration, attribute));
                    }
                }
            }
        }
    }
}