using WarmLangAST.Typed;
using WarmLangAST.Typs;
using WarmLangAST.Parsed;
using System.Collections.Immutable;
using WarmLangUtility.ErrorReporting;
using WarmLangCompiler.Binding;
using System.Diagnostics.CodeAnalysis;
using WarmLangAST.Parsed.NameAccess;
using WarmLangAST;
using WarmLangCompiler.Builtins;
using WarmLangUtility;

namespace WarmLangCompiler.TypeCheck;

using Scope = Dictionary<string, Variable>;

public sealed class TypeChecker
{
    private readonly TypeContext _context;
    private readonly ErrorWarrningBag _diag;

    private readonly Dictionary<string, Function> _functions = [];
    private readonly Dictionary<Function, BlockStatement> _bodyOf = [];
    private readonly Dictionary<Function, TypedBlockStatement> _typedBodyOf = [];
    private readonly Stack<Function> _functionStack = [];

    private readonly List<Scope> _scope = [[]];
    private Scope Globals => _scope[0];
    private Scope Locals => _scope[^1];
    private IReadOnlyList<Scope> LocalScopes => _scope[1..];

    public TypeChecker(ErrorWarrningBag diag)
    {
        _diag = diag;
        _context = new TypeContext(diag);

        foreach (var fun in BuiltInFunctions.GetBuiltInFunctions())
        {
            _functions[fun.Name] = fun;
            Globals[fun.Name] = fun;
        }
        _context.PrepareBuiltinTypes();
    }

    public TypedProgram TypeCheck(ASTRoot program)
    {
        CheckTypeDeclarations(program.GetChildrenOf<TopLevelTypeDeclaration>());
        CheckFunctionDeclarations(program.GetChildrenOf<TopLevelFuncDeclaration>());
        var globals = CheckGlobalVariableDeclarations(program.GetChildrenOf<TopLevelVarDeclaration>());
        var (main, scriptMain) = CheckMainFunction(program);

        foreach (var (function, body) in _bodyOf)
        {
            //Suppress errors from pushing type parameters this type, we've already reported it once
            using var scopeToken = _context.PushTypeParameters(function.TypeParameters, suppress: true);
            var locals = PushVarScope();
            TypedBlockStatement typedBody;
            {
                _functionStack.Push(function);
                foreach(var param in function.Parameters)
                {
                    if(!locals.TryAdd(param, param))
                        _diag.ReportNameAlreadyDeclared(param);
                }
                typedBody = TypeCheckBlock(body);
            }
            PopVarScope();
            _context.PopTypeParameters(scopeToken);

            _typedBodyOf[function] = typedBody;
        }

        var res = new TypedProgram(
            main ?? scriptMain,
            _typedBodyOf.ToImmutableDictionary(),
            globals,
            _context
        );
        return res;
    }

    private Scope PushVarScope()
    {
        var toAdd = new Scope();
        _scope.Add(toAdd);
        return toAdd;
    }
    private Scope PopVarScope()
    {
        if (_scope.Count == 0)
            throw new Exception("Cannot pop scope when no scopes are active");
        var top = Locals;
        _scope.RemoveAt(_scope.Count - 1);
        return top;
    }

    private bool TryAddLocalVariable(LocatableName name, Variable var)
    {
        if (_scope.Count == 0)
            throw new Exception("Cannot add local variable when no local scope is active");
        var top = Locals;
        if (top.ContainsKey(name))
        {
            _diag.ReportNameAlreadyDeclared(name);
            return false;
        }
        top[name] = var;
        return true;
    }

    private (Function? Main, Function? Script) CheckMainFunction(ASTRoot program)
    {
        var globalStatements = program.GetChildrenOf<TopLevelArbitraryStament>();
        var main = _functions.GetValueOrDefault("main");
        Function? scriptMain = null;
        if (globalStatements.Any())
        {
            if (main is not null)
                _diag.ReportProgramHasBothMainAndTopLevelStatements(main.Location);

            scriptMain = Function.Factory.CreateMain("__wl_script_main");
            var stmnts = globalStatements.Select(s => s.Statement).ToImmutableArray();
            var start = stmnts.First();
            var end = stmnts.Last();
            var body = new BlockStatement(start, stmnts, end);
            _functions[scriptMain.Name] = scriptMain;
            _bodyOf[scriptMain] = body;
        }
        return (main, scriptMain);
    }

    private ImmutableArray<TypedVarDeclaration> CheckGlobalVariableDeclarations(IEnumerable<TopLevelVarDeclaration> decls)
    {
        return [.. decls.Select(d => TypeCheckGlobalVarDecl(d.Declaration))];
    }

    private TypedVarDeclaration TypeCheckGlobalVarDecl(VarDeclaration decl)
    {
        var rhs = TypeCheckExpression(decl.RightHandSide);
        if (decl.Type is null && rhs.Type is TVoid)
            _diag.ReportCannotAssignVoidToImplicitlyTypedVariable(decl.Identifier, rhs.Location);

        var name = decl.Identifier.Name;
        var var = new GlobalVariable(name, rhs.Type, decl.Identifier.Location);
        if (decl.Type is not null)
        {
            var declType = _context.ResolveType(decl.Type);
            rhs = TypeCheckConversion(declType, rhs);

            if (declType is TVoid)
                _diag.ReportTypeVoidIsNotValidHere(declType.Location);
        }

        if (!Globals.TryAdd(name, var))
            _diag.ReportNameAlreadyDeclared(decl.Identifier);

        return new TypedVarDeclaration(decl, var, rhs);
    }

    private TypedExpression TypeCheckConversion(Typ? type, TypedExpression rhs, bool allowExplicit = false)
    {
        if (type is null) return rhs;
        //Any none-value type is implicitly convertible to null
        if (rhs is TypedConstantExpression { Constant: NullConstant} && !_context.IsValueType(type))
            return rhs;

        //TODO: for type inference put a unify here
        if (_context.Equality(type, rhs.Type)) return rhs;

        //No other types are implicitly convertible - but for now some are explicitly convertible
        //  int -> string, int -> bool
        //  bool -> int, bool -> string
        //  string -> int
        //I imagine we can add more by checkign for functions 'toString()' and similar
        var conversion = Conversion.GetConversion(_context, rhs.Type, type);
        if (!conversion.Exists)
        {
            if (!_context.Equality(type, Typ.WithNoLocation.Error) && !_context.Equality(rhs.Type, Typ.WithNoLocation.Error))
            {
                _diag.ReportCannotConvertToType(rhs, type, rhs.Type);
            }
            return new TypedErrorExpression(rhs.Node);
        }
        if (conversion.IsExplicit && !allowExplicit)
        {
            _diag.ReportCannotImplicitlyConvertToType(rhs, type, rhs.Type);
            return new TypedErrorExpression(rhs.Node);
        }
        if (conversion.IsIdentity)
            return rhs;
        return new TypedTypeConversionExpression(rhs.Node, type, rhs);
    }
    private TypedExpression TypeCheckConversion(Typ? type, ExpressionNode rhs, bool allowExplicit = false)
    {
        return TypeCheckConversion(type, TypeCheckExpression(rhs), allowExplicit);
    }

