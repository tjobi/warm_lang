namespace WarmLangCompiler.Binding;

using System.Collections.Immutable;
using WarmLangCompiler.Binding.ControlFlow;
using WarmLangCompiler.Binding.Lower;
using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangUtility.ErrorReporting;
using WarmLangAST.Parsed.NameAccess;
using WarmLangAST;
using WarmLangUtility;
using WarmLangCompiler.Builtins;
using WarmLangAST.Typs;

public sealed class Binder
{
    private readonly ErrorWarrningBag _diag;
    private readonly SymbolEnvironment _scope;
    private readonly BinderTypeScope _typeScope;
    private readonly Dictionary<Function, BlockStatement> _unBoundBodyOf;

    private readonly Stack<Function> _functionStack;

    private readonly Dictionary<Function, TypedBlockStatement> _functionToBody;

    //TODO: limitation comes from the System.Func delegate definitions in mscorlib, 
    //      apperently it can do at most 9 generic parameters (8 parameters + 1 return type)
    private const int MAX_LOCAL_PARAMETERS = 8;

    public Binder(ErrorWarrningBag bag)
    {
        _diag = bag;
        // _typeHelper = new();
        _typeScope = new(_diag);
        _scope = new(_typeScope);
        _functionStack = new();
        _unBoundBodyOf = [];
        _functionToBody = [];

        _scope.PushScope(); //Push scope to contain builtin stuff
        foreach (var func in BuiltInFunctions.GetBuiltInFunctions())
        {
            if (!_scope.TryDeclareFunction(func))
                throw new Exception($"Couldn't push built in {func}");
        }
    }

    public TypedProgram BindProgram(ASTNode node)
    {
        if (node is not ASTRoot root)
            throw new NotImplementedException($"{nameof(Binder)}.{nameof(BindProgram)} only allows root to be '{nameof(ASTRoot)}'");

        var (main, scriptMain, globalVariables) = BindASTRoot(root);

        // var functions = ImmutableDictionary.CreateBuilder<FunctionSymbol, TypedBlockStatement>();
        foreach (var function in _scope.GetFunctions())
        {
            if (function.IsBuiltInFunction())
                continue;
            var boundBody = BindFunctionBody(function, _unBoundBodyOf[function]);
            _functionToBody.Add(function, boundBody);
        }

        foreach (var (type, memberFuncs) in _typeScope.GetFunctionMembers())
        {
            foreach (var func in memberFuncs)
            {
                var boundBody = BindFunctionBody(func, _unBoundBodyOf[func]);
                _typeScope.AddMethodBody(type, func, boundBody);
            }
        }
        return new TypedProgram(main, scriptMain, _functionToBody.ToImmutableDictionary(), _typeScope.ToProgramTypeMemberInformation(), globalVariables);
    }

    private (Function? main, Function? scriptMain, ImmutableArray<TypedVarDeclaration> globals) BindASTRoot(ASTRoot root)
    {
        var topLevelstatments = ImmutableArray.CreateBuilder<TypedStatement>();
        var globalVariables = ImmutableArray.CreateBuilder<TypedVarDeclaration>(); //NON-function delcarations

        BindTypeDeclarations(root);

        foreach (var func in root.GetChildrenOf<TopLevelFuncDeclaration>())
        {
            BindTopLevelStatement(func);
        }

        foreach (var declaration in root.GetChildrenOf<TopLevelVarDeclaration>())
        {
            var boundDecl = (TypedVarDeclaration)BindTopLevelStatement(declaration);
            globalVariables.Add(boundDecl);
        }

        //TODO: could probably do typdecls + funcs + declaration < root.Children.length
        var globalStatements = root.GetChildrenOf<TopLevelArbitraryStament>().ToArray();

        Function? main = null;
        Function? scriptMain = null;
        if (_scope.GetFunctions().Where(f => f.Name == "main").FirstOrDefault() is Function mainSymbol)
        {
            main = mainSymbol;
        }

        if (globalStatements.Length > 0 || main is null)
        {
            if (main is not null)
                _diag.ReportProgramHasBothMainAndTopLevelStatements(main.Location);

            //What if we parsed an empty file?
            var startLoc = EmptyStatment.Get.Location;
            var endLoc = EmptyStatment.Get.Location;
            if (globalStatements.Length > 0)
            {
                startLoc = globalStatements[0].Location;
                endLoc = globalStatements[^1].Location;
            }
            scriptMain = Function.Factory.CreateMain("__wl_script_main");
            var start = WarmLangLexerParser.SyntaxToken.MakeToken(WarmLangLexerParser.TokenKind.TCurLeft,  startLoc);
            var end = WarmLangLexerParser.SyntaxToken.MakeToken(WarmLangLexerParser.TokenKind.TCurRight, endLoc);
            var stmnts = globalStatements.Select(s => s.Statement).ToImmutableArray();
            var body = new BlockStatement(start, stmnts, end);
            _scope.TryDeclareFunction(scriptMain);
            _unBoundBodyOf[scriptMain] = body;
        }

        return (main, scriptMain, globalVariables.ToImmutable());
    }

