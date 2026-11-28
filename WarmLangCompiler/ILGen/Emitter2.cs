using System.Collections.Immutable;
using Mono.Cecil;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using WarmLangCompiler.Builtins;
using WarmLangUtility.ErrorReporting;

using static WarmLangCompiler.ILGen.EmitterTypHelpers;
using static WarmLangAST.Typs.Typ.WithNoLocation;
using static WarmLangAST.Typed.TypedBinaryOperatorKind;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
using WarmLangCompiler.Typed.Lower;
using WarmLangAST;
using System.Diagnostics.CodeAnalysis;
using WarmLangUtility;

namespace WarmLangCompiler.ILGen;

public class Emitter
{
    private readonly ErrorWarrningBag _diag;
    private readonly ILogger _logger;
    private readonly bool _debug;
    private readonly TypedProgram _typedProgram;

    private readonly ImmutableDictionary<Function, MethodReference> _builtInFunctions;
    private readonly MethodReference _stringConcat, _stringEqual, _stringSubscript;
    private readonly MethodReference _objectEquals, _objectCtor, _wlEquals, _wlToString;
    private readonly MethodReference _int32parse;

    private readonly Dictionary<Function, MethodDefinition> _funcs;
    private readonly Stack<FunctionBodyState> _bodyStateStack;
    public FunctionBodyState BodyState => _bodyStateStack.Peek();

    private static readonly string WARM_LANG_NAMESPACE = "";
    private readonly TypeDefinition _globalsType;
    private readonly Dictionary<Variable, FieldDefinition> _globals;

    private readonly Dictionary<Typ, WLTypeInformation> _typeInfoOf;

    //mono.cecil stuff?
    private AssemblyDefinition _assemblyDef;
    private TypeDefinition _program;
    private AssemblyDefinition _mscorlib;

    private readonly CilTypeManager _cilTypeManager;
    private readonly ITypeContext _typeCtx;
    private readonly ListMethodHelper _listMethods;
    private TypeReference CilTypeOf(Typ type) => _cilTypeManager.GetType(type);

    public static void EmitProgram(string outfile, TypedProgram program, ErrorWarrningBag diag, ILogger logger, bool debug = false)
    {
        var emitter = new Emitter(diag, logger, program, debug);
        emitter.EmitProgram(outfile, program);
    }

    private Emitter(ErrorWarrningBag diag, ILogger logger, TypedProgram program, bool debug = false)
    {
        _debug = debug;
        _logger = logger;
        _diag = diag;
        _funcs = new();
        _bodyStateStack = new();
        _globals = new();
        _typeInfoOf = new();
        _typedProgram = program;

        // IL -> ".assembly 'App' {}"
        var assemblyName = new AssemblyNameDefinition("App", new Version(1, 0));
        _assemblyDef = AssemblyDefinition.CreateAssembly(assemblyName, "warmlang", ModuleKind.Console);

        // IL -> ".assembly extern mscorlib {}"
        _mscorlib = ReadMscorlib();
        _cilTypeManager = new(_assemblyDef, program.TypeContext, _diag, _mscorlib);
        _typeCtx = program.TypeContext;
        _listMethods = _cilTypeManager.ListHelper;
        foreach (var type in BuiltInTypes())
        {
            foreach (var module in _mscorlib.Modules)
            {
                var t = module.GetType(type.ToCilName());
                if (t is not null)
                {
                    var typeRef = _assemblyDef.MainModule.ImportReference(t);
                    _cilTypeManager.Add(type, typeRef);
                    break;
                }
            }
        }

        // IL -> ".class private auto ansi beforefieldinit abstract sealed Program extends [mscorlib]System.Object {"
        var systemObject = _assemblyDef.MainModule.ImportReference(CilTypeOf(CILBaseTypeSymbol));
        _program = new TypeDefinition(WARM_LANG_NAMESPACE, "Program", TypeAttributes.Abstract | TypeAttributes.Sealed, systemObject);
        _assemblyDef.MainModule.Types.Add(_program);

        _globalsType = CreateGlobalsType(systemObject);
        _assemblyDef.MainModule.Types.Add(_globalsType);

        _builtInFunctions = ResolveBuiltInMethods(_mscorlib);


        var dotnetString = _mscorlib.MainModule.GetType("System.String");
        _stringConcat = GetMethodFromTypeDefinition(dotnetString, "Concat", GetCilParamNames(TypString, TypString));
        _stringEqual = GetMethodFromTypeDefinition(dotnetString, "op_Equality", GetCilParamNames(TypString, TypString));
        _stringSubscript = GetMethodFromTypeDefinition(dotnetString, "get_Chars", GetCilParamNames(Int));

        var dotnetObject = _mscorlib.MainModule.GetType("System.Object");
        _objectEquals = GetMethodFromTypeDefinition(dotnetObject, "Equals", GetCilParamNames(CILBaseTypeSymbol, CILBaseTypeSymbol));
        _objectCtor = GetMethodFromTypeDefinition(dotnetObject, ".ctor", GetCilParamNames());

        var dotnetint32 = _mscorlib.MainModule.GetType(CilTypeOf(Int).FullName);
        _int32parse = GetMethodFromTypeDefinition(dotnetint32, "Parse", GetCilParamNames(TypString));

        // Needed for the implemenatation of __wl_tostring
        var dotnetConvert = _mscorlib.MainModule.GetType("System.Convert");
        var toStringConvert = GetMethodFromTypeDefinition(dotnetConvert, "ToString", GetCilParamNames(CILBaseTypeSymbol));

        var functionHelper = new WLRuntimeFunctionHelper(_program, _mscorlib,
                                                         _assemblyDef, _stringEqual,
                                                         _objectEquals, toStringConvert,
                                                         _stringConcat, _cilTypeManager);

        _wlEquals = functionHelper.WLEquals;
        _wlToString = functionHelper.WLToString;
    }

