#if UNITY_EDITOR

namespace YIUIFramework.Editor
{
    public class UICreateBaseData
    {
        public bool AutoRefresh;
        public bool ShowTips;
        public string Namespace;     //命名空间
        public string PkgName;       //包名/模块名
        public string ResName;       //资源名 类名+Base
        public string ClassName
        {
            get
            {
                if (ResName.StartsWith("UI") || ResName.StartsWith("Item") || ResName.StartsWith("View"))
                {
                    return ResName;
                }
                return "UI" + ResName;
            }
        }       //类名
        public string Variables;     //变量
        public string UIBase;        //基础组件的获取
        public string UIBind;        //绑定方法里面的东西
        public string PanelViewEnum; //枚举生成
        public EUICodeType CodeType;      //UI类型
        public EPanelLayer PanelLayer;    //当是panel时所在层级
    }
}
#endif