    private void BindTypeDeclarations(ASTRoot root)
    {
        var typeDecls = root.GetChildrenOf<TopLevelTypeDeclaration>().ToList();
        var declaredTypes = new List<(Typ, TopLevelTypeDeclaration)>();
        for (int i = 0; i < typeDecls.Count; i++)
        {
            var declaration = typeDecls[i];
            var typeSyntax = typeDecls[i].Type;
            ImmutableArray<Typ>? typeParams = null;
            if (declaration.TypeParameters is not null)
            {
                typeParams = _typeScope.CreateTypeParameterSymbols(declaration.TypeParameters);
            }

            if (_typeScope.TryAddType(declaration.Type, out var typeSymbol, typeParameters: typeParams))
            {
                declaredTypes.Add((typeSymbol, typeDecls[i]));
            }
            else
            {
                _diag.ReportTypeAlreadyDeclared(typeSyntax.Location, typeSyntax.Name);
                //Skip the declaring it again
            }
        }
        foreach (var (typ, decl) in declaredTypes)
        {
            _typeScope.Push();
            if (_typeScope.GetTypeInformation(typ) is { TypeParameters: not null } info)
            {
                _typeScope.AddTypeParametersToScope(info.TypeParameters);
            }

            foreach (var member in decl.Members)
            {
                var memberType = _typeScope.GetTypeOrThrow(member.Type);
                var memberSymbol = new MemberField(member.Name, memberType);
                _typeScope.AddMember(typeSymbol, memberSymbol);
            }

            _typeScope.Pop();
        }
    }

    private TypedStatement BindTopLevelStatement(TopLevelStamentNode statement)
    {
        return BindStatement(statement.Statement, isGlobalScope: true);
    }

    private TypedStatement BindStatement(StatementNode statement, bool isGlobalScope = false)
    {
        return statement switch
        {
            BlockStatement st => BindBlockStatement(st),
            VarDeclaration varDecl => BindVarDeclaration(varDecl, isGlobalScope),
            FuncDeclaration funcDecl => BindFunctionDeclaration(funcDecl, isGlobalScope),
            IfStatement ifStatement => BindIfStatement(ifStatement),
            WhileStatement wile => BindWhileStatement(wile),
            ReturnStatement ret => BindReturnStatement(ret),
            ExprStatement expr => BindExprStatement(expr),
            ErrorStatement error => new TypedErrorStatement(error),
            _ => throw new NotImplementedException($"Bind statement for {statement}"),
        };
    }

    private TypedBlockStatement BindBlockStatement(BlockStatement st, bool pushScope = true)
    {
        var boundStatements = ImmutableArray.CreateBuilder<TypedStatement>();
        if (pushScope)
            _scope.PushScope();
        foreach (var stmnt in st.Children)
        {
            var bound = BindStatement(stmnt);
            boundStatements.Add(bound);
        }
        if (pushScope)
            _scope.PopScope();
        return new TypedBlockStatement(st, boundStatements.ToImmutable());
    }

    private TypedStatement BindVarDeclaration(VarDeclaration varDecl, bool isGlobalScope)
    {
        var name = varDecl.Identifier.Name!;
        var rightHandSide = BindExpression(varDecl.RightHandSide);
        Typ? type = null;
        if (varDecl.Type is not null)
        {
            type = _typeScope.GetTypeOrErrorType(varDecl.Type);
            rightHandSide = BindTypeConversion(rightHandSide, type);

            if (type == Typ.Void)
            {
                _diag.ReportTypeVoidIsNotValidHere(varDecl.Type.Location);
            }
        }


        if (varDecl.Type is null && _typeScope.GetActualType(rightHandSide.Type) == Typ.Void)
        {
            _diag.ReportCannotAssignVoidToImplicitlyTypedVariable(varDecl.Identifier, rightHandSide.Location);
        }

        type ??= rightHandSide.Type;
        Variable variable = isGlobalScope
                                ? new GlobalVariableSymbol(name, type)
                                : new LocalVariableSymbol(name, type, _functionStack.TryPeek(out var f) ? f : null!);

        if (!_scope.TryDeclareVariable(variable))
        {
            _diag.ReportNameAlreadyDeclared(varDecl.Identifier);
            return new TypedErrorStatement(varDecl);
        }
        return new TypedVarDeclaration(varDecl, variable, rightHandSide);
    }

    private TypedStatement BindFunctionDeclaration(FuncDeclaration funcDecl, bool isGlobalScope = false)
    {
        if (!isGlobalScope) return BindLocalFunctionDeclaration(funcDecl);
        var nameToken = funcDecl.NameToken;
        var typeParameters = _typeScope.CreateTypeParameterSymbols(funcDecl.TypeParams);

        _typeScope.Push();
        if (_typeScope.AddTypeParametersToScope(typeParameters))
        {
            _typeScope.Pop();
            return new TypedErrorStatement(funcDecl);
        }

        var parameters = _typeScope.CreateParameterSymbols(funcDecl.Params);
        var returnType = _typeScope.GetTypeOrErrorType(funcDecl.ReturnType);

        TypeInformation? ownerTypeInfo = null;
        if (funcDecl.OwnerType is not null)
        {
            if (!_typeScope.TryGetTypeInformation(funcDecl.OwnerType, out ownerTypeInfo))
            {
                _diag.ReportTypeNotFound(funcDecl.OwnerType.ToString(), funcDecl.OwnerType.Location);
                _typeScope.Pop();
                return new TypedErrorStatement(funcDecl);
            }
            var ownerType = ownerTypeInfo.Type;
            if (parameters.Length < 1)
            {
                _diag.ReportMemberFuncNoParameters(funcDecl.Location, funcDecl.NameToken.Name!, ownerType);
            }
            else if (parameters[0].Type is Typ t && !_typeScope.TypeEquality(t, ownerType) && ownerType != Typ.Error)
            {
                _diag.ReportMemberFuncFirstParameterMustMatchOwner(funcDecl.Location, funcDecl.NameToken.Name!, ownerType, t);
            }
        }

        var (functionType, _) = _typeScope.CreateFunctionType(parameters, returnType, typeParameters, isMemberFunc: funcDecl.OwnerType is not null);
        var function = new FunctionSymbol(nameToken, typeParameters,
                                          parameters, functionType,
                                          returnType, ownerType: ownerTypeInfo?.Type);
        var boundDeclaration = new TypedFunctionDeclaration(funcDecl, function);

        _typeScope.Pop();

        if (ownerTypeInfo is not null) _typeScope.AddMember(ownerTypeInfo, new MemberFuncSymbol(function));

        if (!function.IsMemberFunc && !_scope.TryDeclareFunction(function))
        {
            _diag.ReportNameAlreadyDeclared(funcDecl.NameToken);
            return new TypedErrorStatement(funcDecl);
        }
        _unBoundBodyOf[function] = funcDecl.Body;
        return boundDeclaration;
    }