    private ImmutableDictionary<Function, MethodReference> ResolveBuiltInMethods(AssemblyDefinition mscorlib)
    {
        var builder = ImmutableDictionary.CreateBuilder<Function, MethodReference>();
        var dotnetConsole = mscorlib.MainModule.GetType("System.Console");
        builder[BuiltInFunctions.StdWriteLine] = GetMethodFromTypeDefinition(dotnetConsole, "WriteLine", GetCilParamNames(TypString));
        builder[BuiltInFunctions.StdWrite] = GetMethodFromTypeDefinition(dotnetConsole, "Write", GetCilParamNames(TypString));
        builder[BuiltInFunctions.StdWriteC] = GetMethodFromTypeDefinition(dotnetConsole, "Write", ["System.Char"]);
        builder[BuiltInFunctions.StdRead] = GetMethodFromTypeDefinition(dotnetConsole, "ReadLine", GetCilParamNames());
        builder[BuiltInFunctions.StdClear] = GetMethodFromTypeDefinition(dotnetConsole, "Clear", GetCilParamNames());
        var dotnetString = mscorlib.MainModule.GetType("System.String");
        builder[BuiltInFunctions.StrLen] = GetMethodFromTypeDefinition(dotnetString, "get_Length", GetCilParamNames());
        return builder.ToImmutable();
    }
    private MethodReference GetMethodFromTypeDefinition(TypeDefinition type, string methodName, string[] parameterTypes)
    {
        var methods = type.Methods
                      .Where(m => m.Name == methodName && m.Parameters.Count == parameterTypes.Length)
                      .ToArray();
        if (methods.Length == 0)
        {
            _diag.ReportRequiredMethodProblems(type.Name, methodName, parameterTypes);
            return null!;
        }

        foreach (var method in methods)
        {
            var allParamsMatch = true;
            for (int i = 0; i < parameterTypes.Length && allParamsMatch; i++)
            {
                var expectedParam = parameterTypes[i];
                var foundParam = method.Parameters[i].ParameterType.FullName;
                if (expectedParam != foundParam)
                    allParamsMatch = false;
            }
            if (!allParamsMatch)
                continue;
            return _assemblyDef.MainModule.ImportReference(method);
        }
        _diag.ReportRequiredMethodProblems(type.Name, methodName, parameterTypes);
        return null!;
    }

    private static AssemblyDefinition ReadMscorlib()
    {
        //TODO: Add a way for the user of compiler to specify path to dll, AND look through other versions of folder structure
#if OS_LINUX
        const string LINUX_PATH = "/usr/lib/mono/4.8-api/mscorlib.dll";
        if (File.Exists(LINUX_PATH))
            return AssemblyDefinition.ReadAssembly(LINUX_PATH);
#elif OS_WINDOWS
            const string WINDOWS_PATH = @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscorlib.dll";
            if(File.Exists(WINDOWS_PATH))
                return AssemblyDefinition.ReadAssembly(WINDOWS_PATH);
#endif
        throw new NotImplementedException($"-- Compiler couldn't find 'mscorlib' allow user to specify mscorlib.dll location ---");
    }

    private TypeDefinition CreateGlobalsType(TypeReference systemObject)
    {
        var globalsType = new TypeDefinition(WARM_LANG_NAMESPACE, "GLOBALS",
                                                            TypeAttributes.AnsiClass | TypeAttributes.BeforeFieldInit
                                                            | TypeAttributes.Public | TypeAttributes.Abstract
                                                            | TypeAttributes.Sealed, systemObject);
        var globalConstructor = new MethodDefinition(".cctor", MethodAttributes.Private | MethodAttributes.HideBySig
                                                               | MethodAttributes.RTSpecialName | MethodAttributes.SpecialName
                                                               | MethodAttributes.Static, CilTypeOf(TypVoid));
        globalsType.Methods.Add(globalConstructor);
        return globalsType;
    }

    private void EmitProgram(string outfile, TypedProgram program)
    {
        if (_diag.AnyError())
            return; //something went wrong in constructor

        if (program.Main is null)
        {
            _diag.ReportNoMainFunction();
            return;
        }

        foreach (var (name, info) in program.TypeContext.GetDeclaredTypesAndNames()) EmitTypeDeclaration(name, info);

        foreach (var (name, info) in program.TypeContext.GetDeclaredTypesAndNames()) EmitTypeMembers(name, info);

        foreach (var (func, _) in program.Functions)
        {
            if (func is Method) continue; //methods are emitted with their owner type
            EmitFunctionDeclaration(func);
        }

        // EmitGenericTypeInstancesFromProgram(program);

        var globalsProcessor = _globalsType.Methods[0].Body.GetILProcessor();
        foreach (var globalVar in program.GlobalVariables)
        {
            EmitGlobalVariableDeclaration(globalsProcessor, globalVar);
        }
        globalsProcessor.Emit(OpCodes.Ret);
        globalsProcessor.Body.OptimizeMacros();

        //program.TypeMemberInformation still holds all the type information
        //GetFunctionSymbols just skips the need for multiple loops (for now at least)
        foreach (var (func, body) in program.Functions)
        {
            EmitFunctionBody(func, body);
        }

        var main = _funcs[program.Main];

        _assemblyDef.EntryPoint = main;
        _assemblyDef.Write(outfile);
    }

    private void EmitFunctionBody(Function func, TypedBlockStatement body)
    {
        var funcDefintion = _funcs[func];
        var ilProcessor = funcDefintion.Body.GetILProcessor();

        var thisState = new FunctionBodyState(func);
        _bodyStateStack.Push(thisState);

        ICollection<TParameter>? methodOwnerTypeParams = null;
        IGenericParameterProvider? methodOwnerType = null;
        if (func is Method or FunctionTypeApp { SpecializedFrom: Method })
        {
            var method = func is FunctionTypeApp f ? (Method)f.SpecializedFrom : (Method) func;
            if (_typeCtx.TryGetType(method.OwnerType, out var info) && info.HasTypeParameters)
            {
                _cilTypeManager.PushGenericParameters(
                    methodOwnerTypeParams = info.TypeParameters, 
                    methodOwnerType = CilTypeOf(method.OwnerType));
            }
        }
        
        _cilTypeManager.PushGenericParameters(func.TypeParameters, funcDefintion);
        EmitBlockStatement(ilProcessor, body);
        _cilTypeManager.PopGenericParameters(func.TypeParameters, funcDefintion);
        if (methodOwnerType is not null) 
            _cilTypeManager.PopGenericParameters(methodOwnerTypeParams, methodOwnerType);


        foreach (var (instrIdx, label) in thisState.AwaitingLabels)
        {
            var instr = ilProcessor.Body.Instructions[instrIdx];
            var targetInstr = thisState.Labels[label];
            instr.Operand = targetInstr;
        }
        ilProcessor.Body.OptimizeMacros();

        _bodyStateStack.Pop();
        if (_debug) PrintFuncBody(func, ilProcessor);
    }

