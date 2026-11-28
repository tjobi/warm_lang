using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using WarmLangAST;
using WarmLangAST.Parsed;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using WarmLangUtility;
using WarmLangUtility.ErrorReporting;

namespace WarmLangCompiler.Lowering;

using FunReplaceEnv = Dictionary<Function, (LocalVariable ClosureVar, MemberFunc InvokeMember)>;

public record ReplaceEnv(FunReplaceEnv FunReplacements, Dictionary<Variable, TypedAccess> VarReplacements)
{
    public ReplaceEnv() : this([], []) { }

    public bool TryAdd(Function fun, (LocalVariable ClosureVar, MemberFunc InvokeMember) replacement)
    {
        return FunReplacements.TryAdd(fun, replacement);
    }

    public bool TryAdd(Variable var, TypedAccess replacement)
    {
        return VarReplacements.TryAdd(var, replacement);
    }

    public bool TryGetValue(Function fun, [NotNullWhen(true)] out (LocalVariable ClosureVar, MemberFunc InvokeMember) replacement)
    {
        return FunReplacements.TryGetValue(fun, out replacement);
    }

    public bool TryGetValue(Variable var, [NotNullWhen(true)] out TypedAccess? replacement)
    {
        return VarReplacements.TryGetValue(var, out replacement);
    }
}

public sealed partial class EliminateLocalFunctions(ErrorWarrningBag diag, ILogger logger, TypedProgram program)
{
    private ErrorWarrningBag Diag { get; } = diag;
    private ILogger Logger { get; } = logger;
    private readonly FreeVariables freeVars = new(f => program.Functions[f]);
    private readonly Dictionary<Function, TypedBlockStatement> funcs = program.Functions.ToDictionary();
    private readonly HashSet<Function> toRemove = [];
    private readonly IMutableTypeContext ctx = program.TypeContext.CloneMutable();

    private int liftedCounter = 0;
    private int closureCounter = 0;

    public TypedProgram RewriteProgram()
    {
        foreach (var (f, body) in program.Functions)
            funcs[f] = RewriteBlock(body, new ReplaceEnv());

        foreach (var f in toRemove) funcs.Remove(f);
        
        return new TypedProgram(program.Main, funcs.ToImmutableDictionary(), program.GlobalVariables, ctx);
    }

    private TypedStatement RewriteStatement(TypedStatement statement, ReplaceEnv replacements)
    {
        return statement switch
        {
            TypedBlockStatement block => RewriteBlock(block, replacements),
            TypedVarDeclaration decl => RewriteVarDeclaration(decl, replacements),
            TypedFunctionDeclaration fd => RewriteLocalFunctionDelcaration(fd, replacements),
            TypedIfStatement ifStmt => RewriteIfStatement(ifStmt, replacements),
            TypedWhileStatement whileStmt => RewriteWhileStatement(whileStmt, replacements),
            TypedReturnStatement ret => RewriteReturn(ret, replacements),
            TypedExprStatement expr => RewriteExprStatement(expr, replacements),
            _ => statement,
        };
    }

    private TypedStatement RewriteWhileStatement(TypedWhileStatement whileStmt, ReplaceEnv replacements)
    {
        var cond = RewriteExpression(whileStmt.Condition, replacements);
        var body = RewriteStatement(whileStmt.Body, replacements);
        var last = whileStmt.Continue.Select(c => RewriteExpression(c, replacements)).ToImmutableArray();
        if (cond == whileStmt.Condition && body == whileStmt.Body)
            return whileStmt;
        return new TypedWhileStatement(whileStmt.Node, cond, body, last);
    }

    private TypedStatement RewriteIfStatement(TypedIfStatement ifStmt, ReplaceEnv replacements)
    {
        var cond = RewriteExpression(ifStmt.Condition, replacements);
        var then = RewriteStatement(ifStmt.Then, replacements);
        var els = ifStmt.Else is {} @else ? RewriteStatement(@else, replacements) : null;
        if (cond == ifStmt.Condition && then == ifStmt.Then && els == ifStmt.Else)
            return ifStmt;
        return new TypedIfStatement(ifStmt.Node, cond, then, els);
    }

    private TypedStatement RewriteReturn(TypedReturnStatement ret, ReplaceEnv replacements)
    {
        if (ret.Expression is null)
            return ret;
        var rewrittenExpr = RewriteExpression(ret.Expression, replacements);
        if (rewrittenExpr == ret.Expression)
            return ret;
        return new TypedReturnStatement(ret.Node, rewrittenExpr);
    }

