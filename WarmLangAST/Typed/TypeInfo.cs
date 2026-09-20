using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public class TypeInfo
{
    //this should be a name in my cases - except for built bool, string, int, ... 
    public Typ Type { get; }
    private readonly Dictionary<string, Member> _members;
    public IReadOnlyDictionary<string, Member> Members => _members;
    public ImmutableArray<TParameter>? TypeParameters { get; }

    [MemberNotNullWhen(true, nameof(TypeParameters))]
    public bool HasTypeParameters => TypeParameters is not null && TypeParameters.Value.Length > 0;

    public TypeInfo(Typ type, ImmutableArray<TParameter>? typeParameters = null)
    {
        Type = type;
        _members = [];
        TypeParameters = typeParameters;
    }

    public bool TryAddMember(Member member)
    {
        if (_members.ContainsKey(member.Name))
        {
            return false;
        }
        _members[member.Name] = member;
        return true;
    }

    public bool TryGetMember(string name, [NotNullWhen(true)] out Member? member)
    {
        return _members.TryGetValue(name, out member);
    }
}