    private void EmitStatement(ILProcessor processor, TypedStatement statement)
    {
        switch (statement)
        {
            case TypedVarDeclaration varDecl:
                EmitVariableDeclaration(processor, varDecl);
                break;
            case TypedConditionalGoto condGoto:
                EmitConditionalGotoStatement(processor, condGoto);
                break;
            case TypedGoto gotoo:
                EmitGoto(processor, gotoo);
                break;
            case TypedLabel label:
                EmitLabel(processor, label);
                break;
            case TypedBlockStatement block:
                EmitBlockStatement(processor, block);
                break;
            case TypedReturnStatement ret:
                EmitReturnStatement(processor, ret);
                break;
            case TypedFunctionDeclaration { Func: { IsGlobal: false } func }:
                throw new Exception($"{nameof(Emitter)} - has reached exception state in {nameof(EmitStatement)} - local function '{func}' should've been lifted");
            case TypedExprStatement expr:
                EmitExprStatement(processor, expr);
                break;
            case TypedNoop: break;
            default:
                throw new NotImplementedException($"{nameof(Emitter)} doesn't know '{statement} yet'");
        }
    }

    private void EmitExprStatement(ILProcessor processor, TypedExprStatement s)
    {
        if (s.Expression is TypedAssignmentExpression e)
        {
            EmitAssignmentExpression(processor, e, leaveValueOnStack: false);
            return;
        }
        EmitExpression(processor, s.Expression);

        var type = s.Expression.Type;
        if (!_typedProgram.TypeContext.Equality(type, TypVoid))
            processor.Emit(OpCodes.Pop);
    }

    private void EmitReturnStatement(ILProcessor processor, TypedReturnStatement ret)
    {
        if (ret.Expression is not null)
        {
            EmitExpression(processor, ret.Expression);
        }
        processor.Emit(OpCodes.Ret);
    }

    private void EmitLabel(ILProcessor processor, TypedLabel label)
    {
        //dump a nop we can jump to?
        var nop = processor.Create(OpCodes.Nop);
        processor.Append(nop);
        BodyState.Labels[label.Label] = nop;
    }

    private void EmitGoto(ILProcessor processor, TypedGoto @goto)
    {
        var instrCount = processor.Body.Instructions.Count;
        BodyState.AwaitingLabels[instrCount] = @goto.Label;
        processor.Emit(OpCodes.Br, processor.Create(OpCodes.Nop));
    }

    private void EmitConditionalGotoStatement(ILProcessor processor, TypedConditionalGoto condGoto)
    {
        EmitExpression(processor, condGoto.Condition);
        var instruction = processor.Body.Instructions.Count;
        if (condGoto.FallsThroughTrueBranch)
        {
            BodyState.AwaitingLabels[instruction] = condGoto.LabelFalse;
            processor.Emit(OpCodes.Brfalse, processor.Create(OpCodes.Nop));
        }
        else
        {
            BodyState.AwaitingLabels[instruction] = condGoto.LabelTrue;
            processor.Emit(OpCodes.Brtrue, processor.Create(OpCodes.Nop));
        }
    }

    private void EmitVariableDeclaration(ILProcessor processor, TypedVarDeclaration varDecl)
    {
        var symbol = varDecl.Symbol;
        var variable = new VariableDefinition(CilTypeOf(varDecl.Type));
        BodyState.Locals[symbol] = variable;
        processor.Body.Variables.Add(variable);
        EmitExpression(processor, varDecl.RightHandSide);
        EmitStoreLocation(processor, symbol);
    }

    private void EmitStoreLocation(ILProcessor processor, Variable variable)
    {
        var instr = GetInstrForVariableAccess(processor, variable, load: false);
        processor.Append(instr);
    }

    private Instruction GetInstrForVariableAccess(ILProcessor processor, Variable variable, bool load)
    {
        OpCode opcode;
        if (variable is Parameter ps)
        {
            opcode = load ? OpCodes.Ldarg : OpCodes.Starg;
            return processor.Create(opcode, ps.Position);
        }
        else if (variable is GlobalVariable gs && _globals.TryGetValue(gs, out var global))
        {
            opcode = load ? OpCodes.Ldsfld : OpCodes.Stsfld;
            return processor.Create(opcode, global);
        }
        else if (variable is LocalVariable ls && BodyState.Locals.TryGetValue(variable, out var local))
        {
            opcode = load ? OpCodes.Ldloc : OpCodes.Stloc;
            return processor.Create(opcode, local);
        }
        else
            throw new Exception($"{nameof(Emitter)}.{nameof(GetInstrForVariableAccess)} couldn't find '{variable.Name}'");
    }

    private void EmitBlockStatement(ILProcessor processor, TypedBlockStatement block)
    {
        foreach (var statement in block.Statements)
            EmitStatement(processor, statement);
    }

    private void EmitGlobalVariableDeclaration(ILProcessor processor, TypedVarDeclaration globalVar)
    {
        var fieldDef = new FieldDefinition(globalVar.Symbol.Name, FieldAttributes.Public | FieldAttributes.Static, CilTypeOf(globalVar.Type));
        _globalsType.Fields.Add(fieldDef);
        EmitExpression(processor, globalVar.RightHandSide);
        processor.Emit(OpCodes.Stsfld, fieldDef);
        _globals[globalVar.Symbol] = fieldDef;
    }

