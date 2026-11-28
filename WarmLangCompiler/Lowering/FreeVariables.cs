using System.Collections.Immutable;
using WarmLangAST.Typed;
using WarmLangAST.Typed.Utility;
using WarmLangAST.Typs;
using WarmLangCompiler.Typed.Lower;

namespace WarmLangCompiler.Lowering;

public record FreeVarsResult(ImmutableHashSet<Variable> FreeVariables, ImmutableHashSet<TParameter> FreeTypeVariables)
{
    public static implicit operator FreeVarsResult((ImmutableHashSet<Variable> FreeVariables, ImmutableHashSet<TParameter> FreeTypeVariables) value)
    => new(value.FreeVariables, value.FreeTypeVariables);
}

/** The point is that a local function may use variables and/or type parameters from the enclosing function, 
* so we need to find these and add them to the lifted function. ...
*/
public class FreeVariables(Func<Function, TypedBlockStatement> bodyOf) : ITypedVisitor<FreeVarsResult>
{
    public FreeVarsResult Of(TypedStatement statement) => statement.Accept(this);

    public FreeVarsResult Of(IEnumerable<TParameter> typParams, IEnumerable<Parameter> @params, TypedStatement statement)
    {
        var (fv, fp) = statement.Accept(this);
        fv = fv.Except(@params);
        fp = fp.Except(typParams);
        return (fv, fp);
    }
    
    public FreeVarsResult FreeVarsAccess(TypedAccess acc)
    {
        switch (acc)
        {
            case TypedNameAccess n when n.Var.Type is TParameter p:
                return ([n.Var], [p]);
            case TypedNameAccess n:
                return ([n.Var], []);
            case TypedSubscriptAccess sub:
                {
                    var (fv1, fp1) = FreeVarsAccess(sub.Target);
                    var (fv2, fp2) = sub.Index.Accept(this);
                    return (fv1.Union(fv2), fp1.Union(fp2));
                }
            case TypedExprAccess expr:
                return expr.Expression.Accept(this);
            case TypedMemberAccess memberAcc:
                return FreeVarsAccess(memberAcc.Target);
            case TypedFuncAccess:
            case TypedStaticAccess:
            case TypedPredefinedTypeAccess:
                return ([], []);
            default:
                throw new NotImplementedException($"FreeVarsAccess not implemented for {acc.GetType().Name}");
        }
    }

    public FreeVarsResult VisitTypedAccessExpression(TypedAccessExpression accessExpr)
    {
        return FreeVarsAccess(accessExpr.Access);
    }

    public FreeVarsResult VisitTypedAssignmentExpression(TypedAssignmentExpression expr)
    {
        var (fv1, fp1) = expr.RightHandSide.Accept(this);
        var (fv2, fp2) = FreeVarsAccess(expr.Access);
        return (fv1.Union(fv2), fp1.Union(fp2));
    }

    public FreeVarsResult VisitTypedBinaryExpression(TypedBinaryExpression binaryExpr)
    {
        var (fv1, fp1) = binaryExpr.Left.Accept(this);
        var (fv2, fp2) = binaryExpr.Right.Accept(this);
        return (fv1.Union(fv2), fp1.Union(fp2));
    }

    public FreeVarsResult VisitTypedBlockStatement(TypedBlockStatement block)
    {
        var freeVars = new HashSet<Variable>();
        var freeTypeVars = new HashSet<TParameter>();
        foreach (var stmnt in block.Statements)
        {
            var (fv, fp) = stmnt.Accept(this);
            freeVars.UnionWith(fv);
            freeTypeVars.UnionWith(fp);
        }
        return (freeVars.ToImmutableHashSet(), freeTypeVars.ToImmutableHashSet());
    }

    public FreeVarsResult VisitTypedCallExpression(TypedCallExpression callExpr)
    {
        var (fv1, fp1) = FreeVarsAccess(callExpr.Target);
        var freeVars = new HashSet<Variable>(fv1);
        var freeTypeVars = new HashSet<TParameter>(fp1);

        foreach (var arg in callExpr.Arguments)
        {
            var (fv, fp) = arg.Accept(this);
            freeVars.UnionWith(fv);
            freeTypeVars.UnionWith(fp);
        }

        return (freeVars.ToImmutableHashSet(), freeTypeVars.ToImmutableHashSet());
    }

    public FreeVarsResult VisitTypedConditionalGoto(TypedConditionalGoto conditionalGotoStmt)
    {
        return conditionalGotoStmt.Condition.Accept(this);
    }

    public FreeVarsResult VisitTypedConstantExpression(TypedConstantExpression typedConstantExpression) => ([], []);

    public FreeVarsResult VisitTypedErrorExpression(TypedErrorExpression errorExpr) => ([], []);

    public FreeVarsResult VisitTypedErrorStatement(TypedErrorStatement errorStmt) => ([], []);

    public FreeVarsResult VisitTypedExprStatement(TypedExprStatement expression)
    {
        return expression.Expression.Accept(this);
    }

    public FreeVarsResult VisitTypedFunctionDeclaration(TypedFunctionDeclaration funcDecl)
    {
        var (fv, fp) = bodyOf(funcDecl.Func).Accept(this);

        fv = fv.Except(funcDecl.Func.Parameters);
        fp = fp.Except(funcDecl.Func.TypeParameters);

        return (fv, fp);
    }