    private TypedExpression TypeCheckExpression(ExpressionNode expr, bool expectCallable = false)
    {
        return expr switch
        {
            CallExpression ce => TypeCheckCallExpression(ce),
            AccessExpression ae => TypeCheckAccessExpr(ae),
            UnaryExpression ue => TypeCheckUnary(ue),
            BinaryExpression be => TypeCheckBinary(be),
            ListInitExpression le => TypeCheckListLiteral(le),
            ConstExpression ce => TypeCheckConstant(ce),
            AssignmentExpression assignment => TypeCheckAssignment(assignment),
            ObjectInitExpression se => TypeCheckObjectInit(se),
            FuncTypeApplication application => TypeFuncTypeApplication(application, expectCallable),
            LambdaExpression lambda => TypeCheckLambda(lambda),
            ErrorExpression => new TypedErrorExpression(expr),
            _ => throw new NotImplementedException($"{nameof(TypeCheckExpression)} failed on ({expr.Location})-'{expr}'")
        };
    }

    private TypedExpression TypeCheckLambda(LambdaExpression expr)
    {
        throw new NotImplementedException();
    }

    private TypedExpression TypeFuncTypeApplication(FuncTypeApplication app, bool immediateCall = false)
    {
        //TODO: immediateCAll should be passed on incase we reach a member? or not ???
        var (acc, ftype, fun) = TypeCheckAccessCallable(app.AppliedOn, immediateCall: immediateCall, allowTypeParameters: true);

        if (ftype is null)
            return new TypedErrorExpression(app);
        
        if (fun is null)
        {
            _diag.ReportFeatureNotImplemented(app.Location, "type application on a non-function name");
            return new TypedErrorExpression(app);
        }

        if (fun.TypeParameters is not {Length: >0} tparams)
        {
            _diag.ReportFunctionCannotBeUsedWithTypeArguments(app.Location, ftype);
            return new TypedAccessExpression(app, ftype, acc);
        }

        var typeArgs = app.TypeParams.Select(_context.ResolveType).ToList();

        if (fun is FunctionTypeApp fta)
        {
            typeArgs = [.. fta.TypeArguments, ..typeArgs];
            fun = fta.SpecializedFrom;
        }
        
        if (tparams.Length != typeArgs.Count)
        {
            _diag.ReportFunctionMismatchingTypeParameters(app.Location, expected: tparams.Length, received: typeArgs.Count);
            return new TypedErrorExpression(app);
        }

        var subs = tparams.Zip(typeArgs, (tp, targ) => (tp.Name, targ)).ToDictionary();
        var specFtype = (TFun) _context.SubstituteTypeParameters(ftype, subs);
        var @params = fun.Parameters.Zip(specFtype.ParameterTypes, (p, t) => new Parameter(p, t, p.Position));
        var func = new FunctionTypeApp(fun, typeArgs, [.. @params], specFtype, app.Location);
        return new TypedFuncTypeApplication(app, acc, func);
    }

    private TypedExpression TypeCheckObjectInit(ObjectInitExpression se)
    {
        if (!_context.TryGetTypeInfo(se.ObjectType, out var info))
        {
            _diag.ReportTypeNotFound(_context.GetFullTypeName(se.ObjectType), se.ObjectType.Location);
            se.Members.ForEach(m => TypeCheckExpression(m.Value));
            return new TypedErrorExpression(se);
        }
        if (info.Type is not (TName or TApp))
        {
            _diag.ReportCannotInstantiateTypeWithNew(se.ObjectType, se.ObjectType.Location);
            return new TypedErrorExpression(se);
        }

        if (info.HasTypeParameters && se.ObjectType is not TApp)
        {
            _diag.ReportCannotInstantiateGenericTypeWithoutTypeArguments(se.ObjectType.Location, se.ObjectType, info.TypeParameters.Value.Length);
            return new TypedErrorExpression(se);
        }

        var type = info.Type;
        Dictionary<string, Typ>? subs = null;
        if (se.ObjectType is TApp tapp)
        {
            if (info.TypeParameters is not {} tParams)
            {
                _diag.ReportCannotInstantiateNonGenericWithTypeArguments(se, info.Type);
                return new TypedErrorExpression(se);
            }
            if (tParams.Length != tapp.TypeArguments.Count)
            {
                var typeName = _context.GetFullTypeName(info.Type);
                _diag.ReportGenericTypeMismatchingTypeArguments(
                    typeName, tParams.Length,
                    tapp.TypeArguments.Count,
                    se.ObjectType);
            }

            var targs = tapp.TypeArguments.Select(_context.ResolveType);
            subs = tParams.Zip(targs, (tp, targ) => (tp.Name, targ)).ToDictionary();
            type = _context.SubstituteTypeParameters(tapp, subs);
        }

        var initialisedFields = ImmutableArray.CreateBuilder<(MemberField, TypedExpression)>();
        foreach (var (name, val) in se.Members)
        {
            if (!info.Members.TryGetValue(name, out var member) || member is not MemberField mf)
            {
                _diag.ReportTypeHasNoSuchMember(info.Type, name);
                continue;
            }
            var memberType = subs is not null ? _context.SubstituteTypeParameters(mf.Type, subs) : mf.Type;
            var trhs = TypeCheckConversion(memberType, val);
            initialisedFields.Add((mf, trhs));
        }
        type = _context.ResolveType(type);
        return new TypedObjectInitExpression(se, type, initialisedFields.ToImmutable());
    }

    private TypedExpression TypeCheckAssignment(AssignmentExpression assignment)
    {
        var x = TypeCheckAccess(assignment.Access);
        if (x is TypedInvalidAccess)
            return new TypedErrorExpression(assignment);
        if (x is TypedSubscriptAccess subscript && subscript.IsReadOnly)
        {
            _diag.ReportCannotSubscriptIntoType(x.Location, subscript.Type);
            return new TypedErrorExpression(assignment);
        }
        if (x is TypedMemberAccess { Member.IsReadOnly: true, Member.Name: var memName})
        {
            _diag.ReportCannotAssignToReadonlyMember(x.Type, memName, x.Location);
            return new TypedErrorExpression(assignment);
        }

        var rhs = TypeCheckConversion(x.Type, assignment.RightHandSide);
        return new TypedAssignmentExpression(assignment, x, rhs);
    }

