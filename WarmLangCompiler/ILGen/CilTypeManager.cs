using WarmLangAST.Typed;
using Mono.Cecil;
using Mono.Cecil.Rocks;
using WarmLangUtility.ErrorReporting;
using System.Diagnostics.CodeAnalysis;
using WarmLangAST.Typs;
namespace WarmLangCompiler.ILGen;

public sealed class CilTypeManager
{
    private readonly Dictionary<Typ, TypeReference> toCILType;

    private record CachedSignature(Typ Type, string Name, int Arity);
    private readonly Dictionary<CachedSignature, MethodReference> methodCache;
    private readonly Dictionary<int, TypeReference> funcTypeCache;
    private readonly Dictionary<int, TypeReference> actionTypecache;
    private readonly Dictionary<TParameter, GenericParameter> typeParameters;
    private readonly AssemblyDefinition assemblyDef;
    private readonly ErrorWarrningBag _diag;
    private readonly AssemblyDefinition mscorlib;
    private readonly ITypeContext ctx;

    public ListMethodHelper ListHelper { get; }

    public CilTypeManager(AssemblyDefinition programAssembly,
                          ITypeContext ctx,
                          ErrorWarrningBag diag,
                          AssemblyDefinition mscorlib)
    {
        toCILType = [];
        methodCache = [];
        ListHelper = new(this);
        funcTypeCache = [];
        actionTypecache = [];
        typeParameters = [];
        assemblyDef = programAssembly;
        this.ctx = ctx;
        _diag = diag;
        this.mscorlib = mscorlib;
    }

    public void Add(Typ key, TypeReference cilType) => toCILType.Add(key, cilType);

    public TypeDefinition GetTypeDefinition(Typ type) => GetType(type).Resolve();

    public void PushGenericParameter(TParameter param, GenericParameter cilParam) 
    { 
        if (typeParameters.ContainsKey(param))
            throw new Exception($"Compiler bug - {nameof(CilTypeManager)}.{nameof(PushGenericParameter)} - type parameter {param} already exists in typeParameters");
        typeParameters.Add(param, cilParam); 
    }

    public void PushGenericParameters(ICollection<TParameter>? tps, IGenericParameterProvider provider)
    {
        if (tps is null) return;
        if (tps.Count != provider.GenericParameters.Count)
            throw new Exception($"Compiler bug - {nameof(CilTypeManager)}.{nameof(PushGenericParameters)} - type parameter count mismatch ...");

        foreach (var (param, cilParam) in tps.Zip(provider.GenericParameters))
            PushGenericParameter(param, cilParam);
    }

    public void PopGenericParameters(ICollection<TParameter>? tps, IGenericParameterProvider _)
    {
        if (tps is null) return;
        foreach (var t in tps)
        {
            if (!typeParameters.Remove(t))
                throw new Exception($"Compiler bug - {nameof(CilTypeManager)}.{nameof(PopGenericParameters)} - type parameter {t} does not exist");
        }
    }

    public TypeReference GetType(Typ type)
    {
        if (toCILType.TryGetValue(type, out var typeRef)) return typeRef;

        switch (type)
        {
            case TName n:
                throw new Exception($"Compiler bug - {nameof(TName)}('{n}') should have been added to toCILType before this point");
            case TList l: 
                var innerType = GetType(l.InnerType);
                var listType = GetType(EmitterTypeSymbolHelpers.CILListBase);
                listType = listType.MakeGenericInstanceType(innerType);
                return toCILType[type] = listType;
            case TApp tapp:
                {
                    var genericBase = GetType(tapp.Type);
                    var typeArgs = tapp.TypeArguments.Select(GetType).ToArray();
                    var genericInstance = genericBase.MakeGenericInstanceType(typeArgs);
                    return toCILType[type] = genericInstance;
                }
            case TParameter p:
                {
                    if (!typeParameters.TryGetValue(p, out var gp))
                        throw new Exception($"Compiler bug - cannot find type parameter {p} in typeParameters");
                    return gp;
                }
            case TFun f:
                return GetCilFuncType(f);
            default:
                throw new NotImplementedException($"{nameof(CilTypeManager)}.{nameof(GetType)} - compiler bug know what to do with {type}");
        }
    }

    public FieldReference GetSpecializedField(TypeInfo infoBase, Typ appliedType, FieldReference fieldReference)
    {
        if (infoBase.HasTypeParameters)
        {
            var declType = GetType(appliedType);
            fieldReference = new FieldReference(fieldReference.Name, fieldReference.FieldType, declType);
        }
        return fieldReference;
    }

