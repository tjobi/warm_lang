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
    public bool TryGetType(Typ a, [NotNullWhen(true)] out TypeInfo? info);
}