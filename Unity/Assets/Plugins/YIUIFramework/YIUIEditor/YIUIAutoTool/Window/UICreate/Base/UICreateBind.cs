#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace YIUIFramework.Editor
{
    /// <summary>
    /// 绑定与解绑
    /// </summary>
    public static class UICreateBind
    {
        public static string GetBind(UIBindCDETable cdeTable)
        {
            var sb = SbPool.Get();
            cdeTable.GetComponentTable(sb);
            cdeTable.GetCDETable(sb);
            return SbPool.PutAndToStr(sb);
        }

        private static void GetComponentTable(this UIBindCDETable self, StringBuilder sb)
        {
            var tab = self.ComponentTable;
            if (tab == null) return;

            foreach (var value in tab.AllBindDic)
            {
                var name = value.Key;
                if (string.IsNullOrEmpty(name)) continue;
                var bindCom = value.Value;
                if (bindCom == null) continue;
                if (bindCom is GameObject)
                {
                    sb.AppendFormat("            this.{1} = this.UIBase.ComponentTable.FindComponent(\"{1}\") as {0};\r\n", bindCom.GetType(),
                        name);
                }
                else
                {
                    sb.AppendFormat("            this.{1} = this.UIBase.ComponentTable.FindComponent<{0}>(\"{1}\");\r\n", bindCom.GetType(),
                        name);
                }
            }
        }

        private static void GetCDETable(this UIBindCDETable self, StringBuilder sb)
        {
            var tab = self.AllChildCdeTable;
            if (tab == null) return;
            var existName = new HashSet<string>();
            foreach (var value in tab)
            {
                var name = value.name;
                if (string.IsNullOrEmpty(name)) continue;
                var pkgName = value.PkgName;
                var resName = value.ResName;
                if (string.IsNullOrEmpty(resName)) continue;
                var newName = UICreateVariables.GetCDEUIName(name);
                if (existName.Contains(newName))
                {
                    Debug.LogError($"{self.name} 内部公共组件存在同名 请修改 当前会被忽略");
                    continue;
                }

                existName.Add(newName);
                sb.AppendFormat("            this.{0} = this.UIBase.CDETable.FindUIOwner<{1}>(\"{2}\");\r\n",
                    newName,
                    $"{UIStaticHelper.UINamespace}.{resName}Component",
                    name);
            }
        }
        
        public static string GetBase(UIBindCDETable cdeTable)
        {
            var sb = SbPool.Get();
            cdeTable.GetBaseInit(sb);
            return SbPool.PutAndToStr(sb);
        }

        private static void GetBaseInit(this UIBindCDETable self, StringBuilder sb)
        {
            switch (self.UICodeType)
            {
                case EUICodeType.Common:
                    sb.AppendFormat("            this.u_UIBase = this.GetParent<YIUIComponent>();\r\n");
                    sb.AppendFormat("            this.AddComponent<YIUIResCacheComponent>(true);\r\n");
                    sb.AppendFormat("            this.u_UIBind = this.UIBase.GetComponent<YIUIBindComponent>();\r\n");
                    return;
                case EUICodeType.Panel:
                    sb.AppendFormat("            this.AddComponent<YIUIResCacheComponent>(true);\r\n");
                    sb.AppendFormat("            this.u_UIBase = this.GetParent<YIUIComponent>();\r\n");
                    sb.AppendFormat("            this.u_UIWindow = this.UIBase.GetComponent<YIUIWindowComponent>();\r\n");
                    sb.AppendFormat("            this.u_UIPanel = this.UIBase.GetComponent<YIUIPanelComponent>();\r\n");
                    sb.AppendFormat("            this.u_UIBind = this.UIBase.GetComponent<YIUIBindComponent>();\r\n");
                    sb.AppendFormat("            this.UIWindow.WindowOption = EWindowOption.{0};\r\n",
                        self.WindowOption.ToString().Replace(", ", "|EWindowOption."));
                    sb.AppendFormat("            this.UIPanel.Layer = EPanelLayer.{0};\r\n",
                        self.PanelLayer);
                    sb.AppendFormat("            this.UIPanel.PanelOption = EPanelOption.{0};\r\n",
                        self.PanelOption.ToString().Replace(", ", "|EPanelOption."));
                    sb.AppendFormat("            this.UIPanel.StackOption = EPanelStackOption.{0};\r\n",
                        self.PanelStackOption);
                    sb.AppendFormat("            this.UIPanel.Priority = {0};\r\n", self.Priority);
                    if (self.PanelOption.HasFlag(EPanelOption.TimeCache))
                        sb.AppendFormat("            this.UIPanel.CachePanelTime = {0};\r\n",
                            self.CachePanelTime);
                    break;
                case EUICodeType.View:
                    sb.AppendFormat("            this.AddComponent<YIUIResCacheComponent>(true);\r\n");
                    sb.AppendFormat("            this.u_UIBase = this.GetParent<YIUIComponent>();\r\n");
                    sb.AppendFormat("            this.u_UIWindow = this.UIBase.GetComponent<YIUIWindowComponent>();\r\n");
                    sb.AppendFormat("            this.u_UIView = this.UIBase.GetComponent<YIUIViewComponent>();\r\n");
                    sb.AppendFormat("            this.u_UIBind = this.UIBase.GetComponent<YIUIBindComponent>();\r\n");
                    sb.AppendFormat("            this.UIWindow.WindowOption = EWindowOption.{0};\r\n",
                        self.WindowOption.ToString().Replace(", ", "|EWindowOption."));
                    sb.AppendFormat("            this.UIView.ViewWindowType = EViewWindowType.{0};\r\n",
                        self.ViewWindowType);
                    sb.AppendFormat("            this.UIView.StackOption = EViewStackOption.{0};\r\n",
                        self.ViewStackOption);
                    break;
                default:
                    Debug.LogError($"新增类型未实现 {self.UICodeType}");
                    break;
            }
        }
    }
}
#endif