    private TypedStatement BindLocalFunctionDeclaration(FuncDeclaration funcDecl)
    {
        var nameToken = funcDecl.NameToken;
        var typeParameters = _typeScope.CreateTypeParameterSymbols(funcDecl.TypeParams);
        _typeScope.Push();
        if (_typeScope.AddTypeParametersToScope(typeParameters))
        {
            _typeScope.Pop();
            return new TypedErrorStatement(funcDecl);
        }
        if (funcDecl.OwnerType is not null)
        {
            var ownerType = _typeScope.GetTypeOrErrorType(funcDecl.OwnerType);
            _diag.ReportLocalMemberFuncDeclaration(nameToken, funcDecl.OwnerType.Location, ownerType);
        }

        var parameters = _typeScope.CreateParameterSymbols(funcDecl.Params);
        var returnType = _typeScope.GetTypeOrErrorType(funcDecl.ReturnType);

        var (functionType, _) = _typeScope.CreateFunctionType(parameters, returnType, typeParameters);

        var symbol = FunctionFactory.CreateLocalFunction(nameToken, typeParameters, parameters, functionType, returnType);

        if (!_scope.TryDeclareFunction(symbol))
        {
            _diag.ReportNameAlreadyDeclared(funcDecl.NameToken);
            _typeScope.Pop();
            return new TypedErrorStatement(funcDecl);
        }

        var boundBody = BindFunctionBody(symbol, funcDecl.Body);
        _functionToBody[symbol] = boundBody;
        _typeScope.Pop();

        PushFreeVariablesUpwards(symbol);

        //TODO: can we get around this?
        if (symbol.Parameters.Length > MAX_LOCAL_PARAMETERS)
        {
            _diag.ReportTooManyParametersInLocal(symbol, funcDecl.Location, MAX_LOCAL_PARAMETERS);
        }

        return new TypedFunctionDeclaration(funcDecl, symbol);
    }

    private TypedBlockStatement BindFunctionBody(Function function, BlockStatement body, bool lower = true)
    {
        _functionStack.Push(function);
        _scope.PushScope();
        _typeScope.Push();
        foreach (var typeParam in function.TypeParameters)
        {
            //no need to check the return - this has already run on function declaration
            // but we have since lost the scope, so define it again!
            _typeScope.TryAddType(typeParam, out var _);
        }

        TypedBlockStatement boundBody;
        {   /* scope of function body */
            foreach (var @param in function.Parameters)
            {
                _scope.TryDeclareVariable(@param, allowShadowing: true);
            }
            boundBody = BindBlockStatement(body, pushScope: false);
            if (lower) boundBody = LowerAndCheckControlFlow(function, boundBody);
        }

        _typeScope.Pop();
        _scope.PopScope();
        _functionStack.Pop();
        return boundBody;
    }

    private TypedStatement BindIfStatement(IfStatement ifStatement)
    {
        var condition = BindExpression(ifStatement.Condition, Typ.Bool);
        //any scope push happens in bindStatement :)
        var trueBranch = BindStatement(ifStatement.Then);
        var falseBranch = ifStatement.Else is null ? null : BindStatement(ifStatement.Else);
        return new TypedIfStatement(ifStatement, condition, trueBranch, falseBranch);
    }

    private TypedStatement BindWhileStatement(WhileStatement wile)
    {
        var condition = BindExpression(wile.Condition, Typ.Bool);
        var boundContinue = ImmutableArray.CreateBuilder<TypedExpression>(wile.Continue.Count);
        foreach (var cont in wile.Continue)
        {
            var boundCont = BindExpression(cont);
            boundContinue.Add(boundCont);
        }
        _scope.PushScope();
        var boundBody = BindStatement(wile.Body);
        _scope.PopScope();
        return new TypedWhileStatement(wile, condition, boundBody, boundContinue.MoveToImmutable());
    }

    private TypedStatement BindReturnStatement(ReturnStatement ret)
    {
        if (_functionStack.Count == 0)
        {
            _diag.ReportCannotReturnOutsideFunction(ret.ReturnLocation);
            return new TypedErrorStatement(ret);
        }
        var function = _functionStack.Peek();
        TypedExpression? expr = null;

        if (function.Type == Typ.Void)
        {
            if (ret.Expression is not null)
            {
                _diag.ReportReturnWithValueInVoidFunction(ret.ReturnLocation, function);
                return new TypedErrorStatement(ret);
            }
        }
        else
        {
            //we're in a function that returns some value
            if (ret.Expression is null) //if the return does not contain such a value uh oh
            {
                _diag.ReportReturnIsMissingExpression(ret.ReturnLocation, function.ReturnType);
                return new TypedErrorStatement(ret);
            }
            expr = BindTypeConversion(ret.Expression, function.ReturnType);
        }
        return new TypedReturnStatement(ret, expr);
    }

    private TypedStatement BindExprStatement(ExprStatement expr)
    {
        var bound = BindExpression(expr.Expression);
        return new TypedExprStatement(expr, bound);
    }

    private TypedExpression BindExpression(ExpressionNode expression, Typ targetType)
    => BindTypeConversion(expression, targetType);

    private TypedExpression BindExpression(ExpressionNode expression) => BindExpression(expression, expectCallable: false);

