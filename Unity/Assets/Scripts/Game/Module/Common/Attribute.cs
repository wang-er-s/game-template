using System;

namespace ET
{
    [AttributeUsage(AttributeTargets.Class)]
    public class GetSetDataClassAttribute : BaseAttribute
    {
        public Type DataType;

        public GetSetDataClassAttribute(Type dataType)
        {
            DataType = dataType;
        }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public class BaseModuleDataGetSetAttribute : BaseAttribute
    {
        public string GetPattern;
        public string SetPattern;
        public string ReturnType;
        public bool GenerateEvent;
        public string EventPattern;
        public bool CanDisableEvent;
        public string DisableEventFieldPattern;
        public bool IsPrivateSet;
        public bool IsPrivateGet;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="getPattern">*代表原字段</param>
        /// <param name="setPattern">*代表原字段  [parent]代表父类 [self_name]表示字段名</param>
        /// <param name="isPrivateSet"></param>
        /// <param name="isPrivateGet"></param>
        /// <param name="returnType">*代表原字段、T1代表第一个泛型、F(child)代表child的字段的类型、P(child)代表child的属性的类型</param>
        /// <param name="generateEvent"></param>
        /// <param name="eventPattern"></param>
        /// <param name="canDisableEvent"></param>
        /// <param name="disableEventFieldPattern"></param>
        public BaseModuleDataGetSetAttribute(string getPattern, string setPattern, bool isPrivateSet, bool isPrivateGet, string returnType,
        bool generateEvent,
        string eventPattern, bool canDisableEvent, string disableEventFieldPattern)
        {
            GetPattern = getPattern;
            SetPattern = setPattern;
            IsPrivateSet = isPrivateSet;
            IsPrivateGet = isPrivateGet;
            ReturnType = returnType;
            GenerateEvent = generateEvent;
            EventPattern = eventPattern;
            CanDisableEvent = canDisableEvent;
            DisableEventFieldPattern = disableEventFieldPattern;
        }
    }

    public class EventModuleDataAttribute : BaseModuleDataGetSetAttribute
    {
        public EventModuleDataAttribute(string getPattern = "return *;",
        string setPattern = "* = value;",
        bool isPrivateSet = true,
        bool isPrivateGet = false,
        string returnType = "*", bool generateEvent = true,
        string eventPattern =
                "ModuleDataWatcherComponent.Instance.Run(Root.Instance.ActivateScene(), new ModuleDataChange<T>( #event_name, oldValue, value ));",
        bool canDisableEvent = true, string disableEventFieldPattern = "unEvent*") : base(getPattern, setPattern, isPrivateSet, isPrivateGet,
            returnType,
            generateEvent, eventPattern, canDisableEvent, disableEventFieldPattern)
        {
        }
    }

    public class NoEventModuleData : BaseModuleDataGetSetAttribute
    {
        public NoEventModuleData(string getPattern = "return *;",
        string setPattern = "* = value;",
        bool isPrivateSet = true,
        bool isPrivateGet = false,
        string returnType = "*", bool generateEvent = false,
        string eventPattern = "", bool canDisableEvent = true, string disableEventFieldPattern = "unEvent*") : base(getPattern, setPattern,
            isPrivateSet, isPrivateGet, returnType,
            generateEvent, eventPattern, canDisableEvent, disableEventFieldPattern)
        {
        }
    }

    public class ListModuleData : BaseModuleDataGetSetAttribute
    {
        public ListModuleData(string getPattern = "return *;", string setPattern = "* = value;", bool isPrivateSet = true, bool isPrivateGet = true,
        string returnType = "ObservableList<(T0)>", bool generateEvent = true,
        string eventPattern = "ModuleDataWatcherComponent.Instance.PostCollectionChanged(value, type, #event_name);",
        bool canDisableEvent = true, string disableEventFieldPattern = "unEvent*") : base(getPattern, setPattern,
            isPrivateSet, isPrivateGet, returnType,
            generateEvent, eventPattern, canDisableEvent, disableEventFieldPattern)
        {
        }
    }

    public class DictionaryModuleData : BaseModuleDataGetSetAttribute
    {
        public DictionaryModuleData(string getPattern = "return *;", string setPattern = "* = value;", bool isPrivateSet = true,
        bool isPrivateGet = true,
        string returnType = "ObservableDictionary<(T0),(T1)>", bool generateEvent = true,
        string eventPattern = "ModuleDataWatcherComponent.Instance.PostCollectionChanged(value, type, #event_name);",
        bool canDisableEvent = true, string disableEventFieldPattern = "unEvent*") : base(getPattern, setPattern,
            isPrivateSet, isPrivateGet, returnType,
            generateEvent, eventPattern, canDisableEvent, disableEventFieldPattern)
        {
        }
    }
}