    private TypedExpression TypeCheckConstant(ConstExpression ce, Typ? expectedType = null)
    {
        return ce.Value switch
        {
            IntConstant => new TypedConstantExpression(ce, Typ.WithNoLocation.Int),
            BoolConstant => new TypedConstantExpression(ce, Typ.WithNoLocation.Bool),
            StringConstant => new TypedConstantExpression(ce, Typ.WithNoLocation.String),
            NullConstant when expectedType is not null && !expectedType.IsValueType() => new TypedConstantExpression(ce, expectedType),
            NullConstant => throw new Exception("Compiler error - Cannot typecheck null constant without an expected type"),
            _ => throw new NotImplementedException($"TypeCheckConstant not implemented for {ce.GetType().Name}")
        };
    }

    private TypedExpression TypeCheckListLiteral(ListInitExpression le)
    {
        ImmutableArray<TypedExpression> elements;
        Typ listType;
        if (le.IsEmptyList)
        {
            if (le.ElementType is null)
            {
                _diag.ReportFeatureNotImplemented(le.Location, "empty list literals - and type inference");
                return new TypedErrorExpression(le);
            }
            listType = Typ.List(le.ElementType.Location, le.ElementType);
            elements = [];
        }
        else
        {
            var boundFirst = TypeCheckExpression(le.Elements[0]);
            var innerType = boundFirst.Type;
            elements = [boundFirst, .. le.Elements.Skip(1).Select(e => CheckExpression(e, innerType))];
            listType = Typ.List(le.Location, innerType);
        }
        listType = _context.ResolveType(listType);
        return new TypedListExpression(le, listType, elements);
    }

    private TypedExpression TypeCheckBinary(BinaryExpression be)
    {
        var left = TypeCheckExpression(be.Left);
        var right = TypeCheckExpression(be.Right);
        if (left.Type is TError || right.Type is TError)
            return new TypedErrorExpression(be);

        var op = TypedBinaryOperator.Bind(_context, be.Operator, left, right);
        if (op is null)
        {
            _diag.ReportBinaryOperatorCannotBeApplied(be.Location, be.Operator, left.Type, right.Type);
            return new TypedErrorExpression(be);
        }
        return new TypedBinaryExpression(be, left, op, right);
    }

    private TypedExpression TypeCheckUnary(UnaryExpression ue)
    {
        var e = TypeCheckExpression(ue.Expression);
        if (e.Type is TError)
            return new TypedErrorExpression(ue);

        var op = TypedUnaryOperator.Bind(_context, ue.Operator, e);
        if (op is null)
        {
            _diag.ReportUnaryOperatorCannotBeApplied(ue.Location, ue.Operator, e.Type);
            return new TypedErrorExpression(ue);
        }
        return new TypedUnaryExpression(ue, op, e);
    }

    private TypedExpression TypeCheckAccessExpr(AccessExpression ae)
    {
        var access = TypeCheckAccess(ae.Access);
        if (access.Type is TError)
            return new TypedErrorExpression(ae);
        return new TypedAccessExpression(ae, access);
    }

    private TypedAccess TypeCheckAccess(Access access, bool immediateCall = false, bool allowTypeParameters = false)
    {
        switch(access)
        {
            case NameAccess { Name: var name, Location: var loc}:
                {
                    if (!TryGetGlobal(name, out var var) && !TryGetLocal(name, out var))
                    {
                        _diag.ReportNameDoesNotExist(loc, name);
                        return new TypedInvalidAccess();
                    }
                    if (var is Function f)
                    {
                        if (f.HasTypeParameters && !allowTypeParameters)
                        {
                            _diag.ReportFeatureNotImplemented(loc, $"Cannot use function '{f}' in context that doesn't supply type parameters");
                            return new TypedInvalidAccess();
                        }
                        return new TypedFuncAccess(access, f);
                    }
                    return new TypedNameAccess(access, var);
                }
            case AccessPredefinedType t:
                {
                    var type = _context.TryGetTypeInfo(t.Type, out var typeInfo) ? typeInfo.Type : Typ.Error(t.Type.Location);
                    return new TypedPredefinedTypeAccess(access, type);
                }
            case MemberAccess member:
                {
                    var target = TypeCheckAccess(member.Target);
                    var targetType = target.Type;
                    if (targetType is TError) return new TypedInvalidAccess();

                    if (!_context.TryGetTypeInfo(targetType, out var typeInfo))
                    {
                        _diag.ReportTypeNotFound(_context.GetFullTypeName(targetType), member.MemberToken.Location);
                        return new TypedInvalidAccess();
                    }
                    if (!_context.TryGetMember(targetType, member.MemberToken, out var memberInfo))
                    {
                        _diag.ReportTypeHasNoSuchMember(targetType, member.MemberToken);
                        return new TypedInvalidAccess();
                    }
                    if (memberInfo is MemberFunc f && !immediateCall)
                    {
                        _diag.ReportFeatureNotImplemented(access.Location, "method access without immediate call");   
                    }
                    // if (typeInfo.TypeParameters is {} ts && targetType is TApp tapp)
                    // {
                    //     var typeArgs = tapp.TypeArguments;
                    //     var subs = ts.Zip(typeArgs, (tp, targ) => (tp.Name, targ)).ToDictionary();
                    //     var memberType = _context.SubstituteTypeParameters(memberInfo.Type, subs);
                    //     return new TypedMemberAccess(access, target, memberInfo, memberType);
                    // }
                    //TODO: might have to do something for functions - and especially method captures
                    return new TypedMemberAccess(access, target, memberInfo);
                }
             case ExprAccess exprAccess:
                {
                    var expr = TypeCheckExpression(exprAccess.Expression, expectCallable: immediateCall);
                    return new TypedExprAccess(expr);
                }
            case SubscriptAccess sa:
                {
                    var boundTarget = TypeCheckAccess(sa.Target);
                    if (!_context.IsSubscriptable(boundTarget.Type, out var subscript))
                    {
                        _diag.ReportCannotSubscriptIntoType(sa.Location, boundTarget.Type);
                        return new TypedInvalidAccess();
                    }
                    var boundIndexExpr = TypeCheckExpression(sa.Index);
                    return new TypedSubscriptAccess(boundTarget, boundIndexExpr, subscript.Type, subscript.Func, subscript.IsReadOnly);
                }
            case InvalidAccess:
                return new TypedInvalidAccess();
            default:
                throw new NotImplementedException($"TypeCheckAccess not implemented for {access.GetType().Name}");
        }
    }