    //expectedType is here to push down the expected type for better type inference
    private TypedExpression BindExpression(ExpressionNode expression, bool expectCallable = false, Typ? expectedType = null)
    {
        return expression switch
        {
            CallExpression ce => BindCallExpression(ce),
            AccessExpression ae => BindAccessExpression(ae),
            UnaryExpression ue => BindUnaryExpression(ue),
            BinaryExpression be => BindBinaryExpression(be),
            ListInitExpression le => BindListInitExpression(le),
            ConstExpression ce => BindConstantExpression(ce),
            AssignmentExpression assignment => BindAssignmentExpression(assignment),
            ObjectInitExpression se => BindObjectInitExpression(se),
            FuncTypeApplication application => BindFuncTypeApplication(application, expectCallable),
            LambdaExpression expr => BindLambdaExpression(expr, expectedType),
            ErrorExpression => new TypedErrorExpression(expression),
            _ => throw new NotImplementedException($"{nameof(BindExpression)} failed on ({expression.Location})-'{expression}'")
        };
    }

    private TypedExpression BindFuncTypeApplication(FuncTypeApplication application, bool expectCallable)
    {
        var funcTypeInfo = BindAccessToCallableExpression(
            application.AppliedOn, out var access, out var funcSymbol,
            callImmediately: expectCallable
        );
        if (funcTypeInfo is null) return new TypedErrorExpression(application);

        if(!funcTypeInfo.HasTypeParameters) //FuncTypeApplication only exists if count of appleid type args > 0
        {
            _diag.ReportFunctionCannotBeUsedWithTypeArguments(application.Location, funcTypeInfo.Type);
            return new TypedErrorExpression(application);
        }

        if (funcTypeInfo.TypeParameters.Value.Length != application.TypeParams.Count)
        {
            var expected = funcTypeInfo.TypeParameters.Value.Length;
            _diag.ReportFunctionMismatchingTypeParameters(application.Location,
                                                          application.TypeParams.Count,
                                                          expected);
            return new TypedErrorExpression(application);
        }

        if (funcSymbol is null)
        {
            _diag.ReportFeatureNotImplemented(application.Location, "Cannot apply type arguments to anonymous functions");
            return new TypedErrorExpression(application);
        }

        // TypeParameters of the original function can be retrieved from the TypedTypeApplication
        List<Typ> typeArgs = [];
        foreach (var typeParam in application.TypeParams)
        {
            var typeArg = _typeScope.GetTypeOrErrorType(typeParam);
            typeArgs.Add(typeArg);
            if (typeArg == Typ.Void)
            {
                _diag.ReportFunctionIllegalVoidTypeArgument(funcSymbol, typeParam.Location);
                return new TypedErrorExpression(application);
            }
        }
        var specailized = CreateSpecializedFunction(funcTypeInfo, funcSymbol, application.Location, typeArgs);

        return new TypedFuncTypeApplication(application, access, specailized);
    }

    //Nullable typeArguments because you may want to call a generic function "id<T>(T t)" by doing just "id(1)"
    //  which is then inferred to id<int>(1);
    private FunctionTypeApp CreateSpecializedFunction(
        FunctionTypeInformation funcInfo,
        Function specalizedFrom,
        TextLocation location,
        List<Typ>? typeArguments = null
    )
    {
        if (typeArguments is not null && funcInfo.HasTypeParameters && funcInfo.TypeParameters.Value.Length != typeArguments.Count)
            throw new Exception($"Compiler bug - do not allow inferring parameters when any are explicitly defined");

        if (!funcInfo.HasTypeParameters)
            throw new Exception($"Compiler bug - cannot specialize a non-generic function");

        var funcInfoParameters = funcInfo.Parameters;
        var funcInfoTypeParameters = funcInfo.TypeParameters.Value;
        var instantiatedParameters = ImmutableArray.CreateBuilder<ParameterName>(funcInfo.Parameters.Count);
        var instantiatedTypeParameters = new List<Typ>();

        //FIXME: Honestly, a rewrite from typesymbol to a typeId is due...
        //       => pretty nasty using strings - but type parameters are unique within a function so should be fine... 
        var typeParametersMap = new Dictionary<string, Typ>();
        // We have to create a concrete version of the definition. Any TypeParameterSymbol is replaced by its concrete...
        for (int i = 0; i < funcInfoTypeParameters.Length; i++)
        {
            var typeParam = funcInfoTypeParameters[i];
            var concrete = typeArguments?[i] ?? _typeScope.CreatePlacerHolderType();
            instantiatedTypeParameters.Add(concrete);
            typeParametersMap[typeParam.Name] = concrete;
        }

        //Let's also concretize the actual parameters + return type
        var concreteReturn = _typeScope.MakeConcrete(funcInfo.ReturnType, typeParametersMap, location);
        for (int i = 0; i < funcInfoParameters.Count; i++)
        {
            var paramType = funcInfoParameters[i];
            var concrete = _typeScope.MakeConcrete(paramType, typeParametersMap, location);
            instantiatedParameters.Add(new ParameterSymbol("$"+i, concrete, i));
        }

        var concreteParameters = instantiatedParameters.MoveToImmutable();
        var (specializedFunctionType, _) = _typeScope.CreateFunctionType(concreteParameters, concreteReturn, isMemberFunc: funcInfo.IsMemberFunc);
        var specailized = new SpecializedFunctionSymbol(specalizedFrom, instantiatedTypeParameters,
                                                        concreteParameters, specializedFunctionType,
                                                        concreteReturn, location);
        return specailized;
    }

    private TypedExpression BindAssignmentExpression(AssignmentExpression assignment)
    {
        var boundAccess = BindAccess(assignment.Access, expectWriteable: true);
        if (boundAccess is TypedExprAccess)
        {
            _diag.ReportInvalidLeftSideOfAssignment(assignment.Location);
            return new TypedErrorExpression(assignment);
        }
        if (boundAccess is TypedSubscriptAccess sa)
        {
            var targetType = sa.Target.Type;
            if (targetType == Typ.String)
                _diag.ReportSubscriptTargetIsReadOnly(targetType, assignment.Access.Location);
        }
        if (boundAccess is TypedMemberAccess bma && bma.Member.IsReadOnly)
        {
            //TODO: Should we create error state instead?
            _diag.ReportCannotAssignToReadonlyMember(bma.Target.Type, bma.Member.Name, assignment.Access.Location);
        }
        var boundRightHandSide = BindTypeConversion(assignment.RightHandSide, boundAccess.Type);
        return new TypedAssignmentExpression(assignment, boundAccess, boundRightHandSide);
    }

