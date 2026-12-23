using System;
using System.Collections.Generic;
using System.Reflection;
using ET;
using TMPro;
using UnityEngine.UI;

namespace YIUIFramework
{
    public static class BindTool
    {
        private static readonly Dictionary<Type, Type> supportWrapperTypes = new Dictionary<Type, Type>
        {
            {typeof(Text), typeof(TextWrapper)},
            {typeof(Toggle), typeof(ToggleWrapper)},
            {typeof(InputField), typeof(InputFieldWrapper)},
            {typeof(Slider), typeof(SliderWrapper)},
            {typeof(Button), typeof(ButtonWrapper)},
            {typeof(Image), typeof(ImageWrapper)},
            {typeof(Dropdown), typeof(DropdownWrapper)},
            {typeof(TextMeshProUGUI), typeof(TmpWrapper)},
            {typeof(TMP_InputField), typeof(TMPInputFieldWrapper)},
        };

        private static ConstructorInfo defaultWrapperCon;

        public static IWrapper GetDefaultWrapper<T>(T component)
        {
            Type wrapperType = null;
            foreach (var type in supportWrapperTypes)
            {
                if (type.Key.IsInstanceOfType(component))
                {
                    wrapperType = type.Value;
                }
            }

            if (wrapperType == null)
                wrapperType = typeof(DefaultWrapper);
            IWrapper wrapper = ObjectPool.Instance.Fetch(wrapperType) as IWrapper;
            wrapper.Init(component);
            return wrapper;
        }
    }
}