        public FreeVarsResult VisitTypedLambdaExpression(TypedLambdaExpression lambda)
    {
        throw new NotImplementedException("No free variables for lambda (yet)");
    }


    public FreeVarsResult VisitTypedFuncTypeApplication(TypedFuncTypeApplication funcTypeApp)
    {
        var (fv, fp) = FreeVarsAccess(funcTypeApp.Access);
        return (fv, fp.Union(funcTypeApp.Specialized.TypeParameters));
    }

    public FreeVarsResult VisitTypedGoto(TypedGoto gotoStmt) => ([], []);

    public FreeVarsResult VisitTypedIfStatement(TypedIfStatement ifStmt)
    {
        var (fv1, fp1) = ifStmt.Condition.Accept(this);
        var (fv2, fp2) = ifStmt.Then.Accept(this);
        var (fv3, fp3) = ifStmt.Else?.Accept(this) ?? ([], []);

        return (fv1.Union(fv2).Union(fv3), fp1.Union(fp2).Union(fp3));
    }

    public ImmutableHashSet<TParameter> FreeVarsOfTyp(Typ typ)
    {
        return typ switch
        {
            TApp tapp => tapp.TypeArguments.OfType<TParameter>().ToImmutableHashSet(),
            TFun f => [ ..FreeVarsOfTyp(f.ReturnType), ..f.ParameterTypes.SelectMany(FreeVarsOfTyp) ],
            TParameter p => [p],
            //This assumes every TName has been checked
            _ => [],
        };
    }

    public FreeVarsResult VisitTypedLabel(TypedLabel labelStmt) => ([], []);
    public FreeVarsResult VisitTypedListInitExpression(TypedListExpression listInitExpr)
    {
        var freeVars = new HashSet<Variable>();
        var freeTypeVars = new HashSet<TParameter>(FreeVarsOfTyp(listInitExpr.Type));

        foreach (var elem in listInitExpr.Expressions)
        {
            var (fv, fp) = elem.Accept(this);
            freeVars.UnionWith(fv);
            freeTypeVars.UnionWith(fp);
        }

        return (freeVars.ToImmutableHashSet(), freeTypeVars.ToImmutableHashSet());
    }

    public FreeVarsResult VisitTypedObjectInitExpression(TypedObjectInitExpression init)
    {
        var freeVars = new HashSet<Variable>();
        var freeTypeVars = new HashSet<TParameter>(FreeVarsOfTyp(init.Type));

        foreach (var (_, value) in init.InitializedMembers)
        {
            var (fv, fp) = value.Accept(this);
            freeVars.UnionWith(fv);
            freeTypeVars.UnionWith(fp);
        }

        return (freeVars.ToImmutableHashSet(), freeTypeVars.ToImmutableHashSet());
    }

    public FreeVarsResult VisitTypedReturnStatement(TypedReturnStatement returnStmt)
    {
        if (returnStmt.Expression is null)
            return ([], []);
        return returnStmt.Expression.Accept(this);
    }

    public FreeVarsResult VisitTypedTypeConversionExpression(TypedTypeConversionExpression conv)
    {
        var (fv, fp) = conv.Expression.Accept(this);
        return (fv, fp.Union(FreeVarsOfTyp(conv.Type)));
    }

    public FreeVarsResult VisitTypedUnaryExpression(TypedUnaryExpression unaryExpr)
    {
        return unaryExpr.Operand.Accept(this);
    }

    public FreeVarsResult VisitTypedVarDeclaration(TypedVarDeclaration varDecl)
    {
        var (fv, fp) = varDecl.RightHandSide.Accept(this);
        fp = fp.Union(FreeVarsOfTyp(varDecl.Type));
        fv = fv.Except([varDecl.Symbol]);
        return (fv, fp);
    }

    public FreeVarsResult VisitTypedWhileStatement(TypedWhileStatement @while)
    {
        var (fv1, fp1) = @while.Condition.Accept(this);
        var (fv2, fp2) = @while.Body.Accept(this);
        var fv = new HashSet<Variable>(fv1.Union(fv2));
        var fp = new HashSet<TParameter>(fp1.Union(fp2));
        foreach (var c in @while.Continue)
        {
            var (fvC, fpC) = c.Accept(this);
            fv.UnionWith(fvC);
            fp.UnionWith(fpC);
        }
        return (fv.ToImmutableHashSet(), fp.ToImmutableHashSet());
    }

    public FreeVarsResult VisitTypedNoop(TypedNoop noopStmt) => ([], []);

    public FreeVarsResult VisitTypedMethodCall(TypedMethodCall mCall)
    {
        var (fv1, fp1) = FreeVarsAccess(mCall.Target);
        var freeVars = new HashSet<Variable>(fv1);
        var freeTypeVars = new HashSet<TParameter>(fp1);

        foreach (var arg in mCall.Arguments)
        {
            var (fv, fp) = arg.Accept(this);
            freeVars.UnionWith(fv);
            freeTypeVars.UnionWith(fp);
        }

        return (freeVars.ToImmutableHashSet(), freeTypeVars.ToImmutableHashSet());
    }
}