    private TypedExpression BindCallExpression(CallExpression ce)
    {
        //We have reached a cast 'bool(25)' or 'int(true)' or 'string(2555)'
        if (ce.Arguments.Count == 1 && ce.Called is AccessPredefinedType predefined)
        {
            var predefinedType = _typeScope.GetTypeOrErrorType(predefined.Type);
            return BindTypeConversion(ce.Arguments[0], predefinedType, allowExplicit: true);
        }
        var funcTypeInfo = BindAccessToCallableExpression(ce.Called, out var accessToCall, out var calledFuncSymbol);

        if (funcTypeInfo is null) return new TypedErrorExpression(ce);

        var typeArgEnv = ImmutableDictionary<Typ, Typ>.Empty;
        if (funcTypeInfo.HasTypeParameters && funcTypeInfo.TypeParameters.Value.Length > 0)
        {
            if (calledFuncSymbol is null)
            {
                _diag.ReportFeatureNotImplemented(ce.Location, "Cannot call generic functions that are not applied at call");
                return new TypedErrorExpression(ce);
            }
            if (calledFuncSymbol is not FunctionTypeApp specialized)
            {
                calledFuncSymbol = specialized = CreateSpecializedFunction(funcTypeInfo, calledFuncSymbol, ce.Location);
            }
            typeArgEnv = specialized.TypeParameters.Zip(specialized.TypeArguments).ToImmutableDictionary(kv => kv.First, kv => kv.Second);
            funcTypeInfo = (FunctionTypeInformation)_typeScope.GetTypeInformationOrThrow(specialized.Type);
            accessToCall = new TypedExprAccess(new TypedFuncTypeApplication(ce, accessToCall, specialized));
        }

        //account for implicit 'self' argument in methods
        var argsSize = ce.Arguments.Count + accessToCall switch {
            TypedMemberAccess { Target: TypedTypeAccess or TypedPredefinedTypeAccess } => 0,
            TypedExprAccess {
                Expression: TypedFuncTypeApplication {
                    Access: TypedMemberAccess {
                        Target: TypedTypeAccess or TypedPredefinedTypeAccess } } } => 0,
            _ when funcTypeInfo.IsMemberFunc => 1,
            _ => 0
        };

        if (argsSize != funcTypeInfo.Parameters.Count)
        {
            _diag.ReportFunctionCallMismatchArguments(ce.Called.Location, ce.Called.ToString(), funcTypeInfo.Parameters.Count, argsSize);
            return new TypedErrorExpression(ce);
        }

        var arguments = ImmutableArray.CreateBuilder<TypedExpression>(argsSize);
        if (funcTypeInfo.IsMemberFunc && accessToCall is not TypedFuncAccess)
        {
            TypedMemberAccess? bma = accessToCall switch
            {
                TypedMemberAccess b => b,
                TypedExprAccess { Expression: TypedFuncTypeApplication { Access: TypedMemberAccess b } } => b,
                _ => null
            };
            if (bma is { Target: not TypedTypeAccess, Member: MemberFunc })
            {
                var synthAcess = new TypedAccessExpression(ce, bma.Target);
                var boundSelfArg = BindTypeConversion(synthAcess, funcTypeInfo.Parameters[0]);
                arguments.Add(boundSelfArg);
            }
        }

        //startIndex is 1 if we have a member function, 0 otherwise
        var startIndex = argsSize - ce.Arguments.Count;
        for (int i = startIndex; i < argsSize; i++)
        {
            arguments.Add(BindTypeConversion(ce.Arguments[i-startIndex], funcTypeInfo.Parameters[i]));
        }

        //After all unifies have happend
        if (calledFuncSymbol is FunctionTypeApp sfs)
        {
            var voidTypeArg = sfs.TypeArguments.FirstOrDefault(t => _typeScope.GetActualType(t) == Typ.Void);
            if(voidTypeArg is not null)
            {
                _diag.ReportFunctionIllegalVoidTypeArgument(calledFuncSymbol, ce.Location);
                return new TypedErrorExpression(ce);
            }
        }


        return new TypedCallExpression(ce, accessToCall, arguments.MoveToImmutable(), funcTypeInfo.ReturnType, typeArgEnv);
    }

    private TypedExpression BindAccessExpression(AccessExpression ae)
    {
        var boundAccess = BindAccess(ae.Access);
        if (boundAccess is TypedInvalidAccess) return new TypedErrorExpression(ae);
        return new TypedAccessExpression(ae, boundAccess.Type, boundAccess);
    }

