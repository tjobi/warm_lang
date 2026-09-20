namespace WarmLangAST.Typed;

public sealed class TypedMemberAccess(ILocatable loc, TypedAccess target, Member member) : TypedAccessWithTarget(loc, target, member.Type)
{
    public Member Member { get; } = member;

    public override string ToString() => $"(MemberAccess {Target}.{Member})";
}