    /** Four cases to consider:
        1. a type cast - bool(25), string(myVar) ...
        2. a method/extension call - obj.f(arg1, ..., argN)
        3. a static method call - ObjType.f(arg1, ..., argN)
        4. a standard call - f(arg1, ..., argN)
    */
    private TypedExpression TypeCheckCallExpression(CallExpression ce)
    {
        //CASE 1:
        if (ce.Arguments is [var x] && ce.Called is AccessPredefinedType t)
            return TypeCheckTypeCast(ce, t.Type, x);

        var (acc, ftype, f) = TypeCheckAccessCallable(ce.Called);

        if (acc is TypedInvalidAccess || ftype is null)
            return new TypedErrorExpression(ce);

        if (f is OwnedFunction { OwnerType: {} owner1})
            return TypeCheckMethodCall(ce, acc, f, ftype, owner1);
        if (f is FunctionTypeApp {SpecializedFrom: OwnedFunction {OwnerType: {} owner2}})
            return TypeCheckMethodCall(ce, acc, f, ftype, owner2);

        var argsCount = ftype.ParameterTypes.Count;
        if (argsCount != ce.Arguments.Count)
        {
            _diag.ReportFunctionCallMismatchArguments(ce.Location, argsCount, ce.Arguments.Count, name: f?.Name);
            return new TypedErrorExpression(ce);
        }

        var typedArgs = ce.Arguments.Zip(ftype.ParameterTypes, CheckExpression).ToImmutableArray();

        if (f is FunctionTypeApp {TypeArguments: var typeArgs})
        {
            if (typeArgs.Any(targ => targ is TVoid))
            {
                _diag.ReportFunctionIllegalVoidTypeArgument(f, ce.Location);
                return new TypedErrorExpression(ce);
            }
        }

        return new TypedCallExpression(ce, acc, f, typedArgs, ftype.ReturnType);
    }

    private TypedExpression TypeCheckMethodCall(CallExpression ce, TypedAccess acc, Function f, TFun ftype, Typ owner)
    {
        var argsCount = ftype.ParameterTypes.Count;
        if (argsCount != ce.Arguments.Count + 1)
        {
            _diag.ReportFunctionCallMismatchArguments(ce.Location, argsCount - 1, ce.Arguments.Count, name: f.Name);
            return new TypedErrorExpression(ce);
        }

        var obj = acc switch
        {
          TypedMemberAccess { Target: var t} => t,
          // xs |-> List<int> . xs.map<string>(intToString) --- method call, but the obj sits nested in target
          //            target->^^    ^^^^^^^^<-FuncTypeApp
          TypedExprAccess { Expression: TypedFuncTypeApplication {Access: TypedMemberAccess { Target: var t }}} => t,
          _ => 
            throw new NotImplementedException($"Method call on non-member access is not implemented yet - {acc.GetType().Name}")
        };

        // if (f.HasTypeParameters)
        // {
        //     var tps = f.TypeParameters;
        //     var typeArgsFromObj = obj.Type is TApp tapp ? tapp.TypeArguments : [((TList)obj.Type).InnerType];
        //     var remainingTypeParams = tps.Skip(typeArgsFromObj.Count);
            
        //     if (remainingTypeParams.Any())
        //         _diag.ReportFeatureNotImplemented(ce.Location, "generic method call on function that takes additional type parameters - TODO");
        // }

        //We'll make the first argument be 'owner' which sits in 'acc'
        var typedArgs = ce.Arguments.Zip(ftype.ParameterTypes.Skip(1), CheckExpression);
        var synthAccess = new TypedAccessExpression(ce, obj);
        return new TypedCallExpression(ce, acc, f, [synthAccess, .. typedArgs], ftype.ReturnType);
    }

    private (TypedAccess Acc, TFun? FuncType, Function? Func) TypeCheckAccessCallable(Access called, bool immediateCall = true, bool allowTypeParameters = false)
    {
        var acc = TypeCheckAccess(called, immediateCall: immediateCall, allowTypeParameters: allowTypeParameters);
        if (acc is TypedInvalidAccess) return (acc, null, null);

        if (acc.Type is not TFun ftype)
        {
            _diag.ReportExpectedFunctionName(called.Location);
            return (acc, null, null);
        }

        Function? func = acc switch
        {
            TypedFuncAccess f => f.Func,
            TypedMemberAccess { Member: MemberFunc f} => f.Function,
            TypedExprAccess { Expression: TypedFuncTypeApplication f} => f.Specialized,
            _ => null
        };
        return (acc, ftype, func);
    }

    private TypedExpression TypeCheckTypeCast(CallExpression ce, Typ t, ExpressionNode arg)
    {
        var targ = TypeCheckExpression(arg);
        if (targ.Type is TError)
            return new TypedErrorExpression(ce);
        if (t is TFun)
        {
            _diag.ReportCannotCastFunctionType(ce.Location.AsLocatable());
            return new TypedErrorExpression(ce);
        }
        return TypeCheckConversion(t, targ, allowExplicit: true);
    }

    private TypedExpression CheckExpression(ExpressionNode expr, Typ expectedType)
    {
        return TypeCheckConversion(expectedType, TypeCheckExpression(expr));
    }

    private TypedStatement TypeCheckStatement(StatementNode statement)
    {
        return statement switch
        {
            BlockStatement st => TypeCheckBlock(st),
            VarDeclaration varDecl => TypeCheckLocalVarDecl(varDecl),
            FuncDeclaration funcDecl => TypeCheckLocalFunctionDecl(funcDecl),
            IfStatement ifStatement => TypeCheckIf(ifStatement),
            WhileStatement @while => TypeCheckWhile(@while),
            ReturnStatement ret => TypeCheckReturn(ret),
            ExprStatement expr => TypeCheckExprStatement(expr),
            ErrorStatement error => new TypedErrorStatement(error),
            _ => throw new NotImplementedException($"Bind statement for {statement}"),
        };
    }

    private TypedStatement TypeCheckExprStatement(ExprStatement expr)
    {
        var typedExpr = TypeCheckExpression(expr.Expression);
        return new TypedExprStatement(expr, typedExpr);
    }

    private TypedStatement TypeCheckReturn(ReturnStatement ret)
    {
        if (_functionStack.Count == 0)
        {
            _diag.ReportCannotReturnOutsideFunction(ret);
            return new TypedErrorStatement(ret);
        }

        var currentFunction = _functionStack.Peek();
        var expectedReturnType = currentFunction.ReturnType;

        if (ret.Expression is null && !expectedReturnType.Equals(Typ.WithNoLocation.Void))
        {
            _diag.ReportReturnIsMissingExpression(ret.ReturnLocation, expectedReturnType);
        }

        var typedExpr = ret.Expression is not null ? CheckExpression(ret.Expression, expectedReturnType) : null;

        return new TypedReturnStatement(ret, typedExpr);
    }

