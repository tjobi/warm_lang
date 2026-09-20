namespace WarmLangAST.Typs;

public sealed class BadTyp : Typ
{
    internal BadTyp(TextLocation location) : base(location) { }
    public override string ToString() => "BadTyp";
}