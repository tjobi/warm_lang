using System.Diagnostics.CodeAnalysis;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public interface ITypeContext
{
    public bool Equality(Typ a, Typ b);
    public bool EqualityAny(Typ a, params Span<Typ> b);
    public bool EqualityAny(Typ a, params IEnumerable<Typ> b);
    public bool HasFunction(Typ a, string name, IEnumerable<Typ>? typeArgs = null, IEnumerable<Typ>? args = null);
    public bool IsValueType(Typ a);
    public bool IsListTypeAndGetNested(Typ a, [NotNullWhen(true)] out Typ? nested);
    
    public IEnumerable<T> GetMembers<T>(Typ a) where T : Member;
    public IEnumerable<TypeInfo> GetTypes();
    public IEnumerable<(TName, TypeInfo)> GetDeclaredTypesAndNames();
    public IEnumerable<TypeInfo> GetDeclaredTypes();
    public TypeInfo GetType(Typ a);
    public Typ Substitute(Typ pattern);

    /// <summary>
    /// Tries to get the information about type a. Returns true if the type is found, false otherwise.
    /// Important: For type applications this will find the type information of the generic type (the applied type), not the application.
    ///            Meaning: For a type MyType<int> it will try to find the information of MyType
    /// </summary>
    /// <param name="typ"></param>
    /// <param name="info"></param>
    /// <returns></returns>
    public bool TryGetType(Typ typ, [NotNullWhen(true)] out TypeInfo? info);

    public IMutableTypeContext CloneMutable();
}

public interface IMutableTypeContext : ITypeContext
{
    public bool TryAddType(TName typ, IList<TParameter>? tparams);
    public bool TryAddMember(Typ owner, Member member);
}