    private void EmitExpression(ILProcessor processor, TypedExpression expr)
    {
        switch (expr)
        {
            case TypedTypeConversionExpression conv:
                EmitTypeConvesionExpression(processor, conv);
                break;
            case TypedListExpression listInit:
                EmitListExpression(processor, listInit);
                break;
            case TypedObjectInitExpression structInit:
                EmitObjectExpression(processor, structInit);
                break;
            case TypedAssignmentExpression assignment:
                EmitAssignmentExpression(processor, assignment);
                break;
            case TypedAccessExpression access:
                EmitAccessExpression(processor, access);
                break;
            case TypedCallExpression call:
                EmitCallExpression(processor, call);
                break;
            case TypedUnaryExpression unary:
                EmitUnaryExpression(processor, unary);
                break;
            case TypedBinaryExpression binary:
                EmitBinaryExpression(processor, binary);
                break;
            case TypedConstantExpression bound:
                EmitConstantExpression(processor, bound);
                break;
            case TypedLambdaExpression lExpr:
                throw new Exception($"{nameof(Emitter)}.{nameof(EmitExpression)} - should not have reached a lambda expression '{lExpr}' since it should've been lifted to a function declaration");
            case TypedFuncTypeApplication app:
                EmitTypeApplication(processor, app);
                break;
            case TypedMethodCall mCAll:
                EmitMethodCall(processor, mCAll);
                break;
            default:
                throw new NotImplementedException($"{nameof(Emitter)} doesn't know '{expr} yet'");
        }
    }

    private void EmitMethodCall(ILProcessor processor, TypedMethodCall call)
    {
        EmitLoadAccess(processor, call.Target);
        MethodReference func;
        if (call.Method is FunctionTypeApp {SpecializedFrom: var f}) //incase of a generic method then we must make type arguments explicit in CLR 
            func = _cilTypeManager.GetSpecializedMethod(call.Target.Type, f.Name, f.Parameters.Length);
        else 
            func = _funcs[call.Method];
            
        processor.Emit(OpCodes.Callvirt, func);
    }

    private void EmitTypeApplication(ILProcessor processor, TypedFuncTypeApplication app)
    {
        var fun = app.Specialized;
        if (!TryGetFunctionDef(fun, out var methodBase))
            return;
        var generic = new GenericInstanceMethod(methodBase);
        foreach (var typeParam in fun.TypeArguments)
        {
            generic.GenericArguments.Add(CilTypeOf(typeParam));
        }
        if (fun.SpecializedFrom is OwnedFunction)
        {
            throw new NotImplementedException($"{nameof(EmitTypeApplication)} - doesn't know how to emit applied methods yet");
        }
        EmitStaticFuncAccess(processor, fun.Type, generic);
    }

    private void EmitConstantExpression(ILProcessor processor, TypedConstantExpression bound)
    {
        switch (bound.Constant)
        {
            case StringConstant s:
                processor.Emit(OpCodes.Ldstr, s.Value);
                return;
            case BoolConstant b:
                if (b.Value)
                    processor.Emit(OpCodes.Ldc_I4_1);
                else
                    processor.Emit(OpCodes.Ldc_I4_0);
                return;
            case IntConstant i:
                processor.Emit(OpCodes.Ldc_I4, i.Value);
                return;
            case NullConstant n:
                processor.Emit(OpCodes.Ldnull);
                return;
            default:
                throw new NotImplementedException($"{nameof(Emitter)}.{nameof(EmitConstantExpression)} - doesn't know how to emit '{bound.Constant}' yet");
        }
    }

    private void EmitBinaryExpression(ILProcessor processor, TypedBinaryExpression binary)
    {
        var leftType = binary.Left.Type;
        var rightType = binary.Right.Type;
        if (binary.Operator.Kind == LogicAND || binary.Operator.Kind == LogicOR)
        {
            EmitLogicalAndOR(processor, binary);
            return;
        }

        if (_cilTypeManager.IsListType(leftType) || _cilTypeManager.IsListType(rightType))
        {
            if (binary.Operator.Kind != ListConcat)
                EmitExpression(processor, binary.Left);

            switch (binary.Operator.Kind)
            {
                case ListConcat:
                    var ctor = _listMethods.Empty(leftType);
                    var addMany = _listMethods.AddMany(leftType);
                    processor.Emit(OpCodes.Newobj, ctor);
                    processor.Emit(OpCodes.Dup);
                    processor.Emit(OpCodes.Dup);
                    EmitExpression(processor, binary.Left);
                    processor.Emit(OpCodes.Callvirt, addMany);
                    EmitExpression(processor, binary.Right);
                    processor.Emit(OpCodes.Callvirt, addMany);
                    break;
                case ListAdd:
                    processor.Emit(OpCodes.Dup);
                    EmitExpression(processor, binary.Right);
                    processor.Emit(OpCodes.Callvirt, _listMethods.Add(leftType));
                    break;
                case TypedBinaryOperatorKind.Equals:
                    EmitExpression(processor, binary.Right);
                    processor.Emit(OpCodes.Call, _wlEquals);
                    break;
                case NotEquals:
                    EmitExpression(processor, binary.Right);
                    processor.Emit(OpCodes.Call, _wlEquals);
                    processor.Emit(OpCodes.Ldc_I4_0);
                    processor.Emit(OpCodes.Ceq);
                    break;
                default:
                    throw new NotImplementedException($"{nameof(EmitBinaryExpression)} doesn't implement '{binary.Operator.Kind}' for '{leftType}' and '{rightType}'");
            }
            return;
        }

        EmitExpression(processor, binary.Left);
        EmitExpression(processor, binary.Right);

        if (_typeCtx.Equality(leftType, TypString) || _typeCtx.Equality(rightType, TypString))
        {
            switch (binary.Operator.Kind)
            {
                case StringConcat:
                    processor.Emit(OpCodes.Call, _stringConcat);
                    break;
                case TypedBinaryOperatorKind.Equals:
                    processor.Emit(OpCodes.Call, _stringEqual);
                    break;
                case NotEquals:
                    processor.Emit(OpCodes.Call, _stringEqual);
                    processor.Emit(OpCodes.Ldc_I4_0);
                    processor.Emit(OpCodes.Ceq);
                    break;
            }
            return;
        }

        switch (binary.Operator.Kind)
        {
            case Addition:
                processor.Emit(OpCodes.Add);
                break;
            case Multiplication:
                processor.Emit(OpCodes.Mul);
                break;
            case Division:
                processor.Emit(OpCodes.Div);
                break;
            case Subtraction:
                processor.Emit(OpCodes.Sub);
                break;
            case TypedBinaryOperatorKind.Equals:
                processor.Emit(OpCodes.Ceq);
                break;
            case NotEquals:
                // x != y   is the same as  (x = y) == false
                processor.Emit(OpCodes.Ceq);
                processor.Emit(OpCodes.Ldc_I4_0);
                processor.Emit(OpCodes.Ceq);
                break;
            case LessThan:
                processor.Emit(OpCodes.Clt);
                break;
            case LessThanEqual:
                // x <= y  is the same as ((y < x) == false) 
                processor.Emit(OpCodes.Cgt);
                processor.Emit(OpCodes.Ldc_I4_0);
                processor.Emit(OpCodes.Ceq);
                break;
            case GreaterThan:
                processor.Emit(OpCodes.Cgt);
                break;
            case GreaterThanEqual:
                // x >= y  is the same as ((x < y) == false) 
                processor.Emit(OpCodes.Clt);
                processor.Emit(OpCodes.Ldc_I4_0);
                processor.Emit(OpCodes.Ceq);
                break;
        }

    }