    private TypedWhileStatement TypeCheckWhile(WhileStatement wile)
    {
        var cond = CheckExpression(wile.Condition, Typ.WithNoLocation.Bool);
        var performAfter = wile.Continue.Select(e => TypeCheckExpression(e)).ToImmutableArray();
        PushVarScope();
        var body = TypeCheckStatement(wile.Body);
        PopVarScope();
        return new TypedWhileStatement(wile, cond, body, @continue: performAfter);
    }

    private TypedIfStatement TypeCheckIf(IfStatement @if)
    {
        var cond = CheckExpression(@if.Condition, Typ.WithNoLocation.Bool);
        var thenPath = TypeCheckStatement(@if.Then);
        var elsePath = @if.Else is not null ? TypeCheckStatement(@if.Else) : null;
        return new TypedIfStatement(@if, cond, thenPath, elsePath);
    }

    private TypedFunctionDeclaration TypeCheckLocalFunctionDecl(FuncDeclaration function)
    {
        var fname = function.Name.Name;
        if (NameExists(fname))
        {
            _diag.ReportNameAlreadyDeclared(function.Name);
        }
        var tparams = function.TypeParams;
        using var scopeToken = _context.PushTypeParameters(tparams);

        var ftype = (TFun) _context.ResolveType(
            Typ.Fun(
                function.ReturnType ?? Typ.WithNoLocation.Void,
                function.Params.Select(p => p.type),
                function.Location
            )
        );

        var paramCount = function.Params.Count;
        var paramss = ImmutableArray.CreateBuilder<Parameter>(paramCount);
        for(var i = 0; i < paramCount; i++)
        {
            var (_, name) = function.Params[i];
            var t = ftype.ParameterTypes[i];
            paramss.Add(new Parameter(name, t, i));
        }

        var func = Function.Factory.CreateLocalFunction(function.Name, [..tparams], paramss.ToImmutable(), ftype);

        if (!TryAddLocalVariable(function.Name, func))
        {
            _diag.ReportNameAlreadyDeclared(function.Name);
        }

        var funLocals = PushVarScope();
        _functionStack.Push(func);
        TypedBlockStatement body;
        {
            foreach(var param in paramss)
            {
                if(!funLocals.TryAdd(param.Name, param))
                {
                    _diag.ReportNameAlreadyDeclared(param);
                }
            }
            body = TypeCheckBlock(function.Body, pushScope: false);
        }
        _functionStack.Pop();
        PopVarScope();
        _context.PopTypeParameters(scopeToken);

        _functions[fname] = func;
        _typedBodyOf[func] = body;
        return new(function, func);
    }

    private TypedVarDeclaration TypeCheckLocalVarDecl(VarDeclaration decl)
    {
        var rhs = TypeCheckExpression(decl.RightHandSide);
        if (decl.Type is null && rhs.Type is TVoid)
            _diag.ReportCannotAssignVoidToImplicitlyTypedVariable(decl.Identifier, rhs.Location);

        var name = decl.Identifier;
        var var = new LocalVariable(name, rhs.Type, decl.Identifier.Location);
        if (decl.Type is not null)
        {
            var declType = _context.ResolveType(decl.Type);
            rhs = TypeCheckConversion(declType, rhs);

            if (declType is TVoid)
                _diag.ReportTypeVoidIsNotValidHere(declType.Location);
        }

        //TODO: I don't suppose we allow saving a polymorphic type in a variable ...
        if (!TryAddLocalVariable(name, var))
            _diag.ReportNameAlreadyDeclared(name);

        return new TypedVarDeclaration(decl, var, rhs);
    }

    private TypedBlockStatement TypeCheckBlock(BlockStatement st, bool pushScope = true)
    {
        if (pushScope)
            PushVarScope();
        var block = st.Children.Select(TypeCheckStatement);
        if (pushScope)
            PopVarScope();
        return new TypedBlockStatement(st, [.. block]);
    }

    public void CheckTypeDeclarations(IEnumerable<TopLevelTypeDeclaration> typeDeclarations)
    {
        foreach (var decl in typeDeclarations)
        {
            if(!_context.TryAddType(decl.Type, decl.TypeParameters))
            {
                _diag.ReportTypeAlreadyDeclared(decl.Type);
            }
        }

        foreach (var decl in typeDeclarations)
        {
            if(!_context.TryGetTypeInfo(decl.Type, out var typeInfo))
            {
                throw new Exception("This should never happen, as we just added the type to the context");
            }
            var tparamsNames = typeInfo.TypeParameters?.Select(tp => tp.Name).ToHashSet();
            foreach(var member in decl.Members)
            {
                var mfv = _context.GetFreeTypeParameters(member.Type);
                if(tparamsNames is not null && !mfv.IsSubsetOf(tparamsNames))
                {
                    var freeVars = mfv.Except(tparamsNames);
                    var freeVarsStr = string.Join(", ", freeVars);
                    _diag.Report($"The type of member '{member}' unbound type variables: {freeVarsStr}", true, member.Type.Location);
                }
                Typ typ = member.Type;
                if (typeInfo.TypeParameters is {} ts)
                {
                    var subst = ts.ToDictionary(tp => tp.Name, tp => (Typ)Typ.Parameter(tp.Name, tp.Location));
                    typ = _context.SubstituteTypeParameters(member.Type, subst);
                }
                var memberFld = new MemberField(member.Name, typ);
                if(!typeInfo.TryAddMember(memberFld))
                {
                    _diag.ReportMemberAlreadyExists(memberFld);
                }

            }
        }
    }

    public void CheckFunctionDeclarations(IEnumerable<TopLevelFuncDeclaration> functionDeclarations)
    {
        foreach (var decl in functionDeclarations)
        {
            var function = decl.Declaration;
            var fname = function.Name.Name;
            if (NameExists(fname))
            {
                _diag.Report("Function already defined: " + fname, true, decl.Location);
                continue;
            }
            var tparams = function.TypeParams;
            var owner = function.OwnerType;

            if (owner is not null)
            {
                tparams = _context
                          .GetFreeTypeParameters(owner)
                          .Select(t => Typ.Parameter(t, owner.Location))
                          .Concat(tparams ?? [])
                          .ToList();
            }

            using var scopeToken = _context.PushTypeParameters(tparams);

            if (owner is not null)
                owner = _context.ResolveType(owner);

            var retType = _context.ResolveType(function.ReturnType ?? Typ.WithNoLocation.Void);
            var paramTypes = function.Params.Select(p => _context.ResolveType(p.type)).ToImmutableArray();

            var ftype = Typ.Fun(retType, paramTypes, decl.Location);
            var paramss = function.Params
                          .Zip(paramTypes)
                          .Select((p,i) => new Parameter(p.First.name, p.Second, i))
                          .ToImmutableArray();
            var func = Function.Factory.Create(function.Name, [..tparams], paramss, ftype, owner);
            
            _bodyOf[func] = function.Body;
            if (owner is null)
                Globals[fname] = _functions[fname] = func;

            _context.PopTypeParameters(scopeToken);

            if (owner is not null)
            {
                if (paramTypes.FirstOrDefault() is not {} first)
                    _diag.ReportMemberFuncNoParameters(function.Location, fname, owner);
                
                else if (!_context.Equality(owner, first))
                    _diag.ReportMemberFuncFirstParameterMustMatchOwner(function.Location, fname, owner, first);
                
                _context.TryAddExtension(owner, new MemberFunc(func));
            }
        }
    }

