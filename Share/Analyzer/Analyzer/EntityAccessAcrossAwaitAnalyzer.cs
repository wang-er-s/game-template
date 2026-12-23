using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace ET.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class EntityAccessAcrossAwaitAnalyzer : DiagnosticAnalyzer
    {
        private static readonly ImmutableHashSet<ISymbol> EmptySymbols =
            ImmutableHashSet.Create<ISymbol>(SymbolEqualityComparer.Default);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(EntityAccessAcrossAwaitAnalyzerRule.Rule);

        public override void Initialize(AnalysisContext context)
        {
            if (!AnalyzerGlobalSetting.EnableAnalyzer)
            {
                return;
            }

            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(analysisContext =>
            {
                if (AnalyzerHelper.IsAssemblyNeedAnalyze(analysisContext.Compilation.AssemblyName, AnalyzeAssembly.All))
                {
                    analysisContext.RegisterSyntaxNodeAction(this.AnalyzeMethod, SyntaxKind.MethodDeclaration);
                    analysisContext.RegisterSyntaxNodeAction(this.AnalyzeLocalFunction, SyntaxKind.LocalFunctionStatement);
                }
            });
        }

        private void AnalyzeMethod(SyntaxNodeAnalysisContext context)
        {
            var methodSyntax = (MethodDeclarationSyntax)context.Node;
            IMethodSymbol? methodSymbol = context.SemanticModel.GetDeclaredSymbol(methodSyntax);
            if (methodSymbol == null || !methodSymbol.IsAsync)
            {
                return;
            }

            SyntaxNode? bodyOrExpr = (SyntaxNode?)methodSyntax.Body ?? methodSyntax.ExpressionBody?.Expression;
            if (bodyOrExpr == null || !ContainsAwaitInCurrentFunction(bodyOrExpr))
            {
                return;
            }

            TryGetTarget(methodSymbol, out INamedTypeSymbol? containingEntityType, out IParameterSymbol? selfParameter);
            ImmutableHashSet<ISymbol> initialLocals = CollectBareEntityParameters(methodSymbol, selfParameter);

            var analyzer = new FlowAnalyzer(context, containingEntityType, selfParameter, initialLocals);
            analyzer.AnalyzeBody(bodyOrExpr);
        }

        private void AnalyzeLocalFunction(SyntaxNodeAnalysisContext context)
        {
            var localSyntax = (LocalFunctionStatementSyntax)context.Node;
            if (context.SemanticModel.GetDeclaredSymbol(localSyntax) is not IMethodSymbol localSymbol
                || !localSymbol.IsAsync)
            {
                return;
            }

            SyntaxNode? bodyOrExpr = (SyntaxNode?)localSyntax.Body ?? localSyntax.ExpressionBody?.Expression;
            if (bodyOrExpr == null || !ContainsAwaitInCurrentFunction(bodyOrExpr))
            {
                return;
            }

            INamedTypeSymbol? containingEntityType = null;
            IParameterSymbol? selfParameter = null;
            if (!localSymbol.IsStatic)
            {
                ISymbol? owner = localSymbol.ContainingSymbol;
                bool blockedByStatic = false;
                while (owner is IMethodSymbol { MethodKind: MethodKind.LocalFunction } parentLocal)
                {
                    if (parentLocal.IsStatic)
                    {
                        blockedByStatic = true;
                        break;
                    }

                    owner = parentLocal.ContainingSymbol;
                }

                if (!blockedByStatic && owner is IMethodSymbol enclosingMethod)
                {
                    TryGetTarget(enclosingMethod, out containingEntityType, out selfParameter);
                }
            }

            ImmutableHashSet<ISymbol>.Builder initialBuilder = EmptySymbols.ToBuilder();
            foreach (IParameterSymbol param in localSymbol.Parameters)
            {
                if (IsBareEntityType(param.Type))
                {
                    initialBuilder.Add(param);
                }
            }

            if (!localSymbol.IsStatic)
            {
                CollectCapturedOuterBareEntities(bodyOrExpr, context.SemanticModel, selfParameter, initialBuilder);
            }

            var analyzer = new FlowAnalyzer(context, containingEntityType, selfParameter, initialBuilder.ToImmutable());
            analyzer.AnalyzeBody(bodyOrExpr);
        }

        private static ImmutableHashSet<ISymbol> CollectBareEntityParameters(
            IMethodSymbol methodSymbol,
            IParameterSymbol? selfParameter)
        {
            ImmutableHashSet<ISymbol>.Builder? builder = null;
            foreach (IParameterSymbol param in methodSymbol.Parameters)
            {
                if (selfParameter != null && SymbolEqualityComparer.Default.Equals(param, selfParameter))
                {
                    continue;
                }

                if (IsBareEntityType(param.Type))
                {
                    builder ??= EmptySymbols.ToBuilder();
                    builder.Add(param);
                }
            }

            return builder != null ? builder.ToImmutable() : EmptySymbols;
        }

        private static void CollectCapturedOuterBareEntities(
            SyntaxNode bodyOrExpr,
            SemanticModel semanticModel,
            IParameterSymbol? selfParameter,
            ImmutableHashSet<ISymbol>.Builder initialBuilder)
        {
            TextSpan bodySpan = bodyOrExpr.Span;
            foreach (IdentifierNameSyntax id in bodyOrExpr.DescendantNodes(n => n == bodyOrExpr || !IsNestedFunctionBoundary(n)).OfType<IdentifierNameSyntax>())
            {
                ISymbol? symbol = semanticModel.GetSymbolInfo(id).Symbol;
                if (symbol == null)
                {
                    continue;
                }

                if (selfParameter != null && SymbolEqualityComparer.Default.Equals(symbol, selfParameter))
                {
                    continue;
                }

                ITypeSymbol? symType = symbol switch
                {
                    ILocalSymbol local => local.Type,
                    IParameterSymbol param => param.Type,
                    _ => null,
                };

                if (symType == null || !IsBareEntityType(symType))
                {
                    continue;
                }

                bool declaredInsideBody = symbol.DeclaringSyntaxReferences.Any(r => bodySpan.Contains(r.Span));
                if (!declaredInsideBody)
                {
                    initialBuilder.Add(symbol);
                }
            }
        }

        private static bool TryGetTarget(
            IMethodSymbol methodSymbol,
            out INamedTypeSymbol? containingEntityType,
            out IParameterSymbol? selfParameter)
        {
            containingEntityType = null;
            selfParameter = null;

            if (!methodSymbol.IsStatic && IsEntityType(methodSymbol.ContainingType))
            {
                containingEntityType = methodSymbol.ContainingType;
                return true;
            }

            if (methodSymbol.IsStatic
                && methodSymbol.IsExtensionMethod
                && methodSymbol.Parameters.Length > 0
                && IsEntityType(methodSymbol.Parameters[0].Type))
            {
                selfParameter = methodSymbol.Parameters[0];
                return true;
            }

            return false;
        }

        private static bool IsBareEntityType(ITypeSymbol? typeSymbol)
        {
            return IsEntityType(typeSymbol) && !IsEntityRefType(typeSymbol);
        }

        private static bool IsEntityType(ITypeSymbol? typeSymbol)
        {
            if (typeSymbol == null)
            {
                return false;
            }

            if (typeSymbol is ITypeParameterSymbol typeParam)
            {
                return typeParam.ConstraintTypes.Any(IsEntityType);
            }

            for (ITypeSymbol? current = typeSymbol; current != null; current = current.BaseType)
            {
                string fullName = current.ToString();
                if (fullName == Definition.EntityType || fullName == Definition.LSEntityType)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTypeOrBaseType(INamedTypeSymbol derivedType, INamedTypeSymbol candidateBase)
        {
            for (INamedTypeSymbol? current = derivedType; current != null; current = current.BaseType)
            {
                if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, candidateBase.OriginalDefinition))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsEntityRefType(ITypeSymbol? typeSymbol)
        {
            if (typeSymbol is INamedTypeSymbol named && named.IsGenericType)
            {
                return named.Name == Definition.EntityRefType || named.Name == Definition.EntityWeakRefType;
            }

            return false;
        }

        private static bool IsNestedFunctionBoundary(SyntaxNode node)
        {
            return node is LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax;
        }

        private static bool ContainsAwaitInCurrentFunction(SyntaxNode root)
        {
            foreach (SyntaxNode node in root.DescendantNodesAndSelf(n => n == root || !IsNestedFunctionBoundary(n)))
            {
                if (node is AwaitExpressionSyntax)
                {
                    return true;
                }
            }

            return false;
        }

        private struct FlowState
        {
            public bool Tainted;
            public bool Reachable;
            public ImmutableHashSet<ISymbol> LiveLocals;
            public ImmutableHashSet<ISymbol> TaintedLocals;

            public static FlowState CreateInitial(ImmutableHashSet<ISymbol> initialLocals) => new FlowState
            {
                Tainted = false,
                Reachable = true,
                LiveLocals = initialLocals,
                TaintedLocals = EmptySymbols,
            };

            public static FlowState Unreachable => new FlowState
            {
                Tainted = false,
                Reachable = false,
                LiveLocals = EmptySymbols,
                TaintedLocals = EmptySymbols,
            };

            public static FlowState Join(FlowState a, FlowState b)
            {
                if (!a.Reachable) return b;
                if (!b.Reachable) return a;
                return new FlowState
                {
                    Reachable = true,
                    Tainted = a.Tainted || b.Tainted,
                    LiveLocals = a.LiveLocals.Union(b.LiveLocals),
                    TaintedLocals = a.TaintedLocals.Union(b.TaintedLocals),
                };
            }
        }

        private sealed class LoopOrSwitchContext
        {
            public readonly bool IsLoop;
            public FlowState BreakState = FlowState.Unreachable;
            public FlowState ContinueState = FlowState.Unreachable;

            public LoopOrSwitchContext(bool isLoop)
            {
                this.IsLoop = isLoop;
            }
        }

        private sealed class TryContext
        {
            public bool AnyTainted;
            public ImmutableHashSet<ISymbol> AnyLiveLocals = EmptySymbols;
            public ImmutableHashSet<ISymbol> AnyTaintedLocals = EmptySymbols;
        }

        private sealed class FlowAnalyzer
        {
            private readonly SyntaxNodeAnalysisContext context;
            private readonly SemanticModel semanticModel;
            private readonly INamedTypeSymbol? containingEntityType;
            private readonly IParameterSymbol? selfParameter;
            private readonly ImmutableHashSet<ISymbol> initialLocals;
            private readonly HashSet<TextSpan> reportedSpans = new HashSet<TextSpan>();
            private readonly Stack<LoopOrSwitchContext> breakStack = new Stack<LoopOrSwitchContext>();
            private readonly Stack<TryContext> tryStack = new Stack<TryContext>();

            public FlowAnalyzer(
                SyntaxNodeAnalysisContext context,
                INamedTypeSymbol? containingEntityType,
                IParameterSymbol? selfParameter,
                ImmutableHashSet<ISymbol> initialLocals)
            {
                this.context = context;
                this.semanticModel = context.SemanticModel;
                this.containingEntityType = containingEntityType;
                this.selfParameter = selfParameter;
                this.initialLocals = initialLocals;
            }

            public void AnalyzeBody(SyntaxNode bodyOrExpr)
            {
                FlowState state = FlowState.CreateInitial(this.initialLocals);
                if (bodyOrExpr is StatementSyntax stmt)
                {
                    this.VisitStatement(stmt, ref state);
                }
                else if (bodyOrExpr is ExpressionSyntax expr)
                {
                    this.VisitExpression(expr, ref state);
                }
            }

            private void MarkTainted(ref FlowState state)
            {
                state.Tainted = true;
                if (!state.LiveLocals.IsEmpty)
                {
                    state.TaintedLocals = state.TaintedLocals.Union(state.LiveLocals);
                }

                foreach (TryContext tryCtx in this.tryStack)
                {
                    tryCtx.AnyTainted = true;
                    if (!state.LiveLocals.IsEmpty)
                    {
                        tryCtx.AnyLiveLocals = tryCtx.AnyLiveLocals.Union(state.LiveLocals);
                    }
                    if (!state.TaintedLocals.IsEmpty)
                    {
                        tryCtx.AnyTaintedLocals = tryCtx.AnyTaintedLocals.Union(state.TaintedLocals);
                    }
                }
            }

            private void MarkLocalFresh(ISymbol symbol, ref FlowState state)
            {
                state.LiveLocals = state.LiveLocals.Add(symbol);
                state.TaintedLocals = state.TaintedLocals.Remove(symbol);
            }

            private void MarkPatternLocalsFresh(PatternSyntax pattern, ref FlowState state)
            {
                foreach (SingleVariableDesignationSyntax designation in pattern.DescendantNodesAndSelf().OfType<SingleVariableDesignationSyntax>())
                {
                    if (this.semanticModel.GetDeclaredSymbol(designation) is ILocalSymbol local
                        && this.IsBareEntityVariable(local))
                    {
                        this.MarkLocalFresh(local, ref state);
                    }
                }
            }

            private void Report(SyntaxNode node, string displayAccess, string? captureSourceOverride = null)
            {
                if (!this.reportedSpans.Add(node.Span))
                {
                    return;
                }

                string captureSource = captureSourceOverride ?? (this.selfParameter != null ? this.selfParameter.Name : "this");
                Diagnostic diagnostic = Diagnostic.Create(
                    EntityAccessAcrossAwaitAnalyzerRule.Rule,
                    node.GetLocation(),
                    displayAccess,
                    captureSource);
                this.context.ReportDiagnostic(diagnostic);
            }

            private void VisitStatement(StatementSyntax statement, ref FlowState state)
            {
                if (statement is LocalFunctionStatementSyntax)
                {
                    return;
                }

                if (statement is LabeledStatementSyntax labeled)
                {
                    state.Reachable = true;
                    this.VisitStatement(labeled.Statement, ref state);
                    return;
                }

                if (!state.Reachable)
                {
                    return;
                }

                switch (statement)
                {
                    case BlockSyntax block:
                        foreach (StatementSyntax child in block.Statements)
                        {
                            this.VisitStatement(child, ref state);
                        }
                        break;

                    case ExpressionStatementSyntax exprStmt:
                        this.VisitExpression(exprStmt.Expression, ref state);
                        break;

                    case LocalDeclarationStatementSyntax localDecl:
                        this.VisitVariableDeclaration(localDecl.Declaration, ref state);
                        break;

                    case ReturnStatementSyntax retStmt:
                        if (retStmt.Expression != null)
                        {
                            this.VisitExpression(retStmt.Expression, ref state);
                        }
                        state.Reachable = false;
                        break;

                    case ThrowStatementSyntax throwStmt:
                        if (throwStmt.Expression != null)
                        {
                            this.VisitExpression(throwStmt.Expression, ref state);
                        }
                        state.Reachable = false;
                        break;

                    case BreakStatementSyntax:
                        if (this.breakStack.Count > 0)
                        {
                            LoopOrSwitchContext target = this.breakStack.Peek();
                            target.BreakState = FlowState.Join(target.BreakState, state);
                        }
                        state.Reachable = false;
                        break;

                    case ContinueStatementSyntax:
                        foreach (LoopOrSwitchContext ctx in this.breakStack)
                        {
                            if (ctx.IsLoop)
                            {
                                ctx.ContinueState = FlowState.Join(ctx.ContinueState, state);
                                break;
                            }
                        }
                        state.Reachable = false;
                        break;

                    case GotoStatementSyntax:
                        state.Reachable = false;
                        break;

                    case IfStatementSyntax ifStmt:
                    {
                        this.VisitExpression(ifStmt.Condition, ref state);
                        FlowState thenState = state;
                        this.VisitStatement(ifStmt.Statement, ref thenState);
                        FlowState elseState = state;
                        if (ifStmt.Else != null)
                        {
                            this.VisitStatement(ifStmt.Else.Statement, ref elseState);
                        }
                        state = FlowState.Join(thenState, elseState);
                        break;
                    }

                    case SwitchStatementSyntax switchStmt:
                    {
                        this.VisitExpression(switchStmt.Expression, ref state);
                        var switchCtx = new LoopOrSwitchContext(isLoop: false);
                        this.breakStack.Push(switchCtx);
                        bool hasDefault = false;
                        FlowState merged = FlowState.Unreachable;
                        foreach (SwitchSectionSyntax section in switchStmt.Sections)
                        {
                            if (section.Labels.Any(l => l is DefaultSwitchLabelSyntax))
                            {
                                hasDefault = true;
                            }
                            FlowState sectionState = state;
                            foreach (SwitchLabelSyntax label in section.Labels)
                            {
                                if (label is CasePatternSwitchLabelSyntax patternLabel)
                                {
                                    this.MarkPatternLocalsFresh(patternLabel.Pattern, ref sectionState);
                                    if (patternLabel.WhenClause != null)
                                    {
                                        this.VisitExpression(patternLabel.WhenClause.Condition, ref sectionState);
                                    }
                                }
                            }
                            foreach (StatementSyntax s in section.Statements)
                            {
                                this.VisitStatement(s, ref sectionState);
                            }
                            merged = FlowState.Join(merged, sectionState);
                        }
                        this.breakStack.Pop();
                        merged = FlowState.Join(merged, switchCtx.BreakState);
                        if (!hasDefault)
                        {
                            merged = FlowState.Join(merged, state);
                        }
                        state = merged;
                        break;
                    }

                    case WhileStatementSyntax whileStmt:
                    {
                        this.VisitLoop(
                            ref state,
                            evalHeader: (ref FlowState s) => this.VisitExpression(whileStmt.Condition, ref s),
                            evalBody: (ref FlowState s) => this.VisitStatement(whileStmt.Statement, ref s),
                            evalStep: null,
                            conditionAlwaysTrue: IsLiteralTrue(whileStmt.Condition),
                            isDoWhile: false);
                        break;
                    }

                    case DoStatementSyntax doStmt:
                    {
                        this.VisitLoop(
                            ref state,
                            evalHeader: (ref FlowState s) => this.VisitExpression(doStmt.Condition, ref s),
                            evalBody: (ref FlowState s) => this.VisitStatement(doStmt.Statement, ref s),
                            evalStep: null,
                            conditionAlwaysTrue: IsLiteralTrue(doStmt.Condition),
                            isDoWhile: true);
                        break;
                    }

                    case ForStatementSyntax forStmt:
                    {
                        if (forStmt.Declaration != null)
                        {
                            this.VisitVariableDeclaration(forStmt.Declaration, ref state);
                        }
                        foreach (ExpressionSyntax init in forStmt.Initializers)
                        {
                            this.VisitExpression(init, ref state);
                        }
                        this.VisitLoop(
                            ref state,
                            evalHeader: forStmt.Condition != null
                                ? (RefStateAction)((ref FlowState s) => this.VisitExpression(forStmt.Condition, ref s))
                                : null,
                            evalBody: (ref FlowState s) => this.VisitStatement(forStmt.Statement, ref s),
                            evalStep: (ref FlowState s) =>
                            {
                                foreach (ExpressionSyntax inc in forStmt.Incrementors)
                                {
                                    this.VisitExpression(inc, ref s);
                                }
                            },
                            conditionAlwaysTrue: forStmt.Condition == null || IsLiteralTrue(forStmt.Condition),
                            isDoWhile: false);
                        break;
                    }

                    case ForEachStatementSyntax foreachStmt:
                    {
                        this.VisitExpression(foreachStmt.Expression, ref state);
                        ILocalSymbol? loopVar = this.semanticModel.GetDeclaredSymbol(foreachStmt);
                        bool trackLoopVar = loopVar != null && this.IsBareEntityVariable(loopVar);
                        this.VisitLoop(
                            ref state,
                            evalHeader: null,
                            evalBody: (ref FlowState s) =>
                            {
                                if (trackLoopVar)
                                {
                                    this.MarkLocalFresh(loopVar!, ref s);
                                }
                                this.VisitStatement(foreachStmt.Statement, ref s);
                            },
                            evalStep: null,
                            conditionAlwaysTrue: false,
                            isDoWhile: false);
                        break;
                    }

                    case ForEachVariableStatementSyntax foreachVarStmt:
                    {
                        this.VisitExpression(foreachVarStmt.Expression, ref state);
                        List<ILocalSymbol> loopVars = new List<ILocalSymbol>();
                        foreach (SingleVariableDesignationSyntax d in foreachVarStmt.Variable.DescendantNodesAndSelf().OfType<SingleVariableDesignationSyntax>())
                        {
                            if (this.semanticModel.GetDeclaredSymbol(d) is ILocalSymbol lv && this.IsBareEntityVariable(lv))
                            {
                                loopVars.Add(lv);
                            }
                        }
                        this.VisitLoop(
                            ref state,
                            evalHeader: null,
                            evalBody: (ref FlowState s) =>
                            {
                                for (int i = 0; i < loopVars.Count; i++)
                                {
                                    this.MarkLocalFresh(loopVars[i], ref s);
                                }
                                this.VisitStatement(foreachVarStmt.Statement, ref s);
                            },
                            evalStep: null,
                            conditionAlwaysTrue: false,
                            isDoWhile: false);
                        break;
                    }

                    case TryStatementSyntax tryStmt:
                    {
                        FlowState entryState = state;
                        var tryCtx = new TryContext
                        {
                            AnyTainted = entryState.Tainted,
                            AnyLiveLocals = entryState.LiveLocals,
                            AnyTaintedLocals = entryState.TaintedLocals,
                        };
                        this.tryStack.Push(tryCtx);
                        FlowState tryState = entryState;
                        this.VisitStatement(tryStmt.Block, ref tryState);
                        this.tryStack.Pop();

                        if (this.tryStack.Count > 0)
                        {
                            foreach (TryContext outerTry in this.tryStack)
                            {
                                outerTry.AnyTainted |= tryCtx.AnyTainted;
                                outerTry.AnyLiveLocals = outerTry.AnyLiveLocals.Union(tryCtx.AnyLiveLocals);
                                outerTry.AnyTaintedLocals = outerTry.AnyTaintedLocals.Union(tryCtx.AnyTaintedLocals);
                            }
                        }

                        FlowState afterTryCatch = tryState;
                        bool anyCatchTainted = tryCtx.AnyTainted;
                        ImmutableHashSet<ISymbol> anyCatchLive = tryCtx.AnyLiveLocals;
                        ImmutableHashSet<ISymbol> anyCatchTaintedLocals = tryCtx.AnyTaintedLocals;

                        foreach (CatchClauseSyntax catchClause in tryStmt.Catches)
                        {
                            var catchState = new FlowState
                            {
                                Reachable = true,
                                Tainted = entryState.Tainted || tryCtx.AnyTainted,
                                LiveLocals = entryState.LiveLocals.Union(tryCtx.AnyLiveLocals),
                                TaintedLocals = entryState.TaintedLocals.Union(tryCtx.AnyTaintedLocals),
                            };
                            if (catchClause.Filter != null)
                            {
                                this.VisitExpression(catchClause.Filter.FilterExpression, ref catchState);
                            }
                            this.VisitStatement(catchClause.Block, ref catchState);
                            anyCatchTainted |= catchState.Tainted;
                            anyCatchLive = anyCatchLive.Union(catchState.LiveLocals);
                            anyCatchTaintedLocals = anyCatchTaintedLocals.Union(catchState.TaintedLocals);
                            afterTryCatch = FlowState.Join(afterTryCatch, catchState);
                        }

                        if (tryStmt.Finally != null)
                        {
                            var finallyState = new FlowState
                            {
                                Reachable = true,
                                Tainted = entryState.Tainted || tryCtx.AnyTainted || anyCatchTainted || afterTryCatch.Tainted,
                                LiveLocals = entryState.LiveLocals.Union(tryCtx.AnyLiveLocals).Union(anyCatchLive).Union(afterTryCatch.LiveLocals),
                                TaintedLocals = entryState.TaintedLocals.Union(tryCtx.AnyTaintedLocals).Union(anyCatchTaintedLocals).Union(afterTryCatch.TaintedLocals),
                            };
                            this.VisitStatement(tryStmt.Finally.Block, ref finallyState);
                            state = new FlowState
                            {
                                Reachable = afterTryCatch.Reachable && finallyState.Reachable,
                                Tainted = finallyState.Tainted,
                                LiveLocals = finallyState.LiveLocals,
                                TaintedLocals = finallyState.TaintedLocals,
                            };
                        }
                        else
                        {
                            state = afterTryCatch;
                        }
                        break;
                    }

                    case UsingStatementSyntax usingStmt:
                        if (usingStmt.Declaration != null)
                        {
                            this.VisitVariableDeclaration(usingStmt.Declaration, ref state);
                        }
                        if (usingStmt.Expression != null)
                        {
                            this.VisitExpression(usingStmt.Expression, ref state);
                        }
                        this.VisitStatement(usingStmt.Statement, ref state);
                        break;

                    case LockStatementSyntax lockStmt:
                        this.VisitExpression(lockStmt.Expression, ref state);
                        this.VisitStatement(lockStmt.Statement, ref state);
                        break;

                    case FixedStatementSyntax fixedStmt:
                        this.VisitVariableDeclaration(fixedStmt.Declaration, ref state);
                        this.VisitStatement(fixedStmt.Statement, ref state);
                        break;

                    case CheckedStatementSyntax checkedStmt:
                        this.VisitStatement(checkedStmt.Block, ref state);
                        break;

                    case UnsafeStatementSyntax unsafeStmt:
                        this.VisitStatement(unsafeStmt.Block, ref state);
                        break;

                    case YieldStatementSyntax yieldStmt:
                        if (yieldStmt.Expression != null)
                        {
                            this.VisitExpression(yieldStmt.Expression, ref state);
                        }
                        break;
                }
            }

            private delegate void RefStateAction(ref FlowState state);

            private void VisitLoop(
                ref FlowState state,
                RefStateAction? evalHeader,
                RefStateAction evalBody,
                RefStateAction? evalStep,
                bool conditionAlwaysTrue,
                bool isDoWhile)
            {
                FlowState curInitial = state;
                curInitial.Reachable = true;

                LoopOrSwitchContext RunPass(FlowState initial, out FlowState exitCandidate, out FlowState nextIterState)
                {
                    var loopCtx = new LoopOrSwitchContext(isLoop: true);
                    this.breakStack.Push(loopCtx);
                    FlowState iterState = initial;
                    iterState.Reachable = true;

                    if (!isDoWhile)
                    {
                        evalHeader?.Invoke(ref iterState);
                        exitCandidate = conditionAlwaysTrue ? FlowState.Unreachable : iterState;
                        evalBody(ref iterState);
                        iterState = FlowState.Join(iterState, loopCtx.ContinueState);
                        if (iterState.Reachable)
                        {
                            evalStep?.Invoke(ref iterState);
                        }
                        nextIterState = iterState.Reachable ? FlowState.Join(initial, iterState) : initial;
                    }
                    else
                    {
                        evalBody(ref iterState);
                        iterState = FlowState.Join(iterState, loopCtx.ContinueState);
                        if (iterState.Reachable)
                        {
                            evalHeader?.Invoke(ref iterState);
                        }
                        exitCandidate = (!conditionAlwaysTrue && iterState.Reachable) ? iterState : FlowState.Unreachable;
                        nextIterState = iterState.Reachable ? FlowState.Join(initial, iterState) : initial;
                    }

                    this.breakStack.Pop();
                    return loopCtx;
                }

                LoopOrSwitchContext pass1Ctx = RunPass(curInitial, out FlowState exitState, out FlowState nextIterState);
                FlowState breakState = pass1Ctx.BreakState;

                for (int pass = 0; pass < 3; pass++)
                {
                    bool newThisTaint = nextIterState.Tainted && !curInitial.Tainted;
                    bool newLocalTaint = !nextIterState.TaintedLocals.IsSubsetOf(curInitial.TaintedLocals);
                    if (!newThisTaint && !newLocalTaint)
                    {
                        break;
                    }

                    curInitial = nextIterState;
                    curInitial.Reachable = true;
                    LoopOrSwitchContext nextCtx = RunPass(curInitial, out FlowState passExit, out nextIterState);
                    exitState = FlowState.Join(exitState, passExit);
                    breakState = FlowState.Join(breakState, nextCtx.BreakState);
                }

                exitState = FlowState.Join(exitState, breakState);
                state = exitState;
            }

            private void VisitVariableDeclaration(VariableDeclarationSyntax declaration, ref FlowState state)
            {
                foreach (VariableDeclaratorSyntax variable in declaration.Variables)
                {
                    if (variable.Initializer != null)
                    {
                        this.VisitExpression(variable.Initializer.Value, ref state);
                    }

                    if (this.semanticModel.GetDeclaredSymbol(variable) is ILocalSymbol local
                        && this.IsBareEntityVariable(local))
                    {
                        this.MarkLocalFresh(local, ref state);
                    }
                }
            }

            private void VisitExpression(ExpressionSyntax expression, ref FlowState state)
            {
                if (expression is AnonymousFunctionExpressionSyntax
                    or TypeOfExpressionSyntax
                    or DefaultExpressionSyntax
                    or SizeOfExpressionSyntax)
                {
                    return;
                }

                switch (expression)
                {
                    case AwaitExpressionSyntax awaitExpr:
                        // The awaited operand is evaluated before suspension; taint begins after await resumes.
                        this.VisitExpression(awaitExpr.Expression, ref state);
                        this.MarkTainted(ref state);
                        break;

                    case ThisExpressionSyntax thisExpr:
                        if (this.containingEntityType != null && state.Tainted)
                        {
                            this.Report(thisExpr, "this");
                        }
                        break;

                    case BaseExpressionSyntax baseExpr:
                        if (this.containingEntityType != null && state.Tainted)
                        {
                            this.Report(baseExpr, "base");
                        }
                        break;

                    case SimpleNameSyntax simpleName:
                        this.CheckSimpleNameAccess(simpleName, state);
                        break;

                    case MemberAccessExpressionSyntax memberAccess:
                        this.VisitExpression(memberAccess.Expression, ref state);
                        break;

                    case ConditionalAccessExpressionSyntax conditionalAccess:
                        this.VisitExpression(conditionalAccess.Expression, ref state);
                        this.VisitExpression(conditionalAccess.WhenNotNull, ref state);
                        break;

                    case MemberBindingExpressionSyntax:
                        // Member accessed on conditional receiver, not an implicit this/self access.
                        break;

                    case IsPatternExpressionSyntax isPattern:
                        this.VisitExpression(isPattern.Expression, ref state);
                        this.MarkPatternLocalsFresh(isPattern.Pattern, ref state);
                        break;

                    case AssignmentExpressionSyntax assign:
                        if (assign.Parent is InitializerExpressionSyntax)
                        {
                            this.VisitExpression(assign.Right, ref state);
                            break;
                        }

                        if (this.selfParameter != null && this.IsSelfEntityRefReassignment(assign))
                        {
                            this.VisitExpression(assign.Right, ref state);
                            state.Tainted = false;
                            break;
                        }

                        if (assign.IsKind(SyntaxKind.SimpleAssignmentExpression)
                            && assign.Left is IdentifierNameSyntax leftId
                            && this.semanticModel.GetSymbolInfo(leftId).Symbol is ISymbol leftSymbol
                            && this.IsBareEntityVariable(leftSymbol))
                        {
                            this.VisitExpression(assign.Right, ref state);
                            this.MarkLocalFresh(leftSymbol, ref state);
                            break;
                        }

                        if (ContainsAwaitInCurrentFunction(assign.Left))
                        {
                            this.VisitExpression(assign.Left, ref state);
                            this.VisitExpression(assign.Right, ref state);
                        }
                        else
                        {
                            this.VisitExpression(assign.Right, ref state);
                            this.VisitExpression(assign.Left, ref state);
                        }
                        break;

                    case InvocationExpressionSyntax invocation:
                        if (this.IsNameOfInvocation(invocation))
                        {
                            break;
                        }

                        this.VisitExpression(invocation.Expression, ref state);
                        FlowState stateBeforeArgs = state;
                        List<ISymbol>? outBareEntities = this.VisitArgumentList(invocation.ArgumentList, ref state);

                        // e.g. this.Apply(await LoadAsync()) or scene.Apply(await LoadAsync()):
                        // receiver was evaluated before await, but invocation executes after await resumes.
                        this.CheckDirectInvocationTargetAfterAwait(invocation.Expression, stateBeforeArgs, state);

                        if (outBareEntities != null)
                        {
                            for (int i = 0; i < outBareEntities.Count; i++)
                            {
                                this.MarkLocalFresh(outBareEntities[i], ref state);
                            }
                        }
                        break;

                    case BaseObjectCreationExpressionSyntax objectCreation:
                    {
                        List<ISymbol>? outCtorEntities = objectCreation.ArgumentList != null
                            ? this.VisitArgumentList(objectCreation.ArgumentList, ref state)
                            : null;
                        if (objectCreation.Initializer != null)
                        {
                            this.VisitExpression(objectCreation.Initializer, ref state);
                        }
                        if (outCtorEntities != null)
                        {
                            for (int i = 0; i < outCtorEntities.Count; i++)
                            {
                                this.MarkLocalFresh(outCtorEntities[i], ref state);
                            }
                        }
                        break;
                    }

                    case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression)
                        || binary.IsKind(SyntaxKind.LogicalOrExpression)
                        || binary.IsKind(SyntaxKind.CoalesceExpression):
                    {
                        this.VisitExpression(binary.Left, ref state);
                        FlowState rightState = state;
                        this.VisitExpression(binary.Right, ref rightState);
                        state = FlowState.Join(state, rightState);
                        break;
                    }

                    case ConditionalExpressionSyntax cond:
                    {
                        this.VisitExpression(cond.Condition, ref state);
                        FlowState trueState = state;
                        this.VisitExpression(cond.WhenTrue, ref trueState);
                        FlowState falseState = state;
                        this.VisitExpression(cond.WhenFalse, ref falseState);
                        state = FlowState.Join(trueState, falseState);
                        break;
                    }

                    case SwitchExpressionSyntax switchExpr:
                    {
                        this.VisitExpression(switchExpr.GoverningExpression, ref state);
                        FlowState mergedArms = FlowState.Unreachable;
                        foreach (SwitchExpressionArmSyntax arm in switchExpr.Arms)
                        {
                            FlowState armState = state;
                            this.MarkPatternLocalsFresh(arm.Pattern, ref armState);
                            if (arm.WhenClause != null)
                            {
                                this.VisitExpression(arm.WhenClause.Condition, ref armState);
                            }
                            this.VisitExpression(arm.Expression, ref armState);
                            mergedArms = FlowState.Join(mergedArms, armState);
                        }
                        if (mergedArms.Reachable)
                        {
                            state = mergedArms;
                        }
                        break;
                    }

                    default:
                        this.VisitDescendantExpressions(expression, ref state);
                        break;
                }
            }

            private List<ISymbol>? VisitArgumentList(ArgumentListSyntax argumentList, ref FlowState state)
            {
                List<ISymbol>? outBareEntities = null;
                foreach (ArgumentSyntax arg in argumentList.Arguments)
                {
                    if (arg.RefKindKeyword.IsKind(SyntaxKind.OutKeyword))
                    {
                        if (arg.Expression is IdentifierNameSyntax outId
                            && this.semanticModel.GetSymbolInfo(outId).Symbol is ISymbol outSym
                            && this.IsBareEntityVariable(outSym))
                        {
                            outBareEntities ??= new List<ISymbol>();
                            outBareEntities.Add(outSym);
                            continue;
                        }

                        if (arg.Expression is DeclarationExpressionSyntax declExpr)
                        {
                            foreach (SingleVariableDesignationSyntax d in declExpr.Designation.DescendantNodesAndSelf().OfType<SingleVariableDesignationSyntax>())
                            {
                                if (this.semanticModel.GetDeclaredSymbol(d) is ILocalSymbol outLocal
                                    && this.IsBareEntityVariable(outLocal))
                                {
                                    outBareEntities ??= new List<ISymbol>();
                                    outBareEntities.Add(outLocal);
                                }
                            }
                            continue;
                        }
                    }

                    this.VisitExpression(arg.Expression, ref state);
                }

                return outBareEntities;
            }

            private void VisitDescendantExpressions(SyntaxNode node, ref FlowState state)
            {
                foreach (SyntaxNode child in node.ChildNodes())
                {
                    if (child is TypeSyntax && !(child is IdentifierNameSyntax && node is ExpressionSyntax && IsValuePosition(child, node)))
                    {
                        continue;
                    }

                    if (child is ExpressionSyntax childExpr)
                    {
                        this.VisitExpression(childExpr, ref state);
                    }
                    else if (!IsNestedFunctionBoundary(child))
                    {
                        this.VisitDescendantExpressions(child, ref state);
                    }
                }
            }

            private static bool IsValuePosition(SyntaxNode child, SyntaxNode parent)
            {
                return parent switch
                {
                    CastExpressionSyntax cast => cast.Expression == child,
                    BinaryExpressionSyntax bin => bin.Left == child || (bin.Right == child && !bin.IsKind(SyntaxKind.AsExpression) && !bin.IsKind(SyntaxKind.IsExpression)),
                    IsPatternExpressionSyntax isPat => isPat.Expression == child,
                    ObjectCreationExpressionSyntax => false,
                    ArrayCreationExpressionSyntax => false,
                    StackAllocArrayCreationExpressionSyntax => false,
                    _ => true,
                };
            }

            private void CheckSimpleNameAccess(SimpleNameSyntax nameSyntax, FlowState state)
            {
                if (!state.Tainted && state.TaintedLocals.IsEmpty)
                {
                    return;
                }

                if (nameSyntax.Parent is NameColonSyntax
                    or QualifiedNameSyntax
                    or AliasQualifiedNameSyntax
                    or MemberBindingExpressionSyntax)
                {
                    return;
                }

                if (nameSyntax.Parent is MemberAccessExpressionSyntax ma && ma.Name == nameSyntax)
                {
                    return;
                }

                SymbolInfo symbolInfo = this.semanticModel.GetSymbolInfo(nameSyntax);
                ISymbol? symbol = symbolInfo.Symbol ?? symbolInfo.CandidateSymbols.FirstOrDefault();
                if (symbol == null)
                {
                    return;
                }

                if (this.selfParameter != null && SymbolEqualityComparer.Default.Equals(symbol, this.selfParameter))
                {
                    if (state.Tainted)
                    {
                        this.Report(nameSyntax, this.selfParameter.Name);
                    }
                    return;
                }

                if (state.Tainted && this.containingEntityType != null && this.IsImplicitThisInstanceMember(symbol))
                {
                    this.Report(nameSyntax, $"this.{nameSyntax.Identifier.Text}");
                    return;
                }

                if (state.TaintedLocals.Contains(symbol) && !this.IsSafeTaintedBareEntityUse(nameSyntax))
                {
                    this.Report(nameSyntax, symbol.Name, symbol.Name);
                }
            }

            private bool IsSafeTaintedBareEntityUse(SimpleNameSyntax nameSyntax)
            {
                SyntaxNode expr = nameSyntax;
                while (expr.Parent is ParenthesizedExpressionSyntax paren)
                {
                    expr = paren;
                }

                SyntaxNode? parent = expr.Parent;
                if (parent is BinaryExpressionSyntax bin
                    && (bin.IsKind(SyntaxKind.EqualsExpression) || bin.IsKind(SyntaxKind.NotEqualsExpression)))
                {
                    ExpressionSyntax other = bin.Left == expr ? bin.Right : bin.Left;
                    if (IsNullOrDefaultLiteral(other))
                    {
                        ISymbol? opSymbol = this.semanticModel.GetSymbolInfo(bin).Symbol;
                        if (opSymbol is not IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator })
                        {
                            return true;
                        }
                    }
                }

                if (parent is IsPatternExpressionSyntax isPat && isPat.Expression == expr)
                {
                    if (IsNullCheckPattern(isPat.Pattern))
                    {
                        return true;
                    }
                }

                if (parent is ArgumentSyntax arg && arg.Expression == expr)
                {
                    return this.IsSafeBareEntityArgument(arg);
                }

                return false;
            }

            private bool IsSafeBareEntityArgument(ArgumentSyntax arg)
            {
                if (arg.Parent is not ArgumentListSyntax argList)
                {
                    return false;
                }

                SyntaxNode? callNode = argList.Parent;
                if (callNode == null)
                {
                    return false;
                }

                SymbolInfo info = this.semanticModel.GetSymbolInfo(callNode);
                IMethodSymbol? method = info.Symbol as IMethodSymbol
                    ?? info.CandidateSymbols.OfType<IMethodSymbol>().FirstOrDefault();
                if (method == null)
                {
                    return false;
                }

                if (method.Name == "ReferenceEquals"
                    && method.ContainingType?.SpecialType == SpecialType.System_Object)
                {
                    return true;
                }

                IParameterSymbol? targetParam = ResolveArgumentParameter(method, argList, arg);
                return targetParam != null && IsEntityRefType(targetParam.Type);
            }

            private static IParameterSymbol? ResolveArgumentParameter(
                IMethodSymbol method,
                ArgumentListSyntax argList,
                ArgumentSyntax arg)
            {
                ImmutableArray<IParameterSymbol> parameters = method.Parameters;
                if (parameters.IsEmpty)
                {
                    return null;
                }

                if (arg.NameColon != null)
                {
                    string argName = arg.NameColon.Name.Identifier.ValueText;
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        if (parameters[i].Name == argName)
                        {
                            return parameters[i];
                        }
                    }
                    return null;
                }

                int index = argList.Arguments.IndexOf(arg);
                if (index < 0)
                {
                    return null;
                }

                if (index < parameters.Length)
                {
                    return parameters[index];
                }

                IParameterSymbol last = parameters[parameters.Length - 1];
                return last.IsParams ? last : null;
            }

            private static bool IsNullOrDefaultLiteral(ExpressionSyntax expr)
            {
                while (expr is ParenthesizedExpressionSyntax paren)
                {
                    expr = paren.Expression;
                }

                return expr is LiteralExpressionSyntax lit
                    && (lit.IsKind(SyntaxKind.NullLiteralExpression) || lit.IsKind(SyntaxKind.DefaultLiteralExpression))
                    || expr is DefaultExpressionSyntax;
            }

            private static bool IsNullCheckPattern(PatternSyntax pattern)
            {
                if (pattern is ConstantPatternSyntax constant)
                {
                    return IsNullOrDefaultLiteral(constant.Expression);
                }

                if (pattern is UnaryPatternSyntax unary && unary.OperatorToken.IsKind(SyntaxKind.NotKeyword))
                {
                    return unary.Pattern is ConstantPatternSyntax inner && IsNullOrDefaultLiteral(inner.Expression);
                }

                return false;
            }

            private void CheckDirectInvocationTargetAfterAwait(
                ExpressionSyntax callee,
                FlowState stateBeforeArgs,
                FlowState stateAfterArgs)
            {
                if (!stateBeforeArgs.Tainted && stateAfterArgs.Tainted)
                {
                    if (this.containingEntityType != null)
                    {
                        if (callee is MemberAccessExpressionSyntax ma && ma.Expression is ThisExpressionSyntax or BaseExpressionSyntax)
                        {
                            this.Report(ma.Expression, ma.Expression.ToString());
                            return;
                        }

                        if (callee is SimpleNameSyntax simpleName)
                        {
                            SymbolInfo symbolInfo = this.semanticModel.GetSymbolInfo(simpleName);
                            ISymbol? symbol = symbolInfo.Symbol ?? symbolInfo.CandidateSymbols.FirstOrDefault();
                            if (symbol != null && this.IsImplicitThisInstanceMember(symbol))
                            {
                                this.Report(simpleName, $"this.{simpleName.Identifier.Text}");
                                return;
                            }
                        }
                    }
                    else if (this.selfParameter != null)
                    {
                        if (callee is MemberAccessExpressionSyntax ma && ma.Expression is IdentifierNameSyntax id)
                        {
                            ISymbol? sym = this.semanticModel.GetSymbolInfo(id).Symbol;
                            if (SymbolEqualityComparer.Default.Equals(sym, this.selfParameter))
                            {
                                this.Report(id, this.selfParameter.Name);
                                return;
                            }
                        }
                    }
                }

                if (callee is MemberAccessExpressionSyntax targetMa && targetMa.Expression is IdentifierNameSyntax targetId)
                {
                    ISymbol? sym = this.semanticModel.GetSymbolInfo(targetId).Symbol;
                    if (sym != null
                        && !stateBeforeArgs.TaintedLocals.Contains(sym)
                        && stateAfterArgs.TaintedLocals.Contains(sym))
                    {
                        this.Report(targetId, sym.Name, sym.Name);
                    }
                }
            }

            private bool IsBareEntityVariable(ISymbol? symbol)
            {
                if (symbol == null)
                {
                    return false;
                }

                if (symbol is ILocalSymbol local)
                {
                    return IsBareEntityType(local.Type);
                }

                if (symbol is IParameterSymbol param)
                {
                    if (this.selfParameter != null && SymbolEqualityComparer.Default.Equals(param, this.selfParameter))
                    {
                        return false;
                    }

                    return IsBareEntityType(param.Type);
                }

                return false;
            }

            private bool IsImplicitThisInstanceMember(ISymbol symbol)
            {
                if (this.containingEntityType == null || symbol.IsStatic || symbol.ContainingType == null)
                {
                    return false;
                }

                if (symbol is IMethodSymbol method)
                {
                    if (method.MethodKind is MethodKind.LocalFunction or MethodKind.AnonymousFunction or MethodKind.Constructor)
                    {
                        return false;
                    }

                    return IsTypeOrBaseType(this.containingEntityType, method.ContainingType);
                }

                if (symbol is IFieldSymbol or IPropertySymbol or IEventSymbol)
                {
                    return IsTypeOrBaseType(this.containingEntityType, symbol.ContainingType);
                }

                return false;
            }

            private bool IsSelfEntityRefReassignment(AssignmentExpressionSyntax assign)
            {
                if (!assign.IsKind(SyntaxKind.SimpleAssignmentExpression))
                {
                    return false;
                }

                if (assign.Left is not IdentifierNameSyntax leftId)
                {
                    return false;
                }

                ISymbol? leftSymbol = this.semanticModel.GetSymbolInfo(leftId).Symbol;
                if (!SymbolEqualityComparer.Default.Equals(leftSymbol, this.selfParameter))
                {
                    return false;
                }

                return this.IsEntityRefExpression(assign.Right);
            }

            private bool IsEntityRefExpression(ExpressionSyntax expr)
            {
                while (expr is ParenthesizedExpressionSyntax paren)
                {
                    expr = paren.Expression;
                }

                if (expr is CastExpressionSyntax cast)
                {
                    return this.IsEntityRefExpression(cast.Expression);
                }

                ITypeSymbol? type = this.semanticModel.GetTypeInfo(expr).Type;
                return IsEntityRefType(type);
            }

            private bool IsNameOfInvocation(InvocationExpressionSyntax invocation)
            {
                if (invocation.Expression is IdentifierNameSyntax id && id.Identifier.Text == "nameof")
                {
                    return this.semanticModel.GetSymbolInfo(invocation).Symbol == null;
                }

                return false;
            }

            private static bool IsLiteralTrue(ExpressionSyntax expression)
            {
                return expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.TrueLiteralExpression);
            }
        }
    }
}