    /* Only needs to provide the arity - since I don't know how to access
       the type parameters of the declaring type. 
       Meaning, I don't know how to specify I am looking for List`1<int>.Add(int),
        the one that accepts an int... So, fall back on the length of parameter list.
    */
    public MethodReference GetSpecializedMethod(Typ type, string name, int arity)
    {
        var signature = new CachedSignature(type, name, arity);
        if (methodCache.TryGetValue(signature, out MethodReference? value)) return value;

        //FIXME: Should we add some sort of check to make sure only valid "GenericTypeInfo" or "ListTypeInfo" goes here?

        //Needs be here because GetType has side effects - it creates TypeReferences ... nasty ;(
        var specializedType = GetType(type);
        TypeReference baseType = type switch
        {
            TFun f => specializedType, // GetType(type : TFun) returns exactly Func<arg1, arg2,..., returnType> which is needed here
            TApp tapp => toCILType[tapp.Type], // this is equivalent to 'GenericTypeInfo gt => toCILType[gt.SpecializedFrom]'
            _ => toCILType[type]
        };

        MethodReference? genericMethod = null;
        foreach (var method in baseType.Resolve().Methods)
        {
            if (method.Name == name && method.Parameters.Count == arity)
            {
                genericMethod = assemblyDef.MainModule.ImportReference(method);
                break;
            }
        }
        if (genericMethod is null)
            throw new Exception($"'{nameof(CilTypeManager)}.{nameof(GetSpecializedMethod)}' found nothing for '{type}'.'{name}'({arity})");
        //TODO: Figure out why the HasThis is required.
        var specializedMethod = new MethodReference(genericMethod.Name, genericMethod.ReturnType, specializedType)
        {
            HasThis = genericMethod.HasThis
        };
        foreach (var @param in genericMethod.Parameters)
        {
            specializedMethod.Parameters.Add(@param);
        }
        return methodCache[signature] = specializedMethod;
    }

    public MethodReference GetSpecializedConstructor(Typ type, MethodReference ctor)
    {
        var specializedType = GetType(type);
        var specializedMethod = new MethodReference(ctor.Name, ctor.ReturnType, specializedType)
        {
            HasThis = true
        };
        return specializedMethod;
    }

    public bool IsListType(Typ type)
    {
        if (ctx.Equality(type, Typ.WithNoLocation.Error)) return false;
        // return infoOf[type] is ListTypeInfo;
        return ctx.TryGetType(type, out var info) && info.Type is TName { Name: "list" };
    }

    public bool TryGetTypeInfo(Typ type, [NotNullWhen(true)] out TypeInfo? result)
    {
        return ctx.TryGetType(type, out result);
    }

    private TypeReference GetCilFuncType(TFun type)
    {
        IEnumerable<Typ>? cilFuncTypeGenericArgs = type.ParameterTypes;
        var isAction = ctx.Equality(type.ReturnType, Typ.WithNoLocation.Void);
        var paramCount = type.ParameterTypes.Count;
        TypeReference? res = null;
        if (isAction)
        {
            if (!actionTypecache.TryGetValue(paramCount, out res))
            {
                var actionTypeString = paramCount > 0
                                            ? ("System.Action`" + paramCount)
                                            : "System.Action";
                var baseActionType = mscorlib.Modules
                                            .FirstOrDefault(m => m.GetType(actionTypeString) is not null)?
                                            .GetType(actionTypeString);

                if (baseActionType is null)
                    throw new NotImplementedException($"Compiler bug - couldn't retrieve {actionTypeString} type from mscorlib");
                res = actionTypecache[paramCount] = assemblyDef.MainModule.ImportReference(baseActionType);
            }
        }
        else //then it must be a Func<...> type
        {
            cilFuncTypeGenericArgs = cilFuncTypeGenericArgs.Append(type.ReturnType);

            if (!funcTypeCache.TryGetValue(paramCount, out res))
            {
                var funcTypeString = "System.Func`" + (paramCount + 1);
                var baseFuncType = mscorlib.Modules
                                            .FirstOrDefault(m => m.GetType(funcTypeString) is not null)?
                                            .GetType(funcTypeString);
                if (baseFuncType is null)
                    throw new NotImplementedException($"Compiler bug - couldn't retrieve {funcTypeString} type from mscorlib");
                res = funcTypeCache[paramCount] = assemblyDef.MainModule.ImportReference(baseFuncType);
            }
        }

        if (cilFuncTypeGenericArgs is not null)
            res = res.MakeGenericInstanceType([.. cilFuncTypeGenericArgs.Select(GetType)]);
 
        return res;
    }
}
public class ListMethodHelper
{
    private readonly CilTypeManager manager;

    public ListMethodHelper(CilTypeManager manager)
    {
        this.manager = manager;
    }

    public MethodReference Empty(Typ t)
    {
        //I mean, it looks unsafe - but we have type checked the program ...
        return manager.GetSpecializedMethod(t, ".ctor", 0);
    }

    private MethodReference GetMethod(Typ t, string name, int arity)
    {
        return manager.GetSpecializedMethod(t, name, arity);
    }

    public MethodReference Add(Typ t) => GetMethod(t, "Add", 1);
    public MethodReference AddMany(Typ t) => GetMethod(t, "AddRange", 1);
    public MethodReference Remove(Typ t) => GetMethod(t, "RemoveAt", 1);
    public MethodReference Length(Typ t) => GetMethod(t, "get_Count", 0);
    public MethodReference Subscript(Typ t) => GetMethod(t, "get_Item", 1);

    public MethodReference Update(Typ t) => GetMethod(t, "set_Item", 2);

}