using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ET.Generator
{
    public class ModuleDataGetSetDefine
    {
        private static Dictionary<string, string> defaultTemplate = new();

        static ModuleDataGetSetDefine()
        {
            // 带事件的GetSet模板
            defaultTemplate.Add("GetSetWithEvent",
                $$"""
                          $xmlDocumentation$
                  #if UNITY_EDITOR
                          [ShowInInspector]
                  #endif
                          public $returnType$ $propertyName$
                          {
                              private get
                              {
                                  $getPattern$
                              }
                              private set
                              {
                                  var oldValue = $dataFieldName$.$fieldName$;
                                  $setPattern$
                                  if (!EqualityComparer<$fieldType$>.Default.Equals(oldValue, $dataFieldName$.$fieldName$))
                                  {
                                      this.MarkDirty();
                                      $disableEventCheck$
                                      $eventPattern$
                                  }
                              }
                          }
                  """);

            // 不带事件的GetSet模板
            defaultTemplate.Add("GetSetWithoutEvent",
                $$"""
                          $xmlDocumentation$
                  #if UNITY_EDITOR
                          [ShowInInspector]
                  #endif
                          public $returnType$ $propertyName$
                          {
                              private get
                              {
                                  $getPattern$
                              }
                              private set
                              {
                                  var oldValue = $dataFieldName$.$fieldName$;
                                  $setPattern$
                                  if (!EqualityComparer<$fieldType$>.Default.Equals(oldValue, $dataFieldName$.$fieldName$))
                                  {
                                      this.MarkDirty();
                                  }
                              }
                          }
                  """);

            defaultTemplate.Add("List",
                $$"""
                          $xmlDocumentation$
                  #if UNITY_EDITOR
                          [ShowInInspector]
                  #endif
                          public $returnType$ $propertyName$
                          {
                              get
                              {
                                  $getPattern$
                              }
                          }
                  """);
        }

        public static ModuleDataGetSetStruct GetPattern(SemanticModel semanticModel, AttributeSyntax getSetAttribute)
        {
            ModuleDataGetSetStruct getSetStruct = new ModuleDataGetSetStruct();
            SymbolInfo symbolInfo = semanticModel.GetSymbolInfo(getSetAttribute);

            if (symbolInfo.Symbol is IMethodSymbol constructor)
            {
                foreach (var parameter in constructor.Parameters)
                {
                    var defaultValue = parameter.HasExplicitDefaultValue ? parameter.ExplicitDefaultValue : null;
                    getSetStruct.SetValue(parameter.Name, defaultValue ?? "");
                }

                var parameters = constructor.Parameters;

                // 再用实际传递的参数覆盖
                if (getSetAttribute.ArgumentList != null)
                {
                    int idx = 0;
                    foreach (var arg in getSetAttribute.ArgumentList.Arguments)
                    {
                        object value = GetArgumentValue(arg.Expression);
                        if (arg.NameColon != null)
                        {
                            // 命名参数
                            string name = arg.NameColon.Name.Identifier.Text;
                            getSetStruct.SetValue(name, value);
                        }
                        else
                        {
                            // 位置参数
                            if (idx < parameters.Length)
                            {
                                getSetStruct.SetValue(parameters[idx].Name, value);
                            }

                            idx++;
                        }
                    }
                }
            }

            return getSetStruct;
        }

        private static object GetArgumentValue(ExpressionSyntax expression)
        {
            if (expression is LiteralExpressionSyntax literal)
            {
                if (literal.Token.Value is bool boolValue)
                    return boolValue;
                return literal.Token.ValueText;
            }

            return "";
        }

        public static string GetTemplate(bool generateEvent, bool isPrivateGet, bool isPrivateSet)
        {
            string template;
            template = generateEvent ? defaultTemplate["GetSetWithEvent"] : defaultTemplate["GetSetWithoutEvent"];

            if (!isPrivateGet)
            {
                template = template.Replace("private get", "get");
            }

            if (!isPrivateSet)
            {
                template = template.Replace("private set", "set");
            }

            if (isPrivateGet && isPrivateSet)
            {
                template = template.Replace("private get", "get");
                template = template.Replace("private set", "set");
                template = template.Replace("public $returnType$", "private $returnType$");
            }

            return template;
        }

        public static string GetListTemplate(bool isPrivateGet)
        {
            if (isPrivateGet)
            {
                return defaultTemplate["List"].Replace("public $returnType$", "private $returnType$");
            }

            return defaultTemplate["List"];
        }
    }

    public struct ModuleDataGetSetStruct
    {
        public string GetPattern;
        public string SetPattern;
        public bool IsPrivateSet;
        public bool IsPrivateGet;
        public string ReturnType;
        public bool GenerateEvent;
        public string EventPattern;
        public bool CanDisableEvent;
        public string DisableEventFieldPattern;

        public void SetValue(string paramName, object value)
        {
            switch (paramName)
            {
                case "getPattern":
                    GetPattern = value?.ToString() ?? "";
                    break;
                case "setPattern":
                    SetPattern = value?.ToString() ?? "";
                    break;
                case "isPrivateSet":
                    IsPrivateSet = value is bool isPrivateSet && isPrivateSet;
                    break;
                case "isPrivateGet":
                    IsPrivateGet = value is bool isPrivateGet && isPrivateGet;
                    break;
                case "returnType":
                    ReturnType = value?.ToString() ?? "";
                    break;
                case "generateEvent":
                    GenerateEvent = value is bool b && b;
                    break;
                case "eventPattern":
                    EventPattern = value?.ToString() ?? "";
                    break;
                case "canDisableEvent":
                    CanDisableEvent = value is bool b2 && b2;
                    break;
                case "disableEventFieldPattern":
                    DisableEventFieldPattern = value?.ToString() ?? "";
                    break;
            }
        }
    }
}