    private void EmitLogicalAndOR(ILProcessor processor, TypedBinaryExpression binary)
    {
        EmitExpression(processor, binary.Left);
        var kind = binary.Operator.Kind;
        if (kind == LogicAND)
        {
            // x && y
            //   Emit(x)
            //   brfalse push0
            //   Emit(y)
            //   br end&&   
            // push0:
            //   ldc.i4.0
            // end&&:
            var brEarlyFalse = processor.Create(OpCodes.Brfalse, processor.Create(OpCodes.Nop));
            processor.Append(brEarlyFalse);
            EmitExpression(processor, binary.Right);
            var brdone = processor.Create(OpCodes.Br, processor.Create(OpCodes.Nop));
            processor.Append(brdone);
            var push0 = processor.Create(OpCodes.Ldc_I4_0);
            processor.Append(push0);
            var end = processor.Create(OpCodes.Nop);
            processor.Append(end);
            brEarlyFalse.Operand = push0;
            brdone.Operand = end;
        }
        else
        {
            // x || y:
            //   Emit(x)
            //   brtrue push1   <-- Consumes the x value
            //   Emit(y)
            //   br end||       <-- Doesn't consume y
            // push1:
            //   ldc.i4.1
            // end||:
            var brEarlyTrue = processor.Create(OpCodes.Brtrue, processor.Create(OpCodes.Nop));
            processor.Append(brEarlyTrue);
            EmitExpression(processor, binary.Right);
            var brdone = processor.Create(OpCodes.Br, processor.Create(OpCodes.Nop));
            processor.Append(brdone);
            var push1 = processor.Create(OpCodes.Ldc_I4_1);
            processor.Append(push1);
            var end = processor.Create(OpCodes.Nop); //TODO: Could this be an "awaitinglabels"?
            processor.Append(end);
            brEarlyTrue.Operand = push1;
            brdone.Operand = end;
        }
    }

    private void EmitUnaryExpression(ILProcessor processor, TypedUnaryExpression unary)
    {
        EmitExpression(processor, unary.Operand);
        switch (unary.Operator.Kind)
        {
            case TypedUnaryOperatorKind.UnaryPlus:
                break;
            case TypedUnaryOperatorKind.UnaryMinus:
                processor.Emit(OpCodes.Neg);
                break;
            case TypedUnaryOperatorKind.LogicalNOT:
                processor.Emit(OpCodes.Ldc_I4_0);
                processor.Emit(OpCodes.Ceq);
                break;
            case TypedUnaryOperatorKind.ListRemoveLast:
                var type = CilTypeOf(unary.Type);
                var tmpVar = new VariableDefinition(type);
                processor.Body.Variables.Add(tmpVar);

                var length = _listMethods.Length(unary.Operand.Type);
                var remove = _listMethods.Remove(unary.Operand.Type);
                var subscr = _listMethods.Subscript(unary.Operand.Type);

                processor.Emit(OpCodes.Dup);                            //Duplicate to be consumed by _listsubcript
                processor.Emit(OpCodes.Dup);                            //Duplicate, consumed by _listLength
                processor.Emit(OpCodes.Callvirt, length);
                processor.Emit(OpCodes.Ldc_I4_1);
                processor.Emit(OpCodes.Sub);
                processor.Emit(OpCodes.Callvirt, subscr);
                processor.Emit(OpCodes.Stloc, tmpVar);                  //store away value, so we can remove the end

                processor.Emit(OpCodes.Dup);                            //Duplicate to be consumed by _listLength
                processor.Emit(OpCodes.Callvirt, length);
                processor.Emit(OpCodes.Ldc_I4_1);
                processor.Emit(OpCodes.Sub);
                processor.Emit(OpCodes.Callvirt, remove);          //consumed the original list pointer and returns void

                processor.Emit(OpCodes.Ldloc, tmpVar);                  //leave value of removed on top of stack. 
                break;
            default:
                throw new NotImplementedException($"{nameof(EmitUnaryExpression)} doesn't know '{unary.Operator.Kind}' for type '{unary.Operand.Type}'");
        }
    }

    private void EmitCallExpression(ILProcessor processor, TypedCallExpression call)
    {
        // var functionSymbol = call.Target switch
        // {
        //     TypedFuncAccess bfa => bfa.Func,
        //     TypedMemberAccess { Member: MemberFunc mfs } => mfs.Function,
        //     TypedExprAccess { Expression: TypedFuncTypeApplication app } => app.Specialized,
        //     _ => null,
        // };
        var functionSymbol = call.Function;
        if (functionSymbol is null) //anynomous function call
        {
            EmitLoadAccess(processor, call.Target);
            foreach (var arg in call.Arguments) EmitExpression(processor, arg);

            //Get Func<...>.Invoke() method reference for correct number of arguments 
            var invoke = _cilTypeManager.GetSpecializedMethod(call.Target.Type, "Invoke", call.Arguments.Length);
            processor.Emit(OpCodes.Callvirt, invoke);
            return;
        }

        if (functionSymbol.IsBuiltInFunction())
        {
            EmitCallBuiltinExpression(processor, functionSymbol, call.Arguments);
            return;
        }
        foreach (var arg in call.Arguments)
        {
            EmitExpression(processor, arg);
        }

        if (functionSymbol is FunctionTypeApp sp)
        {
            var generic = new GenericInstanceMethod(_funcs[sp.SpecializedFrom]);
            foreach (var typeParam in sp.TypeArguments)
            {
                generic.GenericArguments.Add(CilTypeOf(typeParam));
            }
            processor.Emit(OpCodes.Call, generic);
        }
        else
            processor.Emit(OpCodes.Call, _funcs[functionSymbol]); ;
    }