    private TypedStatement RewriteVarDeclaration(TypedVarDeclaration decl, ReplaceEnv replacements)
    {
        var rhs = RewriteExpression(decl.RightHandSide, replacements);
        if (rhs == decl.RightHandSide)
            return decl;
        return new TypedVarDeclaration(decl.Node, decl.Symbol, rhs);
    }

    private TypedBlockStatement RewriteBlock(TypedBlockStatement block, ReplaceEnv replacements)
    {
        var statements = block.Statements.Select(s => RewriteStatement(s, replacements)).ToImmutableArray();
        return new TypedBlockStatement(block.Node, statements);
    }

    private TypedExprStatement RewriteExprStatement(TypedExprStatement expr, ReplaceEnv replacements)
    {
        return new(expr.Node, RewriteExpression(expr.Expression, replacements));
    }


    //TODO:
    //  1. Local functions that are converted to a closure - if the closure requires type parameters, we need to apply these to the invoke 
    //     AND we need to get the correct field value. So if a closure is created a scope with some Free variable T, then we create closure<T>
    //     and then when we read a value say closure.x, we need to make sure that the type of closure.x has the T from the closure type
    //     similarly, we need to remember to apply invoke<T> when called it ... 
    //  2. Local functions with no free variables but free type parameters - fix signature by adding type params and changing each to apply enclosing parameters
    //  3. Check recursive functions, both with and without free variables
    //  4. Sublcasses of 'Function' are hashed entirely on their name ... 
    //     Either fix Function or fix the code here such that a fresh name is created when lifting a function
    //  5. Consider the semantics of captured values ... could do lexical where the original x value is rewritten to be a cell
    //     Where a cell is some 'type #x_cell = { value: int }' then any access to x is rewritten to be an access to the field '#x_cell.value'
    private TypedStatement RewriteLocalFunctionDelcaration(TypedFunctionDeclaration funDecl, ReplaceEnv replacements)
    {
        //Goal is to instead of declaration
        // We leave an object:
        // type closure_1<FreeTypeParemeters> = {
        //    freevariables: ...
        //    T invoke(fun.args) { return lifted_fun.name(this, fun.args) }
        // }
        // and then in the body we 
        //   var fun_name = new closure_1<FreeTypeParameters>(..freevariables);
        // and any use of the function is then just
        //   fun_name.invoke(..fun_args)
        //
        var fun = funDecl.Func;
        var loc = funDecl.Location;
        var body = funcs[fun];
        var (fvs, fps) = freeVars.Of(fun.TypeParameters, fun.Parameters, body);
    
        if (fvs.Count == 0) //no free variables, just a lift is fine ....
        {
            //we need to make sure any free type parameters are also based onto the lifted function
            //  and that they are applied when the function is used ... 
            if (fps.Count > 0) 
                throw new NotImplementedException("Free type parameters are not yet supported for local functions");
            return new TypedNoop(funDecl.Node);
        }
    
        var closureName = $"##closure_{closureCounter++}";
        var closureType = Typ.Name(closureName, loc);
        if (!ctx.TryAddType(closureType, [.. fps]))
            throw new Exception($"Failed to add closure type {closureName} to type context");
        Typ closureAppliedType = fps.Count == 0 ? closureType : Typ.App(closureType, fps, loc);
        var freeVarReads = new List<(MemberField, TypedExpression)>();
        var fvReplacements = new Dictionary<Variable, MemberField>();
        foreach (var fv in fvs)
        {
            //Foreach free variable, create a member on the closure type.
            //  Then to rewrite access to free variable, we create a map from free variable to their member.
            //  Then in order to instantiate the closure, create an access to each fv and remember which field it should replace in 'freeVarReads'.
            var member = new MemberField(LocatableName.Create(fv.Name, loc), fv.Type);
            fvReplacements[fv] = member;
            ctx.TryAddMember(closureType, member);

            //ctx.TryGetMember specializes the field - that might be necessary for reads.
            if (!ctx.TryGetMember(closureAppliedType, member, out var m) || m is not MemberField mf)
                throw new Exception();
            
            var acc = new TypedAccessExpression(new ErrorExpression(loc), new TypedNameAccess(loc.AsLocatable(), fv));
            freeVarReads.Add((mf, acc));
        }
        
        //Replace the existing function with a its lifted version, important to get the type parameters through
        var closureParam = new Parameter(closureName, closureAppliedType, 0, loc);
        var @params = fun.Parameters.Select(p => new Parameter(p.Name, p.Type, p.Position + 1, p.Location));
        var liftedName = $"##lifted_{liftedCounter++}_{fun.Name}";
        var liftedType = Typ.Fun(fun.Type.ReturnType, [closureAppliedType, ..fun.Type.ParameterTypes], loc);
        var lifted = new StaticFunction(
            LocatableName.Create(liftedName, loc),
            [..fps, ..fun.TypeParameters],
            [closureParam, ..@params],   //Add closure, we need to access free vars
            liftedType
        );

        //we need an invoke function that takes original (type) arguments returns same value as the lifted
        var invoke = new Method(
            LocatableName.Create("invoke", loc),
            [..fun.TypeParameters], //should keep the original type parameters, those we add at the call site/access
            fun.Parameters,
            fun.Type,
            closureType
        );
        // body(invoke) = return fun(closure, args);
        var dummyExpr = new ErrorExpression(loc);
        var callArgs = invoke.Parameters.Select(p => new TypedAccessExpression(dummyExpr, new TypedNameAccess(p))).ToImmutableArray();
        var closureAcc = new TypedAccessExpression(dummyExpr, new TypedThisAcccess(dummyExpr, closureType));

        //invoke must call lifted, but if lifted takes type parameters, these must be applied. 
        Function liftedApplied = lifted;
        if (lifted.TypeParameters.Length > 0)
            liftedApplied = new FunctionTypeApp(lifted, [..lifted.TypeParameters], lifted.Parameters, lifted.Type, loc);
        
        var invokeBody = new TypedBlockStatement(funDecl.Node, [new TypedReturnStatement(funDecl.Node,
            new TypedCallExpression(dummyExpr, 
                new TypedFuncAccess(funDecl.Node, liftedApplied), liftedApplied,
                [/* ld_arg0 */closureAcc, ..callArgs],
                fun.ReturnType
            ))
        ]);
        funcs[invoke] = invokeBody;

        var invokeMember = new MemberFunc(invoke);
        ctx.TryAddMember(closureType, invokeMember);
        if (!ctx.TryGetMember(closureAppliedType, invokeMember, out var si) || si is not MemberFunc specInvoke)
            throw new Exception();
        invokeMember = specInvoke;

        //Now replace function decl with a variable declaration of the closure and replace any use of the function with a call to the invoke method of the closure
        var var = new LocalVariable("#" + fun.Name, closureAppliedType, loc);
        var closureVar = new TypedVarDeclaration(funDecl.Node, var, 
            new TypedObjectInitExpression(
                new ErrorExpression(TextLocation.EmptyFile), 
                closureAppliedType,
                [.. freeVarReads]
            )
        );

        //must rewrite body of lifted before adding to replacement incase it is recursive??
        // Also, add free variables to replacements and replace those with member access in body of lifted function
        var closureParamAcc = new TypedNameAccess(dummyExpr, closureParam);
        var bodyReplacementEnv = new ReplaceEnv();
        foreach (var (fv, member) in fvReplacements)
        {
            //TODO: here we just copy the type of the free variable, but if that type is a type parameter, we must substitute... 
            var acc = new TypedMemberAccess(loc.AsLocatable(), closureParamAcc, member, fv.Type);
            bodyReplacementEnv.TryAdd(fv, acc);
        }
        funcs[lifted] = RewriteBlock(body, bodyReplacementEnv);
        
        //TOOD: adding invokemember directly is not enough when there are free type parameters!
        if (!replacements.TryAdd(fun, (var, invokeMember)))
            throw new Exception($"Failed to add replacement for function {fun.Name} to replacement dictionary");
        toRemove.Add(fun);
        return closureVar;
    }

