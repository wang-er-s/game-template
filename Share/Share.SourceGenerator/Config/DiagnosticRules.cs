using Microsoft.CodeAnalysis;

namespace ET.Generator;

public static class GetSetGeneratorRule
{
    private const string Title = "GetSetGenerator生成器错误";

    private const string MessageFormat = "GetSet类必须声明为partial";

    private const string Description = "GetSet类必须声明为partial.";

    public static readonly DiagnosticDescriptor Rule =
        new DiagnosticDescriptor(DiagnosticIds.GetSetGeneratorRuleId,
            Title,
            MessageFormat,
            DiagnosticCategories.Generator,
            DiagnosticSeverity.Error,
            true,
            Description);
}

public static class GetSetDataTypeNotFoundRule
{
    private const string Title = "GetSetDataClass 未找到对应 ModuleData 类型";

    private const string MessageFormat = "类 {0} 标记了 [GetSetDataClass]，但未能解析对应的 *ModuleData 源码类型。Why: 生成器仅从 [GetSetDataClass(typeof(XModuleData))] 显式类型参数解析同编译单元内的源码类。Fix: 在当前编译单元内定义对应的 *ModuleData 类并在特性中显式传入 [GetSetDataClass(typeof(XModuleData))]";

    private const string Description = "带有 [GetSetDataClass] 的模块类必须对应同编译单元内可解析的 ModuleData 类型.";

    public static readonly DiagnosticDescriptor Rule =
        new DiagnosticDescriptor(DiagnosticIds.GetSetDataTypeNotFoundRuleId,
            Title,
            MessageFormat,
            DiagnosticCategories.Generator,
            DiagnosticSeverity.Error,
            true,
            Description);
}

public static class GetSetDataFieldNotFoundRule
{
    private const string Title = "GetSetDataClass 缺少数据字段";

    private const string MessageFormat = "类 {0} 标记了 [GetSetDataClass]，但未声明类型为 {1} 的数据字段。请添加字段: private {1} {2};";

    private const string Description = "带有 [GetSetDataClass] 的模块类必须显式声明对应 ModuleData 类型的字段，避免生成代码引用不存在字段.";

    public static readonly DiagnosticDescriptor Rule =
        new DiagnosticDescriptor(DiagnosticIds.GetSetDataFieldNotFoundRuleId,
            Title,
            MessageFormat,
            DiagnosticCategories.Generator,
            DiagnosticSeverity.Error,
            true,
            Description);
}

public static class GetSetDataGameModuleMissingRule
{
    private const string Title = "GetSetDataClass 缺少有效 [GameModule] 标注";

    private const string MessageFormat = "类 {0} 标记了 [GetSetDataClass]，但缺少有效的 [GameModule(inModuleID, inModuleSort)] 标注。Why: 缺失模块 ID 会静默回退为 0 并污染 Player 模块存档。Fix: 在类上添加 [GameModule((int)GameModuleEnum.X, (int)GameModuleSortEnum.UnLock1)]";

    private const string Description = "带有 [GetSetDataClass] 的模块类必须同时标注有效的 [GameModule(inModuleID, inModuleSort)]，避免 ModuleId 回退为 0 与 Player 模块冲突.";

    public static readonly DiagnosticDescriptor Rule =
        new DiagnosticDescriptor(DiagnosticIds.GetSetDataGameModuleMissingRuleId,
            Title,
            MessageFormat,
            DiagnosticCategories.Generator,
            DiagnosticSeverity.Error,
            true,
            Description);
}