    private void EmitCallBuiltinExpression(ILProcessor processor, Function func, ImmutableArray<TypedExpression> arguments)
    {
        var numParams = func.Parameters.Length;
        if (numParams == 0)
        {
            processor.Emit(OpCodes.Call, _builtInFunctions[func]);
            return;
        }
        else if (numParams == 1)
        {
            EmitExpression(processor, arguments[0]);
            processor.Emit(OpCodes.Call, _builtInFunctions[func]);
            return;
        }
        throw new NotImplementedException($"{nameof(Emitter)} doesn't allow builtin calls with more than 1 argument");
    }

    private void EmitAccessExpression(ILProcessor processor, TypedAccessExpression access)
    {
        EmitLoadAccess(processor, access.Access);
    }

    private void EmitLoadAccess(ILProcessor processor, TypedAccess acc)
    {
        switch (acc)
        {
            case TypedNameAccess { Var: var variable}:
                string name = variable;
                var instr = GetInstrForVariableAccess(processor, variable, load: true);
                processor.Append(instr);
                return;
            case TypedMemberAccess mba:
                var access = mba.Target;
                EmitLoadAccess(processor, access);
                if (mba.Member.IsBuiltin)
                {
                    EmitBuiltinTypeMember(processor, access.Type, mba.Member);
                    return;
                }
                if (mba.Member is MemberFunc mf)
                    throw new NotImplementedException("Emitter doesn't support method access yet!");
                if (!_typeCtx.TryGetType(access.Type, out var typeInfo))
                    throw new Exception($"Compiler bug, assumption broken - {access.Type} has no type information from binder");
                if (!_typeInfoOf[typeInfo.Type].Fields.TryGetValue(mba.Member, out var fieldReference))
                    throw new Exception($"{nameof(Emitter)} - Something went wrong, could not find field definition for '{access.Type}.{mba.Member}'");
                
                //Work-around since CLR needs to know the type of the field, we might have a generic type in these cases
                //  we must specialise which type is returned from the ldfld instruction
                fieldReference = _cilTypeManager.GetSpecializedField(typeInfo, access.Type, fieldReference);
                processor.Emit(OpCodes.Ldfld, fieldReference);
                return;
            case TypedSubscriptAccess sa:
                var targetType = sa.Target.Type;
                EmitLoadAccess(processor, sa.Target);
                EmitExpression(processor, sa.Index);
                if (sa.Function == BuiltInFunctions.StrItem)
                {
                    processor.Emit(OpCodes.Callvirt, _stringSubscript);
                    return;            
                }
                if (sa.Function == BuiltInFunctions.ListItem 
                    || sa.Function is FunctionTypeApp fa && fa.SpecializedFrom == BuiltInFunctions.ListItem)
                {
                    processor.Emit(OpCodes.Callvirt, _listMethods.Subscript(targetType));
                    return;
                }
                processor.Emit(OpCodes.Call, _funcs[sa.Function]);
                return;
            case TypedExprAccess ae:
                EmitExpression(processor, ae.Expression);
                break;
            case TypedFuncAccess f:
                EmitFunctionAccess(processor, f.Func, f.Type, f.Target);
                break;
            case TypedThisAcccess t:
                processor.Emit(OpCodes.Ldarg_0);
                break;
            default:
                throw new NotImplementedException($"{nameof(EmitLoadAccess)} doesn't know how to emit access for '{acc}'");

        }
    }

    private void EmitFunctionAccess(ILProcessor processor, Function f, Typ expectedFType, TypedAccess? target = null)
    {
        if (target is not null)
        {
            if (f is FunctionTypeApp sp)
            {
                var methodRef = new GenericInstanceMethod(_funcs[sp.SpecializedFrom]);
                foreach (var typeParam in sp.TypeArguments)
                {
                    methodRef.GenericArguments.Add(CilTypeOf(typeParam));
                }
                EmitMethodClosureAccess(processor, expectedFType, target, methodRef);
                return;
            }
            EmitMethodClosureAccess(processor, expectedFType, target, _funcs[f]);
        }
        else if (f.IsBuiltInFunction())
        {
            EmitStaticFuncAccess(processor, expectedFType, _builtInFunctions[f]);
        }
        else EmitStaticFuncAccess(processor, expectedFType, _funcs[f]);
    }

    private void EmitMethodClosureAccess(ILProcessor processor, Typ funcType, TypedAccess target, MethodReference f)
    {
        EmitLoadAccess(processor, target);
        processor.Emit(OpCodes.Ldftn, f);
        processor.Emit(OpCodes.Newobj, _cilTypeManager.GetSpecializedMethod(funcType, ".ctor", 2));
        return;
    }

    private void EmitStaticFuncAccess(ILProcessor processor, Typ functionType, MethodReference funcDef)
    {
        processor.Emit(OpCodes.Ldnull);
        processor.Emit(OpCodes.Ldftn, funcDef);
        var funcCtor = _cilTypeManager.GetSpecializedMethod(functionType, ".ctor", 2);
        processor.Emit(OpCodes.Newobj, funcCtor);
    }

    private void EmitBuiltinTypeMember(ILProcessor processor, Typ type, Member member)
    {
        if (member.Name == "len")
        {
            if (_typeCtx.Equality(type, TypString))
            {
                processor.Emit(OpCodes.Callvirt, _builtInFunctions[BuiltInFunctions.StrLen]);
                return;
            }
            else if (_typeCtx.IsListTypeAndGetNested(type, out var _))
            {
                processor.Emit(OpCodes.Callvirt, _listMethods.Length(type));
                return;
            }
        }
        throw new NotImplementedException($"{nameof(Emitter)}-{nameof(EmitBuiltinTypeMember)} doesn't know '{type}.{member}'");
    }

