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
        assemblyDef = programAssembly;
        this.ctx = ctx;
        _diag = diag;
        this.mscorlib = mscorlib;
    }

    public void Add(Typ key, TypeReference cilType) => toCILType.Add(key, cilType);

    public TypeDefinition GetTypeDefinition(Typ type) => GetType(type).Resolve();

    //TODO: second parameter should be some interface - that is either a straight up Typ or a Function
    public static class TypeParameterProvider
    {
        public static IGenericParameterProvider OfType(CilTypeManager manager, Typ type)
        {
            var typeDef = manager.GetType(type);
            if (typeDef is not IGenericParameterProvider)
                throw new Exception($"Compiler bug - {nameof(CilTypeManager)}.{nameof(TypeParameterProvider)}.{nameof(OfType)} - {type} is not a generic parameter provider");
            return typeDef;
        }
    }

    public TypeReference GetType(Typ type, Typ? owner)
    {
        return GetType(type, owner is null ? null : TypeParameterProvider.OfType(this, owner));
    }
    public TypeReference GetType(Typ type, IGenericParameterProvider? owner = null)
    {
        if (toCILType.TryGetValue(type, out var typeRef)) return typeRef;

        switch (type)
        {
            case TName n:
                throw new Exception($"Compiler bug - '{n}' should have been added to toCILType before this point");
            case TApp tapp:
                {
                    var genericBase = GetType(tapp.Type);
                    var typeArgs = tapp.TypeArguments.Select(arg => GetType(arg, owner: tapp.Type)).ToArray();
                    var genericInstance = genericBase.MakeGenericInstanceType(typeArgs);
                    return toCILType[type] = genericInstance;
                }
            case TParameter p:
                {
                    if (owner is null)
                        throw new Exception($"Compiler bug - cannot get type parameter {p} without owner type");
                    if (owner.GenericParameters.FirstOrDefault(gp => gp.Name == p.Name) is not GenericParameter gp)
                        throw new Exception($"Compiler bug - cannot find type parameter {p} in owner {owner}");
                    return gp;
                }
            case TFun f:
                return GetCilFuncType(f, owner);
            default:
                throw new NotImplementedException($"{nameof(CilTypeManager)}.{nameof(GetType)} - compiler bug know what to do with {type}");
        }


        // var typeInfo = ctx.GetType(type);
        // switch (typeInfo)
        // {
        //     default:
        //         //May happen that an inferred type wasn't in toCILTYPE - let's see if it is there now
        //         // or then just add it
        //         if (!toCILType.TryGetValue(typeInfo.Type, out typeRef))
        //             throw new NotImplementedException($"{nameof(GetType)} - compiler bug know what to do with {type}");
        //         return toCILType[type] = typeRef;
        //     // case GenericTypeInfo gt:
        //     //     var genericBase = GetType(gt.SpecializedFrom);
        //     //     var typeParameters = gt.TypeArguments.Select(GetType).ToArray();
        //     //     var genericInstance = genericBase.MakeGenericInstanceType(typeParameters);
        //     //     return toCILType[type] = genericInstance;

        //     // case PlaceHolderInformation:
        //     //     //the binder never hit this placeholder with a union... so failback to mscorlib.Object
        //     //     return toCILType[EmitterTypeSymbolHelpers.CILBaseTypeSymbol];

        //     // case FunctionTypeInfo f:
        //     //     var baseFuncType = GetCilFuncType(type, f); ;
        //     //     return toCILType[type] = baseFuncType;
        // }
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

    private TypeReference GetCilFuncType(TFun type, IGenericParameterProvider? owner = null)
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
            res = res.MakeGenericInstanceType([.. cilFuncTypeGenericArgs.Select(t => GetType(t, owner))]);
 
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