    private bool TryGetLocal(string name, [NotNullWhen(true)] out Variable? variable)
    {
        foreach (var level in LocalScopes)
        {
            if (level.TryGetValue(name, out variable))
                return true;
        }
        variable = null;
        return false;
    }

    private bool TryGetGlobal(string name, [NotNullWhen(true)] out Variable? variable)
    {
        return Globals.TryGetValue(name, out variable);
    }

    private bool NameExists(string name)
    {
        return TryGetGlobal(name, out var _) || TryGetLocal(name, out var _);
    }
}

public static class TypExtensions
{
    extension(Typ t)
    {
        public bool IsTypeParameter() => t is TParameter;
        public bool IsTypeVariable() => t is TVar;
        public bool IsValueType() => t is TInt or TBool;
    }
}

public class TypeContext(ErrorWarrningBag diag) : IMutableTypeContext
{
    private readonly Dictionary<string, TypeInfo> _types = [];
    private readonly Stack<HashSet<string>> _typeParameterScope = new();

    //internal type name -> extension name -> possible extensions
    private readonly Dictionary<string, Dictionary<string, List<ExtensionMember>>> _extensionMembers = [];

    public IMutableTypeContext CloneMutable()
    {
        var clone = new TypeContext(diag);
        foreach (var (name, info) in _types) clone._types[name] = info;
        
        foreach (var (typeName, extDict) in _extensionMembers)
        {
            var cloneExtDict = new Dictionary<string, List<ExtensionMember>>();
            foreach (var (extName, extList) in extDict)
                cloneExtDict[extName] = [.. extList];
            clone._extensionMembers[typeName] = cloneExtDict;
        }
        return clone;   
    }

    internal TypeContextScopeToken PushTypeParameters(IList<TParameter>? tparams, bool suppress = false)
    {
        if (tparams is not null)
        {
            var scope = new HashSet<string>();
            _typeParameterScope.Push(scope);
            foreach (var tp in tparams)
            {
                if (!suppress && TypeParameterExistsInScope(tp.Name))
                    diag.ReportTypeParameterAlreadyDeclared(LocatableName.Create(tp.Name, tp.Location));
                scope.Add(tp.Name);
            }
        }
        return new(this, activate: tparams is not null);
    }

    private void PopTypeParameters()
    {
        if(_typeParameterScope.Count > 0)
            _typeParameterScope.Pop();
    }
    public void PopTypeParameters(TypeContextScopeToken token) => token.Dispose();

    public bool TryAddType(TName type, IList<TParameter>? tparams)
    {
        if (_types.ContainsKey(type.Name))
        {
            return false;
        }
        var typeInfo = new TypeInfo(type, tparams?.ToImmutableArray());
        _types[type.Name] = typeInfo;
        return true;
    }

    public void PrepareBuiltinTypes()
    {
        var builtins = BuiltinTypesWithMembers.CreateMembersForBuiltins();
        //First register any names, so we can safely use 'GetFreeTypeParameters'
        foreach (var (typ, _) in builtins)
        {
            var name = GetInternalTypeName(typ);
            if (_types.ContainsKey(name))
                throw new Exception($"Built-in type '{name}' already exists in type context -- compiler bug!");
            _types[name] = new TypeInfo(typ, []);
        }

        foreach (var (typ, members) in builtins)
        {
            var name = GetInternalTypeName(typ);
            var typeParameters = GetFreeTypeParameters(typ)
                                .Select(t => Typ.Parameter(t, TextLocation.EmptyFile))
                                .ToImmutableArray();
            var type = typeParameters.Length > 0 ? Typ.WithNoLocation.Name(name) : typ;
            var info = _types[name] = new TypeInfo(type, typeParameters);
            
            foreach (var member in members.OfType<MemberField>())
                if (!info.TryAddMember(member))
                    throw new Exception("Built-in member already exists in type context -- compiler bug!");
                
            foreach (var member in members.OfType<MemberFunc>())
            {
                //Very important that we use 'typ' here, since that is the actual generic shape of the type
                //  'info.Type' has been turned to a TName, which is not usable for extensions
                if (!TryAddExtension(typ, member))
                    throw new Exception("Built-in extension member already exists in type context -- compiler bug!");
            }
        }
    }

    private static string GetInternalTypeName(Typ a)
    {
        if (TryGetNameOfTyp(a, out var name))
            return name;
        throw new Exception($"{nameof(GetInternalTypeName)} failed to retrieve an internal name for type '{a}'");
    }

    private static bool TryGetNameOfTyp(Typ typ, [NotNullWhen(true)] out string? name)
    {
        name = typ switch
        {
            TInt => "int",
            TBool => "bool",
            TString => "string",
            TVoid => "void",
            TError => "error",
            TName { Name: var n } => n,
            TApp  { Type: var t } when TryGetNameOfTyp(t, out name) => name,
            _ => null
        };
        return name is not null;
    }

    
    internal bool TryGetTypeInfo(Typ typ, [NotNullWhen(true)] out TypeInfo? typeInfo)
    {
        typeInfo = null;
        if (TryGetNameOfTyp(typ, out var name))
        {
            return TryGetTypeInfo(name, out typeInfo);
        }
        return false;
    }
    internal bool TryGetTypeInfo(TName type, [NotNullWhen(true)] out TypeInfo? typeInfo)
    {
        return TryGetTypeInfo(type.Name, out typeInfo);
    }
    private bool TryGetTypeInfo(string name, [NotNullWhen(true)] out TypeInfo? typeInfo)
    {
        return _types.TryGetValue(name, out typeInfo);
    }

    public bool TryGetType(Typ a, [NotNullWhen(true)] out TypeInfo? info) => TryGetTypeInfo(a, out info);
    public TypeInfo GetType(Typ a)
    {
        TryGetTypeInfo(a, out var info);
        return info ?? throw new Exception($"Type '{a}' not found in context");
    }