    /*
        immediateCall  : indicates whether the access is to be called immediately
        allowGeneric   : indicates whether the caller is going to apply generic type parameters or not
        expectWriteable: indicates whether we are in a writeablt context (left hand side of assignment)     
    */
    private TypedAccess BindAccess(
        Access access, bool immediateCall = false,
        bool allowGeneric = false, bool expectWriteable = false)
    {
        switch (access)
        {
            case NameAccess na:
                {
                    if (_scope.TryLookup(na.Name, out var symbol))
                    {
                        if (symbol is Function func)
                        {
                            if (!allowGeneric && func.TypeParameters.Length > 0)
                            {
                                _diag.ReportFeatureNotImplemented(access.Location, "Cannot use generic functions without applying type parameters");
                                return new TypedInvalidAccess();
                            }
                            return new TypedFuncAccess(func);
                        }

                        if (symbol is Variable variable)
                        {
                            //Have we reached a free variable?
                            if (_functionStack.TryPeek(out var currentFunction) && 
                                variable is ScopedVariableSymbol scoped && scoped.BelongsToOrThrow != currentFunction)
                            {
                                var fv = currentFunction.FreeVariables;
                                //Create a new mapping for this free variable
                                if (!fv.TryGetValue(scoped, out var local))
                                {
                                    fv[scoped] = local = new LocalVariableSymbol(scoped.Name, scoped.Type, currentFunction);
                                }
                                variable = local;

                                if (expectWriteable)
                                {
                                    _diag.ReportVariablesCapturedByClosureAreLocal(na.Location, na.Name);
                                }
                            }
                            return new TypedNameAccess(variable);
                        }
                    }
                    if (_typeScope.TryGetType(na.Name, out var type))
                        return new TypedTypeAccess(type);

                    _diag.ReportNameDoesNotExist(na.Location, na.Name);
                    return new TypedInvalidAccess();
                }
            case AccessPredefinedType predefined:
                {
                    var type = _typeScope.GetTypeOrErrorType(predefined.Type);
                    return new TypedPredefinedTypeAccess(type);
                }
            case MemberAccess ma:
                {
                    var boundTarget = BindAccess(ma.Target);
                    var boundTargetType = _typeScope.GetActualType(boundTarget.Type);
                    if (boundTargetType == Typ.Error || ma.MemberToken.Name is null)
                        return new TypedInvalidAccess();

                    if (!_typeScope.TryFindMember(boundTargetType, ma.MemberToken.Name!, out var boundMember))
                    {
                        _diag.ReportCouldNotFindMemberForType(ma.Location, boundTargetType, ma.MemberToken.Name);
                        return new TypedInvalidAccess();
                    }
                    if (boundMember is MemberFunc fs && !immediateCall)
                    {
                        if (boundTargetType.IsValueType)
                        {
                            //TODO: could be cool to just lock in the '2' in 'var twoStr = 2.toString();'
                            _diag.ReportFeatureNotImplemented(ma.Location, "Cannot create closures for methods on value types");
                            return new TypedInvalidAccess();
                        }
                        if (fs.Function.TypeParameters.Length > 0)
                        {
                            if (fs.Function.Parameters.Length == 0
                                 || _typeScope.GetTypeInformation(fs.Function.Parameters[0].Type) is not GenericTypeInformation selfType
                                 || _typeScope.GetTypeInformation(boundTarget.Type) is not GenericTypeInformation boundTargetInfo)
                            {
                                _diag.ReportGenericMethodCannotBeUsedWithoutTypeArgumentsForNonGenericType(
                                    ma.Location, fs.Function, boundTargetType
                                );
                                return new TypedInvalidAccess();
                            }

                            if (!allowGeneric && fs.Function.TypeParameters.Length != boundTargetInfo.TypeArguments.Count)
                            {
                                _diag.ReportCannotInferTypeArgumentsForGenericMethodAccess(ma.Location, fs.Function);
                                return new TypedInvalidAccess();
                            }
                            if (allowGeneric)
                            {
                                _diag.ReportFeatureNotImplemented(ma.Location, "Cannot use generic methods with explicit type arguments yet");
                                return new TypedInvalidAccess();
                            }
                            if (selfType.TypeArguments.Count != boundTargetInfo.TypeArguments.Count)
                                throw new Exception($"Compiler bug - mismatching type argument counts when trying to infer args of {fs.Function} defined on {selfType.Type} and applied to {boundTargetInfo.Type}");
                            var (specializedFuncType, specailized) = InferMethodClosure(ma, fs, selfType, boundTargetInfo);
                            return new TypedFuncAccess(boundTarget, specailized, specializedFuncType);
                        }

                        //TODO: Please, put the "target" into the free variables, so we can reuse closure logic!
                        //TODO: Use the type information instead of function symbol
                        var (funcType, _) = _typeScope.CreateFunctionType(
                            fs.Function.Parameters.Skip(1).Select(p => p.Type).ToImmutableArray(),
                            fs.Function.ReturnType,
                            fs.Function.TypeParameters,
                            isMemberFunc: false
                        );
                        return new TypedFuncAccess(boundTarget, fs.Function, funcType);
                    }
                    return new TypedMemberAccess(boundTarget, boundMember);
                }
            case ExprAccess exprAccess:
                {
                    var expr = BindExpression(exprAccess.Expression, expectCallable: immediateCall);
                    return new TypedExprAccess(expr);
                }
            case SubscriptAccess sa:
                {
                    var boundTarget = BindAccess(sa.Target);
                    if (_typeScope.IsSubscriptable(boundTarget.Type, out var resultType))
                    {
                        var boundIndexExpr = BindExpression(sa.Index);
                        return new TypedSubscriptAccess(boundTarget, boundIndexExpr, resultType);
                    }
                    _diag.ReportCannotSubscriptIntoType(sa.Location, boundTarget.Type);
                    return new TypedInvalidAccess();
                }
            case InvalidAccess:
                return new TypedInvalidAccess();
            default:
                throw new NotImplementedException($"Binder doesn't allow: BindAccess of '{access}' yet");
        }
    }

