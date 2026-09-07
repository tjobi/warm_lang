namespace WarmLangAST.Parsed.NameAccess;

public sealed class MemberAccess : Access
{
    public MemberAccess(Access target, LocatableName memberToken) : base(TextLocation.FromTo(target.Location, memberToken.Location))
    {
        Target = target;
        MemberToken = memberToken;
    }

    public Access Target { get; }
    public LocatableName MemberToken { get; }

    public override string ToString() => $"({Target}.{MemberToken.Name})";
}