    public bool TryAddMember(Typ owner, Member member)
    {
        return TryGetTypeInfo(owner, out var info) && info.TryAddMember(member);
    }

    public HashSet<string> GetFreeTypeParameters(Typ t)
    {
        return t switch
        {
            TString or TInt or TBool or TVoid or TError or BadTyp or TVar => [],
            TName { Name: var name } => Exists(name) ? [] : [name],
            TParameter tp when TypeParameterExistsInScope(tp.Name) => [],
            TParameter tp => [tp.Name],
            TFun tf => [.. tf.ParameterTypes.SelectMany(GetFreeTypeParameters), .. GetFreeTypeParameters(tf.ReturnType)],
            TApp app => [.. GetFreeTypeParameters(app.Type), .. app.TypeArguments.SelectMany(GetFreeTypeParameters)],
            _ => throw new NotImplementedException($"GetFreeTypeVariables not implemented for type {t.GetType().Name}"),
        };
    }

    private bool TypeParameterExistsInScope(string name)
    {
        return _typeParameterScope.Any(scope => scope.Contains(name));
    }

    private bool Exists(string name)
    {
        return TryGetTypeInfo(name, out var _) || TypeParameterExistsInScope(name);
    }

    public record SubscriptResult(Typ Type, Function Func, bool IsReadOnly);
    internal bool IsSubscriptable(Typ type, [NotNullWhen(true)] out SubscriptResult? subscript)
    {
        subscript = null;
        if (!TryGetMember(type, "__item", out var member) || member is not MemberFunc method)
            return false;
        var f = method.Function;
        //TODO: For now, every thing isn't a list can only read when subscripting ... in future hopefully the function can define this property
        var isReadOnly = !Equality(type, Typ.WithNoLocation.List(f.ReturnType));
        subscript = new SubscriptResult(f.ReturnType, f, IsReadOnly: isReadOnly);
        return subscript is not null;
    }

    public bool Equality(Typ a, Typ b)
    {
        //TODO: fix this
        return Typ.TypEquals(a, b);
    }

    public bool HasFunction(Typ a, string name, IEnumerable<Typ>? typeArgs = null, IEnumerable<Typ>? args = null)
    {
        return HasFunction(a, name, out var _, typeArgs, args);
    }

    private bool HasFunction(Typ a, string name, [NotNullWhen(true)] out Function? f,
                             IEnumerable<Typ>? typeArgs = null,
                             IEnumerable<Typ>? args = null)
    {
        f = null;
        if (!_types.TryGetValue(GetInternalTypeName(a), out var info))
            return false;

        if (!TryGetMember(a, name, out var member) || member is not MemberFunc method)
            return false;

        f = method.Function;
        return f is not null
            && f.Name == name
            && args is not null && f.Parameters.Select(p => p.Type).SequenceEqual(args);
            //TODO: typeArgs?
    }

    public static bool TryGetTypeName(Typ a, [NotNullWhen(true)] out string? name)
    {
        name = a switch
        {
            TInt => "int",
            TBool => "bool",
            TString => "string",
            TVoid => "void",
            TError => "error", BadTyp => "bad",
            TName tname => tname.Name,
            TParameter tp => tp.Name,
            _ => null //TFun or TVar or BadType
        };
        return name is not null;
    }

    public string GetFullTypeName(Typ a)
    {
        switch (a)
        {
            case TName tname:
                if (_types.TryGetValue(tname.Name, out var info) && info.HasTypeParameters)
                {
                    var typeParams = string.Join(", ", info.TypeParameters.Value.Select(GetFullTypeName));
                    return $"{tname.Name}<{typeParams}>";
                }
                return tname.Name;
            case TParameter tp:
                return tp.Name;
            case TFun tfun:
                var paramTypes = string.Join(", ", tfun.ParameterTypes.Select(GetFullTypeName));
                return $"Func<{paramTypes}, {GetFullTypeName(tfun.ReturnType)}>";
            case TInt:
                return "int";
            case TBool:
                return "bool";
            case TString:
                return "string";
            case TVoid:
                return "void";
            case TError:
                return "error";
            case TApp tapp:
                var typeArgs = string.Join(", ", tapp.TypeArguments.Select(GetFullTypeName));
                return $"{GetFullTypeName(tapp.Type)}<{typeArgs}>";
            default:
                throw new NotImplementedException($"GetFullTypeName not implemented for type {a.GetType().Name}");
        }
    }

    public bool IsValueType(Typ a)
    {
        return a is TInt or TBool;
    }

    public bool IsListTypeAndGetNested(Typ a, [NotNullWhen(true)] out Typ? nested)
    {
        nested = null;
        if (a is TApp { Type: TName {Name: "List"}, TypeArguments: [var inner] })
            nested = inner;
        return nested is not null;
    }

    public bool EqualityAny(Typ a, params scoped Span<Typ> b)
    {
        foreach (var typ in b)
        {
            if (Equality(a, typ))
                return true;
        }
        return false;
    }

    public bool EqualityAny(Typ a, params IEnumerable<Typ> b)
    {
        foreach (var typ in b)
        {
            if (Equality(a, typ))
                return true;
        }
        return false;
    }

    public IEnumerable<T> GetMembers<T>(Typ a) where T : Member
    {
        if (!_types.TryGetValue(GetInternalTypeName(a), out var info))
            return [];

        return info.Members.Values.OfType<T>();
    }

    public IEnumerable<TypeInfo> GetTypes() => _types.Values;

    public IEnumerable<(TName, TypeInfo)> GetDeclaredTypesAndNames()
    {
        return _types.Values.Where(t => t.Type is TName n && n.Name != "List").Select(t => ((TName)t.Type, t));
    }

    public IEnumerable<TypeInfo> GetDeclaredTypes()
    {
        return _types.Values.Where(t => t.Type is TName);
    }