    private TypedExpression RewriteExpression(TypedExpression expression, ReplaceEnv replacements)
    {
        return expression switch
        {
            TypedAccessExpression acc => RewriteAccessExpression(acc, replacements),
            TypedCallExpression call => RewriteCallExpression(call, replacements),
            TypedTypeConversionExpression conv => RewriteTypeConversionExpression(conv, replacements),
            TypedBinaryExpression bin => RewriteBinaryExpression(bin, replacements),
            TypedUnaryExpression un => RewriteUnaryExpression(un, replacements),
            TypedListExpression list => RewriteListExpression(list, replacements),
            TypedObjectInitExpression obj => RewriteObjectInitExpression(obj, replacements),
            TypedAssignmentExpression assign => RewriteAssignmentExpression(assign, replacements),
            TypedFuncTypeApplication app => RewriteFuncTypeApplication(app, replacements),
            TypedLambdaExpression lambda => RewriteLambdaExpression(lambda, replacements),
            TypedErrorExpression or TypedConstantExpression => expression,
            _ => throw new NotImplementedException($"RewriteExpression not implemented for {expression.GetType().Name}"),
        };
    }

    private TypedExpression RewriteLambdaExpression(TypedLambdaExpression lambda, ReplaceEnv replacements)
    {
        throw new NotImplementedException("RewriteLambdaExpression not yet implemented");
    }

