using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace ET.Generator
{
    /// <summary>
    /// ModuleData类型表达式计算器 - 负责从表达式中计算返回类型和替换占位符
    /// </summary>
    public static class ModuleDataTypeExpressionCalculator
    {
        public static string CalculateReturnType(string returnTypePattern, IFieldSymbol fieldSymbol)
        {
            if (returnTypePattern.Contains("*"))
            {
                returnTypePattern = returnTypePattern.Replace("*", fieldSymbol.Type.ToString());
            }

            returnTypePattern = Regex.Replace(returnTypePattern, @"\(T(\d+)\)",
                match => GetGenericArgument(fieldSymbol.Type, int.Parse(match.Groups[1].Value)));

            returnTypePattern = Regex.Replace(returnTypePattern, @"F\((.*?)\)",
                match => GetField(fieldSymbol.Type, match.Groups[1].Value));

            return returnTypePattern;
        }

        private static string GetGenericArgument(ITypeSymbol typeSymbol, int index)
        {
            if (typeSymbol is INamedTypeSymbol namedType && namedType.TypeArguments.Length > index)
            {
                return namedType.TypeArguments[index].ToString();
            }

            return "";
        }

        private static string GetField(ITypeSymbol typeSymbol, string fieldName)
        {
            var field = typeSymbol.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(f => f.Name == fieldName);
            if (field != null) return field.Type.ToString();

            var property = typeSymbol.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(p => p.Name == fieldName);
            if (property != null) return property.Type.ToString();

            return "";
        }

        public static string CalcSetExpression(string setPattern, IFieldSymbol fieldSymbol, string fieldName, string dataFieldName, string targetClassName)
        {
            return setPattern.Replace("*", $"{dataFieldName}.{fieldName}").Replace("[parent]", targetClassName).Replace("[self_name]", fieldName);
        }

        public static string CalcGetExpression(string getPattern, IFieldSymbol fieldSymbol, string fieldName, string dataFieldName)
        {
            return getPattern.Replace("*", $"{dataFieldName}.{fieldName}");
        }

        public static string CalcEventExpression(string eventPattern, IFieldSymbol fieldSymbol, string propName, string eventName)
        {
            if (string.IsNullOrEmpty(eventPattern))
            {
                return "";
            }

            string fieldType = fieldSymbol.Type.ToString();
            return Regex.Replace(eventPattern, @"\*|\bT\b|#event_name", match => match.Value switch
            {
                "*" => propName,
                "T" => fieldType,
                _ => eventName,
            });
        }

        public static string CalcDisableEventFieldName(string disableEventFieldPattern, IFieldSymbol fieldSymbol, string fieldName)
        {
            if (string.IsNullOrEmpty(disableEventFieldPattern))
            {
                return $"unEvent_{fieldName}";
            }
            return disableEventFieldPattern.Replace("*", fieldName);
        }
    }
}