    public Typ SubstituteTypeParameters(Typ typ, Dictionary<string, Typ> substitution)
    {
        return typ switch
        {
            TName tname => substitution.TryGetValue(tname.Name, out var subst) ? subst : tname,
            TParameter tp => substitution.TryGetValue(tp.Name, out var subst) ? subst : tp,
            TFun tfun => Typ.Fun(
                SubstituteTypeParameters(tfun.ReturnType, substitution),
                [.. tfun.ParameterTypes.Select(pt => SubstituteTypeParameters(pt, substitution))],
                tfun.Location),
            TApp app => Typ.App(
                SubstituteTypeParameters(app.Type, substitution),
                [.. app.TypeArguments.Select(ta => SubstituteTypeParameters(ta, substitution))],
                app.Location),
            _ => typ // TInt, TBool, TString, TVoid, TError, BadTyp, TVar
        };
    }
    public Typ Substitute(Typ typ) => ResolveType(typ);
    public Typ ResolveType(Typ typ)
    {
        switch(typ)
        {
            case TInt or TBool or TString or TVoid or TError or BadTyp:
                return typ;
            case TName {Name: var name, Location: var loc}: 
            {
                if (TypeParameterExistsInScope(name))
                    return Typ.Parameter(name, loc);
                if (TryGetTypeInfo(name, out var info))
                    return info.Type;
                diag.ReportTypeNotFound(name, loc);
                return Typ.Error(loc);
            }
            case TParameter {Name: var name, Location: var loc}:
            {
                if (TypeParameterExistsInScope(name))
                    return typ;
                diag.ReportTypeNotFound(name, loc);
                return Typ.Error(loc);
            }
            case TFun tfun:
                return Typ.Fun(
                    ResolveType(tfun.ReturnType),
                    [.. tfun.ParameterTypes.Select(ResolveType)],
                    tfun.Location
                );
            case TApp app:
                return Typ.App(
                    ResolveType(app.Type),
                    [.. app.TypeArguments.Select(ResolveType)],
                    app.Location
                );
            default:
                throw new NotImplementedException($"ResolveType not implemented for type {typ.GetType().Name}");
        }
    }

    public sealed class TypeContextScopeToken : IDisposable
    {
        private readonly TypeContext _context;
        private bool _disposed = false;
        private readonly bool _shouldActive;

        internal TypeContextScopeToken(TypeContext context, bool activate)
        {
            _context = context;
            _shouldActive = activate;
        }

        public void Dispose()
        {
            if (!_disposed && _shouldActive)
            {
                _context.PopTypeParameters();
                _disposed = true;
            }
        }
    }

    public sealed record ExtensionMember(Typ OwnerType, Member Member);

    public bool TryGetMember(Typ typ, Member needle, [NotNullWhen(true)] out Member? member) => TryGetMember(typ, needle.Name, out member);
    public bool TryGetMember(Typ typ, string memberName, [NotNullWhen(true)] out Member? member)
    {
        member = null;
        if (!TryGetType(typ, out var info))
            return false;
        
        //Try to lookup 'name' as declared member
        if (info.TryGetMember(memberName, out member))
        {
            if (info.TypeParameters is {} ts && typ is TApp {TypeArguments: var targs})
            {
                var subs = ts.Zip(targs, (tp, targ) => (tp.Name, targ)).ToDictionary();
                member = SpecializeMember(member, subs);
            }
            return true;
        }

        //Try to lookup 'name' as extension member
        var typName = GetInternalTypeName(typ);
        if (!_extensionMembers.TryGetValue(typName, out var membersByName)
            || !membersByName.TryGetValue(memberName, out var extensions))
            return false;
        
        //Look for exact copy
        if (extensions.FirstOrDefault(e => Equality(e.OwnerType, typ)) is {} exact)
        {
            //Problem is that a generic extension method still require type parameters to be applied 
            //  Inside a function 'Set<T>.add(Set<T> self, T value)' you might call the function
            //  'Set<T>.contains(Set<T> self, T value)' - now return 'contains' as is will break, 
            //  because it needs its type argument 'T' ... so the hack is to just let the generic branch catch these  
            if (exact.Member is not MemberFunc { Function.HasTypeParameters: true })
            {
                member = exact.Member;
                return true;
            }
        }

        //Look for a generic
        foreach (var ext in extensions)
        {
            if (!TryMatch(ext.OwnerType, typ, out var subs))
                continue;
            
            if (ext.Member is not MemberFunc mf)
                throw new NotImplementedException($"Extension member '{ext.Member.Name}' is not a function - this is not implemented yet");

            member = SpecializeMember(mf, subs);
            return true;
            
        }
        return false;
    }

    private Member SpecializeMember(Member member, Dictionary<string, Typ> subs)
    {
        if (member is MemberFunc mf)
        {
            var memberType = (TFun) SubstituteTypeParameters(mf.Type, subs);
            var func = mf.Function;
            var @params = func.Parameters
                            .Zip(memberType.ParameterTypes, (p, t) => new Parameter(p, t, p.Position));
            var targs = func.TypeParameters
                            .Where(tp => subs.ContainsKey(tp.Name))
                            .Select(tp => subs[tp.Name])
                            .ToList();
            //TODO: what if targs is []?
            func = new FunctionTypeApp(func, [..targs], [.. @params], memberType, func.Location);
            return new MemberFunc(func, isBuiltin: mf.IsBuiltin);
        }
        else if (member is MemberField)
        {
            var memberType = SubstituteTypeParameters(member.Type, subs);
            var name = LocatableName.Create(member.Name, member.Location);
            return new MemberField(name, memberType, member.IsReadOnly, member.IsBuiltin);
        }
        return member;
    }

    private bool TryMatch(Typ pattern, Typ actual, out Dictionary<string, Typ> subs)
    {
        return TryMatch(pattern, actual, subs = []);
    }

    private bool TryMatch(
        Typ pattern, Typ actual,
        Dictionary<string, Typ> subs)
    {
        if (pattern is TParameter p)
        {
            if (subs.TryGetValue(p.Name, out var existing))
                return Equality(existing, actual);

            subs[p.Name] = actual;
            return true;
        }

        if (pattern is TApp pApp && actual is TApp aApp)
        {
            if (!TryMatch(pApp.Type, aApp.Type, subs))
                return false;

            if (pApp.TypeArguments.Count != aApp.TypeArguments.Count)
                return false;

            for (int i = 0; i < pApp.TypeArguments.Count; i++)
            {
                if (!TryMatch(pApp.TypeArguments[i], aApp.TypeArguments[i], subs))
                    return false;
            }
            return true;
        }

        return Equality(pattern, actual);
    }

    public bool TryAddExtension(Typ typ, Member member)
    {
        if (!TryGetType(typ, out var info))
        {
            diag.ReportTypeNotFound(GetFullTypeName(typ), typ.Location);
            return false;
        }
        if (info.Members.ContainsKey(member))
        {
            diag.ReportMemberAlreadyExists(member);
            return false;
        }

        var internalName = GetInternalTypeName(typ);
        if (!_extensionMembers.TryGetValue(internalName, out var extensionsByName))
            _extensionMembers.Add(internalName, extensionsByName = []);
        
        if (!extensionsByName.TryGetValue(member.Name, out var extensions))
            extensionsByName.Add(member.Name, extensions = []);

        if (extensions.Any(e => Equality(e.OwnerType, typ)))
        {
            diag.ReportMemberAlreadyExists(member);
            return false;
        }
    
        extensions.Add(new ExtensionMember(typ, member));
        return true;
    }
}