    private void EmitAssignmentExpression(
        ILProcessor processor, TypedAssignmentExpression assignment,
        bool leaveValueOnStack = true
        )
    {
        VariableDefinition tmpVar;
        switch (assignment.Access)
        {
            case TypedNameAccess name:
                EmitExpression(processor, assignment.RightHandSide);
                EmitStoreLocation(processor, name.Var);
                break;
            case TypedSubscriptAccess { Target: var target, Index: var index, Function: var func }:
                if (func is FunctionTypeApp fa && fa.SpecializedFrom == BuiltInFunctions.ListItem)
                {
                    var rhsType = CilTypeOf(assignment.RightHandSide.Type);
                    var setItem = processor.Create(OpCodes.Callvirt, _listMethods.Update(target.Type));
                    EmitLoadAccess(processor, target);
                    EmitExpression(processor, index);
                    EmitExpression(processor, assignment.RightHandSide);
                    if (!leaveValueOnStack) 
                    {
                        processor.Append(setItem);
                        return;
                    }
                    //introduces a local variable, because 'System.Void ArrayList::set_Item(int32,object)' eats the right-hand-side
                    //And we cannot emit the right hand side again, since it may mutate other state...
                    tmpVar = new VariableDefinition(rhsType);
                    processor.Body.Variables.Add(tmpVar);
                    processor.Emit(OpCodes.Stloc, tmpVar);
                    processor.Emit(OpCodes.Ldloc, tmpVar);
                    processor.Append(setItem);
                    processor.Emit(OpCodes.Ldloc, tmpVar);
                    return;
                }
                throw new NotImplementedException($"{nameof(EmitAssignmentExpression)} doesn't allow assignments into type '{target.Type}'");
            case TypedMemberAccess {Target: var target, Member: MemberField field }:
                if (!_typeCtx.TryGetType(target.Type, out var targetTypeInfo))
                    throw new Exception($"{nameof(Emitter)} - compiler bug, couldn't find info of {target.Type} when emitting an assignment expression");
                
                var fieldReference = _typeInfoOf[targetTypeInfo.Type].Fields[field];
                fieldReference = _cilTypeManager.GetSpecializedField(targetTypeInfo, target.Type, fieldReference);

                EmitLoadAccess(processor, target);
                EmitExpression(processor, assignment.RightHandSide);
                if (!leaveValueOnStack)
                {
                    //In the case where assignment is alone i.e. 'x.y = 5' there is no need to leave a value on the stack.
                    processor.Emit(OpCodes.Stfld, fieldReference);
                    return;
                }
                tmpVar = new VariableDefinition(CilTypeOf(assignment.RightHandSide.Type));
                processor.Body.Variables.Add(tmpVar);
                processor.Emit(OpCodes.Dup);
                processor.Emit(OpCodes.Stloc, tmpVar);
                processor.Emit(OpCodes.Stfld, fieldReference);
                processor.Emit(OpCodes.Ldloc, tmpVar);
                break;
            default:
                throw new NotImplementedException($"{nameof(EmitAssignmentExpression)} - doesn't know how to do {assignment.Access}");
        }
    }

    private void EmitObjectExpression(ILProcessor processor, TypedObjectInitExpression init)
    {
        if (!_typeCtx.TryGetType(init.Type, out var typeInfo))
            throw new Exception($"{nameof(Emitter)} - compiler bug, couldn't find info of {init.Type} when emitting an object initializer expression");

        if (!_typeInfoOf.TryGetValue(typeInfo.Type, out var runtimeInfo))
            throw new Exception($"{nameof(Emitter)} - compiler bug, there was no type information for '{init.Type}'");

        MethodReference ctor = runtimeInfo.Constructor;
        if (typeInfo.HasTypeParameters)
        {
            if (typeInfo.Type is not TName)
                throw new Exception($"{nameof(Emitter)} - compiler bug, faulty assumption {nameof(TypeInfo) + "." + nameof(TypeInfo.Type)} for '{init.Type}' is not a {nameof(TName)}");

            if (!_typeInfoOf.TryGetValue(typeInfo.Type, out var baseTypeInfo))
                throw new Exception($"{nameof(Emitter)} - compiler bug, no base type information for '{init.Type}'");
            
            ctor = _cilTypeManager.GetSpecializedConstructor(init.Type, baseTypeInfo.Constructor);
        }
        processor.Emit(OpCodes.Newobj, ctor);

        foreach (var (mSymbol, expr) in init.InitializedMembers)
        {
            processor.Emit(OpCodes.Dup);
            EmitExpression(processor, expr);
            var fieldReference = runtimeInfo.Fields[mSymbol.Name];
            fieldReference = _cilTypeManager.GetSpecializedField(typeInfo, init.Type, fieldReference);
            processor.Emit(OpCodes.Stfld, fieldReference);
        }
    }

    private void EmitListExpression(ILProcessor processor, TypedListExpression listInit)
    {
        var ctor = _listMethods.Empty(listInit.Type);
        var add = _listMethods.Add(listInit.Type);
        processor.Emit(OpCodes.Newobj, ctor);
        foreach (var expr in listInit.Expressions)
        {
            processor.Emit(OpCodes.Dup);
            EmitExpression(processor, expr);
            processor.Emit(OpCodes.Callvirt, add);
        }
    }