    private TypedExpression RewriteFuncTypeApplication(TypedFuncTypeApplication app, ReplaceEnv replacements)
    {
        var func = RewriteAccess(app.Access, replacements);
        if (func == app.Access)
            return app;
        return new TypedFuncTypeApplication(app.Node, func, app.Specialized);
    }

    private TypedExpression RewriteAssignmentExpression(TypedAssignmentExpression assign, ReplaceEnv replacements)
    {
        var lhs = RewriteAccess(assign.Access, replacements);
        var rhs = RewriteExpression(assign.RightHandSide, replacements);
        if (lhs == assign.Access && rhs == assign.RightHandSide)
            return assign;
        return new TypedAssignmentExpression(assign.Node, lhs, rhs);
    }

    private TypedExpression RewriteObjectInitExpression(TypedObjectInitExpression obj, ReplaceEnv replacements)
    {
        var mems = obj.InitializedMembers.Select(m => (m.Field, RewriteExpression(m.Value, replacements))).ToImmutableArray();
        return new TypedObjectInitExpression(obj.Node, obj.Type, mems);
    }

    private TypedExpression RewriteListExpression(TypedListExpression list, ReplaceEnv replacements)
    {
        var elements = list.Expressions.Select(e => RewriteExpression(e, replacements)).ToImmutableArray();
        return new TypedListExpression(list.Node, list.Type, elements);
    }

    private TypedExpression RewriteUnaryExpression(TypedUnaryExpression un, ReplaceEnv replacements)
    {
        var expr = RewriteExpression(un.Operand, replacements);
        if (expr == un.Operand)
            return un;
        return new TypedUnaryExpression(un.Node, un.Operator, expr);
    }

    private TypedExpression RewriteBinaryExpression(TypedBinaryExpression bin, ReplaceEnv replacements)
    {
        var e1 = RewriteExpression(bin.Left, replacements);
        var e2 = RewriteExpression(bin.Right, replacements);
        if (e1 == bin.Left && e2 == bin.Right)
            return bin;
        return new TypedBinaryExpression(bin.Node, e1, bin.Operator, e2);
    }

    private TypedExpression RewriteTypeConversionExpression(TypedTypeConversionExpression conv, ReplaceEnv replacements)
    {
        var expr = RewriteExpression(conv.Expression, replacements);
        if (expr == conv.Expression)
            return conv;
        return new TypedTypeConversionExpression(conv.Node, conv.Type, expr);
    }

    private TypedExpression RewriteCallExpression(TypedCallExpression call, ReplaceEnv replacements)
    {
        var args = call.Arguments.Select(a => RewriteExpression(a, replacements));
        if (call.Function is {} f && replacements.TryGetValue(f, out var r))
        {
            var (closureVar, invoke) = r;
            var closureAcc = new TypedNameAccess(call.Target, closureVar);
            return new TypedMethodCall(call.Node, closureAcc, invoke.Function, [..args]);
        }
        var called = RewriteAccess(call.Target, replacements);
        return new TypedCallExpression(call.Node, called, call.Function, [..args], call.Type);
    }

    private TypedExpression RewriteAccessExpression(TypedAccessExpression acc, ReplaceEnv replacements)
    {
        var rewrittenAccess = RewriteAccess(acc.Access, replacements);
        if (rewrittenAccess == acc.Access)
            return acc;
        return new TypedAccessExpression(acc.Node, rewrittenAccess);
    }

    private TypedAccess RewriteAccess(TypedAccess access, ReplaceEnv replacements)
    {
        switch (access)
        {
            case TypedFuncAccess facc:
                {
                    if (!replacements.TryGetValue(facc.Func, out var replacement))
                        return facc;
                    var closureAcc = new TypedNameAccess(facc, replacement.ClosureVar);
                    return new TypedMemberAccess(facc, closureAcc, replacement.InvokeMember);
                }
            case TypedExprAccess eacc:
                {
                    var rewrittenTarget = RewriteExpression(eacc.Expression, replacements);
                    if (rewrittenTarget == eacc.Expression)
                        return eacc;
                    return new TypedExprAccess(rewrittenTarget);
                }
            case TypedNameAccess nacc:
                {
                    if (!replacements.TryGetValue(nacc.Var, out var replacement))
                        return nacc;
                    return replacement;
                }
            default:
                return access;
        }
    }
}