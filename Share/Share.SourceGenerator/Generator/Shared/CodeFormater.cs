using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ET.Generator
{
    public static class CodeFormater
    {
        public static string FormatCSharpCode(string code)
        {
            // 解析代码为语法树
            SyntaxTree tree = CSharpSyntaxTree.ParseText(code);
            CompilationUnitSyntax root = tree.GetCompilationUnitRoot();

            // 使用内置的格式化功能，不依赖工作空间
            SyntaxNode formattedNode = root.NormalizeWhitespace();

            return formattedNode.ToFullString();
        }
    }
}