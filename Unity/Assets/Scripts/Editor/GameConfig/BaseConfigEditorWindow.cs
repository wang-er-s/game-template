using System;
using System.Collections.Generic;
using System.Linq;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace ET
{
    /// <summary>
    /// 配置编辑器窗口的抽象基类
    /// 提供通用的工具栏、菜单树构建和数据管理功能
    /// </summary>
    /// <typeparam name="TCategoryKey">分类键类型（如string标签名或枚举类型）</typeparam>
    /// <typeparam name="TCategoryShow">分类显示类型</typeparam>
    public abstract class BaseConfigEditorWindow<TCategoryKey, TCategoryShow> : OdinMenuEditorWindow
            where TCategoryShow : class, ICategoryShow
    {
        private void Update()
        {
            if (this.GetCategoryDict() == null)
            {
                this.InitializeData();
                ForceMenuTreeRebuild();
            }
        }

        protected override OdinMenuTree BuildMenuTree()
        {
            OdinMenuTree tree = new OdinMenuTree(supportsMultiSelect: false);

            // 添加新增分类功能（如果启用）
            if (EnableNewCategoryCreation)
            {
                var newCategoryCreator = CreateNewCategoryCreator();
                if (newCategoryCreator != null)
                {
                    tree.Add("➕ 新增标签", newCategoryCreator);
                }
            }

            // 获取所有分类并排序
            var categoryDict = GetCategoryDict();
            var sortedCategories = GetSortedCategories(categoryDict);

            // 按排序后的顺序添加分类
            foreach (var category in sortedCategories)
            {
                var menuName = GetCategoryMenuName(category.Key);
                tree.Add(menuName, category.Value);
            }

            return tree;
        }

        /// <summary>
        /// 初始化数据
        /// </summary>
        protected abstract void InitializeData();

        /// <summary>
        /// 获取分类字典
        /// </summary>
        public abstract Dictionary<TCategoryKey, TCategoryShow> GetCategoryDict();

        /// <summary>
        /// 初始化新创建的分类显示对象
        /// </summary>
        /// <param name="categoryShow">新创建的分类显示对象</param>
        public virtual void InitializeNewCategoryShow(TCategoryShow categoryShow)
        {
            // 子类可以重写此方法来初始化新创建的分类显示对象
        }

        /// <summary>
        /// 获取排序后的分类列表
        /// </summary>
        protected virtual List<KeyValuePair<TCategoryKey, TCategoryShow>> GetSortedCategories(Dictionary<TCategoryKey, TCategoryShow> categoryDict)
        {
            var sortedCategories = categoryDict.ToList();
            sortedCategories.Sort((x, y) => string.Compare(x.Key?.ToString(), y.Key?.ToString(), StringComparison.Ordinal));
            return sortedCategories;
        }

        /// <summary>
        /// 获取分类在菜单中的显示名称
        /// </summary>
        protected virtual string GetCategoryMenuName(TCategoryKey categoryKey)
        {
            return categoryKey?.ToString() ?? "未知分类";
        }

        /// <summary>
        /// 是否启用新增分类功能
        /// </summary>
        protected virtual bool EnableNewCategoryCreation => false;

        /// <summary>
        /// 创建新增分类的创建器
        /// </summary>
        protected object CreateNewCategoryCreator()
        {
            return new NewTagCreator<TCategoryKey, TCategoryShow> { Window = this };
        }

        /// <summary>
        /// 显示通知消息
        /// </summary>
        public void ShowSuccessNotification(string message)
        {
            this.ShowNotification(new GUIContent(message));
        }
    }

    /// <summary>
    /// 分类显示接口
    /// </summary>
    public interface ICategoryShow
    {
    }

    /// <summary>
    /// 通用的新标签创建器
    /// </summary>
    /// <typeparam name="TCategoryKey">分类键类型</typeparam>
    /// <typeparam name="TCategoryShow">分类显示类型</typeparam>
    public class NewTagCreator<TCategoryKey, TCategoryShow> where TCategoryShow : class, ICategoryShow
    {
        [HideInInspector]
        public BaseConfigEditorWindow<TCategoryKey, TCategoryShow> Window;

        [PropertyOrder(-1)]
        [LabelText("🏷️ 新标签名称")]
        [ShowInInspector]
        [PropertySpace(SpaceBefore = 10)]
        [Title("新增标签")]
        public string NewTagName = "";

        [PropertyOrder(0)]
        [Button(ButtonSizes.Large, Name = "🆕 创建新标签")]
        [EnableIf("@!string.IsNullOrEmpty(NewTagName)")]
        [PropertySpace(SpaceBefore = 5, SpaceAfter = 10)]
        [ButtonGroup("Actions")]
        public void CreateNewCategory()
        {
            if (string.IsNullOrEmpty(NewTagName))
            {
                EditorUtility.DisplayDialog("错误", "请输入标签名称", "确定");
                return;
            }

            var categoryDict = Window.GetCategoryDict();
            if (categoryDict.ContainsKey((TCategoryKey)(object)NewTagName))
            {
                EditorUtility.DisplayDialog("错误", $"标签 '{NewTagName}' 已存在", "确定");
                return;
            }

            var constructor = typeof(TCategoryShow).GetConstructor(new[] { typeof(string) });

            // 2. 如果找不到，抛出一个清晰的异常
            if (constructor == null)
            {
                throw new InvalidOperationException($"类型 {typeof(TCategoryShow).Name} 必须包含一个接受单个 string 参数的公有无参构造函数。");
            }

            // 创建新的标签显示对象
            var newTagShow = constructor.Invoke(new object[] { NewTagName }) as TCategoryShow;

            // 让子类初始化新创建的分类显示对象
            Window.InitializeNewCategoryShow(newTagShow);

            categoryDict.Add((TCategoryKey)(object)NewTagName, newTagShow);

            // 刷新菜单树
            Window.ForceMenuTreeRebuild();
        }
    }
}
