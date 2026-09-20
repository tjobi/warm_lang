using WarmLangAST.Typs;
namespace WarmLangAST.Typed;

public abstract class Member : TypedName
{
    protected Member(Typ type, LocatableName name, bool isReadOnly = false, bool isBuiltin = false)
    : base(name, type)
    {
        IsReadOnly = isReadOnly;
        IsBuiltin = isBuiltin;
    }

    public bool IsReadOnly { get; }
    public bool IsBuiltin { get; }
}

public sealed class ErrorMember : Member
{
    public static readonly ErrorMember Instance = new();
    private ErrorMember() : base(Typ.WithNoLocation.Error, LocatableName.Dummy("member_error"), isReadOnly: true, isBuiltin:true) { }

    public override string ToString() => "memberError";
}

public sealed class MemberField : Member
{
    public MemberField(LocatableName name, Typ type, bool isReadOnly = false, bool isBuiltin = false)
    : base(type, name, isReadOnly, isBuiltin) { }

    public override string ToString() => $"field({Type} {Name})";
}

public sealed class MemberFunc : Member
{
    public MemberFunc(Function function, bool isBuiltin = false)
    : base(function.Type, function, isReadOnly:true, isBuiltin:isBuiltin)
    {
        Function = function;
    }

    public override string ToString() => $"memberFunc({Function})";
    
    public Function Function { get; }
}