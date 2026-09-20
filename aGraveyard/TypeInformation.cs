using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using WarmLangLexerParser;
using WarmLangUtility;

namespace WarmLangCompiler.Binding;

public class TypeInformation
{
    public Typ Type { get; }
    public List<Member> Members { get; }
    public Dictionary<Function, TypedBlockStatement> MethodBodies { get; }

    [MemberNotNullWhen(true, nameof(TypeParameters))]
    public bool HasTypeParameters => TypeParameters.HasValue && TypeParameters.Value.Length > 0;
    public ImmutableArray<Typ>? TypeParameters { get; }

    public bool IsCallable => this is FunctionTypeInformation;

    public TypeInformation(Typ type, List<Member>? members = null,
                           Dictionary<Function, TypedBlockStatement>? methodBodies = null,
                           ImmutableArray<Typ>? typeParameters = null)
    {
        Type = type;
        Members = members ?? new();
        MethodBodies = methodBodies ?? new();
        TypeParameters = typeParameters;
    }

    public IEnumerable<Function> GetMethodFunctionSymbols()
    {
        foreach(var m in Members)
            if(m is MemberFunc mf) yield return mf.Function;
    }

    public IEnumerable<MemberField> GetFields()
    {
        foreach(var m in Members)
            if(m is MemberField mf) yield return mf;
    }
}

public class ListTypeInformation : GenericTypeInformation
{
    public Typ NestedType => TypeArguments[0];

    public ListTypeInformation(Typ thisType, Typ baseT, Typ nestedType, 
                               List<Member>? members = null,
                               ImmutableArray<Typ>? typeParams = null) 
    : base(thisType, baseT, new List<Typ>(){nestedType}, 0, members, typeParameters: typeParams)
    { }
}

public sealed class PlaceHolderInformation : TypeInformation
{
    private static int P_COUNTER = 0;

    public int Depth { get; }
    public PlaceHolderInformation(int depth, TextLocation loc)
    : base(Typ.Var(P_COUNTER++, loc))
    { 
        Depth = depth;
    }
}

public class GenericTypeInformation : TypeInformation
{
    public GenericTypeInformation(Typ type, Typ specializedFrom, List<Typ> typeArguments,
                                  int concreteTypeArguments,
                                  List<Member>? members = null,
                                  ImmutableArray<Typ>? typeParameters = null) 
    : base(type, members, null, typeParameters: typeParameters)
    {
        SpecializedFrom = specializedFrom;
        TypeArguments = typeArguments;
        ConcreteTypeArguments = concreteTypeArguments;
    }

    public Typ SpecializedFrom { get; }
    public List<Typ> TypeArguments { get; }
    public int ConcreteTypeArguments { get; }

    public bool IsPartiallyConcrete => TypeParameters.HasValue && ConcreteTypeArguments > 0 && ConcreteTypeArguments != TypeParameters.Value.Length;
    public bool IsFullyConcrete => TypeParameters.HasValue && ConcreteTypeArguments == TypeParameters.Value.Length;
}

public class TypeParamaterInformation : TypeInformation
{
    public TextLocation Location { get; }

    public TypeParamaterInformation(Typ tp, TextLocation location)
    : base(tp)
    {
        Location = location;
    }
}

public sealed class FunctionTypeInformation : TypeInformation
{
    public FunctionTypeInformation(Typ type,
                                   IList<Typ> parameters,
                                   Typ returnType,
                                   ImmutableArray<Typ>? typeParameters = null,
                                   bool isMemberFunc = false)
    : base(type, typeParameters: typeParameters)
    {
        Parameters = parameters;
        ReturnType = returnType;
        IsMemberFunc = isMemberFunc;
    }
    
    public bool IsMemberFunc { get; }
    public IList<Typ> Parameters { get; }
    public Typ ReturnType { get; }
}
