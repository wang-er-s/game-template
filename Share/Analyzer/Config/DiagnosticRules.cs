using Microsoft.CodeAnalysis;

namespace ET.Analyzer
{
    public static class ETTaskInSyncMethodAnalyzerRule
    {
        private const string Title = "ETTask方法调用在非异步方法体内使用错误";

        private const string MessageFormat = "方法: {0} 在非异步方法体内使用时需要添加.NoContext()后缀";

        private const string Description = "ETTask方法调用在非异步方法体内使用错误.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.ETTaskInSyncMethodAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Hotfix,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class ETTaskInAsyncMethodAnalyzerRule
    {
        private const string Title = "ETTask方法调用在异步方法体内使用错误";

        private const string MessageFormat = "方法: {0} 在异步方法体内使用时需要添加await前缀 或 .NoContext()后缀";

        private const string Description = "ETTask方法调用在异步方法体内使用错误.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.ETTaskInAsyncMethodAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Hotfix,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class UniqueIdRangeAnaluzerRule
    {
        private const string Title = "唯一Id字段数值区间约束";

        private const string MessageFormat = "类: {0} Id字段: {1}的值： {2} 不在约束的区间内, 请修改";

        private const string Description = "唯一Id字段数值区间约束.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.UniqueIdRangeAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Model,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class UniqueIdDuplicateAnalyzerRule
    {
        private const string Title = "唯一Id字段禁止重复";

        private const string MessageFormat = "类: {0} Id字段: {1}的值： {2} 与其他Id字段值重复, 请修改";

        private const string Description = "唯一Id字段禁止重复.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.UniqueIdDuplicateAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Model,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class AddChildTypeAnalyzerRule
    {
        private const string Title = "AddChild方法类型约束错误";

        private const string MessageFormat = "Type: {0} 不允许作为实体: {1} 的AddChild函数参数类型! 若要允许该类型作为参数,请使用ChildOfAttribute对child实体类标记父级类型";

        private const string Description = "AddChild方法类型约束错误.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.AddChildTypeAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Hotfix,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class DisableAccessEntityChildAnalyzerRule
    {
        private const string Title = "禁止在Entity类中直接调用Child和Component";

        private const string MessageFormat = "禁止在Entity类中直接调用Child和Component";

        private const string Description = "禁止在Entity类中直接调用Child和Component.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.DisableUseChildComponentInEntityAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Hotfix,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntityComponentAnalyzerRule
    {
        private const string Title = "实体类添加或获取组件类型错误";

        private const string MessageFormat = "组件类型: {0} 不允许作为实体: {1} 的组件类型! 若要允许该类型作为参数,请使用ComponentOfAttribute对组件类标记父级实体类型";

        private const string Description = "实体类添加或获取组件类型错误.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.EntityComponentAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Hotfix,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class StaticFieldDeclarationAnalyzerRule
    {
        private const string Title = "Static字段或自动属性声明需要标记[StaticField]";

        private const string MessageFormat = "静态成员 {0} 缺少 [StaticField] 标注。Why: 静态字段及带后备字段的静态自动属性在热更重载或 Domain Reload 时可能残留状态。Fix: 静态只读配置表请使用 static readonly ImmutableArray<T>（元素类型 T 须深度不可变，勿用每次访问分配堆内存的 => new[]），否则标注 [StaticField]（推荐优先改用 [StaticField] private static 字段，或直接在静态自动属性上标注 [StaticField]）。";

        private const string Description = "静态字段及带后备字段的静态自动属性需要标记 [StaticField] 标签（深度不可变的 static readonly ImmutableArray/ImmutableList/ImmutableHashSet/ImmutableDictionary/ImmutableSortedSet/ImmutableSortedDictionary 除外）.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.StaticFieldDeclarationAnalyzerRule,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntityClassDeclarationAnalyzerRule
    {
        private const string Title = "实体类限制多层继承";

        private const string MessageFormat = "类: {0} 不能继承{1}的子类 请直接继承{1}";

        private const string Description = "实体类限制多层继承.";

        public static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticIds.EntityClassDeclarationAnalyzerRuleId,
            Title,
            MessageFormat,
            DiagnosticCategories.All,
            DiagnosticSeverity.Error, true, Description);
    }

    public static class EntityDelegateDeclarationAnalyzerRule
    {
        private const string Title = "实体类禁止声明委托字段或属性";

        private const string MessageFormat = "实体类: {0} 不能在类内部声明委托字段或属性: {1}";

        private const string Description = "实体类禁止声明委托字段或属性.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.DelegateAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Model,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntityFieldDeclarationInEntityAnalyzerRule
    {
        private const string Title = "实体类禁止声明实体字段";

        private const string MessageFormat = "实体类: {0} 不能在类内部声明实体或含有实体类参数的泛型类字段: {1} 请使用EntityRef代替";

        private const string Description = "实体类禁止声明实体字段,防止Despose之后还继续使用.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.EntityFieldDeclarationInEntityAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Model,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class AsyncMethodReturnTypeAnalyzerRule
    {
        private const string Title = "禁止声明返回值为void的异步方法";

        private const string MessageFormat = "禁止声明返回值为void的异步方法";

        private const string Description = "禁止声明返回值为void的异步方法.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.AsyncMethodReturnTypeAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Model,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntityAccessAcrossAwaitAnalyzerRule
    {
        private const string Title = "禁止在异步方法中跨 await 直接访问裸 Entity（this/self/局部变量/参数）";

        private const string MessageFormat = "跨 await 后禁止直接访问 '{0}'。Why: Entity 在 await 挂起期间可能已被 Dispose 或对象池回收复用，继续使用裸 this/self 或裸 Entity 局部变量/参数会读写脏状态或引发异常。Fix: 在 await 前保存 EntityRef<T> entityRef = {1};，恢复后解包判空（如 T current = entityRef; if (current == null || current.IsDisposed) return;，或扩展方法 self = selfRef;）后再访问";

        private const string Description = "异步方法跨 await 后禁止直接访问裸 Entity（含实例 this、扩展方法 self、裸 Entity/LSEntity 局部变量与参数），必须通过 EntityRef<T> 解包判空或重新获取.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.EntityAccessAcrossAwaitAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class LSEntityFloatMemberAnalyzer
    {
        private const string Title = "LSEntity类禁止声明浮点数字段或属性";

        private const string MessageFormat = "LSEntity类: {0} 禁止声明浮点数字段或属性: {1}";

        private const string Description = "LSEntity类禁止声明浮点数字段或属性.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.LSEntityFloatMemberAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Model,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntitySystemAnalyzerRule
    {
        private const string Title = "Entity类存在未生成的生命周期函数";

        private const string MessageFormat = "Entity类: {0} 存在未生成的生命周期函数";

        private const string Description = "Entity类存在未生成的生命周期函数.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.EntitySystemAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Model,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntitySystemMethodNeedSystemOfAttrAnalyzerRule
    {
        private const string Title = "EntitySystem标签只能添加在含有EntitySystemOf标签的静态类中";

        private const string MessageFormat = "方法:{0}的{1}标签只能添加在含有{2}标签的静态类中";

        private const string Description = "EntitySystem标签只能添加在含有EntitySystemOf标签的静态类中.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.EntitySystemMethodNeedSystemOfAttrAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Model,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class FiberLogAnalyzerRule
    {
        private const string Title = "实体类内部或含有实体类参数的函数内部必须使用Fiber输出日志";

        private const string MessageFormat = "实体类内部或含有实体类参数的函数内部必须使用Fiber输出日志";

        private const string Description = "实体类内部或含有实体类参数的函数内部必须使用Fiber输出日志.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.FiberLogAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntityHashCodeAnalyzerRule
    {
        private const string Title = "实体类HashCode禁止重复";

        private const string MessageFormat = "{0} 与 {1} 类名HashCode相同:{2}, 请修改类名保证实体类HashCode唯一";

        private const string Description = "实体类HashCode禁止重复.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.EntityHashCodeAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntityComponentChildAnalyzerRule
    {
        private const string Title = "实体类禁止同时标记为Component和Child";

        private const string MessageFormat = "实体类:{0} 禁止同时标记为Component和Child";

        private const string Description = "实体类禁止同时标记为Component和Child.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.EntityComponentChildAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntityCannotDeclareGenericTypeRule
    {
        private const string Title = "实体类禁止声明为泛型实体类";

        private const string MessageFormat = "实体类:{0} 禁止声明为泛型实体类";

        private const string Description = "实体类禁止声明为泛型实体类.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.EntityCannotDeclareGenericTypeRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class DisableNewAnalyzerRule
    {
        private const string Title = "含有DisableNew标记的类禁止使用new构造对象";

        private const string MessageFormat = "禁止使用new构造{0}类型的对象";

        private const string Description = "含有DisableNew标记的类禁止使用new构造对象.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.DisableNewAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class EntityClassDeclarationAnalyzerrRule
    {
        private const string Title = "Unity.Game/Model程序集禁止声明非实体类";

        private const string MessageFormat = "Unity.Game/Model程序集禁止声明非Object类:{0}, 除非加上[EnableClass]";

        private const string Description = "Unity.Game/Model程序集禁止声明非实体类, 除非加上[EnableClass] Attribute.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.DisableNormalClassDeclaratonInModelAssemblyAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    false,
                    Description);
    }

    public static class ReadOnlyFieldAnalyzerRule
    {
        private const string Title = "禁止修改只读类的字段";

        private const string MessageFormat = "禁止修改只读类{0}的字段，这种类一般为配置类，除非你完全知道自己在做什么，才可以加上[CanWriteClass(typeof({1}))]";

        private const string Description = "禁止修改只读类的字段，这种类一般为配置类，除非你完全知道自己在做什么！才可以加上[CanWriteClass(typeof({1}))].";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.DisableAccessReadOnlyFieldRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class UIPanelSaveWriteAnalyzerRule
    {
        private const string Title = "UI 与业务层禁止直接写入存档数据或调用未授权持久化接口";

        private const string MessageFormat =
            "业务层禁止直接写存档（{0}）。Why: YIUIComponent/Gameplay/Scene 直接修改存档对象或操作持久化存储会绕过业务模块校验、事件派发与统一标脏落盘。Fix: 改为调用对应业务模块的公开业务方法（如 module.ClaimReward() / module.TryPurchase()）；关键节点刷盘仅允许在 Gameplay/Scene 中调用 PlayerSaveComponent.TryFlushNow()，UI 层仅做只读展示。";

        private const string Description =
            "Game/ 下除 Module/、Persistence/、Bootstrap/、Framework/、Configs/ 外的脚本（含 YIUIComponent/、Gameplay/、Scene/）禁止直接修改 [SaveDocument]/[SaveObject]/*ModuleData/生成持久化属性或持久化集合，并禁止调用 PlayerDataStore/IPlayerDataStore/PlayerSaveComponent 写接口（Gameplay/Scene 放行 PlayerSaveComponent.TryFlushNow()）.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.UIPanelSaveWriteAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.Hotfix,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class FrameworkBusinessDependencyAnalyzerRule
    {
        private const string Title = "Game/Framework 禁止反向依赖业务层";

        private const string MessageFormat =
            "Game/Framework/ 禁止反向依赖 {0} 中的符号 '{1}'。Why: 基础设施层反向依赖业务层会形成循环耦合，破坏分层复用与独立演进。Fix: 通过事件、接口抽象或依赖倒置解耦，由业务层正向调用 Framework/。";

        private const string Description =
            "Game/Framework/ 下的基础设施脚本仅允许引用 Game/Framework/、Game/Persistence/、Game/Configs/ 与引擎/基础第三方白名单程序集，禁止反向依赖其他 Game/ 目录或自定义业务程序集.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.FrameworkBusinessDependencyAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class ModuleAudioUiBoundaryAnalyzerRule
    {
        private const string Title = "Game/Module 禁止引用音频或 UI 类型与命名空间";

        private const string MessageFormat =
            "Game/Module/ 禁止引用音频或 UI（{0}）。Why: 业务模块层必须保持纯数据与业务规则，直接依赖音频或 UI 会破坏数据层与表现层解耦。Fix: 改为通过事件/回调由 Gameplay 或 YIUIComponent 触发音频与界面更新；确需临时豁免请加 // correct-allow: module-no-audio-or-ui | reason: <why> | expires: YYYY-MM-DD | approved: <human>。";

        private const string Description =
            "Game/Module/ 下的模块脚本禁止引入或引用 UnityEngine.UI/TMPro/YIUIFramework、音频/UI 核心类型，以及 Game/Framework/Sound|UI|YIUI、Game/YIUIComponent、Game/YIUIGen 中声明的符号.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.ModuleAudioUiBoundaryAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }

    public static class ResourceLoaderBoundaryAnalyzerRule
    {
        private const string Title = "禁止从 Root 获取 ResourcesLoaderComponent 或在 UI 中直接加载贴图";

        private const string MessageFormat =
            "{0}。Why: {1} Fix: {2} 确需临时豁免请加 // correct-allow: resource-loader-boundary | reason: <why> | expires: YYYY-MM-DD | approved: <human>。";

        private const string Description =
            "Game/Gameplay/ 与 Game/YIUIComponent/ 禁止从 Root 场景获取 ResourcesLoaderComponent，且 Game/YIUIComponent/ 禁止直接调用 ResourcesLoaderComponent 加载 Sprite/Texture 资源.";

        public static readonly DiagnosticDescriptor Rule =
                new DiagnosticDescriptor(DiagnosticIds.ResourceLoaderBoundaryAnalyzerRuleId,
                    Title,
                    MessageFormat,
                    DiagnosticCategories.All,
                    DiagnosticSeverity.Error,
                    true,
                    Description);
    }


}