    private (Typ, FunctionTypeApp) InferMethodClosure(
        MemberAccess ma, MemberFunc fs,
        GenericTypeInformation selfType, GenericTypeInformation boundTargetInfo)
    {
        if (selfType.TypeArguments.Count != boundTargetInfo.TypeArguments.Count)
            throw new Exception($"Compiler bug - mismatching type argument counts when trying to infer args of {fs.Function} defined on {selfType.Type} and applied to {boundTargetInfo.Type}");

        var toReplace = new Dictionary<string, Typ>();
        foreach (var (selfArgType, boundArgType) in selfType.TypeParameters!.Value.Zip(boundTargetInfo.TypeArguments))
        {
            toReplace[selfArgType.Name] = boundArgType;
        }
        var validTypeParams = ImmutableArray.CreateBuilder<Typ>();
        foreach (var tp in fs.Function.TypeParameters)
        {
            if (!toReplace.ContainsKey(tp.Name))
            {
                toReplace[tp.Name] = tp;
                validTypeParams.Add(tp);
            }
        }

        var cntParam = fs.Function.Parameters.Length - 1;

        var funcReturnType = _typeScope.MakeConcrete(fs.Function.ReturnType, toReplace, ma.Location);
        var functionParams = ImmutableArray.CreateBuilder<Typ>(cntParam);
        foreach (var param in fs.Function.Parameters.Skip(1))
        {
            var concreteParamType = _typeScope.MakeConcrete(param.Type, toReplace, ma.Location);
            functionParams.Add(concreteParamType);
        }

        var (specializedFuncType, specailizedFuncInfo) = _typeScope.CreateFunctionType(
            functionParams.MoveToImmutable(),
            funcReturnType,
            validTypeParams.ToImmutable(),
            isMemberFunc: false
        );
        var parameterSymbols = ImmutableArray.CreateBuilder<ParameterName>(cntParam);
        for (int i = 0; i < cntParam; i++)
        {
            var oldParam = fs.Function.Parameters[i + 1];
            var paramType = specailizedFuncInfo.Parameters[i];
            parameterSymbols.Add(new ParameterSymbol(oldParam.Name, paramType, oldParam.Placement));
        }
        
        var specialized = new SpecializedFunctionSymbol(
            fs.Function,
            boundTargetInfo.TypeArguments,
            parameterSymbols.MoveToImmutable(),
            specializedFuncType,
            funcReturnType,
            ma.Location
        );
        return (specializedFuncType, specialized);
    }

    private TypedExpression BindUnaryExpression(UnaryExpression ue)
    {
        var bound = BindExpression(ue.Expression);
        if (bound.Type == Typ.Error)
        {
            return new TypedErrorExpression(ue);
        }
        var boundOperator = TypedUnaryOperator.Bind(_typeScope, ue.Operator.Kind, bound);
        if (boundOperator is null)
        {
            _diag.ReportUnaryOperatorCannotBeApplied(ue.Location, ue.Operator, bound.Type);
            return new TypedErrorExpression(ue);
        }
        return new TypedUnaryExpression(ue, boundOperator, bound);
    }

    private TypedExpression BindBinaryExpression(BinaryExpression binaryExpr)
    {
        var boundLeft = BindExpression(binaryExpr.Left);
        var boundRight = BindExpression(binaryExpr.Right);
        if (boundLeft.Type == Typ.Error || boundRight.Type == Typ.Error)
        {
            //this mutes any errors that follow as a result of left/right being errors
            return new TypedErrorExpression(binaryExpr);
        }
        _typeScope.Unify(boundLeft.Type, boundRight.Type);
        var boundOperator = TypedBinaryOperator.Bind(_typeScope, binaryExpr.Operator.Kind, boundLeft, boundRight);
        if (boundOperator is null)
        {
            _diag.ReportBinaryOperatorCannotBeApplied(binaryExpr.Location, binaryExpr.Operator, boundLeft.Type, boundRight.Type);
            return new TypedErrorExpression(binaryExpr);
        }
        return new TypedBinaryExpression(binaryExpr, boundLeft, boundOperator, boundRight);
    }

    private TypedExpression BindListInitExpression(ListInitExpression le)
    {
        if (le.IsEmptyList)
        {
            Typ inner;
            //It was an implicitly typed empty list []
            if (le.ElementType is null) inner = _typeScope.CreatePlacerHolderType();
            else inner = _typeScope.GetTypeOrErrorType(le.ElementType);

            var type = _typeScope.GetOrCreateListType(inner);
            return new TypedListExpression(le, type, ImmutableArray<TypedExpression>.Empty);
        }

        var elements = ImmutableArray.CreateBuilder<TypedExpression>(le.Elements.Count);
        Typ? innerType = null;
        foreach (var elm in le.Elements)
        {
            var bound = BindExpression(elm);
            innerType ??= bound.Type;
            var conversion = BindTypeConversion(bound, innerType);
            elements.Add(conversion);
        }
        var initListType = _typeScope.GetOrCreateListType(innerType!);
        return new TypedListExpression(le, initListType, elements.MoveToImmutable());
    }

    private static TypedExpression BindConstantExpression(ConstExpression ce)
    {
        var type = ce.Value switch
        {
            IntConstant => Typ.Int,
            BoolConstant => Typ.Bool,
            StringConstant => Typ.String,
            NullConstant => Typ.Null,
            _ => throw new NotImplementedException($"'{nameof(BindConstantExpression)}' doesn't know about '{ce.Value}'"),
        };
        return new TypedConstantExpression(ce, type);
    }

    private TypedExpression BindObjectInitExpression(ObjectInitExpression se)
    {
        Typ type;
        if (!_typeScope.TryGetTypeInformation(se.ObjectType, out var typeInfo))
        {
            _diag.ReportTypeNotFound(se.Name, se.ObjectType.Location);
            type = Typ.Error;
        }
        else type = typeInfo.Type;

        if (type == Typ.Int || type == Typ.Bool || type == Typ.String
           || typeInfo is TypeParamaterInformation || typeInfo is FunctionTypeInformation)
        {
            //The "name" part of struct init is not an identifier, for example: "new int {...};"
            //TODO: Do we want to allow "int x = new int{5};"?
            _diag.ReportCannotInstantiateTypeWithNew(type, se.Location);
            return new TypedErrorExpression(se);
        }
        var members = ImmutableArray.CreateBuilder<(Member, TypedExpression)>(se.Members.Count);
        foreach (var (mNameToken, mExpr) in se.Members)
        {
            var mName = mNameToken.Name;
            TypedExpression bound;
            if (_typeScope.TryFindMember(type, mName, out var memberSymbol))
            {
                bound = BindExpression(mExpr);
                bound = BindTypeConversion(bound, memberSymbol.Type);
            }
            else
            {
                bound = new TypedErrorExpression(mExpr);
                memberSymbol = ErrorMember.Instance;
                _diag.ReportTypeHasNoSuchMember(type, mNameToken);
            }
            ;
            members.Add((memberSymbol, bound));
        }
        return new TypedObjectInitExpression(se, type, members.MoveToImmutable());
    }

