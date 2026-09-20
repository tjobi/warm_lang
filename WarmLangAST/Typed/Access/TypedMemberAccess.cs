using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedMemberAccess : TypedAccessWithTarget
{
    public TypedMemberAccess(ILocatable loc, TypedAccess target, Member member, Typ typ)
    : base(loc, target, typ) {
        Member = member;
    }

    public TypedMemberAccess(ILocatable loc, TypedAccess target, Member member)
    : this(loc, target, member, member.Type) {}

    public Member Member { get; }

    public override string ToString() => $"(MemberAccess {Target}.{Member})";
}
