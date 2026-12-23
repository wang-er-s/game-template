using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ET.Analyzer
{
    internal static class BoundaryAnalyzerHelper
    {
        private static readonly Regex AllowCommentRegex = new Regex(
            @"correct-allow:\s*([a-zA-Z0-9_-]+)\s*\|\s*reason:\s*([^|]+?)\s*\|\s*expires:\s*(\d{4}-\d{2}-\d{2})\s*\|\s*approved:\s*(\S+)",
            RegexOptions.Compiled);

        public static string NormalizePath(string? filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return string.Empty;
            }

            return filePath!.Replace('\\', '/');
        }

        public static bool IsPathInDirectorySegment(string? filePath, string directorySegment)
        {
            string normalizedPath = NormalizePath(filePath);
            string normalizedSegment = NormalizePath(directorySegment).Trim('/');
            if (normalizedPath.Length == 0 || normalizedSegment.Length == 0)
            {
                return false;
            }

            string prefix = normalizedSegment + "/";
            if (normalizedPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string infix = "/" + normalizedSegment + "/";
            return normalizedPath.IndexOf(infix, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsPathInAnyDirectorySegment(string? filePath, string[] directorySegments, out string? matchedSegment)
        {
            for (int i = 0; i < directorySegments.Length; i++)
            {
                string segment = directorySegments[i];
                if (IsPathInDirectorySegment(filePath, segment))
                {
                    matchedSegment = segment;
                    return true;
                }
            }

            matchedSegment = null;
            return false;
        }

        public static bool TryGetDeclaredForbiddenDirectory(ISymbol? symbol, string[] forbiddenDirectories, out string? matchedDirectory)
        {
            if (symbol == null)
            {
                matchedDirectory = null;
                return false;
            }

            if (CheckSyntaxReferences(symbol, forbiddenDirectories, out matchedDirectory))
            {
                return true;
            }

            ISymbol original = symbol.OriginalDefinition;
            if (!SymbolEqualityComparer.Default.Equals(original, symbol)
                && CheckSyntaxReferences(original, forbiddenDirectories, out matchedDirectory))
            {
                return true;
            }

            matchedDirectory = null;
            return false;
        }

        private static bool CheckSyntaxReferences(ISymbol symbol, string[] forbiddenDirectories, out string? matchedDirectory)
        {
            foreach (SyntaxReference syntaxRef in symbol.DeclaringSyntaxReferences)
            {
                if (IsPathInAnyDirectorySegment(syntaxRef.SyntaxTree.FilePath, forbiddenDirectories, out matchedDirectory))
                {
                    return true;
                }
            }

            matchedDirectory = null;
            return false;
        }

        public static bool TryParseAllowCommentFormat(string commentText, out string? allowedRule)
        {
            allowedRule = null;
            if (string.IsNullOrEmpty(commentText)
                || commentText.IndexOf("correct-allow:", StringComparison.Ordinal) < 0)
            {
                return false;
            }

            Match match = AllowCommentRegex.Match(commentText);
            if (!match.Success)
            {
                return false;
            }

            string rule = match.Groups[1].Value;
            string reason = match.Groups[2].Value.Trim();
            string expires = match.Groups[3].Value;
            string approved = match.Groups[4].Value.Trim();

            if (string.IsNullOrEmpty(rule) || string.IsNullOrEmpty(reason) || string.IsNullOrEmpty(approved))
            {
                return false;
            }

            // Deterministic calendar format validation only; never compare against DateTime.UtcNow in analyzers.
            if (!DateTime.TryParseExact(expires, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                return false;
            }

            allowedRule = rule;
            return true;
        }

        public static bool TryGetNameChain(SyntaxNode? node, List<string> parts)
        {
            switch (node)
            {
                case IdentifierNameSyntax id:
                    parts.Add(id.Identifier.ValueText);
                    return true;
                case GenericNameSyntax gen:
                    parts.Add(gen.Identifier.ValueText);
                    return true;
                case QualifiedNameSyntax qn:
                    return TryGetNameChain(qn.Left, parts) && TryGetNameChain(qn.Right, parts);
                case AliasQualifiedNameSyntax aqn:
                    return TryGetNameChain(aqn.Name, parts);
                case MemberAccessExpressionSyntax ma:
                    return TryGetNameChain(ma.Expression, parts) && TryGetNameChain(ma.Name, parts);
                default:
                    return false;
            }
        }

        public static string GetFullNamespaceName(INamespaceSymbol? namespaceSymbol)
        {
            if (namespaceSymbol == null || namespaceSymbol.IsGlobalNamespace)
            {
                return string.Empty;
            }

            return namespaceSymbol.ToDisplayString();
        }

        public sealed class AllowCommentIndex
        {
            public static readonly AllowCommentIndex Empty = new AllowCommentIndex(
                new Dictionary<int, HashSet<string>>(),
                new HashSet<int>());

            private readonly Dictionary<int, HashSet<string>> allowByLine;
            private readonly HashSet<int> standaloneCommentLines;

            private AllowCommentIndex(
                Dictionary<int, HashSet<string>> allowByLine,
                HashSet<int> standaloneCommentLines)
            {
                this.allowByLine = allowByLine;
                this.standaloneCommentLines = standaloneCommentLines;
            }

            public static AllowCommentIndex Create(SyntaxTree syntaxTree, SyntaxNode root)
            {
                SourceText text = syntaxTree.GetText();
                if (text.ToString().IndexOf("correct-allow:", StringComparison.Ordinal) < 0)
                {
                    return Empty;
                }

                var allowByLine = new Dictionary<int, HashSet<string>>();
                var standaloneCommentLines = new HashSet<int>();

                foreach (SyntaxTrivia trivia in root.DescendantTrivia())
                {
                    if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                        && !trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
                    {
                        continue;
                    }

                    string triviaText = trivia.ToString();
                    if (!TryParseAllowCommentFormat(triviaText, out string? allowedRule) || allowedRule == null)
                    {
                        continue;
                    }

                    int lineNumber = trivia.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    if (!allowByLine.TryGetValue(lineNumber, out HashSet<string>? rules))
                    {
                        rules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        allowByLine[lineNumber] = rules;
                    }

                    rules.Add(allowedRule);
                    if (lineNumber >= 1 && lineNumber <= text.Lines.Count)
                    {
                        string lineText = text.Lines[lineNumber - 1].ToString().TrimStart();
                        if (lineText.StartsWith("//", StringComparison.Ordinal))
                        {
                            standaloneCommentLines.Add(lineNumber);
                        }
                    }
                }

                return allowByLine.Count == 0
                    ? Empty
                    : new AllowCommentIndex(allowByLine, standaloneCommentLines);
            }

            public bool IsAllowed(SyntaxNode node, string ruleId)
            {
                if (this.allowByLine.Count == 0)
                {
                    return false;
                }

                FileLinePositionSpan span = node.GetLocation().GetLineSpan();
                int startLine = span.StartLinePosition.Line + 1;
                int endLine = span.EndLinePosition.Line + 1;

                for (int line = startLine; line <= endLine; line++)
                {
                    if (this.allowByLine.TryGetValue(line, out HashSet<string>? rules) && rules.Contains(ruleId))
                    {
                        return true;
                    }
                }

                if (startLine > 1
                    && this.standaloneCommentLines.Contains(startLine - 1)
                    && this.allowByLine.TryGetValue(startLine - 1, out HashSet<string>? prevRules)
                    && prevRules.Contains(ruleId))
                {
                    return true;
                }

                return false;
            }

            public bool IsAllowed(SyntaxNode reportNode, SyntaxNode? scopeNode, string ruleId)
            {
                return IsAllowed(reportNode, ruleId) || (scopeNode != null && IsAllowed(scopeNode, ruleId));
            }
        }
    }
}