    private TypedExpression BindLambdaExpression(LambdaExpression expr, Typ? expectedType)
    {
        //Check if parameters mixed explicit types and implicit types
        bool seenImplicit = false, seenExplicit = false;
        foreach (var p in expr.Parameters)
        {
            if (p.type is null) seenImplicit = true;
            else seenExplicit = true;
        }
        if(seenImplicit && seenExplicit)
            _diag.ReportMixImplicitAndExplicitLambdaParameters(expr.Location);

        var (lambdaType, _) = _typeScope.CreateLambdaFunctionType(expr, out var parameters, out var returnType, expectedType);
        var lambdaSymbol = FunctionFactory.CreateLambda(expr.Location, parameters, lambdaType, returnType);

        var lambdaBody = BindFunctionBody(lambdaSymbol, expr.Body, lower: false);
        if (_typeScope.GetTypeInformation(returnType) is PlaceHolderInformation)
        {
            //We weren't able to infer the return type - make it void
            _typeScope.Unify(returnType, Typ.Void);
        }
        _functionToBody[lambdaSymbol] = LowerAndCheckControlFlow(lambdaSymbol, lambdaBody);
        
        PushFreeVariablesUpwards(lambdaSymbol);

        //TODO: can we get around this?
        if (lambdaSymbol.Parameters.Length > MAX_LOCAL_PARAMETERS)
        {
            _diag.ReportTooManyParametersInLocal(lambdaSymbol, expr.Location, MAX_LOCAL_PARAMETERS);
        }

        return new TypedLambdaExpression(expr, lambdaSymbol);
    }

    private TypedExpression BindTypeConversion(ExpressionNode expr, Typ to, bool allowExplicit = false)
    {
        var boundExpression = BindExpression(expr, expectedType: to);
        return BindTypeConversion(boundExpression, to, allowExplicit);
    }

    private TypedExpression BindTypeConversion(TypedExpression expr, Typ to, bool allowExplicit = false)
    {
        _typeScope.Unify(expr.Type, to);

        var conversion = Conversion.GetConversion(expr.Type, to, _typeScope.TypeEquality);
        if (!conversion.Exists)
        {
            if (to != Typ.Error && expr.Type != Typ.Error)
            {
                var actualTo = _typeScope.GetActualType(to);
                var actualFrom = _typeScope.GetActualType(expr.Type);
                _diag.ReportCannotConvertToType(expr.Location, actualTo, actualFrom);
            }
            return new TypedErrorExpression(expr.Node);
        }
        if (conversion.IsExplicit && !allowExplicit)
        {
            _diag.ReportCannotImplicitlyConvertToType(expr.Location, to, expr.Type);
            return new TypedErrorExpression(expr.Node);
        }
        if (conversion.IsIdentity)
            return expr;
        return new TypedTypeConversionExpression(expr.Node, to, expr);
    }

    private FunctionTypeInformation? BindAccessToCallableExpression(
        Access access, out TypedAccess accessSymbol,
        out Function? symbol,
        bool callImmediately = true, bool allowGeneric = true)
    {
        symbol = null;
        accessSymbol = BindAccess(access, immediateCall: callImmediately, allowGeneric: allowGeneric);
        if (accessSymbol is TypedInvalidAccess) return null;
        var typeInfo = _typeScope.GetTypeInformation(accessSymbol.Type);
        if (typeInfo is null || typeInfo.Type == Typ.Error) return null;

        if (typeInfo is not FunctionTypeInformation funcInfo)
        {
            _diag.ReportExpectedFunctionName(access.Location);
            return null;
        }
        
        symbol = accessSymbol switch
        {
            TypedFuncAccess acc => acc.Func,
            TypedMemberAccess { Member: MemberFunc acc } => acc.Function,
            TypedExprAccess { Expression: TypedFuncTypeApplication app } => app.Specialized,
            _ => null
        };
        return funcInfo;
    }

    private void PushFreeVariablesUpwards(Function target)
    {
        //Create a copy - so we can remove from the original ... oof
        if (target.FreeVariables.Count == 0) return;

        var fvMap = target.FreeVariables.ToDictionary();
        var missingLinkUpwards = target.FreeVariables.Keys.ToHashSet();
        foreach (var func in _functionStack)
        {
            if (func.IsGlobal) continue;
            foreach (var (v, l) in fvMap)
            {
                if (v.BelongsTo != func && !func.FreeVariables.ContainsKey(v))
                    func.FreeVariables[v] = new LocalVariableSymbol(l.Name, l.Type, func);

                if (func.FreeVariables.TryGetValue(v, out var upperLocal) && missingLinkUpwards.Remove(v))
                {
                    target.FreeVariables.Remove(v);
                    target.FreeVariables[upperLocal] = l;
                }
            }
        }
    }

    private TypedBlockStatement LowerAndCheckControlFlow(Function func, TypedBlockStatement blockStatement)
    {
        blockStatement = Lowerer.LowerBody(func, blockStatement, _typeScope);

        if (!ControlFlowGraph.AllPathsReturn(blockStatement))
            _diag.ReportNotAllCodePathsReturn(func);
        return blockStatement;
    }    
}