    private void EmitTypeConvesionExpression(ILProcessor processor, TypedTypeConversionExpression conv)
    {
        EmitExpression(processor, conv.Expression);
        var convType = conv.Type;
        var exprType = conv.Expression.Type;
        if (_typeCtx.Equality(convType, Int))
        {
            if (_typeCtx.Equality(exprType, Bool)) return;
            if (_typeCtx.Equality(exprType, TypString))
            {
                //TODO: This will throw a different exception than the interpreter.
                processor.Emit(OpCodes.Call, _int32parse);
                return;
            }
        }
        if (_typeCtx.Equality(convType, Bool) && _typeCtx.Equality(exprType, Int))
        {
            //imagine 250 at top of stack
            processor.Emit(OpCodes.Ldc_I4_0);
            processor.Emit(OpCodes.Ceq);                 //250 == 0 -> 0
            processor.Emit(OpCodes.Ldc_I4_0);
            processor.Emit(OpCodes.Ceq);                 // 0 == 0 -> 1
            return;
        }
        if (_typeCtx.Equality(convType, TypString))
        {
            var wlToStringInstace = new GenericInstanceMethod(_wlToString);
            wlToStringInstace.GenericArguments.Add(CilTypeOf(exprType));
            processor.Emit(OpCodes.Call, wlToStringInstace);
            return;
        }

        if (_cilTypeManager.IsListType(convType))
            return;

        if (conv.Expression is TypedConstantExpression { Constant: NullConstant }) 
            return; //null is implicit

        throw new NotImplementedException($"{nameof(EmitTypeConvesionExpression)} didn't know how to handle conversion '{conv.Type}' to '{conv.Expression.Type}'");
    }

    private void EmitFunctionDeclaration(Function func, bool isMethod = false)
    {
        var attributes = (!isMethod ? MethodAttributes.Static : 0) | MethodAttributes.Public ;
        var funcDefintion = new MethodDefinition(func.Name, attributes, CilTypeOf(TypVoid));

        foreach (var typeParam in func.TypeParameters)
        {
            var genericParam = new GenericParameter(typeParam.Name, funcDefintion);
            funcDefintion.GenericParameters.Add(genericParam);
        }
        _cilTypeManager.PushGenericParameters(func.TypeParameters, funcDefintion);
        //incase of generic method, we cannot assign the return type first.
        funcDefintion.ReturnType = _cilTypeManager.GetType(func.ReturnType);

        foreach (var @param in func.Parameters)
        {
            var paramType = _cilTypeManager.GetType(@param.Type);
            var paramDef = new ParameterDefinition(@param.Name, ParameterAttributes.None, paramType);
            funcDefintion.Parameters.Add(paramDef);
        }
        _cilTypeManager.PopGenericParameters(func.TypeParameters, funcDefintion);
        _funcs[func] = funcDefintion;
        if (!isMethod) 
            _program.Methods.Add(funcDefintion);
    }

    private void EmitTypeMembers(TName name, TypeInfo info)
    {
        var typeDef = _cilTypeManager.GetTypeDefinition(name);

        const MethodAttributes CONSTRUCTOR_ATTRIBUTES =
                                       MethodAttributes.Public | MethodAttributes.HideBySig
                                     | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName;
        var ctor = new MethodDefinition(".ctor", CONSTRUCTOR_ATTRIBUTES, CilTypeOf(TypVoid));
        typeDef.Methods.Add(ctor);

        var bp = ctor.Body.GetILProcessor();
        bp.Emit(OpCodes.Ldarg_0);
        bp.Emit(OpCodes.Call, _objectCtor);
        bp.Emit(OpCodes.Ret);
        ctor.Body.OptimizeMacros();
        
        const FieldAttributes FIELD_ATTRIBUTES = FieldAttributes.Public;
        var memberFields = new Dictionary<string, FieldReference>();

        _cilTypeManager.PushGenericParameters(info.TypeParameters, typeDef);
        foreach (var field in info.Members.Values.OfType<MemberField>())
        {
            var memberType = _cilTypeManager.GetType(field.Type);
            var fieldDef = new FieldDefinition(field.Name, FIELD_ATTRIBUTES, memberType);
            memberFields[field.Name] = fieldDef;
            typeDef.Fields.Add(fieldDef);
        }

        foreach (var method in info.Members.Values.OfType<MemberFunc>())
        {
            EmitFunctionDeclaration(method.Function, isMethod: true);
            var methodDef = _funcs[method.Function];
            typeDef.Methods.Add(methodDef);
        }

        _cilTypeManager.PopGenericParameters(info.TypeParameters, typeDef);
        _typeInfoOf[name] = new WLTypeInformation(name, typeDef, ctor, memberFields);

        if (_debug)
        {
            _logger.Debug($"-- TYPE '{name}<{string.Join(",", typeDef.GenericParameters)}>'");
            foreach (var (_, fieldRef) in memberFields)
            {
                _logger.Debug($"  {fieldRef}");
            }
            _logger.Debug("--  END");
        }
    }

    private void EmitTypeDeclaration(TName name, TypeInfo info)
    {
        const TypeAttributes TYPE_ATTRIBUTES =
                                TypeAttributes.Public | TypeAttributes.AnsiClass
                              | TypeAttributes.Sealed | TypeAttributes.AutoLayout
                              | TypeAttributes.BeforeFieldInit;
        var typeDef = new TypeDefinition(WARM_LANG_NAMESPACE, name, TYPE_ATTRIBUTES, CilTypeOf(CILBaseTypeSymbol));

        if (info.HasTypeParameters)
        {
            foreach (var t in info.TypeParameters)
            {
                var genericParam = new GenericParameter(t.Name, typeDef);
                typeDef.GenericParameters.Add(genericParam);
            }
        }

        _assemblyDef.MainModule.Types.Add(typeDef);
        _cilTypeManager.Add(name, typeDef);
    }

    private void PrintFuncBody(Function func, ILProcessor ilProcessor)
    {
        var methodDef = _funcs[func];
        _logger.Debug($"-- FUNCTION '{func}' {(methodDef.HasThis ? "instance" : " ")} --");
        foreach (var parameter in methodDef.Parameters)
        {
            _logger.Debug($"    arg: {parameter.Index} - {parameter.ParameterType}");
        }
        foreach (var variable in ilProcessor.Body.Variables)
        {
            _logger.Debug($"    loc: {variable.Index} - {variable.VariableType}");
        }
        foreach (var instr in ilProcessor.Body.Instructions)
        {
            _logger.Debug(instr);
        }
        _logger.Debug($"-- END      '{func.Name}'");
    }

    private bool TryGetFunctionDef(Function fun, [NotNullWhen(true)] out MethodDefinition? methodDef)
    {
        if (_funcs.TryGetValue(fun, out methodDef))
            return true;
        return false;
    }
}