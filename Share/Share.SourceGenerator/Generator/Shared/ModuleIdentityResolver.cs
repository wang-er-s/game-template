using Microsoft.CodeAnalysis;

namespace ET.Generator
{
    internal readonly struct ModuleIdentityInfo
    {
        public readonly INamedTypeSymbol ModuleSymbol;
        public readonly int ModuleId;
        public readonly int Sort;
        public readonly AttributeData GameModuleAttribute;
        public readonly INamedTypeSymbol? DataType;
        public readonly AttributeData? GetSetDataClassAttribute;

        public ModuleIdentityInfo(
            INamedTypeSymbol moduleSymbol,
            int moduleId,
            int sort,
            AttributeData gameModuleAttribute,
            INamedTypeSymbol? dataType,
            AttributeData? getSetDataClassAttribute)
        {
            this.ModuleSymbol = moduleSymbol;
            this.ModuleId = moduleId;
            this.Sort = sort;
            this.GameModuleAttribute = gameModuleAttribute;
            this.DataType = dataType;
            this.GetSetDataClassAttribute = getSetDataClassAttribute;
        }
    }

    internal static class ModuleIdentityResolver
    {
        public static AttributeData? FindAttribute(ISymbol symbol, INamedTypeSymbol? attributeType)
        {
            if (attributeType == null)
            {
                return null;
            }

            foreach (AttributeData attribute in symbol.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType))
                {
                    return attribute;
                }
            }

            return null;
        }

        public static bool TryResolveGameModule(
            Compilation compilation,
            INamedTypeSymbol moduleSymbol,
            out ModuleIdentityInfo identity)
        {
            identity = default;
            if (moduleSymbol.TypeKind != TypeKind.Class || moduleSymbol.IsAbstract || moduleSymbol.IsGenericType)
            {
                return false;
            }

            INamedTypeSymbol? gameModuleAttrType = compilation.GetTypeByMetadataName("ET.GameModuleAttribute");
            AttributeData? moduleMarker = FindAttribute(moduleSymbol, gameModuleAttrType);
            if (moduleMarker == null || moduleMarker.ConstructorArguments.Length < 2)
            {
                return false;
            }

            if (!(moduleMarker.ConstructorArguments[0].Value is int moduleId) ||
                !(moduleMarker.ConstructorArguments[1].Value is int sort))
            {
                return false;
            }

            INamedTypeSymbol? getSetAttrType = compilation.GetTypeByMetadataName("ET.GetSetDataClassAttribute");
            AttributeData? dataMarker = FindAttribute(moduleSymbol, getSetAttrType);
            INamedTypeSymbol? dataType = dataMarker != null && dataMarker.ConstructorArguments.Length >= 1
                ? dataMarker.ConstructorArguments[0].Value as INamedTypeSymbol
                : null;

            identity = new ModuleIdentityInfo(moduleSymbol, moduleId, sort, moduleMarker, dataType, dataMarker);
            return true;
        }

        public static INamedTypeSymbol? ResolveGetSetDataType(Compilation compilation, INamedTypeSymbol moduleSymbol)
        {
            INamedTypeSymbol? getSetAttrType = compilation.GetTypeByMetadataName("ET.GetSetDataClassAttribute");
            AttributeData? dataMarker = FindAttribute(moduleSymbol, getSetAttrType);
            return dataMarker != null && dataMarker.ConstructorArguments.Length >= 1
                ? dataMarker.ConstructorArguments[0].Value as INamedTypeSymbol
                : null;
        }
    }
}
